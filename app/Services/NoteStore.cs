using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using MvSticky.Models;

namespace MvSticky.Services;

public sealed class NoteLoadResult
{
    public List<StickyNote> Notes { get; init; } = new();
    public bool IsSuccess { get; init; }
    public bool IsNewStore { get; init; }
    public string SourcePath { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
    public IReadOnlyList<NoteRecoveryCandidate> RecoveryCandidates { get; init; } = Array.Empty<NoteRecoveryCandidate>();
}

public sealed class NoteRecoveryCandidate
{
    public string Path { get; init; } = string.Empty;
    public DateTime LastWriteTime { get; init; }
    public int NoteCount { get; init; }
}

public sealed class NoteStore
{
    private readonly string _dataDir;
    private readonly string _notesPath;
    private readonly string _historyDir;
    private readonly string _brokenDir;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private volatile bool _savingBlocked;

    public NoteStore() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky")) { }

    internal NoteStore(string dataDirectory)
    {
        _dataDir = dataDirectory;
        _notesPath = Path.Combine(_dataDir, "notes.json");
        _historyDir = Path.Combine(_dataDir, "Backup", "history");
        _brokenDir = Path.Combine(_dataDir, "broken");
        Directory.CreateDirectory(_dataDir);
        Directory.CreateDirectory(_historyDir);
        Directory.CreateDirectory(_brokenDir);
    }

    public string DataDirectory => _dataDir;
    public string NotesPath => _notesPath;
    public bool IsSavingBlocked => _savingBlocked;

    public NoteLoadResult Load()
    {
        if (!File.Exists(_notesPath))
        {
            _savingBlocked = false;
            return new NoteLoadResult { IsSuccess = true, IsNewStore = true, SourcePath = _notesPath };
        }

        if (TryReadValidated(_notesPath, out var notes, out var error))
        {
            _savingBlocked = false;
            TryCreateHistorySnapshot(_notesPath);
            return new NoteLoadResult { IsSuccess = true, Notes = notes!, SourcePath = _notesPath };
        }

        _savingBlocked = true;
        PreserveBrokenFile();
        return new NoteLoadResult
        {
            IsSuccess = false,
            SourcePath = _notesPath,
            ErrorMessage = error,
            RecoveryCandidates = FindRecoveryCandidates()
        };
    }

    public bool TryRestore(string candidatePath, out List<StickyNote> notes, out string error)
    {
        notes = new List<StickyNote>();
        if (!TryReadValidated(candidatePath, out var recovered, out error)) return false;
        try
        {
            AtomicWrite(recovered!);
            notes = recovered!;
            _savingBlocked = false;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public void AllowNewStore()
    {
        _savingBlocked = false;
    }

    public void Save(IEnumerable<StickyNote> notes)
    {
        if (_savingBlocked)
            throw new InvalidOperationException("notes.json の復旧方法が選択されるまで保存は停止されています。");

        _saveGate.Wait();
        try { AtomicWrite(notes.ToList()); }
        finally { _saveGate.Release(); }
    }

    // Capture on the owning UI thread. The immutable JSON can then be written on a worker
    // without enumerating live ObservableCollections or racing edits / Cloud updates.
    internal string CreateSnapshot(IEnumerable<StickyNote> notes) => JsonSerializer.Serialize(notes.ToList(), _jsonOptions);

    internal void SaveSnapshot(string json)
    {
        if (_savingBlocked)
            throw new InvalidOperationException("notes.json の復旧方法が選択されるまで保存は停止されています。");
        _saveGate.Wait();
        try { AtomicWriteJson(json); }
        finally { _saveGate.Release(); }
    }

    private void AtomicWrite(List<StickyNote> notes) => AtomicWriteJson(CreateSnapshot(notes));

    private void AtomicWriteJson(string json)
    {
        Directory.CreateDirectory(_dataDir);
        var tmp = _notesPath + ".tmp";
        var backup = _notesPath + ".bak";

        using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.WriteThrough))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
        {
            writer.Write(json);
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }

        if (!TryReadValidated(tmp, out _, out var validationError))
        {
            TryDelete(tmp);
            throw new InvalidDataException("保存用一時ファイルのJSON検証に失敗しました: " + validationError);
        }

        if (File.Exists(_notesPath))
        {
            File.Replace(tmp, _notesPath, backup, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(tmp, _notesPath);
        }

        TryCreateHistorySnapshot(_notesPath);
    }

    private bool TryReadValidated(string path, out List<StickyNote>? notes, out string error)
    {
        notes = null;
        error = string.Empty;
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length == 0 || bytes.All(b => b == 0))
                throw new InvalidDataException("ファイルが空、または全て 0x00 です。");
            notes = JsonSerializer.Deserialize<List<StickyNote>>(bytes, _jsonOptions);
            if (notes is null) throw new JsonException("付箋一覧を読み込めませんでした。");
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private IReadOnlyList<NoteRecoveryCandidate> FindRecoveryCandidates()
    {
        var paths = new List<string> { _notesPath + ".bak" };
        if (Directory.Exists(_historyDir)) paths.AddRange(Directory.EnumerateFiles(_historyDir, "notes_*.json"));
        return paths.Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(File.Exists)
            .Select(path => TryReadValidated(path, out var notes, out _) ? new NoteRecoveryCandidate
            {
                Path = path,
                LastWriteTime = File.GetLastWriteTime(path),
                NoteCount = notes!.Count
            } : null)
            .Where(x => x is not null)
            .Cast<NoteRecoveryCandidate>()
            .OrderByDescending(x => x.LastWriteTime)
            .ToList();
    }

    private void PreserveBrokenFile()
    {
        try
        {
            var path = Path.Combine(_brokenDir, "notes_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json");
            File.Copy(_notesPath, path, overwrite: false);
        }
        catch { }
    }

    private void TryCreateHistorySnapshot(string sourcePath)
    {
        try
        {
            Directory.CreateDirectory(_historyDir);
            var latest = Directory.EnumerateFiles(_historyDir, "notes_*.json")
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (latest is not null && DateTime.UtcNow - File.GetLastWriteTimeUtc(latest) < TimeSpan.FromMinutes(2)) return;
            var historyPath = Path.Combine(_historyDir, "notes_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json");
            File.Copy(sourcePath, historyPath, overwrite: false);
            foreach (var old in Directory.EnumerateFiles(_historyDir, "notes_*.json").OrderByDescending(File.GetLastWriteTimeUtc).Skip(20)) TryDelete(old);
        }
        catch { }
    }

    private static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }
}
