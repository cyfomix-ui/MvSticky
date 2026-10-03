using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using MvSticky.Models;

namespace MvSticky.Cloud;

public static class CloudTransferSizeCalculator
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static CloudTransferPackage BuildPackage(StickyNote note, AppSettings settings, IReadOnlyList<CloudPreviewFile>? previews = null, CloudPreviewInfo? previewInfo = null)
    {
        var media = new List<CloudMediaFile>();
        var refs = new List<CloudMediaReference>();
        var missing = new List<string>();
        var blocks = new List<CloudNoteBlock>();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var block in note.Blocks)
        {
            var source = block.Source ?? string.Empty;
            var cloudSource = source;
            if (block.Type != NoteBlockType.Url && IsSafeLocalFile(source))
            {
                var category = CloudMediaClassifier.Classify(block, source);
                if (category == CloudMediaCategory.Video || CloudMediaClassifier.IsIncluded(category, settings))
                {
                    if (File.Exists(source))
                    {
                        var safeName = MakeUniqueFileName(Path.GetFileName(source), usedNames);
                        var relative = $"media/{note.Id:D}/{safeName}";
                        var size = new FileInfo(source).Length;
                        media.Add(new CloudMediaFile
                        {
                            LocalPath = source,
                            CloudFileName = safeName,
                            RelativePath = relative,
                            ContentType = CloudMediaClassifier.ContentType(source),
                            SizeBytes = size
                        });
                        refs.Add(new CloudMediaReference { BlockId = block.Id, RelativePath = relative, Category = category.ToString(), SizeBytes = size, MimeType = CloudMediaClassifier.ContentType(source) });
                        cloudSource = relative;
                    }
                    else
                    {
                        missing.Add(Path.GetFileName(source));
                        cloudSource = string.Empty;
                    }
                }
                else
                {
                    cloudSource = string.Empty;
                }
            }
            else if (block.Type != NoteBlockType.Url && Path.IsPathFullyQualified(source))
            {
                missing.Add(Path.GetFileName(source));
                cloudSource = string.Empty;
            }

            blocks.Add(new CloudNoteBlock
            {
                Id = block.Id,
                Type = block.Type.ToString(),
                Source = cloudSource,
                LinkUrl = block.LinkUrl ?? string.Empty,
                Title = block.Title ?? string.Empty,
                BrowserInlineMode = block.BrowserInlineMode,
                BrowserThumbnailMode = block.BrowserThumbnailMode,
                MediaWidth = block.MediaWidth,
                MediaHeight = block.MediaHeight,
                MediaFillNote = block.MediaFillNote
            });

            AddThumbnailIfNeeded(note.Id, block, settings, media, refs, missing, usedNames);
            AddAudioTagImageIfNeeded(note.Id, block, settings, media, refs, usedNames);
            AddVideoFrameImageIfNeeded(note.Id, block, settings, media, refs, usedNames);
            AddSubtitleIfNeeded(note.Id, block, settings, media, refs, usedNames);
        }

        var cloudOverlays = new List<CloudOverlayItem>();
        foreach (var overlay in note.OverlayItems)
        {
            var imagePath = overlay.ImagePath ?? string.Empty;
            if (string.Equals(overlay.Kind, "Image", StringComparison.OrdinalIgnoreCase) && File.Exists(imagePath) && settings.CloudIncludeImages)
            {
                var safeName = MakeUniqueFileName("overlay_" + Path.GetFileName(imagePath), usedNames);
                var relative = $"media/{note.Id:D}/{safeName}";
                var size = new FileInfo(imagePath).Length;
                var contentType = CloudMediaClassifier.ContentType(imagePath);
                media.Add(new CloudMediaFile { LocalPath = imagePath, CloudFileName = safeName, RelativePath = relative, ContentType = contentType, SizeBytes = size });
                refs.Add(new CloudMediaReference { BlockId = overlay.Id, RelativePath = relative, Category = "OverlayImage", SizeBytes = size, MimeType = contentType });
                imagePath = relative;
            }
            cloudOverlays.Add(new CloudOverlayItem
            {
                Id = overlay.Id,
                Kind = overlay.Kind ?? "Rectangle",
                X = overlay.X,
                Y = overlay.Y,
                Width = overlay.Width,
                Height = overlay.Height,
                StrokeColor = overlay.StrokeColor ?? "#FFFF6A00",
                StrokeThickness = overlay.StrokeThickness,
                ImagePath = imagePath,
                Opacity = overlay.Opacity,
                Text = overlay.Text ?? string.Empty,
                TextFontFamily = overlay.TextFontFamily ?? "Yu Gothic UI",
                TextFontSize = overlay.TextFontSize,
                FlipHorizontal = overlay.FlipHorizontal,
                FlipVertical = overlay.FlipVertical,
                VisibilityMode = overlay.ContentDisplayMode ?? "Both",
                Points = overlay.Points.Select(p => new CloudOverlayPoint { X = p.X, Y = p.Y }).ToList()
            });
        }

        previews ??= Array.Empty<CloudPreviewFile>();
        var doc = new CloudNoteDocument
        {
            SchemaVersion = 2,
            NoteId = note.Id,
            Title = note.TitleText ?? string.Empty,
            Text = note.Text ?? string.Empty,
            Color = note.Color ?? string.Empty,
            FontFamily = note.FontFamily ?? string.Empty,
            FontSize = note.FontSize,
            FontColor = note.FontColor ?? string.Empty,
            TitleFontSize = note.TitleFontSize,
            TitleFontColor = note.TitleFontColor ?? string.Empty,
            CardFontSize = note.CardFontSize,
            CardFontColor = note.CardFontColor ?? string.Empty,
            TimestampFontSize = note.TimestampFontSize,
            TimestampFontColor = note.TimestampFontColor ?? string.Empty,
            Opacity = note.PanelOpacity,
            Topmost = note.Topmost,
            CreatedAt = note.CreatedAt,
            UpdatedAt = note.UpdatedAt,
            TransferredAtUtc = DateTime.UtcNow,
            Width = note.Width,
            Height = note.Height,
            Preview = previewInfo,
            Layout = new CloudLayoutInfo { OriginalWidth = note.Width, OriginalHeight = note.Height, PreferredAspectRatio = note.Height > 0 ? note.Width / note.Height : 1 },
            Blocks = blocks,
            Media = refs,
            MissingMedia = missing,
            OverlayItems = cloudOverlays,
            ApplicationVersion = GetApplicationVersion(),
            SourceClient = "Windows",
            SourceDeviceName = note.SourceDeviceName ?? string.Empty,
            TargetDeviceName = note.TargetDeviceName ?? string.Empty
        };
        var noteJson = JsonSerializer.SerializeToUtf8Bytes(doc, JsonOptions);
        var manifestIds = settings.CloudTransferredNoteIds
            .Append(note.Id)
            .Distinct()
            .OrderBy(x => x)
            .ToList();
        var manifest = new CloudManifest
        {
            Generation = CloudManifestRevision.Next(),
            RevisionId = Guid.NewGuid().ToString("N"),
            UpdatedAtUtc = DateTime.UtcNow,
            Notes = manifestIds.Select(id => new CloudManifestNote
            {
                NoteId = id,
                NotePath = $"notes/{id:D}.json",
                UpdatedAtUtc = id == note.Id ? note.UpdatedAt.ToUniversalTime() : DateTime.MinValue
            }).ToList()
        };
        var manifestJson = JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions);
        var total = noteJson.LongLength + manifestJson.LongLength + media.Sum(x => x.SizeBytes) + previews.Sum(x => x.SizeBytes);
        return new CloudTransferPackage
        {
            NoteId = note.Id,
            NoteTitle = string.IsNullOrWhiteSpace(note.TitleText) ? note.CreatedAt.ToString("yyyy/MM/dd HH:mm") : note.TitleText,
            NoteJson = noteJson,
            ManifestJson = manifestJson,
            Media = media,
            Previews = previews,
            MissingMedia = missing,
            TotalBytes = total
        };
    }

    public static bool IsWithinLimit(long totalBytes, int limitMb) => totalBytes <= limitMb * 1024L * 1024L;

    private static void AddThumbnailIfNeeded(Guid noteId, NoteBlock block, AppSettings settings, List<CloudMediaFile> media, List<CloudMediaReference> refs, List<string> missing, HashSet<string> usedNames)
    {
        var path = block.BrowserThumbnailPath;
        if (string.IsNullOrWhiteSpace(path) || !settings.CloudIncludeImages) return;
        if (!File.Exists(path)) { missing.Add(Path.GetFileName(path)); return; }
        var safeName = MakeUniqueFileName("thumbnail_" + Path.GetFileName(path), usedNames);
        var relative = $"media/{noteId:D}/{safeName}";
        var size = new FileInfo(path).Length;
        media.Add(new CloudMediaFile { LocalPath = path, CloudFileName = safeName, RelativePath = relative, ContentType = CloudMediaClassifier.ContentType(path), SizeBytes = size });
        refs.Add(new CloudMediaReference { BlockId = block.Id, RelativePath = relative, Category = "Thumbnail", SizeBytes = size, MimeType = CloudMediaClassifier.ContentType(path) });
    }


    private static void AddAudioTagImageIfNeeded(Guid noteId, NoteBlock block, AppSettings settings, List<CloudMediaFile> media, List<CloudMediaReference> refs, HashSet<string> usedNames)
    {
        if (block.Type != NoteBlockType.Audio || !settings.CloudIncludeAudio)
        {
            return;
        }

        var path = block.Source ?? string.Empty;
        if (!IsSafeLocalFile(path) || !File.Exists(path))
        {
            return;
        }

        var tagImage = CloudAudioTagImageExtractor.TryExtract(path);
        if (tagImage is null || tagImage.Bytes.Length == 0)
        {
            return;
        }

        var stem = Path.GetFileNameWithoutExtension(path);
        var safeName = MakeUniqueFileName($"tag_{stem}{tagImage.Extension}", usedNames);
        var relative = $"media/{noteId:D}/{safeName}";
        media.Add(new CloudMediaFile
        {
            CloudFileName = safeName,
            RelativePath = relative,
            ContentType = tagImage.ContentType,
            SizeBytes = tagImage.Bytes.LongLength,
            Bytes = tagImage.Bytes
        });
        refs.Add(new CloudMediaReference
        {
            BlockId = block.Id,
            RelativePath = relative,
            Category = "TagImage",
            SizeBytes = tagImage.Bytes.LongLength,
            MimeType = tagImage.ContentType
        });
    }

    private static void AddVideoFrameImageIfNeeded(Guid noteId, NoteBlock block, AppSettings settings, List<CloudMediaFile> media, List<CloudMediaReference> refs, HashSet<string> usedNames)
    {
        if (block.Type != NoteBlockType.Video || !settings.CloudIncludeVideo) return;
        var path = block.Source ?? string.Empty;
        if (!IsSafeLocalFile(path) || !File.Exists(path)) return;
        var bytes = CloudVideoFrameExtractor.TryExtract(path);
        if (bytes is null || bytes.Length == 0) return;
        var safeName = MakeUniqueFileName($"frame_{Path.GetFileNameWithoutExtension(path)}.jpg", usedNames);
        var relative = $"media/{noteId:D}/{safeName}";
        media.Add(new CloudMediaFile { CloudFileName = safeName, RelativePath = relative, ContentType = "image/jpeg", SizeBytes = bytes.LongLength, Bytes = bytes });
        refs.Add(new CloudMediaReference { BlockId = block.Id, RelativePath = relative, Category = "TagImage", SizeBytes = bytes.LongLength, MimeType = "image/jpeg" });
    }


    private static void AddSubtitleIfNeeded(Guid noteId, NoteBlock block, AppSettings settings, List<CloudMediaFile> media, List<CloudMediaReference> refs, HashSet<string> usedNames)
    {
        var include = block.Type switch
        {
            NoteBlockType.Audio => settings.CloudIncludeAudio,
            NoteBlockType.Video => settings.CloudIncludeVideo,
            _ => false
        };
        if (!include) return;

        var source = block.Source ?? string.Empty;
        if (!IsSafeLocalFile(source) || !File.Exists(source)) return;
        var subtitlePath = FindSubtitlePath(source);
        if (subtitlePath is null) return;

        var safeName = MakeUniqueFileName($"{Path.GetFileNameWithoutExtension(source)}.srt", usedNames);
        var relative = $"media/{noteId:D}/{safeName}";
        var size = new FileInfo(subtitlePath).Length;
        media.Add(new CloudMediaFile
        {
            LocalPath = subtitlePath,
            CloudFileName = safeName,
            RelativePath = relative,
            ContentType = "application/x-subrip",
            SizeBytes = size
        });
        refs.Add(new CloudMediaReference
        {
            BlockId = block.Id,
            RelativePath = relative,
            Category = "Subtitle",
            SizeBytes = size,
            MimeType = "application/x-subrip"
        });
    }

    internal static string? FindSubtitlePath(string mediaPath)
    {
        try
        {
            var directory = Path.GetDirectoryName(mediaPath);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return null;
            var expectedName = Path.GetFileNameWithoutExtension(mediaPath) + ".srt";
            var direct = Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
                .FirstOrDefault(path => string.Equals(Path.GetFileName(path), expectedName, StringComparison.OrdinalIgnoreCase));
            if (direct is not null) return direct;

            foreach (var srtDirectory in Directory.EnumerateDirectories(directory, "*", SearchOption.TopDirectoryOnly)
                         .Where(path => string.Equals(Path.GetFileName(path), "srt", StringComparison.OrdinalIgnoreCase)))
            {
                var nested = Directory.EnumerateFiles(srtDirectory, "*", SearchOption.AllDirectories)
                    .FirstOrDefault(path => string.Equals(Path.GetFileName(path), expectedName, StringComparison.OrdinalIgnoreCase));
                if (nested is not null) return nested;
            }
        }
        catch
        {
            // Missing or inaccessible subtitle folders must not block note transfer.
        }
        return null;
    }

    private static bool IsSafeLocalFile(string path)
    {
        try { return !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path); }
        catch { return false; }
    }

    private static string MakeUniqueFileName(string name, HashSet<string> used)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string((string.IsNullOrWhiteSpace(name) ? "attachment" : name).Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        var stem = Path.GetFileNameWithoutExtension(cleaned);
        var ext = Path.GetExtension(cleaned);
        var candidate = cleaned;
        var index = 2;
        while (!used.Add(candidate)) candidate = $"{stem}_{index++}{ext}";
        return candidate;
    }

    private static string GetApplicationVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var value = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString() ?? "0.0.0";
        var plus = value.IndexOf('+');
        if (plus >= 0) value = value[..plus];
        return value.TrimStart('v', 'V');
    }
}
