using System;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class BrowserExtensionPageWindow : Window
{
    private readonly string _url;
    private readonly WebView2 _browser;

    public BrowserExtensionPageWindow(string title, string url)
    {
        _url = url;
        Title = title;
        Width = 720;
        Height = 620;
        MinWidth = 480;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new TextBlock
        {
            Text = url,
            Margin = new Thickness(10, 7, 10, 7),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        root.Children.Add(header);

        _browser = new WebView2();
        Grid.SetRow(_browser, 1);
        root.Children.Add(_browser);
        Content = root;
        UiText.ApplyToWindow(this);

        Loaded += async (_, _) =>
        {
            try
            {
                await _browser.EnsureCoreWebView2Async(await WebView2EnvironmentService.GetEnvironmentAsync());
                _browser.CoreWebView2.Navigate(_url);
            }
            catch (Exception ex)
            {
                MessageBox.Show(UiText.T("拡張機能ページを開けませんでした。\n", "Could not open the extension page.\n") + ex.Message,
                    "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
                Close();
            }
        };
    }
}
