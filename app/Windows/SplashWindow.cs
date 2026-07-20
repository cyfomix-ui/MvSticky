using System;
using WpfBorder = System.Windows.Controls.Border;
using WpfImage = System.Windows.Controls.Image;
using WpfWindow = System.Windows.Window;
using WpfWindowStartupLocation = System.Windows.WindowStartupLocation;
using WpfWindowStyle = System.Windows.WindowStyle;
using WpfResizeMode = System.Windows.ResizeMode;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfStretch = System.Windows.Media.Stretch;
using WpfThickness = System.Windows.Thickness;
using WpfBitmapImage = System.Windows.Media.Imaging.BitmapImage;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class SplashWindow : WpfWindow
{
    public SplashWindow()
    {
        Title = "MvSticky";
        Width = 540;
        Height = 300;
        WindowStartupLocation = WpfWindowStartupLocation.CenterScreen;
        WindowStyle = WpfWindowStyle.None;
        ResizeMode = WpfResizeMode.NoResize;
        AllowsTransparency = true;
        Background = WpfBrushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;

        var image = new WpfImage
        {
            Source = new WpfBitmapImage(new Uri("pack://application:,,,/Assets/MvStickySplash.png", UriKind.Absolute)),
            Stretch = WpfStretch.Uniform,
            SnapsToDevicePixels = true
        };

        Content = new WpfBorder
        {
            Padding = new WpfThickness(0),
            Background = WpfBrushes.Transparent,
            Child = image
        };
    }
}
