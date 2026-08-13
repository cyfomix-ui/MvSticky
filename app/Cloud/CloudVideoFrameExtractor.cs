using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace MvSticky.Cloud;

internal static class CloudVideoFrameExtractor
{
    private static readonly double[] FixedCandidateOffsetsSeconds = { 0.1, 0.75, 1.5, 3.0, 5.0, 0.0 };

    public static byte[]? TryExtract(string source)
    {
        if (!File.Exists(source)) return null;

        byte[]? best = null;
        var bestScore = double.NegativeInfinity;

        var duration = TryGetDurationSeconds(source);
        var offsets = duration is > 0
            ? new[] { 0.1, duration.Value * 0.05, duration.Value * 0.10, duration.Value * 0.25, duration.Value * 0.50 }.Concat(FixedCandidateOffsetsSeconds).Distinct().Where(x => x >= 0 && x < duration.Value).ToArray()
            : FixedCandidateOffsetsSeconds;

        foreach (var seconds in offsets)
        {
            var bytes = TryExtractAtOffset(source, seconds);
            if (bytes is null || bytes.Length == 0) continue;
            var score = ScoreFrame(bytes);
            if (score > bestScore)
            {
                best = bytes;
                bestScore = score;
            }

            if (score >= 18)
            {
                return bytes;
            }
        }

        var shell = TryExtractShellThumbnail(source);
        if (shell is { Length: > 0 })
        {
            var shellScore = ScoreFrame(shell);
            if (shellScore >= bestScore)
            {
                return shell;
            }
        }

        return best ?? shell;
    }

    private static double? TryGetDurationSeconds(string source)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "ffprobe",
                Arguments = $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{source}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var process = Process.Start(psi);
            if (process is null) return null;
            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(5000)) { try { process.Kill(true); } catch { } return null; }
            return double.TryParse(output.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var seconds) && seconds > 0 ? seconds : null;
        }
        catch { return null; }
    }

    private static byte[]? TryExtractAtOffset(string source, double seconds)
    {
        var temp = Path.Combine(Path.GetTempPath(), $"mvsticky-frame-{Guid.NewGuid():N}.jpg");
        try
        {
            var offset = seconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            var psi = new ProcessStartInfo
            {
                FileName = "ffmpeg",
                Arguments = $"-hide_banner -loglevel error -y -ss {offset} -i \"{source}\" -frames:v 1 -q:v 3 \"{temp}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            using var process = Process.Start(psi);
            if (process is null) return null;
            if (!process.WaitForExit(15000))
            {
                try { process.Kill(true); } catch { }
                return null;
            }

            return process.ExitCode == 0 && File.Exists(temp) ? File.ReadAllBytes(temp) : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    private static double ScoreFrame(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: false);
            using var bitmap = new Bitmap(image);
            var stepX = Math.Max(1, bitmap.Width / 32);
            var stepY = Math.Max(1, bitmap.Height / 32);
            double sum = 0;
            double sumSq = 0;
            var count = 0;
            for (var y = 0; y < bitmap.Height; y += stepY)
            {
                for (var x = 0; x < bitmap.Width; x += stepX)
                {
                    var c = bitmap.GetPixel(x, y);
                    var lum = (0.2126 * c.R) + (0.7152 * c.G) + (0.0722 * c.B);
                    sum += lum;
                    sumSq += lum * lum;
                    count++;
                }
            }

            if (count == 0) return double.NegativeInfinity;
            var avg = sum / count;
            var variance = Math.Max(0, (sumSq / count) - (avg * avg));
            var deviation = Math.Sqrt(variance);
            return avg + deviation * 0.35;
        }
        catch
        {
            return double.NegativeInfinity;
        }
    }

    private static byte[]? TryExtractShellThumbnail(string source)
    {
        IntPtr hBitmap = IntPtr.Zero;
        try
        {
            var guid = typeof(IShellItemImageFactory).GUID;
            SHCreateItemFromParsingName(source, IntPtr.Zero, ref guid, out var factory);
            factory.GetImage(new NativeSize { cx = 640, cy = 360 }, ShellItemImageFactoryFlags.BiggerSizeOk, out hBitmap);
            if (hBitmap == IntPtr.Zero) return null;
            using var bitmap = Image.FromHbitmap(hBitmap);
            using var output = new MemoryStream();
            bitmap.Save(output, ImageFormat.Png);
            return output.ToArray();
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
            {
                try { DeleteObject(hBitmap); } catch { }
            }
        }
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, out IShellItemImageFactory ppv);

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    private interface IShellItemImageFactory
    {
        void GetImage(NativeSize size, ShellItemImageFactoryFlags flags, out IntPtr phbm);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public int cx;
        public int cy;
    }

    [Flags]
    private enum ShellItemImageFactoryFlags
    {
        ResizeToFit = 0x00000000,
        BiggerSizeOk = 0x00000001,
        MemoryOnly = 0x00000002,
        IconOnly = 0x00000004,
        ThumbnailOnly = 0x00000008,
        InCacheOnly = 0x00000010
    }
}
