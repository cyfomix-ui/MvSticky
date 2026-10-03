using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingColor = System.Drawing.Color;
using DrawingFont = System.Drawing.Font;
using DrawingFontStyle = System.Drawing.FontStyle;
using DrawingGraphics = System.Drawing.Graphics;
using DrawingGraphicsUnit = System.Drawing.GraphicsUnit;
using DrawingIcon = System.Drawing.Icon;
using DrawingPen = System.Drawing.Pen;
using DrawingPoint = System.Drawing.Point;
using DrawingSolidBrush = System.Drawing.SolidBrush;
using MvSticky.Models;
using MvSticky.Cloud;
using MvSticky.Services;
using MvSticky.Windows;
using WpfVisualTreeHelper = System.Windows.Media.VisualTreeHelper;
using WpfWindow = System.Windows.Window;
using WpfWindowInteropHelper = System.Windows.Interop.WindowInteropHelper;
using WpfPoint = System.Windows.Point;
using WpfRect = System.Windows.Rect;
using WpfApplication = System.Windows.Application;
using WpfMessageBox = System.Windows.MessageBox;
using WpfMessageBoxButton = System.Windows.MessageBoxButton;
using WpfMessageBoxImage = System.Windows.MessageBoxImage;
using WpfMessageBoxResult = System.Windows.MessageBoxResult;
using WinFormsContextMenuStrip = System.Windows.Forms.ContextMenuStrip;
using WinFormsFolderBrowserDialog = System.Windows.Forms.FolderBrowserDialog;
using WinFormsDialogResult = System.Windows.Forms.DialogResult;
using WinFormsControl = System.Windows.Forms.Control;
using WinFormsNotifyIcon = System.Windows.Forms.NotifyIcon;
using WinFormsScreen = System.Windows.Forms.Screen;
using WinFormsSystemInformation = System.Windows.Forms.SystemInformation;
using WinFormsTimer = System.Windows.Forms.Timer;
using WinFormsToolStripSeparator = System.Windows.Forms.ToolStripSeparator;
using WinFormsNativeWindow = System.Windows.Forms.NativeWindow;
using WinFormsCreateParams = System.Windows.Forms.CreateParams;
using WinFormsMessage = System.Windows.Forms.Message;

namespace MvSticky;

public sealed partial class AppController : IDisposable
{
    private const uint GwHwndPrev = 3;

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeWindowRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeWindowRect lpRect);
    private static readonly string[] PastelPalette =
    {
        "#FFFFF6A8", // bright yellow
        "#FFD8FFB8", // bright green
        "#FFCDEBFF", // bright blue
        "#FFFFD1EA", // bright pink
        "#FFE7D5FF", // bright lavender
        "#FFFFD8B8", // bright peach
        "#FFCFFFF1", // bright mint
        "#FFFFF1C6"  // bright cream
    };

    private readonly NoteStore _store = new();
    private readonly DeletedNoteStore _deletedNoteStore = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly ExternalBackupService _externalBackupService = new();
    private readonly ICloudTransferService _cloudTransferService = new GoogleDriveCloudService();
    private readonly CloudTransferCoordinator _cloudTransferCoordinator = new();
    private readonly CloudSyncQueueStore _cloudSyncQueue = new();
    private readonly CloudTransferLogStore _cloudTransferLog = new();
    private readonly ActivityLogService _activityLog = new();
    private readonly CloudBackgroundSyncService _cloudBackgroundSync;
    private readonly HashSet<Guid> _cloudTransfersInProgress = new();
    private readonly ObservableCollection<StickyNote> _notes = new();
    private readonly Dictionary<Guid, StickyNoteWindow> _windows = new();
    private readonly HashSet<Guid> _desktopSelectedNoteIds = new();
    private readonly Dictionary<Guid, (double Left, double Top)> _desktopGroupDragStartPositions = new();
    private Guid? _desktopPrimarySelectedNoteId;
    private Guid? _desktopGroupDragLeaderId;
    private bool _applyingDesktopGroupDrag;
    private readonly WinFormsNotifyIcon _trayIcon;
    private WinFormsTimer? _traySingleClickTimer;
    private AppSettings _settings;
    private bool _isExiting;
    private int _disposeState;
    private IntPtr _mouseHookHandle = IntPtr.Zero;
    private GlobalHotKeyWindow? _globalHotKeyWindow;
    private LowLevelMouseProc? _mouseProc;
    private int _desktopClickCount;
    private DateTime _lastDesktopClickAt = DateTime.MinValue;
    private DrawingPoint _lastDesktopClickPoint = DrawingPoint.Empty;
    private WinFormsContextMenuStrip? _desktopQuickMenu;
    private NotePaletteWindow? _notePaletteWindow;
    private NoteMiniPreviewWindow? _noteMiniPreviewWindow;
    private CloudDriveManagerWindow? _cloudDriveManagerWindow;
    private CloudConnectionManagerWindow? _cloudConnectionManagerWindow;
    private Guid? _paletteHoveredNoteId;
    private readonly System.Windows.Threading.DispatcherTimer _saveDebounceTimer = new(System.Windows.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(750) };
    private readonly System.Windows.Threading.DispatcherTimer _periodicSaveTimer = new(System.Windows.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(2) };
    private readonly System.Windows.Threading.DispatcherTimer _stickySaverIdleTimer = new(System.Windows.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private readonly System.Windows.Threading.DispatcherTimer _stickySaverFadeTimer = new(System.Windows.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(350) };
    private readonly Dictionary<Guid, StickySaverNoteState> _stickySaverStates = new();
    private Queue<StickyNote>? _startupNotesToShow;
    private readonly System.Windows.Threading.DispatcherTimer _displayChangeTimer = new(System.Windows.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private string _displayConfiguration = string.Empty;
    private bool _reconcilingDisplays;

    private sealed class StickySaverNoteState
    {
        public DateTime LastActivityAt { get; set; } = DateTime.Now;
        public double Opacity { get; set; } = 1.0;
        public bool Fading { get; set; }
        public bool Dimmed { get; set; }
    }
    private Task _backgroundSaveTask = Task.CompletedTask;
    private long _saveGeneration;
    private bool _saveDirty;
    private bool _saveInProgress;
    private bool _saveAgain;
    private bool _saveErrorShown;
    private int _externalBackupInProgress;

    private const int WhMouseLl = 14;
    private const int WmLButtonDown = 0x0201;
    private const int GaRoot = 2;
    private const int WmHotKey = 0x0312;
    private const uint ModControl = 0x0002;
    private const uint ModWin = 0x0008;
    private const int HotKeyRegionCapture = 0x4D58;
    private const int HotKeyWindowCapture = 0x4D57;

    private sealed class GlobalHotKeyWindow : WinFormsNativeWindow, IDisposable
    {
        private readonly Action<int> _onHotKey;

        public GlobalHotKeyWindow(Action<int> onHotKey)
        {
            _onHotKey = onHotKey;
            CreateHandle(new WinFormsCreateParams());
        }

        public bool Register(int id, uint modifiers, uint key) => RegisterHotKey(Handle, id, modifiers, key);

        protected override void WndProc(ref WinFormsMessage m)
        {
            if (m.Msg == WmHotKey)
            {
                _onHotKey(m.WParam.ToInt32());
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                UnregisterHotKey(Handle, HotKeyRegionCapture);
                UnregisterHotKey(Handle, HotKeyWindowCapture);
                DestroyHandle();
            }
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private enum DeleteNoteChoice
    {
        Cancel,
        DeleteToHistory,
        DeleteForever
    }

    public AppController(bool suppressWelcomeNote = false)
    {
        _cloudBackgroundSync = new CloudBackgroundSyncService(_cloudSyncQueue, _cloudTransferLog, ProcessCloudSyncJobAsync);
        _cloudBackgroundSync.StateChanged += OnCloudSyncStateChanged;
        _settings = _settingsStore.Load();
        _trayIcon = CreateTrayIcon();
        _saveDebounceTimer.Tick += async (_, _) => { _saveDebounceTimer.Stop(); await SaveInBackgroundAsync(); };
        _periodicSaveTimer.Tick += async (_, _) => { if (_saveDirty) await SaveInBackgroundAsync(); };
        _periodicSaveTimer.Start();
        _stickySaverIdleTimer.Tick += (_, _) => CheckStickySaverIdle();
        _stickySaverFadeTimer.Tick += (_, _) => AdvanceStickySaverFade();
        System.Windows.Input.InputManager.Current.PreProcessInput += OnGlobalPreProcessInput;
        if (_settings.StickySaverEnabled) _stickySaverIdleTimer.Start();
        _displayConfiguration = GetDisplayConfiguration();
        _displayChangeTimer.Tick += (_, _) => { _displayChangeTimer.Stop(); ReconcileNoteDisplays(); };
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        // Start the shared WebView2 environment before note windows are created. Browser notes
        // can then reuse the already-starting profile instead of making the first visible card
        // pay the whole environment startup cost. Do not await here: desktop notes still appear
        // immediately while WebView2 warms in parallel.
        _ = WebView2EnvironmentService.GetEnvironmentAsync();

        LoadNotes(createWelcomeNote: !suppressWelcomeNote);
        LoadGroupTrays();
        InstallDesktopTripleClickHook();
        InstallGlobalCaptureHotKeys();
        _cloudBackgroundSync.StartManualOnly();
        _activityLog.Write("Info", "Cloud", "同期サービス開始（手動実行モード）");
    }


    private void OnCloudSyncStateChanged(object? sender, CloudSyncStateChangedEventArgs e)
    {
        WpfApplication.Current.Dispatcher.BeginInvoke(() =>
        {
            var note = _notes.FirstOrDefault(n => n.Id == e.NoteId);
            if (note is null) return;
            note.CloudSyncState = e.State;
            note.CloudSyncProgressPercent = Math.Clamp(e.Percent, 0, 100);
            note.CloudLastError = e.State is "Failed" or "ReconnectRequired" ? e.Message : string.Empty;
            if (e.State == "Completed") { note.CloudLastSyncedAtUtc = DateTime.UtcNow; note.CloudFileExists = true; }
            if (_windows.TryGetValue(e.NoteId, out var window)) window.UpdateCloudSyncProgress(e.State, e.Percent);
            RequestSave();
        });
    }

    private async Task<CloudSyncExecutionResult> ProcessCloudSyncJobAsync(CloudSyncJob job, IProgress<CloudTransferProgress> progress, CancellationToken cancellationToken)
    {
        var note = WpfApplication.Current.Dispatcher.Invoke(() => _notes.FirstOrDefault(n => n.Id == job.NoteId));
        if (note is null) return new CloudSyncExecutionResult { State = "Failed", Message = "対象付箋が見つかりません。" };
        if (job.Kind == CloudSyncJobKind.DeleteNote)
        {
            var deleted = await _cloudTransferService.DeleteManagedNoteAsync(job.NoteId, progress, cancellationToken).ConfigureAwait(false);
            if (deleted.Success)
            {
                WpfApplication.Current.Dispatcher.Invoke(() =>
                {
                    _settings.CloudTransferredNoteIds.Remove(job.NoteId);
                    _settingsStore.Save(_settings);
                    note.CloudFileExists = false;
                    note.CloudLastSyncedAtUtc = null;
                    note.CloudSyncState = "Disabled";
                    note.CloudSyncProgressPercent = 0;
                    RequestSave();
                });
                return new CloudSyncExecutionResult { Success = true, State = "Deleted", Message = UiText.T("ドライブから削除しました。", "Deleted from Drive.") };
            }
            return new CloudSyncExecutionResult { Retryable = !deleted.Cancelled, State = deleted.Cancelled ? "Cancelled" : "RetryWaiting", Message = deleted.ErrorMessage };
        }
        if (!note.CloudSyncEnabled) return new CloudSyncExecutionResult { Success = true, State = "Disabled", Message = "同期対象外" };
        if (!_settings.CloudTransferEnabled) return new CloudSyncExecutionResult { Retryable = true, State = "Paused", Message = "Cloud転送設定が無効です。" };
        if (!GoogleOAuthConfiguration.IsOfficialCloudBuild) return new CloudSyncExecutionResult { State = "Failed", ErrorCode = "CLOUD_GOOGLE_NOT_INCLUDED", Message = "公式Cloudビルドではありません。" };
        if (!_cloudTransferService.IsAuthenticated) return new CloudSyncExecutionResult { Retryable = true, State = "ReconnectRequired", Message = "Google Driveへ再接続してください。" };
        StickyNoteWindow? window = null;
        WpfApplication.Current.Dispatcher.Invoke(() => { _windows.TryGetValue(job.NoteId, out window); window?.FlushToModel(); });
        var preparation = WpfApplication.Current.Dispatcher.Invoke(() => _cloudTransferCoordinator.Prepare(note, _settings, window));
        if (!preparation.IsWithinLimit) return new CloudSyncExecutionResult { State = "SizeExceeded", Message = $"転送上限 {preparation.LimitMb} MBを超えています。" };
        var result = await _cloudTransferService.TransferNoteAsync(preparation.Package, progress, cancellationToken).ConfigureAwait(false);
        if (preparation.PreviewGenerationFailed)
            return new CloudSyncExecutionResult { Success = false, Retryable = true, State = "Partial", ErrorCode = "PREVIEW_GENERATION_FAILED", Message = "一部同期・プレビュー生成失敗: " + preparation.PreviewError };
        if (result.Success) return new CloudSyncExecutionResult { Success = true, State = "Completed", Message = "同期済" };
        if (result.PartialSuccess) return new CloudSyncExecutionResult { Success = false, Retryable = true, State = "Partial", ErrorCode = result.ErrorCode, Message = "一部同期・" + result.ErrorMessage };
        if (result.Cancelled) return new CloudSyncExecutionResult { Retryable = true, State = "RetryWaiting", Message = "転送が中断されました。" };
        var reconnect = result.ErrorMessage.Contains("401", StringComparison.OrdinalIgnoreCase) || result.ErrorMessage.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase);
        return new CloudSyncExecutionResult { Retryable = !reconnect, State = reconnect ? "ReconnectRequired" : "RetryWaiting", Message = result.ErrorMessage };
    }

    private bool ConfigureBackupDirectory()
    {
        using var dialog = new WinFormsFolderBrowserDialog
        {
            Description = UiText.T("MvStickyバックアップ先を選択", "Select MvSticky backup directory"),
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
            SelectedPath = _settings.BackupDirectory
        };
        if (dialog.ShowDialog() != WinFormsDialogResult.OK) return false;

        _settings.BackupDirectory = dialog.SelectedPath;
        _settings.BackupEnabled = true;
        _settings.BackupPromptSuppressed = true;
        var sourceRoot = Path.GetPathRoot(_store.DataDirectory);
        var backupRoot = Path.GetPathRoot(dialog.SelectedPath);
        if (string.Equals(sourceRoot, backupRoot, StringComparison.OrdinalIgnoreCase))
        {
            WpfMessageBox.Show(UiText.T(
                "同じドライブが選択されています。物理ディスク障害への対策には別ドライブを推奨します。",
                "The same drive was selected. Choose another drive to protect against physical disk failure."),
                "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Warning);
        }
        _settingsStore.Save(_settings);
        return true;
    }

    private async Task RunExternalBackupManuallyAsync()
    {
        if ((!_settings.BackupEnabled || string.IsNullOrWhiteSpace(_settings.BackupDirectory)) && !ConfigureBackupDirectory())
            return;

        if (Interlocked.CompareExchange(ref _externalBackupInProgress, 1, 0) != 0)
        {
            _trayIcon.ShowBalloonTip(2500, "MvSticky", UiText.T("バックアップは実行中です。", "Backup is already running."), System.Windows.Forms.ToolTipIcon.Info);
            return;
        }

        SaveNow();
        if (_saveDirty)
        {
            Interlocked.Exchange(ref _externalBackupInProgress, 0);
            WpfMessageBox.Show(UiText.T("ローカル保存が完了していないため、バックアップを開始できません。", "Backup cannot start because local saving has not completed."),
                "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Warning);
            return;
        }

        var backupDirectory = _settings.BackupDirectory;
        var retentionCount = _settings.BackupRetentionCount;
        var dataDirectory = _store.DataDirectory;
        var stopwatch = Stopwatch.StartNew();
        _activityLog.Write("Info", "Backup", "手動バックアップ開始");
        try
        {
            await Task.Run(() => _externalBackupService.Backup(backupDirectory, retentionCount, dataDirectory, createHistory: true));
            stopwatch.Stop();
            _settings.LastSuccessfulBackupAt = DateTime.Now;
            _settings.LastBackupError = string.Empty;
            _settingsStore.Save(_settings);
            _activityLog.Write("Info", "Backup", "手動バックアップ完了", detail: $"ElapsedMs={stopwatch.ElapsedMilliseconds}");
            _trayIcon.ShowBalloonTip(3000, "MvSticky", UiText.T("バックアップが完了しました。", "Backup completed."), System.Windows.Forms.ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _settings.LastBackupError = ex.Message;
            _settingsStore.Save(_settings);
            _activityLog.Write("Error", "Backup", "手動バックアップ失敗", detail: $"ElapsedMs={stopwatch.ElapsedMilliseconds}; {ex.Message}");
            WpfMessageBox.Show(UiText.T("バックアップに失敗しました。\n", "Backup failed.\n") + ex.Message,
                "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
        }
        finally
        {
            Interlocked.Exchange(ref _externalBackupInProgress, 0);
        }
    }

    public void CreateNoteNearCursor()
    {
        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        CreateNoteAt(dip.X + 14, dip.Y + 14, startInEditMode: false);
    }

    public void CreateNoteAboveTrayIcon()
    {
        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        var width = SafeNoteWidth();
        var height = SafeNoteHeight();
        CreateNoteAt(dip.X - width + 42, dip.Y - height - 48, startInEditMode: false);
    }

    private StickyNote CreateNoteAt(double left, double top, bool startInEditMode)
    {
        var width = SafeNoteWidth();
        var height = SafeNoteHeight();
        var pos = ClampToVirtualDesktop(left, top, width, height);

        var note = new StickyNote
        {
            Left = pos.X,
            Top = pos.Y,
            Width = width,
            Height = height,
            Color = GetNextPastelColor(),
            FontFamily = SafeFontFamily(_settings.DefaultFontFamily),
            FontSize = SafeFontSize(_settings.DefaultFontSize),
            FontColor = SafeFontColor(_settings.DefaultFontColor),
            TimestampFontSize = 21.6,
            IsEditMode = startInEditMode,
            Text = ""
        };

        _notes.Add(note);
        ShowNote(note);
        Save();
        return note;
    }

    public void ShowAllNotes()
    {
        RestoreStickySaverVisibility(resetIdleTimer: true);
        foreach (var note in _notes)
        {
            ShowNote(note);
        }
    }

    private void PlaceAllShownNotesBehind()
    {
        foreach (var pair in _windows.ToArray())
        {
            var note = _notes.FirstOrDefault(n => n.Id == pair.Key);
            if (note is not null)
            {
                // 「全付箋を貼付け」は、常に前面指定も解除してデスクトップ寄りへ戻す。
                note.Topmost = false;
            }

            var window = pair.Value;
            if (window is null || !window.IsVisible)
            {
                continue;
            }

            try
            {
                window.Topmost = false;
                window.PlaceBehindNormalWindows();
            }
            catch
            {
                // 背面化に失敗しても、他の付箋処理は続行する。
            }
        }

        Save();
    }

    private static WpfPoint ScreenPixelsToDips(int x, int y)
    {
        var scaleX = 1.0;
        var scaleY = 1.0;
        var visual = WpfApplication.Current.Windows.OfType<WpfWindow>().FirstOrDefault();
        if (visual is not null)
        {
            var dpi = WpfVisualTreeHelper.GetDpi(visual);
            scaleX = dpi.DpiScaleX <= 0 ? 1.0 : dpi.DpiScaleX;
            scaleY = dpi.DpiScaleY <= 0 ? 1.0 : dpi.DpiScaleY;
        }
        return new WpfPoint(x / scaleX, y / scaleY);
    }

    private static string GetDisplayConfiguration() => string.Join("|", WinFormsScreen.AllScreens
        .OrderBy(s => s.DeviceName, StringComparer.OrdinalIgnoreCase)
        .Select(s => $"{s.DeviceName}:{s.Bounds.Left},{s.Bounds.Top},{s.Bounds.Width},{s.Bounds.Height}"));

    private static WpfRect GetScreenBoundsInDips(WinFormsScreen screen)
    {
        var topLeft = ScreenPixelsToDips(screen.Bounds.Left, screen.Bounds.Top);
        var bottomRight = ScreenPixelsToDips(screen.Bounds.Right, screen.Bounds.Bottom);
        return new WpfRect(topLeft, bottomRight);
    }

    private static WinFormsScreen? FindNoteScreen(double left, double top, double width, double height)
    {
        var center = new WpfPoint(left + width / 2, top + height / 2);
        return WinFormsScreen.AllScreens.FirstOrDefault(screen => GetScreenBoundsInDips(screen).Contains(center));
    }

    private void CaptureNoteHome(StickyNote note)
    {
        if (_reconcilingDisplays || _displayChangeTimer.IsEnabled) return;
        if (GetDisplayConfiguration() != _displayConfiguration)
        {
            _displayChangeTimer.Stop();
            _displayChangeTimer.Start();
            return;
        }
        var screen = FindNoteScreen(note.Left, note.Top, note.Width, note.Height);
        if (screen is null) return;
        var bounds = GetScreenBoundsInDips(screen);
        note.HomeScreenDeviceName = screen.DeviceName;
        note.HomeOffsetX = note.Left - bounds.Left;
        note.HomeOffsetY = note.Top - bounds.Top;
        note.HomeAbsoluteLeft = null;
        note.HomeAbsoluteTop = null;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        WpfApplication.Current?.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_isExiting) return;
            _displayChangeTimer.Stop();
            _displayChangeTimer.Start();
        }));
    }

    private void ReconcileNoteDisplays()
    {
        _reconcilingDisplays = true;
        try
        {
            foreach (var note in _notes)
            {
                if (string.IsNullOrEmpty(note.HomeScreenDeviceName) && note.HomeAbsoluteLeft.HasValue && note.HomeAbsoluteTop.HasValue)
                {
                    if (FindNoteScreen(note.HomeAbsoluteLeft.Value, note.HomeAbsoluteTop.Value, note.Width, note.Height) is not null)
                    {
                        note.Left = note.HomeAbsoluteLeft.Value;
                        note.Top = note.HomeAbsoluteTop.Value;
                        if (_windows.TryGetValue(note.Id, out var recoveredWindow))
                            recoveredWindow.ApplyArrangedNormalBounds(note.Left, note.Top, note.Width, note.Height);
                    }
                    continue;
                }
                if (string.IsNullOrEmpty(note.HomeScreenDeviceName) || !note.HomeOffsetX.HasValue || !note.HomeOffsetY.HasValue)
                    continue;
                var screen = WinFormsScreen.AllScreens.FirstOrDefault(s => string.Equals(s.DeviceName, note.HomeScreenDeviceName, StringComparison.OrdinalIgnoreCase));
                var position = screen is null
                    ? GetFallbackNotePosition(note.Left, note.Top, note.Width, note.Height)
                    : new WpfPoint(GetScreenBoundsInDips(screen).Left + note.HomeOffsetX.Value, GetScreenBoundsInDips(screen).Top + note.HomeOffsetY.Value);
                if (Math.Abs(note.Left - position.X) < 0.5 && Math.Abs(note.Top - position.Y) < 0.5) continue;
                note.Left = position.X;
                note.Top = position.Y;
                if (_windows.TryGetValue(note.Id, out var window))
                    window.ApplyArrangedNormalBounds(note.Left, note.Top, note.Width, note.Height);
            }
            _displayConfiguration = GetDisplayConfiguration();
            RequestSave();
        }
        finally { _reconcilingDisplays = false; }
    }

    private static WpfPoint GetFallbackNotePosition(double left, double top, double width, double height)
    {
        if (FindNoteScreen(left, top, width, height) is not null) return new WpfPoint(left, top);
        var primary = WinFormsScreen.PrimaryScreen ?? WinFormsScreen.AllScreens.First();
        var bounds = GetScreenBoundsInDips(primary);
        return new WpfPoint(
            Math.Clamp(left, bounds.Left + 20, Math.Max(bounds.Left + 20, bounds.Right - width - 20)),
            Math.Clamp(top, bounds.Top + 20, Math.Max(bounds.Top + 20, bounds.Bottom - height - 20)));
    }

    private static WpfPoint ClampToVirtualDesktop(double left, double top, double width, double height)
    {
        var vs = WinFormsSystemInformation.VirtualScreen;
        var min = ScreenPixelsToDips(vs.Left, vs.Top);
        var max = ScreenPixelsToDips(vs.Right, vs.Bottom);

        var minLeft = min.X + 20;
        var minTop = min.Y + 20;
        var maxLeft = Math.Max(minLeft, max.X - width - 20);
        var maxTop = Math.Max(minTop, max.Y - height - 20);

        return new WpfPoint(
            Math.Min(Math.Max(left, minLeft), maxLeft),
            Math.Min(Math.Max(top, minTop), maxTop));
    }

    private static string GetTrayTooltipText()
    {
        var version = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        if (string.IsNullOrWhiteSpace(version))
        {
            version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(version))
        {
            var plusIndex = version.IndexOf('+');
            if (plusIndex >= 0)
            {
                version = version[..plusIndex];
            }

            version = version.Trim();
            if (version.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                version = version[1..].Trim();
            }
        }

        return string.IsNullOrWhiteSpace(version) ? "MvSticky" : "MvSticky Ver " + version;
    }

    private static void ApplyDarkWinFormsMenuStyle(WinFormsContextMenuStrip menu)
    {
        UiText.ApplyToToolStrip(menu);
        menu.BackColor = DrawingColor.FromArgb(32, 33, 36);
        menu.ForeColor = DrawingColor.FromArgb(245, 245, 245);
        menu.Font = new DrawingFont("Yu Gothic UI", 12f, DrawingFontStyle.Regular);
        menu.ShowImageMargin = false;
        menu.Renderer = new DarkToolStripRenderer();
        AttachRoundedWinFormsMenuRegion(menu);

        foreach (System.Windows.Forms.ToolStripItem item in menu.Items)
        {
            StyleDarkToolStripItem(item);
        }
    }

    private static void StyleDarkToolStripItem(System.Windows.Forms.ToolStripItem item)
    {
        item.BackColor = DrawingColor.FromArgb(32, 33, 36);
        item.ForeColor = item.Enabled ? DrawingColor.FromArgb(245, 245, 245) : DrawingColor.FromArgb(154, 160, 166);
        item.Font = new DrawingFont("Yu Gothic UI", 12f, item.Font.Bold ? DrawingFontStyle.Bold : DrawingFontStyle.Regular);
        item.Padding = new System.Windows.Forms.Padding(8, 4, 8, 4);

        if (item is System.Windows.Forms.ToolStripMenuItem menuItem)
        {
            menuItem.DropDown.BackColor = DrawingColor.FromArgb(32, 33, 36);
            menuItem.DropDown.ForeColor = DrawingColor.FromArgb(245, 245, 245);
            menuItem.DropDown.Renderer = new DarkToolStripRenderer();
            AttachRoundedWinFormsMenuRegion(menuItem.DropDown);
            foreach (System.Windows.Forms.ToolStripItem child in menuItem.DropDownItems)
            {
                StyleDarkToolStripItem(child);
            }
        }
    }

    private static void AttachRoundedWinFormsMenuRegion(System.Windows.Forms.ToolStripDropDown menu)
    {
        if (Equals(menu.Tag, "MvStickyRoundedMenuAttached"))
        {
            return;
        }

        menu.Tag = "MvStickyRoundedMenuAttached";
        menu.Opened += (_, _) => ApplyRoundedWinFormsMenuRegion(menu);
        menu.SizeChanged += (_, _) => ApplyRoundedWinFormsMenuRegion(menu);
        menu.Closed += (_, _) =>
        {
            try
            {
                menu.Region?.Dispose();
                menu.Region = null;
            }
            catch
            {
            }
        };
    }

    private static void ApplyRoundedWinFormsMenuRegion(System.Windows.Forms.ToolStripDropDown menu)
    {
        try
        {
            if (menu.Width <= 0 || menu.Height <= 0)
            {
                return;
            }

            using var path = CreateRoundedRectanglePath(new System.Drawing.Rectangle(0, 0, menu.Width, menu.Height), 8);
            var oldRegion = menu.Region;
            menu.Region = new System.Drawing.Region(path);
            oldRegion?.Dispose();
        }
        catch
        {
        }
    }

    private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedRectanglePath(System.Drawing.Rectangle rect, int radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var diameter = Math.Max(1, radius * 2);
        var arc = new System.Drawing.Rectangle(rect.Location, new System.Drawing.Size(diameter, diameter));

        path.AddArc(arc, 180, 90);
        arc.X = rect.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = rect.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = rect.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    private sealed class DarkToolStripRenderer : System.Windows.Forms.ToolStripProfessionalRenderer
    {
        public DarkToolStripRenderer() : base(new DarkColorTable())
        {
        }

        protected override void OnRenderMenuItemBackground(System.Windows.Forms.ToolStripItemRenderEventArgs e)
        {
            var color = e.Item.Enabled && e.Item.Selected
                ? DrawingColor.FromArgb(52, 58, 72)
                : DrawingColor.FromArgb(24, 24, 28);
            using var brush = new DrawingSolidBrush(color);
            e.Graphics.FillRectangle(brush, new System.Drawing.Rectangle(DrawingPoint.Empty, e.Item.Size));
        }

        protected override void OnRenderItemText(System.Windows.Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? DrawingColor.WhiteSmoke : DrawingColor.FromArgb(160, 160, 166);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(System.Windows.Forms.ToolStripItemImageRenderEventArgs e)
        {
            if (e.Item is not System.Windows.Forms.ToolStripMenuItem item || !item.Checked)
            {
                return;
            }

            var rect = e.ImageRectangle;
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                rect = new System.Drawing.Rectangle(4, Math.Max(2, (e.Item.Height - 18) / 2), 18, 18);
            }

            using var background = new DrawingSolidBrush(DrawingColor.FromArgb(54, 82, 138));
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.FillEllipse(background, rect);

            using var pen = new DrawingPen(DrawingColor.White, 2.2f)
            {
                StartCap = System.Drawing.Drawing2D.LineCap.Round,
                EndCap = System.Drawing.Drawing2D.LineCap.Round,
                LineJoin = System.Drawing.Drawing2D.LineJoin.Round
            };
            var x = rect.Left;
            var y = rect.Top;
            e.Graphics.DrawLines(pen, new[]
            {
                new DrawingPoint(x + 4, y + rect.Height / 2),
                new DrawingPoint(x + 8, y + rect.Height - 5),
                new DrawingPoint(x + rect.Width - 4, y + 4)
            });
        }

        protected override void OnRenderSeparator(System.Windows.Forms.ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new DrawingPen(DrawingColor.FromArgb(78, 82, 96));
            var y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, 6, y, e.Item.Width - 6, y);
        }

        protected override void OnRenderToolStripBorder(System.Windows.Forms.ToolStripRenderEventArgs e)
        {
            using var pen = new DrawingPen(DrawingColor.FromArgb(78, 82, 96));
            var rect = new System.Drawing.Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using var path = CreateRoundedRectanglePath(rect, 8);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawPath(pen, path);
        }
    }

    private sealed class DarkColorTable : System.Windows.Forms.ProfessionalColorTable
    {
        public override DrawingColor MenuBorder => DrawingColor.FromArgb(78, 82, 96);
        public override DrawingColor MenuItemBorder => DrawingColor.FromArgb(80, 84, 94);
        public override DrawingColor MenuItemSelected => DrawingColor.FromArgb(60, 70, 88);
        public override DrawingColor MenuItemSelectedGradientBegin => DrawingColor.FromArgb(60, 70, 88);
        public override DrawingColor MenuItemSelectedGradientEnd => DrawingColor.FromArgb(60, 70, 88);
        public override DrawingColor MenuItemPressedGradientBegin => DrawingColor.FromArgb(60, 70, 88);
        public override DrawingColor MenuItemPressedGradientEnd => DrawingColor.FromArgb(60, 70, 88);
        public override DrawingColor ToolStripDropDownBackground => DrawingColor.FromArgb(32, 33, 36);
        public override DrawingColor ImageMarginGradientBegin => DrawingColor.FromArgb(24, 24, 28);
        public override DrawingColor ImageMarginGradientMiddle => DrawingColor.FromArgb(24, 24, 28);
        public override DrawingColor ImageMarginGradientEnd => DrawingColor.FromArgb(24, 24, 28);
    }

    private WinFormsNotifyIcon CreateTrayIcon()
    {
        var menu = new WinFormsContextMenuStrip();
        var versionItem = new System.Windows.Forms.ToolStripMenuItem(GetTrayTooltipText())
        {
            Enabled = false,
            CheckOnClick = false
        };
        menu.Items.Add(versionItem);
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(UiText.T("ドライブ管理", "Drive Manager"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenCloudDriveManager));
        menu.Items.Add(UiText.T("接続管理", "Connection Manager"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenCloudConnectionManager));
        menu.Items.Add(UiText.T("スマホ付箋", "Mobile notes"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenNewMobileNotes));

        var logMenu = new System.Windows.Forms.ToolStripMenuItem(UiText.T("ログ表示", "Logs"));
        logMenu.DropDownItems.Add(UiText.T("転送", "Transfer"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(() => new MvSticky.Windows.StructuredLogWindow("MvSticky 転送ログ", _cloudTransferLog.LogFilePath).Show()));
        logMenu.DropDownItems.Add(UiText.T("動作", "Activity"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(() => new MvSticky.Windows.StructuredLogWindow("MvSticky 動作ログ", _activityLog.LogFilePath).Show()));
        menu.Items.Add(logMenu);

        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(UiText.T("Localフォルダを開く", "Open local folder"), null, (_, _) => Process.Start("explorer.exe", _store.DataDirectory));
        var backupMenu = new System.Windows.Forms.ToolStripMenuItem(UiText.T("バックアップ", "Backup"));
        backupMenu.DropDownItems.Add(UiText.T("今すぐバックアップ", "Back up now"), null,
            (_, _) => WpfApplication.Current.Dispatcher.Invoke(() => _ = RunExternalBackupManuallyAsync()));
        backupMenu.DropDownItems.Add(UiText.T("保存先を設定", "Choose backup folder"), null,
            (_, _) => WpfApplication.Current.Dispatcher.Invoke(() => ConfigureBackupDirectory()));
        menu.Items.Add(backupMenu);
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(UiText.T("付箋検索", "Search notes"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenSearchDialog));
        menu.Items.Add(UiText.T("削除付箋履歴", "Deleted note history"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenDeletedNoteHistory));
        menu.Items.Add(new WinFormsToolStripSeparator());

        var arrangeMenu = new System.Windows.Forms.ToolStripMenuItem(UiText.T("付箋整列", "Arrange notes"));
        arrangeMenu.DropDownItems.Add(UiText.T("全付箋表示", "Show all notes"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(ShowAllNotes));
        arrangeMenu.DropDownItems.Add(UiText.T("全付箋非表示", "Hide all notes"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(HideAllNotes));
        arrangeMenu.DropDownItems.Add(new WinFormsToolStripSeparator());
        arrangeMenu.DropDownItems.Add(UiText.T("並べて整列", "Tile notes"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(ArrangeNotesAcrossMonitors));
        arrangeMenu.DropDownItems.Add(UiText.T("メインモニタに移動", "Move to primary monitor"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(MoveAllNotesToPrimaryMonitor));
        menu.Items.Add(arrangeMenu);

        var positionMenu = new System.Windows.Forms.ToolStripMenuItem(UiText.T("位置設定", "Position presets"));
        positionMenu.DropDownItems.Add(UiText.T("ジオメトリ保存", "Save geometry"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(SaveGeometryPreset));
        var loadGeometryMenu = new System.Windows.Forms.ToolStripMenuItem(UiText.T("ジオメトリ呼出", "Load geometry"));
        loadGeometryMenu.DropDownOpening += (_, _) => PopulateGeometryLoadMenu(loadGeometryMenu);
        positionMenu.DropDownItems.Add(loadGeometryMenu);
        menu.Items.Add(positionMenu);

        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(UiText.T("設定", "Settings"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenSettings));
        menu.Items.Add(UiText.T("MvStickyについて", "About MvSticky"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenAbout));
        var helpMenu = new System.Windows.Forms.ToolStripMenuItem(UiText.T("Help", "Help"));
        helpMenu.DropDownItems.Add(UiText.T("MvStickyでできること", "What MvSticky can do"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(() => OpenHelpDocument(HelpDocumentTopic.Features)));
        helpMenu.DropDownItems.Add(UiText.T("MvStickyの使い方", "How to use MvSticky"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(() => OpenHelpDocument(HelpDocumentTopic.Usage)));
        helpMenu.DropDownItems.Add(new WinFormsToolStripSeparator());
        helpMenu.DropDownItems.Add(UiText.T("Helpファイルを設定", "Install Help files"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(InstallHelpFilesFromFolder));
        menu.Items.Add(helpMenu);
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(UiText.T("終了", "Exit"), null, (_, _) => Exit());

        ApplyDarkWinFormsMenuStyle(menu);

        var icon = new WinFormsNotifyIcon
        {
            Text = GetTrayTooltipText(),
            Icon = LoadTrayIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };
        _traySingleClickTimer = new WinFormsTimer
        {
            Interval = Math.Max(120, WinFormsSystemInformation.DoubleClickTime + 40)
        };
        _traySingleClickTimer.Tick += (_, _) =>
        {
            _saveDebounceTimer.Stop();
            _periodicSaveTimer.Stop();
            _traySingleClickTimer?.Stop();
            WpfApplication.Current.Dispatcher.BeginInvoke(ShowNotePalette);
        };

        icon.MouseClick += (_, e) =>
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Left) return;
            _saveDebounceTimer.Stop();
            _periodicSaveTimer.Stop();
            _traySingleClickTimer?.Stop();
            _traySingleClickTimer?.Start();
        };
        icon.DoubleClick += (_, _) =>
        {
            _saveDebounceTimer.Stop();
            _periodicSaveTimer.Stop();
            _traySingleClickTimer?.Stop();
            WpfApplication.Current.Dispatcher.BeginInvoke(CreateNoteAboveTrayIcon);
        };
        return icon;
    }

    private void ShowDesktopQuickMenu(int screenX, int screenY)
    {
        _desktopQuickMenu?.Close();

        var menu = new WinFormsContextMenuStrip
        {
            AutoClose = true
        };
        _desktopQuickMenu = menu;
        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(_desktopQuickMenu, menu))
            {
                _desktopQuickMenu = null;
            }
        };

        var titleItem = menu.Items.Add(UiText.T("MvSticky デスクトップ操作", "MvSticky Desktop Actions"));
        titleItem.Enabled = false;
        titleItem.Font = new DrawingFont(titleItem.Font, DrawingFontStyle.Bold);
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add(UiText.T("新  規  付  箋", "New note"), null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.Invoke(() =>
            {
                var dip = ScreenPixelsToDips(screenX, screenY);
                CreateNoteAt(dip.X, dip.Y, startInEditMode: false);
            });
        });
        menu.Items.Add(UiText.T("クリックボードから新規付箋", "New note from clipboard"), null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.Invoke(() => CreateQuickClipboardNote(screenX, screenY));
        });
        menu.Items.Add(UiText.T("矩形指定で新規付箋", "New note from selected region"), null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() => CreateWindowCaptureNote(screenX, screenY)));
        });
        menu.Items.Add(UiText.T("ウィンド指定で新規付箋", "New note from selected window"), null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() => CreateSelectedWindowCaptureNote(screenX, screenY)));
        });

        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(UiText.T("付箋を矩形で選択", "Select notes by region"), null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.BeginInvoke(SelectDesktopNotesByRegion);
        });

        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(UiText.T("全付箋非表示", "Hide all notes"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(HideAllNotes));
        menu.Items.Add(UiText.T("全付箋再表示", "Show all notes again"), null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(ShowAllNotes));

        var saverItem = new System.Windows.Forms.ToolStripMenuItem(UiText.T("付 箋 セ ー バ ー", "Sticky Saver"))
        {
            Checked = _settings.StickySaverEnabled,
            CheckState = _settings.StickySaverEnabled
                ? System.Windows.Forms.CheckState.Checked
                : System.Windows.Forms.CheckState.Unchecked,
            CheckOnClick = false
        };
        saverItem.Click += (_, _) => WpfApplication.Current.Dispatcher.Invoke(ToggleStickySaver);
        menu.Items.Add(saverItem);

        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(UiText.T("クイックジオメトリ保存", "Quick geometry save"), null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.Invoke(SaveQuickGeometryTimestamped);
        });
        menu.Items.Add(UiText.T("最新ジオメトリ整列", "Arrange with latest geometry"), null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.Invoke(LoadLatestGeometryPreset);
        });

        ApplyDarkWinFormsMenuStyle(menu);
        // このトリプルクリックメニューでは付箋セーバーのON/OFFを
        // 左側の標準チェック欄で明示する。ShowImageMargin=falseだけでは
        // Checked=trueでもチェック欄ごと隠れるため、CheckMarginを有効化する。
        menu.ShowCheckMargin = true;
        menu.Show(new DrawingPoint(screenX, screenY));
    }

    private void CreateQuickClipboardNote(int screenX, int screenY)
    {
        var dip = ScreenPixelsToDips(screenX, screenY);
        var note = CreateNoteAt(dip.X, dip.Y, startInEditMode: false);
        try
        {
            if (System.Windows.Clipboard.ContainsText())
            {
                note.Text = System.Windows.Clipboard.GetText();
            }
            else if (System.Windows.Clipboard.ContainsImage())
            {
                var image = System.Windows.Clipboard.GetImage();
                if (image is not null)
                {
                    var path = MediaStorageService.SaveClipboardImage(image);
                    note.Blocks.Add(CreateQuickMediaBlock(path, path, fill: true));
                }
            }
            else if (System.Windows.Clipboard.ContainsFileDropList())
            {
                foreach (var path in System.Windows.Clipboard.GetFileDropList().Cast<string>().Where(File.Exists))
                {
                    var stored = MediaStorageService.CopyFileToMediaStore(path);
                    note.Blocks.Add(CreateQuickMediaBlock(stored, path, fill: false));
                }
            }
            note.UpdatedAt = DateTime.Now;
            if (_windows.TryGetValue(note.Id, out var window)) window.RefreshFromModel();
            Save();
        }
        catch { }
    }


    private void CreateWindowCaptureNote(int screenX, int screenY, bool copyToClipboard = false)
    {
        using var selector = new ScreenRegionSelectorForm();
        if (selector.ShowDialog() != System.Windows.Forms.DialogResult.OK || selector.SelectedRegion.Width < 2 || selector.SelectedRegion.Height < 2) return;
        var region = selector.SelectedRegion;
        using var bitmap = new DrawingBitmap(region.Width, region.Height);
        using (var graphics = DrawingGraphics.FromImage(bitmap)) graphics.CopyFromScreen(region.Location, DrawingPoint.Empty, region.Size);
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky", "NoteCaptures");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"Window-{DateTime.Now:yyyyMMdd-HHmmss}.png");
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        if (copyToClipboard)
        {
            TrySetPngFileToClipboard(path);
        }
        var dip = ScreenPixelsToDips(screenX, screenY);
        var note = CreateNoteAt(dip.X, dip.Y, startInEditMode: false);
        note.Blocks.Add(CreateQuickMediaBlock(path, path, fill: true));
        note.UpdatedAt = DateTime.Now;
        if (_windows.TryGetValue(note.Id, out var window)) window.RefreshFromModel();
        Save();
    }

    private void CreateSelectedWindowCaptureNote(int screenX, int screenY, bool copyToClipboard = false)
    {
        using var picker = new WindowPickerForm();
        if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK ||
            picker.SelectedHwnd == IntPtr.Zero ||
            picker.SelectedBounds.Width < 2 || picker.SelectedBounds.Height < 2)
        {
            return;
        }

        // The picker overlay is already closed here, so screen fallback capture does not include it.
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MvSticky",
            "NoteCaptures");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"Window-{DateTime.Now:yyyyMMdd-HHmmss}.png");
        if (!NativeWindowCaptureService.TrySavePng(picker.SelectedHwnd, picker.SelectedBounds, path))
        {
            WpfMessageBox.Show(
                UiText.T("選択したウィンドの画像を取得できませんでした。", "Could not capture the selected window."),
                "MvSticky",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Warning);
            return;
        }

        if (copyToClipboard)
        {
            TrySetPngFileToClipboard(path);
        }

        BrowserWindowUrlResolver.TryGetCurrentUrl(picker.SelectedHwnd, out var linkUrl);

        var dip = ScreenPixelsToDips(screenX, screenY);
        var note = CreateNoteAt(dip.X, dip.Y, startInEditMode: false);
        var block = CreateQuickMediaBlock(path, path, fill: true);
        if (!string.IsNullOrWhiteSpace(linkUrl))
        {
            block.LinkUrl = linkUrl;
        }
        if (!string.IsNullOrWhiteSpace(picker.SelectedTitle))
        {
            block.Title = picker.SelectedTitle;
            if (string.IsNullOrWhiteSpace(note.TitleText))
            {
                note.TitleText = picker.SelectedTitle;
            }
        }
        note.Blocks.Add(block);
        note.UpdatedAt = DateTime.Now;
        if (_windows.TryGetValue(note.Id, out var window))
        {
            window.RefreshFromModel();
        }
        Save();
    }

    private void InstallGlobalCaptureHotKeys()
    {
        try
        {
            _globalHotKeyWindow = new GlobalHotKeyWindow(HandleGlobalHotKey);
            var regionOk = _globalHotKeyWindow.Register(HotKeyRegionCapture, ModWin | ModControl, (uint)System.Windows.Forms.Keys.X);
            var windowOk = _globalHotKeyWindow.Register(HotKeyWindowCapture, ModWin | ModControl, (uint)System.Windows.Forms.Keys.W);
            if (!regionOk || !windowOk)
            {
                _activityLog.Write("Warning", "HotKey", $"グローバルホットキー登録: Win+Ctrl+X={regionOk}, Win+Ctrl+W={windowOk}");
            }
        }
        catch (Exception ex)
        {
            _activityLog.Write("Warning", "HotKey", "グローバルホットキー登録失敗: " + ex.Message);
            _globalHotKeyWindow?.Dispose();
            _globalHotKeyWindow = null;
        }
    }

    private void HandleGlobalHotKey(int id)
    {
        if (_isExiting) return;
        var cursor = System.Windows.Forms.Cursor.Position;
        WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (id == HotKeyRegionCapture)
            {
                CreateWindowCaptureNote(cursor.X, cursor.Y, copyToClipboard: true);
            }
            else if (id == HotKeyWindowCapture)
            {
                CreateSelectedWindowCaptureNote(cursor.X, cursor.Y, copyToClipboard: true);
            }
        }));
    }

    private const int ClipboardBitmapMaxLongEdge = 1920;

    private static bool TrySetPngFileToClipboard(string path)
    {
        try
        {
            var pngBytes = File.ReadAllBytes(path);
            var original = NoteWindowCaptureService.TryCreateBitmapSource(pngBytes);
            if (original is null) return false;

            // Clipboard.SetImage publishes a full-size DIB/bitmap. A 4K capture can therefore
            // expand to tens of MB and makes Win+V clipboard-history thumbnail generation very
            // expensive. Keep the note's PNG at original resolution, publish the original PNG as
            // compressed clipboard data, and bound only the compatibility bitmap used by apps
            // that paste DataFormats.Bitmap.
            var clipboardBitmap = CreateClipboardBitmap(original, ClipboardBitmapMaxLongEdge);
            var data = new System.Windows.DataObject();
            data.SetData(System.Windows.DataFormats.Bitmap, clipboardBitmap);

            var pngStream = new MemoryStream(pngBytes, writable: false);
            data.SetData("PNG", pngStream);
            System.Windows.Clipboard.SetDataObject(data, copy: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static System.Windows.Media.Imaging.BitmapSource CreateClipboardBitmap(
        System.Windows.Media.Imaging.BitmapSource source,
        int maxLongEdge)
    {
        var width = Math.Max(1, source.PixelWidth);
        var height = Math.Max(1, source.PixelHeight);
        var longEdge = Math.Max(width, height);
        if (longEdge <= maxLongEdge)
        {
            if (source.CanFreeze && !source.IsFrozen) source.Freeze();
            return source;
        }

        var scale = maxLongEdge / (double)longEdge;
        var transformed = new System.Windows.Media.Imaging.TransformedBitmap(
            source,
            new System.Windows.Media.ScaleTransform(scale, scale));
        transformed.Freeze();
        return transformed;
    }

    private void SelectDesktopNotesByRegion()
    {
        // A region selection is a brand-new desktop selection.  Clear both the controller
        // selection set and each window's pending click/drag gesture *before* the overlay is
        // shown.  Leaving those states alive until MouseUp made the second and later region
        // selections inherit the previous selection and could also swallow the next arrange
        // command.
        ResetDesktopSelectionForNewRegion();

        using var selector = new ScreenRegionSelectorForm();
        if (selector.ShowDialog() != System.Windows.Forms.DialogResult.OK ||
            selector.SelectedRegion.Width < 2 || selector.SelectedRegion.Height < 2)
        {
            return;
        }

        var selectionRegion = selector.SelectedRegion;
        var selectedIds = new List<Guid>();

        foreach (var pair in _windows)
        {
            var window = pair.Value;
            if (!window.IsVisible || window.WindowState == System.Windows.WindowState.Minimized)
            {
                continue;
            }

            var hwnd = new WpfWindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var rect))
            {
                continue;
            }

            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            if (width <= 0 || height <= 0)
            {
                continue;
            }

            // Treat a note as being inside the rubber-band selection when its centre is
            // inside the selected rectangle.  This avoids accidentally carrying a nearby
            // large note into the new selection just because one edge overlaps the region.
            var centerX = rect.Left + width / 2;
            var centerY = rect.Top + height / 2;
            if (!selectionRegion.Contains(centerX, centerY))
            {
                continue;
            }

            selectedIds.Add(pair.Key);
        }

        foreach (var id in selectedIds)
        {
            _desktopSelectedNoteIds.Add(id);
        }
        _desktopPrimarySelectedNoteId = selectedIds.Count > 0 ? selectedIds[^1] : null;
        UpdateDesktopSelectionVisuals();
    }

    private void ResetDesktopSelectionForNewRegion()
    {
        _desktopSelectedNoteIds.Clear();
        _desktopPrimarySelectedNoteId = null;
        _desktopGroupDragLeaderId = null;
        _desktopGroupDragStartPositions.Clear();
        _applyingDesktopGroupDrag = false;

        foreach (var window in _windows.Values)
        {
            window.ResetDesktopSelectionInteractionState(clearSelectionVisual: true);
        }
    }

    private static NoteBlock CreateQuickMediaBlock(string path, string original, bool fill)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var type = ext switch
        {
            ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp" => NoteBlockType.Image,
            ".mp3" or ".wav" or ".flac" or ".m4a" or ".aac" or ".ogg" => NoteBlockType.Audio,
            ".mp4" or ".mkv" or ".mov" or ".avi" or ".webm" or ".wmv" => NoteBlockType.Video,
            _ => NoteBlockType.File
        };
        return new NoteBlock { Type = type, Source = path, OriginalSource = original, Title = Path.GetFileName(path), MediaFillNote = fill };
    }

    private void ShowNotePalette()
    {
        var previousCursor = System.Windows.Input.Mouse.OverrideCursor;
        System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        try
        {
                _notePaletteWindow?.Close();
                _noteMiniPreviewWindow?.Close();

                // The palette is Topmost, so capture every visible note before showing it. This also
                // keeps palette redraw/hover/resize operations independent from capture work.
                WpfApplication.Current.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
                var liveNotes = GetVisiblePaletteNotes();
                var noteCaptures = CaptureVisibleNoteWindows();

                var window = new NotePaletteWindow(
                    liveNotes,
                    noteCaptures,
                    HighlightNoteFromPalette,
                    ActivateNoteFromPalette,
                    FlashNoteFromPalette,
                    DeleteNoteFromPalette,
                    ToggleThumbnailDisplayFromPalette,
                    UpdateNoteLayoutFromPalette,
                    CommitNoteLayoutChangesFromPalette,
                    BringNotesToFrontFromPalette,
                    SendNotesToBackFromPalette,
                    ToggleNotesVisibilityFromPalette,
                    ExecuteDesktopSelectedNotesCommand,
                    _cloudTransferService,
                    () => _notes.Select(n => n.Id).ToHashSet(),
                    ImportMobileNoteAtAsync,
                    OpenCloudDriveManager,
                    AssignNoteToMobileDeviceAsync,
                    GetVisiblePaletteNotes,
                    CaptureVisibleNoteWindows);

                PlaceWindowAboveTray(window);
                window.Closed += (_, _) =>
                {
                    if (ReferenceEquals(_notePaletteWindow, window))
                    {
                        _notePaletteWindow = null;
                    }

                    HighlightNoteFromPalette(null);
                    _noteMiniPreviewWindow?.Close();
                    _noteMiniPreviewWindow = null;
                };

                _notePaletteWindow = window;
                window.Show();

        }
        finally
        {
            System.Windows.Input.Mouse.OverrideCursor = previousCursor;
        }
    }
    private IReadOnlyList<StickyNote> GetVisiblePaletteNotes()
    {
        var candidates = new List<(StickyNote Note, StickyNoteWindow Window, WpfRect Rect, int ZOrder)>();
        foreach (var note in _notes)
        {
            if (!_windows.TryGetValue(note.Id, out var window)
                || !window.IsLoaded
                || !window.IsVisible
                || window.WindowState == System.Windows.WindowState.Minimized)
            {
                continue;
            }

            try
            {
                // Keep the palette tied to the real desktop window without modifying UpdatedAt.
                window.SyncPaletteVisualStateToModel();
                var width = Math.Max(1.0, window.ActualWidth > 1 ? window.ActualWidth : window.Width);
                var height = Math.Max(1.0, window.ActualHeight > 1 ? window.ActualHeight : window.Height);
                var rect = new WpfRect(window.Left, window.Top, width, height);
                var hwnd = new WpfWindowInteropHelper(window).Handle;
                candidates.Add((note, window, rect, GetWindowZOrder(hwnd)));
            }
            catch
            {
                continue;
            }
        }

        // The desktop can contain stale/stacked note windows at almost the same physical location.
        // On the real desktop only the frontmost one is visible, so the palette must not expose
        // every covered window as a separate marker.  Process front-to-back and suppress windows
        // whose visible rectangle is almost completely covered by an already accepted note.
        var visible = new List<StickyNote>();
        var visibleRects = new List<WpfRect>();
        foreach (var candidate in candidates
                     .OrderBy(x => x.ZOrder)
                     .ThenByDescending(x => x.Note.UpdatedAt))
        {
            if (visibleRects.Any(front => IsEffectivelySameVisiblePlacement(front, candidate.Rect)))
            {
                continue;
            }

            visible.Add(candidate.Note);
            visibleRects.Add(candidate.Rect);
        }

        return visible;
    }

    private static int GetWindowZOrder(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return int.MaxValue;
        var order = 0;
        var current = hwnd;
        // GW_HWNDPREV walks toward the top of the z-order.  Fewer predecessors = more visible.
        while (order < 4096)
        {
            current = GetWindow(current, GwHwndPrev);
            if (current == IntPtr.Zero) break;
            order++;
        }
        return order;
    }

    private static bool IsEffectivelySameVisiblePlacement(WpfRect front, WpfRect candidate)
    {
        var intersection = WpfRect.Intersect(front, candidate);
        if (intersection.IsEmpty || intersection.Width <= 0 || intersection.Height <= 0) return false;

        var candidateArea = Math.Max(1.0, candidate.Width * candidate.Height);
        var frontArea = Math.Max(1.0, front.Width * front.Height);
        var smallerArea = Math.Min(candidateArea, frontArea);
        var overlap = (intersection.Width * intersection.Height) / smallerArea;

        var frontCenter = new WpfPoint(front.Left + front.Width / 2.0, front.Top + front.Height / 2.0);
        var candidateCenter = new WpfPoint(candidate.Left + candidate.Width / 2.0, candidate.Top + candidate.Height / 2.0);
        var centerDistance = Math.Sqrt(
            Math.Pow(frontCenter.X - candidateCenter.X, 2) +
            Math.Pow(frontCenter.Y - candidateCenter.Y, 2));

        // Exact/near-exact duplicates, including a stale 128x128 thumbnail hidden under
        // a normal note, should be represented once.  Deliberately offset overlapping notes stay.
        return overlap >= 0.92 && centerDistance <= 24.0;
    }

    private IReadOnlyDictionary<Guid, System.Windows.Media.Imaging.BitmapSource> CaptureVisibleNoteWindows()
    {
        var captures = new Dictionary<Guid, System.Windows.Media.Imaging.BitmapSource>();

        foreach (var note in _notes)
        {
            if (!_windows.TryGetValue(note.Id, out var noteWindow)
                || !noteWindow.IsLoaded
                || !noteWindow.IsVisible
                || noteWindow.WindowState == System.Windows.WindowState.Minimized)
            {
                continue;
            }

            try
            {
                // Thumbnail windows are physically 128x128, but StickyNoteWindow keeps the full
                // pre-thumbnail content snapshot for hover preview. Use that same snapshot in the
                // palette so its marker and click preview show the note contents, not a recapture
                // of the already-shrunk desktop window.
                var thumbnailContent = noteWindow.GetPaletteThumbnailContentSnapshot();
                if (thumbnailContent is not null)
                {
                    captures[note.Id] = thumbnailContent;
                    continue;
                }

                // WebView2/video surfaces are best represented by the composed screen image.
                // Plain WPF notes prefer PrintWindow so unrelated overlapping windows are avoided.
                var hasHostedOrAcceleratedContent = note.Blocks.Any(block =>
                    block.Type is NoteBlockType.Url or NoteBlockType.Video);
                var mode = hasHostedOrAcceleratedContent
                    ? NoteWindowCaptureMode.ScreenThenPrintWindow
                    : NoteWindowCaptureMode.PrintWindowThenScreen;

                var png = NoteWindowCaptureService.TryCapturePng(noteWindow, 160, 640, mode);
                var bitmap = NoteWindowCaptureService.TryCreateBitmapSource(png);
                if (bitmap is not null)
                {
                    captures[note.Id] = bitmap;
                }
            }
            catch
            {
                // One inaccessible/closing note falls back to the palette's solid marker.
            }
        }

        return captures;
    }


private void ToggleThumbnailDisplayFromPalette(Guid noteId)
{
    if (!_windows.TryGetValue(noteId, out var window)
        || !window.IsLoaded
        || !window.IsVisible)
    {
        return;
    }

    window.ToggleThumbnailDisplayFromPalette();
    RequestSave();
    window.Dispatcher.BeginInvoke(new Action(() => _notePaletteWindow?.RefreshFromLiveNotes()), System.Windows.Threading.DispatcherPriority.Background);
}

    private void HighlightNoteFromPalette(Guid? noteId)
    {
        if (_paletteHoveredNoteId == noteId)
        {
            return;
        }

        var previous = _paletteHoveredNoteId;
        _paletteHoveredNoteId = noteId;

        // 対象が変わったときだけ前後2枚を更新し、MouseMoveごとの全付箋再描画を避ける。
        if (previous is not null && _windows.TryGetValue(previous.Value, out var previousWindow))
        {
            previousWindow.SetPaletteHoverHighlight(false);
        }

        if (noteId is not null && _windows.TryGetValue(noteId.Value, out var currentWindow))
        {
            currentWindow.SetPaletteHoverHighlight(true);
        }
    }

    private void ActivateNoteFromPalette(Guid noteId)
    {
        BringNoteToFront(noteId);
        HighlightNoteFromPalette(null);
    }

    private void FlashNoteFromPalette(Guid noteId)
    {
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null)
        {
            return;
        }

        ShowNote(note);
        if (_windows.TryGetValue(noteId, out var window))
        {
            window.FlashPaletteHighlight(3);
        }
    }

    private void UpdateNoteLayoutFromPalette(Guid noteId, double left, double top, double width, double height, bool applyToWindow)
    {
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null)
        {
            return;
        }

        note.Left = left;
        note.Top = top;
        note.Width = width;
        note.Height = height;
        CaptureNoteHome(note);

        if (!applyToWindow)
        {
            return;
        }

        if (_windows.TryGetValue(noteId, out var window))
        {
            window.ApplyArrangedNormalBounds(left, top, width, height);
        }
    }

    private void CommitNoteLayoutChangesFromPalette()
    {
        Save();
    }

    private void BringNotesToFrontFromPalette(IReadOnlyCollection<Guid> noteIds)
    {
        foreach (var noteId in noteIds)
        {
            BringNoteToFront(noteId);
        }
    }

    private void SendNotesToBackFromPalette(IReadOnlyCollection<Guid> noteIds)
    {
        foreach (var noteId in noteIds)
        {
            var note = _notes.FirstOrDefault(n => n.Id == noteId);
            if (note is null)
            {
                continue;
            }

            ShowNote(note);
            if (_windows.TryGetValue(noteId, out var window))
            {
                window.Topmost = false;
                note.Topmost = false;
                window.PlaceBehindNormalWindows();
            }
        }

        Save();
    }

    private void ToggleNotesVisibilityFromPalette(IReadOnlyCollection<Guid> noteIds)
    {
        if (noteIds.Count == 0)
        {
            return;
        }

        var shouldShow = noteIds.Any(id => !_windows.TryGetValue(id, out var window) || !window.IsVisible);
        foreach (var noteId in noteIds)
        {
            var note = _notes.FirstOrDefault(n => n.Id == noteId);
            if (note is null)
            {
                continue;
            }

            if (shouldShow)
            {
                ShowNote(note);
                if (_windows.TryGetValue(noteId, out var showWindow))
                {
                    showWindow.Show();
                }
            }
            else if (_windows.TryGetValue(noteId, out var hideWindow))
            {
                hideWindow.Hide();
            }
        }
    }

    private void ShowNoteMiniPreview(StickyNote note)
    {
        if (_noteMiniPreviewWindow is null)
        {
            _noteMiniPreviewWindow = new NoteMiniPreviewWindow
            {
                ShowActivated = false
            };
            _noteMiniPreviewWindow.NoteClicked += id => FlashNoteFromPalette(id);
        }

        _noteMiniPreviewWindow.SetNote(note);
        PlaceWindowAboveTray(_noteMiniPreviewWindow);
        if (!_noteMiniPreviewWindow.IsVisible)
        {
            _noteMiniPreviewWindow.Show();
        }
    }

    private void OpenSearchDialog()
    {
        var window = new NoteSearchWindow(_notes.ToList(), BringNoteToFront, HighlightNoteFromPalette, FlashNoteFromPalette)
        {
            WindowStartupLocation = System.Windows.WindowStartupLocation.Manual
        };

        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        var pos = ClampToVirtualDesktop(dip.X + 16, dip.Y + 16, window.Width, window.Height);
        window.Left = pos.X;
        window.Top = pos.Y;

        var owner = WpfApplication.Current.Windows.OfType<WpfWindow>()
            .FirstOrDefault(w => w.IsVisible && w is not NoteSearchWindow);
        if (owner is not null)
        {
            window.Owner = owner;
        }

        window.ShowDialog();
    }

    private void OpenDeletedNoteHistory()
    {
        var window = new DeletedNoteHistoryWindow(
            _deletedNoteStore.Load(),
            RestoreDeletedNote,
            id => _deletedNoteStore.Remove(id))
        {
            WindowStartupLocation = System.Windows.WindowStartupLocation.Manual
        };

        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        var pos = ClampToVirtualDesktop(dip.X + 16, dip.Y + 16, window.Width, window.Height);
        window.Left = pos.X;
        window.Top = pos.Y;

        var owner = WpfApplication.Current.Windows.OfType<WpfWindow>()
            .FirstOrDefault(w => w.IsVisible && w is not DeletedNoteHistoryWindow);
        if (owner is not null)
        {
            window.Owner = owner;
        }

        window.ShowDialog();
    }

    private bool RestoreDeletedNote(Guid deletedEntryId)
    {
        var note = _deletedNoteStore.Restore(deletedEntryId);
        if (note is null)
        {
            return false;
        }

        if (_notes.Any(x => x.Id == note.Id))
        {
            note.Id = Guid.NewGuid();
        }

        note.Left += 28;
        note.Top += 28;
        note.UpdatedAt = DateTime.Now;
        note.IsEditMode = false;
        ApplyMissingDefaults(note);
        _notes.Add(note);
        ShowNote(note);
        Save();
        _notePaletteWindow?.RefreshFromLiveNotes();
        return true;
    }

    private void BringNoteToFront(Guid noteId)
    {
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null)
        {
            return;
        }

        ShowNote(note);
        if (!_windows.TryGetValue(note.Id, out var window))
        {
            return;
        }

        window.Show();
        window.WindowState = System.Windows.WindowState.Normal;
        window.Topmost = true;
        window.Activate();
        window.Focus();
        window.Topmost = note.Topmost;
    }

    private void OnGlobalPreProcessInput(object? sender, System.Windows.Input.PreProcessInputEventArgs e)
    {
        // Sticky Saver now tracks idle time per note. Individual StickyNoteWindow
        // instances report their own interactions through UserInteracted.
    }

    private void ToggleStickySaver()
    {
        _settings.StickySaverEnabled = !_settings.StickySaverEnabled;
        _settingsStore.Save(_settings);

        if (!_settings.StickySaverEnabled)
        {
            _stickySaverIdleTimer.Stop();
            _stickySaverFadeTimer.Stop();
            RestoreStickySaverVisibility(resetIdleTimer: false);
            return;
        }

        ResetAllStickySaverStates(restoreVisibility: true);
        if (!_stickySaverIdleTimer.IsEnabled) _stickySaverIdleTimer.Start();
    }

    private StickySaverNoteState GetStickySaverState(Guid noteId)
    {
        if (!_stickySaverStates.TryGetValue(noteId, out var state))
        {
            state = new StickySaverNoteState();
            _stickySaverStates[noteId] = state;
        }

        return state;
    }

    private void HandleStickyNoteInteraction(Guid noteId)
    {
        if (!_settings.StickySaverEnabled)
        {
            return;
        }

        if (_notes.FirstOrDefault(x => x.Id == noteId)?.StickySaverDisabled == true)
        {
            if (_windows.TryGetValue(noteId, out var excludedWindow))
            {
                try { excludedWindow.SetStickySaverVisualLevel(1.0); } catch { }
            }
            return;
        }

        var state = GetStickySaverState(noteId);
        state.LastActivityAt = DateTime.Now;
        state.Opacity = 1.0;
        state.Fading = false;
        state.Dimmed = false;

        if (_windows.TryGetValue(noteId, out var window))
        {
            try { window.SetStickySaverVisualLevel(1.0); } catch { }
        }
    }

    private void CheckStickySaverIdle()
    {
        if (!_settings.StickySaverEnabled)
        {
            return;
        }

        var idle = TimeSpan.FromMinutes(Math.Clamp(_settings.StickySaverIdleMinutes, 1, 1440));
        var now = DateTime.Now;
        var anyFading = false;

        foreach (var pair in _windows.ToArray())
        {
            var note = _notes.FirstOrDefault(x => x.Id == pair.Key);
            var state = GetStickySaverState(pair.Key);
            if (note?.StickySaverDisabled == true)
            {
                state.Opacity = 1.0;
                state.Fading = false;
                state.Dimmed = false;
                state.LastActivityAt = now;
                try { pair.Value.SetStickySaverVisualLevel(1.0); } catch { }
                continue;
            }

            if (!state.Fading && !state.Dimmed && now - state.LastActivityAt >= idle)
            {
                state.Fading = true;
                state.Opacity = 1.0;
            }

            anyFading |= state.Fading;
        }

        if (anyFading && !_stickySaverFadeTimer.IsEnabled)
        {
            _stickySaverFadeTimer.Start();
        }
    }

    private void AdvanceStickySaverFade()
    {
        if (!_settings.StickySaverEnabled)
        {
            _stickySaverFadeTimer.Stop();
            return;
        }

        var anyFading = false;
        foreach (var pair in _windows.ToArray())
        {
            var note = _notes.FirstOrDefault(x => x.Id == pair.Key);
            var state = GetStickySaverState(pair.Key);
            if (note?.StickySaverDisabled == true)
            {
                state.Opacity = 1.0;
                state.Fading = false;
                state.Dimmed = false;
                try { pair.Value.SetStickySaverVisualLevel(1.0); } catch { }
                continue;
            }

            if (!state.Fading)
            {
                continue;
            }

            var targetOpacity = Math.Clamp(_settings.StickySaverOpacityPercent, 10, 90) / 100.0;
            state.Opacity = Math.Max(targetOpacity, Math.Round(state.Opacity - 0.1, 1));
            try { pair.Value.SetStickySaverVisualLevel(state.Opacity); } catch { }

            if (state.Opacity <= targetOpacity + 0.001)
            {
                state.Opacity = targetOpacity;
                state.Fading = false;
                state.Dimmed = true;
            }
            else
            {
                anyFading = true;
            }
        }

        if (!anyFading)
        {
            _stickySaverFadeTimer.Stop();
        }
    }

    private void ResetAllStickySaverStates(bool restoreVisibility)
    {
        var now = DateTime.Now;
        foreach (var pair in _windows.ToArray())
        {
            var state = GetStickySaverState(pair.Key);
            state.LastActivityAt = now;
            state.Opacity = 1.0;
            state.Fading = false;
            state.Dimmed = false;
            if (restoreVisibility)
            {
                try { pair.Value.SetStickySaverVisualLevel(1.0); } catch { }
            }
        }

        _stickySaverFadeTimer.Stop();
    }

    private void RestoreStickySaverVisibility(bool resetIdleTimer)
    {
        var now = DateTime.Now;
        foreach (var pair in _windows.ToArray())
        {
            var state = GetStickySaverState(pair.Key);
            if (resetIdleTimer)
            {
                state.LastActivityAt = now;
            }
            state.Opacity = 1.0;
            state.Fading = false;
            state.Dimmed = false;
            try { pair.Value.SetStickySaverVisualLevel(1.0); } catch { }
        }

        _stickySaverFadeTimer.Stop();
    }

    private void HideAllNotes()
    {
        foreach (var window in _windows.Values.ToArray())
        {
            try { window.Hide(); } catch { }
        }
    }

    private void ArrangeNotesAcrossMonitors()
    {
        foreach (var window in _windows.Values)
        {
            window.FlushToModel();
        }

        var screens = WinFormsScreen.AllScreens.ToArray();
        if (screens.Length == 0 || _notes.Count == 0)
        {
            return;
        }

        // Keep every note on the monitor where its center currently exists.
        // Arrangement is calculated independently for each monitor and never
        // redistributes notes to another display.
        var notesByScreen = screens.ToDictionary(screen => screen.DeviceName, _ => new List<StickyNote>());
        foreach (var note in _notes)
        {
            var centerX = note.Left + Math.Max(1, note.Width) / 2.0;
            var centerY = note.Top + Math.Max(1, note.Height) / 2.0;
            var target = screens.FirstOrDefault(screen =>
            {
                var topLeft = ScreenPixelsToDips(screen.Bounds.Left, screen.Bounds.Top);
                var bottomRight = ScreenPixelsToDips(screen.Bounds.Right, screen.Bounds.Bottom);
                return centerX >= topLeft.X && centerX < bottomRight.X && centerY >= topLeft.Y && centerY < bottomRight.Y;
            }) ?? WinFormsScreen.PrimaryScreen ?? screens[0];

            notesByScreen[target.DeviceName].Add(note);
        }

        foreach (var screen in screens)
        {
            var notes = notesByScreen[screen.DeviceName];
            if (notes.Count == 0)
            {
                continue;
            }

            var work = screen.WorkingArea;
            var topLeft = ScreenPixelsToDips(work.Left, work.Top);
            var bottomRight = ScreenPixelsToDips(work.Right, work.Bottom);
            var width = Math.Max(320, bottomRight.X - topLeft.X);
            var height = Math.Max(240, bottomRight.Y - topLeft.Y);
            var columns = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(notes.Count * width / height)));
            var rows = Math.Max(1, (int)Math.Ceiling(notes.Count / (double)columns));
            var cellWidth = width / columns;
            var cellHeight = height / rows;

            for (var index = 0; index < notes.Count; index++)
            {
                var note = notes[index];
                var column = index % columns;
                var row = index / columns;
                note.Width = Math.Max(180, cellWidth - 14);
                note.Height = Math.Max(120, cellHeight - 14);
                note.Left = topLeft.X + column * cellWidth + 7;
                note.Top = topLeft.Y + row * cellHeight + 7;
                CaptureNoteHome(note);
                ShowNote(note);
                if (_windows.TryGetValue(note.Id, out var window))
                {
                    window.Left = note.Left;
                    window.Top = note.Top;
                    window.Width = note.Width;
                    window.Height = note.Height;
                    window.Show();
                }
            }
        }

        Save();
    }

    private string GeometryDirectory => Path.Combine(_store.DataDirectory, "GeometryPresets");

    private string QuickGeometryFile => Path.Combine(GeometryDirectory, "_quick.json");

    private void SaveQuickGeometry()
    {
        foreach (var window in _windows.Values)
        {
            window.FlushToModel();
        }

        Directory.CreateDirectory(GeometryDirectory);
        var snapshot = new GeometrySnapshot
        {
            SavedAt = DateTime.Now,
            Name = "Quick",
            Notes = _notes.Select(n => new GeometryNote
            {
                Id = n.Id,
                Left = n.Left,
                Top = n.Top,
                Width = n.Width,
                Height = n.Height,
                IsVisible = _windows.TryGetValue(n.Id, out var window) && window.IsVisible
            }).ToList()
        };
        File.WriteAllText(QuickGeometryFile, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
    }

    private void SaveQuickGeometryTimestamped()
    {
        foreach (var window in _windows.Values)
        {
            window.FlushToModel();
        }

        Directory.CreateDirectory(GeometryDirectory);
        var savedAt = DateTime.Now;
        var name = savedAt.ToString("yyyy-MM-dd_HH-mm-ss");
        var snapshot = new GeometrySnapshot
        {
            SavedAt = savedAt,
            Name = name,
            Notes = _notes.Select(n => new GeometryNote
            {
                Id = n.Id,
                Left = n.Left,
                Top = n.Top,
                Width = n.Width,
                Height = n.Height,
                IsVisible = _windows.TryGetValue(n.Id, out var window) && window.IsVisible
            }).ToList()
        };
        File.WriteAllText(Path.Combine(GeometryDirectory, name + ".json"), JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
        _activityLog.Write("Info", "Geometry", $"クイックジオメトリ保存: {name}");
    }

    private void LoadQuickGeometry()
    {
        if (!File.Exists(QuickGeometryFile))
        {
            WpfMessageBox.Show(
                UiText.T("クイック保存された位置がありません。", "No quick-saved geometry is available."),
                "MvSticky",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            return;
        }

        LoadGeometryPreset(QuickGeometryFile);
    }


    private void LoadLatestGeometryPreset()
    {
        try
        {
            if (!Directory.Exists(GeometryDirectory))
            {
                ShowNoSavedGeometryMessage();
                return;
            }

            var latest = Directory.GetFiles(GeometryDirectory, "*.json")
                .Where(file => !string.Equals(Path.GetFileName(file), Path.GetFileName(QuickGeometryFile), StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();

            if (latest is null)
            {
                ShowNoSavedGeometryMessage();
                return;
            }

            LoadGeometryPreset(latest);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(
                UiText.T($"最新のジオメトリを呼び出せませんでした。\n{ex.Message}", $"Could not load the latest geometry.\n{ex.Message}"),
                "MvSticky",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Warning);
        }
    }

    private static void ShowNoSavedGeometryMessage()
    {
        WpfMessageBox.Show(
            UiText.T("保存されたジオメトリがありません。", "No saved geometry is available."),
            "MvSticky",
            WpfMessageBoxButton.OK,
            WpfMessageBoxImage.Information);
    }

    private void SaveGeometryPreset()
    {
        foreach (var window in _windows.Values) window.FlushToModel();
        var defaultName = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        var name = PromptForGeometryName(defaultName);
        if (name is null) return;
        var safeName = string.Concat(name.Trim().Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
        if (string.IsNullOrWhiteSpace(safeName)) safeName = defaultName;
        Directory.CreateDirectory(GeometryDirectory);
        var snapshot = new GeometrySnapshot
        {
            SavedAt = DateTime.Now,
            Name = safeName,
            Notes = _notes.Select(n => new GeometryNote { Id = n.Id, Left = n.Left, Top = n.Top, Width = n.Width, Height = n.Height, IsVisible = _windows.TryGetValue(n.Id, out var w) && w.IsVisible }).ToList()
        };
        File.WriteAllText(Path.Combine(GeometryDirectory, safeName + ".json"), JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string? PromptForGeometryName(string defaultName)
    {
        using var form = new System.Windows.Forms.Form { Text = UiText.T("ジオメトリ保存", "Save geometry"), Width = 420, Height = 150, StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen, FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = DrawingColor.FromArgb(28,28,32), ForeColor = DrawingColor.White };
        var label = new System.Windows.Forms.Label { Text = UiText.T("保存名（日付時刻を変更できます）", "Preset name"), Left = 14, Top = 14, Width = 360 };
        var box = new System.Windows.Forms.TextBox { Text = defaultName, Left = 14, Top = 40, Width = 370 };
        var ok = new System.Windows.Forms.Button { Text = "OK", Left = 224, Top = 72, Width = 76, DialogResult = System.Windows.Forms.DialogResult.OK };
        var cancel = new System.Windows.Forms.Button { Text = UiText.T("キャンセル", "Cancel"), Left = 308, Top = 72, Width = 76, DialogResult = System.Windows.Forms.DialogResult.Cancel };
        form.Controls.AddRange(new System.Windows.Forms.Control[] { label, box, ok, cancel }); form.AcceptButton = ok; form.CancelButton = cancel;
        return form.ShowDialog() == System.Windows.Forms.DialogResult.OK ? box.Text : null;
    }

    private void PopulateGeometryLoadMenu(System.Windows.Forms.ToolStripMenuItem menu)
    {
        menu.DropDownItems.Clear();
        if (!Directory.Exists(GeometryDirectory)) { var empty = menu.DropDownItems.Add(UiText.T("保存データなし", "No saved geometry")); empty.Enabled = false; return; }
        var files = Directory.GetFiles(GeometryDirectory, "*.json").OrderByDescending(File.GetLastWriteTime).ToArray();
        if (files.Length == 0) { var empty = menu.DropDownItems.Add(UiText.T("保存データなし", "No saved geometry")); empty.Enabled = false; return; }
        foreach (var file in files)
        {
            var label = Path.GetFileNameWithoutExtension(file);
            menu.DropDownItems.Add(label, null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(() => LoadGeometryPreset(file)));
        }
    }

    private void LoadGeometryPreset(string file)
    {
        try
        {
            var snapshot = JsonSerializer.Deserialize<GeometrySnapshot>(File.ReadAllText(file));
            if (snapshot is null) return;
            foreach (var saved in snapshot.Notes)
            {
                var note = _notes.FirstOrDefault(n => n.Id == saved.Id); if (note is null) continue;
                note.Left = saved.Left; note.Top = saved.Top; note.Width = saved.Width; note.Height = saved.Height;
                CaptureNoteHome(note);
                if (saved.IsVisible) ShowNote(note); else if (_windows.TryGetValue(note.Id, out var hidden)) hidden.Hide();
                if (_windows.TryGetValue(note.Id, out var window)) { window.Left = note.Left; window.Top = note.Top; window.Width = note.Width; window.Height = note.Height; }
            }
            Save();
        }
        catch (Exception ex) { WpfMessageBox.Show(UiText.T($"ジオメトリを呼び出せませんでした。\n{ex.Message}", $"Could not load geometry.\n{ex.Message}"), "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Warning); }
    }

    private sealed class GeometrySnapshot { public string Name { get; set; } = string.Empty; public DateTime SavedAt { get; set; } public List<GeometryNote> Notes { get; set; } = new(); }
    private sealed class GeometryNote { public Guid Id { get; set; } public double Left { get; set; } public double Top { get; set; } public double Width { get; set; } public double Height { get; set; } public bool IsVisible { get; set; } }

    private void MoveAllNotesToPrimaryMonitor()
    {
        var screen = WinFormsScreen.PrimaryScreen;
        if (screen is null)
        {
            return;
        }

        var work = screen.WorkingArea;
        var topLeft = ScreenPixelsToDips(work.Left, work.Top);
        var bottomRight = ScreenPixelsToDips(work.Right, work.Bottom);
        var availableWidth = Math.Max(320, bottomRight.X - topLeft.X);
        var availableHeight = Math.Max(240, bottomRight.Y - topLeft.Y);

        var x = topLeft.X + 40;
        var y = topLeft.Y + 40;
        var step = 28;

        foreach (var note in _notes)
        {
            var width = Math.Max(180, note.Width);
            var height = Math.Max(120, note.Height);

            if (x + width > topLeft.X + availableWidth - 20)
            {
                x = topLeft.X + 40;
            }

            if (y + height > topLeft.Y + availableHeight - 20)
            {
                y = topLeft.Y + 40;
            }

            note.Left = x;
            note.Top = y;
            CaptureNoteHome(note);

            ShowNote(note);

            if (_windows.TryGetValue(note.Id, out var window))
            {
                window.Left = x;
                window.Top = y;
                window.Show();
                window.PlaceBehindNormalWindows();
            }

            x += step;
            y += step;
        }

        Save();
    }


    private static void OpenHelpDocument(HelpDocumentTopic topic)
    {
        try
        {
            HelpDocumentService.Open(topic);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(UiText.T("ヘルプを開けませんでした。\n", "Failed to open Help.\n") + ex.Message, "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
        }
    }

    private static void InstallHelpFilesFromFolder()
    {
        using var dialog = new WinFormsFolderBrowserDialog
        {
            Description = UiText.T(
                "MvStickyのHelpファイルが入っているフォルダを選択してください。\n選択フォルダの内容をプログラムフォルダのHelpへ上書きコピーします。",
                "Select the folder that contains the MvSticky Help files.\nIts contents will be copied into the program Help folder, overwriting existing files."),
            ShowNewFolderButton = false,
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() != WinFormsDialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        try
        {
            var copied = HelpDocumentService.InstallFromFolder(dialog.SelectedPath);
            WpfMessageBox.Show(
                UiText.T(
                    $"Helpファイルを設定しました。\nコピー先: {HelpDocumentService.PackagedHelpDirectory}\nコピー数: {copied}",
                    $"Help files were installed.\nDestination: {HelpDocumentService.PackagedHelpDirectory}\nFiles copied: {copied}"),
                "MvSticky",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(
                UiText.T(
                    "Helpファイルの設定に失敗しました。\nプログラムフォルダへの書き込み権限と選択フォルダを確認してください。\n",
                    "Failed to install Help files.\nCheck write permission for the program folder and the selected source folder.\n") + ex.Message,
                "MvSticky",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Error);
        }
    }

    private void OpenAbout()
    {
        var window = new AboutWindow();
        window.ShowDialog();
    }

    private void PlaceWindowAboveTray(WpfWindow window)
    {
        var p = WinFormsControl.MousePosition;
        var screen = WinFormsScreen.FromPoint(p);
        var work = screen.WorkingArea;

        var topLeft = ScreenPixelsToDips(work.Left, work.Top);
        var bottomRight = ScreenPixelsToDips(work.Right, work.Bottom);
        var cursorDip = ScreenPixelsToDips(p.X, p.Y);

        var left = cursorDip.X - window.Width + 40;
        var top = cursorDip.Y - window.Height - 16;

        var minLeft = topLeft.X + 8;
        var minTop = topLeft.Y + 8;
        var maxLeft = Math.Max(minLeft, bottomRight.X - window.Width - 8);
        var maxTop = Math.Max(minTop, bottomRight.Y - window.Height - 8);

        window.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual;
        window.Left = Math.Min(Math.Max(left, minLeft), maxLeft);
        window.Top = Math.Min(Math.Max(top, minTop), maxTop);
    }

    private void OpenSettings()
    {
        var window = new SettingsWindow(_settings, _cloudTransferService, () => _settingsStore.Save(_settings));
        PlaceWindowAboveTray(window);
        var owner = WpfApplication.Current.Windows.OfType<WpfWindow>().FirstOrDefault(w => w.IsVisible && w is not SettingsWindow);
        if (owner is not null)
        {
            window.Owner = owner;
        }

        if (window.ShowDialog() == true)
        {
            _settingsStore.Save(_settings);
            ResetAllStickySaverStates(restoreVisibility: true);
        }
    }

    private static DrawingIcon LoadTrayIcon()
    {
        try
        {
            var resource = WpfApplication.GetResourceStream(new Uri("pack://application:,,,/Assets/MvSticky.ico", UriKind.Absolute));
            if (resource?.Stream is not null)
            {
                using var stream = resource.Stream;
                return new DrawingIcon(stream);
            }
        }
        catch
        {
            // 埋め込みResourceから読めない場合は外部ファイルを試す。
        }

        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "MvSticky.ico");
            if (File.Exists(iconPath))
            {
                return new DrawingIcon(iconPath);
            }
        }
        catch
        {
            // フォールバックで簡易アイコンを生成する。
        }

        return BuildFallbackTrayIcon();
    }

    private static DrawingIcon BuildFallbackTrayIcon()
    {
        var bmp = new DrawingBitmap(32, 32);
        using var g = DrawingGraphics.FromImage(bmp);
        using var bg = new DrawingSolidBrush(DrawingColor.FromArgb(255, 245, 202, 66));
        using var border = new DrawingPen(DrawingColor.FromArgb(255, 90, 70, 20), 2);
        using var fold = new DrawingSolidBrush(DrawingColor.FromArgb(255, 255, 235, 135));
        g.Clear(DrawingColor.Transparent);
        g.FillRectangle(bg, 5, 4, 22, 24);
        g.DrawRectangle(border, 5, 4, 22, 24);
        g.FillPolygon(fold, new[] { new DrawingPoint(21, 4), new DrawingPoint(27, 4), new DrawingPoint(27, 10) });
        using var font = new DrawingFont("Segoe UI", 9, DrawingFontStyle.Bold, DrawingGraphicsUnit.Pixel);
        using var text = new DrawingSolidBrush(DrawingColor.FromArgb(255, 60, 45, 15));
        g.DrawString("M", font, text, 10, 12);
        return DrawingIcon.FromHandle(bmp.GetHicon());
    }

    private void LoadNotes(bool createWelcomeNote)
    {
        var loadResult = _store.Load();
        var loaded = loadResult.Notes;
        if (!loadResult.IsSuccess)
        {
            var newest = loadResult.RecoveryCandidates.FirstOrDefault();
            var detail = newest is null
                ? UiText.T("利用可能な正常バックアップは見つかりませんでした。", "No valid backup was found.")
                : UiText.T($"最新バックアップ: {newest.LastWriteTime:g} / {newest.NoteCount}件", $"Latest backup: {newest.LastWriteTime:g} / {newest.NoteCount} notes");
            var result = WpfMessageBox.Show(
                UiText.T($"付箋データを読み込めませんでした。自動保存は停止しています。\n\n破損ファイル: {loadResult.SourcePath}\n{detail}\n\nはい: 最新バックアップから復元\nいいえ: 新規データとして開始\nキャンセル: 終了",
                    $"Could not load note data. Automatic saving is stopped.\n\nDamaged file: {loadResult.SourcePath}\n{detail}\n\nYes: restore latest backup\nNo: start with new data\nCancel: exit"),
                "MvSticky", WpfMessageBoxButton.YesNoCancel, WpfMessageBoxImage.Error);
            if (result == WpfMessageBoxResult.Yes && newest is not null)
            {
                if (!_store.TryRestore(newest.Path, out loaded, out var restoreError))
                {
                    WpfMessageBox.Show(restoreError, "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
                    WpfApplication.Current.Shutdown();
                    return;
                }
            }
            else if (result == WpfMessageBoxResult.No)
            {
                _store.AllowNewStore();
                loaded = new List<StickyNote>();
            }
            else
            {
                WpfApplication.Current.Shutdown();
                return;
            }
        }
        if (loaded.Count == 0 && createWelcomeNote)
        {
            var welcomeName = GetTrayTooltipText().Replace(" Ver ", " v", StringComparison.Ordinal);
            var first = new StickyNote
            {
                Left = 120,
                Top = 120,
                Width = SafeNoteWidth(),
                Height = SafeNoteHeight(),
                Color = GetNextPastelColor(),
                FontFamily = SafeFontFamily(_settings.DefaultFontFamily),
                FontSize = SafeFontSize(_settings.DefaultFontSize),
                FontColor = SafeFontColor(_settings.DefaultFontColor),
                TimestampFontSize = 21.6,
                Text = UiText.T($"{welcomeName}\n\nダブルクリックで編集\n画像/URL/MP3/MP4をDropできます。", $"{welcomeName}\n\nDouble-click to edit\nYou can drop images, URLs, MP3, and MP4 files."),
                IsEditMode = false
            };
            loaded.Add(first);
        }

        // A single NoteId must correspond to a single desktop window/model.  Older files can
        // contain duplicate NoteIds (also observed by Drive Manager).  Keeping all duplicates
        // makes selection/arrange dictionaries fail and leaves hidden duplicate work in memory.
        // Normalize once before creating windows, preferring the newest persisted copy.
        loaded = loaded
            .GroupBy(n => n.Id)
            .Select(g => g.OrderByDescending(n => n.UpdatedAt).First())
            .ToList();

        foreach (var note in loaded)
        {
            ApplyMissingDefaults(note);
            _notes.Add(note);
        }
        _startupNotesToShow = new Queue<StickyNote>(loaded);
        WpfApplication.Current.Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Background,
            new Action(ShowNextStartupNote));
    }

    private void ShowNextStartupNote()
    {
        if (_startupNotesToShow is null || _startupNotesToShow.Count == 0 || _isExiting)
        {
            _startupNotesToShow = null;
            return;
        }

        ShowNote(_startupNotesToShow.Dequeue());
        if (_startupNotesToShow.Count == 0)
        {
            _startupNotesToShow = null;
            // WPF can relocate windows while creating many notes. Reapply saved monitor
            // positions after the startup layout has settled.
            _displayChangeTimer.Stop();
            _displayChangeTimer.Start();
            RefreshGroupTrays();
            return;
        }

        WpfApplication.Current.Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Background,
            new Action(ShowNextStartupNote));
    }

    private void ToggleDesktopNoteSelection(Guid noteId)
    {
        if (_desktopSelectedNoteIds.Contains(noteId))
        {
            _desktopSelectedNoteIds.Remove(noteId);
            if (_desktopPrimarySelectedNoteId == noteId)
            {
                _desktopPrimarySelectedNoteId = _desktopSelectedNoteIds.Count > 0 ? _desktopSelectedNoteIds.First() : null;
            }
        }
        else
        {
            _desktopSelectedNoteIds.Add(noteId);
            _desktopPrimarySelectedNoteId = noteId;
        }

        UpdateDesktopSelectionVisuals();
    }

    private void ClearDesktopNoteSelection()
    {
        _desktopSelectedNoteIds.Clear();
        _desktopPrimarySelectedNoteId = null;

        // Always synchronize window decorations, even if the controller set is already empty.
        // This heals an old/stale orange border left by earlier selection implementations.
        UpdateDesktopSelectionVisuals();
    }

    private void UpdateDesktopSelectionVisuals()
    {
        foreach (var pair in _windows)
        {
            pair.Value.SetDesktopMultiSelection(_desktopSelectedNoteIds.Contains(pair.Key));
        }
    }

    private void BeginDesktopGroupDrag(Guid leaderId)
    {
        if (!_desktopSelectedNoteIds.Contains(leaderId) || _desktopSelectedNoteIds.Count <= 1)
        {
            _desktopGroupDragLeaderId = null;
            _desktopGroupDragStartPositions.Clear();
            return;
        }

        _desktopGroupDragLeaderId = leaderId;
        _desktopGroupDragStartPositions.Clear();
        foreach (var id in _desktopSelectedNoteIds)
        {
            if (_windows.TryGetValue(id, out var window))
            {
                _desktopGroupDragStartPositions[id] = (window.Left, window.Top);
            }
        }
    }

    private void HandleDesktopGroupDragLocationChanged(Guid noteId)
    {
        if (_applyingDesktopGroupDrag || _desktopGroupDragLeaderId != noteId || !_desktopGroupDragStartPositions.TryGetValue(noteId, out var leaderStart))
        {
            return;
        }

        if (!_windows.TryGetValue(noteId, out var leaderWindow))
        {
            return;
        }

        var dx = leaderWindow.Left - leaderStart.Left;
        var dy = leaderWindow.Top - leaderStart.Top;
        _applyingDesktopGroupDrag = true;
        try
        {
            foreach (var pair in _desktopGroupDragStartPositions)
            {
                if (pair.Key == noteId || !_windows.TryGetValue(pair.Key, out var window))
                {
                    continue;
                }

                window.Left = pair.Value.Left + dx;
                window.Top = pair.Value.Top + dy;
            }
        }
        finally
        {
            _applyingDesktopGroupDrag = false;
        }
    }

    private void EndDesktopGroupDrag(Guid leaderId)
    {
        if (_desktopGroupDragLeaderId != leaderId)
        {
            return;
        }

        foreach (var id in _desktopSelectedNoteIds)
        {
            if (_windows.TryGetValue(id, out var window))
            {
                window.FlushToModel();
                var selectedNote = _notes.FirstOrDefault(n => n.Id == id);
                if (selectedNote is not null) CaptureNoteHome(selectedNote);
            }
        }

        _desktopGroupDragLeaderId = null;
        _desktopGroupDragStartPositions.Clear();
        Save();
    }

    private void ExecuteDesktopSelectedNotesCommand(string command)
    {
        if (TryExecuteGroupTrayCommand(command)) return;
        // Preserve the current Ctrl/region multi-selection while executing an arrange command.
        // Resetting per-window interaction state here can cancel the context-menu selection
        // gesture before the command is applied.  Region-selection cleanup is intentionally
        // performed only when a NEW region selection starts.
        var selected = _desktopSelectedNoteIds
            .Where(id => _windows.TryGetValue(id, out var w) && w.IsVisible && w.WindowState != System.Windows.WindowState.Minimized)
            .Select(id => _notes
                .Where(n => n.Id == id)
                .OrderByDescending(n => n.UpdatedAt)
                .FirstOrDefault())
            .Where(n => n is not null)
            .Select(n => n!)
            .ToList();
        if (selected.Count == 0)
        {
            return;
        }

        foreach (var note in selected)
        {
            if (_windows.TryGetValue(note.Id, out var window))
            {
                window.FlushToModel();
            }
        }

        var primary = _desktopPrimarySelectedNoteId is not null
            ? selected.FirstOrDefault(n => n.Id == _desktopPrimarySelectedNoteId.Value) ?? selected[0]
            : selected[0];

        // Alignment must use the size that is actually visible on the desktop.  A thumbnail
        // keeps its normal Width/Height in the model but is physically 128x128, while
        // DoubleSize is physically 2x.  Using the stored normal size here makes right/bottom
        // alignment and distribution look wrong even when the display mode itself is preserved.
        var displayBounds = selected.ToDictionary(
            n => n.Id,
            n => _windows.TryGetValue(n.Id, out var window)
                ? window.GetCurrentDesktopDisplayBounds()
                : new WpfRect(n.Left, n.Top, n.Width, n.Height));

        switch (command)
        {
            case "AlignTop":
            {
                var value = selected.Min(n => n.Top);
                foreach (var note in selected) note.Top = value;
                break;
            }
            case "AlignLeft":
            {
                var value = selected.Min(n => n.Left);
                foreach (var note in selected) note.Left = value;
                break;
            }
            case "AlignRight":
            {
                var value = selected.Max(n => displayBounds[n.Id].Right);
                foreach (var note in selected) note.Left = value - displayBounds[note.Id].Width;
                break;
            }
            case "AlignBottom":
            {
                var value = selected.Max(n => displayBounds[n.Id].Bottom);
                foreach (var note in selected) note.Top = value - displayBounds[note.Id].Height;
                break;
            }
            case "MatchWidth":
                foreach (var note in selected) note.Width = primary.Width;
                break;
            case "MatchHeight":
                foreach (var note in selected) note.Height = primary.Height;
                break;
            case "Distribute":
                DistributeDesktopSelectedNotes(selected, displayBounds);
                break;
            case "PackLeft":
                PackDesktopSelectedNotesLeft(selected, displayBounds);
                break;
            case "PackTop":
                PackDesktopSelectedNotesTop(selected, displayBounds);
                break;
            default:
                return;
        }

        foreach (var note in selected)
        {
            CaptureNoteHome(note);
            if (_windows.TryGetValue(note.Id, out var window))
            {
                window.ApplyArrangedNormalBounds(note.Left, note.Top, note.Width, note.Height);
            }
        }

        Save();
        UpdateDesktopSelectionVisuals();
    }

    private static void PackDesktopSelectedNotesLeft(
        IReadOnlyList<StickyNote> selected,
        IReadOnlyDictionary<Guid, WpfRect> displayBounds)
    {
        if (selected.Count < 2)
        {
            return;
        }

        var ordered = selected
            .OrderBy(n => displayBounds[n.Id].Left)
            .ThenBy(n => displayBounds[n.Id].Top)
            .ToList();
        var left = ordered.Min(n => displayBounds[n.Id].Left);
        var top = ordered.Min(n => displayBounds[n.Id].Top);
        var cursor = left;
        foreach (var note in ordered)
        {
            note.Left = cursor;
            note.Top = top;
            cursor += displayBounds[note.Id].Width;
        }
    }

    private static void PackDesktopSelectedNotesTop(
        IReadOnlyList<StickyNote> selected,
        IReadOnlyDictionary<Guid, WpfRect> displayBounds)
    {
        if (selected.Count < 2)
        {
            return;
        }

        var ordered = selected
            .OrderBy(n => displayBounds[n.Id].Top)
            .ThenBy(n => displayBounds[n.Id].Left)
            .ToList();
        var left = ordered.Min(n => displayBounds[n.Id].Left);
        var top = ordered.Min(n => displayBounds[n.Id].Top);
        var cursor = top;
        foreach (var note in ordered)
        {
            note.Left = left;
            note.Top = cursor;
            cursor += displayBounds[note.Id].Height;
        }
    }

    private static void DistributeDesktopSelectedNotes(
        IReadOnlyList<StickyNote> selected,
        IReadOnlyDictionary<Guid, WpfRect> displayBounds)
    {
        if (selected.Count < 3)
        {
            return;
        }

        var minLeft = selected.Min(n => displayBounds[n.Id].Left);
        var maxRight = selected.Max(n => displayBounds[n.Id].Right);
        var minTop = selected.Min(n => displayBounds[n.Id].Top);
        var maxBottom = selected.Max(n => displayBounds[n.Id].Bottom);
        if (maxRight - minLeft >= maxBottom - minTop)
        {
            var ordered = selected.OrderBy(n => displayBounds[n.Id].Left).ToList();
            var firstCenter = displayBounds[ordered[0].Id].Left + displayBounds[ordered[0].Id].Width / 2.0;
            var lastCenter = displayBounds[ordered[^1].Id].Left + displayBounds[ordered[^1].Id].Width / 2.0;
            var step = (lastCenter - firstCenter) / (ordered.Count - 1);
            for (var i = 1; i < ordered.Count - 1; i++)
            {
                ordered[i].Left = firstCenter + step * i - displayBounds[ordered[i].Id].Width / 2.0;
            }
        }
        else
        {
            var ordered = selected.OrderBy(n => displayBounds[n.Id].Top).ToList();
            var firstCenter = displayBounds[ordered[0].Id].Top + displayBounds[ordered[0].Id].Height / 2.0;
            var lastCenter = displayBounds[ordered[^1].Id].Top + displayBounds[ordered[^1].Id].Height / 2.0;
            var step = (lastCenter - firstCenter) / (ordered.Count - 1);
            for (var i = 1; i < ordered.Count - 1; i++)
            {
                ordered[i].Top = firstCenter + step * i - displayBounds[ordered[i].Id].Height / 2.0;
            }
        }
    }

    private void ShowNote(StickyNote note)
    {
        if (_windows.TryGetValue(note.Id, out var existing))
        {
            existing.Show();
            existing.PlaceBehindNormalWindows();
            return;
        }

        if (string.IsNullOrEmpty(note.HomeScreenDeviceName) || !note.HomeOffsetX.HasValue || !note.HomeOffsetY.HasValue)
        {
            if (!note.HomeAbsoluteLeft.HasValue && FindNoteScreen(note.Left, note.Top, note.Width, note.Height) is null)
            {
                note.HomeAbsoluteLeft = note.Left;
                note.HomeAbsoluteTop = note.Top;
            }
            else if (!note.HomeAbsoluteLeft.HasValue)
            {
                CaptureNoteHome(note);
            }
        }
        var homeScreen = WinFormsScreen.AllScreens.FirstOrDefault(s => string.Equals(s.DeviceName, note.HomeScreenDeviceName, StringComparison.OrdinalIgnoreCase));
        if (homeScreen is not null && note.HomeOffsetX.HasValue && note.HomeOffsetY.HasValue)
        {
            var bounds = GetScreenBoundsInDips(homeScreen);
            note.Left = bounds.Left + note.HomeOffsetX.Value;
            note.Top = bounds.Top + note.HomeOffsetY.Value;
        }
        else
        {
            var desiredLeft = note.HomeAbsoluteLeft ?? note.Left;
            var desiredTop = note.HomeAbsoluteTop ?? note.Top;
            var fallback = GetFallbackNotePosition(desiredLeft, desiredTop, note.Width, note.Height);
            note.Left = fallback.X;
            note.Top = fallback.Y;
        }
        var window = new StickyNoteWindow(note);
        window.NoteChanged += (_, _) => RequestSave();
        window.NoteDeleteRequested += (_, _) => DeleteNote(note.Id);
        window.NoteDuplicateRequested += (_, _) => DuplicateNote(note);
        window.CloudSyncChanged += (_, _) =>
        {
            RequestSave();
            if (note.CloudSyncEnabled)
            {
                _cloudBackgroundSync.EnqueueUpload(note, "CloudチェックON");
            }
            else
            {
                _cloudBackgroundSync.EnqueueDelete(note, TimeSpan.FromSeconds(30), "CloudチェックOFF");
            }
        };
        window.BrowserImageCopyRequested += (_, e) => CreateNoteFromBrowserCapture(e);
        window.UserInteracted += (_, _) => HandleStickyNoteInteraction(note.Id);
        window.DesktopSelectionToggleRequested += (_, _) => ToggleDesktopNoteSelection(note.Id);
        window.DesktopSelectionClearRequested += (_, _) => ClearDesktopNoteSelection();
        window.DesktopGroupDragStarted += (_, _) => BeginDesktopGroupDrag(note.Id);
        window.DesktopGroupDragStarted += (_, _) => BeginTrayNoteDrag(note.Id);
        window.DesktopGroupDragCompleted += (_, _) => { EndDesktopGroupDrag(note.Id); window.FlushToModel(); CaptureNoteHome(note); CompleteTrayNoteDrag(note.Id); RequestSave(); };
        window.SelectedNotesCountProvider = () => _desktopSelectedNoteIds.Count;
        window.SelectedNotesCommandRequested += command => ExecuteDesktopSelectedNotesCommand(command);
        window.SelectedNotesGroupTraysProvider = GetGroupTrayMenuEntries;
        window.LocationChanged += (_, _) => { HandleDesktopGroupDragLocationChanged(note.Id); ScheduleGroupTrayRefresh(); };
        window.SizeChanged += (_, _) => ScheduleGroupTrayRefresh();
        window.IsVisibleChanged += (_, _) => ScheduleGroupTrayRefresh();
        window.Closed += (_, _) =>
        {
            _windows.Remove(note.Id);
            ScheduleGroupTrayRefresh();
            _stickySaverStates.Remove(note.Id);
            _desktopSelectedNoteIds.Remove(note.Id);
            if (_desktopPrimarySelectedNoteId == note.Id)
            {
                _desktopPrimarySelectedNoteId = _desktopSelectedNoteIds.Count > 0 ? _desktopSelectedNoteIds.First() : null;
            }
            if (!_isExiting)
            {
                Save();
            }
        };
        _windows[note.Id] = window;
        var saverState = GetStickySaverState(note.Id);
        saverState.LastActivityAt = DateTime.Now;
        saverState.Opacity = 1.0;
        saverState.Fading = false;
        saverState.Dimmed = false;
        var wasReconciling = _reconcilingDisplays;
        _reconcilingDisplays = true;
        try { window.Show(); }
        finally { _reconcilingDisplays = wasReconciling; }
        window.SetStickySaverVisualLevel(1.0);
        window.PlaceBehindNormalWindows();
        ScheduleGroupTrayRefresh();
    }

    private void OpenCloudConnectionManager()
    {
        if (_cloudConnectionManagerWindow is null)
        {
            _cloudConnectionManagerWindow = new CloudConnectionManagerWindow(_cloudTransferService);
            _cloudConnectionManagerWindow.Closing += (_, e) =>
            {
                if (_isExiting) return;
                e.Cancel = true;
                _cloudConnectionManagerWindow.Hide();
            };
        }
        _cloudConnectionManagerWindow.Show();
        if (_cloudConnectionManagerWindow.WindowState == System.Windows.WindowState.Minimized)
            _cloudConnectionManagerWindow.WindowState = System.Windows.WindowState.Normal;
        _cloudConnectionManagerWindow.Activate();
    }

    private void OpenCloudDriveManager()
    {
        if (_cloudDriveManagerWindow is null)
        {
            _cloudDriveManagerWindow = new CloudDriveManagerWindow(
                _cloudTransferService,
                ResyncManagedNoteAsync,
                ForceResyncManagedNoteAsync,
                DeleteManagedNoteAsync,
                GetLocalManagedNotes,
                ShowManagedLocalNote);
            _cloudDriveManagerWindow.Closing += (_, e) =>
            {
                if (_isExiting) return;
                e.Cancel = true;
                _cloudDriveManagerWindow.Hide();
            };
        }
        _cloudDriveManagerWindow.Show();
        if (_cloudDriveManagerWindow.WindowState == System.Windows.WindowState.Minimized)
            _cloudDriveManagerWindow.WindowState = System.Windows.WindowState.Normal;
        _cloudDriveManagerWindow.Activate();
    }


    private bool ShowManagedLocalNote(Guid noteId)
    {
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null) return false;
        ShowNote(note);
        if (_windows.TryGetValue(noteId, out var window))
        {
            if (window.WindowState == System.Windows.WindowState.Minimized) window.WindowState = System.Windows.WindowState.Normal;
            window.Show();
            window.Activate();
            window.FlashPaletteHighlight(4);
        }
        return true;
    }

    private void OpenNewMobileNotes()
    {
        var window = new MvSticky.Windows.NewMobileNotesWindow(
            _cloudTransferService,
            () => _notes.Select(n => n.Id).ToHashSet(),
            ImportMobileNoteAtAsync,
            AssignNoteToMobileDeviceAsync);
        window.Show();
    }

    private async Task<bool> ImportMobileNoteAtAsync(CloudNoteDocument document, int screenX, int screenY)
    {
        if (_notes.Any(n => n.Id == document.NoteId)) return false;
        var dip = ScreenPixelsToDips(screenX, screenY);
        // スマホ付箋の保存時サイズはPCデスクトップの新規付箋サイズとは別物なので引き継がない。
        // PCへ取り込むときは、現在の「新規付箋」既定サイズで生成する。
        var width = Math.Clamp(SafeNoteWidth(), 220, 1000);
        var height = Math.Clamp(SafeNoteHeight(), 160, 780);
        // D&D座標は付箋左上の配置基準として扱う。中央寄せやタイトルバー分の固定オフセットは加えない。
        var pos = ClampToVirtualDesktop(dip.X, dip.Y, width, height);
        var sourceDeviceName = string.IsNullOrWhiteSpace(document.SourceDeviceName) ? InferMobileDeviceName(document) : document.SourceDeviceName.Trim();
        var deviceNoteColor = MobileDevicePresentation.GetDeviceNoteColor(sourceDeviceName);
        var note = new StickyNote
        {
            Id = document.NoteId,
            CreatedAt = document.CreatedAt == default ? DateTime.Now : document.CreatedAt.ToLocalTime(),
            UpdatedAt = document.UpdatedAt == default ? DateTime.Now : document.UpdatedAt.ToLocalTime(),
            Left = pos.X, Top = pos.Y, Width = width, Height = height,
            TitleText = document.Title ?? string.Empty,
            Text = document.Text ?? string.Empty,
            // Make the PC sticky visually match the source-device tab/card color.
            Color = deviceNoteColor,
            FontFamily = SafeFontFamily(document.FontFamily),
            FontSize = document.FontSize > 0 ? document.FontSize : SafeFontSize(_settings.DefaultFontSize),
            FontColor = string.IsNullOrWhiteSpace(document.FontColor) ? SafeFontColor(_settings.DefaultFontColor) : document.FontColor,
            TitleFontSize = document.TitleFontSize, TitleFontColor = document.TitleFontColor ?? string.Empty,
            CardFontSize = document.CardFontSize, CardFontColor = document.CardFontColor ?? string.Empty,
            TimestampFontSize = document.TimestampFontSize > 0 ? document.TimestampFontSize : 9,
            TimestampFontColor = document.TimestampFontColor ?? string.Empty,
            PanelOpacity = Math.Clamp(document.Opacity <= 0 ? 1 : document.Opacity, .2, 1), Topmost = document.Topmost, IsEditMode = false,
            SourceDeviceName = sourceDeviceName,
            TargetDeviceName = document.TargetDeviceName ?? string.Empty,
            IsUserSized = false,
            // Drive由来の付箋なので、PCへ配置した直後から同期チェックONで管理対象にする。
            CloudSyncEnabled = true, CloudSyncState = "Completed",
            CloudLastSyncedAtUtc = document.TransferredAtUtc == default ? DateTime.UtcNow : document.TransferredAtUtc, CloudFileExists = true
        };

        var mediaDirectory = Path.Combine(MediaStorageService.MediaCopiesDirectory, "Mobile", document.NoteId.ToString("D"));
        Directory.CreateDirectory(mediaDirectory);
        var mediaByBlock = document.Media
            .Where(m => m.BlockId != Guid.Empty && m.Category is not "Thumbnail" and not "TagImage" and not "Preview" and not "Subtitle")
            .GroupBy(m => m.BlockId)
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var block in document.Blocks)
        {
            if (!Enum.TryParse<NoteBlockType>(block.Type, true, out var type)) continue;
            var source = block.Source ?? string.Empty;
            if (mediaByBlock.TryGetValue(block.Id, out var media))
            {
                try
                {
                    var bytes = await _cloudTransferService.GetManagedMediaAsync(document.NoteId, media.RelativePath, CancellationToken.None);
                    if (bytes is { Length: > 0 })
                    {
                        var safeName = Path.GetFileName(media.RelativePath);
                        if (string.IsNullOrWhiteSpace(safeName)) safeName = block.Id.ToString("N");
                        var localPath = Path.Combine(mediaDirectory, safeName);
                        await File.WriteAllBytesAsync(localPath, bytes);
                        source = localPath;
                    }
                }
                catch
                {
                    // A missing attachment must not prevent the text/title note from being imported.
                }
            }

            if (type == NoteBlockType.Url)
            {
                if (!Uri.TryCreate(source, UriKind.Absolute, out _)) continue;
            }
            else if (string.IsNullOrWhiteSpace(source) || (!File.Exists(source) && !Uri.TryCreate(source, UriKind.Absolute, out _)))
            {
                continue;
            }

            note.Blocks.Add(new NoteBlock
            {
                Id = block.Id == Guid.Empty ? Guid.NewGuid() : block.Id, Type = type, Source = source, OriginalSource = source,
                LinkUrl = block.LinkUrl ?? string.Empty,
                Title = block.Title ?? string.Empty, BrowserInlineMode = block.BrowserInlineMode, BrowserThumbnailMode = block.BrowserThumbnailMode,
                MediaWidth = block.MediaWidth, MediaHeight = block.MediaHeight, MediaFillNote = block.MediaFillNote
            });
        }
        foreach (var overlay in document.OverlayItems ?? Array.Empty<CloudOverlayItem>())
        {
            var imagePath = overlay.ImagePath ?? string.Empty;
            if (string.Equals(overlay.Kind, "Image", StringComparison.OrdinalIgnoreCase))
            {
                var media = document.Media.FirstOrDefault(m => m.BlockId == overlay.Id && m.Category == "OverlayImage");
                if (media is not null)
                {
                    try
                    {
                        var bytes = await _cloudTransferService.GetManagedMediaAsync(document.NoteId, media.RelativePath, CancellationToken.None);
                        if (bytes is { Length: > 0 })
                        {
                            var safeName = Path.GetFileName(media.RelativePath);
                            var localPath = Path.Combine(mediaDirectory, string.IsNullOrWhiteSpace(safeName) ? $"overlay-{overlay.Id:N}.png" : safeName);
                            await File.WriteAllBytesAsync(localPath, bytes);
                            imagePath = localPath;
                        }
                    }
                    catch { }
                }
            }
            note.OverlayItems.Add(new NoteOverlayItem
            {
                Id = overlay.Id == Guid.Empty ? Guid.NewGuid() : overlay.Id,
                Kind = overlay.Kind ?? "Rectangle",
                X = overlay.X, Y = overlay.Y, Width = overlay.Width, Height = overlay.Height,
                StrokeColor = overlay.StrokeColor ?? "#FFFF6A00", StrokeThickness = overlay.StrokeThickness,
                ImagePath = imagePath, Opacity = overlay.Opacity <= 0 ? 1 : overlay.Opacity,
                Text = overlay.Text ?? string.Empty, TextFontFamily = overlay.TextFontFamily ?? "Yu Gothic UI", TextFontSize = overlay.TextFontSize <= 0 ? 18 : overlay.TextFontSize,
                FlipHorizontal = overlay.FlipHorizontal, FlipVertical = overlay.FlipVertical,
                ContentDisplayMode = overlay.VisibilityMode switch { "text-only" => "TextOnly", "shape-only" => "ShapeOnly", _ => overlay.VisibilityMode ?? "Both" },
                Points = overlay.Points.Select(p => new NoteOverlayPoint { X = p.X, Y = p.Y }).ToList()
            });
        }
        ApplyMissingDefaults(note);
        _notes.Add(note);
        ShowNote(note);
        Save();
        _notePaletteWindow?.RefreshFromLiveNotes();
        return true;
    }

    private IReadOnlyList<CloudManagedNoteInfo> GetLocalManagedNotes()
    {
        return _notes.Where(n => n.CloudSyncEnabled || n.CloudSyncState is "Queued" or "Transferring")
            // Old imports can leave more than one in-memory record with the same NoteId.
            // Cloud/Drive management is NoteId based, so expose only the newest state.
            .GroupBy(n => n.Id)
            .Select(g => g.OrderByDescending(n => n.UpdatedAt).First())
            .Select(n => new CloudManagedNoteInfo
            {
                NoteId = n.Id,
                Title = n.TitleText ?? string.Empty,
                UpdatedAt = n.UpdatedAt,
                TransferredAtUtc = n.CloudLastSyncedAtUtc ?? DateTime.MinValue,
                ApplicationVersion = string.Empty,
                Media = Array.Empty<CloudMediaReference>(),
                SyncStatus = _cloudTransfersInProgress.Contains(n.Id) || n.CloudSyncState == "Transferring" ? "Syncing" : n.CloudFileExists ? "Synced" : "Pending"
            }).ToList();
    }

    private Task<bool> ResyncManagedNoteAsync(Guid noteId, IProgress<CloudTransferProgress> externalProgress)
        => ResyncManagedNoteCoreAsync(noteId, externalProgress, false, "管理画面・再同期");

    private Task<bool> ForceResyncManagedNoteAsync(Guid noteId, IProgress<CloudTransferProgress> externalProgress)
        => ResyncManagedNoteCoreAsync(noteId, externalProgress, true, "管理画面・強制転送");

    private async Task<bool> ResyncManagedNoteCoreAsync(Guid noteId, IProgress<CloudTransferProgress> externalProgress, bool force, string origin)
    {
        if (_cloudTransfersInProgress.Contains(noteId)) return false;
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null) throw new InvalidOperationException(UiText.T("ローカル付箋が見つかりません。", "The local note was not found."));
        new ActivityLogService().Write("Info", "CloudTransfer", "Request", noteId, "", $"Origin={origin}; NoteId={noteId:D}; Force={force}");
        _cloudTransfersInProgress.Add(noteId);
        try
        {
            _windows.TryGetValue(noteId, out var noteWindow);
            noteWindow?.FlushToModel();
            SaveNow();
            var preparation = _cloudTransferCoordinator.Prepare(note, _settings, noteWindow);
            if (!preparation.IsWithinLimit) throw new InvalidOperationException(UiText.T("転送上限を超えています。", "The transfer exceeds the configured size limit."));
            if (!force && await IsDriveNoteCurrentAsync(note, preparation.Package, CancellationToken.None))
            {
                externalProgress.Report(new CloudTransferProgress { Stage = "変更なし", Percent = 100, CurrentFileName = note.TitleText ?? string.Empty });
                new ActivityLogService().Write("Info", "CloudTransfer", "SkippedUnchanged", noteId, "", $"Origin={origin}; NoteId={noteId:D}; fileId/modifiedTime/checksum unchanged");
                note.CloudSyncState = "Completed";
                note.CloudSyncProgressPercent = 100;
                note.CloudFileExists = true;
                return true;
            }
            var progress = new Progress<CloudTransferProgress>(p =>
            {
                externalProgress.Report(p);
                note.CloudSyncState = p.Stage.Contains("完了", StringComparison.Ordinal) ? "Completed" : "Transferring";
                note.CloudSyncProgressPercent = p.Percent;
                noteWindow?.UpdateCloudSyncProgress(note.CloudSyncState, p.Percent);
            });
            var result = await _cloudTransferService.TransferNoteAsync(preparation.Package, progress, CancellationToken.None);
            if (!result.Success) throw new InvalidOperationException(result.ErrorMessage);
            note.CloudSyncEnabled = true;
            note.CloudSyncState = "Completed";
            note.CloudSyncProgressPercent = 100;
            note.CloudLastSyncedAtUtc = DateTime.UtcNow;
            note.CloudFileExists = true;
            note.CloudLastError = string.Empty;
            if (!_settings.CloudTransferredNoteIds.Contains(noteId)) _settings.CloudTransferredNoteIds.Add(noteId);
            _settingsStore.Save(_settings);
            RequestSave();
            return true;
        }
        finally { _cloudTransfersInProgress.Remove(noteId); }
    }


private Task<bool> AssignNoteToMobileDeviceAsync(Guid noteId, string deviceName)
{
    var note = _notes.FirstOrDefault(n => n.Id == noteId);
    if (note is null || string.IsNullOrWhiteSpace(deviceName))
    {
        return Task.FromResult(false);
    }

    note.TargetDeviceName = deviceName.Trim();
    if (!note.CloudSyncEnabled)
    {
        note.CloudSyncEnabled = true;
    }
    note.CloudSyncState = "Queued";
    note.CloudSyncProgressPercent = 0;
    note.UpdatedAt = DateTime.Now;
    if (_windows.TryGetValue(noteId, out var window))
    {
        window.FlushToModel();
        window.UpdateCloudSyncProgress("Queued", 0);
    }
    RequestSave();
    _cloudBackgroundSync.EnqueueUpload(note, $"機種タブ転送:{note.TargetDeviceName}");
    return Task.FromResult(true);
}

private static string InferMobileDeviceName(CloudNoteDocument document)
{
    var detected = MobileDevicePresentation.DetectDeviceName(document);
    return string.IsNullOrWhiteSpace(detected) ? string.Empty : detected;
}

    private async Task<bool> IsDriveNoteCurrentAsync(StickyNote note, CloudTransferPackage package, CancellationToken cancellationToken)
    {
        var remote = (await _cloudTransferService.ListManagedNotesAsync(cancellationToken)).FirstOrDefault(x => x.NoteId == note.Id);
        if (remote is null || !remote.NoteJsonExists || remote.UpdatedAt < note.UpdatedAt.ToUniversalTime()) return false;
        var expectedPreview = package.Previews.FirstOrDefault()?.Sha256;
        if (!string.IsNullOrWhiteSpace(expectedPreview) && remote.Preview is not null
            && !package.Previews.Any(x => string.Equals(x.Sha256, remote.Preview.SmallSha256, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(x.Sha256, remote.Preview.LargeSha256, StringComparison.OrdinalIgnoreCase))) return false;
        var remoteMedia = remote.ManagedMedia.Where(x => !x.IsPreview).ToDictionary(x => x.RelativePath, StringComparer.OrdinalIgnoreCase);
        foreach (var item in package.Media)
        {
            if (!remoteMedia.TryGetValue(item.RelativePath, out var meta) || !meta.ExistsOnDrive || meta.SizeBytes != item.SizeBytes) return false;
            if (!string.IsNullOrWhiteSpace(meta.Md5Checksum))
            {
                byte[] bytes = item.HasInlineBytes ? item.Bytes : await File.ReadAllBytesAsync(item.LocalPath, cancellationToken);
                var md5 = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(bytes)).ToLowerInvariant();
                if (!string.Equals(md5, meta.Md5Checksum, StringComparison.OrdinalIgnoreCase)) return false;
            }
        }
        return remoteMedia.Count == package.Media.Count;
    }

    private async Task<bool> DeleteManagedNoteAsync(Guid noteId, IProgress<CloudTransferProgress> progress)
    {
        var result = await _cloudTransferService.DeleteManagedNoteAsync(noteId, progress, CancellationToken.None);
        if (!result.Success) throw new InvalidOperationException(result.ErrorMessage);
        _settings.CloudTransferredNoteIds.Remove(noteId);
        _settingsStore.Save(_settings);
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is not null)
        {
            note.CloudSyncEnabled = false;
            note.CloudSyncState = "Disabled";
            note.CloudSyncProgressPercent = 0;
            note.CloudLastSyncedAtUtc = null;
            note.CloudFileExists = false;
            note.CloudLastError = string.Empty;
            if (_windows.TryGetValue(noteId, out var window)) window.UpdateCloudSyncProgress("Disabled", 0);
            RequestSave();
        }
        return true;
    }

    private async System.Threading.Tasks.Task TransferNoteToCloudAsync(Guid noteId)
    {
        if (!GoogleOAuthConfiguration.IsOfficialCloudBuild)
        {
            WpfMessageBox.Show(UiText.T(
                "このビルドではCloud転送を利用できません。\nGoogle Drive連携を含む公式Release版をご利用ください。\n\nエラーコード: CLOUD_GOOGLE_NOT_INCLUDED",
                "Cloud transfer is not available in this build.\nPlease use the official GitHub Release that includes Google Drive integration.\n\nError code: CLOUD_GOOGLE_NOT_INCLUDED"),
                "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Information);
            return;
        }

        if (_cloudTransfersInProgress.Contains(noteId))
        {
            WpfMessageBox.Show(UiText.T("この付箋はCloudへ転送中です。", "This note is already being sent to Cloud."), "MvSticky");
            return;
        }

        if (!_windows.TryGetValue(noteId, out var window)) return;
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null) return;

        if (!_settings.CloudTransferEnabled)
        {
            var enable = WpfMessageBox.Show(UiText.T(
                "Cloud転送が無効です。有効にしてこの付箋を転送しますか？",
                "Cloud transfer is disabled. Enable it and send this note?"),
                "MvSticky", WpfMessageBoxButton.YesNo, WpfMessageBoxImage.Question);
            if (enable != WpfMessageBoxResult.Yes) return;
            _settings.CloudTransferEnabled = true;
            _settingsStore.Save(_settings);
        }

        _cloudTransfersInProgress.Add(noteId);
        try
        {
            // Cloud転送より先にローカルモデルと通常保存を確定する。
            window.FlushToModel();
            SaveNow();
            if (_store.IsSavingBlocked || _saveDirty)
                throw new InvalidOperationException(UiText.T("ローカル保存が停止中のためCloud転送できません。", "Cloud transfer is unavailable while local saving is blocked."));

            _trayIcon.ShowBalloonTip(1200, "MvSticky", UiText.T("転送サイズを確認中", "Checking transfer size"), System.Windows.Forms.ToolTipIcon.Info);
            var preparation = _cloudTransferCoordinator.Prepare(note, _settings, window);
            var package = preparation.Package;
            var limitMb = preparation.LimitMb;
            if (!preparation.IsWithinLimit)
            {
                var sizeMb = package.TotalBytes / (1024d * 1024d);
                WpfMessageBox.Show(UiText.T(
                    $"この付箋の転送予定サイズは {sizeMb:0.0} MBです。\n設定上限の{limitMb} MBを超えているため、Cloudへ転送しませんでした。\nローカルデータは保存されています。",
                    $"This note is expected to use {sizeMb:0.0} MB.\nIt exceeds the {limitMb} MB limit, so nothing was sent to Cloud.\nLocal data is saved."),
                    "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Warning);
                return;
            }

            _trayIcon.ShowBalloonTip(1200, "MvSticky", UiText.T("Cloudへ転送中", "Sending to Cloud"), System.Windows.Forms.ToolTipIcon.Info);
            var progress = new Progress<CloudTransferProgress>(_ => { });
            var result = await _cloudTransferService.TransferNoteAsync(package, progress, System.Threading.CancellationToken.None);
            if (result.Cancelled)
            {
                WpfMessageBox.Show(UiText.T("Cloud転送はキャンセルされました。", "Cloud transfer was cancelled."), "MvSticky");
                return;
            }
            if (!result.Success) throw new InvalidOperationException(result.ErrorMessage);

            var account = await _cloudTransferService.GetAccountAsync(System.Threading.CancellationToken.None);
            _settings.CloudAccountDisplayName = account?.DisplayName ?? _settings.CloudAccountDisplayName;
            if (!_settings.CloudTransferredNoteIds.Contains(note.Id)) _settings.CloudTransferredNoteIds.Add(note.Id);
            _settingsStore.Save(_settings);
            var transferredMb = package.TotalBytes / (1024d * 1024d);
            var missing = package.MissingMedia.Count > 0
                ? UiText.T($"\n見つからないため除外：{package.MissingMedia.Count}件", $"\nMissing and excluded: {package.MissingMedia.Count}")
                : string.Empty;
            WpfMessageBox.Show(UiText.T(
                $"Cloudへの転送が完了しました。\n付箋：{package.NoteTitle}\n転送サイズ：{transferredMb:0.0} MB\nアカウント：{_settings.CloudAccountDisplayName}{missing}",
                $"Cloud transfer completed.\nNote: {package.NoteTitle}\nTransfer size: {transferredMb:0.0} MB\nAccount: {_settings.CloudAccountDisplayName}{missing}"),
                "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Information);
        }
        catch (OperationCanceledException)
        {
            WpfMessageBox.Show(UiText.T("Cloud転送またはGoogleログインはキャンセルされました。", "Cloud transfer or Google sign-in was cancelled."), "MvSticky");
        }
        catch (Exception ex)
        {
            var message = UiText.T(
                "Cloud転送に失敗しました。ローカルデータは保存されています。\n",
                "Cloud transfer failed. Local data is saved.\n") + ex.Message;
            if (ex.Message.Contains("CLOUD_GOOGLE_DRIVE_API_DISABLED", StringComparison.Ordinal))
            {
                var answer = WpfMessageBox.Show(
                    message + UiText.T(
                        "\n\nGoogle Drive APIの設定ページを開きますか？",
                        "\n\nOpen the Google Drive API configuration page?"),
                    "MvSticky",
                    WpfMessageBoxButton.YesNo,
                    WpfMessageBoxImage.Error);
                if (answer == WpfMessageBoxResult.Yes)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(
                            "https://console.cloud.google.com/apis/library/drive.googleapis.com")
                        { UseShellExecute = true });
                    }
                    catch { }
                }
            }
            else
            {
                WpfMessageBox.Show(message, "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
            }
        }
        finally
        {
            _cloudTransfersInProgress.Remove(noteId);
        }
    }

    private void CreateNoteFromBrowserCapture(BrowserImageCopyRequestedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.ImagePath) || !File.Exists(e.ImagePath))
        {
            return;
        }

        var width = Math.Min(Math.Max(e.Width, SafeNoteWidth()), 1000);
        var height = Math.Min(Math.Max(e.Height, SafeNoteHeight()), 780);
        var pos = ClampToVirtualDesktop(e.Left + 32, e.Top + 32, width, height);

        var note = new StickyNote
        {
            Left = pos.X,
            Top = pos.Y,
            Width = width,
            Height = height,
            Color = GetNextPastelColor(),
            FontFamily = SafeFontFamily(_settings.DefaultFontFamily),
            FontSize = SafeFontSize(_settings.DefaultFontSize),
            FontColor = SafeFontColor(_settings.DefaultFontColor),
            TimestampFontSize = 21.6,
            IsEditMode = false,
            TitleText = string.IsNullOrWhiteSpace(e.Title) ? UiText.T("ブラウザキャプチャ", "Browser capture") : e.Title,
            Text = string.IsNullOrWhiteSpace(e.SourceUrl) ? string.Empty : e.SourceUrl
        };

        note.Blocks.Add(new NoteBlock
        {
            Type = NoteBlockType.Image,
            Source = e.ImagePath,
            OriginalSource = string.Empty,
            Title = string.IsNullOrWhiteSpace(e.SourceUrl) ? Path.GetFileName(e.ImagePath) : e.SourceUrl,
            MediaWidth = Math.Max(220, width - 36),
            MediaHeight = Math.Max(160, height - 120),
            MediaFillNote = false
        });

        ApplyMissingDefaults(note);
        _notes.Add(note);
        ShowNote(note);
        Save();
    }

    private void DeleteNoteFromPalette(Guid noteId)
    {
        _noteMiniPreviewWindow?.Close();
        _noteMiniPreviewWindow = null;
        HighlightNoteFromPalette(null);
        DeleteNote(noteId);
    }


    private static DeleteNoteChoice ShowDeleteNoteDialog(WpfWindow owner)
    {
        var dialog = new WpfWindow
        {
            Title = "MvSticky",
            Width = 430,
            Height = 210,
            WindowStartupLocation = System.Windows.WindowStartupLocation.CenterOwner,
            ResizeMode = System.Windows.ResizeMode.NoResize,
            ShowInTaskbar = false,
            Owner = owner,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 30, 34))
        };

        var root = new System.Windows.Controls.Grid
        {
            Margin = new System.Windows.Thickness(16)
        };
        root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new System.Windows.GridLength(1, System.Windows.GridUnitType.Star) });
        root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = System.Windows.GridLength.Auto });

        var message = new System.Windows.Controls.TextBlock
        {
            Text = UiText.T("この付箋を削除しますか？\n通常削除なら『削除付箋履歴』から復元できます。\n『完全に削除』は履歴へ残しません。", "Delete this note?\nNormal deletion can be restored from Deleted note history.\n'Delete forever' will not keep history."),
            Foreground = System.Windows.Media.Brushes.WhiteSmoke,
            TextWrapping = System.Windows.TextWrapping.Wrap,
            FontSize = 14,
            VerticalAlignment = System.Windows.VerticalAlignment.Center
        };
        System.Windows.Controls.Grid.SetRow(message, 0);
        root.Children.Add(message);

        var buttons = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new System.Windows.Thickness(0, 14, 0, 0)
        };

        DeleteNoteChoice choice = DeleteNoteChoice.Cancel;

        System.Windows.Controls.Button MakeButton(string text, DeleteNoteChoice value, bool danger = false)
        {
            var button = new System.Windows.Controls.Button
            {
                Content = text,
                MinWidth = danger ? 112 : 88,
                Height = 32,
                Margin = new System.Windows.Thickness(8, 0, 0, 0),
                Padding = new System.Windows.Thickness(10, 2, 10, 2),
                Background = new System.Windows.Media.SolidColorBrush(danger ? System.Windows.Media.Color.FromRgb(95, 28, 34) : System.Windows.Media.Color.FromRgb(45, 48, 58)),
                Foreground = System.Windows.Media.Brushes.WhiteSmoke,
                BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(105, 110, 128))
            };
            button.Click += (_, _) =>
            {
                choice = value;
                dialog.DialogResult = true;
                dialog.Close();
            };
            return button;
        }

        buttons.Children.Add(MakeButton(UiText.T("削除", "Delete"), DeleteNoteChoice.DeleteToHistory));
        buttons.Children.Add(MakeButton(UiText.T("完全に削除", "Delete forever"), DeleteNoteChoice.DeleteForever, danger: true));
        buttons.Children.Add(MakeButton(UiText.T("キャンセル", "Cancel"), DeleteNoteChoice.Cancel));
        System.Windows.Controls.Grid.SetRow(buttons, 1);
        root.Children.Add(buttons);

        dialog.Content = root;
        dialog.ShowDialog();
        return choice;
    }

    private void DeleteNote(Guid noteId)
    {
        if (!_windows.TryGetValue(noteId, out var window)) return;
        var choice = ShowDeleteNoteDialog(window);
        if (choice == DeleteNoteChoice.Cancel) return;

        window.FlushToModel();
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is not null)
        {
            if (choice == DeleteNoteChoice.DeleteToHistory)
            {
                try
                {
                    // The confirmation dialog is already closed here, so capture the actual note before closing it.
                    var capturedPng = NoteWindowCaptureService.TryCapturePng(window);
                    _deletedNoteStore.Add(note, capturedPng);
                }
                catch
                {
                    // 履歴保存に失敗しても、削除操作自体は従来通り継続する。
                }
            }

            _notes.Remove(note);
        }

        _windows.Remove(noteId);
        window.Close();
        Save();
        _notePaletteWindow?.RefreshFromLiveNotes();
    }

    private void DuplicateNote(StickyNote source)
    {
        const double offset = 36;
        var pos = ClampToVirtualDesktop(source.Left + offset, source.Top + offset, source.Width, source.Height);
        var now = DateTime.Now;

        var copy = new StickyNote
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
            UpdatedAt = now,
            TitleText = source.TitleText,
            Text = source.Text,
            FormattedTextXamlPackage = source.FormattedTextXamlPackage,
            Color = GetNextPastelColorDifferentFrom(source.Color),
            FontFamily = source.FontFamily,
            FontSize = source.FontSize,
            FontColor = source.FontColor,
            TitleFontSize = source.TitleFontSize,
            TitleFontColor = source.TitleFontColor,
            CardFontSize = source.CardFontSize,
            CardFontColor = source.CardFontColor,
            TimestampFontSize = source.TimestampFontSize,
            TimestampFontColor = source.TimestampFontColor,
            Left = pos.X,
            Top = pos.Y,
            Width = source.Width,
            Height = source.Height,
            EditTextAreaHeight = source.EditTextAreaHeight,
            EditMediaAreaHeight = source.EditMediaAreaHeight,
            MediaCarouselIndex = source.MediaCarouselIndex,
            IsUserSized = source.IsUserSized,
            Topmost = source.Topmost,
            IsEditMode = false,
            StickySaverDisabled = source.StickySaverDisabled,
            ManualOpacityPercent = source.ManualOpacityPercent,
            PanelOpacity = source.PanelOpacity,
            // A duplicate must not silently create a second reminder or a second cloud-managed original.
            ReminderEnabled = false,
            ReminderMode = source.ReminderMode,
            ReminderAt = source.ReminderAt,
            ReminderDailyTime = source.ReminderDailyTime,
            ReminderHourlyMinute = source.ReminderHourlyMinute,
            ReminderActiveStartTime = source.ReminderActiveStartTime,
            ReminderActiveEndTime = source.ReminderActiveEndTime,
            ReminderTimerMinutes = source.ReminderTimerMinutes,
            ReminderSoundEnabled = source.ReminderSoundEnabled,
            ReminderSoundPath = source.ReminderSoundPath,
            ReminderLastFiredAt = null,
            CloudSyncEnabled = false,
            CloudSyncState = "Disabled",
            CloudLastSyncedAtUtc = null,
            CloudLastError = string.Empty,
            CloudRevision = 0,
            CloudFileExists = false,
            CloudSyncProgressPercent = 0,
            CloudAccountKey = string.Empty,
            Blocks = new ObservableCollection<NoteBlock>(source.Blocks.Select(CloneNoteBlockForDuplicate)),
            OverlayItems = new ObservableCollection<NoteOverlayItem>(source.OverlayItems.Select(CloneOverlayItemForDuplicate))
        };

        _notes.Add(copy);
        ShowNote(copy);
        Save();
    }

    private string GetNextPastelColorDifferentFrom(string sourceColor)
    {
        for (var i = 0; i < PastelPalette.Length; i++)
        {
            var color = GetNextPastelColor();
            if (!string.Equals(color, sourceColor, StringComparison.OrdinalIgnoreCase))
            {
                return color;
            }
        }

        return PastelPalette.First(color => !string.Equals(color, sourceColor, StringComparison.OrdinalIgnoreCase));
    }

    private static NoteBlock CloneNoteBlockForDuplicate(NoteBlock source) => new()
    {
        Id = Guid.NewGuid(),
        Type = source.Type,
        Source = source.Source,
        OriginalSource = source.OriginalSource,
        LinkUrl = source.LinkUrl,
        Title = source.Title,
        BrowserThumbnailPath = source.BrowserThumbnailPath,
        BrowserLastRefreshAt = source.BrowserLastRefreshAt,
        BrowserLastAutoRefreshSkippedAt = source.BrowserLastAutoRefreshSkippedAt,
        BrowserRefreshMinutes = source.BrowserRefreshMinutes,
        BrowserShowTimer = source.BrowserShowTimer,
        BrowserLoopEnabled = source.BrowserLoopEnabled,
        BrowserInlineMode = source.BrowserInlineMode,
        BrowserThumbnailMode = source.BrowserThumbnailMode,
        MediaWidth = source.MediaWidth,
        MediaHeight = source.MediaHeight,
        MediaFillNote = source.MediaFillNote,
        MediaZoom = source.MediaZoom,
        MediaOffsetX = source.MediaOffsetX,
        MediaOffsetY = source.MediaOffsetY,
        CreatedAt = DateTime.Now
    };

    private static NoteOverlayItem CloneOverlayItemForDuplicate(NoteOverlayItem source) => new()
    {
        Id = Guid.NewGuid(),
        Kind = source.Kind,
        X = source.X,
        Y = source.Y,
        Width = source.Width,
        Height = source.Height,
        StrokeColor = source.StrokeColor,
        StrokeThickness = source.StrokeThickness,
        ImagePath = source.ImagePath,
        Opacity = source.Opacity,
        Text = source.Text,
        TextFontFamily = source.TextFontFamily,
        TextFontSize = source.TextFontSize,
        ContentDisplayMode = source.ContentDisplayMode,
        FlipHorizontal = source.FlipHorizontal,
        FlipVertical = source.FlipVertical,
        Points = source.Points.Select(point => new NoteOverlayPoint { X = point.X, Y = point.Y }).ToList()
    };

    private string GetNextPastelColor()
    {
        var index = Math.Abs(_settings.NextColorIndex) % PastelPalette.Length;
        var color = PastelPalette[index];
        _settings.NextColorIndex = (index + 1) % PastelPalette.Length;
        _settingsStore.Save(_settings);
        return color;
    }

    private void ApplyMissingDefaults(StickyNote note)
    {
        if (note.CreatedAt <= DateTime.MinValue.AddYears(1)) note.CreatedAt = note.UpdatedAt <= DateTime.MinValue.AddYears(1) ? DateTime.Now : note.UpdatedAt;
        if (note.Width <= 0) note.Width = SafeNoteWidth();
        if (note.Height <= 0) note.Height = SafeNoteHeight();
        if (string.IsNullOrWhiteSpace(note.Color)) note.Color = GetNextPastelColor();
        if (string.IsNullOrWhiteSpace(note.FontFamily)) note.FontFamily = SafeFontFamily(_settings.DefaultFontFamily);
        if (note.FontSize <= 0) note.FontSize = SafeFontSize(_settings.DefaultFontSize);
        if (string.IsNullOrWhiteSpace(note.FontColor)) note.FontColor = SafeFontColor(_settings.DefaultFontColor);
        if (note.TitleFontSize <= 0) note.TitleFontSize = note.FontSize * 1.2;
        if (string.IsNullOrWhiteSpace(note.TitleFontColor)) note.TitleFontColor = note.FontColor;
        if (note.CardFontSize <= 0) note.CardFontSize = Math.Max(11, note.FontSize * 0.92);
        if (string.IsNullOrWhiteSpace(note.CardFontColor)) note.CardFontColor = note.FontColor;
    }

    private double SafeNoteWidth() => _settings.DefaultNoteWidth is >= 180 and <= 1200 ? _settings.DefaultNoteWidth : 330;
    private double SafeNoteHeight() => _settings.DefaultNoteHeight is >= 120 and <= 900 ? _settings.DefaultNoteHeight : 250;
    private static string SafeFontFamily(string value) => string.IsNullOrWhiteSpace(value) ? "Yu Gothic UI" : value;
    private static double SafeFontSize(double value) => value is >= 8 and <= 72 ? value : 15;

    private static string SafeFontColor(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "#FF262219";
        try
        {
            _ = System.Windows.Media.ColorConverter.ConvertFromString(value);
            return value;
        }
        catch
        {
            return "#FF262219";
        }
    }

    private void InstallDesktopTripleClickHook()
    {
        try
        {
            _mouseProc = DesktopMouseHookCallback;
            _mouseHookHandle = SetWindowsHookEx(WhMouseLl, _mouseProc, GetModuleHandle(null), 0);
        }
        catch
        {
            _mouseHookHandle = IntPtr.Zero;
        }
    }

    private IntPtr DesktopMouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam.ToInt32() == WmLButtonDown)
        {
            try
            {
                var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                HandleDesktopLeftClick(data.pt.X, data.pt.Y);
            }
            catch
            {
                // フック内例外でアプリを落とさない。
            }
        }

        return CallNextHookEx(_mouseHookHandle, nCode, wParam, lParam);
    }

    private bool HandlePalettePreviewOutsideClick(int screenX, int screenY)
    {
        var palette = _notePaletteWindow;
        var preview = _noteMiniPreviewWindow;

        if (palette is null && preview is null)
        {
            return false;
        }

        var insidePalette = palette is not null && palette.IsVisible && IsPointInsideWindow(palette, screenX, screenY);
        var insidePreview = preview is not null && preview.IsVisible && IsPointInsideWindow(preview, screenX, screenY);

        // 付箋マップは明示的に閉じるまで維持する。ウィンド外クリックでは閉じない。
        if (palette is not null && palette.IsVisible && !insidePalette && !insidePreview)
        {
            if (preview is not null && preview.IsVisible)
            {
                WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() =>
                {
                    _noteMiniPreviewWindow?.Close();
                    _noteMiniPreviewWindow = null;
                }));
            }
            return false;
        }

        if (preview is not null && preview.IsVisible && !insidePreview)
        {
            WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (ReferenceEquals(_noteMiniPreviewWindow, preview))
                {
                    preview.Close();
                    _noteMiniPreviewWindow = null;
                }
            }));

            _desktopClickCount = 0;
            return true;
        }

        return false;
    }

    private bool IsPointInsideWindow(WpfWindow window, int screenX, int screenY)
    {
        try
        {
            var p = ScreenPixelsToDips(screenX, screenY);
            return p.X >= window.Left &&
                   p.X <= window.Left + window.ActualWidth &&
                   p.Y >= window.Top &&
                   p.Y <= window.Top + window.ActualHeight;
        }
        catch
        {
            return false;
        }
    }

    private bool CloseDesktopQuickMenuIfOutside(int screenX, int screenY)
    {
        var menu = _desktopQuickMenu;
        if (menu is null || !menu.Visible)
        {
            return false;
        }

        if (menu.Bounds.Contains(screenX, screenY))
        {
            return false;
        }

        WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (ReferenceEquals(_desktopQuickMenu, menu))
            {
                menu.Close();
            }
        }));

        _desktopClickCount = 0;
        return true;
    }

    private void HandleDesktopLeftClick(int screenX, int screenY)
    {
        if (CloseDesktopQuickMenuIfOutside(screenX, screenY))
        {
            return;
        }

        if (HandlePalettePreviewOutsideClick(screenX, screenY))
        {
            return;
        }

        if (!IsDesktopPoint(screenX, screenY))
        {
            _desktopClickCount = 0;
            return;
        }

        var now = DateTime.Now;
        var dx = Math.Abs(screenX - _lastDesktopClickPoint.X);
        var dy = Math.Abs(screenY - _lastDesktopClickPoint.Y);
        var closeEnough = dx <= 8 && dy <= 8;
        var fastEnough = (now - _lastDesktopClickAt).TotalMilliseconds <= 900;

        if (closeEnough && fastEnough)
        {
            _desktopClickCount++;
        }
        else
        {
            _desktopClickCount = 1;
        }

        _lastDesktopClickAt = now;
        _lastDesktopClickPoint = new DrawingPoint(screenX, screenY);

        if (_desktopClickCount >= 3)
        {
            _desktopClickCount = 0;
            WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                ShowDesktopQuickMenu(screenX, screenY);
            }));
        }
    }

    private static bool IsDesktopPoint(int screenX, int screenY)
    {
        var hwnd = WindowFromPoint(new NativePoint { X = screenX, Y = screenY });
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        var root = GetAncestor(hwnd, GaRoot);
        var rootClass = GetWindowClassName(root == IntPtr.Zero ? hwnd : root);
        return string.Equals(rootClass, "Progman", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(rootClass, "WorkerW", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetWindowClassName(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        return GetClassName(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : string.Empty;
    }

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public NativePoint pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(NativePoint point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, int gaFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    private void RequestSave()
    {
        _saveDirty = true;
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    private void Save()
    {
        _saveDirty = true;
        SaveNow();
    }

    private async Task SaveInBackgroundAsync()
    {
        if (!_saveDirty || _store.IsSavingBlocked || _isExiting || Volatile.Read(ref _disposeState) != 0) return;
        if (!_backgroundSaveTask.IsCompleted)
        {
            // Keep at most one writer and coalesce edits made while it is busy.
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
            return;
        }
        var generation = ++_saveGeneration;
        try
        {
            foreach (var win in _windows.Values) win.FlushToModel();
            var snapshot = _store.CreateSnapshot(_notes);
            _saveDirty = false;
            _backgroundSaveTask = Task.Run(() => _store.SaveSnapshot(snapshot));
            await _backgroundSaveTask;
            if (generation == _saveGeneration) _saveErrorShown = false;
        }
        catch (Exception ex)
        {
            // A newer explicit save may already have retried this failed snapshot.
            if (generation != _saveGeneration) return;
            _saveDirty = true;
            ShowSaveError(ex);
        }
    }

    private void ShowSaveError(Exception ex)
    {
        if (_saveErrorShown) return;
        _saveErrorShown = true;
        WpfMessageBox.Show(UiText.T("付箋データの保存に失敗しました。\n", "Failed to save note data.\n") + ex.Message,
            "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
    }

    private void SaveNow()
    {
        if (_store.IsSavingBlocked) return;
        if (_saveInProgress) { _saveAgain = true; return; }
        _saveInProgress = true;
        ++_saveGeneration;
        _saveDebounceTimer.Stop();
        // Shutdown and explicit saves are barriers: an older autosave cannot overwrite them.
        // The worker never waits for the Dispatcher, so this wait cannot deadlock the UI.
        try { _backgroundSaveTask.GetAwaiter().GetResult(); }
        catch { /* Retry the latest state below using the normal error path. */ }
        try
        {
            do
            {
                _saveAgain = false;
                foreach (var win in _windows.Values) win.FlushToModel();
                _store.Save(_notes);
                _saveDirty = false;
                _saveErrorShown = false;
            } while (_saveAgain);
        }
        catch (Exception ex)
        {
            _saveDirty = true;
            if (!_saveErrorShown)
            {
                _saveErrorShown = true;
                WpfMessageBox.Show(UiText.T("付箋データの保存に失敗しました。\n", "Failed to save note data.\n") + ex.Message,
                    "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
            }
        }
        finally { _saveInProgress = false; }
    }

    private void Exit()
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0) return;
        _isExiting = true;
        Save();
        foreach (var win in _windows.Values.ToList())
        {
            win.Close();
        }
        _notePaletteWindow?.Close();
        _noteMiniPreviewWindow?.Close();
        _cloudDriveManagerWindow?.Close();
        _cloudConnectionManagerWindow?.Close();
        _globalHotKeyWindow?.Dispose();
        _globalHotKeyWindow = null;
        UninstallDesktopTripleClickHook();
        _saveDebounceTimer.Stop();
        CloseGroupTrayWindows();
        _displayChangeTimer.Stop();
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _periodicSaveTimer.Stop();
        _stickySaverIdleTimer.Stop();
        _stickySaverFadeTimer.Stop();
        System.Windows.Input.InputManager.Current.PreProcessInput -= OnGlobalPreProcessInput;
        _traySingleClickTimer?.Stop();
        _traySingleClickTimer?.Dispose();
        _traySingleClickTimer = null;
        _trayIcon.Visible = false;
        _cloudBackgroundSync.Dispose();
        _activityLog.Write("Info", "Application", "アプリ終了");
        _trayIcon.Dispose();
        WpfApplication.Current.Shutdown();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0) return;

        if (!_isExiting)
        {
            Save();
        }
        _notePaletteWindow?.Close();
        _noteMiniPreviewWindow?.Close();
        _cloudDriveManagerWindow?.Close();
        _cloudConnectionManagerWindow?.Close();
        _globalHotKeyWindow?.Dispose();
        _globalHotKeyWindow = null;
        UninstallDesktopTripleClickHook();
        _saveDebounceTimer.Stop();
        CloseGroupTrayWindows();
        _displayChangeTimer.Stop();
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _periodicSaveTimer.Stop();
        _stickySaverIdleTimer.Stop();
        _stickySaverFadeTimer.Stop();
        System.Windows.Input.InputManager.Current.PreProcessInput -= OnGlobalPreProcessInput;
        _traySingleClickTimer?.Stop();
        _traySingleClickTimer?.Dispose();
        _traySingleClickTimer = null;
        _trayIcon.Visible = false;
        _cloudBackgroundSync.Dispose();
        _trayIcon.Dispose();
    }


    private void UninstallDesktopTripleClickHook()
    {
        if (_mouseHookHandle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            UnhookWindowsHookEx(_mouseHookHandle);
        }
        catch
        {
        }

        _mouseHookHandle = IntPtr.Zero;
    }
}
