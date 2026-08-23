using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MvSticky.Models;

namespace MvSticky.Cloud;

public sealed class CloudSyncExecutionResult
{
    public bool Success { get; init; }
    public bool Retryable { get; init; }
    public string State { get; init; } = "Failed";
    public string ErrorCode { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}

public sealed class CloudSyncStateChangedEventArgs : EventArgs
{
    public Guid NoteId { get; init; }
    public string State { get; init; } = string.Empty;
    public int Percent { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class CloudBackgroundSyncService : IDisposable
{
    private readonly CloudSyncQueueStore _queue;
    private readonly CloudTransferLogStore _log;
    private readonly Func<CloudSyncJob, IProgress<CloudTransferProgress>, CancellationToken, Task<CloudSyncExecutionResult>> _processor;
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();
    private readonly Timer _timer;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly SemaphoreSlim _processGate = new(1, 1);
    private int _disposeState;
    public event EventHandler<CloudSyncStateChangedEventArgs>? StateChanged;

    public CloudBackgroundSyncService(CloudSyncQueueStore queue, CloudTransferLogStore log,
        Func<CloudSyncJob, IProgress<CloudTransferProgress>, CancellationToken, Task<CloudSyncExecutionResult>> processor)
    {
        _queue = queue;
        _log = log;
        _processor = processor;
        _timer = new Timer(_ => _ = ProcessAsync(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start(TimeSpan interval)
    {
        if (Volatile.Read(ref _disposeState) != 0) return;
        _timer.Change(TimeSpan.FromSeconds(2), interval);
    }

    public void StartManualOnly()
    {
        if (Volatile.Read(ref _disposeState) != 0) return;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
    }
    public void EnqueueUpload(StickyNote note, string origin = "付箋編集")
    {
        if (Volatile.Read(ref _disposeState) != 0) return;
        _queue.CancelDelete(note.Id);
        _queue.Upsert(note.Id, CloudSyncJobKind.UploadNote, note.CloudRevision, origin: origin);
        Publish(note.Id, "Waiting", 0, $"転送要求: {origin}; NoteId={note.Id:D}");
        _ = ProcessAsync(note.Id);
    }
    public void EnqueueDelete(StickyNote note, TimeSpan grace, string origin = "CloudチェックOFF")
    {
        if (Volatile.Read(ref _disposeState) != 0) return;
        _queue.Upsert(note.Id, CloudSyncJobKind.DeleteNote, note.CloudRevision, grace, origin);
        Publish(note.Id, "DeleteWaiting", 0, $"削除要求: {origin}; NoteId={note.Id:D}");
        _ = ProcessAfterDelayAsync(note.Id, grace);
    }
    public void CancelDelete(Guid noteId)
    {
        if (Volatile.Read(ref _disposeState) != 0) return;
        _queue.CancelDelete(noteId);
    }

    private async Task ProcessAfterDelayAsync(Guid noteId, TimeSpan delay)
    {
        try
        {
            if (delay > TimeSpan.Zero) await Task.Delay(delay, _shutdown.Token).ConfigureAwait(false);
            await ProcessAsync(noteId).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested) { }
    }

    private async Task ProcessAsync(Guid? requestedNoteId = null)
    {
        if (Volatile.Read(ref _disposeState) != 0) return;
        if (requestedNoteId is null)
        {
            if (!await _processGate.WaitAsync(0, _shutdown.Token).ConfigureAwait(false)) return;
        }
        else
        {
            await _processGate.WaitAsync(_shutdown.Token).ConfigureAwait(false);
        }
        try
        {
            var jobs = _queue.Load();
            foreach (var job in jobs.Where(j => j.State is CloudSyncJobState.Waiting or CloudSyncJobState.RetryWaiting or CloudSyncJobState.DeleteWaiting)
                                    .Where(j => j.NextAttemptAtUtc <= DateTime.UtcNow)
                                    .Where(j => requestedNoteId is null || j.NoteId == requestedNoteId.Value)
                                    .OrderBy(j => j.CreatedAtUtc))
            {
                if (job.DeleteNotBeforeUtc > DateTime.UtcNow) continue;
                var gate = _locks.GetOrAdd(job.NoteId, _ => new SemaphoreSlim(1, 1));
                if (!await gate.WaitAsync(0, _shutdown.Token).ConfigureAwait(false)) continue;
                try
                {
                    job.State = CloudSyncJobState.Checking;
                    _queue.Save(jobs);
                    Publish(job.NoteId, "Checking", 0, $"Drive接続確認中; Origin={job.Origin}; NoteId={job.NoteId:D}");
                    var progress = new Progress<CloudTransferProgress>(p => Publish(job.NoteId, MapStage(p.Stage), p.Percent, p.Stage));
                    var result = await _processor(job, progress, _shutdown.Token).ConfigureAwait(false);
                    if (result.Success)
                    {
                        job.State = job.Kind == CloudSyncJobKind.DeleteNote ? CloudSyncJobState.Deleted : CloudSyncJobState.Completed;
                        job.LastError = string.Empty;
                        Publish(job.NoteId, job.Kind == CloudSyncJobKind.DeleteNote ? "Deleted" : "Completed", 100, result.Message);
                    }
                    else if (result.Retryable)
                    {
                        job.Attempt++;
                        job.State = CloudSyncJobState.RetryWaiting;
                        job.NextAttemptAtUtc = DateTime.UtcNow + TimeSpan.FromSeconds(Math.Min(900, Math.Pow(2, Math.Min(job.Attempt, 9))));
                        job.LastError = result.Message;
                        Publish(job.NoteId, result.State.Length > 0 ? result.State : "RetryWaiting", 0, result.Message);
                    }
                    else
                    {
                        job.State = CloudSyncJobState.Failed;
                        job.LastError = result.Message;
                        Publish(job.NoteId, result.State.Length > 0 ? result.State : "Failed", 0, result.Message);
                    }
                }
                catch (OperationCanceledException) when (_shutdown.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    job.Attempt++;
                    job.State = CloudSyncJobState.RetryWaiting;
                    job.NextAttemptAtUtc = DateTime.UtcNow + TimeSpan.FromSeconds(Math.Min(900, Math.Pow(2, Math.Min(job.Attempt, 9))));
                    job.LastError = ex.Message;
                    Publish(job.NoteId, "RetryWaiting", 0, ex.Message);
                }
                finally
                {
                    gate.Release();
                    _queue.Save(jobs);
                }
            }
            jobs.RemoveAll(j => (j.State is CloudSyncJobState.Completed or CloudSyncJobState.Deleted or CloudSyncJobState.Cancelled) && j.CreatedAtUtc < DateTime.UtcNow.AddDays(-7));
            _queue.Save(jobs);
        }
        finally { _processGate.Release(); }
    }

    private void Publish(Guid noteId, string state, int percent, string message)
    {
        _log.Append(new CloudTransferLogEntry { NoteId = noteId, State = ParseState(state), TransferredBytes = percent, Message = message });
        StateChanged?.Invoke(this, new CloudSyncStateChangedEventArgs { NoteId = noteId, State = state, Percent = percent, Message = message });
    }
    private static string MapStage(string stage) => stage.Contains("接続", StringComparison.Ordinal) ? "Checking" : stage.Contains("完了", StringComparison.Ordinal) ? "Completed" : stage.Contains("準備", StringComparison.Ordinal) ? "Preparing" : "Transferring";
    private static CloudSyncJobState ParseState(string state) => Enum.TryParse<CloudSyncJobState>(state, out var parsed) ? parsed : CloudSyncJobState.Checking;
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0) return;

        // Shutdown can reach this service both from AppController.Exit() and again
        // from App.OnExit().  Cancel/stop only once.  Do not dispose the CTS or
        // semaphores here: ProcessAsync may still be unwinding and releasing them.
        try { _timer.Change(Timeout.Infinite, Timeout.Infinite); } catch (ObjectDisposedException) { }
        try { _shutdown.Cancel(); } catch (ObjectDisposedException) { }
        try { _timer.Dispose(); } catch (ObjectDisposedException) { }
        StateChanged = null;
    }
}
