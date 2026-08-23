using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MvSticky.Windows;

internal sealed class ThumbnailHoverPreviewWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    public ThumbnailHoverPreviewWindow(BitmapSource source, double scale, Brush? noteBackground = null)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SizeToContent = SizeToContent.Manual;

        var safeScale = Math.Clamp(scale, 0.25, 4.0);
        Width = Math.Max(48, source.Width * safeScale + 4);
        Height = Math.Max(48, source.Height * safeScale + 4);

        Content = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromArgb(210, 72, 72, 82)),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(6),
            // The captured body can contain transparency. Using black here made dark text
            // effectively disappear, so reuse the original sticky-note background instead.
            Background = noteBackground ?? new SolidColorBrush(Color.FromRgb(255, 252, 224)),
            SnapsToDevicePixels = true,
            Child = new Image
            {
                Source = source,
                Stretch = Stretch.Fill,
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            }
        };

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var style = GetWindowLong(hwnd, GwlExStyle);
            SetWindowLong(hwnd, GwlExStyle, style | WsExTransparent | WsExToolWindow | WsExNoActivate);
        };
    }
}
