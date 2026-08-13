using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MvSticky.Cloud;

public sealed class CloudTransferLogStore
{
    private readonly string _path;
    private readonly object _gate = new();

    public CloudTransferLogStore(string? path = null)
    {
        _path = path ?? System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MvSticky",
            "Logs",
            "cloud-transfer.jsonl");
    }

    public string LogFilePath => _path;

    public void Append(CloudTransferLogEntry entry)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
            File.AppendAllText(_path, JsonSerializer.Serialize(entry) + Environment.NewLine);
        }
    }

    public IReadOnlyList<CloudTransferLogEntry> ReadLatest(int max = 1000)
    {
        lock (_gate)
        {
            if (!File.Exists(_path))
            {
                return Array.Empty<CloudTransferLogEntry>();
            }

            return File.ReadLines(_path)
                .Reverse()
                .Take(max)
                .Select(line =>
                {
                    try
                    {
                        return JsonSerializer.Deserialize<CloudTransferLogEntry>(line);
                    }
                    catch
                    {
                        return null;
                    }
                })
                .Where(entry => entry is not null)
                .Cast<CloudTransferLogEntry>()
                .ToArray();
        }
    }
}
