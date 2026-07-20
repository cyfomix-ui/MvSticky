using System;
using System.Linq;
using Microsoft.Win32;
using System.Diagnostics;

namespace MvSticky.Services;

public static class ShellContextMenuService
{
    private const string MenuName = "MvStickyNewNote";
    private static readonly string[] MenuKeys =
    {
        @"Software\Classes\DesktopBackground\Shell\" + MenuName,
        @"Software\Classes\Directory\Background\shell\" + MenuName
    };

    public static void RegisterDesktopMenu()
    {
        var exe = Environment.ProcessPath
                  ?? Process.GetCurrentProcess().MainModule?.FileName
                  ?? throw new InvalidOperationException("実行ファイルのパスを取得できませんでした。");

        foreach (var keyPath in MenuKeys)
        {
            using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
            if (key is null) continue;

            key.SetValue("", "MvSticky 新規付箋");
            key.SetValue("MUIVerb", "MvSticky 新規付箋");
            key.SetValue("Icon", exe);
            key.SetValue("Position", "Top");

            using var command = key.CreateSubKey("command", writable: true);
            command?.SetValue("", $"\"{exe}\" --new-note");
        }
    }

    public static void UnregisterDesktopMenu()
    {
        foreach (var keyPath in MenuKeys)
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
            }
            catch
            {
                // HKCU配下なので通常は失敗しないが、壊れたキーなどは無視してアプリ継続。
            }
        }
    }

    public static bool IsRegistered()
    {
        return MenuKeys.Any(path => Registry.CurrentUser.OpenSubKey(path) is not null);
    }
}
