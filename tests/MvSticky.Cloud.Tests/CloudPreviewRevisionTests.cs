using System.Security.Cryptography;
using MvSticky.Cloud;
using MvSticky.Models;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class CloudPreviewRevisionTests
{
    [Fact]
    public void GeneratedPreview_IsValidPngAndHashable()
    {
        var note=new StickyNote{Id=Guid.NewGuid(),Width=420,Height=300,Color="#FF334455",Text="preview test",TitleText="Preview"};
        var first=CloudNotePreviewRenderer.TryRenderDetailed(note,480);
        var second=CloudNotePreviewRenderer.TryRenderDetailed(note,480);
        Assert.NotNull(first);Assert.NotNull(second);Assert.NotEmpty(first!.Bytes);Assert.Equal(32,SHA256.HashData(first.Bytes).Length);Assert.Equal(32,SHA256.HashData(second!.Bytes).Length);
        var analysis=CloudNotePreviewRenderer.AnalyzePng(first.Bytes);
        Assert.True(analysis.Width>=64);Assert.True(analysis.Height>=64);Assert.True(analysis.TransparentRatio<.98);
    }

    [Fact]
    public void PreviewModelCarriesRevisionAndDriveMetadata()
    {
        var preview=new CloudPreviewInfo{PreviewRevision="rev",SmallDriveFileId="small",SmallMd5Checksum="md5",LargeDriveFileId="large",GeneratedAtUtc=DateTime.UtcNow};
        Assert.Equal("rev",preview.PreviewRevision);Assert.Equal("small",preview.SmallDriveFileId);Assert.Equal("md5",preview.SmallMd5Checksum);
    }
}
