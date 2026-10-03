using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using MvSticky.Models;

namespace MvSticky.Services;

public sealed class GroupTrayStore
{
    private readonly string _path;
    private readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    public GroupTrayStore(string dataDirectory)
    {
        _path = Path.Combine(dataDirectory, "group-trays.json");
    }

    public List<GroupTray> Load()
    {
        if (!File.Exists(_path)) return new List<GroupTray>();
        try
        {
            return JsonSerializer.Deserialize<List<GroupTray>>(File.ReadAllText(_path), _options) ?? new List<GroupTray>();
        }
        catch (Exception ex)
        {
            // Never overwrite a damaged tray file with an empty list.
            throw new InvalidDataException($"グループトレイを読み込めません: {_path}", ex);
        }
    }

    public void Save(IReadOnlyList<GroupTray> trays)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(trays, _options));
        if (File.Exists(_path))
            File.Replace(temp, _path, _path + ".bak", ignoreMetadataErrors: true);
        else
            File.Move(temp, _path);
    }
}
