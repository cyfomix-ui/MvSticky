using System;
using System.Collections.Generic;

namespace MvSticky.Models;

public sealed class NoteOverlayPoint
{
    public double X { get; set; }
    public double Y { get; set; }
}

public sealed class NoteOverlayItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Kind { get; set; } = "Rectangle";
    public double X { get; set; } = 24;
    public double Y { get; set; } = 24;
    public double Width { get; set; } = 120;
    public double Height { get; set; } = 80;
    public string StrokeColor { get; set; } = "#FFFF6A00";
    public double StrokeThickness { get; set; } = 3;
    public string ImagePath { get; set; } = string.Empty;
    public double Opacity { get; set; } = 1.0;
    public string Text { get; set; } = string.Empty;
    public string TextFontFamily { get; set; } = "Yu Gothic UI";
    public double TextFontSize { get; set; } = 18;
    public string ContentDisplayMode { get; set; } = "Both";
    public bool FlipHorizontal { get; set; } = false;
    public bool FlipVertical { get; set; } = false;
    public List<NoteOverlayPoint> Points { get; set; } = new();
}
