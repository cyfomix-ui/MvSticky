using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace MvSticky.Services;

internal static class NativeWindowCaptureService
{
    private const uint PwRenderFullContent = 0x00000002;

    public static bool TrySavePng(IntPtr hwnd, Rectangle fallbackBounds, string outputPath)
    {
        if (hwnd == IntPtr.Zero || fallbackBounds.Width < 2 || fallbackBounds.Height < 2)
        {
            return false;
        }

        using var bitmap = TryCapturePrintWindow(hwnd, fallbackBounds.Width, fallbackBounds.Height)
                           ?? TryCaptureScreen(fallbackBounds);
        if (bitmap is null)
        {
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        bitmap.Save(outputPath, ImageFormat.Png);
        return true;
    }

    private static Bitmap? TryCapturePrintWindow(IntPtr hwnd, int width, int height)
    {
        try
        {
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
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

            return IsLikelyBlank(bitmap) ? DisposeAndNull(bitmap) : bitmap;
        }
        catch
        {
            return null;
        }
    }

    private static Bitmap? TryCaptureScreen(Rectangle bounds)
    {
        try
        {
            var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private static bool IsLikelyBlank(Bitmap bitmap)
    {
        try
        {
            var points = new[]
            {
                new Point(bitmap.Width / 4, bitmap.Height / 4),
                new Point(bitmap.Width / 2, bitmap.Height / 2),
                new Point(bitmap.Width * 3 / 4, bitmap.Height * 3 / 4)
            };
            var first = bitmap.GetPixel(points[0].X, points[0].Y);
            return Math.Abs(first.R - bitmap.GetPixel(points[1].X, points[1].Y).R) < 2 &&
                   Math.Abs(first.G - bitmap.GetPixel(points[1].X, points[1].Y).G) < 2 &&
                   Math.Abs(first.B - bitmap.GetPixel(points[1].X, points[1].Y).B) < 2 &&
                   Math.Abs(first.R - bitmap.GetPixel(points[2].X, points[2].Y).R) < 2 &&
                   Math.Abs(first.G - bitmap.GetPixel(points[2].X, points[2].Y).G) < 2 &&
                   Math.Abs(first.B - bitmap.GetPixel(points[2].X, points[2].Y).B) < 2;
        }
        catch
        {
            return false;
        }
    }

    private static Bitmap? DisposeAndNull(Bitmap bitmap)
    {
        bitmap.Dispose();
        return null;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint flags);
}
