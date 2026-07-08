using System;
using System.Diagnostics;
using System.Threading.Tasks;
using MvSticky.Services;
using WpfBitmapImage = System.Windows.Media.Imaging.BitmapImage;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfFontWeights = System.Windows.FontWeights;
using WpfGrid = System.Windows.Controls.Grid;
using WpfGridLength = System.Windows.GridLength;
using WpfGridUnitType = System.Windows.GridUnitType;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfImage = System.Windows.Controls.Image;
using WpfResizeMode = System.Windows.ResizeMode;
using WpfRowDefinition = System.Windows.Controls.RowDefinition;
using WpfStackPanel = System.Windows.Controls.StackPanel;
using WpfStretch = System.Windows.Media.Stretch;
using WpfTextBlock = System.Windows.Controls.TextBlock;
using WpfThickness = System.Windows.Thickness;
using WpfTextWrapping = System.Windows.TextWrapping;
using WpfVerticalAlignment = System.Windows.VerticalAlignment;
using WpfWindow = System.Windows.Window;
using WpfWindowStartupLocation = System.Windows.WindowStartupLocation;
using WpfWindowStyle = System.Windows.WindowStyle;
using WpfSolidColorBrush = System.Windows.Media.SolidColorBrush;
using WpfMessageBox = System.Windows.MessageBox;
using WpfMessageBoxButton = System.Windows.MessageBoxButton;
using WpfMessageBoxImage = System.Windows.MessageBoxImage;
using WpfMessageBoxResult = System.Windows.MessageBoxResult;
using WpfCursor = System.Windows.Input.Cursor;
using WpfCursors = System.Windows.Input.Cursors;

namespace MvSticky.Windows;

public sealed class AboutWindow : WpfWindow
{
    private readonly UpdateService _updateService = new();
    private readonly WpfTextBlock _statusText;
    private readonly WpfButton _checkButton;
    private readonly WpfButton _installButton;
    private UpdateInfo? _latest;

    public AboutWindow()
    {
        Title = "MvSticky について";
        Width = 720;
        Height = 430;
        WindowStartupLocation = WpfWindowStartupLocation.CenterScreen;
        ResizeMode = WpfResizeMode.NoResize;
        WindowStyle = WpfWindowStyle.SingleBorderWindow;
        Background = new WpfSolidColorBrush(WpfColor.FromRgb(22, 22, 22));

        var root = new WpfGrid
        {
            Margin = new WpfThickness(20)
        };
        root.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new System.Windows.GridLength(190) });
        root.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new System.Windows.GridLength(1, System.Windows.GridUnitType.Star) });
        root.RowDefinitions.Add(new WpfRowDefinition { Height = new System.Windows.GridLength(1, System.Windows.GridUnitType.Star) });
        root.RowDefinitions.Add(new WpfRowDefinition { Height = System.Windows.GridLength.Auto });

        var icon = new WpfImage
        {
            Source = new WpfBitmapImage(new Uri("pack://application:,,,/Assets/MvStickyLogo.png", UriKind.Absolute)),
            Stretch = WpfStretch.Uniform,
            Width = 160,
            Height = 160,
            Margin = new WpfThickness(0, 0, 20, 0),
            VerticalAlignment = WpfVerticalAlignment.Top
        };
        WpfGrid.SetColumn(icon, 0);
        root.Children.Add(icon);

        var content = new WpfStackPanel
        {
            Margin = new WpfThickness(10, 0, 0, 0)
        };
        WpfGrid.SetColumn(content, 1);
        root.Children.Add(content);

        content.Children.Add(new WpfTextBlock
        {
            Text = "MvSticky v" + _updateService.CurrentVersion,
            FontSize = 24,
            Foreground = WpfBrushes.White,
            Margin = new WpfThickness(0, 4, 0, 18)
        });

        content.Children.Add(new WpfTextBlock
        {
            Text = "文字、画像、URL、音楽、動画をデスクトップへ貼り付けるメディア付箋アプリです。",
            FontSize = 16,
            Foreground = WpfBrushes.White,
            TextWrapping = WpfTextWrapping.Wrap,
            Margin = new WpfThickness(0, 0, 0, 16)
        });

        var github = new WpfTextBlock
        {
            Text = UpdateService.RepositoryUrl,
            FontSize = 15,
            Foreground = new WpfSolidColorBrush(WpfColor.FromRgb(105, 165, 255)),
            TextDecorations = System.Windows.TextDecorations.Underline,
            Cursor = WpfCursors.Hand,
            Margin = new WpfThickness(0, 0, 0, 18)
        };
        github.MouseLeftButtonUp += (_, _) => OpenUrl(UpdateService.RepositoryUrl);
        content.Children.Add(github);

        _statusText = new WpfTextBlock
        {
            Text = "GitHub Releaseの最新版を確認できます。",
            FontSize = 14,
            Foreground = new WpfSolidColorBrush(WpfColor.FromRgb(215, 215, 215)),
            TextWrapping = WpfTextWrapping.Wrap,
            Margin = new WpfThickness(0, 0, 0, 12)
        };
        content.Children.Add(_statusText);

        var updateButtons = new WpfStackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            Margin = new WpfThickness(0, 0, 0, 10)
        };

        _checkButton = new WpfButton
        {
            Content = "最新版を確認",
            Width = 120,
            Height = 32,
            Margin = new WpfThickness(0, 0, 8, 0)
        };
        _checkButton.Click += async (_, _) => await CheckUpdateAsync();

        _installButton = new WpfButton
        {
            Content = "Download & Install",
            Width = 150,
            Height = 32,
            IsEnabled = false
        };
        _installButton.Click += async (_, _) => await InstallUpdateAsync();

        updateButtons.Children.Add(_checkButton);
        updateButtons.Children.Add(_installButton);
        content.Children.Add(updateButtons);

        var close = new WpfButton
        {
            Content = "OK",
            Width = 110,
            Height = 34,
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            Margin = new WpfThickness(0, 14, 0, 0)
        };
        close.Click += (_, _) => Close();
        WpfGrid.SetRow(close, 1);
        WpfGrid.SetColumn(close, 1);
        root.Children.Add(close);

        Content = root;
        UiText.ApplyToWindow(this);

        Loaded += async (_, _) => await CheckUpdateAsync(silentWhenLatest: true);
    }

    private async Task CheckUpdateAsync(bool silentWhenLatest = false)
    {
        try
        {
            SetBusy(true, UiText.T("GitHub Releaseを確認中...", "Checking GitHub Release..."));
            _latest = await _updateService.CheckLatestAsync();

            if (_latest is null)
            {
                _statusText.Text = UiText.T("最新版情報を取得できませんでした。", "Could not get the latest version information.");
                return;
            }

            if (_latest.IsNewer)
            {
                _statusText.Text =
                    UiText.T($"最新版があります: v{_latest.LatestVersion}\n", $"A newer version is available: v{_latest.LatestVersion}\n") +
                    $"Release: {_latest.ReleaseName}\n" +
                    $"Asset: {_latest.AssetName}";
                _installButton.IsEnabled = !string.IsNullOrWhiteSpace(_latest.AssetUrl);
            }
            else
            {
                _statusText.Text = silentWhenLatest
                    ? UiText.T($"現在のバージョンは最新です。v{_updateService.CurrentVersion}", $"You are on the latest version. v{_updateService.CurrentVersion}")
                    : UiText.T($"最新版です。現在: v{_updateService.CurrentVersion} / GitHub: v{_latest.LatestVersion}", $"Latest version. Current: v{_updateService.CurrentVersion} / GitHub: v{_latest.LatestVersion}");
                _installButton.IsEnabled = false;
            }
        }
        catch (Exception ex)
        {
            _statusText.Text = UiText.T("最新版確認に失敗しました。\n", "Failed to check the latest version.\n") + ex.Message;
            _installButton.IsEnabled = false;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task InstallUpdateAsync()
    {
        if (_latest is null || !_latest.IsNewer)
        {
            return;
        }

        var result = WpfMessageBox.Show(
            UiText.T("最新版をダウンロードしてインストールします。\nMvStickyは一度終了してから自動で再起動します。\n\n続行しますか？", "Download and install the latest version.\nMvSticky will close once and restart automatically.\n\nContinue?"),
            "MvSticky Update",
            WpfMessageBoxButton.YesNo,
            WpfMessageBoxImage.Question);

        if (result != WpfMessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            SetBusy(true, UiText.T("更新準備中...", "Preparing update..."));
            var progress = new Progress<string>(message => _statusText.Text = message);
            await _updateService.DownloadAndInstallAsync(_latest, progress);
        }
        catch (Exception ex)
        {
            SetBusy(false);
            WpfMessageBox.Show(UiText.T("更新に失敗しました。\n", "Update failed.\n") + ex.Message, "MvSticky Update", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
        }
    }

    private void SetBusy(bool busy, string? message = null)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            _statusText.Text = message;
        }

        _checkButton.IsEnabled = !busy;
        if (busy)
        {
            _installButton.IsEnabled = false;
        }

        Cursor = busy ? WpfCursors.Wait : null;
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch
        {
            // URLを開けない場合は何もしない。
        }
    }
}
