using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace MvSticky.Services;

public enum HelpDocumentTopic
{
    Features,
    Usage
}

public static class HelpDocumentService
{
    private const string HelpDirectoryName = "Help";

    public static string PackagedHelpDirectory => Path.Combine(AppContext.BaseDirectory, HelpDirectoryName);

    public static int InstallFromFolder(string sourceDirectory)
    {
        if (string.IsNullOrWhiteSpace(sourceDirectory) || !Directory.Exists(sourceDirectory))
        {
            throw new DirectoryNotFoundException(sourceDirectory);
        }

        var sourceFullPath = Path.GetFullPath(sourceDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var destinationFullPath = Path.GetFullPath(PackagedHelpDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(sourceFullPath, destinationFullPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(UiText.T(
                "選択フォルダは現在のHelpフォルダと同じです。",
                "The selected folder is the current Help folder."));
        }

        Directory.CreateDirectory(destinationFullPath);
        var copied = 0;
        foreach (var sourceFile in Directory.EnumerateFiles(sourceFullPath, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceFullPath, sourceFile);
            if (relative.StartsWith("..", StringComparison.Ordinal))
            {
                continue;
            }

            var destinationFile = Path.Combine(destinationFullPath, relative);
            var destinationDirectory = Path.GetDirectoryName(destinationFile);
            if (!string.IsNullOrWhiteSpace(destinationDirectory))
            {
                Directory.CreateDirectory(destinationDirectory);
            }

            File.Copy(sourceFile, destinationFile, overwrite: true);
            copied++;
        }

        if (copied == 0)
        {
            throw new InvalidOperationException(UiText.T(
                "選択フォルダにコピーできるHelpファイルがありません。",
                "The selected folder does not contain any Help files to copy."));
        }

        return copied;
    }

    public static void Open(HelpDocumentTopic topic)
    {
        var path = ResolveHelpFile(topic);
        Process.Start(new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true
        });
    }

    private static string ResolveHelpFile(HelpDocumentTopic topic)
    {
        var language = UiText.UseJapanese ? "ja" : "en";
        var fileName = topic switch
        {
            HelpDocumentTopic.Features => $"MvStickyFeatures.{language}.html",
            HelpDocumentTopic.Usage => $"MvStickyUsage.{language}.html",
            _ => $"MvStickyUsage.{language}.html"
        };

        var packagedPath = Path.Combine(AppContext.BaseDirectory, HelpDirectoryName, fileName);
        if (File.Exists(packagedPath))
        {
            return packagedPath;
        }

        var userHelpDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MvSticky",
            HelpDirectoryName);
        Directory.CreateDirectory(userHelpDirectory);

        var userPath = Path.Combine(userHelpDirectory, fileName);
        if (!File.Exists(userPath))
        {
            File.WriteAllText(userPath, CreateFallbackHtml(topic), Encoding.UTF8);
        }

        return userPath;
    }

    private static string CreateFallbackHtml(HelpDocumentTopic topic)
    {
        var title = topic == HelpDocumentTopic.Features
            ? UiText.T("MvStickyでできること", "What MvSticky Can Do")
            : UiText.T("MvStickyの使い方", "How to Use MvSticky");

        var body = topic == HelpDocumentTopic.Features
            ? UiText.T(
                "付箋、メディア添付、付箋内ブラウザ、アラーム、検索、削除履歴、WebView2拡張機能などを利用できます。",
                "You can use sticky notes, media attachments, inline browser panels, reminders, search, deleted-note history, and WebView2 extensions.")
            : UiText.T(
                "トレイメニュー、右クリックメニュー、マウス操作、キーボードショートカットから操作できます。",
                "Use the tray menu, context menus, mouse actions, and keyboard shortcuts to operate MvSticky.");

        return "<!doctype html><html><head><meta charset=\"utf-8\"><title>" + Escape(title) + "</title>" +
               "<style>body{font-family:'Segoe UI','Yu Gothic UI',sans-serif;background:#101218;color:#f5f7fb;line-height:1.7;margin:40px}h1{color:#9ee8c9}.card{background:#181b24;border:1px solid #3a4052;border-radius:14px;padding:20px}</style>" +
               "</head><body><h1>" + Escape(title) + "</h1><div class=\"card\"><p>" + Escape(body) + "</p></div></body></html>";
    }

    private static string Escape(string value)
    {
        return value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal);
    }
}
