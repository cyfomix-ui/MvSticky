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
    public bool BackupEnabled { get; set; }
    public string BackupDirectory { get; set; } = string.Empty;
    public bool BackupPromptSuppressed { get; set; }
    public bool IncludeGeneratedMedia { get; set; } = true;
    public bool IncludeAllMedia { get; set; }
    public DateTime? LastSuccessfulBackupAt { get; set; }
    public string LastBackupError { get; set; } = string.Empty;
    public int BackupRetentionCount { get; set; } = 20;
    public double InlineMediaVolume { get; set; } = 0.48;
    public bool InlineMediaContinuousPlay { get; set; }
}
