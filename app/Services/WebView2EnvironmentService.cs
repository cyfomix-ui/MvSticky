using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace MvSticky.Services;

public static class WebView2EnvironmentService
{
    private static Task<CoreWebView2Environment>? _environmentTask;

    public static string UserDataFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MvSticky",
        "WebView2UserData");

    public static bool BrowserExtensionsRequested { get; private set; }

    /// <summary>
    /// WebView2 controls that initialize themselves before GetEnvironmentAsync is called
    /// must still use the AppData profile instead of creating MvSticky.exe.WebView2
    /// beside the executable. Call this before WPF startup creates any controls.
    /// </summary>
    public static void ConfigureProcessUserDataFolder()
    {
        Directory.CreateDirectory(UserDataFolder);
        Environment.SetEnvironmentVariable(
            "WEBVIEW2_USER_DATA_FOLDER",
            UserDataFolder,
            EnvironmentVariableTarget.Process);

        RemoveLegacyExecutableFolder();
    }

    private static void RemoveLegacyExecutableFolder()
    {
        try
        {
            var executablePath = Environment.ProcessPath;
            var executableDirectory = string.IsNullOrWhiteSpace(executablePath)
                ? AppContext.BaseDirectory
                : Path.GetDirectoryName(executablePath);
            if (string.IsNullOrWhiteSpace(executableDirectory)) return;

            var executableName = string.IsNullOrWhiteSpace(executablePath)
                ? "MvSticky.exe"
                : Path.GetFileName(executablePath);
            var legacyFolder = Path.Combine(executableDirectory, executableName + ".WebView2");
            if (string.Equals(
                    Path.GetFullPath(legacyFolder).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(UserDataFolder).TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (Directory.Exists(legacyFolder))
            {
                Directory.Delete(legacyFolder, recursive: true);
            }
        }
        catch
        {
            // A stale folder can remain temporarily if an old WebView2 process still owns files.
            // The process-level override still prevents new data from being written there.
        }
    }

    public static Task<CoreWebView2Environment> GetEnvironmentAsync()
    {
        return _environmentTask ??= CreateEnvironmentAsync();
    }

    private static async Task<CoreWebView2Environment> CreateEnvironmentAsync()
    {
        Directory.CreateDirectory(UserDataFolder);
        var options = new CoreWebView2EnvironmentOptions();
        BrowserExtensionsRequested = TrySetBrowserExtensionsEnabled(options);
        return await CoreWebView2Environment.CreateAsync(null, UserDataFolder, options);
    }

    private static bool TrySetBrowserExtensionsEnabled(CoreWebView2EnvironmentOptions options)
    {
        try
        {
            var prop = typeof(CoreWebView2EnvironmentOptions).GetProperty(
                "AreBrowserExtensionsEnabled",
                BindingFlags.Instance | BindingFlags.Public);
            if (prop is not null && prop.CanWrite)
            {
                prop.SetValue(options, true);
                return true;
            }
        }
        catch
        {
        }

        return false;
    }
}
