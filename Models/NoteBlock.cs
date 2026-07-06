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
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
