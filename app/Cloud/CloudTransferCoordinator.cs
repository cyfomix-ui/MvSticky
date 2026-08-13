using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Windows;
using MvSticky.Models;

namespace MvSticky.Cloud;

public sealed class CloudTransferPreparation
{
    public CloudTransferPackage Package { get; init; } = new();
    public int LimitMb { get; init; }
    public bool IsWithinLimit { get; init; }
    public bool PreviewGenerationFailed { get; init; }
    public string PreviewError { get; init; } = string.Empty;
}

public sealed class CloudTransferCoordinator
{
    public CloudTransferPreparation Prepare(StickyNote note, AppSettings settings, Window? noteWindow = null)
    {
        var limit = Math.Clamp(settings.CloudTransferLimitMb <= 0 ? 256 : settings.CloudTransferLimitMb, 1, 256);
        IReadOnlyList<CloudPreviewFile> previews = Array.Empty<CloudPreviewFile>();
        CloudPreviewInfo? previewInfo = null;
        var previewFailed = false;
        var previewError = string.Empty;

        if (settings.CloudIncludePwaPreview)
        {
            try
            {
                // Always regenerate from the PC source of truth. No Drive/PWA content is read
                // back into the local note model during preview preparation.
                var small = CloudNotePreviewRenderer.TryRenderDetailed(note, 480);
                var large = CloudNotePreviewRenderer.TryRenderDetailed(note, 1080);
                if (small is null || large is null || small.Bytes.Length == 0 || large.Bytes.Length == 0)
                {
                    previewFailed = true;
                    previewError = "プレビュー生成に失敗しました。";
                }
                else
                {
                    var smallSha = Convert.ToHexString(SHA256.HashData(small.Bytes)).ToLowerInvariant();
                    var largeSha = Convert.ToHexString(SHA256.HashData(large.Bytes)).ToLowerInvariant();
                    var revision = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(smallSha + ":" + largeSha))).ToLowerInvariant();
                    previews = new List<CloudPreviewFile>
                    {
                        new()
                        {
                            CloudFileName = "preview-small.png",
                            RelativePath = $"previews/{note.Id:D}/preview-small.png",
                            Bytes = small.Bytes,
                            Sha256 = smallSha,
                            AverageLuminance = small.AverageLuminance,
                            BlackPixelRatio = small.BlackPixelRatio,
                            LuminanceVariance = small.LuminanceVariance,
                            ValidationState = small.ValidationState,
                            ValidationMessage = small.ValidationMessage,
                            UsedFallbackImage = small.UsedFallbackImage
                        },
                        new()
                        {
                            CloudFileName = "preview-large.png",
                            RelativePath = $"previews/{note.Id:D}/preview-large.png",
                            Bytes = large.Bytes,
                            Sha256 = largeSha,
                            AverageLuminance = large.AverageLuminance,
                            BlackPixelRatio = large.BlackPixelRatio,
                            LuminanceVariance = large.LuminanceVariance,
                            ValidationState = large.ValidationState,
                            ValidationMessage = large.ValidationMessage,
                            UsedFallbackImage = large.UsedFallbackImage
                        }
                    };
                    previewInfo = new CloudPreviewInfo
                    {
                        SmallPath = $"previews/{note.Id:D}/preview-small.png",
                        LargePath = $"previews/{note.Id:D}/preview-large.png",
                        Width = Math.Max(1, (int)Math.Round(note.Width)),
                        Height = Math.Max(1, (int)Math.Round(note.Height)),
                        GeneratedAtUtc = DateTime.UtcNow,
                        PreviewRevision = revision,
                        SmallSha256 = smallSha,
                        LargeSha256 = largeSha,
                        AverageLuminance = (small.AverageLuminance + large.AverageLuminance) / 2d,
                        BlackPixelRatio = Math.Max(small.BlackPixelRatio, large.BlackPixelRatio),
                        LuminanceVariance = Math.Min(small.LuminanceVariance, large.LuminanceVariance),
                        ValidationState = small.UsedFallbackImage || large.UsedFallbackImage ? "Fallback" : "Valid",
                        ValidationMessage = string.Join(" / ", new[] { small.ValidationMessage, large.ValidationMessage }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct()),
                        UsedFallbackImage = small.UsedFallbackImage || large.UsedFallbackImage
                    };
                }
            }
            catch (Exception ex)
            {
                previewFailed = true;
                previewError = ex.Message;
            }
        }

        var package = CloudTransferSizeCalculator.BuildPackage(note, settings, previews, previewInfo);
        return new CloudTransferPreparation
        {
            Package = package,
            LimitMb = limit,
            IsWithinLimit = CloudTransferSizeCalculator.IsWithinLimit(package.TotalBytes, limit),
            PreviewGenerationFailed = previewFailed,
            PreviewError = previewError
        };
    }
}
