using System;
using System.Reflection;
using WpfBorder = System.Windows.Controls.Border;
using WpfGrid = System.Windows.Controls.Grid;
using WpfImage = System.Windows.Controls.Image;
using WpfTextBlock = System.Windows.Controls.TextBlock;
using WpfWindow = System.Windows.Window;
using WpfWindowStartupLocation = System.Windows.WindowStartupLocation;
using WpfWindowStyle = System.Windows.WindowStyle;
using WpfResizeMode = System.Windows.ResizeMode;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfFontWeights = System.Windows.FontWeights;
using WpfStretch = System.Windows.Media.Stretch;
using WpfThickness = System.Windows.Thickness;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfVerticalAlignment = System.Windows.VerticalAlignment;
using WpfBitmapImage = System.Windows.Media.Imaging.BitmapImage;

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

        var version = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        if (string.IsNullOrWhiteSpace(version))
        {
            version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";
        }
        var plusIndex = version.IndexOf('+');
        if (plusIndex >= 0) version = version[..plusIndex];

        var versionText = new WpfTextBlock
        {
            Text = $"v{version}",
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = WpfVerticalAlignment.Bottom,
            Margin = new WpfThickness(0, 0, 18, 14),
            FontSize = 13,
            FontWeight = WpfFontWeights.SemiBold,
            Foreground = System.Windows.Media.Brushes.DarkSlateGray,
            Opacity = 0.82
        };

        var grid = new WpfGrid();
        grid.Children.Add(image);
        grid.Children.Add(versionText);

        Content = new WpfBorder
        {
            Padding = new WpfThickness(0),
            Background = WpfBrushes.Transparent,
            Child = grid
        };
    }
}
