using System;
using System.IO;
using System.Linq;

namespace MvSticky.Services;

public static class MediaStorageService
{
    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky");

    public static string ClipboardMediaDirectory => Path.Combine(DataDirectory, "ClipboardMedia");
    public static string MediaCopiesDirectory => Path.Combine(DataDirectory, "MediaCopies");

    public static string SaveClipboardImage(System.Windows.Media.Imaging.BitmapSource bitmap)
    {
        Directory.CreateDirectory(ClipboardMediaDirectory);

        var fileName = "clip_image_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N")[..8] + ".png";
        var path = Path.Combine(ClipboardMediaDirectory, fileName);

        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));

        using var stream = File.Create(path);
        encoder.Save(stream);

        return path;
    }

    public static string CopyFileToMediaStore(string sourcePath)
    {
        Directory.CreateDirectory(MediaCopiesDirectory);

        var safeName = Path.GetFileName(sourcePath);
        if (string.IsNullOrWhiteSpace(safeName))
        {
            safeName = "media";
        }

        var dest = Path.Combine(MediaCopiesDirectory, safeName);
        if (File.Exists(dest))
        {
            var name = Path.GetFileNameWithoutExtension(safeName);
            var ext = Path.GetExtension(safeName);
            dest = Path.Combine(MediaCopiesDirectory, $"{name}_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}{ext}");
        }

        File.Copy(sourcePath, dest, overwrite: false);
        return dest;
    }

    public static bool LooksLikeLocalFilePath(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim().Trim('"');

        try
        {
            return Path.IsPathFullyQualified(text) && File.Exists(text);
        }
        catch
        {
            return false;
        }
    }
}
