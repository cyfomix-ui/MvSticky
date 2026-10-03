using System;
using System.Collections.ObjectModel;

namespace MvSticky.Models;

public sealed class StickyNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string TitleText { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string FormattedTextXamlPackage { get; set; } = string.Empty;
    public string Color { get; set; } = "#FFFFF3A3";
    public string FontFamily { get; set; } = "Yu Gothic UI";
    public double FontSize { get; set; } = 15;
    public string FontColor { get; set; } = "#FF262219";
    public double TitleFontSize { get; set; } = 0;
    public string TitleFontColor { get; set; } = string.Empty;
    public double CardFontSize { get; set; } = 0;
    public string CardFontColor { get; set; } = string.Empty;
    public double TimestampFontSize { get; set; } = 10.8;
    public string TimestampFontColor { get; set; } = string.Empty;
    public double Left { get; set; } = 120;
    public double Top { get; set; } = 120;
    public double Width { get; set; } = 320;
    public double Height { get; set; } = 240;
    // The last user-selected monitor and position relative to its top-left corner.
    // These survive a temporary fallback to another monitor.
    public string HomeScreenDeviceName { get; set; } = string.Empty;
    public double? HomeOffsetX { get; set; }
    public double? HomeOffsetY { get; set; }
    // Legacy positions whose monitor is currently unavailable cannot yet be
    // associated with a device. Keep the original virtual-desktop coordinates.
    public double? HomeAbsoluteLeft { get; set; }
    public double? HomeAbsoluteTop { get; set; }
    public double EditTextAreaHeight { get; set; } = 0;
    public double EditMediaAreaHeight { get; set; } = 0;
    public int MediaCarouselIndex { get; set; } = 0;
    public bool IsUserSized { get; set; } = false;
    public bool Topmost { get; set; } = false;
    public bool IsEditMode { get; set; } = false;
    public string DisplayCycleMode { get; set; } = "Normal";
    public bool StickySaverDisabled { get; set; } = false;
    public int ManualOpacityPercent { get; set; } = 0;
    public double PanelOpacity { get; set; } = 1.0;
    public bool ReminderEnabled { get; set; } = false;
    public string ReminderMode { get; set; } = "OneTime";
    public DateTime? ReminderAt { get; set; } = null;
    public string ReminderDailyTime { get; set; } = "09:00";
    public int ReminderHourlyMinute { get; set; } = 0;
    public string ReminderActiveStartTime { get; set; } = "09:00";
    public string ReminderActiveEndTime { get; set; } = "18:00";
    public int ReminderTimerMinutes { get; set; } = 10;
    public bool ReminderSoundEnabled { get; set; } = true;
    public string ReminderSoundPath { get; set; } = string.Empty;
    public DateTime? ReminderLastFiredAt { get; set; } = null;
    public ObservableCollection<NoteBlock> Blocks { get; set; } = new();
    public ObservableCollection<NoteOverlayItem> OverlayItems { get; set; } = new();
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public bool CloudSyncEnabled { get; set; } = false;
    public string CloudSyncState { get; set; } = "Disabled";
    public DateTime? CloudLastSyncedAtUtc { get; set; }
    public string CloudLastError { get; set; } = string.Empty;
    public long CloudRevision { get; set; } = 0;
    public bool CloudFileExists { get; set; } = false;
    public int CloudSyncProgressPercent { get; set; } = 0;
    public string CloudAccountKey { get; set; } = string.Empty;
    public string SourceDeviceName { get; set; } = string.Empty;
    public string TargetDeviceName { get; set; } = string.Empty;
}
