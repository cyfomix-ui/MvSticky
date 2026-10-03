using System;
using System.Collections.Generic;

namespace MvSticky.Models;

public sealed class GroupTray
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public double TitleFontSize { get; set; } = 14;
    public string TitleFontColor { get; set; } = "#FFFFFFFF";
    public List<Guid> NoteIds { get; set; } = new();

    private static readonly string[] TitleColorCycle =
    {
        "#FF000000", "#FF404040", "#FF808080", "#FFFFFFFF",
        "#FFFF0000", "#FFFF6A00", "#FFFFC000", "#FFFFFF00",
        "#FF70AD47", "#FF00B050", "#FF00B0F0", "#FF0070C0",
        "#FF0000FF", "#FF7030A0", "#FFC000C0", "#FFFF69B4"
    };

    public void AdjustTitleAppearance(int wheelDelta, bool changeColor)
    {
        if (wheelDelta == 0) return;
        if (changeColor)
        {
            var current = Array.FindIndex(TitleColorCycle, color =>
                string.Equals(color, TitleFontColor, StringComparison.OrdinalIgnoreCase));
            var next = current < 0 ? 3 :
                (current + (wheelDelta > 0 ? 1 : TitleColorCycle.Length - 1)) % TitleColorCycle.Length;
            TitleFontColor = TitleColorCycle[next];
        }
        else
        {
            var size = double.IsFinite(TitleFontSize) ? TitleFontSize : 14;
            TitleFontSize = Math.Clamp(size + Math.Sign(wheelDelta), 8, 86);
        }
    }
}
