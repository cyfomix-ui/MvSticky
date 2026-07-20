using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Wpf;
using MvSticky.Models;
using MvSticky.Services;
using WinFormsDialogResult = System.Windows.Forms.DialogResult;
using WinFormsFolderBrowserDialog = System.Windows.Forms.FolderBrowserDialog;

namespace MvSticky.Windows;

public sealed class BrowserExtensionManagerWindow : Window
{
    private readonly Func<WebView2?> _getBrowser;
    private readonly Action<string>? _navigateInBrowser;
    private readonly BrowserExtensionStore _store = new();
    private readonly TextBlock _status;
    private readonly ListBox _list;

    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(24, 24, 28));
    private static readonly Brush PanelBackground = new SolidColorBrush(Color.FromRgb(34, 35, 42));
    private static readonly Brush PanelBorder = new SolidColorBrush(Color.FromRgb(86, 88, 104));
    private static readonly Brush MainForeground = new SolidColorBrush(Color.FromRgb(238, 238, 242));
    private static readonly Brush SubForeground = new SolidColorBrush(Color.FromRgb(180, 184, 198));

    public BrowserExtensionManagerWindow(Func<WebView2?> getBrowser, Action<string>? navigateInBrowser = null)
    {
        _getBrowser = getBrowser;
        _navigateInBrowser = navigateInBrowser;

        Title = "MvSticky WebView2 拡張機能";
        Width = 760;
        Height = 560;
        MinWidth = 640;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = WindowBackground;
        Foreground = MainForeground;

        var root = new Grid { Margin = new Thickness(14), Background = WindowBackground };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        root.Children.Add(new TextBlock
        {
            Text = "WebView2 拡張機能管理",
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Foreground = MainForeground,
            Margin = new Thickness(0, 0, 0, 8)
        });

        _status = new TextBlock
        {
            Text = "読み込み中...",
            Foreground = SubForeground,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        };
        Grid.SetRow(_status, 1);
        root.Children.Add(_status);

        _list = new ListBox
        {
            FontSize = 13,
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            Foreground = MainForeground,
            BorderBrush = PanelBorder,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(2)
        };
        _list.Resources[typeof(ScrollBar)] = CreateSlimScrollBarStyle();
        Grid.SetRow(_list, 2);
        root.Children.Add(_list);

        var footer = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        AddButton(footer, "Chrome Web Store", () => OpenChromeWebStore());
        AddButton(footer, "InstallHelp", () => OpenInstallHelp());
        AddButton(footer, "解凍済み拡張をInstall", async () => await InstallUnpackedAsync());
        AddButton(footer, "Install場所", () => ShowSelectedInstallLocations());
        AddButton(footer, "拡張機能を再適用", async () => await ReapplySavedExtensionsAsync());
        AddButton(footer, "設定", () => OpenSelectedExtensionPage(preferOptions: true));
        AddButton(footer, "ポップアップ", () => OpenSelectedExtensionPage(preferOptions: false));
        AddButton(footer, "すべて停止/再開", async () => await ToggleAllExtensionsAsync());
        AddButton(footer, "Uninstall", async () => await RemoveSelectedCoreAsync(fullDelete: false));
        AddButton(footer, "完全削除", async () => await RemoveSelectedCoreAsync(fullDelete: true));
        AddButton(footer, "有効/無効", async () => await ToggleSelectedAsync());
        AddButton(footer, "再読込", async () => await RefreshAsync());
        AddButton(footer, "閉じる", Close);
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = root;
        UiText.ApplyToWindow(this);
        Loaded += async (_, _) => await RefreshAsync();
    }

    private static Style CreateSlimScrollBarStyle()
    {
        var style = new Style(typeof(ScrollBar));
        var vertical = new Trigger { Property = ScrollBar.OrientationProperty, Value = Orientation.Vertical };
        vertical.Setters.Add(new Setter(FrameworkElement.WidthProperty, 8.0));
        style.Triggers.Add(vertical);
        return style;
    }

    private static void AddButton(Panel parent, string text, Action action)
    {
        var button = new Button
        {
            Content = UiText.Translate(text),
            Height = 32,
            MinWidth = 92,
            Margin = new Thickness(6, 0, 0, 6),
            Background = PanelBackground,
            Foreground = MainForeground,
            BorderBrush = PanelBorder
        };
        button.Click += (_, _) => action();
        parent.Children.Add(button);
    }

    private static void AddButton(Panel parent, string text, Func<Task> action)
    {
        AddButton(parent, text, () => { _ = action(); });
    }


    private ListBoxItem CreateExtensionListItem(ExtensionListItem item)
    {
        var card = new Grid { Margin = new Thickness(4), Background = PanelBackground };
        card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        UIElement iconElement;
        var iconPath = item.TryGetIconPath();
        if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(iconPath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                iconElement = new Image { Source = bitmap, Width = 32, Height = 32, Margin = new Thickness(6) };
            }
            catch
            {
                iconElement = CreateFallbackExtensionIcon();
            }
        }
        else
        {
            iconElement = CreateFallbackExtensionIcon();
        }
        Grid.SetColumn(iconElement, 0);
        card.Children.Add(iconElement);

        var text = new TextBlock
        {
            Text = item.Display,
            Foreground = MainForeground,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(4, 7, 8, 7)
        };
        Grid.SetColumn(text, 1);
        card.Children.Add(text);

        return new ListBoxItem
        {
            Tag = item,
            Content = card,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0)
        };
    }

    private static UIElement CreateFallbackExtensionIcon()
    {
        return new Border
        {
            Width = 32,
            Height = 32,
            Margin = new Thickness(6),
            CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(Color.FromRgb(74, 80, 104)),
            Child = new TextBlock
            {
                Text = "🧩",
                FontSize = 17,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
    }

    private static ExtensionListItem? GetExtensionItem(object? value)
        => value as ExtensionListItem ?? (value as ListBoxItem)?.Tag as ExtensionListItem;

    private ExtensionListItem? GetSelectedExtensionItem()
        => GetExtensionItem(_list.SelectedItem);

    private void OpenSelectedExtensionPage(bool preferOptions)
    {
        var item = GetSelectedExtensionItem();
        if (item is null) return;
        var relative = preferOptions ? item.TryGetOptionsPage() : item.TryGetPopupPage();
        if (string.IsNullOrWhiteSpace(relative))
        {
            MessageBox.Show(
                preferOptions
                    ? UiText.T("この拡張機能のmanifest.jsonには設定ページが定義されていません。", "This extension doesn't define an options page in manifest.json.")
                    : UiText.T("この拡張機能のmanifest.jsonにはポップアップページが定義されていません。", "This extension doesn't define a popup page in manifest.json."),
                "MvSticky", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (string.IsNullOrWhiteSpace(item.ExtensionId)) return;
        var url = $"chrome-extension://{item.ExtensionId}/{relative.TrimStart('/')}";
        var pageWindow = new BrowserExtensionPageWindow(
            preferOptions ? item.Name + " - " + UiText.T("設定", "Settings") : item.Name + " - " + UiText.T("ポップアップ", "Popup"),
            url)
        {
            Owner = this
        };
        pageWindow.Show();
        _status.Text = UiText.T("拡張機能ページを別ウィンドウで開きました。", "Opened the extension page in a separate window.");
    }

    private async Task ToggleAllExtensionsAsync()
    {
        var items = _list.Items.Cast<object>().Select(GetExtensionItem).Where(x => x?.ExtensionObject is not null).Cast<ExtensionListItem>().ToList();
        if (items.Count == 0) return;
        var anyEnabled = items.Any(x => x.IsEnabled == true);
        var target = !anyEnabled;
        var changed = 0;
        foreach (var item in items)
        {
            if (await TrySetExtensionEnabledAsync(item, target)) changed++;
        }
        var browser = await GetReadyBrowserAsync();
        try { browser?.CoreWebView2?.Reload(); } catch { }
        await RefreshAsync();
        _status.Text = UiText.T($"拡張機能 {changed}件を{(target ? "再開" : "停止")}しました。", $"{(target ? "Enabled" : "Disabled")} {changed} extension(s).");
    }

    private static async Task<bool> TrySetExtensionEnabledAsync(ExtensionListItem item, bool enabled)
    {
        if (item.ExtensionObject is null) return false;
        try
        {
            var method = item.ExtensionObject.GetType().GetMethod("EnableAsync", new[] { typeof(bool) });
            if (method is null) return false;
            var result = method.Invoke(item.ExtensionObject, new object[] { enabled });
            if (result is Task task) await task;
            return true;
        }
        catch { return false; }
    }

    private async Task<WebView2?> GetReadyBrowserAsync()
    {
        var browser = _getBrowser();
        if (browser is null)
        {
            _status.Text = UiText.T("付箋内ブラウザがまだ作成されていません。URLカードを一度表示してから試してください。", "The in-note browser has not been created yet. Open a URL card once and try again.");
            return null;
        }

        try
        {
            await browser.EnsureCoreWebView2Async(await WebView2EnvironmentService.GetEnvironmentAsync());
            return browser;
        }
        catch (Exception ex)
        {
            _status.Text = UiText.T("WebView2の初期化に失敗しました: ", "WebView2 initialization failed: ") + ex.Message;
            return null;
        }
    }

    private async Task RefreshAsync()
    {
        _list.Items.Clear();
        var browser = await GetReadyBrowserAsync();
        var saved = _store.Load();

        if (browser?.CoreWebView2?.Profile is not null)
        {
            var installed = await TryGetInstalledExtensionsAsync(browser, saved);
            foreach (var item in installed)
            {
                _list.Items.Add(CreateExtensionListItem(item));
            }
        }

        var installedIds = _list.Items.Cast<object>()
            .Select(GetExtensionItem)
            .Where(x => x is not null)
            .Select(x => x!.ExtensionId)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var record in saved)
        {
            var id = string.IsNullOrWhiteSpace(record.ExtensionId)
                ? BrowserExtensionStore.TryInferExtensionIdFromFolder(record.FolderPath)
                : record.ExtensionId;
            if (!string.IsNullOrWhiteSpace(id) && installedIds.Contains(id))
            {
                continue;
            }

            _list.Items.Add(CreateExtensionListItem(ExtensionListItem.FromRecord(record)));
        }

        _status.Text = BuildStatusText(browser, saved.Count);
    }

    private string BuildStatusText(WebView2? browser, int savedCount)
    {
        var enabledRequested = WebView2EnvironmentService.BrowserExtensionsRequested
            ? UiText.T("拡張機能有効オプション: ON", "Extension option: ON")
            : UiText.T("拡張機能有効オプション: SDK/Runtime側で未確認", "Extension option: not confirmed by SDK/Runtime");

        var api = browser?.CoreWebView2?.Profile is null
            ? UiText.T("WebView2: 未初期化", "WebView2: not initialized")
            : UiText.T("WebView2: 初期化済み", "WebView2: initialized");

        return UiText.T($"{api} / {enabledRequested} / 保存済みInstall元 {savedCount}件\n", $"{api} / {enabledRequested} / saved install sources: {savedCount}\n") +
               UiText.T("注意: WebView2の標準APIでInstallできるのは、manifest.jsonを含む解凍済み拡張フォルダです。Chrome Web Storeは参照用に開きます。", "Note: WebView2 can install unpacked extension folders that contain manifest.json. Chrome Web Store is opened for reference only.") +
               "\n" + UiText.T("WebView2保存先: ", "WebView2 user data: ") + WebView2EnvironmentService.UserDataFolder +
               "\n" + UiText.T("Install元管理JSON: ", "Install source JSON: ") + _store.StoreFilePath;
    }

    private void OpenChromeWebStore()
    {
        const string store = "https://chromewebstore.google.com/";
        if (OpenExternalBrowserUrl("chrome", store))
        {
            _status.Text = UiText.T("Chrome Web Storeを外部Chromeで開きました。付箋内ブラウザの表示URLは変更しません。", "Opened Chrome Web Store in external Chrome. The in-note browser URL was not changed.");
            return;
        }

        if (OpenExternalBrowserUrl("edge", store))
        {
            _status.Text = UiText.T("Chrome Web Storeを外部Edgeで開きました。付箋内ブラウザの表示URLは変更しません。", "Opened Chrome Web Store in external Edge. The in-note browser URL was not changed.");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(store) { UseShellExecute = true });
            _status.Text = UiText.T("Chrome Web Storeを外部既定ブラウザで開きました。", "Opened Chrome Web Store in the external default browser.");
        }
        catch
        {
            _status.Text = UiText.T("Chrome Web Storeを外部ブラウザで開けませんでした。", "Could not open Chrome Web Store in an external browser.");
        }
    }

    private static bool OpenExternalBrowserUrl(string browser, string url)
    {
        var exe = FindBrowserExecutable(browser);
        if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "--new-window \"" + url + "\"",
                    UseShellExecute = false
                });
                return true;
            }
            catch
            {
            }
        }

        var command = string.Equals(browser, "edge", StringComparison.OrdinalIgnoreCase) ? "msedge.exe" : "chrome.exe";
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = command,
                Arguments = "--new-window \"" + url + "\"",
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string? FindBrowserExecutable(string browser)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        var candidates = string.Equals(browser, "edge", StringComparison.OrdinalIgnoreCase)
            ? new[]
            {
                Path.Combine(programFiles, "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(programFilesX86, "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(local, "Microsoft", "Edge", "Application", "msedge.exe")
            }
            : new[]
            {
                Path.Combine(programFiles, "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(programFilesX86, "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(local, "Google", "Chrome", "Application", "chrome.exe")
            };

        return candidates.FirstOrDefault(File.Exists);
    }

    private void OpenInstallHelp()
    {
        var window = new BrowserExtensionInstallHelpWindow
        {
            Owner = this
        };
        window.Show();
    }

    private async Task InstallUnpackedAsync()
    {
        using var dialog = new WinFormsFolderBrowserDialog
        {
            Description = UiText.T("manifest.jsonを含む解凍済み拡張機能フォルダを選択してください", "Select an unpacked extension folder that contains manifest.json")
        };

        if (dialog.ShowDialog() != WinFormsDialogResult.OK) return;
        var folder = dialog.SelectedPath;
        if (string.IsNullOrWhiteSpace(folder) || !File.Exists(Path.Combine(folder, "manifest.json")))
        {
            MessageBox.Show(UiText.T("選択フォルダに manifest.json がありません。", "The selected folder does not contain manifest.json."), "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var browser = await GetReadyBrowserAsync();
        if (browser?.CoreWebView2?.Profile is null) return;

        try
        {
            var method = browser.CoreWebView2.Profile.GetType().GetMethod("AddBrowserExtensionAsync", new[] { typeof(string) });
            if (method is null)
            {
                MessageBox.Show(UiText.T("現在のWebView2 SDK/Runtimeでは AddBrowserExtensionAsync が見つかりません。", "AddBrowserExtensionAsync was not found in the current WebView2 SDK/Runtime."), "MvSticky", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            object? extensionObject = null;
            var result = method.Invoke(browser.CoreWebView2.Profile, new object[] { folder });
            if (result is Task task)
            {
                await task;
                extensionObject = task.GetType().GetProperty("Result")?.GetValue(task);
            }

            var extensionId = GetExtensionString(extensionObject, "Id");
            if (string.IsNullOrWhiteSpace(extensionId))
            {
                extensionId = BrowserExtensionStore.TryInferExtensionIdFromFolder(folder);
            }

            var extensionName = GetExtensionString(extensionObject, "Name");
            if (string.IsNullOrWhiteSpace(extensionName))
            {
                extensionName = ReadManifestName(folder);
            }
            if (string.IsNullOrWhiteSpace(extensionName))
            {
                extensionName = Path.GetFileName(folder);
            }

            var webViewFolder = FindWebViewExtensionFolders(extensionId).FirstOrDefault() ?? string.Empty;
            _store.Add(folder, extensionName, extensionId, webViewFolder);
            BrowserExtensionRuntimeService.ResetInstallAttemptCache();
            await BrowserExtensionRuntimeService.EnsureSavedExtensionsInstalledAsync(browser.CoreWebView2.Profile);
            browser.CoreWebView2.Reload();
            _status.Text = UiText.T("Installしました。現在のブラウザへ再適用してReloadしました: ", "Installed. Reapplied to the current browser and reloaded: ") + folder;
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(UiText.T("Installに失敗しました。\n", "Install failed.\n") + Unwrap(ex).Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task ReapplySavedExtensionsAsync()
    {
        var browser = await GetReadyBrowserAsync();
        if (browser?.CoreWebView2?.Profile is null) return;

        try
        {
            BrowserExtensionRuntimeService.ResetInstallAttemptCache();
            var count = await BrowserExtensionRuntimeService.EnsureSavedExtensionsInstalledAsync(browser.CoreWebView2.Profile);
            try
            {
                browser.CoreWebView2.Reload();
            }
            catch
            {
            }

            _status.Text = BrowserExtensionRuntimeService.LastStatus + UiText.T($" / 現在のブラウザをReloadしました。再適用 {count}件", $" / Reloaded current browser. Reapplied {count} items");
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(UiText.T("拡張機能の再適用に失敗しました。\n", "Failed to reapply extensions.\n") + Unwrap(ex).Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RemoveSelectedCoreAsync(bool fullDelete)
    {
        var item = GetSelectedExtensionItem();
        if (item is null) return;

        if (item.IsKnownBuiltIn && fullDelete)
        {
            MessageBox.Show(UiText.T("Microsoft Clipboard Extension / Microsoft Edge PDF Viewer などのWebView2内部拡張は削除対象にしません。", "Built-in WebView2 extensions such as Microsoft Clipboard Extension / Microsoft Edge PDF Viewer are not removed."), "MvSticky", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (fullDelete)
        {
            var confirm = MessageBox.Show(
                UiText.T("この拡張機能をWebView2から削除し、MvStickyの保存済みInstall元からも削除します。\nMvSticky管理下にコピーされた拡張フォルダがあれば削除します。\n\n続行しますか？", "This will remove the extension from WebView2 and from MvSticky's saved install sources.\nIf an extension folder copied under MvSticky management exists, it will also be deleted.\n\nContinue?"),
                "MvSticky",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;
        }

        var profileRemoved = await TryRemoveExtensionObjectAsync(item);
        var savedRemoved = RemoveSavedRecordsForItem(item);
        var deletedFolders = 0;
        var failedFolders = 0;

        if (fullDelete)
        {
            foreach (var folder in item.WebViewFolders.Where(IsUnderWebViewUserData).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (TryDeleteDirectory(folder)) deletedFolders++;
                else failedFolders++;
                TryDeleteEmptyParentsUnderRoot(folder, WebView2EnvironmentService.UserDataFolder);
            }

            foreach (var folder in item.SavedSourceFolders.Where(IsMvStickyManagedExtensionFolder).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (TryDeleteDirectory(folder)) deletedFolders++;
                else failedFolders++;
                TryDeleteEmptyParentsUnderRoot(folder, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky"));
            }
        }

        BrowserExtensionRuntimeService.ResetInstallAttemptCache();

        var browser = await GetReadyBrowserAsync();
        try
        {
            browser?.CoreWebView2?.Reload();
        }
        catch
        {
        }

        var resultMessage = fullDelete
            ? UiText.T($"完全削除: WebView2削除 {(profileRemoved ? "成功" : "未実行/失敗")}, 保存済みInstall元削除 {savedRemoved}件, フォルダ削除 {deletedFolders}件, 失敗 {failedFolders}件", $"Complete delete: WebView2 remove {(profileRemoved ? "OK" : "not run/failed")}, saved sources removed {savedRemoved}, folders deleted {deletedFolders}, failed {failedFolders}")
            : UiText.T($"Uninstall: WebView2削除 {(profileRemoved ? "成功" : "未実行/失敗")}, 再適用防止のため保存済みInstall元も {savedRemoved}件 削除しました。", $"Uninstall: WebView2 remove {(profileRemoved ? "OK" : "not run/failed")}; removed {savedRemoved} saved install sources to prevent reapply.");

        await RefreshAsync();
        _status.Text = resultMessage;
    }

    private async Task<bool> TryRemoveExtensionObjectAsync(ExtensionListItem item)
    {
        if (item.ExtensionObject is null) return false;
        try
        {
            var method = item.ExtensionObject.GetType().GetMethod("RemoveAsync", Type.EmptyTypes);
            if (method is null) return false;
            var result = method.Invoke(item.ExtensionObject, Array.Empty<object>());
            if (result is Task task) await task;
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(UiText.T("Uninstallに失敗しました。\n", "Uninstall failed.\n") + Unwrap(ex).Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private int RemoveSavedRecordsForItem(ExtensionListItem item)
    {
        var removed = 0;
        if (item.RecordId is Guid id)
        {
            _store.Remove(id);
            removed++;
        }

        removed += _store.RemoveMatching(item.ExtensionId, item.PrimarySavedSourceFolder, item.Name);
        foreach (var folder in item.SavedSourceFolders)
        {
            removed += _store.RemoveMatching(item.ExtensionId, folder, item.Name);
        }

        return removed;
    }

    private void ShowSelectedInstallLocations()
    {
        var item = GetSelectedExtensionItem();
        if (item is null) return;
        var text = BuildLocationDetails(item);
        try
        {
            Clipboard.SetText(text);
            text += "\n\n" + UiText.T("上記のパス情報をクリップボードへコピーしました。", "The path details above were copied to the clipboard.");
        }
        catch
        {
        }

        MessageBox.Show(text, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private string BuildLocationDetails(ExtensionListItem item)
    {
        var sb = new StringBuilder();
        sb.AppendLine(UiText.T("拡張機能のInstall場所", "Extension install locations"));
        sb.AppendLine("----------------------------------------");
        sb.AppendLine(UiText.T("名前: ", "Name: ") + item.Name);
        sb.AppendLine("ID: " + (string.IsNullOrWhiteSpace(item.ExtensionId) ? UiText.T("不明", "Unknown") : item.ExtensionId));
        sb.AppendLine(UiText.T("状態: ", "State: ") + item.StateText);
        sb.AppendLine();
        sb.AppendLine(UiText.T("WebView2 UserDataFolder:", "WebView2 UserDataFolder:"));
        sb.AppendLine(WebView2EnvironmentService.UserDataFolder);
        sb.AppendLine();
        sb.AppendLine(UiText.T("WebView2側に見つかった拡張フォルダ:", "Extension folders found under WebView2:"));
        AppendPathList(sb, item.WebViewFolders);
        sb.AppendLine();
        sb.AppendLine(UiText.T("MvStickyが保存しているInstall元:", "Install sources saved by MvSticky:"));
        AppendPathList(sb, item.SavedSourceFolders);
        sb.AppendLine();
        sb.AppendLine(UiText.T("Install元管理JSON:", "Install source JSON:"));
        sb.AppendLine(_store.StoreFilePath);
        return sb.ToString();
    }

    private static void AppendPathList(StringBuilder sb, IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            sb.AppendLine("- " + UiText.T("未検出", "not detected"));
            return;
        }

        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            sb.AppendLine("- " + path);
        }
    }

    private async Task ToggleSelectedAsync()
    {
        var item = GetSelectedExtensionItem();
        if (item?.ExtensionObject is null) return;
        var target = !(item.IsEnabled ?? false);
        if (!await TrySetExtensionEnabledAsync(item, target))
        {
            MessageBox.Show(UiText.T("現在のWebView2 SDK/Runtimeでは有効/無効切替APIを利用できませんでした。", "The current WebView2 SDK/Runtime doesn't expose a usable enable/disable API."), "MvSticky");
            return;
        }
        var browser = await GetReadyBrowserAsync();
        try { browser?.CoreWebView2?.Reload(); } catch { }
        await RefreshAsync();
    }

    private async Task<List<ExtensionListItem>> TryGetInstalledExtensionsAsync(WebView2 browser, IReadOnlyList<BrowserExtensionRecord> savedRecords)
    {
        var list = new List<ExtensionListItem>();
        try
        {
            var profile = browser.CoreWebView2.Profile;
            var method = profile.GetType().GetMethod("GetBrowserExtensionsAsync", Type.EmptyTypes);
            if (method is null) return list;
            var result = method.Invoke(profile, Array.Empty<object>());
            if (result is Task task)
            {
                await task;
                var resultProp = task.GetType().GetProperty("Result");
                var extensions = resultProp?.GetValue(task) as IEnumerable;
                if (extensions is not null)
                {
                    foreach (var extension in extensions)
                    {
                        list.Add(ExtensionListItem.FromExtension(extension, savedRecords));
                    }
                }
            }
        }
        catch
        {
        }

        return list;
    }

    private static string GetExtensionString(object? extension, string propertyName)
    {
        if (extension is null) return string.Empty;
        try
        {
            return extension.GetType().GetProperty(propertyName)?.GetValue(extension)?.ToString() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string ReadManifestName(string folder)
    {
        try
        {
            var manifestPath = Path.Combine(folder, "manifest.json");
            if (!File.Exists(manifestPath)) return string.Empty;
            using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            if (!doc.RootElement.TryGetProperty("name", out var nameProp)) return string.Empty;
            var name = nameProp.GetString() ?? string.Empty;
            if (name.StartsWith("__MSG_", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetFileName(folder);
            }
            return name;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static List<string> FindWebViewExtensionFolders(string? extensionId)
    {
        var root = WebView2EnvironmentService.UserDataFolder;
        var found = new List<string>();
        try
        {
            if (!Directory.Exists(root)) return found;
            foreach (var manifest in Directory.EnumerateFiles(root, "manifest.json", SearchOption.AllDirectories))
            {
                var folder = Path.GetDirectoryName(manifest);
                if (string.IsNullOrWhiteSpace(folder)) continue;
                if (string.IsNullOrWhiteSpace(extensionId) || PathContainsSegment(folder, extensionId) || folder.IndexOf(extensionId, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    found.Add(folder);
                }
            }
        }
        catch
        {
        }

        return found.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool PathContainsSegment(string path, string segment)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(segment)) return false;
        var parts = path.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
        return parts.Any(x => string.Equals(x, segment, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsUnderWebViewUserData(string? folder)
    {
        return IsUnderRoot(folder, WebView2EnvironmentService.UserDataFolder);
    }

    private static bool IsMvStickyManagedExtensionFolder(string? folder)
    {
        var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky");
        if (!IsUnderRoot(folder, appData)) return false;
        if (string.IsNullOrWhiteSpace(folder)) return false;
        return folder.IndexOf("Chrome", StringComparison.OrdinalIgnoreCase) < 0
            && folder.IndexOf("Edge", StringComparison.OrdinalIgnoreCase) < 0
            && !IsUnderWebViewUserData(folder);
    }

    private static bool IsUnderRoot(string? folder, string root)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(root)) return false;
            var fullFolder = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return fullFolder.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool TryDeleteDirectory(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void TryDeleteEmptyParentsUnderRoot(string folder, string root)
    {
        try
        {
            var dir = Directory.GetParent(folder);
            var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            while (dir is not null)
            {
                var current = dir.FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(current, rootFull, StringComparison.OrdinalIgnoreCase)) break;
                if (Directory.EnumerateFileSystemEntries(current).Any()) break;
                Directory.Delete(current);
                dir = dir.Parent;
            }
        }
        catch
        {
        }
    }

    private static Exception Unwrap(Exception ex)
    {
        return ex is TargetInvocationException tie && tie.InnerException is not null ? tie.InnerException : ex;
    }

    private sealed class ExtensionListItem
    {
        public string Display { get; init; } = string.Empty;
        public object? ExtensionObject { get; init; }
        public Guid? RecordId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string ExtensionId { get; init; } = string.Empty;
        public string StateText { get; init; } = string.Empty;
        public bool? IsEnabled { get; init; }
        public List<string> SavedSourceFolders { get; init; } = new();
        public List<string> WebViewFolders { get; init; } = new();
        public string PrimarySavedSourceFolder => SavedSourceFolders.FirstOrDefault() ?? string.Empty;
        public bool IsKnownBuiltIn => Name.Contains("Microsoft Clipboard", StringComparison.OrdinalIgnoreCase)
            || Name.Contains("Microsoft Edge PDF", StringComparison.OrdinalIgnoreCase);

        public override string ToString() => Display;

        public string TryGetIconPath()
        {
            foreach (var folder in SavedSourceFolders.Concat(WebViewFolders))
            {
                var value = ReadManifestValue(folder, "icon");
                if (!string.IsNullOrWhiteSpace(value))
                {
                    var path = Path.GetFullPath(Path.Combine(folder, value.Replace('/', Path.DirectorySeparatorChar)));
                    if (File.Exists(path)) return path;
                }
            }
            return string.Empty;
        }

        public string TryGetOptionsPage()
        {
            foreach (var folder in SavedSourceFolders.Concat(WebViewFolders))
            {
                var value = ReadManifestValue(folder, "options");
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            return string.Empty;
        }

        public string TryGetPopupPage()
        {
            foreach (var folder in SavedSourceFolders.Concat(WebViewFolders))
            {
                var value = ReadManifestValue(folder, "popup");
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            return string.Empty;
        }

        private static string ReadManifestValue(string folder, string kind)
        {
            try
            {
                var path = Path.Combine(folder, "manifest.json");
                if (!File.Exists(path)) return string.Empty;
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var root = doc.RootElement;
                if (kind == "options")
                {
                    if (root.TryGetProperty("options_page", out var page) && page.ValueKind == JsonValueKind.String) return page.GetString() ?? string.Empty;
                    if (root.TryGetProperty("options_ui", out var ui) && ui.ValueKind == JsonValueKind.Object && ui.TryGetProperty("page", out var uiPage)) return uiPage.GetString() ?? string.Empty;
                }
                if (kind == "popup")
                {
                    foreach (var key in new[] { "action", "browser_action", "page_action" })
                        if (root.TryGetProperty(key, out var action) && action.ValueKind == JsonValueKind.Object && action.TryGetProperty("default_popup", out var popup) && popup.ValueKind == JsonValueKind.String) return popup.GetString() ?? string.Empty;
                }
                if (kind == "icon")
                {
                    foreach (var key in new[] { "action", "browser_action" })
                        if (root.TryGetProperty(key, out var action) && action.ValueKind == JsonValueKind.Object && action.TryGetProperty("default_icon", out var di))
                        {
                            if (di.ValueKind == JsonValueKind.String) return di.GetString() ?? string.Empty;
                            if (di.ValueKind == JsonValueKind.Object)
                            {
                                foreach (var size in new[] { "32", "48", "16", "128" }) if (di.TryGetProperty(size, out var icon)) return icon.GetString() ?? string.Empty;
                            }
                        }
                    if (root.TryGetProperty("icons", out var icons) && icons.ValueKind == JsonValueKind.Object)
                        foreach (var size in new[] { "32", "48", "16", "128" }) if (icons.TryGetProperty(size, out var icon)) return icon.GetString() ?? string.Empty;
                }
            }
            catch { }
            return string.Empty;
        }

        public static ExtensionListItem FromRecord(BrowserExtensionRecord record)
        {
            var id = string.IsNullOrWhiteSpace(record.ExtensionId)
                ? BrowserExtensionStore.TryInferExtensionIdFromFolder(record.FolderPath)
                : record.ExtensionId;
            var webFolders = new List<string>();
            if (!string.IsNullOrWhiteSpace(record.WebViewFolderPath)) webFolders.Add(record.WebViewFolderPath);
            webFolders.AddRange(FindWebViewExtensionFolders(id));
            var sources = new List<string>();
            if (!string.IsNullOrWhiteSpace(record.FolderPath)) sources.Add(record.FolderPath);

            return new ExtensionListItem
            {
                RecordId = record.Id,
                Name = record.Name,
                ExtensionId = id,
                StateText = UiText.T("保存済み", "Saved"),
                SavedSourceFolders = sources.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                WebViewFolders = webFolders.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                Display = BuildDisplay(UiText.T("保存済み", "Saved"), record.Name, id, sources, webFolders)
            };
        }

        public static ExtensionListItem FromExtension(object extension, IReadOnlyList<BrowserExtensionRecord> savedRecords)
        {
            var type = extension.GetType();
            var name = GetString(type, extension, "Name");
            var id = GetString(type, extension, "Id");
            var enabled = GetBool(type, extension, "IsEnabled");
            var enabledText = enabled is null ? UiText.T("状態不明", "Unknown") : enabled.Value ? UiText.T("有効", "Enabled") : UiText.T("無効", "Disabled");
            var matchingRecords = savedRecords
                .Where(x => MatchesRecord(x, id, name))
                .ToList();
            var sources = matchingRecords
                .Select(x => x.FolderPath)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var webFolders = matchingRecords
                .Select(x => x.WebViewFolderPath)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Concat(FindWebViewExtensionFolders(id))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new ExtensionListItem
            {
                ExtensionObject = extension,
                Name = name,
                ExtensionId = id,
                StateText = enabledText,
                IsEnabled = enabled,
                SavedSourceFolders = sources,
                WebViewFolders = webFolders,
                Display = BuildDisplay(enabledText, name, id, sources, webFolders)
            };
        }

        private static bool MatchesRecord(BrowserExtensionRecord record, string extensionId, string name)
        {
            var recordId = string.IsNullOrWhiteSpace(record.ExtensionId)
                ? BrowserExtensionStore.TryInferExtensionIdFromFolder(record.FolderPath)
                : record.ExtensionId;
            if (!string.IsNullOrWhiteSpace(extensionId))
            {
                if (string.Equals(recordId, extensionId, StringComparison.OrdinalIgnoreCase)) return true;
                if (!string.IsNullOrWhiteSpace(record.FolderPath) && record.FolderPath.IndexOf(extensionId, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (!string.IsNullOrWhiteSpace(record.WebViewFolderPath) && record.WebViewFolderPath.IndexOf(extensionId, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }

            return !string.IsNullOrWhiteSpace(name) && string.Equals(record.Name, name, StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildDisplay(string state, string name, string id, IReadOnlyList<string> sources, IReadOnlyList<string> webFolders)
        {
            var safeName = string.IsNullOrWhiteSpace(name) ? UiText.T("名前なし", "No name") : name;
            var safeId = string.IsNullOrWhiteSpace(id) ? UiText.T("ID不明", "ID unknown") : id;
            var sourceText = sources.Count == 0 ? UiText.T("未保存", "not saved") : sources[0];
            var webText = webFolders.Count == 0 ? UiText.T("未検出", "not detected") : webFolders[0];
            return $"{state}: {safeName}  {safeId}\n  {UiText.T("Install元", "Source")}: {sourceText}\n  WebView2: {webText}";
        }

        private static string GetString(Type type, object obj, string name)
        {
            try { return type.GetProperty(name)?.GetValue(obj)?.ToString() ?? string.Empty; }
            catch { return string.Empty; }
        }

        private static bool? GetBool(Type type, object obj, string name)
        {
            try
            {
                var value = type.GetProperty(name)?.GetValue(obj);
                return value is bool b ? b : null;
            }
            catch
            {
                return null;
            }
        }
    }
}
