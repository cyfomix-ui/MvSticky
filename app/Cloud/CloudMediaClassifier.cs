using System;
using System.Collections.Generic;
using System.IO;
using MvSticky.Models;

namespace MvSticky.Cloud;

public enum CloudMediaCategory { Image, Document, Audio, Video, Other }

public static class CloudMediaClassifier
{
    private static readonly HashSet<string> Images = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".tif", ".tiff" };
    private static readonly HashSet<string> Documents = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".rtf" };
    private static readonly HashSet<string> Audio = new(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".m4a", ".aac", ".flac", ".ogg", ".wma" };
    private static readonly HashSet<string> Video = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mkv", ".mov", ".avi", ".webm", ".wmv", ".m4v" };

    public static CloudMediaCategory Classify(NoteBlock block, string path)
    {
        if (block.Type == NoteBlockType.Image) return CloudMediaCategory.Image;
        if (block.Type == NoteBlockType.Audio) return CloudMediaCategory.Audio;
        if (block.Type == NoteBlockType.Video) return CloudMediaCategory.Video;
        var ext = Path.GetExtension(path);
        if (Images.Contains(ext)) return CloudMediaCategory.Image;
        if (Documents.Contains(ext)) return CloudMediaCategory.Document;
        if (Audio.Contains(ext)) return CloudMediaCategory.Audio;
        if (Video.Contains(ext)) return CloudMediaCategory.Video;
        return CloudMediaCategory.Other;
    }

    public static bool IsIncluded(CloudMediaCategory category, Models.AppSettings settings) => category switch
    {
        CloudMediaCategory.Image => settings.CloudIncludeImages,
        CloudMediaCategory.Document => settings.CloudIncludeDocuments,
        CloudMediaCategory.Audio => settings.CloudIncludeAudio,
        CloudMediaCategory.Video => settings.CloudIncludeVideo,
        _ => settings.CloudIncludeOtherMedia
    };

    public static string ContentType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".gif" => "image/gif", ".webp" => "image/webp",
        ".pdf" => "application/pdf", ".txt" => "text/plain", ".srt" => "application/x-subrip", ".mp3" => "audio/mpeg", ".wav" => "audio/wav",
        ".mp4" => "video/mp4", ".webm" => "video/webm", _ => "application/octet-stream"
    };
}
