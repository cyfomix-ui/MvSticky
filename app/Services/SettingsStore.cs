using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MvSticky.Models;

namespace MvSticky.Services;

public sealed class SettingsStore
{
    private readonly string _dataDir;
    private readonly string _settingsPath;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public SettingsStore()
    {
        _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky");
        _settingsPath = Path.Combine(_dataDir, "settings.json");
        Directory.CreateDirectory(_dataDir);
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(_settingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(_dataDir);
        var json = JsonSerializer.Serialize(settings, _jsonOptions);
        var tmp = _settingsPath + ".tmp";
        using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.WriteThrough))
        using (var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false)))
        {
            writer.Write(json);
            writer.Flush();
            stream.Flush(true);
        }
        using (JsonDocument.Parse(File.ReadAllBytes(tmp))) { }
        if (File.Exists(_settingsPath)) File.Replace(tmp, _settingsPath, _settingsPath + ".bak", true);
        else File.Move(tmp, _settingsPath);
    }
}
