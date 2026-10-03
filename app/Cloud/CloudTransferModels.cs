using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MvSticky.Cloud;

public sealed class CloudAccountInfo
{
    public string DisplayName { get; init; } = string.Empty;
}

public sealed class CloudTransferProgress
{
    public string Stage { get; init; } = string.Empty;
    public int Percent { get; init; }
    public string CurrentFileName { get; init; } = string.Empty;
    public string ErrorCode { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
    public long TransferredBytes { get; init; }
    public long TotalBytes { get; init; }
}

public sealed class CloudTransferResult
{
    public bool Success { get; init; }
    public bool Cancelled { get; init; }
    public bool PartialSuccess { get; init; }
    public string ErrorCode { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
    public long TransferredBytes { get; init; }
    public CloudPreviewInfo? VerifiedPreview { get; init; }
}

public sealed class CloudTransferPackage
{
    public Guid NoteId { get; init; }
    public string NoteTitle { get; init; } = string.Empty;
    public byte[] NoteJson { get; init; } = Array.Empty<byte>();
    public byte[] ManifestJson { get; init; } = Array.Empty<byte>();
    public IReadOnlyList<CloudMediaFile> Media { get; init; } = Array.Empty<CloudMediaFile>();
    public IReadOnlyList<CloudPreviewFile> Previews { get; init; } = Array.Empty<CloudPreviewFile>();
    public long TotalBytes { get; init; }
    public IReadOnlyList<string> MissingMedia { get; init; } = Array.Empty<string>();
}

public sealed class CloudPreviewFile
{
    public string CloudFileName { get; init; } = string.Empty;
    public string RelativePath { get; init; } = string.Empty;
    public string ContentType { get; init; } = "image/png";
    public byte[] Bytes { get; init; } = Array.Empty<byte>();
    public string Sha256 { get; init; } = string.Empty;
    public double AverageLuminance { get; init; }
    public double BlackPixelRatio { get; init; }
    public double LuminanceVariance { get; init; }
    public string ValidationState { get; init; } = string.Empty;
    public string ValidationMessage { get; init; } = string.Empty;
    public bool UsedFallbackImage { get; init; }
    public long SizeBytes => Bytes.LongLength;
}

public sealed class CloudMediaFile
{
    public string LocalPath { get; init; } = string.Empty;
    public byte[] Bytes { get; init; } = Array.Empty<byte>();
    public string CloudFileName { get; init; } = string.Empty;
    public string RelativePath { get; init; } = string.Empty;
    public string ContentType { get; init; } = "application/octet-stream";
    public long SizeBytes { get; init; }
    [JsonIgnore]
    public bool HasInlineBytes => Bytes.Length > 0;
}

public sealed class CloudNoteDocument
{
    public int SchemaVersion { get; init; } = 2;
    public Guid NoteId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public string Color { get; init; } = string.Empty;
    public string FontFamily { get; init; } = string.Empty;
    public double FontSize { get; init; }
    public string FontColor { get; init; } = string.Empty;
    public double TitleFontSize { get; init; }
    public string TitleFontColor { get; init; } = string.Empty;
    public double CardFontSize { get; init; }
    public string CardFontColor { get; init; } = string.Empty;
    public double TimestampFontSize { get; init; }
    public string TimestampFontColor { get; init; } = string.Empty;
    public double Opacity { get; init; }
    public bool Topmost { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public DateTime TransferredAtUtc { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public CloudPreviewInfo? Preview { get; init; }
    public CloudLayoutInfo Layout { get; init; } = new();
    public IReadOnlyList<CloudNoteBlock> Blocks { get; init; } = Array.Empty<CloudNoteBlock>();
    public IReadOnlyList<CloudMediaReference> Media { get; init; } = Array.Empty<CloudMediaReference>();
    public IReadOnlyList<string> MissingMedia { get; init; } = Array.Empty<string>();
    public IReadOnlyList<CloudOverlayItem> OverlayItems { get; init; } = Array.Empty<CloudOverlayItem>();
    public string ApplicationVersion { get; init; } = string.Empty;
    public string SourceClient { get; init; } = string.Empty;
    public string SourceDeviceName { get; init; } = string.Empty;
    public string TargetDeviceName { get; init; } = string.Empty;
}

public sealed class CloudOverlayPoint
{
    public double X { get; init; }
    public double Y { get; init; }
}

public sealed class CloudOverlayItem
{
    public Guid Id { get; init; }
    public string Kind { get; init; } = "Rectangle";
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public string StrokeColor { get; init; } = "#FFFF6A00";
    public double StrokeThickness { get; init; } = 3;
    public string ImagePath { get; init; } = string.Empty;
    public double Opacity { get; init; } = 1;
    public string Text { get; init; } = string.Empty;
    public string TextFontFamily { get; init; } = "Yu Gothic UI";
    public double TextFontSize { get; init; } = 18;
    public bool FlipHorizontal { get; init; }
    public bool FlipVertical { get; init; }
    public string VisibilityMode { get; init; } = "both";
    public IReadOnlyList<CloudOverlayPoint> Points { get; init; } = Array.Empty<CloudOverlayPoint>();
}

public sealed class CloudPreviewInfo
{
    public string SmallPath { get; init; } = string.Empty;
    public string LargePath { get; init; } = string.Empty;
    public int Width { get; init; }
    public int Height { get; init; }
    public DateTime GeneratedAtUtc { get; init; }
    public string PreviewRevision { get; init; } = string.Empty;
    public string SmallDriveFileId { get; init; } = string.Empty;
    public DateTime? SmallModifiedTimeUtc { get; init; }
    public string SmallMd5Checksum { get; init; } = string.Empty;
    public string SmallSha256 { get; init; } = string.Empty;
    public string LargeDriveFileId { get; init; } = string.Empty;
    public DateTime? LargeModifiedTimeUtc { get; init; }
    public string LargeMd5Checksum { get; init; } = string.Empty;
    public string LargeSha256 { get; init; } = string.Empty;
    public double AverageLuminance { get; init; }
    public double BlackPixelRatio { get; init; }
    public double LuminanceVariance { get; init; }
    public string ValidationState { get; init; } = string.Empty;
    public string ValidationMessage { get; init; } = string.Empty;
    public bool UsedFallbackImage { get; init; }
}

public sealed class CloudLayoutInfo
{
    public double OriginalWidth { get; init; }
    public double OriginalHeight { get; init; }
    public double PreferredAspectRatio { get; init; }
}

public sealed class CloudNoteBlock
{
    public Guid Id { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string LinkUrl { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public bool BrowserInlineMode { get; init; }
    public bool BrowserThumbnailMode { get; init; }
    public double MediaWidth { get; init; }
    public double MediaHeight { get; init; }
    public bool MediaFillNote { get; init; }
}

public sealed class CloudMediaReference
{
    public Guid BlockId { get; init; }
    public string RelativePath { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string MimeType { get; init; } = string.Empty;
}


public sealed class CloudDriveQuotaInfo
{
    public long UsageBytes { get; init; }
    public long? LimitBytes { get; init; }
    public long? FreeBytes => LimitBytes is long limit ? Math.Max(0, limit - UsageBytes) : null;
    public double? FreePercent => LimitBytes is > 0 ? Math.Max(0, (LimitBytes.Value - UsageBytes) * 100d / LimitBytes.Value) : null;
}

public sealed class CloudManagedMediaInfo
{
    public Guid BlockId { get; init; }
    public string RelativePath { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string MimeType { get; init; } = string.Empty;
    public string DriveFileId { get; init; } = string.Empty;
    public string DriveFileName { get; init; } = string.Empty;
    public DateTime? ModifiedTimeUtc { get; init; }
    public string Md5Checksum { get; init; } = string.Empty;
    public bool ExistsOnDrive { get; init; }
    public bool IsPreview { get; init; }
}


public sealed class CloudConnectionInfo
{
    public int SchemaVersion { get; init; } = 1;
    public string DeviceId { get; init; } = string.Empty;
    public string DeviceName { get; init; } = string.Empty;
    public string Platform { get; init; } = string.Empty;
    public string Client { get; init; } = string.Empty;
    public string ClientVersion { get; init; } = string.Empty;
    public DateTime ConnectedAtUtc { get; init; }
    public DateTime LastSeenAtUtc { get; init; }
    public DateTime? DisconnectedAtUtc { get; init; }
}

public sealed class CloudTrashNoteInfo
{
    public Guid NoteId { get; init; }
    public string Title { get; init; } = string.Empty;
    public DateTime DeletedAtUtc { get; init; }
    public DateTime PurgeAfterUtc { get; init; }
    public long SizeBytes { get; init; }
    public int FileCount { get; init; }
    public string TrashFolderId { get; init; } = string.Empty;
}

public sealed class CloudTrashMetadata
{
    public int SchemaVersion { get; init; } = 1;
    public Guid NoteId { get; init; }
    public string Title { get; init; } = string.Empty;
    public DateTime DeletedAtUtc { get; init; }
    public DateTime PurgeAfterUtc { get; init; }
    public string Source { get; init; } = string.Empty;
}

public sealed class CloudManagedNoteInfo
{
    public Guid NoteId { get; init; }
    public string Title { get; init; } = string.Empty;
    public DateTime UpdatedAt { get; init; }
    public DateTime TransferredAtUtc { get; init; }
    public string ApplicationVersion { get; init; } = string.Empty;
    public string NoteJsonFileId { get; init; } = string.Empty;
    public bool NoteJsonExists { get; init; }
    public bool ManifestContainsNote { get; init; } = true;
    public bool IsOrphanJson { get; init; }
    public string OrphanReason { get; init; } = string.Empty;
    public IReadOnlyList<CloudMediaReference> Media { get; init; } = Array.Empty<CloudMediaReference>();
    public IReadOnlyList<CloudManagedMediaInfo> ManagedMedia { get; init; } = Array.Empty<CloudManagedMediaInfo>();
    public CloudPreviewInfo? Preview { get; init; }
    public string SyncStatus { get; init; } = "Synced";
}

public sealed class CloudManifest
{
    public int SchemaVersion { get; init; } = 2;
    public long Generation { get; init; }
    public string RevisionId { get; init; } = string.Empty;
    public DateTime UpdatedAtUtc { get; init; }
    public IReadOnlyList<CloudManifestNote> Notes { get; init; } = Array.Empty<CloudManifestNote>();
}

public sealed class CloudManifestNote
{
    public Guid NoteId { get; init; }
    public string NotePath { get; init; } = string.Empty;
    public DateTime UpdatedAtUtc { get; init; }
    public string DriveFileId { get; init; } = string.Empty;
    public DateTime? ModifiedTime { get; init; }
    public string PreviewSmallFileId { get; init; } = string.Empty;
    public DateTime? PreviewSmallModifiedTime { get; init; }
    public string PreviewLargeFileId { get; init; } = string.Empty;
    public DateTime? PreviewLargeModifiedTime { get; init; }
    public string PreviewRevision { get; init; } = string.Empty;
}

internal static class CloudManifestRevision
{
    private static long _value = DateTime.UtcNow.Ticks;
    public static long Next() => System.Threading.Interlocked.Increment(ref _value);
}
