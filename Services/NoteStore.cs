using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MvSticky.Models;

namespace MvSticky.Services;

public sealed class NoteStore
{
    private readonly string _dataDir;
    private readonly string _notesPath;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public NoteStore()
    {
        _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky");
        _notesPath = Path.Combine(_dataDir, "notes.json");
        Directory.CreateDirectory(_dataDir);
    }

    public string DataDirectory => _dataDir;
    public string NotesPath => _notesPath;

    public List<StickyNote> Load()
    {
        try
        {
            if (!File.Exists(_notesPath))
            {
                return new List<StickyNote>();
            }

            var json = File.ReadAllText(_notesPath);
            return JsonSerializer.Deserialize<List<StickyNote>>(json, _jsonOptions) ?? new List<StickyNote>();
        }
        catch
        {
            var backup = _notesPath + ".broken_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            try { File.Copy(_notesPath, backup, overwrite: false); } catch { }
            return new List<StickyNote>();
        }
    }

    public void Save(IEnumerable<StickyNote> notes)
    {
        Directory.CreateDirectory(_dataDir);
        var json = JsonSerializer.Serialize(notes, _jsonOptions);
        var tmp = _notesPath + ".tmp";
        File.WriteAllText(tmp, json);
        File.Copy(tmp, _notesPath, overwrite: true);
        File.Delete(tmp);
    }
}
