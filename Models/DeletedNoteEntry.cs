using System;

namespace MvSticky.Models;

public sealed class DeletedNoteEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public StickyNote Note { get; set; } = new();
    public DateTime DeletedAt { get; set; } = DateTime.Now;
    public string CapturePath { get; set; } = string.Empty;
}
