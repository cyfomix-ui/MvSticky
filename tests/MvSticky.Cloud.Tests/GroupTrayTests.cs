using System.Text.Json;
using MvSticky.Models;
using MvSticky.Services;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class GroupTrayTests
{
    [Fact]
    public void ExistingTrayJsonKeepsDefaultTitleAppearance()
    {
        var tray = JsonSerializer.Deserialize<GroupTray>("{\"Title\":\"Existing group\",\"NoteIds\":[]}")!;
        Assert.Equal(14, tray.TitleFontSize);
        Assert.Equal("#FFFFFFFF", tray.TitleFontColor);
    }

    [Fact]
    public void WheelChangesSizeAndShiftWheelCyclesColorInBothDirections()
    {
        var tray = new GroupTray();
        tray.AdjustTitleAppearance(120, false);
        Assert.Equal(15, tray.TitleFontSize);
        tray.AdjustTitleAppearance(-120, false);
        Assert.Equal(14, tray.TitleFontSize);
        tray.TitleFontSize = 86;
        tray.AdjustTitleAppearance(120, false);
        Assert.Equal(86, tray.TitleFontSize);
        tray.TitleFontSize = 8;
        tray.AdjustTitleAppearance(-120, false);
        Assert.Equal(8, tray.TitleFontSize);

        tray.AdjustTitleAppearance(120, true);
        Assert.Equal("#FFFF0000", tray.TitleFontColor);
        tray.AdjustTitleAppearance(-120, true);
        Assert.Equal("#FFFFFFFF", tray.TitleFontColor);
        tray.TitleFontColor = "#FF000000";
        tray.AdjustTitleAppearance(-120, true);
        Assert.Equal("#FFFF69B4", tray.TitleFontColor);
        Assert.Equal(8, tray.TitleFontSize);
    }

    [Fact]
    public void StorePersistsRenamedTitleAppearanceAndRemovedMembership()
    {
        var directory = Path.Combine(Path.GetTempPath(), "MvSticky-GroupTrayTests-" + Guid.NewGuid());
        try
        {
            var store = new GroupTrayStore(directory);
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            var tray = new GroupTray { Title = "Original", NoteIds = new() { first, second } };
            store.Save(new[] { tray });
            tray.Title = "Renamed";
            tray.NoteIds.Remove(first);
            tray.AdjustTitleAppearance(120, false);
            tray.AdjustTitleAppearance(120, true);
            store.Save(new[] { tray });

            var restored = Assert.Single(new GroupTrayStore(directory).Load());
            Assert.Equal("Renamed", restored.Title);
            Assert.Equal(15, restored.TitleFontSize);
            Assert.Equal("#FFFF0000", restored.TitleFontColor);
            Assert.Equal(second, Assert.Single(restored.NoteIds));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
