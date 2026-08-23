using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using MvSticky.Cloud;
using MvSticky.Models;
using MvSticky.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using DrawingColor = System.Drawing.Color;

namespace MvSticky.Windows;

public sealed class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly ICloudTransferService _cloudService;
    private readonly Action _saveSettings;
    private readonly TextBox _widthBox;
    private readonly TextBox _heightBox;
    private readonly ComboBox _fontFamilyBox;
    private readonly TextBox _fontSizeBox;
    private readonly TextBox _fontColorBox;
    private readonly TextBox _thumbnailHoverScaleBox;
    private readonly CheckBox _thumbnailHoverPreviewEnabled;
    private readonly TextBox _stickySaverMinutesBox;
    private readonly ComboBox _stickySaverOpacityBox;
    private readonly CheckBox _cloudEnabled;
    private readonly TextBlock _accountText;
    private readonly CheckBox _includeImages;
    private readonly CheckBox _includeDocuments;
    private readonly CheckBox _includeAudio;
    private readonly CheckBox _includeVideo;
    private readonly CheckBox _includeOther;
    private readonly CheckBox _includePwaPreview;
    private readonly TextBox _limitBox;

    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(24, 24, 28));
    private static readonly Brush MainForeground = new SolidColorBrush(Color.FromRgb(238, 238, 242));
    private static readonly Brush SubForeground = new SolidColorBrush(Color.FromRgb(180, 184, 198));
    private static readonly Brush InputBackground = new SolidColorBrush(Color.FromRgb(18, 19, 24));
    private static readonly Brush PanelBorder = new SolidColorBrush(Color.FromRgb(86, 88, 104));
    private static readonly Brush ButtonBackground = new SolidColorBrush(Color.FromRgb(38, 40, 48));

    public SettingsWindow(AppSettings settings, ICloudTransferService cloudService, Action saveSettings)
    {
        _settings = settings;
        _cloudService = cloudService;
        _saveSettings = saveSettings;
        Title = UiText.T("MvSticky 設定", "MvSticky Settings");
        Width = 580;
        Height = 590;
        MinWidth = 520;
        MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = WindowBackground;
        Foreground = MainForeground;

        _widthBox = CreateTextBox(_settings.DefaultNoteWidth.ToString(CultureInfo.InvariantCulture));
        _heightBox = CreateTextBox(_settings.DefaultNoteHeight.ToString(CultureInfo.InvariantCulture));
        _fontFamilyBox = CreateFontComboBox(_settings.DefaultFontFamily);
        _fontSizeBox = CreateTextBox(_settings.DefaultFontSize.ToString(CultureInfo.InvariantCulture));
        _fontColorBox = CreateTextBox(_settings.DefaultFontColor);
        _thumbnailHoverScaleBox = CreateTextBox(Math.Clamp(_settings.ThumbnailHoverScale, 0.25, 4.0).ToString("0.##", CultureInfo.InvariantCulture));
        _thumbnailHoverPreviewEnabled = CreateCheckBox(UiText.T("プレビューを表示する", "Show thumbnail preview"), _settings.ThumbnailHoverPreviewEnabled);
        _stickySaverMinutesBox = CreateTextBox(Math.Clamp(_settings.StickySaverIdleMinutes, 1, 1440).ToString(CultureInfo.InvariantCulture));
        _stickySaverOpacityBox = CreateStickySaverOpacityComboBox(Math.Clamp(_settings.StickySaverOpacityPercent, 10, 90));
        _cloudEnabled = CreateCheckBox(UiText.T("Cloud転送をする", "Enable Cloud transfer"), _settings.CloudTransferEnabled);
        _accountText = new TextBlock { Text = string.IsNullOrWhiteSpace(_settings.CloudAccountDisplayName) ? UiText.T("未ログイン", "Not signed in") : _settings.CloudAccountDisplayName, Foreground = MainForeground, VerticalAlignment = VerticalAlignment.Center };
        _includeImages = CreateCheckBox(UiText.T("画像", "Images"), _settings.CloudIncludeImages);
        _includeDocuments = CreateCheckBox(UiText.T("PDF・ドキュメント", "PDF and documents"), _settings.CloudIncludeDocuments);
        _includeAudio = CreateCheckBox(UiText.T("音声", "Audio"), _settings.CloudIncludeAudio);
        _includeVideo = CreateCheckBox(UiText.T("動画", "Video"), _settings.CloudIncludeVideo);
        _includeOther = CreateCheckBox(UiText.T("その他の添付ファイル", "Other attachments"), _settings.CloudIncludeOtherMedia);
        _includePwaPreview = CreateCheckBox(UiText.T("PWA用の付箋プレビューを転送する", "Transfer sticky previews for PWA"), _settings.CloudIncludePwaPreview);
        _limitBox = CreateTextBox(Math.Clamp(_settings.CloudTransferLimitMb, 1, 256).ToString(CultureInfo.InvariantCulture));

        var root = new DockPanel { Margin = new Thickness(14) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var save = CreateButton(UiText.T("保存", "Save"), 86); save.Margin = new Thickness(0, 0, 8, 0); save.Click += (_, _) => SaveAndClose();
        var cancel = CreateButton(UiText.T("キャンセル", "Cancel"), 96); cancel.Click += (_, _) => Close();
        buttons.Children.Add(save); buttons.Children.Add(cancel);
        DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);

        var tabs = new TabControl
        {
            Background = WindowBackground,
            Foreground = MainForeground,
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(1),
            ItemContainerStyle = CreateSettingsTabItemStyle()
        };
        tabs.Items.Add(new TabItem { Header = UiText.T("一般", "General"), Content = BuildGeneralTab() });
        tabs.Items.Add(new TabItem { Header = "Cloud", Content = BuildCloudTab() });
        root.Children.Add(tabs);
        Content = root;
        UiText.ApplyToWindow(this);
    }


    private static Style CreateSettingsTabItemStyle()
    {
        var normalText = new SolidColorBrush(Color.FromRgb(137, 195, 255));
        var normalBorder = new SolidColorBrush(Color.FromRgb(88, 132, 184));
        var selectedBackground = new SolidColorBrush(Color.FromRgb(48, 67, 96));
        var selectedBorder = new SolidColorBrush(Color.FromRgb(116, 184, 255));

        var style = new Style(typeof(TabItem));
        style.Setters.Add(new Setter(Control.ForegroundProperty, normalText));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, normalBorder));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(14, 7, 14, 7)));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 0)));

        var border = new FrameworkElementFactory(typeof(System.Windows.Controls.Border));
        border.SetBinding(System.Windows.Controls.Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(System.Windows.Controls.Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(System.Windows.Controls.Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(4, 4, 0, 0));
        border.SetValue(System.Windows.Controls.Border.PaddingProperty, new Thickness(1));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenter.SetBinding(FrameworkElement.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.AppendChild(presenter);

        var template = new ControlTemplate(typeof(TabItem)) { VisualTree = border };
        var selected = new Trigger { Property = TabItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.BackgroundProperty, selectedBackground));
        selected.Setters.Add(new Setter(Control.BorderBrushProperty, selectedBorder));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        selected.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        template.Triggers.Add(selected);

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BorderBrushProperty, selectedBorder));
        template.Triggers.Add(hover);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    private UIElement BuildGeneralTab()
    {
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(CreateRow(UiText.T("既定の付箋幅", "Default note width"), _widthBox));
        panel.Children.Add(CreateRow(UiText.T("既定の付箋高さ", "Default note height"), _heightBox));
        panel.Children.Add(CreateRow(UiText.T("既定フォント", "Default font"), _fontFamilyBox));
        panel.Children.Add(CreateRow(UiText.T("既定フォントサイズ", "Default font size"), _fontSizeBox));
        panel.Children.Add(CreateRow(UiText.T("既定フォント色", "Default font color"), CreateColorPickerEditor(_fontColorBox)));
        panel.Children.Add(CreateRow(UiText.T("サムネイル表示", "Thumbnail display"), _thumbnailHoverPreviewEnabled));
        panel.Children.Add(CreateRow(UiText.T("サムネイル ホーバー倍率", "Thumbnail hover scale"), _thumbnailHoverScaleBox));
        panel.Children.Add(new TextBlock { Text = UiText.T("「プレビューを表示する」がONの場合、サムネイル付箋へマウスを置くとカーソル付近に内容を指定倍率で表示します（0.25～4.0、既定1.0）。", "When Show thumbnail preview is enabled, hovering over a thumbnail note shows its contents near the pointer at this scale (0.25-4.0, default 1.0)."), Foreground = SubForeground, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(CreateRow(UiText.T("付箋セーバー待機時間（分）", "Sticky saver idle time (minutes)"), _stickySaverMinutesBox));
        panel.Children.Add(CreateRow(UiText.T("付箋透過度", "Sticky saver opacity"), _stickySaverOpacityBox));
        panel.Children.Add(new TextBlock { Text = UiText.T("付箋セーバーが有効な場合、操作がない状態が指定時間続くと、付箋を10%ずつ段階的に薄くし、設定した表示濃度で停止します。", "When Sticky Saver is enabled, inactive notes fade in 10% steps and stop at the configured opacity."), Foreground = SubForeground, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = UiText.T("フォント色は #FF262219 のようなARGB形式で指定します。", "Use an ARGB value such as #FF262219."), Foreground = SubForeground, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap });
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private UIElement BuildCloudTab()
    {
        var panel = new StackPanel { Margin = new Thickness(16) };
        if (!GoogleOAuthConfiguration.IsOfficialCloudBuild)
        {
            panel.Children.Add(Section(UiText.T("Cloud転送", "Cloud transfer")));
            panel.Children.Add(new TextBlock
            {
                Text = UiText.T(
                    "このビルドにはGoogle Drive連携設定が含まれていません。\nCloud転送を利用する場合は、公式GitHub Release版をご利用ください。",
                    "This build does not include Google Drive integration.\nUse the official GitHub Release to use Cloud transfer."),
                Foreground = MainForeground,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 14)
            });
            var releaseButton = CreateButton(UiText.T("公式Releaseページを開く", "Open official Releases"), 190);
            releaseButton.Click += (_, _) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(GoogleOAuthConfiguration.OfficialReleaseUrl) { UseShellExecute = true }); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Error); }
            };
            panel.Children.Add(releaseButton);
            panel.Children.Add(new TextBlock
            {
                Text = UiText.T("ローカル付箋、保存、バックアップ機能は通常どおり利用できます。", "Local notes, saving, and backup remain fully available."),
                Foreground = SubForeground, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0)
            });
            return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        panel.Children.Add(_cloudEnabled);
        panel.Children.Add(Section(UiText.T("保存先", "Provider")));
        panel.Children.Add(new RadioButton { Content = "Google Drive", IsChecked = true, GroupName = "CloudProvider", Foreground = MainForeground, Margin = new Thickness(0, 2, 0, 2) });
        panel.Children.Add(new RadioButton { Content = UiText.T("OneDrive（準備中）", "OneDrive (coming later)"), IsChecked = false, IsEnabled = false, GroupName = "CloudProvider", Foreground = SubForeground, Margin = new Thickness(0, 2, 0, 2) });
        panel.Children.Add(Section(UiText.T("Googleアカウント", "Google account")));
        panel.Children.Add(_accountText);
        var authButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 4) };
        var login = CreateButton(UiText.T("Googleへログイン", "Sign in to Google"), 150); login.Margin = new Thickness(0, 0, 8, 0); login.Click += async (_, _) => await LoginAsync();
        var logout = CreateButton(UiText.T("ログアウト", "Sign out"), 100); logout.Click += async (_, _) => await LogoutAsync();
        authButtons.Children.Add(login); authButtons.Children.Add(logout); panel.Children.Add(authButtons);
        panel.Children.Add(Section(UiText.T("転送する内容", "Transfer contents")));
        panel.Children.Add(CreateCheckBox(UiText.T("付箋本文・タイトル・表示設定", "Note text, title, and display settings"), true, enabled: false));
        panel.Children.Add(_includeImages); panel.Children.Add(_includeDocuments); panel.Children.Add(_includeAudio); panel.Children.Add(_includeVideo); panel.Children.Add(_includeOther);
        panel.Children.Add(_includePwaPreview);
        panel.Children.Add(Section(UiText.T("付箋1件あたりの転送上限", "Per-note transfer limit")));
        var limitPanel = new StackPanel { Orientation = Orientation.Horizontal };
        _limitBox.Width = 90; limitPanel.Children.Add(_limitBox); limitPanel.Children.Add(new TextBlock { Text = " MB", Foreground = MainForeground, VerticalAlignment = VerticalAlignment.Center });
        panel.Children.Add(limitPanel);
        panel.Children.Add(new TextBlock { Text = UiText.T("上限を超える付箋はCloudへ転送されません。ローカルデータは変更されません。", "Notes over the limit are not sent to Cloud. Local data is unchanged."), Foreground = SubForeground, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private async Task LoginAsync()
    {
        if (!GoogleOAuthConfiguration.IsOfficialCloudBuild) return;
        try
        {
            await _cloudService.AuthenticateAsync(CancellationToken.None);
            var account = await _cloudService.GetAccountAsync(CancellationToken.None);
            _settings.CloudAccountDisplayName = account?.DisplayName ?? string.Empty;
            _accountText.Text = string.IsNullOrWhiteSpace(_settings.CloudAccountDisplayName) ? UiText.T("ログイン済み", "Signed in") : _settings.CloudAccountDisplayName;
            _saveSettings();
        }
        catch (OperationCanceledException) { MessageBox.Show(UiText.T("Googleログインはキャンセルされました。", "Google sign-in was cancelled."), "MvSticky"); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private async Task LogoutAsync()
    {
        if (!GoogleOAuthConfiguration.IsOfficialCloudBuild) return;
        await _cloudService.LogoutAsync(CancellationToken.None);
        _settings.CloudAccountDisplayName = string.Empty;
        _accountText.Text = UiText.T("未ログイン", "Not signed in");
        _saveSettings();
    }

    private void SaveAndClose()
    {
        if (!TryReadDouble(_widthBox.Text, 180, 1200, out var width)) { MessageBox.Show(UiText.T("付箋幅は 180〜1200 の数値で指定してください。", "Enter a note width from 180 to 1200."), "MvSticky"); return; }
        if (!TryReadDouble(_heightBox.Text, 120, 900, out var height)) { MessageBox.Show(UiText.T("付箋高さは 120〜900 の数値で指定してください。", "Enter a note height from 120 to 900."), "MvSticky"); return; }
        if (!TryReadDouble(_fontSizeBox.Text, 8, 72, out var fontSize)) { MessageBox.Show(UiText.T("フォントサイズは 8〜72 の数値で指定してください。", "Enter a font size from 8 to 72."), "MvSticky"); return; }
        if (!TryReadDouble(_thumbnailHoverScaleBox.Text, 0.25, 4.0, out var thumbnailHoverScale)) { MessageBox.Show(UiText.T("サムネイル ホーバー倍率は 0.25～4.0 の数値で指定してください。", "Enter a thumbnail hover scale from 0.25 to 4.0."), "MvSticky"); return; }
        if (!int.TryParse(_stickySaverMinutesBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var stickySaverMinutes) || stickySaverMinutes < 1 || stickySaverMinutes > 1440) { MessageBox.Show(UiText.T("付箋セーバー待機時間は1～1440分の整数で指定してください。", "Enter a Sticky Saver idle time from 1 to 1440 minutes."), "MvSticky"); return; }
        if (_stickySaverOpacityBox.SelectedValue is not int stickySaverOpacity || stickySaverOpacity < 10 || stickySaverOpacity > 90 || stickySaverOpacity % 10 != 0) { MessageBox.Show(UiText.T("付箋透過度は90%～10%を10%刻みで指定してください。", "Choose a Sticky Saver opacity from 90% to 10% in 10% steps."), "MvSticky"); return; }
        if (!int.TryParse(_limitBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var limit) || limit < 1 || limit > 256) { MessageBox.Show(UiText.T("転送上限は1～256MBの整数で指定してください。", "Enter an integer Cloud limit from 1 to 256 MB."), "MvSticky"); return; }
        var fontColor = string.IsNullOrWhiteSpace(_fontColorBox.Text) ? "#FF262219" : _fontColorBox.Text.Trim();
        try { _ = ColorConverter.ConvertFromString(fontColor); } catch { MessageBox.Show(UiText.T("フォント色は #FF262219 のような形式で指定してください。", "Enter the font color in a format such as #FF262219."), "MvSticky"); return; }
        _settings.DefaultNoteWidth = width; _settings.DefaultNoteHeight = height; _settings.DefaultFontFamily = string.IsNullOrWhiteSpace(_fontFamilyBox.Text) ? "Yu Gothic UI" : _fontFamilyBox.Text.Trim(); _settings.DefaultFontSize = fontSize; _settings.DefaultFontColor = fontColor; _settings.ThumbnailHoverScale = thumbnailHoverScale; _settings.ThumbnailHoverPreviewEnabled = _thumbnailHoverPreviewEnabled.IsChecked == true; _settings.StickySaverIdleMinutes = stickySaverMinutes; _settings.StickySaverOpacityPercent = stickySaverOpacity;
        if (GoogleOAuthConfiguration.IsOfficialCloudBuild)
        {
            _settings.CloudTransferEnabled = _cloudEnabled.IsChecked == true; _settings.CloudProvider = "GoogleDrive"; _settings.CloudIncludeImages = _includeImages.IsChecked == true; _settings.CloudIncludeDocuments = _includeDocuments.IsChecked == true; _settings.CloudIncludeAudio = _includeAudio.IsChecked == true; _settings.CloudIncludeVideo = _includeVideo.IsChecked == true; _settings.CloudIncludeOtherMedia = _includeOther.IsChecked == true; _settings.CloudIncludePwaPreview = _includePwaPreview.IsChecked == true; _settings.CloudTransferLimitMb = limit;
        }
        DialogResult = true; Close();
    }

    private static TextBlock Section(string text) => new() { Text = text, FontWeight = FontWeights.SemiBold, Foreground = MainForeground, Margin = new Thickness(0, 14, 0, 6) };
    private static CheckBox CreateCheckBox(string text, bool value, bool enabled = true) => new() { Content = text, IsChecked = value, IsEnabled = enabled, Foreground = MainForeground, Margin = new Thickness(0, 2, 0, 2) };
    private static Button CreateButton(string text, double width) => new() { Content = text, Width = width, Height = 30, Background = ButtonBackground, Foreground = MainForeground, BorderBrush = PanelBorder };
    private static TextBox CreateTextBox(string text) => new() { Text = text, VerticalContentAlignment = VerticalAlignment.Center, Height = 28, Background = InputBackground, Foreground = MainForeground, BorderBrush = PanelBorder, CaretBrush = MainForeground };
    private static ComboBox CreateStickySaverOpacityComboBox(int selected)
    {
        var combo = new ComboBox
        {
            Height = 28,
            Background = InputBackground,
            Foreground = Brushes.Black,
            BorderBrush = PanelBorder,
            IsEditable = false,
            SelectedValuePath = "Tag"
        };
        for (var value = 90; value >= 10; value -= 10)
        {
            combo.Items.Add(new ComboBoxItem { Content = $"{value}%", Tag = value });
        }
        combo.SelectedValue = selected;
        return combo;
    }

    private static ComboBox CreateFontComboBox(string selected) { var c = new ComboBox { IsEditable = true, Height = 28, Background = InputBackground, Foreground = Brushes.Black, BorderBrush = PanelBorder }; foreach (var f in new[] { "Yu Gothic UI", "Meiryo", "Segoe UI", "Consolas", "Impact", "MS Gothic", "BIZ UDPGothic" }) c.Items.Add(f); c.Text = selected; return c; }
    private static Grid CreateRow(string label, UIElement editor) { var g = new Grid { Margin = new Thickness(0, 0, 0, 8) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); var l = new Label { Content = label, Foreground = MainForeground, Padding = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center }; Grid.SetColumn(l, 0); g.Children.Add(l); Grid.SetColumn(editor, 1); g.Children.Add(editor); return g; }
    private UIElement CreateColorPickerEditor(TextBox box) { var p = new StackPanel { Orientation = Orientation.Horizontal }; box.Width = 180; p.Children.Add(box); var b = CreateButton(UiText.T("選択...", "Choose..."), 78); b.Margin = new Thickness(8, 0, 0, 0); b.Height = 28; b.Click += (_, _) => { var c = PickColor(box.Text); if (c is not null) box.Text = c; }; p.Children.Add(b); return p; }
    private static string? PickColor(string initial) { try { using var d = new Forms.ColorDialog { FullOpen = true, AnyColor = true, Color = ToDrawingColor(initial) }; if (d.ShowDialog() == Forms.DialogResult.OK) return $"#{d.Color.A:X2}{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}"; } catch { } return null; }
    private static DrawingColor ToDrawingColor(string color) { try { if (ColorConverter.ConvertFromString(color) is Color c) return DrawingColor.FromArgb(c.A, c.R, c.G, c.B); } catch { } return DrawingColor.FromArgb(255, 38, 34, 25); }
    private static bool TryReadDouble(string text, double min, double max, out double value) { if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)) return false; return value >= min && value <= max; }
}
