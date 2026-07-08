using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class WebThumbnailCaptureWindow : Window
{
    private readonly WebView2 _webView;

    public WebThumbnailCaptureWindow()
    {
        Width = 960;
        Height = 540;
        Left = -30000;
        Top = -30000;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = false;
        Opacity = 0.01;

        _webView = new WebView2
        {
            Width = 960,
            Height = 540
        };

        Content = _webView;
    }

    public async Task CaptureAsync(string url, string outputPath, int viewportWidth = 960, int viewportHeight = 540, double zoomFactor = 1.0)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        viewportWidth = Math.Clamp(viewportWidth, 320, 2400);
        viewportHeight = Math.Clamp(viewportHeight, 180, 1800);
        zoomFactor = Math.Clamp(zoomFactor, 0.25, 5.0);

        Width = viewportWidth;
        Height = viewportHeight;
        _webView.Width = viewportWidth;
        _webView.Height = viewportHeight;

        Show();
        await _webView.EnsureCoreWebView2Async();
        try
        {
            _webView.CoreWebView2.Profile.PreferredColorScheme =
                Microsoft.Web.WebView2.Core.CoreWebView2PreferredColorScheme.Light;
        }
        catch
        {
        }
        try
        {
            await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync("""
                try {
                    document.documentElement.style.colorScheme = 'light';
                    const meta = document.createElement('meta');
                    meta.name = 'color-scheme';
                    meta.content = 'light';
                    document.head && document.head.appendChild(meta);
                } catch(e) {}
                """);
        }
        catch
        {
        }
        _webView.ZoomFactor = zoomFactor;

        var tcs = new TaskCompletionSource<bool>();
        void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            _webView.NavigationCompleted -= OnNavigationCompleted;
            tcs.TrySetResult(e.IsSuccess);
        }

        _webView.NavigationCompleted += OnNavigationCompleted;
        _webView.Source = new Uri(url, UriKind.Absolute);

        var completed = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(12)));
        if (completed != tcs.Task)
        {
            _webView.NavigationCompleted -= OnNavigationCompleted;
        }

        await Task.Delay(1200);

        await using var stream = File.Create(outputPath);
        await _webView.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        try
        {
            _webView.Dispose();
        }
        catch
        {
        }

        base.OnClosed(e);
    }
}
