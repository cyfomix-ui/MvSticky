using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace MvSticky.Services;

public enum BrowserColorSchemeMode
{
    Auto,
    Light,
    Dark
}

public sealed class BrowserColorSchemeSettings
{
    public BrowserColorSchemeMode DefaultMode { get; set; } = BrowserColorSchemeMode.Dark;
    public Dictionary<string, BrowserColorSchemeMode> SiteModes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class BrowserColorSchemeStore
{
    private static readonly object Sync = new();
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MvSticky",
        "browser_color_schemes.json");

    private static BrowserColorSchemeSettings? _cache;

    public static BrowserColorSchemeSettings Load()
    {
        lock (Sync)
        {
            if (_cache is not null) return _cache;
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var json = File.ReadAllText(SettingsPath);
                    _cache = JsonSerializer.Deserialize<BrowserColorSchemeSettings>(json) ?? new BrowserColorSchemeSettings();
                    _cache.SiteModes = new Dictionary<string, BrowserColorSchemeMode>(_cache.SiteModes, StringComparer.OrdinalIgnoreCase);
                    return _cache;
                }
            }
            catch { }

            _cache = new BrowserColorSchemeSettings();
            return _cache;
        }
    }

    public static BrowserColorSchemeMode GetDefaultMode() => Load().DefaultMode;

    public static BrowserColorSchemeMode GetEffectiveMode(string? url)
    {
        var settings = Load();
        var host = NormalizeHost(url);
        if (!string.IsNullOrWhiteSpace(host) && settings.SiteModes.TryGetValue(host, out var mode))
        {
            return mode;
        }
        return settings.DefaultMode;
    }

    public static BrowserColorSchemeMode? GetSiteMode(string? url)
    {
        var settings = Load();
        var host = NormalizeHost(url);
        return !string.IsNullOrWhiteSpace(host) && settings.SiteModes.TryGetValue(host, out var mode) ? mode : null;
    }

    public static void SetDefaultMode(BrowserColorSchemeMode mode)
    {
        var settings = Load();
        settings.DefaultMode = mode;
        Save(settings);
    }

    public static bool SetSiteMode(string? url, BrowserColorSchemeMode mode)
    {
        var host = NormalizeHost(url);
        if (string.IsNullOrWhiteSpace(host)) return false;
        var settings = Load();
        settings.SiteModes[host] = mode;
        Save(settings);
        return true;
    }

    public static bool RemoveSiteMode(string? url)
    {
        var host = NormalizeHost(url);
        if (string.IsNullOrWhiteSpace(host)) return false;
        var settings = Load();
        var removed = settings.SiteModes.Remove(host);
        if (removed) Save(settings);
        return removed;
    }

    public static string NormalizeHost(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return string.Empty;
        var host = uri.Host.Trim().TrimEnd('.').ToLowerInvariant();
        return host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
    }

    public static async Task ApplyAsync(WebView2 browser, string? url)
    {
        if (browser.CoreWebView2 is null) return;
        var mode = GetEffectiveMode(url);
        // Profiles are shared by all notes. Keep their base scheme automatic and
        // override the page media feature per WebView so different sites cannot
        // change each other's appearance (including thumbnail captures).
        browser.CoreWebView2.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Auto;
        var features = mode == BrowserColorSchemeMode.Auto
            ? Array.Empty<object>()
            : new object[] { new { name = "prefers-color-scheme", value = mode == BrowserColorSchemeMode.Dark ? "dark" : "light" } };
        await browser.CoreWebView2.CallDevToolsProtocolMethodAsync(
            "Emulation.setEmulatedMedia", JsonSerializer.Serialize(new { features }));
    }

    public static string GetDisplayText(string? url, bool compact = false)
    {
        var mode = GetEffectiveMode(url);
        return mode switch
        {
            BrowserColorSchemeMode.Dark => compact ? "🌙D" : "🌙Dark",
            BrowserColorSchemeMode.Light => compact ? "☀L" : "☀Light",
            _ => compact ? "◐A" : "◐Auto"
        };
    }

    private static void Save(BrowserColorSchemeSettings settings)
    {
        lock (Sync)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
                _cache = settings;
            }
            catch { }
        }
    }
}
