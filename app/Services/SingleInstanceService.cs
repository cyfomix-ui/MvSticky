using System;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.IO.Pipes;
using System.Text;

namespace MvSticky.Services;

public sealed class SingleInstanceService : IDisposable
{
    public const string PipeName = "MvSticky.SingleInstance.Pipe";
    private const string MutexName = "Global\\MvSticky.SingleInstance.Mutex";

    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _cts = new();
    private bool _ownsMutex;

    public event Action<string>? CommandReceived;

    public SingleInstanceService()
    {
        _mutex = new Mutex(initiallyOwned: true, name: MutexName, createdNew: out _ownsMutex);
    }

    public bool IsPrimary => _ownsMutex;

    public void StartServer()
    {
        if (!_ownsMutex) return;
        _ = Task.Run(ServerLoopAsync);
    }

    private async Task ServerLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await pipe.WaitForConnectionAsync(_cts.Token);
                using var reader = new StreamReader(pipe, Encoding.UTF8);
                var command = await reader.ReadToEndAsync();
                if (!string.IsNullOrWhiteSpace(command))
                {
                    CommandReceived?.Invoke(command.Trim());
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(250);
            }
        }
    }

    public static bool SendCommandToPrimary(string command, int timeoutMs = 1200)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(timeoutMs);
            using var writer = new StreamWriter(client, Encoding.UTF8) { AutoFlush = true };
            writer.Write(command);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        if (_ownsMutex)
        {
            try { _mutex.ReleaseMutex(); } catch { }
        }
        _mutex.Dispose();
    }
}
