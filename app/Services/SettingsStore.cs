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
            var settings = JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions) ?? new AppSettings();
            settings.CloudTransferLimitMb = Math.Clamp(settings.CloudTransferLimitMb <= 0 ? 256 : settings.CloudTransferLimitMb, 1, 256);
            if (string.IsNullOrWhiteSpace(settings.CloudProvider)) settings.CloudProvider = "GoogleDrive";
            if (!double.IsFinite(settings.ThumbnailHoverScale) || settings.ThumbnailHoverScale < 0.25 || settings.ThumbnailHoverScale > 4.0) settings.ThumbnailHoverScale = 1.0;
            if (!double.IsFinite(settings.CloudDriveManagerWindowLeft)) settings.CloudDriveManagerWindowLeft = -1;
            if (!double.IsFinite(settings.CloudDriveManagerWindowTop)) settings.CloudDriveManagerWindowTop = -1;
            if (!double.IsFinite(settings.CloudDriveManagerWindowWidth) || settings.CloudDriveManagerWindowWidth < 640) settings.CloudDriveManagerWindowWidth = 1120;
            if (!double.IsFinite(settings.CloudDriveManagerWindowHeight) || settings.CloudDriveManagerWindowHeight < 440) settings.CloudDriveManagerWindowHeight = 760;
            if (!double.IsFinite(settings.CloudDriveManagerDetailWidth) || settings.CloudDriveManagerDetailWidth < 280) settings.CloudDriveManagerDetailWidth = 420;
            if (!double.IsFinite(settings.CloudDriveManagerFontScale)) settings.CloudDriveManagerFontScale = 1.0;
            return settings;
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
