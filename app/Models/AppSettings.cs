using System;
using System.Collections.Generic;

namespace MvSticky.Models;

public sealed class AppSettings
{
    public double DefaultNoteWidth { get; set; } = 330;
    public double DefaultNoteHeight { get; set; } = 250;
    public string DefaultFontFamily { get; set; } = "Yu Gothic UI";
    public double DefaultFontSize { get; set; } = 15;
    public double ThumbnailHoverScale { get; set; } = 1.0;
    public bool ThumbnailHoverPreviewEnabled { get; set; } = true;
    public string SkippedUpdateVersion { get; set; } = string.Empty;
    public string DefaultFontColor { get; set; } = "#FF262219";
    public int NextColorIndex { get; set; } = 0;
    public bool StickySaverEnabled { get; set; }
    public int StickySaverIdleMinutes { get; set; } = 1;
    public int StickySaverOpacityPercent { get; set; } = 10;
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
    public bool CloudTransferEnabled { get; set; }
    public string CloudProvider { get; set; } = "GoogleDrive";
    public bool CloudIncludeImages { get; set; } = true;
    public bool CloudIncludeDocuments { get; set; } = true;
    public bool CloudIncludeAudio { get; set; }
    public bool CloudIncludeVideo { get; set; }
    public bool CloudIncludeOtherMedia { get; set; } = true;
    public bool CloudIncludePwaPreview { get; set; } = true;
    public int CloudTransferLimitMb { get; set; } = 256;
    public int CloudSingleFileLimitMb { get; set; } = 256;
    public int CloudNoteTotalLimitMb { get; set; } = 1024;
    public int CloudSyncIntervalSeconds { get; set; } = 60;
    public bool CloudSyncOnStartup { get; set; } = true;
    public bool CloudSyncOnNetworkRestore { get; set; } = true;
    public bool CloudIncludePdf { get; set; } = true;
    public bool CloudIncludeMarkdownText { get; set; } = true;
    public bool CloudIncludeOfficeDocuments { get; set; } = true;
    public string CloudAccountDisplayName { get; set; } = string.Empty;
    public List<Guid> CloudTransferredNoteIds { get; set; } = new();

    public double CloudDriveManagerWindowLeft { get; set; } = -1;
    public double CloudDriveManagerWindowTop { get; set; } = -1;
    public double CloudDriveManagerWindowWidth { get; set; } = 1120;
    public double CloudDriveManagerWindowHeight { get; set; } = 760;
    public double CloudDriveManagerDetailWidth { get; set; } = 420;
    public double CloudDriveManagerFontScale { get; set; } = 1.0;
}
