using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace MvSticky.Services;

public enum NoteWindowCaptureMode
{
    ScreenThenPrintWindow,
    PrintWindowThenScreen
}

/// <summary>
/// Captures a sticky-note window without changing its position, size, visibility, or Z order.
/// Screen capture preserves the composed WebView2/video result; PrintWindow avoids unrelated
/// overlapping windows for ordinary WPF content.
/// </summary>
public static class NoteWindowCaptureService
{
    private const uint PwRenderFullContent = 0x00000002;
    private const int DefaultMinLongEdge = 320;
    private const int DefaultMaxLongEdge = 1200;

    public static byte[]? TryCapturePngNoUpscale(Window window, int maxLongEdge)
    {
        return TryCapturePng(window, 1, Math.Max(1, maxLongEdge), NoteWindowCaptureMode.ScreenThenPrintWindow);
    }

    public static byte[]? TryCapturePng(Window window)
    {
        // Keep deletion-history behavior compatible: prefer the actual composed screen result.
        return TryCapturePng(window, DefaultMinLongEdge, DefaultMaxLongEdge, NoteWindowCaptureMode.ScreenThenPrintWindow);
    }

    public static byte[]? TryCapturePng(
        Window window,
        int minLongEdge,
        int maxLongEdge,
        NoteWindowCaptureMode mode)
    {
        try
        {
            if (!window.IsVisible || window.WindowState == WindowState.Minimized || !window.IsLoaded)
            {
                return null;
            }

            // Finish pending WPF layout/render work before reading physical window pixels.
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);

            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || IsIconic(hwnd) || !GetWindowRect(hwnd, out var rect))
            {
                return null;
            }

            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            if (width <= 1 || height <= 1)
            {
                return null;
            }

            using var source = mode == NoteWindowCaptureMode.PrintWindowThenScreen
                ? TryCaptureWithPrintWindow(hwnd, width, height) ?? TryCaptureFromScreen(rect, width, height)
                : TryCaptureFromScreen(rect, width, height) ?? TryCaptureWithPrintWindow(hwnd, width, height);

            return source is null ? null : EncodeScaledPng(source, minLongEdge, maxLongEdge);
        }
        catch
        {
            // A single failed capture must never prevent deletion or opening the palette.
            return null;
        }
    }

    public static BitmapSource? TryCreateBitmapSource(byte[]? pngBytes)
    {
        if (pngBytes is null || pngBytes.Length == 0)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(pngBytes, writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private static Bitmap? TryCaptureWithPrintWindow(IntPtr hwnd, int width, int height)
    {
        Bitmap? bitmap = null;
        try
        {
            bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            var hdc = graphics.GetHdc();
            try
            {
                if (!PrintWindow(hwnd, hdc, PwRenderFullContent))
                {
                    bitmap.Dispose();
                    return null;
                }
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }

            // Some accelerated/HWND-hosted surfaces return an effectively blank bitmap.
            if (LooksBlank(bitmap))
            {
                bitmap.Dispose();
                return null;
            }

            return bitmap;
        }
        catch
        {
            bitmap?.Dispose();
            return null;
        }
    }

    private static Bitmap? TryCaptureFromScreen(WindowRect rect, int width, int height)
    {
        Bitmap? bitmap = null;
        try
        {
            bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new System.Drawing.Size(width, height), CopyPixelOperation.SourceCopy);
            return bitmap;
        }
        catch
        {
            bitmap?.Dispose();
            return null;
        }
    }

    private static bool LooksBlank(Bitmap bitmap)
    {
        // Sample a small grid rather than scanning every pixel. A uniformly black/transparent
        // PrintWindow result is treated as failure so CopyFromScreen can preserve hosted content.
        var first = bitmap.GetPixel(0, 0);
        var differing = 0;
        const int samples = 6;
        for (var y = 0; y < samples; y++)
        {
            var py = Math.Min(bitmap.Height - 1, y * Math.Max(1, bitmap.Height - 1) / (samples - 1));
            for (var x = 0; x < samples; x++)
            {
                var px = Math.Min(bitmap.Width - 1, x * Math.Max(1, bitmap.Width - 1) / (samples - 1));
                var color = bitmap.GetPixel(px, py);
                if (Math.Abs(color.R - first.R) + Math.Abs(color.G - first.G) + Math.Abs(color.B - first.B) + Math.Abs(color.A - first.A) > 18)
                {
                    differing++;
                }
            }
        }

        var nearlyBlack = first.R < 8 && first.G < 8 && first.B < 8;
        var transparent = first.A < 8;
        return differing == 0 && (nearlyBlack || transparent);
    }

    private static byte[] EncodeScaledPng(Bitmap source, int minLongEdge, int maxLongEdge)
    {
        minLongEdge = Math.Max(1, minLongEdge);
        maxLongEdge = Math.Max(minLongEdge, maxLongEdge);

        var longEdge = Math.Max(source.Width, source.Height);
        var targetLongEdge = Math.Clamp(longEdge, minLongEdge, maxLongEdge);
        var scale = (double)targetLongEdge / longEdge;
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));

        using var output = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(output))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.SmoothingMode = SmoothingMode.HighQuality;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(source, new Rectangle(0, 0, width, height));
        }

        using var stream = new MemoryStream();
        output.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out WindowRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
