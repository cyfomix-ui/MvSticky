using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using MvSticky.Services;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfGrid = System.Windows.Controls.Grid;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfMessageBox = System.Windows.MessageBox;
using WpfMessageBoxButton = System.Windows.MessageBoxButton;
using WpfMessageBoxImage = System.Windows.MessageBoxImage;
using WpfResizeMode = System.Windows.ResizeMode;
using WpfRowDefinition = System.Windows.Controls.RowDefinition;
using WpfSolidColorBrush = System.Windows.Media.SolidColorBrush;
using WpfStackPanel = System.Windows.Controls.StackPanel;
using WpfTextBlock = System.Windows.Controls.TextBlock;
using WpfTextWrapping = System.Windows.TextWrapping;
using WpfThickness = System.Windows.Thickness;
using WpfWindow = System.Windows.Window;
using WpfWindowStartupLocation = System.Windows.WindowStartupLocation;

namespace MvSticky.Windows;

/// <summary>
/// 起動時に新しいReleaseが見つかった場合だけ表示する更新案内ウィンドウ。
/// </summary>
public sealed class UpdateAvailableWindow : WpfWindow
{
    private readonly UpdateService _updateService;
    private readonly UpdateInfo _updateInfo;
    private readonly CancellationToken _applicationCancellationToken;
    private readonly WpfTextBlock _statusText;
    private readonly WpfButton _primaryButton;
    private readonly WpfButton _laterButton;
    private bool _operationStarted;

    public UpdateAvailableWindow(
        UpdateService updateService,
        UpdateInfo updateInfo,
        CancellationToken applicationCancellationToken)
    {
        _updateService = updateService;
        _updateInfo = updateInfo;
        _applicationCancellationToken = applicationCancellationToken;

        Title = UiText.T("MvSticky 更新のお知らせ", "MvSticky Update Available");
        Width = 520;
        Height = 330;
        ResizeMode = WpfResizeMode.NoResize;
        WindowStartupLocation = WpfWindowStartupLocation.CenterOwner;
        Background = new WpfSolidColorBrush(WpfColor.FromRgb(28, 28, 28));
        ShowInTaskbar = false;

        var root = new WpfGrid { Margin = new WpfThickness(24) };
        root.RowDefinitions.Add(new WpfRowDefinition { Height = System.Windows.GridLength.Auto });
        root.RowDefinitions.Add(new WpfRowDefinition { Height = new System.Windows.GridLength(1, System.Windows.GridUnitType.Star) });
        root.RowDefinitions.Add(new WpfRowDefinition { Height = System.Windows.GridLength.Auto });

        var heading = new WpfTextBlock
        {
            Text = UiText.T("新しいバージョンがあります", "A new version is available"),
            FontSize = 23,
            FontWeight = System.Windows.FontWeights.SemiBold,
            Foreground = WpfBrushes.White,
            Margin = new WpfThickness(0, 0, 0, 18)
        };
        root.Children.Add(heading);

        var releaseName = string.IsNullOrWhiteSpace(updateInfo.ReleaseName)
            ? UiText.T("（名称なし）", "(unnamed release)")
            : updateInfo.ReleaseName;

        var details = new WpfStackPanel();
        details.Children.Add(CreateLine(UiText.T("現在のバージョン", "Current version"), $"v{updateService.CurrentVersion}"));
        details.Children.Add(CreateLine(UiText.T("最新バージョン", "Latest version"), $"v{updateInfo.LatestVersion}"));
        details.Children.Add(CreateLine("Release", releaseName));

        _statusText = new WpfTextBlock
        {
            Text = string.IsNullOrWhiteSpace(updateInfo.AssetUrl)
                ? UiText.T(
                    "ダウンロード可能な .exe または .zip がありません。GitHub Releaseページを開きますか？",
                    "No downloadable .exe or .zip asset is available. Open the GitHub Release page?")
                : UiText.T(
                    "最新版をダウンロードしてインストールしますか？",
                    "Download and install the latest version?"),
            FontSize = 15,
            Foreground = new WpfSolidColorBrush(WpfColor.FromRgb(225, 225, 225)),
            TextWrapping = WpfTextWrapping.Wrap,
            Margin = new WpfThickness(0, 18, 0, 0)
        };
        details.Children.Add(_statusText);
        WpfGrid.SetRow(details, 1);
        root.Children.Add(details);

        var buttons = new WpfStackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            Margin = new WpfThickness(0, 22, 0, 0)
        };

        _laterButton = new WpfButton
        {
            Content = UiText.T("今回はしない", "Not now"),
            MinWidth = 120,
            Height = 36,
            Margin = new WpfThickness(0, 0, 10, 0),
            IsCancel = true
        };
        _laterButton.Click += (_, _) => Close();

        _primaryButton = new WpfButton
        {
            Content = string.IsNullOrWhiteSpace(updateInfo.AssetUrl)
                ? UiText.T("GitHub Releaseを開く", "Open GitHub Release")
                : "Download & Install",
            MinWidth = 160,
            Height = 36,
            IsDefault = true
        };
        _primaryButton.Click += PrimaryButton_Click;

        buttons.Children.Add(_laterButton);
        buttons.Children.Add(_primaryButton);
        WpfGrid.SetRow(buttons, 2);
        root.Children.Add(buttons);

        Content = root;
        UiText.ApplyToWindow(this);
    }

    private static WpfTextBlock CreateLine(string label, string value)
    {
        return new WpfTextBlock
        {
            Text = $"{label}: {value}",
            FontSize = 15,
            Foreground = WpfBrushes.White,
            TextWrapping = WpfTextWrapping.Wrap,
            Margin = new WpfThickness(0, 0, 0, 7)
        };
    }

    private async void PrimaryButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_operationStarted)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_updateInfo.AssetUrl))
        {
            OpenReleasePage();
            Close();
            return;
        }

        _operationStarted = true;
        SetBusy(UiText.T("更新準備中...", "Preparing update..."));

        try
        {
            var progress = new Progress<string>(message => _statusText.Text = message);
            await _updateService.DownloadAndInstallAsync(
                _updateInfo,
                progress,
                _applicationCancellationToken);
        }
        catch (OperationCanceledException) when (_applicationCancellationToken.IsCancellationRequested)
        {
            // アプリ終了中のキャンセルは通知せず終了する。
        }
        catch (Exception ex)
        {
            _operationStarted = false;
            _primaryButton.IsEnabled = true;
            _laterButton.IsEnabled = true;
            Cursor = null;
            _statusText.Text = UiText.T("更新処理に失敗しました。", "The update failed.");
            WpfMessageBox.Show(
                UiText.T("更新に失敗しました。\n", "Update failed.\n") + ex.Message,
                "MvSticky Update",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Error);
        }
    }

    private void SetBusy(string message)
    {
        _statusText.Text = message;
        _primaryButton.IsEnabled = false;
        _laterButton.IsEnabled = false;
        Cursor = System.Windows.Input.Cursors.Wait;
    }

    private void OpenReleasePage()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = string.IsNullOrWhiteSpace(_updateInfo.ReleaseUrl)
                    ? UpdateService.RepositoryUrl + "/releases"
                    : _updateInfo.ReleaseUrl,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(
                UiText.T("GitHub Releaseページを開けませんでした。\n", "Could not open the GitHub Release page.\n") + ex.Message,
                "MvSticky Update",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Warning);
        }
    }
}
