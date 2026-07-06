using System;
using System.Collections.ObjectModel;

namespace MvSticky.Models;

public sealed class StickyNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = string.Empty;
    public string Color { get; set; } = "#FFFFF3A3";
    public string FontFamily { get; set; } = "Yu Gothic UI";
    public double FontSize { get; set; } = 15;
    public string FontColor { get; set; } = "#FF262219";
    public double Left { get; set; } = 120;
    public double Top { get; set; } = 120;
    public double Width { get; set; } = 320;
    public double Height { get; set; } = 240;
    public bool Topmost { get; set; } = false;
    public bool IsEditMode { get; set; } = false;
    public ObservableCollection<NoteBlock> Blocks { get; set; } = new();
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
