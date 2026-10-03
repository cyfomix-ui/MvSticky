using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using WinFormsToolStrip = System.Windows.Forms.ToolStrip;
using WinFormsToolStripItem = System.Windows.Forms.ToolStripItem;
using WinFormsToolStripMenuItem = System.Windows.Forms.ToolStripMenuItem;

namespace MvSticky.Services;

public static class UiText
{
    private const ushort JapaneseLanguageId = 0x0411;

    public static bool UseJapanese { get; } = DetectJapaneseUi();

    public static string T(string japanese, string english)
    {
        return UseJapanese ? japanese : english;
    }

    public static string Translate(string? text)
    {
        if (string.IsNullOrEmpty(text) || UseJapanese)
        {
            return text ?? string.Empty;
        }

        if (Exact.TryGetValue(text, out var exact))
        {
            return exact;
        }

        var translated = text;
        foreach (var pair in Phrase)
        {
            translated = translated.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
        }

        translated = Regex.Replace(translated, @"(\d+) 件", "$1 items");
        translated = Regex.Replace(translated, @"(\d+)件", "$1 items");
        translated = Regex.Replace(translated, @"(\d+)分", "$1 min");
        translated = translated.Replace(" / ", " / ", StringComparison.Ordinal);
        return translated;
    }

    public static string Count(int count) => UseJapanese ? $"{count} 件" : $"{count} items";

    public static string AttachmentCount(int count) => UseJapanese ? $"添付 {count}件" : $"Attachments: {count}";

    public static string MoreCount(int count) => UseJapanese ? $"・他 {count}件" : $"- {count} more";

    public static string Updated(DateTime time, string format = "yyyy/MM/dd HH:mm") =>
        UseJapanese ? $"更新: {time.ToString(format, CultureInfo.CurrentCulture)}" : $"Updated: {time.ToString(format, CultureInfo.CurrentCulture)}";

    public static string UpdatedShort(DateTime time) =>
        UseJapanese ? $"更新 {time:HH:mm}" : $"Updated {time:HH:mm}";

    public static string CreatedDeleted(DateTime created, DateTime deleted) =>
        UseJapanese ? $"作成 {created:yyyy/MM/dd HH:mm} / 削除 {deleted:yyyy/MM/dd HH:mm}" : $"Created {created:yyyy/MM/dd HH:mm} / Deleted {deleted:yyyy/MM/dd HH:mm}";

    public static void ApplyToWindow(Window window)
    {
        if (window is null)
        {
            return;
        }

        ApplyModernWindowTheme(window);

        if (!UseJapanese)
        {
            window.Title = Translate(window.Title);
            if (window.Content is DependencyObject content)
            {
                ApplyToVisualTree(content);
            }
        }

        // Some WPF controls (DataGrid headers, generated item containers, etc.) do not
        // exist in the visual tree until Loaded. Finish the theme/localization once then.
        RoutedEventHandler? loadedHandler = null;
        loadedHandler = (_, _) =>
        {
            window.Loaded -= loadedHandler;
            ApplyModernWindowTheme(window);
            if (!UseJapanese)
            {
                window.Title = Translate(window.Title);
                if (window.Content is DependencyObject loadedContent) ApplyToVisualTree(loadedContent);
            }
        };
        window.Loaded += loadedHandler;
    }

    private static void ApplyModernWindowTheme(Window window)
    {
        // Sticky/content presentation windows intentionally keep their own note/media styling.
        var name = window.GetType().Name;
        if (name is "StickyNoteWindow" or "PreviewWindow" or "ThumbnailHoverPreviewWindow" or
            "NoteMiniPreviewWindow" or "SplashWindow" or "WebThumbnailCaptureWindow" or
            "DocumentPageGalleryWindow" or "ScreenRegionSelectorForm")
        {
            return;
        }

        window.Background ??= new SolidColorBrush(Color.FromRgb(16, 18, 22));
        window.Foreground = new SolidColorBrush(Color.FromRgb(238, 241, 246));
        window.FontSize = Math.Max(window.FontSize, 13.5);

        if (window.Content is DependencyObject content)
        {
            ApplyModernControls(content, new HashSet<DependencyObject>());
        }
    }

    private static void ApplyModernControls(DependencyObject node, HashSet<DependencyObject> visited)
    {
        if (!visited.Add(node)) return;

        if (node is Button button)
        {
            button.FontSize = Math.Max(button.FontSize, 13.5);
            var hasCustomTemplate = button.ReadLocalValue(Control.TemplateProperty) != DependencyProperty.UnsetValue;
            if (!hasCustomTemplate)
            {
                button.Foreground = new SolidColorBrush(Color.FromRgb(240, 243, 248));
                button.Background = new SolidColorBrush(Color.FromRgb(35, 39, 47));
                button.BorderBrush = new SolidColorBrush(Color.FromRgb(86, 96, 116));
                button.BorderThickness = new Thickness(1);
                if (button.Padding.Left == 0 && button.Padding.Top == 0 && button.Padding.Right == 0 && button.Padding.Bottom == 0)
                    button.Padding = new Thickness(12, 6, 12, 6);
                button.Template = CreateRoundedButtonTemplate(6);
            }
        }
        else if (node is TextBox textBox)
        {
            textBox.FontSize = Math.Max(textBox.FontSize, 13.5);
            textBox.Foreground = new SolidColorBrush(Color.FromRgb(242, 244, 248));
            textBox.Background = new SolidColorBrush(Color.FromRgb(21, 24, 30));
            textBox.BorderBrush = new SolidColorBrush(Color.FromRgb(72, 82, 100));
        }
        else if (node is ComboBox comboBox)
        {
            comboBox.FontSize = Math.Max(comboBox.FontSize, 13.5);
            comboBox.Foreground = new SolidColorBrush(Color.FromRgb(240, 243, 248));
            comboBox.Background = new SolidColorBrush(Color.FromRgb(29, 33, 40));
        }
        else if (node is CheckBox checkBox)
        {
            checkBox.FontSize = Math.Max(checkBox.FontSize, 13.5);
            if (checkBox.Foreground == null || checkBox.Foreground == Brushes.Black)
                checkBox.Foreground = new SolidColorBrush(Color.FromRgb(236, 239, 244));
        }
        else if (node is TextBlock textBlock && textBlock.FontSize > 0)
        {
            textBlock.FontSize = Math.Max(textBlock.FontSize, 13.5);
        }

        foreach (var child in LogicalTreeHelper.GetChildren(node))
        {
            if (child is DependencyObject dependencyChild) ApplyModernControls(dependencyChild, visited);
        }

        int count;
        try { count = VisualTreeHelper.GetChildrenCount(node); } catch { count = 0; }
        for (var i = 0; i < count; i++) ApplyModernControls(VisualTreeHelper.GetChild(node, i), visited);
    }

    private static ControlTemplate CreateRoundedButtonTemplate(double radius)
    {
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Control.Background)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(Control.BorderBrush)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding(nameof(Control.BorderThickness)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenter.SetBinding(FrameworkElement.MarginProperty, new System.Windows.Data.Binding(nameof(Control.Padding)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.AppendChild(presenter);
        template.VisualTree = border;

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(48, 54, 66))));
        template.Triggers.Add(hover);
        var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(26, 30, 37))));
        template.Triggers.Add(pressed);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(137, 143, 154))));
        disabled.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(28, 31, 37))));
        template.Triggers.Add(disabled);
        return template;
    }

    public static void ApplyToVisualTree(DependencyObject root)
    {
        if (UseJapanese || root is null)
        {
            return;
        }

        var visited = new HashSet<DependencyObject>();
        ApplyToDependencyObject(root, visited);
    }

    public static void ApplyToToolStrip(WinFormsToolStrip? toolStrip)
    {
        if (UseJapanese || toolStrip is null)
        {
            return;
        }

        foreach (WinFormsToolStripItem item in toolStrip.Items)
        {
            ApplyToToolStripItem(item);
        }
    }

    public static void ApplyToToolStripItem(WinFormsToolStripItem? item)
    {
        if (UseJapanese || item is null)
        {
            return;
        }

        item.Text = Translate(item.Text);
        if (item.ToolTipText is { Length: > 0 })
        {
            item.ToolTipText = Translate(item.ToolTipText);
        }

        if (item is WinFormsToolStripMenuItem menuItem)
        {
            foreach (WinFormsToolStripItem child in menuItem.DropDownItems)
            {
                ApplyToToolStripItem(child);
            }
        }
    }

    private static void ApplyToDependencyObject(DependencyObject node, HashSet<DependencyObject> visited)
    {
        if (!visited.Add(node))
        {
            return;
        }

        switch (node)
        {
            case Window window:
                window.Title = Translate(window.Title);
                break;
            case TextBlock textBlock:
                textBlock.Text = Translate(textBlock.Text);
                break;
            case HeaderedContentControl headered:
                if (headered.Header is string headerText) headered.Header = Translate(headerText);
                if (headered.Content is string hcText) headered.Content = Translate(hcText);
                break;
            case ToolTip tooltip:
                if (tooltip.Content is string tooltipText) tooltip.Content = Translate(tooltipText);
                break;
            case ContentControl contentControl:
                if (contentControl.Content is string contentText) contentControl.Content = Translate(contentText);
                break;
            case FrameworkElement frameworkElement:
                if (frameworkElement.ToolTip is string tip) frameworkElement.ToolTip = Translate(tip);
                break;
        }

        foreach (var child in LogicalTreeHelper.GetChildren(node))
        {
            if (child is DependencyObject dependencyChild)
            {
                ApplyToDependencyObject(dependencyChild, visited);
            }
        }

        var count = 0;
        try
        {
            count = VisualTreeHelper.GetChildrenCount(node);
        }
        catch
        {
            count = 0;
        }

        for (var i = 0; i < count; i++)
        {
            ApplyToDependencyObject(VisualTreeHelper.GetChild(node, i), visited);
        }
    }

    private static bool DetectJapaneseUi()
    {
        try
        {
            var env = Environment.GetEnvironmentVariable("MVSTICKY_UI_LANG");
            if (!string.IsNullOrWhiteSpace(env))
            {
                if (env.Equals("ja", StringComparison.OrdinalIgnoreCase)) return true;
                if (env.Equals("en", StringComparison.OrdinalIgnoreCase)) return false;
            }
        }
        catch
        {
        }

        try
        {
            if (GetUserDefaultUILanguage() == JapaneseLanguageId)
            {
                return true;
            }
        }
        catch
        {
        }

        try
        {
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ja", StringComparison.OrdinalIgnoreCase) ||
                   CultureInfo.InstalledUICulture.TwoLetterISOLanguageName.Equals("ja", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();

    private static readonly Dictionary<string, string> Exact = new(StringComparer.Ordinal)
    {
        ["付箋検索"] = "Search notes",
        ["削除付箋履歴"] = "Deleted note history",
        ["新規付箋"] = "New note",
        ["ウィンド指定で新規付箋"] = "New note from selected window",
        ["付箋を矩形で選択"] = "Select notes by region",
        ["全付箋を表示"] = "Show all notes",
        ["メインモニタに移動"] = "Move to primary monitor",
        ["デスクトップ右クリックに『新規付箋』を追加"] = "Add 'New MvSticky note' to desktop context menu",
        ["デスクトップ右クリックから削除"] = "Remove from desktop context menu",
        ["保存フォルダを開く"] = "Open data folder",

        ["ドライブ管理"] = "Drive Manager",
        ["MvSticky 転送ログ"] = "MvSticky Transfer Log",
        ["MvSticky 動作ログ"] = "MvSticky Activity Log",
        ["MvSticky 接続管理"] = "MvSticky Connection Manager",
        ["MvSticky ドライブ管理"] = "MvSticky Drive Manager",
        ["MvSticky 新規スマホ付箋"] = "MvSticky New Mobile Notes",
        ["ログフォルダ"] = "Log folder",
        ["狭い"] = "Narrow",
        ["広い"] = "Wide",
        ["日時"] = "Time",
        ["レベル"] = "Level",
        ["処理"] = "Action",
        ["ファイル"] = "File",
        ["状態"] = "State",
        ["進捗"] = "Progress",
        ["サイズ"] = "Size",
        ["結果"] = "Result",
        ["エラー"] = "Error",
        ["解析不能"] = "Unparsed",
        ["ログイベント"] = "Log event",
        ["接続管理"] = "Connection Manager",
        ["スマホ付箋"] = "Mobile Notes",
        ["ログ表示"] = "Logs",
        ["転送"] = "Transfer",
        ["動作"] = "Activity",
        ["付箋整列"] = "Arrange notes",
        ["位置設定"] = "Position presets",
        ["ジオメトリ呼出"] = "Load geometry",
        ["新規スマホ付箋"] = "New mobile notes",
        ["更新"] = "Refresh",
        ["全体"] = "All",
        ["その他"] = "Other",
        ["ドライブ上から削除"] = "Delete from Drive",
        ["転送ログ表示"] = "Show transfer log",
        ["動作ログ表示"] = "Show activity log",
        ["Localフォルダを開く"] = "Open local folder",
        ["MvStickyについて"] = "About MvSticky",
        ["Help"] = "Help",
        ["MvStickyでできること"] = "What MvSticky Can Do",
        ["MvStickyの使い方"] = "How to Use MvSticky",
        ["ヘルプを開けませんでした。"] = "Failed to open Help.",
        ["設定"] = "Settings",
        ["終了"] = "Exit",
        ["全文コピー"] = "Copy all text",
        ["選択をコピー"] = "Copy selection",
        ["貼付け"] = "Paste",
        ["常に前面"] = "Always on top",
        ["この付箋をキャプチャ"] = "Capture this note",
        ["この付箋を非表示"] = "Hide this note",
        ["添付元を開く"] = "Open attachment sources",
        ["付箋の色"] = "Note color",
        ["フォント"] = "Font",
        ["この付箋を削除"] = "Delete this note",
        ["その他の色..."] = "More colors...",
        ["透明度"] = "Opacity",
        ["フォントタイプ"] = "Font family",
        ["フォントサイズ"] = "Font size",
        ["フォント色"] = "Font color",
        ["パステル黄色"] = "Pastel yellow",
        ["パステルグリーン"] = "Pastel green",
        ["パステルブルー"] = "Pastel blue",
        ["パステルピンク"] = "Pastel pink",
        ["パステルラベンダー"] = "Pastel lavender",
        ["パステルピーチ"] = "Pastel peach",
        ["パステルミント"] = "Pastel mint",
        ["パステルクリーム"] = "Pastel cream",
        ["黒"] = "Black",
        ["青"] = "Blue",
        ["水色"] = "Cyan",
        ["黄色"] = "Yellow",
        ["灰色"] = "Gray",
        ["濃紺"] = "Dark navy",
        ["濃茶"] = "Dark brown",
        ["赤"] = "Red",
        ["緑"] = "Green",
        ["白"] = "White",
        ["プレビュー/開く"] = "Preview / Open",
        ["全メディアを再生"] = "Play all media",
        ["再生できるメディアファイルが見つかりません。"] = "No playable media files were found.",
        ["外部ブラウザで開く"] = "Open in external browser",
        ["現在表示を新規付箋へコピー"] = "Copy current view to new note",
        ["ブラウザを更新"] = "Refresh browser",
        ["ブラウザを更新（F5)"] = "Refresh browser (F5)",
        ["ブラウザで開く"] = "Open in browser",
        ["プレビュー/開く（Ctrl+O)"] = "Preview / Open (Ctrl+O)",
        ["新規付箋へ画像コピー（Ctrl+N)"] = "Copy image to new note (Ctrl+N)",
        ["メディアをコピー（Ctrl+C)"] = "Copy media (Ctrl+C)",
        ["パス/URLをコピー（Ctrl+U)"] = "Copy path / URL (Ctrl+U)",
        ["ブラウザ定期更新（Ctrl+W)"] = "Browser auto-refresh (Ctrl+W)",
        ["ブラウザタイマー更新（Ctrl+T)"] = "Browser timer update (Ctrl+T)",
        ["付箋内メディア全表示切替（Ctrl+X)"] = "Toggle fill note media (Ctrl+X)",
        ["付箋内メディア全表示切替（枠内表示）（Ctrl+X)"] = "Toggle fill note media (fit in frame) (Ctrl+X)",
        ["表示メディアサイズ設定"] = "Display media size settings",
        ["内部ブラウザ拡張機能を管理"] = "Manage internal browser extensions",
        ["このメディアを削除（Ctrl+Del)"] = "Delete this media (Ctrl+Del)",
        ["表示されたURLを設定"] = "Set displayed URL",
        ["ブラウザ内定期更新..."] = "Browser auto-refresh...",
        ["ブラウザ内タイマー表示"] = "Show browser timer",
        ["ループ表示"] = "Loop display",
        ["拡張機能を管理"] = "Manage extensions",
        ["メディアをクリップボードへコピー"] = "Copy media to clipboard",
        ["パス/URLをコピー"] = "Copy path / URL",
        ["コピー元の場所を開く"] = "Open original location",
        ["保存コピーの場所を開く"] = "Open saved copy location",
        ["メディアを削除"] = "Delete media",
        ["付箋内全表示"] = "Fill note",
        ["枠内表示"] = "Fit in frame",
        ["メディアサイズ"] = "Media size",
        ["小さめ"] = "Small",
        ["標準"] = "Standard",
        ["大きめ"] = "Large",
        ["特大"] = "Extra large",
        ["少し大きく"] = "Slightly larger",
        ["少し小さく"] = "Slightly smaller",
        ["横幅を少し広げる"] = "Widen slightly",
        ["横幅を少し縮める"] = "Narrow slightly",
        ["横幅をリセット"] = "Reset width",
        ["縦幅を少し広げる"] = "Increase height slightly",
        ["縦幅を少し縮める"] = "Decrease height slightly",
        ["縦幅をリセット"] = "Reset height",
        ["サイズをリセット"] = "Reset size",
        ["中身の拡縮/位置をリセット"] = "Reset inner zoom / position",
        ["格納メディアリスト"] = "Stored media list",
        ["画像"] = "Image",
        ["動画"] = "Video",
        ["音楽"] = "Audio",
        ["メディア"] = "Media",
        ["お気に入りに登録"] = "Add to favorites",
        ["左クリックで適用 / 右クリックでこの追加色を変更"] = "Left-click to apply / Right-click to edit this custom color",
        ["時刻指定アラーム"] = "Scheduled alarm",
        ["編集/閲覧を切り替えます"] = "Toggle edit/view mode",
        ["本文欄とメディア欄の境界を上下にドラッグして調整"] = "Drag up/down to resize the text and media areas",
        ["(タイトルなし)"] = "(No title)",
        ["本文なし"] = "No text",
        ["再生"] = "Play",
        ["一時停止"] = "Pause",
        ["停止"] = "Stop",
        ["閉じる"] = "Close",
        ["MvSticky 設定"] = "MvSticky Settings",
        ["既定の付箋幅"] = "Default note width",
        ["既定の付箋高さ"] = "Default note height",
        ["既定フォント"] = "Default font",
        ["既定フォントサイズ"] = "Default font size",
        ["既定フォント色"] = "Default font color",
        ["フォント色は #FF262219 のようなARGB形式で指定します。"] = "Enter font colors in ARGB format, for example #FF262219.",
        ["保存"] = "Save",
        ["キャンセル"] = "Cancel",
        ["OCRしてクリップボードへコピー"] = "OCR and copy to clipboard",
        ["OCR結果を表示"] = "Show OCR result",
        ["OCR設定 / Install確認"] = "OCR settings / Install check",
        ["OCR結果は空でした。"] = "OCR returned no text.",
        ["OCR結果をクリップボードへコピーしました。"] = "OCR text was copied to the clipboard.",
        ["OCRに失敗しました。\n"] = "OCR failed.\n",
        ["OCR設定画面を開けませんでした。\n"] = "Could not open OCR settings.\n",
        ["MvSticky OCR結果"] = "MvSticky OCR Result",
        ["選択..."] = "Select...",
        ["MvSticky について"] = "About MvSticky",
        ["文字、画像、URL、音楽、動画をデスクトップへ貼り付けるメディア付箋アプリです。"] = "A media sticky-note app for placing text, images, URLs, music, and videos on the desktop.",
        ["GitHub Releaseの最新版を確認できます。"] = "You can check the latest GitHub Release.",
        ["最新版を確認"] = "Check latest version",
        ["このVersionはSkipする"] = "Skip this version",
        ["MvSticky 付箋検索"] = "MvSticky Note Search",
        ["タイトル + 本文から検索"] = "Search title + body",
        ["アラームを有効にする"] = "Enable alarm",
        ["ワンタイム"] = "One-time",
        ["毎日定刻"] = "Daily",
        ["時刻定刻"] = "Hourly minute",
        ["タイマー"] = "Timer",
        ["音を鳴らす"] = "Play sound",
        ["参照"] = "Browse",
        ["テスト点滅"] = "Test flash",
        ["ブラウザ内定期更新"] = "Browser auto-refresh",
        ["定期更新を有効にする"] = "Enable auto-refresh",
        ["更新間隔"] = "Refresh interval",
        [" 分ごと"] = " min",
        ["ニュース/ダッシュボード/YouTubeページなどのサムネイル更新に使います。"] = "Use this to refresh thumbnails for news, dashboards, YouTube pages, and similar pages.",
        ["MvSticky 削除付箋履歴"] = "MvSticky Deleted Note History",
        ["削除した付箋の履歴"] = "Deleted notes",
        ["完全削除"] = "Delete forever",
        ["復元"] = "Restore",
        ["この付箋を表示"] = "Show this note",
        ["この付箋を点滅"] = "Flash this note",
        ["MvSticky 付箋パレット"] = "MvSticky Note Palette",
        ["MvSticky 付箋マップ"] = "MvSticky Note Map",
        ["MvSticky WebView2 拡張機能"] = "MvSticky WebView2 Extensions",
        ["WebView2 拡張機能管理"] = "WebView2 Extension Manager",
        ["読み込み中..."] = "Loading...",
        ["解凍済み拡張をInstall"] = "Install unpacked extension",
        ["拡張機能を再適用"] = "Reapply extensions",
        ["有効/無効"] = "Enable / Disable",
        ["再読込"] = "Reload",
        ["Chrome Web Store"] = "Chrome Web Store",
        ["InstallHelp"] = "Install Help",
        ["Install場所"] = "Install locations",
        ["保存済み"] = "Saved",
        ["有効"] = "Enabled",
        ["無効"] = "Disabled",
        ["状態不明"] = "Unknown",
        ["Install元"] = "Source",
        ["未保存"] = "not saved",
        ["未検出"] = "not detected",
        ["名前なし"] = "No name",
        ["ID不明"] = "ID unknown",
        ["MvSticky 拡張機能 Install Help"] = "MvSticky Extension Install Help",
        ["コピー"] = "Copy",
        ["フォルダを開く"] = "Open folder",
        ["Install選択パスをコピー"] = "Copy install path",
        ["IDをコピー"] = "Copy ID",
        ["存在あり"] = "Exists",
        ["未作成"] = "Not created",
        ["ブラウザ"] = "Browser",
        ["名前"] = "Name",
        ["取得元"] = "Source",
        ["Install選択パス"] = "Install path",
        ["付箋メニュー"] = "Note menu",
        ["URLメディア"] = "URL media",
        ["音楽メディア"] = "Audio media",
        ["画像メディア"] = "Image media",
        ["動画メディア"] = "Video media",
        ["PDFメディア"] = "PDF media",
        ["Markdownメディア"] = "Markdown media",
        ["メディア"] = "Media",
        ["ブラウザを更新（F5)"] = "Refresh browser (F5)",
        ["ブラウザで開く"] = "Open in browser",
        ["プレビュー/開く（Ctrl+O)"] = "Preview / Open (Ctrl+O)",
        ["新規付箋へ画像コピー（Ctrl+N)"] = "Copy image to new note (Ctrl+N)",
        ["メディアをコピー（Ctrl+C)"] = "Copy media (Ctrl+C)",
        ["パス/URLをコピー（Ctrl+U)"] = "Copy path / URL (Ctrl+U)",
        ["ブラウザ定期更新（Ctrl+W)"] = "Browser auto-refresh (Ctrl+W)",
        ["ブラウザタイマー更新（Ctrl+T)"] = "Browser timer refresh (Ctrl+T)",
        ["付箋内メディア全表示切替（Ctrl+X)"] = "Toggle in-note full media view (Ctrl+X)",
        ["表示メディアサイズ設定"] = "Display media size settings",
        ["内部ブラウザ拡張機能を管理"] = "Manage in-note browser extensions",
        ["このメディアを削除（Ctrl+Del)"] = "Delete this media (Ctrl+Del)",
        ["再生（Ctrl+P)"] = "Play (Ctrl+P)",
        ["付箋内メディアを再生（Ctrl+A)"] = "Play note media (Ctrl+A)",
        ["削除"] = "Delete",
        ["完全に削除"] = "Delete forever",
        ["キャンセル"] = "Cancel",
    };

    private static readonly Dictionary<string, string> Phrase = new(StringComparer.Ordinal)
    {

        [@"<html lang=""ja"">"] = @"<html lang=""en"">",
        ["MvSticky WebView2 拡張機能 Install Help"] = "MvSticky WebView2 Extension Install Help",
        ["WebView2へ入れる拡張機能は、<b>manifest.jsonを含む解凍済みフォルダ</b>を選んでInstallします。Chrome/Edgeに入っている拡張を探す時は、下の手順で対象フォルダを確認してください。"] = "To install an extension into WebView2, select an <b>unpacked folder that contains manifest.json</b>. Use the steps below to find extensions already installed in Chrome/Edge.",
        ["Chrome / Edge の拡張管理画面を開く"] = "Open the Chrome / Edge extensions page",
        ["Chrome側で対象拡張が入っているか確認します。画面右上の<b>開発者モード</b>をONにすると、拡張IDが表示されます。"] = "Check whether the target extension is installed in Chrome/Edge. Turn on <b>Developer mode</b> in the upper-right area to show the extension ID.",
        ["chrome://extensions/ をChromeで開く"] = "Open chrome://extensions/ in Chrome",
        ["edge://extensions/ をEdgeで開く"] = "Open edge://extensions/ in Edge",
        ["Chrome Web StoreをChromeで開く"] = "Open Chrome Web Store in Chrome",
        ["Edge Add-onsをEdgeで開く"] = "Open Edge Add-ons in Edge",
        ["※ chrome://extensions/ と Chrome Web Store はWebView2内部ではなく、外部Chrome/Edgeで開きます。"] = "Note: chrome://extensions/ and Chrome Web Store open in external Chrome/Edge, not inside WebView2.",
        ["Profile / Extensions フォルダ候補"] = "Profile / Extensions folder candidates",
        ["Chromeは Default 以外に Profile 1 / Profile 2 などへ拡張が入ることがあります。存在するProfileの Extensions フォルダを表示しています。"] = "Chrome may store extensions in Profile 1 / Profile 2 instead of Default. Existing profile Extensions folders are shown below.",
        ["ID確認後、manifest.json のあるパスをコピー"] = "After checking the ID, copy the path that contains manifest.json",
        ["下に検出された拡張候補を出しています。MvSticky管理画面へ戻り、<b>解凍済み拡張をInstall</b> で、このパスを選択してください。"] = "Detected extension candidates are listed below. Return to the MvSticky manager and choose this path with <b>Install unpacked extension</b>.",
        ["Installする時の選択場所"] = "Folder to select when installing",
        ["選ぶのは IDフォルダではなく、さらに下の<b>バージョン番号フォルダ</b>です。"] = "Do not choose the ID folder. Choose the <b>version-number folder</b> below it.",
        [@"例: <span class=""code"">...\Extensions\abcdefghijk...\1.2.3_0\</span> を選びます。"] = @"Example: choose <span class=""code"">...\Extensions\abcdefghijk...\1.2.3_0\</span>.",
        ["Chrome/EdgeのUser Dataフォルダ候補が見つかりませんでした。"] = "No Chrome/Edge User Data folder candidates were found.",
        ["manifest.jsonを含む拡張フォルダはまだ検出されていません。対象拡張をChrome/Edgeへ通常Installしてから、この画面を開き直してください。"] = "No extension folder containing manifest.json has been detected yet. Install the target extension in Chrome/Edge normally, then reopen this window.",
        ["登録に失敗しました。"] = "Registration failed.",
        ["デスクトップ/フォルダ背景の右クリックメニューに『MvSticky 新規付箋』を追加しました。"] = "Added 'New MvSticky note' to the desktop/folder background context menu.",
        ["Win11では『その他のオプションを確認』側に表示される場合があります。"] = "On Windows 11 it may appear under 'Show more options'.",
        ["デスクトップ右クリックメニューから削除しました。"] = "Removed it from the desktop context menu.",
        ["この付箋を削除しますか？"] = "Delete this note?",
        ["削除後は『削除付箋履歴』から復元できます。"] = "After deletion, you can restore it from Deleted note history.",
        ["ダブルクリックで編集"] = "Double-click to edit",
        ["画像/URL/MP3/MP4をDropできます。"] = "You can drop images, URLs, MP3, and MP4 files.",
        ["ブラウザキャプチャ"] = "Browser capture",
        ["元ファイルなし"] = "Original file missing",
        ["追加色 "] = "Custom color ",
        ["更新中..."] = "Refreshing...",
        ["未更新"] = "Not refreshed",
        ["更新 "] = "Updated ",
        ["更新: "] = "Updated: ",
        ["添付 "] = "Attachments ",
        ["・他 "] = "- ",
        ["作成 "] = "Created ",
        ["削除 "] = "Deleted ",
        ["件 / Deleteで完全削除 / Enterで復元"] = " items / Delete: delete forever / Enter: restore",
        ["この履歴を完全削除しますか？"] = "Delete this history item forever?",
        ["付箋幅は 180〜1200 の数値で指定してください。"] = "Enter a note width from 180 to 1200.",
        ["付箋高さは 120〜900 の数値で指定してください。"] = "Enter a note height from 120 to 900.",
        ["フォントサイズは 8〜72 の数値で指定してください。"] = "Enter a font size from 8 to 72.",
        ["フォント色は #FF262219 のような形式で指定してください。"] = "Enter the font color in a format such as #FF262219.",
        ["GitHub Releaseを確認中..."] = "Checking GitHub Release...",
        ["最新版情報を取得できませんでした。"] = "Could not get the latest version information.",
        ["最新版があります: v"] = "A newer version is available: v",
        ["現在のバージョンは最新です。v"] = "You are on the latest version. v",
        ["最新版です。現在: v"] = "Latest version. Current: v",
        ["最新版確認に失敗しました。"] = "Failed to check the latest version.",
        ["最新版をダウンロードしてインストールします。"] = "Download and install the latest version.",
        ["MvStickyは一度終了してから自動で再起動します。"] = "MvSticky will close once and restart automatically.",
        ["続行しますか？"] = "Continue?",
        ["更新準備中..."] = "Preparing update...",
        ["更新に失敗しました。"] = "Update failed.",
        ["空ならWindowsのデフォルト音。wav / mp3 / wma / m4aなどを指定できます。"] = "Leave empty to use the Windows default sound. You can specify wav, mp3, wma, m4a, and similar audio files.",
        ["アラーム音を選択"] = "Select alarm sound",
        ["タイマーは1分以上の数値で入力してください。"] = "Enter a timer value of at least 1 minute.",
        ["時刻定刻のアラーム分は 0 ～ 59 で入力してください。"] = "Enter an hourly alarm minute from 0 to 59.",
        ["時間帯は HH:mm 形式で入力してください。"] = "Enter the time range in HH:mm format.",
        ["毎日定刻の時刻は HH:mm 形式で入力してください。"] = "Enter the daily time in HH:mm format.",
        ["ワンタイム時刻は HH:mm 形式で入力してください。"] = "Enter the one-time alarm time in HH:mm format.",
        ["付箋内ブラウザがまだ作成されていません。URLカードを一度表示してから試してください。"] = "The in-note browser has not been created yet. Open a URL card once and try again.",
        ["WebView2の初期化に失敗しました: "] = "WebView2 initialization failed: ",
        ["拡張機能有効オプション: ON"] = "Extension option: ON",
        ["拡張機能有効オプション: SDK/Runtime側で未確認"] = "Extension option: not confirmed by SDK/Runtime",
        ["WebView2: 未初期化"] = "WebView2: not initialized",
        ["WebView2: 初期化済み"] = "WebView2: initialized",
        ["注意: WebView2の標準APIでInstallできるのは、manifest.jsonを含む解凍済み拡張フォルダです。Chrome Web Storeは参照用に開きます。"] = "Note: WebView2 can install unpacked extension folders that contain manifest.json. Chrome Web Store is opened for reference only.",
        ["Chrome Web Storeを外部Chromeで開きました。付箋内ブラウザの表示URLは変更しません。"] = "Opened Chrome Web Store in external Chrome. The in-note browser URL was not changed.",
        ["Chrome Web Storeを外部Edgeで開きました。付箋内ブラウザの表示URLは変更しません。"] = "Opened Chrome Web Store in external Edge. The in-note browser URL was not changed.",
        ["Chrome Web Storeを外部既定ブラウザで開きました。"] = "Opened Chrome Web Store in the external default browser.",
        ["Chrome Web Storeを外部ブラウザで開けませんでした。"] = "Could not open Chrome Web Store in an external browser.",
        ["manifest.jsonを含む解凍済み拡張機能フォルダを選択してください"] = "Select an unpacked extension folder that contains manifest.json",
        ["選択フォルダに manifest.json がありません。"] = "The selected folder does not contain manifest.json.",
        ["Installしました。現在のブラウザへ再適用してReloadしました: "] = "Installed. Reapplied to the current browser and reloaded: ",
        ["Installに失敗しました。"] = "Install failed.",
        ["現在のブラウザをReloadしました。再適用 "] = "Reloaded the current browser. Reapplied ",
        ["拡張機能の再適用に失敗しました。"] = "Failed to reapply extensions.",
        ["Uninstallに失敗しました。"] = "Uninstall failed.",
        ["有効/無効の切替に失敗しました。"] = "Failed to switch enabled/disabled state.",
        ["現在のWebView2 SDK/Runtimeでは有効/無効切替APIを確認できませんでした。"] = "The current WebView2 SDK/Runtime does not expose a usable enable/disable API.",
        ["一覧で『有効』と表示されている場合は、拡張機能自体はInstall済みです。効きが戻らない場合は『拡張機能を再適用』を押してください。"] = "If the list shows 'Enabled', the extension is installed. If it stops working, press 'Reapply extensions'.",
        ["Install Helpの表示に失敗しました。"] = "Failed to show Install Help.",
        ["コピーしました: "] = "Copied: ",
        ["付箋キャプチャに失敗しました。"] = "Failed to capture this note.",
        ["付箋をキャプチャしました。画像ファイルを保存し、パスをクリップボードへコピーしました。"] = "Captured this note. The image file was saved and its path was copied to the clipboard.",
        ["操作に失敗しました。"] = "Operation failed.",
        [" を外部ブラウザで開けませんでした。手動でChrome/Edgeのアドレスバーへ入力してください。"] = " could not be opened in an external browser. Enter it manually in the Chrome/Edge address bar."
    };
}
