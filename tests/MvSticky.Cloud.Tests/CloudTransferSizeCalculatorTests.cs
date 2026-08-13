using Xunit;
using System.Text;
using MvSticky.Cloud;
using MvSticky.Models;

namespace MvSticky.Cloud.Tests;

public sealed class CloudTransferSizeCalculatorTests : IDisposable
{
    private readonly string _temp = Path.Combine(Path.GetTempPath(), "MvStickyCloudTests_" + Guid.NewGuid().ToString("N"));

    public CloudTransferSizeCalculatorTests() => Directory.CreateDirectory(_temp);
    public void Dispose() { try { Directory.Delete(_temp, true); } catch { } }

    [Fact]
    public void TextOnlyNoteCountsJsonAndManifest()
    {
        var package = CloudTransferSizeCalculator.BuildPackage(new StickyNote { TitleText = "title", Text = "body" }, new AppSettings());
        Assert.True(package.TotalBytes >= package.NoteJson.Length + package.ManifestJson.Length);
        Assert.Empty(package.Media);
    }

    [Fact]
    public void ImageFileIsIncludedByDefault()
    {
        var path = MakeFile("image.png", 1234);
        var note = NoteWithBlock(NoteBlockType.Image, path);
        var package = CloudTransferSizeCalculator.BuildPackage(note, new AppSettings());
        Assert.Single(package.Media);
        Assert.Equal(1234, package.Media[0].SizeBytes);
    }

    [Fact]
    public void MultipleMediaAreSummed()
    {
        var a = MakeFile("a.png", 100);
        var b = MakeFile("b.pdf", 200);
        var note = new StickyNote();
        note.Blocks.Add(new NoteBlock { Type = NoteBlockType.Image, Source = a });
        note.Blocks.Add(new NoteBlock { Type = NoteBlockType.File, Source = b });
        var package = CloudTransferSizeCalculator.BuildPackage(note, new AppSettings());
        Assert.Equal(300, package.Media.Sum(x => x.SizeBytes));
    }

    [Fact]
    public void MissingFileIsExcludedAndRecorded()
    {
        var missing = Path.Combine(_temp, "missing.png");
        var package = CloudTransferSizeCalculator.BuildPackage(NoteWithBlock(NoteBlockType.Image, missing), new AppSettings());
        Assert.Empty(package.Media);
        Assert.Single(package.MissingMedia);
    }

    [Fact]
    public void Exactly256MbIsAllowed() => Assert.True(CloudTransferSizeCalculator.IsWithinLimit(256L * 1024 * 1024, 256));

    [Fact]
    public void OneByteOver256MbIsRejected() => Assert.False(CloudTransferSizeCalculator.IsWithinLimit(256L * 1024 * 1024 + 1, 256));

    [Fact]
    public void OneByteOver64MbIsRejected() => Assert.False(CloudTransferSizeCalculator.IsWithinLimit(64L * 1024 * 1024 + 1, 64));

    [Fact]
    public void VideoIsIncludedForPwaCompatibilityEvenWhenDisabled()
    {
        var path = MakeFile("movie.mp4", 500);
        var settings = new AppSettings { CloudIncludeVideo = false };
        var package = CloudTransferSizeCalculator.BuildPackage(NoteWithBlock(NoteBlockType.Video, path), settings);
        Assert.Single(package.Media);
        Assert.Equal(500, package.Media[0].SizeBytes);
    }

    [Fact]
    public void CloudJsonDoesNotContainAbsolutePath()
    {
        var path = MakeFile("photo.png", 10);
        var package = CloudTransferSizeCalculator.BuildPackage(NoteWithBlock(NoteBlockType.Image, path), new AppSettings());
        var json = Encoding.UTF8.GetString(package.NoteJson);
        Assert.DoesNotContain(path, json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("media/", json, StringComparison.Ordinal);
    }


    [Fact]
    public void SameFolderSubtitleIsTransferredWithAudio()
    {
        var audio = MakeFile("song.mp3", 120);
        MakeFile("song.srt", 45);
        var package = CloudTransferSizeCalculator.BuildPackage(NoteWithBlock(NoteBlockType.Audio, audio), new AppSettings { CloudIncludeAudio = true });
        Assert.Contains(package.Media, item => item.CloudFileName.Equals("song.srt", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("\"Category\": \"Subtitle\"", Encoding.UTF8.GetString(package.NoteJson), StringComparison.Ordinal);
    }

    [Fact]
    public void SubtitleFolderIsSearchedForVideoSubtitle()
    {
        var video = MakeFile("movie.mp4", 220);
        var srtDirectory = Path.Combine(_temp, "srt");
        Directory.CreateDirectory(srtDirectory);
        File.WriteAllText(Path.Combine(srtDirectory, "movie.srt"), "1\n00:00:00,000 --> 00:00:01,000\nHello");
        var package = CloudTransferSizeCalculator.BuildPackage(NoteWithBlock(NoteBlockType.Video, video), new AppSettings { CloudIncludeVideo = true });
        Assert.Contains(package.Media, item => item.CloudFileName.Equals("movie.srt", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(package.Media, item => item.ContentType == "application/x-subrip");
    }


    [Fact]
    public void ManifestUsesMonotonicGenerationAndRevisionId()
    {
        var first = CloudTransferSizeCalculator.BuildPackage(new StickyNote { Text = "one" }, new AppSettings());
        var second = CloudTransferSizeCalculator.BuildPackage(new StickyNote { Text = "two" }, new AppSettings());
        using var a = System.Text.Json.JsonDocument.Parse(first.ManifestJson);
        using var b = System.Text.Json.JsonDocument.Parse(second.ManifestJson);
        Assert.True(b.RootElement.GetProperty("Generation").GetInt64() > a.RootElement.GetProperty("Generation").GetInt64());
        Assert.False(string.IsNullOrWhiteSpace(a.RootElement.GetProperty("RevisionId").GetString()));
    }

    private StickyNote NoteWithBlock(NoteBlockType type, string path)
    {
        var note = new StickyNote();
        note.Blocks.Add(new NoteBlock { Type = type, Source = path });
        return note;
    }

    private string MakeFile(string name, int size)
    {
        var path = Path.Combine(_temp, name);
        File.WriteAllBytes(path, new byte[size]);
        return path;
    }
}
