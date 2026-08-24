using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MvSticky.Services;

public sealed class ExternalBackupService
{
    private static readonly string[] AdditionalFiles =
    {
        "deleted_notes.json", "settings.json", "browser_favorites.json", "browser_extensions.json",
        "browser_color_schemes.json", "custom_note_colors.txt", "custom_font_colors.txt", "ocr_settings.json"
    };

    public void Backup(string backupDirectory, int retentionCount, string dataDirectory, bool createHistory)
    {
        if (string.IsNullOrWhiteSpace(backupDirectory))
            throw new ArgumentException("バックアップ先が設定されていません。", nameof(backupDirectory));

        var notesSource = Path.Combine(dataDirectory, "notes.json");
        if (!File.Exists(notesSource))
            throw new FileNotFoundException("ローカルの notes.json が見つかりません。", notesSource);

        var latestDir = Path.Combine(backupDirectory, "latest");
        var historyDir = Path.Combine(backupDirectory, "history");
        Directory.CreateDirectory(latestDir);
        Directory.CreateDirectory(historyDir);

        AtomicCopyValidatedJson(notesSource, Path.Combine(latestDir, "notes.json"));
        foreach (var name in AdditionalFiles)
        {
            var source = Path.Combine(dataDirectory, name);
            if (!File.Exists(source)) continue;
            AtomicCopy(source, Path.Combine(latestDir, name));
        }

        if (createHistory)
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            AtomicCopyValidatedJson(notesSource, Path.Combine(historyDir, $"notes_{stamp}.json"));
            var keep = Math.Max(1, retentionCount);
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

    private static void AtomicCopyValidatedJson(string source, string destination)
    {
        var tmp = destination + ".tmp";
        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.WriteThrough))
        {
            input.CopyTo(output);
            output.Flush(true);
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
