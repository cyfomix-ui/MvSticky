using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using MvSticky.Models;

namespace MvSticky.Services;

public sealed class BrowserExtensionStore
{
    private readonly string _dataDir;
    private readonly string _path;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public BrowserExtensionStore()
    {
        _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky");
        _path = Path.Combine(_dataDir, "browser_extensions.json");
        Directory.CreateDirectory(_dataDir);
    }

    public string StoreFilePath => _path;

    public List<BrowserExtensionRecord> Load()
    {
        try
        {
            if (!File.Exists(_path)) return new List<BrowserExtensionRecord>();
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<List<BrowserExtensionRecord>>(json, _jsonOptions) ?? new List<BrowserExtensionRecord>();
        }
        catch
        {
            return new List<BrowserExtensionRecord>();
        }
    }

    public void Save(IEnumerable<BrowserExtensionRecord> records)
    {
        Directory.CreateDirectory(_dataDir);
        var list = records
            .Where(x => !string.IsNullOrWhiteSpace(x.FolderPath) || !string.IsNullOrWhiteSpace(x.ExtensionId))
            .Select(NormalizeRecord)
            .GroupBy(x => !string.IsNullOrWhiteSpace(x.ExtensionId) ? "id:" + x.ExtensionId : "path:" + x.FolderPath, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.InstalledAt).First())
            .OrderByDescending(x => x.InstalledAt)
            .ToList();
        var json = JsonSerializer.Serialize(list, _jsonOptions);
        File.WriteAllText(_path, json);
    }

    public void Add(string folderPath, string name)
    {
        Add(folderPath, name, string.Empty, string.Empty);
    }

    public void Add(string folderPath, string name, string extensionId, string webViewFolderPath)
    {
        extensionId = NormalizeExtensionId(extensionId);
        if (string.IsNullOrWhiteSpace(extensionId))
        {
            extensionId = TryInferExtensionIdFromFolder(folderPath);
        }

        var list = Load();
        list.RemoveAll(x => IsSameRecord(x, extensionId, folderPath));
        list.Insert(0, new BrowserExtensionRecord
        {
            FolderPath = folderPath,
            Name = string.IsNullOrWhiteSpace(name) ? Path.GetFileName(folderPath) : name,
            ExtensionId = extensionId,
            WebViewFolderPath = webViewFolderPath,
            InstalledAt = DateTime.Now
        });
        Save(list);
    }

    public void Remove(Guid id)
    {
        var list = Load();
        list.RemoveAll(x => x.Id == id);
        Save(list);
    }

    public int RemoveMatching(string? extensionId, string? folderPath, string? name)
    {
        extensionId = NormalizeExtensionId(extensionId);
        folderPath = NormalizePathForCompare(folderPath);
        var list = Load();
        var before = list.Count;
        list.RemoveAll(x => Matches(x, extensionId, folderPath, name));
        Save(list);
        return before - list.Count;
    }

    public List<BrowserExtensionRecord> FindMatching(string? extensionId, string? folderPath, string? name)
    {
        extensionId = NormalizeExtensionId(extensionId);
        folderPath = NormalizePathForCompare(folderPath);
        return Load().Where(x => Matches(x, extensionId, folderPath, name)).ToList();
    }

    public static string TryInferExtensionIdFromFolder(string? folderPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folderPath)) return string.Empty;
            var dir = new DirectoryInfo(folderPath);
            while (dir is not null)
            {
                if (LooksLikeExtensionId(dir.Name)) return dir.Name.ToLowerInvariant();
                dir = dir.Parent;
            }
        }
        catch
        {
        }

        return string.Empty;
    }

    public static bool LooksLikeExtensionId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length != 32) return false;
        foreach (var ch in value)
        {
            if (ch < 'a' || ch > 'p') return false;
        }
        return true;
    }

    private static BrowserExtensionRecord NormalizeRecord(BrowserExtensionRecord record)
    {
        record.ExtensionId = NormalizeExtensionId(record.ExtensionId);
        if (string.IsNullOrWhiteSpace(record.ExtensionId))
        {
            record.ExtensionId = TryInferExtensionIdFromFolder(record.FolderPath);
        }
        return record;
    }

    private static bool IsSameRecord(BrowserExtensionRecord record, string extensionId, string folderPath)
    {
        if (!string.IsNullOrWhiteSpace(extensionId) && string.Equals(NormalizeExtensionId(record.ExtensionId), extensionId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(folderPath) && string.Equals(NormalizePathForCompare(record.FolderPath), NormalizePathForCompare(folderPath), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static bool Matches(BrowserExtensionRecord record, string extensionId, string folderPath, string? name)
    {
        var recordExtensionId = NormalizeExtensionId(record.ExtensionId);
        if (string.IsNullOrWhiteSpace(recordExtensionId))
        {
            recordExtensionId = TryInferExtensionIdFromFolder(record.FolderPath);
        }

        if (!string.IsNullOrWhiteSpace(extensionId))
        {
            if (string.Equals(recordExtensionId, extensionId, StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrWhiteSpace(record.FolderPath) && record.FolderPath.IndexOf(extensionId, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrWhiteSpace(record.WebViewFolderPath) && record.WebViewFolderPath.IndexOf(extensionId, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }

        if (!string.IsNullOrWhiteSpace(folderPath))
        {
            var recordFolder = NormalizePathForCompare(record.FolderPath);
            var recordWebViewFolder = NormalizePathForCompare(record.WebViewFolderPath);
            if (string.Equals(recordFolder, folderPath, StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(recordWebViewFolder, folderPath, StringComparison.OrdinalIgnoreCase)) return true;
        }

        if (string.IsNullOrWhiteSpace(extensionId) && string.IsNullOrWhiteSpace(folderPath) && !string.IsNullOrWhiteSpace(name))
        {
            return string.Equals(record.Name, name, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static string NormalizeExtensionId(string? extensionId)
    {
        return string.IsNullOrWhiteSpace(extensionId) ? string.Empty : extensionId.Trim().ToLowerInvariant();
    }

    private static string NormalizePathForCompare(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        try
        {
            return Path.GetFullPath(path.Trim()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return path.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }
}
