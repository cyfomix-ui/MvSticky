using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using MvSticky.Services;

namespace MvSticky.Cloud;

public enum CloudManagerSyncState
{
    Unknown, PcOnly, DriveOnly, TransferWaiting, Transferring, Synced, Partial,
    RetryWaiting, TransferFailed, DeleteWaiting, Deleting, ReconcileFailed, OrphanJson, MissingJson
}

public sealed class CloudManagerFileState
{
    public string RelativePath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public DateTime? DriveModifiedTimeUtc { get; init; }
    public bool Required { get; init; } = true;
    public bool ExistsOnDrive { get; init; }
    public string DriveFileId { get; init; } = string.Empty;
}

public sealed class CloudManagerNoteState
{
    public Guid NoteId { get; init; }
    public string Title { get; init; } = string.Empty;
    public bool ExistsOnPc { get; init; }
    public bool DriveJsonExists { get; init; }
    public bool ManifestContainsNote { get; init; }
    public bool CloudEnabledOnPc { get; init; }
    public DateTime PcUpdatedAt { get; init; }
    public DateTime? DriveJsonModifiedTimeUtc { get; init; }
    public DateTime? ManifestUpdatedAtUtc { get; init; }
    public DateTime? LastTransferredAtUtc { get; init; }
    public string SourceClient { get; init; } = string.Empty;
    public string ApplicationVersion { get; init; } = string.Empty;
    public string DriveRootId { get; init; } = string.Empty;
    public string ErrorCode { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
    public CloudManagerSyncState RuntimeState { get; init; } = CloudManagerSyncState.Unknown;
    public int RuntimePercent { get; init; }
    public IReadOnlyList<CloudManagerFileState> Files { get; init; } = Array.Empty<CloudManagerFileState>();
}

public static class CloudManagerStateCalculator
{
    public static CloudManagerSyncState Calculate(CloudManagerNoteState note)
    {
        if (note.RuntimeState is CloudManagerSyncState.Transferring or CloudManagerSyncState.TransferWaiting or CloudManagerSyncState.RetryWaiting or CloudManagerSyncState.TransferFailed or CloudManagerSyncState.DeleteWaiting or CloudManagerSyncState.Deleting)
            return note.RuntimeState;
        if (note.ManifestContainsNote && !note.DriveJsonExists) return CloudManagerSyncState.MissingJson;
        if (note.DriveJsonExists && !note.ManifestContainsNote) return CloudManagerSyncState.OrphanJson;
        if (!note.ExistsOnPc && note.DriveJsonExists) return CloudManagerSyncState.DriveOnly;
        if (note.ExistsOnPc && !note.DriveJsonExists) return CloudManagerSyncState.PcOnly;
        var required = note.Files.ToList();
        var synced = required.Count(x => x.ExistsOnDrive);
        if (note.CloudEnabledOnPc && note.DriveJsonExists && synced == required.Count) return CloudManagerSyncState.Synced;
        return CloudManagerSyncState.Partial;
    }

    public static int Percent(CloudManagerNoteState note, CloudManagerSyncState state)
    {
        if (state == CloudManagerSyncState.Transferring) return Math.Clamp(note.RuntimePercent, 0, 100);
        if (state is CloudManagerSyncState.Synced or CloudManagerSyncState.DriveOnly) return 100;
        if (state == CloudManagerSyncState.Partial)
        {
            var total = Math.Max(1, note.Files.Count);
            return (int)Math.Round(note.Files.Count(x => x.ExistsOnDrive) * 100d / total);
        }
        return 0;
    }
}

public sealed class CloudDriveManagerRow : INotifyPropertyChanged
{
    private bool _isExpanded;
    private bool? _isCloudChecked;
    private bool _canChangeCloud = true;
    private CloudManagerSyncState _syncStateCode;
    private int _progressPercent;
    private string _progressText = string.Empty;
    private Brush _progressBrush = Brushes.Gray;
    private string _errorCode = string.Empty;
    private string _errorMessage = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;
    public Guid NoteId { get; init; }
    public bool IsNote { get; init; }
    public bool IsChild => !IsNote;
    public CloudDriveManagerRow? ParentRow { get; init; }
    public List<CloudDriveManagerRow> Children { get; } = new();
    public string DisplayTitle { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string RelativePath { get; init; } = string.Empty;
    public string DriveFileId { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string SizeText => HumanBytes(SizeBytes);
    public string UpdatedText { get; init; } = string.Empty;
    public int FileGroupOrder { get; init; }
    public string Key => IsNote ? $"N:{NoteId:D}" : $"F:{NoteId:D}:{RelativePath}";
    public bool ExistsOnPc { get; init; }
    public bool DriveJsonExists { get; init; }
    public bool ManifestContainsNote { get; init; }
    public DateTime PcUpdatedAt { get; init; }
    public DateTime? DriveModifiedTimeUtc { get; init; }
    public DateTime? ManifestUpdatedAtUtc { get; init; }
    public DateTime? LastTransferredAtUtc { get; init; }
    public string SourceClient { get; init; } = string.Empty;
    public string ApplicationVersion { get; init; } = string.Empty;
    public string DriveRootId { get; init; } = string.Empty;
    public long PcTotalBytes { get; init; }
    public long DriveTotalBytes { get; init; }
    public CloudPreviewInfo? PreviewInfo { get; init; }
    public int SyncedFileCount { get; set; }
    public int TotalFileCount { get; set; }
    public bool IsDriveOnly => !ExistsOnPc && DriveJsonExists;
    public bool IsLocalOnly => ExistsOnPc && !DriveJsonExists;
    public bool IsPartial => SyncStateCode == CloudManagerSyncState.Partial;
    public bool IsProblem => SyncStateCode != CloudManagerSyncState.Synced;
    public bool IsExpanded { get => _isExpanded; set { if (_isExpanded == value) return; _isExpanded = value; Changed(); Changed(nameof(ExpandGlyph)); } }
    public string ExpandGlyph => IsNote ? (IsExpanded ? "▼" : "▶") : string.Empty;
    public bool? IsCloudChecked { get => _isCloudChecked; set { if (_isCloudChecked == value) return; _isCloudChecked = value; Changed(); } }
    public bool CanChangeCloud { get => _canChangeCloud; set { if (_canChangeCloud == value) return; _canChangeCloud = value; Changed(); } }
    public CloudManagerSyncState SyncStateCode { get => _syncStateCode; set { if (_syncStateCode == value) return; _syncStateCode = value; Changed(); Changed(nameof(IsPartial)); Changed(nameof(IsProblem)); } }
    public int ProgressPercent { get => _progressPercent; set { _progressPercent = Math.Clamp(value, 0, 100); Changed(); } }
    public string ProgressText { get => _progressText; set { _progressText = value; Changed(); } }
    public Brush ProgressBrush { get => _progressBrush; set { _progressBrush = value; Changed(); } }
    public string ErrorCode { get => _errorCode; set { _errorCode = value; Changed(); Changed(nameof(ErrorToolTip)); } }
    public string ErrorMessage { get => _errorMessage; set { _errorMessage = value; Changed(); Changed(nameof(ErrorToolTip)); } }
    public string ErrorToolTip => string.Join("\n", new[] { ErrorCode, ErrorMessage }.Where(x => !string.IsNullOrWhiteSpace(x)));

    public void SetState(CloudManagerSyncState state, int percent = -1, string? fileName = null)
    {
        SyncStateCode = state;
        ProgressPercent = percent >= 0 ? percent : state switch { CloudManagerSyncState.Synced or CloudManagerSyncState.DriveOnly => 100, CloudManagerSyncState.Partial => TotalFileCount == 0 ? 0 : (int)Math.Round(SyncedFileCount * 100d / TotalFileCount), _ => 0 };
        ProgressBrush = state switch
        {
            CloudManagerSyncState.Synced or CloudManagerSyncState.Transferring => new SolidColorBrush(Color.FromRgb(55, 180, 115)),
            CloudManagerSyncState.Partial => new SolidColorBrush(Color.FromRgb(218, 180, 62)),
            CloudManagerSyncState.DriveOnly => new SolidColorBrush(Color.FromRgb(64, 135, 220)),
            CloudManagerSyncState.TransferFailed => new SolidColorBrush(Color.FromRgb(215, 72, 72)),
            CloudManagerSyncState.DeleteWaiting or CloudManagerSyncState.Deleting => new SolidColorBrush(Color.FromRgb(225, 135, 45)),
            CloudManagerSyncState.OrphanJson => new SolidColorBrush(Color.FromRgb(235, 156, 54)),
            CloudManagerSyncState.MissingJson => new SolidColorBrush(Color.FromRgb(215, 72, 72)),
            CloudManagerSyncState.Unknown or CloudManagerSyncState.ReconcileFailed => new SolidColorBrush(Color.FromRgb(145, 105, 185)),
            _ => new SolidColorBrush(Color.FromRgb(105, 115, 130))
        };
        ProgressText = state switch
        {
            CloudManagerSyncState.Synced => UiText.T("同期済", "Synced"),
            CloudManagerSyncState.Transferring => UiText.T($"転送中 {ProgressPercent}%", $"Transferring {ProgressPercent}%"),
            CloudManagerSyncState.TransferWaiting => UiText.T("転送待ち", "Waiting"),
            CloudManagerSyncState.Partial => UiText.T($"一部同期 {SyncedFileCount}/{TotalFileCount}", $"Partial {SyncedFileCount}/{TotalFileCount}"),
            CloudManagerSyncState.PcOnly => UiText.T("PCのみ", "PC only"),
            CloudManagerSyncState.DriveOnly => UiText.T("Driveのみ・PC未取込", "Drive only - not imported"),
            CloudManagerSyncState.RetryWaiting => UiText.T("再試行待ち", "Retry waiting"),
            CloudManagerSyncState.TransferFailed => UiText.T("転送失敗", "Transfer failed"),
            CloudManagerSyncState.DeleteWaiting => UiText.T("削除待ち", "Delete waiting"),
            CloudManagerSyncState.Deleting => UiText.T("削除中", "Deleting"),
            CloudManagerSyncState.OrphanJson => UiText.T("孤立JSON・manifest外", "Orphan JSON - outside manifest"),
            CloudManagerSyncState.MissingJson => UiText.T("manifestのみ・JSON欠損", "Manifest only - JSON missing"),
            _ => UiText.T("照合不能", "Unavailable")
        } + (string.IsNullOrWhiteSpace(fileName) ? string.Empty : " · " + fileName);
    }

    public void SetChildrenEnabled(bool enabled) { CanChangeCloud = enabled; foreach (var child in Children) child.CanChangeCloud = enabled; }
    private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    private static string HumanBytes(long n) => n >= 1L << 30 ? $"{n / (double)(1L << 30):0.##} GB" : n >= 1L << 20 ? $"{n / (double)(1L << 20):0.##} MB" : n >= 1L << 10 ? $"{n / 1024d:0.##} KB" : $"{n} B";
}
