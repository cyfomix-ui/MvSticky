using MvSticky.Models;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class UnifiedNoteTextTests
{
    [Fact]
    public void OldTitleAndBodyAreCombined()
        => Assert.Equal("Title\nBody", UnifiedNoteText.Combine("Title", "Body"));

    [Theory]
    [InlineData("Title\nBody", "Title", "Body")]
    [InlineData("Title", "Title", "")]
    [InlineData("\nBody", "", "Body")]
    [InlineData("", "", "")]
    [InlineData("Title\n\nBody", "Title", "\nBody")]
    [InlineData("Title\nBody\n", "Title", "Body\n")]
    public void UnifiedTextSplitsAtFirstLineBreak(string unified, string title, string body)
    {
        var actual = UnifiedNoteText.Split(unified);
        Assert.Equal(title, actual.Title);
        Assert.Equal(body, actual.Body);
    }

    [Fact]
    public void WindowsLineEndingsAreNormalizedWithoutLosingTrailingBreak()
    {
        var actual = UnifiedNoteText.Split("Title\r\nBody\r\n");
        Assert.Equal("Title", actual.Title);
        Assert.Equal("Body\n", actual.Body);
    }
}
