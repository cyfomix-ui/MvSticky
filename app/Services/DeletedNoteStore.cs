using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using MvSticky.Models;

namespace MvSticky.Services;

public sealed class DeletedNoteStore
{
    private const int MaxHistory = 200;
    private readonly string _dataDir;
    private readonly string _path;
    private readonly string _captureDir;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public DeletedNoteStore()
    {
        _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky");
        _path = Path.Combine(_dataDir, "deleted_notes.json");
        _captureDir = Path.Combine(_dataDir, "DeletedNoteCaptures");
        Directory.CreateDirectory(_dataDir);
        Directory.CreateDirectory(_captureDir);
    }

    public List<DeletedNoteEntry> Load()
    {
        try
        {
            if (!File.Exists(_path)) return new List<DeletedNoteEntry>();
            var json = File.ReadAllText(_path);
            return (JsonSerializer.Deserialize<List<DeletedNoteEntry>>(json, _jsonOptions) ?? new List<DeletedNoteEntry>())
                .OrderByDescending(x => x.DeletedAt)
                .Take(MaxHistory)
                .ToList();
        }
        catch
        {
            return new List<DeletedNoteEntry>();
        }
    }

    public void Save(IEnumerable<DeletedNoteEntry> entries)
    {
        Directory.CreateDirectory(_dataDir);
        Directory.CreateDirectory(_captureDir);
        var list = entries.OrderByDescending(x => x.DeletedAt).Take(MaxHistory).ToList();
        var json = JsonSerializer.Serialize(list, _jsonOptions);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, json);
        File.Copy(tmp, _path, overwrite: true);
        File.Delete(tmp);
        CleanupOrphanCaptures(list);
    }

    public DeletedNoteEntry Add(StickyNote note, byte[]? capturedPng = null)
    {
        var entries = Load();
        var clone = CloneNote(note);
        clone.IsEditMode = false;
        var entry = new DeletedNoteEntry
        {
            Id = Guid.NewGuid(),
            Note = clone,
            DeletedAt = DateTime.Now,
            CapturePath = Path.Combine(_captureDir, clone.Id.ToString("N") + "_" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".png")
        };

        if (!TrySaveCapturedPng(entry, capturedPng))
        {
            TryCreateThumbnail(entry);
        }
        entries.Insert(0, entry);
        Save(entries);
        return entry;
    }

    public StickyNote? Restore(Guid entryId)
    {
        var entries = Load();
        var entry = entries.FirstOrDefault(x => x.Id == entryId);
        if (entry is null) return null;
        var note = CloneNote(entry.Note);
        note.IsEditMode = false;
        entries.RemoveAll(x => x.Id == entryId);
        Save(entries);
        DeleteCaptureFile(entry.CapturePath);
        return note;
    }

    public void Remove(Guid entryId)
    {
        var entries = Load();
        var entry = entries.FirstOrDefault(x => x.Id == entryId);
        entries.RemoveAll(x => x.Id == entryId);
        Save(entries);
        if (entry is not null)
        {
            DeleteCaptureFile(entry.CapturePath);
        }
    }


    private bool TrySaveCapturedPng(DeletedNoteEntry entry, byte[]? capturedPng)
    {
        if (capturedPng is null || capturedPng.Length == 0) return false;
        try
        {
            Directory.CreateDirectory(_captureDir);
            File.WriteAllBytes(entry.CapturePath, capturedPng);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void CleanupOrphanCaptures(IReadOnlyCollection<DeletedNoteEntry> entries)
    {
        try
        {
            var keep = new HashSet<string>(entries
                .Select(x => x.CapturePath)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            foreach (var path in Directory.EnumerateFiles(_captureDir, "*.png"))
            {
                if (!keep.Contains(Path.GetFullPath(path))) DeleteCaptureFile(path);
            }
        }
        catch
        {
            // Cleanup is best-effort and must not invalidate the history JSON.
        }
    }

    private static void DeleteCaptureFile(string? path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // A locked preview image can be removed on a later save/cleanup pass.
        }
    }
    private StickyNote CloneNote(StickyNote note)
    {
        var json = JsonSerializer.Serialize(note, _jsonOptions);
        return JsonSerializer.Deserialize<StickyNote>(json, _jsonOptions) ?? new StickyNote();
    }

    private void TryCreateThumbnail(DeletedNoteEntry entry)
    {
        try
        {
            using var bmp = new Bitmap(96, 96, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            var noteColor = ParseColor(entry.Note.Color, Color.FromArgb(255, 216, 255, 184));
            using var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0));
            using var bg = new SolidBrush(Color.FromArgb(245, noteColor.R, noteColor.G, noteColor.B));
            using var border = new Pen(Color.FromArgb(120, 80, 80, 80), 1.5f);
            using var textBrush = new SolidBrush(ParseColor(entry.Note.FontColor, Color.FromArgb(255, 35, 35, 35)));

            using var shadowPath = RoundedRect(new RectangleF(7, 8, 82, 80), 9);
            g.FillPath(shadow, shadowPath);
            using var notePath = RoundedRect(new RectangleF(5, 5, 82, 80), 9);
            g.FillPath(bg, notePath);
            g.DrawPath(border, notePath);

            using var titleFont = new Font("Yu Gothic UI", 9, FontStyle.Bold, GraphicsUnit.Pixel);
            using var bodyFont = new Font("Yu Gothic UI", 8, FontStyle.Regular, GraphicsUnit.Pixel);
            var title = string.IsNullOrWhiteSpace(entry.Note.TitleText) ? "付箋" : entry.Note.TitleText.Trim();
            var body = (entry.Note.Text ?? string.Empty).Replace("\r\n", " ").Replace("\n", " ").Trim();
            if (body.Length > 40) body = body[..40] + "...";

            g.DrawString(title, titleFont, textBrush, new RectangleF(11, 13, 70, 18));
            g.DrawString(body, bodyFont, textBrush, new RectangleF(11, 34, 70, 34));

            if (entry.Note.Blocks.Count > 0)
            {
                using var mediaBrush = new SolidBrush(Color.FromArgb(160, 30, 30, 30));
                g.FillRoundedRectangle(mediaBrush, new RectangleF(13, 71, 50, 8), 3);
            }

            bmp.Save(entry.CapturePath, ImageFormat.Png);
        }
        catch
        {
            entry.CapturePath = string.Empty;
        }
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Color ParseColor(string? color, Color fallback)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(color)) return fallback;
            var c = color.Trim().TrimStart('#');
            if (c.Length == 8)
            {
                return Color.FromArgb(
                    Convert.ToInt32(c[..2], 16),
                    Convert.ToInt32(c.Substring(2, 2), 16),
                    Convert.ToInt32(c.Substring(4, 2), 16),
                    Convert.ToInt32(c.Substring(6, 2), 16));
            }
            if (c.Length == 6)
            {
                return Color.FromArgb(
                    255,
                    Convert.ToInt32(c[..2], 16),
                    Convert.ToInt32(c.Substring(2, 2), 16),
                    Convert.ToInt32(c.Substring(4, 2), 16));
            }
        }
        catch
        {
        }

        return fallback;
    }
}

internal static class GraphicsRoundRectExtensions
{
    public static void FillRoundedRectangle(this Graphics graphics, Brush brush, RectangleF bounds, float radius)
    {
        using var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        graphics.FillPath(brush, path);
    }
}
