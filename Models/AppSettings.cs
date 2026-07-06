using System;

namespace MvSticky.Models;

public sealed class AppSettings
{
    public double DefaultNoteWidth { get; set; } = 330;
    public double DefaultNoteHeight { get; set; } = 250;
    public string DefaultFontFamily { get; set; } = "Yu Gothic UI";
    public double DefaultFontSize { get; set; } = 15;
    public string DefaultFontColor { get; set; } = "#FF262219";
    public int NextColorIndex { get; set; } = 0;
}
