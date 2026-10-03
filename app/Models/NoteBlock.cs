using System;
namespace MvSticky.Models;

public enum NoteBlockType
{
    Url,
    Image,
    Audio,
    Video,
    File
}

public sealed class NoteBlock
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public NoteBlockType Type { get; set; }
    public string Source { get; set; } = string.Empty;
    public string OriginalSource { get; set; } = string.Empty;
    public string LinkUrl { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string BrowserThumbnailPath { get; set; } = string.Empty;
    public DateTime? BrowserLastRefreshAt { get; set; }
    public DateTime? BrowserLastAutoRefreshSkippedAt { get; set; }
    public int BrowserRefreshMinutes { get; set; } = 0;
    public bool BrowserShowTimer { get; set; } = false;
    public bool BrowserLoopEnabled { get; set; } = false;
    public bool BrowserInlineMode { get; set; } = true;
    public bool BrowserThumbnailMode { get; set; } = false;
    public double MediaWidth { get; set; } = 0;
    public double MediaHeight { get; set; } = 0;
    public bool MediaFillNote { get; set; } = false;
    public double MediaZoom { get; set; } = 1.0;
    public double MediaOffsetX { get; set; } = 0;
    public double MediaOffsetY { get; set; } = 0;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
