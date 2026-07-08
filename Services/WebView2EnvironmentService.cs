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
