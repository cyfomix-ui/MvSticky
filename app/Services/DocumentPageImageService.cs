using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MvSticky.Services;

public sealed class DocumentPageImageResult
{
    public IReadOnlyList<string> PageImagePaths { get; init; } = Array.Empty<string>();
    public string? Warning { get; init; }
}

public static class DocumentPageImageService
{
    public static async Task<DocumentPageImageResult> CreatePageImagesAsync(string sourcePath)
    {
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (ext is ".md" or ".markdown")
        {
            return await CreateMarkdownPageImagesAsync(sourcePath);
        }

        if (ext == ".pdf")
        {
            return await CreatePdfPageImagesAsync(sourcePath);
        }

        return new DocumentPageImageResult
        {
            Warning = UiText.T("この形式はページ画像化に対応していません。", "This document type cannot be converted to page images.")
        };
    }

    private static async Task<DocumentPageImageResult> CreateMarkdownPageImagesAsync(string sourcePath)
    {
        var text = await File.ReadAllTextAsync(sourcePath);
        var pages = PaginateMarkdown(text, 48, 84);
        var cache = PrepareCacheDirectory(sourcePath);
        var paths = new List<string>();

        for (var i = 0; i < pages.Count; i++)
        {
            var path = Path.Combine(cache, $"page-{i + 1:000}.png");
            RenderMarkdownPageToPng(pages[i], i + 1, path);
            paths.Add(path);
        }

        return new DocumentPageImageResult { PageImagePaths = paths };
    }

    private static async Task<DocumentPageImageResult> CreatePdfPageImagesAsync(string sourcePath)
    {
        var pdftoppm = FindPdfToPpm();
        if (string.IsNullOrWhiteSpace(pdftoppm))
        {
            return new DocumentPageImageResult
            {
                Warning = UiText.T(
                    "PDFの各ページを画像化するには pdftoppm.exe（Poppler）が必要です。PDF表示はそのまま利用できます。",
                    "pdftoppm.exe (Poppler) is required to convert PDF pages to images. The PDF viewer can still be used.")
            };
        }

        var cache = PrepareCacheDirectory(sourcePath);
        foreach (var old in Directory.EnumerateFiles(cache, "page-*.png"))
        {
            try { File.Delete(old); } catch { }
        }

        var prefix = Path.Combine(cache, "page");
        var psi = new ProcessStartInfo
        {
            FileName = pdftoppm,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        psi.ArgumentList.Add("-png");
        psi.ArgumentList.Add("-r");
        psi.ArgumentList.Add("120");
        psi.ArgumentList.Add(sourcePath);
        psi.ArgumentList.Add(prefix);

        using var process = new Process { StartInfo = psi };
        process.Start();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var stderr = await stderrTask;

        if (process.ExitCode != 0)
        {
            return new DocumentPageImageResult
            {
                Warning = UiText.T("PDFのページ画像化に失敗しました。", "Failed to convert PDF pages to images.") +
                          (string.IsNullOrWhiteSpace(stderr) ? string.Empty : Environment.NewLine + stderr.Trim())
            };
        }

        var paths = Directory.EnumerateFiles(cache, "page-*.png")
            .OrderBy(ParsePageNumber)
            .ToList();

        return new DocumentPageImageResult { PageImagePaths = paths };
    }

    private static string PrepareCacheDirectory(string sourcePath)
    {
        var info = new FileInfo(sourcePath);
        var key = sourcePath + "|" + info.Length.ToString(CultureInfo.InvariantCulture) + "|" + info.LastWriteTimeUtc.Ticks;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).Substring(0, 20);
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MvSticky",
            "DocumentPages",
            hash);
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static string? FindPdfToPpm()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "tools", "poppler", "Library", "bin", "pdftoppm.exe"),
            Path.Combine(AppContext.BaseDirectory, "tools", "poppler", "bin", "pdftoppm.exe"),
            @"C:\Program Files\poppler\Library\bin\pdftoppm.exe",
            @"C:\Program Files\poppler\bin\pdftoppm.exe",
            @"C:\Program Files (x86)\poppler\Library\bin\pdftoppm.exe",
            @"C:\Program Files (x86)\poppler\bin\pdftoppm.exe"
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate)) return candidate;
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(directory.Trim(), "pdftoppm.exe");
                if (File.Exists(candidate)) return candidate;
            }
            catch { }
        }

        return null;
    }

    private static int ParsePageNumber(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var digits = new string(name.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
        return int.TryParse(digits, out var number) ? number : int.MaxValue;
    }

    private static List<string> PaginateMarkdown(string text, int maxLines, int maxColumns)
    {
        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var visualLines = new List<string>();

        foreach (var raw in normalized.Split('\n'))
        {
            var line = raw.Replace("\t", "    ");
            if (line.Length == 0)
            {
                visualLines.Add(string.Empty);
                continue;
            }

            for (var offset = 0; offset < line.Length; offset += maxColumns)
            {
                visualLines.Add(line.Substring(offset, Math.Min(maxColumns, line.Length - offset)));
            }
        }

        if (visualLines.Count == 0) visualLines.Add(string.Empty);

        var pages = new List<string>();
        for (var i = 0; i < visualLines.Count; i += maxLines)
        {
            pages.Add(string.Join(Environment.NewLine, visualLines.Skip(i).Take(maxLines)));
        }
        return pages;
    }

    private static void RenderMarkdownPageToPng(string text, int pageNumber, string outputPath)
    {
        const int width = 700;
        const int height = 990;
        var page = new Grid { Width = width, Height = height, Background = Brushes.White };
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var body = new TextBlock
        {
            Text = text,
            Foreground = Brushes.Black,
            FontFamily = new FontFamily("Yu Gothic UI"),
            FontSize = 16,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(52, 48, 52, 30)
        };
        Grid.SetRow(body, 0);
        page.Children.Add(body);

        var footer = new TextBlock
        {
            Text = pageNumber.ToString(CultureInfo.InvariantCulture),
            Foreground = Brushes.DimGray,
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 20)
        };
        Grid.SetRow(footer, 1);
        page.Children.Add(footer);

        page.Measure(new Size(width, height));
        page.Arrange(new Rect(0, 0, width, height));
        page.UpdateLayout();

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(page);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(outputPath);
        encoder.Save(stream);
    }
}
