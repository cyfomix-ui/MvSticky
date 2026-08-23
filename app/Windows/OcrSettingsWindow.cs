using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MvSticky.Services;
using WinFormsOpenFileDialog = System.Windows.Forms.OpenFileDialog;
using WinFormsDialogResult = System.Windows.Forms.DialogResult;

namespace MvSticky.Windows;

public sealed class OcrSettingsWindow : Window
{
    private readonly TextBox _pathBox;
    private readonly TextBox _langBox;
    private readonly TextBlock _statusText;
    private readonly TextBlock _langsText;
    private readonly Button _detectButton;

    public OcrSettingsWindow()
    {
        Title = UiText.T("MvSticky OCR設定 / Install確認", "MvSticky OCR Settings / Install Check");
        Width = 760;
        Height = 520;
        MinWidth = 640;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(18, 18, 22));
        Foreground = Brushes.WhiteSmoke;

        var settings = TesseractOcrService.LoadSettings();

        var root = new DockPanel { Margin = new Thickness(16) };
        Content = root;
        UiText.ApplyToWindow(this);

        var title = new TextBlock
        {
            Text = UiText.T("Tesseract OCR 設定", "Tesseract OCR Settings"),
            FontSize = 24,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 12)
        };
        DockPanel.SetDock(title, Dock.Top);
        root.Children.Add(title);

        var bottom = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);

        _detectButton = CreateButton(UiText.T("再検出", "Detect again"));
        _detectButton.Click += async (_, _) => await DetectAsync();
        bottom.Children.Add(_detectButton);

        var okButton = CreateButton("OK");
        okButton.Click += (_, _) =>
        {
            SaveFromBoxes();
            DialogResult = true;
            Close();
        };
        bottom.Children.Add(okButton);

        var closeButton = CreateButton(UiText.T("閉じる", "Close"));
        closeButton.Click += (_, _) => Close();
        bottom.Children.Add(closeButton);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        root.Children.Add(scroll);

        var panel = new StackPanel();
        scroll.Content = panel;

        panel.Children.Add(new TextBlock
        {
            Text = UiText.T(
                "画像メディアのOCRには tesseract.exe を使います。日本語/英語を読む場合は jpn と eng の言語データが必要です。",
                "Image OCR uses tesseract.exe. To read Japanese/English text, the jpn and eng language data files are required."),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12)
        });

        panel.Children.Add(CreateLabel(UiText.T("tesseract.exe の場所", "tesseract.exe path")));
        var pathRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        panel.Children.Add(pathRow);
        var browseButton = CreateButton(UiText.T("参照", "Browse"));
        browseButton.Click += (_, _) => BrowseTesseract();
        DockPanel.SetDock(browseButton, Dock.Right);
        pathRow.Children.Add(browseButton);
        _pathBox = CreateTextBox(settings.TesseractPath);
        pathRow.Children.Add(_pathBox);

        panel.Children.Add(CreateLabel(UiText.T("使用言語", "Languages")));
        _langBox = CreateTextBox(string.IsNullOrWhiteSpace(settings.Languages) ? "jpn+eng" : settings.Languages);
        _langBox.Margin = new Thickness(0, 0, 0, 10);
        panel.Children.Add(_langBox);

        _statusText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 8),
            Foreground = new SolidColorBrush(Color.FromRgb(220, 230, 255))
        };
        panel.Children.Add(_statusText);

        _langsText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
            Foreground = new SolidColorBrush(Color.FromRgb(190, 210, 200))
        };
        panel.Children.Add(_langsText);

        var helpPanel = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(76, 84, 110)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 8, 0, 0),
            Background = new SolidColorBrush(Color.FromRgb(26, 27, 34))
        };
        panel.Children.Add(helpPanel);
        var help = new StackPanel();
        helpPanel.Child = help;
        help.Children.Add(new TextBlock
        {
            Text = UiText.T("Install Help", "Install Help"),
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 8)
        });
        help.Children.Add(new TextBlock
        {
            Text = UiText.T(
                "1. Tesseract OCR for WindowsをInstallします。\n2. Install時に Japanese / English language data を選択します。\n3. tesseract.exeにPATHを通すか、この画面で場所を指定します。\n4. 確認は `tesseract --version` と `tesseract --list-langs` です。",
                "1. Install Tesseract OCR for Windows.\n2. Select Japanese / English language data during installation.\n3. Add tesseract.exe to PATH, or specify its path in this window.\n4. Check with `tesseract --version` and `tesseract --list-langs`."),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        });
        var linkRow = new StackPanel { Orientation = Orientation.Horizontal };
        help.Children.Add(linkRow);
        var openDownload = CreateButton(UiText.T("Downloadページを開く", "Open download page"));
        openDownload.Click += (_, _) => OpenExternal("https://tesseract-ocr.github.io/tessdoc/Downloads.html");
        linkRow.Children.Add(openDownload);
        var copyCheck = CreateButton(UiText.T("確認コマンドをコピー", "Copy check commands"));
        copyCheck.Click += (_, _) => Clipboard.SetText("tesseract --version\r\ntesseract --list-langs");
        linkRow.Children.Add(copyCheck);

        Loaded += async (_, _) => await DetectAsync();
    }

    private async Task DetectAsync()
    {
        SaveFromBoxes();
        _detectButton.IsEnabled = false;
        _statusText.Text = UiText.T("確認中...", "Checking...");
        _langsText.Text = string.Empty;
        try
        {
            var status = await TesseractOcrService.GetStatusAsync();
            if (status.IsAvailable)
            {
                _pathBox.Text = status.TesseractPath;
                _statusText.Text = UiText.T("検出OK: ", "Detected: ") + status.VersionText + Environment.NewLine + status.TesseractPath;
                var langs = status.Languages.Count == 0 ? UiText.T("言語データ一覧を取得できませんでした。", "Could not list language data.") : string.Join(", ", status.Languages);
                _langsText.Text = UiText.T("利用可能な言語: ", "Available languages: ") + langs;
            }
            else
            {
                _statusText.Text = UiText.T("未検出: ", "Not found: ") + status.ErrorMessage;
                _langsText.Text = UiText.T("通常は C:\\Program Files\\Tesseract-OCR\\tesseract.exe にInstallされます。", "It is usually installed at C:\\Program Files\\Tesseract-OCR\\tesseract.exe.");
            }
        }
        catch (Exception ex)
        {
            _statusText.Text = UiText.T("確認に失敗しました: ", "Check failed: ") + ex.Message;
        }
        finally
        {
            _detectButton.IsEnabled = true;
        }
    }

    private void SaveFromBoxes()
    {
        TesseractOcrService.SaveSettings(new TesseractOcrSettings
        {
            TesseractPath = _pathBox.Text.Trim(),
            Languages = string.IsNullOrWhiteSpace(_langBox.Text) ? "jpn+eng" : _langBox.Text.Trim()
        });
    }

    private void BrowseTesseract()
    {
        using var dialog = new WinFormsOpenFileDialog
        {
            Title = UiText.T("tesseract.exe を選択", "Select tesseract.exe"),
            Filter = "tesseract.exe|tesseract.exe|Executable (*.exe)|*.exe|All files (*.*)|*.*",
            FileName = "tesseract.exe"
        };
        if (dialog.ShowDialog() == WinFormsDialogResult.OK)
        {
            _pathBox.Text = dialog.FileName;
        }
    }

    private static TextBlock CreateLabel(string text) => new()
    {
        Text = text,
        FontWeight = FontWeights.Bold,
        Margin = new Thickness(0, 8, 0, 4)
    };

    private static TextBox CreateTextBox(string text) => new()
    {
        Text = text,
        Background = new SolidColorBrush(Color.FromRgb(30, 31, 38)),
        Foreground = Brushes.WhiteSmoke,
        BorderBrush = new SolidColorBrush(Color.FromRgb(86, 92, 118)),
        Padding = new Thickness(8),
        MinHeight = 32
    };

    private static Button CreateButton(string text) => new()
    {
        Content = text,
        MinWidth = 96,
        Height = 32,
        Margin = new Thickness(6, 0, 0, 0),
        Background = new SolidColorBrush(Color.FromRgb(32, 35, 48)),
        Foreground = Brushes.WhiteSmoke,
        BorderBrush = new SolidColorBrush(Color.FromRgb(90, 96, 125))
    };

    private static void OpenExternal(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
        }
    }
}
