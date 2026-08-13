using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using MvSticky.Models;

namespace MvSticky.Cloud;

/// <summary>
/// Builds PWA previews from the note model and original media sources.
/// It never captures pixels from the desktop, so overlapping windows cannot leak into a preview.
/// </summary>
internal sealed class CloudPreviewRenderResult
{
    public byte[] Bytes { get; init; } = Array.Empty<byte>();
    public double AverageLuminance { get; init; }
    public double BlackPixelRatio { get; init; }
    public double LuminanceVariance { get; init; }
    public string ValidationState { get; init; } = string.Empty;
    public string ValidationMessage { get; init; } = string.Empty;
    public bool UsedFallbackImage { get; init; }
}

internal static class CloudNotePreviewRenderer
{
    public static byte[]? TryRender(StickyNote note, int maxLongEdge) => TryRenderDetailed(note, maxLongEdge)?.Bytes;

    public static CloudPreviewRenderResult? TryRenderDetailed(StickyNote note, int maxLongEdge)
    {
        try
        {
            var width = Math.Max(240, (int)Math.Round(note.Width));
            var height = Math.Max(180, (int)Math.Round(note.Height));
            var scale = Math.Min(1.0, Math.Max(1, maxLongEdge) / (double)Math.Max(width, height));
            width = Math.Max(240, (int)Math.Round(width * scale));
            height = Math.Max(180, (int)Math.Round(height * scale));

            using var canvas = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            using var graphics = Graphics.FromImage(canvas);
            graphics.SmoothingMode = SmoothingMode.HighQuality;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.Clear(ParseColor(note.Color, Color.FromArgb(255, 255, 243, 163)));

            var selected = SelectPreviewBlock(note);
            using var source = selected is null ? null : TryLoadVisual(selected);
            if (source is not null)
            {
                DrawCover(graphics, source, new Rectangle(0, 0, width, height));
            }
            else
            {
                DrawFallback(graphics, note, selected, width, height);
            }

            DrawTitleOverlay(graphics, note, selected, width, height);
            using var output = new MemoryStream();
            canvas.Save(output, ImageFormat.Png);
            var bytes = output.ToArray();
            var analysis = AnalyzePng(bytes);
            var invalid = analysis.Width < 64 || analysis.Height < 64 || bytes.Length < 1024 || analysis.TransparentRatio > 0.98
                || (analysis.BlackPixelRatio > 0.985 && analysis.LuminanceVariance < 4.0);
            if (invalid)
            {
                bytes = RenderExplicitFallback(note, selected, width, height);
                analysis = AnalyzePng(bytes);
                return new CloudPreviewRenderResult
                {
                    Bytes = bytes,
                    AverageLuminance = analysis.AverageLuminance,
                    BlackPixelRatio = analysis.BlackPixelRatio,
                    LuminanceVariance = analysis.LuminanceVariance,
                    ValidationState = "Fallback",
                    ValidationMessage = "動画フレーム抽出失敗・代替画像使用",
                    UsedFallbackImage = true
                };
            }
            return new CloudPreviewRenderResult
            {
                Bytes = bytes,
                AverageLuminance = analysis.AverageLuminance,
                BlackPixelRatio = analysis.BlackPixelRatio,
                LuminanceVariance = analysis.LuminanceVariance,
                ValidationState = "Valid",
                ValidationMessage = "PNG検証済み",
                UsedFallbackImage = false
            };
        }
        catch
        {
            return null;
        }
    }

    internal static (int Width, int Height, double AverageLuminance, double BlackPixelRatio, double LuminanceVariance, double TransparentRatio) AnalyzePng(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var image = Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: true);
        using var bitmap = new Bitmap(image);
        var stepX = Math.Max(1, bitmap.Width / 48);
        var stepY = Math.Max(1, bitmap.Height / 48);
        double sum = 0, sumSq = 0;
        var count = 0;
        var black = 0;
        var transparent = 0;
        for (var y = 0; y < bitmap.Height; y += stepY)
        for (var x = 0; x < bitmap.Width; x += stepX)
        {
            var c = bitmap.GetPixel(x, y);
            if (c.A < 8) transparent++;
            var lum = (0.2126 * c.R) + (0.7152 * c.G) + (0.0722 * c.B);
            if (lum < 8) black++;
            sum += lum;
            sumSq += lum * lum;
            count++;
        }
        if (count == 0) throw new InvalidDataException("Preview PNG contains no pixels.");
        var avg = sum / count;
        var variance = Math.Max(0, sumSq / count - avg * avg);
        return (bitmap.Width, bitmap.Height, avg, black / (double)count, variance, transparent / (double)count);
    }

    private static byte[] RenderExplicitFallback(StickyNote note, NoteBlock? selected, int width, int height)
    {
        using var canvas = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(canvas);
        using var background = new LinearGradientBrush(new Rectangle(0, 0, width, height), Color.FromArgb(255, 24, 31, 43), Color.FromArgb(255, 39, 76, 94), 45f);
        graphics.FillRectangle(background, 0, 0, width, height);
        using var iconFont = new Font("Segoe UI Symbol", Math.Max(36, Math.Min(width, height) / 4f), FontStyle.Regular, GraphicsUnit.Pixel);
        using var titleFont = new Font("Yu Gothic UI", Math.Max(18, Math.Min(width, height) / 14f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var white = new SolidBrush(Color.White);
        var icon = "▶";
        var iconSize = graphics.MeasureString(icon, iconFont);
        graphics.DrawString(icon, iconFont, white, (width - iconSize.Width) / 2, Math.Max(12, height * 0.25f));
        var title = string.IsNullOrWhiteSpace(note.TitleText) ? selected?.Title ?? "Video" : note.TitleText;
        var rect = new RectangleF(24, height * 0.62f, width - 48, height * 0.28f);
        graphics.DrawString(title, titleFont, white, rect, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter });
        using var output = new MemoryStream();
        canvas.Save(output, ImageFormat.Png);
        return output.ToArray();
    }

    private static NoteBlock? SelectPreviewBlock(StickyNote note)
    {
        if (note.Blocks.Count == 0) return null;
        var index = Math.Clamp(note.MediaCarouselIndex, 0, note.Blocks.Count - 1);
        var current = note.Blocks[index];
        if (CanRender(current)) return current;
        return note.Blocks.FirstOrDefault(CanRender) ?? current;
    }

    private static bool CanRender(NoteBlock block)
    {
        if (block.Type == NoteBlockType.Image && ExistingSource(block) is not null) return true;
        if (block.Type == NoteBlockType.Audio && ExistingSource(block) is not null) return true;
        if (block.Type == NoteBlockType.Video && ExistingSource(block) is not null) return true;
        return !string.IsNullOrWhiteSpace(block.BrowserThumbnailPath) && File.Exists(block.BrowserThumbnailPath);
    }

    private static Image? TryLoadVisual(NoteBlock block)
    {
        try
        {
            var path = ExistingSource(block);
            if (block.Type == NoteBlockType.Video)
            {
                if (path is not null)
                {
                    var frame = CloudVideoFrameExtractor.TryExtract(path);
                    if (frame is { Length: > 0 })
                    {
                        return CloneImage(frame);
                    }
                }

                if (!string.IsNullOrWhiteSpace(block.BrowserThumbnailPath) && File.Exists(block.BrowserThumbnailPath) && !LooksNearlyBlack(block.BrowserThumbnailPath))
                {
                    return CloneImage(block.BrowserThumbnailPath);
                }

                return null;
            }

            if (!string.IsNullOrWhiteSpace(block.BrowserThumbnailPath) && File.Exists(block.BrowserThumbnailPath))
            {
                return CloneImage(block.BrowserThumbnailPath);
            }

            if (path is null) return null;
            if (block.Type == NoteBlockType.Image) return CloneImage(path);
            if (block.Type == NoteBlockType.Audio)
            {
                var art = CloudAudioTagImageExtractor.TryExtract(path);
                return art is null ? null : CloneImage(art.Bytes);
            }
        }
        catch
        {
            // A bad media file must not abort note transfer.
        }
        return null;
    }

    private static bool LooksNearlyBlack(string path)
    {
        try
        {
            using var image = CloneImage(path);
            using var bitmap = new Bitmap(image);
            var stepX = Math.Max(1, bitmap.Width / 24);
            var stepY = Math.Max(1, bitmap.Height / 24);
            double sum = 0;
            var count = 0;
            for (var y = 0; y < bitmap.Height; y += stepY)
            {
                for (var x = 0; x < bitmap.Width; x += stepX)
                {
                    var c = bitmap.GetPixel(x, y);
                    sum += (0.2126 * c.R) + (0.7152 * c.G) + (0.0722 * c.B);
                    count++;
                }
            }

            return count > 0 && (sum / count) < 8;
        }
        catch
        {
            return false;
        }
    }

    private static string? ExistingSource(NoteBlock block)
    {
        foreach (var candidate in new[] { block.Source, block.OriginalSource })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static Image CloneImage(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var image = Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: false);
        return new Bitmap(image);
    }

    private static Image CloneImage(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var image = Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: false);
        return new Bitmap(image);
    }

    private static void DrawCover(Graphics graphics, Image image, Rectangle target)
    {
        var ratio = Math.Max(target.Width / (double)image.Width, target.Height / (double)image.Height);
        var drawWidth = Math.Max(1, (int)Math.Round(image.Width * ratio));
        var drawHeight = Math.Max(1, (int)Math.Round(image.Height * ratio));
        var x = target.X + (target.Width - drawWidth) / 2;
        var y = target.Y + (target.Height - drawHeight) / 2;
        graphics.DrawImage(image, new Rectangle(x, y, drawWidth, drawHeight));
    }

    private static void DrawFallback(Graphics graphics, StickyNote note, NoteBlock? block, int width, int height)
    {
        using var shade = new LinearGradientBrush(new Rectangle(0, 0, width, height), Color.FromArgb(35, 10, 14, 20), Color.FromArgb(135, 10, 20, 28), 90f);
        graphics.FillRectangle(shade, 0, 0, width, height);
        var label = block?.Type switch
        {
            NoteBlockType.Audio => "♪  AUDIO",
            NoteBlockType.Video => "▶  VIDEO",
            NoteBlockType.Image => "▣  IMAGE",
            NoteBlockType.Url => "↗  WEB",
            _ => "MvSticky"
        };
        using var font = new Font("Segoe UI", Math.Max(16, width / 18f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(Color.FromArgb(225, Color.White));
        var size = graphics.MeasureString(label, font);
        graphics.DrawString(label, font, brush, (width - size.Width) / 2, (height - size.Height) / 2);
    }

    private static void DrawTitleOverlay(Graphics graphics, StickyNote note, NoteBlock? block, int width, int height)
    {
        var title = string.IsNullOrWhiteSpace(note.TitleText)
            ? (string.IsNullOrWhiteSpace(block?.Title) ? "MvSticky" : block!.Title)
            : note.TitleText;
        var overlayHeight = Math.Max(44, height / 7);
        using var overlay = new LinearGradientBrush(new Rectangle(0, height - overlayHeight * 2, width, overlayHeight * 2), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(210, 0, 0, 0), 90f);
        graphics.FillRectangle(overlay, 0, height - overlayHeight * 2, width, overlayHeight * 2);
        using var font = new Font("Segoe UI", Math.Max(18, width / 16f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(Color.White);
        using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        graphics.DrawString(title, font, brush, new RectangleF(18, height - overlayHeight, width - 36, overlayHeight - 8), format);
    }

    private static Color ParseColor(string value, Color fallback)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            var hex = value.Trim().TrimStart('#');
            if (hex.Length == 8)
            {
                return Color.FromArgb(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16), Convert.ToByte(hex.Substring(6, 2), 16));
            }
            if (hex.Length == 6)
            {
                return Color.FromArgb(255, Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16));
            }
        }
        catch { }
        return fallback;
    }
}
