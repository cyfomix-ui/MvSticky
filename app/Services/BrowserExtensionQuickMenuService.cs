using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Web.WebView2.Wpf;
using MvSticky.Models;
using MvSticky.Windows;

namespace MvSticky.Services;

public static class BrowserExtensionQuickMenuService
{
    public static async Task ShowAsync(
        FrameworkElement placementTarget,
        Func<WebView2?> getBrowser,
        Window owner,
        Action openManager,
        Func<Task<string>> diagnoseImages,
        Func<Task> reloadBrokenImages,
        Func<Task> reloadPage,
        Func<string> getCurrentUrl,
        Func<Task> applySchemeAndReload,
        Action updateSchemeLabel)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = placementTarget,
            Placement = PlacementMode.MousePoint,
            StaysOpen = false,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(32, 33, 36)),
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 245, 245)),
            BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(80, 84, 94)),
            BorderThickness = new Thickness(1),
            FontFamily = new System.Windows.Media.FontFamily("Yu Gothic UI"),
            FontSize = 16,
            Padding = new Thickness(2)
        };

        var browser = getBrowser();
        if (browser is null)
        {
            menu.Items.Add(new MenuItem { Header = UiText.T("ブラウザがまだ作成されていません", "Browser has not been created yet"), IsEnabled = false });
            AddColorSchemeItems(menu, getCurrentUrl, applySchemeAndReload, updateSchemeLabel);
            AddCommonItems(menu, owner, openManager, diagnoseImages, reloadBrokenImages, reloadPage);
            AddMenuTitle(menu, UiText.T("MvSticky ブラウザ拡張機能", "MvSticky Browser Extensions"));
            menu.IsOpen = true;
            return;
        }

        try
        {
            await browser.EnsureCoreWebView2Async(await WebView2EnvironmentService.GetEnvironmentAsync());
            var extensions = await GetExtensionsAsync(browser);
            var store = new BrowserExtensionStore();
            var saved = store.Load();

            if (extensions.Count == 0)
            {
                menu.Items.Add(new MenuItem { Header = UiText.T("インストール済み拡張機能なし", "No installed extensions"), IsEnabled = false });
            }
            else
            {
                foreach (var extension in extensions.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    var root = new MenuItem
                    {
                        Header = $"{(extension.IsEnabled == true ? "✓" : "○")} {extension.Name}",
                        ToolTip = extension.Id
                    };

                    var folders = FindManifestFolders(extension, saved);
                    var options = ReadManifestPage(folders, "options");
                    var popup = ReadManifestPage(folders, "popup");

                    var preferred = !string.IsNullOrWhiteSpace(options) ? options : popup;
                    var direct = new MenuItem
                    {
                        Header = !string.IsNullOrWhiteSpace(options)
                            ? UiText.T("設定を開く", "Open settings")
                            : !string.IsNullOrWhiteSpace(popup)
                                ? UiText.T("ポップアップを開く", "Open popup")
                                : UiText.T("設定ページなし", "No settings page"),
                        IsEnabled = !string.IsNullOrWhiteSpace(preferred) && !string.IsNullOrWhiteSpace(extension.Id)
                    };
                    direct.Click += (_, _) => OpenExtensionPage(owner, extension, preferred, !string.IsNullOrWhiteSpace(options));
                    root.Items.Add(direct);

                    if (!string.IsNullOrWhiteSpace(options) && !string.IsNullOrWhiteSpace(popup))
                    {
                        var popupItem = new MenuItem { Header = UiText.T("ポップアップを開く", "Open popup") };
                        popupItem.Click += (_, _) => OpenExtensionPage(owner, extension, popup, false);
                        root.Items.Add(popupItem);
                    }

                    var toggle = new MenuItem
                    {
                        Header = extension.IsEnabled == true
                            ? UiText.T("無効にして再読込", "Disable and reload")
                            : UiText.T("有効にして再読込", "Enable and reload"),
                        IsEnabled = extension.ExtensionObject is not null
                    };
                    toggle.Click += async (_, _) =>
                    {
                        if (await SetEnabledAsync(extension.ExtensionObject, extension.IsEnabled != true))
                        {
                            await reloadPage();
                        }
                    };
                    root.Items.Add(toggle);

                    menu.Items.Add(root);
                }
            }
        }
        catch (Exception ex)
        {
            menu.Items.Add(new MenuItem
            {
                Header = UiText.T("拡張機能一覧の取得に失敗: ", "Failed to load extensions: ") + ex.Message,
                IsEnabled = false
            });
        }

        AddColorSchemeItems(menu, getCurrentUrl, applySchemeAndReload, updateSchemeLabel);
        AddCommonItems(menu, owner, openManager, diagnoseImages, reloadBrokenImages, reloadPage);
        AddMenuTitle(menu, UiText.T("MvSticky ブラウザ拡張機能", "MvSticky Browser Extensions"));
        menu.IsOpen = true;
    }

    private static void AddMenuTitle(ContextMenu menu, string title)
    {
        menu.Items.Insert(0, new MenuItem { Header = title, IsEnabled = false, FontWeight = FontWeights.Bold });
        menu.Items.Insert(1, new Separator());
    }

    private static void AddColorSchemeItems(
        ContextMenu menu,
        Func<string> getCurrentUrl,
        Func<Task> applySchemeAndReload,
        Action updateSchemeLabel)
    {
        menu.Items.Add(new Separator());

        var currentUrl = getCurrentUrl();
        var host = BrowserColorSchemeStore.NormalizeHost(currentUrl);
        var siteMode = BrowserColorSchemeStore.GetSiteMode(currentUrl);
        var effective = BrowserColorSchemeStore.GetEffectiveMode(currentUrl);

        var siteRoot = new MenuItem
        {
            Header = string.IsNullOrWhiteSpace(host)
                ? UiText.T("WebView2配色（現在サイト）", "WebView2 color scheme (current site)")
                : UiText.T($"WebView2配色（{host}）", $"WebView2 color scheme ({host})")
        };

        foreach (var mode in new[] { BrowserColorSchemeMode.Auto, BrowserColorSchemeMode.Light, BrowserColorSchemeMode.Dark })
        {
            var captured = mode;
            var item = new MenuItem
            {
                Header = ModeLabel(mode),
                IsCheckable = true,
                IsChecked = siteMode.HasValue && siteMode.Value == mode,
                IsEnabled = !string.IsNullOrWhiteSpace(host)
            };
            item.Click += async (_, _) =>
            {
                if (BrowserColorSchemeStore.SetSiteMode(getCurrentUrl(), captured))
                {
                    updateSchemeLabel();
                    await applySchemeAndReload();
                }
            };
            siteRoot.Items.Add(item);
        }

        var clear = new MenuItem
        {
            Header = UiText.T($"サイト別設定を解除（既定: {ModeLabel(BrowserColorSchemeStore.GetDefaultMode())}）",
                              $"Clear site override (default: {ModeLabel(BrowserColorSchemeStore.GetDefaultMode())})"),
            IsEnabled = siteMode.HasValue
        };
        clear.Click += async (_, _) =>
        {
            if (BrowserColorSchemeStore.RemoveSiteMode(getCurrentUrl()))
            {
                updateSchemeLabel();
                await applySchemeAndReload();
            }
        };
        siteRoot.Items.Add(new Separator());
        siteRoot.Items.Add(clear);
        menu.Items.Add(siteRoot);

        var defaultRoot = new MenuItem
        {
            Header = UiText.T($"WebView2既定配色: {ModeLabel(BrowserColorSchemeStore.GetDefaultMode())}",
                              $"Default WebView2 scheme: {ModeLabel(BrowserColorSchemeStore.GetDefaultMode())}")
        };
        foreach (var mode in new[] { BrowserColorSchemeMode.Auto, BrowserColorSchemeMode.Light, BrowserColorSchemeMode.Dark })
        {
            var captured = mode;
            var item = new MenuItem
            {
                Header = ModeLabel(mode),
                IsCheckable = true,
                IsChecked = BrowserColorSchemeStore.GetDefaultMode() == mode
            };
            item.Click += async (_, _) =>
            {
                BrowserColorSchemeStore.SetDefaultMode(captured);
                updateSchemeLabel();
                await applySchemeAndReload();
            };
            defaultRoot.Items.Add(item);
        }
        menu.Items.Add(defaultRoot);

        menu.Items.Add(new MenuItem
        {
            Header = UiText.T($"現在の有効設定: {ModeLabel(effective)}", $"Effective setting: {ModeLabel(effective)}"),
            IsEnabled = false
        });
    }

    private static string ModeLabel(BrowserColorSchemeMode mode) => mode switch
    {
        BrowserColorSchemeMode.Dark => UiText.T("🌙 ダーク", "🌙 Dark"),
        BrowserColorSchemeMode.Light => UiText.T("☀ ライト", "☀ Light"),
        _ => UiText.T("◐ 自動", "◐ Auto")
    };

    private static void AddCommonItems(
        ContextMenu menu,
        Window owner,
        Action openManager,
        Func<Task<string>> diagnoseImages,
        Func<Task> reloadBrokenImages,
        Func<Task> reloadPage)
    {
        menu.Items.Add(new Separator());

        var diagnose = new MenuItem { Header = UiText.T("画像読み込みを診断", "Diagnose image loading") };
        diagnose.Click += async (_, _) =>
        {
            var result = await diagnoseImages();
            MessageBox.Show(owner, result, "MvSticky WebView2", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        menu.Items.Add(diagnose);

        var retry = new MenuItem { Header = UiText.T("未表示画像を再読込", "Reload missing images") };
        retry.Click += async (_, _) => await reloadBrokenImages();
        menu.Items.Add(retry);

        var reload = new MenuItem { Header = UiText.T("ページを再読込", "Reload page") };
        reload.Click += async (_, _) => await reloadPage();
        menu.Items.Add(reload);

        menu.Items.Add(new Separator());
        var manager = new MenuItem { Header = UiText.T("拡張機能管理を開く", "Open extension manager") };
        manager.Click += (_, _) => openManager();
        menu.Items.Add(manager);
    }

    private static void OpenExtensionPage(Window owner, QuickExtension extension, string relative, bool options)
    {
        if (string.IsNullOrWhiteSpace(extension.Id) || string.IsNullOrWhiteSpace(relative)) return;
        var url = $"chrome-extension://{extension.Id}/{relative.TrimStart('/')}";
        var page = new BrowserExtensionPageWindow(
            extension.Name + " - " + (options ? UiText.T("設定", "Settings") : UiText.T("ポップアップ", "Popup")),
            url)
        {
            Owner = owner
        };
        page.Show();
    }

    private static async Task<List<QuickExtension>> GetExtensionsAsync(WebView2 browser)
    {
        var list = new List<QuickExtension>();
        var profile = browser.CoreWebView2.Profile;
        var method = profile.GetType().GetMethod("GetBrowserExtensionsAsync", Type.EmptyTypes);
        if (method is null) return list;
        var result = method.Invoke(profile, Array.Empty<object>());
        if (result is not Task task) return list;
        await task;
        var values = task.GetType().GetProperty("Result")?.GetValue(task) as IEnumerable;
        if (values is null) return list;

        foreach (var value in values)
        {
            if (value is null) continue;
            var type = value.GetType();
            list.Add(new QuickExtension
            {
                ExtensionObject = value,
                Id = GetString(type, value, "Id"),
                Name = GetString(type, value, "Name"),
                IsEnabled = GetBool(type, value, "IsEnabled")
            });
        }
        return list;
    }

    private static async Task<bool> SetEnabledAsync(object? extension, bool enabled)
    {
        if (extension is null) return false;
        try
        {
            var method = extension.GetType().GetMethod("EnableAsync", new[] { typeof(bool) })
                ?? extension.GetType().GetMethod("SetIsEnabledAsync", new[] { typeof(bool) });
            if (method is null) return false;
            var result = method.Invoke(extension, new object[] { enabled });
            if (result is Task task) await task;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static List<string> FindManifestFolders(QuickExtension extension, IReadOnlyList<BrowserExtensionRecord> saved)
    {
        var folders = new List<string>();
        foreach (var record in saved)
        {
            var recordId = string.IsNullOrWhiteSpace(record.ExtensionId)
                ? BrowserExtensionStore.TryInferExtensionIdFromFolder(record.FolderPath)
                : record.ExtensionId;
            if ((!string.IsNullOrWhiteSpace(extension.Id) && string.Equals(recordId, extension.Id, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrWhiteSpace(extension.Name) && string.Equals(record.Name, extension.Name, StringComparison.OrdinalIgnoreCase)))
            {
                if (!string.IsNullOrWhiteSpace(record.FolderPath)) folders.Add(record.FolderPath);
                if (!string.IsNullOrWhiteSpace(record.WebViewFolderPath)) folders.Add(record.WebViewFolderPath);
            }
        }

        try
        {
            var root = WebView2EnvironmentService.UserDataFolder;
            if (Directory.Exists(root) && !string.IsNullOrWhiteSpace(extension.Id))
            {
                foreach (var manifest in Directory.EnumerateFiles(root, "manifest.json", SearchOption.AllDirectories))
                {
                    var folder = Path.GetDirectoryName(manifest);
                    if (!string.IsNullOrWhiteSpace(folder) && folder.IndexOf(extension.Id, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        folders.Add(folder);
                    }
                }
            }
        }
        catch
        {
        }

        return folders.Where(x => !string.IsNullOrWhiteSpace(x) && File.Exists(Path.Combine(x, "manifest.json")))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string ReadManifestPage(IEnumerable<string> folders, string kind)
    {
        foreach (var folder in folders)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json")));
                var root = doc.RootElement;
                if (kind == "options")
                {
                    if (root.TryGetProperty("options_page", out var page) && page.ValueKind == JsonValueKind.String) return page.GetString() ?? string.Empty;
                    if (root.TryGetProperty("options_ui", out var ui) && ui.ValueKind == JsonValueKind.Object
                        && ui.TryGetProperty("page", out var uiPage) && uiPage.ValueKind == JsonValueKind.String) return uiPage.GetString() ?? string.Empty;
                }
                else
                {
                    foreach (var key in new[] { "action", "browser_action", "page_action" })
                    {
                        if (root.TryGetProperty(key, out var action) && action.ValueKind == JsonValueKind.Object
                            && action.TryGetProperty("default_popup", out var popup) && popup.ValueKind == JsonValueKind.String)
                        {
                            return popup.GetString() ?? string.Empty;
                        }
                    }
                }
            }
            catch
            {
            }
        }
        return string.Empty;
    }

    private static string GetString(Type type, object value, string name)
    {
        try { return type.GetProperty(name)?.GetValue(value)?.ToString() ?? string.Empty; }
        catch { return string.Empty; }
    }

    private static bool? GetBool(Type type, object value, string name)
    {
        try
        {
            var propertyValue = type.GetProperty(name)?.GetValue(value);
            return propertyValue is bool b ? b : null;
        }
        catch { return null; }
    }

    private sealed class QuickExtension
    {
        public object? ExtensionObject { get; init; }
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public bool? IsEnabled { get; init; }
    }
}
