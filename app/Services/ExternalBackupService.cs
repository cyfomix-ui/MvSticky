using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using MvSticky.Models;

namespace MvSticky.Services;

public sealed class ExternalBackupService
{
    private static readonly string[] AdditionalFiles =
    {
        "deleted_notes.json", "settings.json", "browser_favorites.json", "browser_extensions.json",
        "browser_color_schemes.json", "custom_note_colors.txt", "custom_font_colors.txt", "ocr_settings.json"
    };

    public void Backup(AppSettings settings, string dataDirectory, IReadOnlyCollection<StickyNote> notes, bool createHistory)
    {
        if (!settings.BackupEnabled || string.IsNullOrWhiteSpace(settings.BackupDirectory)) return;
        var root = settings.BackupDirectory;
        var latestDir = Path.Combine(root, "latest");
        var historyDir = Path.Combine(root, "history");
        Directory.CreateDirectory(latestDir);
        Directory.CreateDirectory(historyDir);

        var json = JsonSerializer.Serialize(notes, new JsonSerializerOptions { WriteIndented = true });
        AtomicWriteValidated(Path.Combine(latestDir, "notes.json"), json);
        foreach (var name in AdditionalFiles)
        {
            var source = Path.Combine(dataDirectory, name);
            if (!File.Exists(source)) continue;
            AtomicCopy(source, Path.Combine(latestDir, name));
        }

        if (createHistory)
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            AtomicWriteValidated(Path.Combine(historyDir, $"notes_{stamp}.json"), json);
            var keep = Math.Max(1, settings.BackupRetentionCount);
            foreach (var old in Directory.EnumerateFiles(historyDir, "notes_*.json").OrderByDescending(File.GetLastWriteTimeUtc).Skip(keep))
            {
                try { File.Delete(old); } catch { }
            }
        }
    }

    private static void AtomicCopy(string source, string destination)
    {
        var tmp = destination + ".tmp";
        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.WriteThrough))
        {
            input.CopyTo(output);
            output.Flush(true);
        }
        ReplaceOrMove(tmp, destination);
    }

    private static void AtomicWriteValidated(string destination, string json)
    {
        var tmp = destination + ".tmp";
        using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.WriteThrough))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
        {
            writer.Write(json);
            writer.Flush();
            stream.Flush(true);
        }
        using (JsonDocument.Parse(File.ReadAllBytes(tmp))) { }
        ReplaceOrMove(tmp, destination);
    }

    private static void ReplaceOrMove(string tmp, string destination)
    {
        if (File.Exists(destination)) File.Replace(tmp, destination, destination + ".bak", true);
        else File.Move(tmp, destination);
    }
}
