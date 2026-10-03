using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfImage = System.Windows.Controls.Image;
using WpfMediaElement = System.Windows.Controls.MediaElement;
using WpfTextBox = System.Windows.Controls.TextBox;
using MvSticky.Models;
using MvSticky.Controls;
using MvSticky.Services;
using MvSticky.Cloud;
using WpfResizeMode = System.Windows.ResizeMode;
using WpfWindowStyle = System.Windows.WindowStyle;
using WpfWindow = System.Windows.Window;
using WpfMessageBox = System.Windows.MessageBox;
using WpfMessageBoxButton = System.Windows.MessageBoxButton;
using WpfMessageBoxImage = System.Windows.MessageBoxImage;
using WpfMessageBoxResult = System.Windows.MessageBoxResult;
using WpfVisibility = System.Windows.Visibility;
using WpfVerticalAlignment = System.Windows.VerticalAlignment;
using WpfSeparator = System.Windows.Controls.Separator;
using WpfOrientation = System.Windows.Controls.Orientation;
using WpfMenuItem = System.Windows.Controls.MenuItem;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfDragEventArgs = System.Windows.DragEventArgs;
using WpfDragDropEffects = System.Windows.DragDropEffects;
using WpfDataFormats = System.Windows.DataFormats;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfContextMenu = System.Windows.Controls.ContextMenu;
using WpfClipboard = System.Windows.Clipboard;
using WpfInteropWindowInteropHelper = System.Windows.Interop.WindowInteropHelper;
using WpfHwndSource = System.Windows.Interop.HwndSource;
using WinFormsColorDialog = System.Windows.Forms.ColorDialog;
using WinFormsContextMenuStrip = System.Windows.Forms.ContextMenuStrip;
using WinFormsToolStripMenuItem = System.Windows.Forms.ToolStripMenuItem;
using WinFormsToolStripSeparator = System.Windows.Forms.ToolStripSeparator;
using WinFormsToolStripItem = System.Windows.Forms.ToolStripItem;
using WinFormsMouseButtons = System.Windows.Forms.MouseButtons;
using WinFormsCursor = System.Windows.Forms.Cursor;
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingFont = System.Drawing.Font;
using DrawingFontStyle = System.Drawing.FontStyle;
using DrawingSolidBrush = System.Drawing.SolidBrush;
using DrawingPen = System.Drawing.Pen;
using DrawingGraphics = System.Drawing.Graphics;
using DrawingPoint = System.Drawing.Point;
using WinFormsDialogResult = System.Windows.Forms.DialogResult;
using DrawingColor = System.Drawing.Color;
using WpfCanvas = System.Windows.Controls.Canvas;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;

namespace MvSticky.Windows;

public sealed class BrowserImageCopyRequestedEventArgs : EventArgs
{
    public BrowserImageCopyRequestedEventArgs(string imagePath, string sourceUrl, string title, double left, double top, double width, double height)
    {
        ImagePath = imagePath;
        SourceUrl = sourceUrl;
        Title = title;
        Left = left;
        Top = top;
        Width = width;
        Height = height;
    }

    public string ImagePath { get; }
    public string SourceUrl { get; }
    public string Title { get; }
    public double Left { get; }
    public double Top { get; }
    public double Width { get; }
    public double Height { get; }
}

public sealed partial class StickyNoteWindow : WpfWindow
{
    // Starting many WebView2 controls at exactly the same time causes their renderer/profile
    // processes to compete heavily during application startup. Limit only each block's first
    // navigation and stagger starts slightly; normal reload/navigation remains immediate.
    private static readonly SemaphoreSlim BrowserInitialNavigationGate = new(2, 2);
    private static readonly TimeSpan BrowserInitialNavigationStagger = TimeSpan.FromMilliseconds(180);
    private const int WmEnterSizeMove = 0x0231;
    private const int WmExitSizeMove = 0x0232;
    private const int WmMouseHWheel = 0x020E;
    private const int WmNcHitTest = 0x0084;
    private const int HtClient = 1;
    private const int HtLeft = 10;
    private const int HtRight = 11;
    private const int HtTop = 12;
    private const int HtTopLeft = 13;
    private const int HtTopRight = 14;
    private const int HtBottom = 15;
    private const int HtBottomLeft = 16;
    private const int HtBottomRight = 17;
    private const double ResizeFrameDip = 14.0;


    private static readonly string[] PresetNoteColors =
    {
        "#FFFFF6A8",
        "#FFD8FFB8",
        "#FFCDEBFF",
        "#FFFFD1EA",
        "#FFE7D5FF",
        "#FFFFD8B8",
        "#FFCFFFF1",
        "#FFFFF1C6"
    };

    private static readonly string CustomColorsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MvSticky",
        "custom_note_colors.txt");
    private static readonly string CustomFontColorsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MvSticky",
        "custom_font_colors.txt");
    private static readonly string BrowserThumbnailDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MvSticky",
        "BrowserThumbnails");
    private static readonly BrowserFavoritesStore BrowserFavorites = new();
    private static readonly List<string> RecentCustomNoteColors = LoadRecentCustomNoteColors();
    private static readonly List<string> RecentCustomFontColors = LoadRecentCustomFontColors();
    private static readonly string[] FontColorCycle =
    {
        "#FF000000", "#FF404040", "#FF808080", "#FFFFFFFF",
        "#FFFF0000", "#FFFF6A00", "#FFFFC000", "#FFFFFF00",
        "#FF70AD47", "#FF00B050", "#FF00B0F0", "#FF0070C0",
        "#FF0000FF", "#FF7030A0", "#FFC000C0", "#FFFF69B4"
    };
    private readonly StickyNote _note;
    private readonly ActivityLogService _activityLog = new();
    private readonly Border _root;
    private readonly Grid _timestampGrid;
    private readonly TextBlock _timestampLabel;
    private readonly TextBlock _alarmStatusLabel;
    private readonly Grid _titleHost;
    private readonly UIElement _header;
    private readonly TextBlock _titleViewer;
    private readonly WpfTextBox _titleEditor;
    private readonly TextBlock _cloudSyncStatusLabel;
    private readonly ProgressBar _cloudSyncProgressBar;
    private readonly WpfButton _alarmButton;
    private readonly WpfButton _hideButton;
    private readonly WpfButton _deleteButton;
    private readonly ResizeGrip _resizeGrip;
    private readonly UIElement _leftResizeGrip;
    private readonly Grid _bodyGrid;
    private readonly Image _thumbnailImage;
    private readonly Border _thumbnailMediaBadge;
    private readonly RowDefinition _textRow;
    private readonly RowDefinition _splitterRow;
    private readonly RowDefinition _cardsRow;
    private readonly GridSplitter _editPanelSplitter;
    private readonly UnifiedNoteRichTextBox _editor;
    private readonly TextBlock _viewer;
    private readonly StackPanel _cardsPanel;
    private readonly ScrollViewer _cardsScroller;
    private TextBlock _modeLabel = null!;
    private bool _suppressChange;
    private Point _dragStart;
    private bool _dragCandidate;
    private bool _dragMoved;
    private bool _desktopMultiSelected;
    private bool _desktopSelectionClearPending;
    private NoteBlock? _dragBlock;
    private bool _suppressInternalMediaDrop;
    private Guid? _inlinePreviewBlockId;
    private bool _isSelectedForResize;
    private bool _isUserResizingWindow;
    private StickyDisplayCycleMode _displayCycleMode = StickyDisplayCycleMode.Normal;
    private readonly StickyDisplayCycleMode _startupDisplayCycleMode;
    private bool _displayCycleRestoreApplied;
    private bool _startupContentInitialized;
    private Rect _normalDisplayBounds;
    private BitmapSource? _thumbnailSnapshot;
    private BitmapSource? _thumbnailHoverSnapshot;
    private ThumbnailHoverPreviewWindow? _thumbnailHoverPreviewWindow;
    private bool _thumbnailPreviewPinnedByClick;
    private bool _editPanelSplitAdjusted;
    private bool _isMediaHeightResizing;
    private NoteBlock? _mediaHeightResizeBlock;
    private Point _mediaHeightResizeStart;
    private double _mediaHeightResizeStartHeight;
    private bool _isMediaWidthResizing;
    private NoteBlock? _mediaWidthResizeBlock;
    private Point _mediaWidthResizeStart;
    private double _mediaWidthResizeStartWidth;
    private readonly DispatcherTimer _reminderTimer;
    private readonly DispatcherTimer _browserRefreshTimer;
    private bool _browserRefreshCheckInProgress;
    private readonly Dictionary<Guid, WebView2> _inlineBrowsers = new();
    private readonly Dictionary<Guid, FrameworkElement> _mediaViewportElements = new();
    private readonly Dictionary<Guid, TextBlock> _browserRefreshStatusLabels = new();
    private readonly Dictionary<Guid, TextBlock> _browserZoomLabels = new();
    private readonly Dictionary<Guid, TextBlock> _browserColorSchemeLabels = new();
    private readonly Dictionary<Guid, string> _inlineBrowserNavigatedUrls = new();
    private readonly HashSet<Guid> _inlineBrowserNavigationStarting = new();
    private readonly HashSet<Guid> _refreshingUrlBlocks = new();
    private readonly HashSet<Guid> _stickySaverNavigationHookedBlocks = new();
    private double _stickySaverVisualLevel = 1.0;
    private readonly List<WinFormsContextMenuStrip> _pendingMenuDispose = new();
    private bool _winFormsMenuOpen;
    private NoteBlock? _mediaPanBlock;
    private FrameworkElement? _mediaPanElement;
    private Point _mediaPanStart;
    private bool _mediaPanMoved;
    private double _mediaPanStartOffsetX;
    private double _mediaPanStartOffsetY;
    private bool _textCtrlWheelPending;
    private int _pendingTextCtrlWheelDirection;
    private bool _textCtrlWheelFormatting;
    private DispatcherTimer? _textCtrlWheelPersistTimer;
    private MediaPlayer? _reminderMediaPlayer;
    private DispatcherTimer? _mediaCarouselImageTimer;
    private DispatcherTimer? _mediaCarouselProgressTimer;
    private Guid? _carouselThumbDragBlockId;
    private int _carouselThumbDragStartIndex = -1;
    private Point _carouselThumbDragStartPoint;
    private bool _carouselThumbDragStarted;
    private const string CarouselDragBlockIdFormat = "MvSticky.MediaCarousel.BlockId";
    private const string CarouselDragNoteIdFormat = "MvSticky.MediaCarousel.NoteId";

    public event EventHandler? NoteChanged;
    public event EventHandler? NoteDeleteRequested;
    public event EventHandler? NoteDuplicateRequested;
    public event EventHandler? CloudSyncChanged;
    public event EventHandler<BrowserImageCopyRequestedEventArgs>? BrowserImageCopyRequested;
    public event EventHandler? UserInteracted;
    public event EventHandler? DesktopSelectionToggleRequested;
    public event EventHandler? DesktopSelectionClearRequested;
    public event EventHandler? DesktopGroupDragStarted;
    public event EventHandler? DesktopGroupDragCompleted;
    public event Action<string>? SelectedNotesCommandRequested;
    public Func<int>? SelectedNotesCountProvider { get; set; }
    public Func<IReadOnlyList<(Guid Id, string Title)>>? SelectedNotesGroupTraysProvider { get; set; }

    private static readonly IntPtr HwndBottom = new IntPtr(1);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoOwnerZOrder = 0x0200;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect lpRect);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public int Width => Math.Max(0, Right - Left);
        public int Height => Math.Max(0, Bottom - Top);
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        string pszPath,
        IntPtr pbc,
        ref Guid riid,
        out IShellItemImageFactory ppv);

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    private interface IShellItemImageFactory
    {
        void GetImage(NativeSize size, ShellItemImageFactoryFlags flags, out IntPtr phbm);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public int cx;
        public int cy;
    }

    [Flags]
    private enum ShellItemImageFactoryFlags
    {
        ResizeToFit = 0x00000000,
        BiggerSizeOk = 0x00000001,
        MemoryOnly = 0x00000002,
        IconOnly = 0x00000004,
        ThumbnailOnly = 0x00000008,
        InCacheOnly = 0x00000010
    }

    private enum StickyDisplayCycleMode
    {
        Normal,
        DoubleSize,
        Thumbnail
    }

    public StickyNoteWindow(StickyNote note)
    {
        _note = note;
        // Preserve the display mode exactly as it was loaded from notes.json. During WPF
        // startup, LocationChanged/other layout events can call FlushToModel before the
        // deferred display restoration runs. Without this snapshot, the loaded Thumbnail
        // state can be overwritten with the field default (Normal).
        _startupDisplayCycleMode = ParseDisplayCycleMode(note.DisplayCycleMode);
        _reminderTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _reminderTimer.Tick += (_, _) =>
        {
            if (!_note.ReminderEnabled)
            {
                _reminderTimer.Stop();
                return;
            }

            CheckReminder();
            if (!_note.ReminderEnabled) _reminderTimer.Stop();
        };

        _browserRefreshTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _browserRefreshTimer.Tick += async (_, _) =>
        {
            if (!HasBrowserRefreshWork())
            {
                _browserRefreshTimer.Stop();
                return;
            }

            await CheckBrowserRefreshesAsync();
        };

        Title = BuildWindowTitle();
        Width = Math.Max(220, note.Width);
        Height = Math.Max(160, note.Height);
        Left = note.Left;
        Top = note.Top;
        _normalDisplayBounds = new Rect(Left, Top, Width, Height);
        MinWidth = 180;
        MinHeight = 120;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = note.Topmost;
        WindowStyle = WpfWindowStyle.None;
        _note.IsEditMode = true; // v0.6.35: VIEW/EDIT modes are unified into an always-editable note.
        ResizeMode = WpfResizeMode.CanResizeWithGrip;
        AllowsTransparency = true;
        Background = WpfBrushes.Transparent;
        AllowDrop = true;
        PreviewKeyDown += OnWindowPreviewKeyDown;
        Deactivated += (_, _) =>
        {
            if (_thumbnailPreviewPinnedByClick)
            {
                HideThumbnailHoverPreview();
            }
        };

        _root = new Border
        {
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(210, 92, 82, 255)),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8),
            Background = MakeBrush(note.Color, 245),
            SnapsToDevicePixels = true,
            ClipToBounds = true
        };

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _timestampGrid = new Grid
        {
            HorizontalAlignment = WpfHorizontalAlignment.Stretch,
            Background = WpfBrushes.Transparent
        };
        var timestampGrid = _timestampGrid;
        timestampGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        timestampGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        timestampGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        timestampGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        timestampGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        timestampGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _timestampLabel = new TextBlock
        {
            Margin = new Thickness(2, 0, 2, 2),
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = WpfVerticalAlignment.Center,
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
        _timestampLabel.MouseEnter += (_, _) => _timestampLabel.Tag = "hover";
        _timestampLabel.MouseLeave += (_, _) => _timestampLabel.Tag = null;
        _timestampLabel.PreviewMouseWheel += OnTimestampPreviewMouseWheel;
        timestampGrid.PreviewMouseRightButtonUp += OnTitleBarRightButtonUp;
        Grid.SetColumn(_timestampLabel, 1);
        timestampGrid.Children.Add(_timestampLabel);

        _alarmStatusLabel = new TextBlock
        {
            Margin = new Thickness(8, 0, 6, 2),
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = WpfVerticalAlignment.Center,
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            TextAlignment = TextAlignment.Right,
            MaxWidth = 360,
            Opacity = 0.95
        };
        _alarmStatusLabel.PreviewMouseWheel += OnTimestampPreviewMouseWheel;
        Grid.SetColumn(_alarmStatusLabel, 2);
        timestampGrid.Children.Add(_alarmStatusLabel);

        _alarmButton = MakeHeaderButton("⏰", UiText.T("時刻指定アラーム", "Scheduled alarm"));
        _alarmButton.Visibility = WpfVisibility.Visible;
        _alarmButton.Click += (_, _) => OpenReminderSettings();
        Grid.SetColumn(_alarmButton, 3);
        timestampGrid.Children.Add(_alarmButton);

        _hideButton = MakeHeaderButton("_", UiText.T("この付箋を非表示", "Hide this note"));
        _hideButton.FontWeight = FontWeights.Bold;
        _hideButton.Click += (_, _) => Hide();
        Grid.SetColumn(_hideButton, 4);
        timestampGrid.Children.Add(_hideButton);

        _deleteButton = MakeHeaderButton("×", UiText.T("この付箋を削除", "Delete this note"));
        _deleteButton.FontWeight = FontWeights.Bold;
        _deleteButton.Click += (_, _) => NoteDeleteRequested?.Invoke(this, EventArgs.Empty);
        Grid.SetColumn(_deleteButton, 5);
        timestampGrid.Children.Add(_deleteButton);

        Grid.SetRow(timestampGrid, 0);
        grid.Children.Add(timestampGrid);

        _titleHost = new Grid();
        var titleHost = _titleHost;
        titleHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
        titleHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var cloudSyncCheckBox = new System.Windows.Controls.CheckBox
        {
            IsChecked = _note.CloudSyncEnabled,
            ToolTip = UiText.T("この付箋をCloud同期対象にする", "Include this note in Cloud sync"),
            VerticalAlignment = WpfVerticalAlignment.Top,
            Margin = new Thickness(2, 5, 6, 0),
            MinWidth = 18,
            MinHeight = 18
        };
        cloudSyncCheckBox.Checked += (_, _) =>
        {
            if (_suppressChange) return;
            _note.CloudSyncEnabled = true;
            _note.CloudSyncState = "Waiting";
            _note.CloudSyncProgressPercent = 0;
            UpdateCloudSyncStatusDisplay();
            _note.CloudRevision++;
            MarkChanged();
            CloudSyncChanged?.Invoke(this, EventArgs.Empty);
        };
        cloudSyncCheckBox.Unchecked += (_, _) =>
        {
            if (_suppressChange) return;
            var cloudMayExist = _note.CloudFileExists || _note.CloudLastSyncedAtUtc is not null;
            if (cloudMayExist)
            {
                var result = WpfMessageBox.Show(
                    UiText.T(
                        "この付箋とCloudへ転送済みの添付ファイルをGoogle Driveから削除しますか？\nローカルの付箋と添付ファイルは削除されません。",
                        "This note's data in Google Drive will be deleted.\nThe local note data will not be deleted.\nDo you want to continue?"),
                    UiText.T("Google Driveから削除", "Delete from Google Drive"),
                    WpfMessageBoxButton.YesNo,
                    WpfMessageBoxImage.Warning);
                if (result != WpfMessageBoxResult.Yes)
                {
                    _suppressChange = true;
                    cloudSyncCheckBox.IsChecked = true;
                    _suppressChange = false;
                    return;
                }
            }
            _note.CloudSyncEnabled = false;
            _note.CloudSyncState = cloudMayExist ? "DeleteWaiting" : "Disabled";
            _note.CloudSyncProgressPercent = 0;
            UpdateCloudSyncStatusDisplay();
            _note.CloudRevision++;
            MarkChanged();
            CloudSyncChanged?.Invoke(this, EventArgs.Empty);
        };
        Grid.SetColumn(cloudSyncCheckBox, 0);
        titleHost.Children.Add(cloudSyncCheckBox);
        _cloudSyncStatusLabel = new TextBlock
        {
            VerticalAlignment = WpfVerticalAlignment.Center,
            Margin = new Thickness(0, 2, 6, 4),
            FontSize = 10,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = UiText.T("Cloud同期状態", "Cloud sync status")
        };
        Grid.SetColumn(_cloudSyncStatusLabel, 1);
        titleHost.Children.Add(_cloudSyncStatusLabel);
        _cloudSyncProgressBar = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Height = 5,
            Margin = new Thickness(0, 18, 6, 4),
            Visibility = WpfVisibility.Collapsed
        };
        Grid.SetColumn(_cloudSyncProgressBar, 2);
        titleHost.Children.Add(_cloudSyncProgressBar);
        UpdateCloudSyncStatusDisplay();
        _titleViewer = new TextBlock
        {
            Text = _note.TitleText,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(2, 2, 2, 4),
            FontWeight = FontWeights.SemiBold
        };
        _titleEditor = new WpfTextBox
        {
            Text = _note.TitleText,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 2, 0, 4),
            Padding = new Thickness(4),
            Background = new SolidColorBrush(WpfColor.FromArgb(70, 255, 255, 255))
        };
        _titleEditor.TextChanged += (_, _) =>
        {
            if (_suppressChange) return;
            _note.TitleText = _titleEditor.Text;
            _titleViewer.Text = _titleEditor.Text;
            MarkChanged();
        };
        Grid.SetColumn(_titleViewer, 3);
        Grid.SetColumn(_titleEditor, 3);
        titleHost.Children.Add(_titleViewer);
        titleHost.Children.Add(_titleEditor);
        titleHost.Margin = new Thickness(0, 0, 112, 0);
        Panel.SetZIndex(titleHost, 2);
        Grid.SetRow(titleHost, 0);
        grid.Children.Add(titleHost);

        _header = BuildHeader();
        Grid.SetRow(_header, 2);
        grid.Children.Add(_header);

        _bodyGrid = new Grid { ClipToBounds = true };
        var body = _bodyGrid;
        _textRow = new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 44 };
        _splitterRow = new RowDefinition { Height = new GridLength(0) };
        _cardsRow = new RowDefinition { Height = GridLength.Auto, MinHeight = 0 };
        body.RowDefinitions.Add(_textRow);
        body.RowDefinitions.Add(_splitterRow);
        body.RowDefinitions.Add(_cardsRow);

        _viewer = new TextBlock
        {
            Text = _note.Text,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 4, 2, 4)
        };

        _editor = new UnifiedNoteRichTextBox
        {
            AcceptsReturn = true,
            AcceptsTab = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Background = WpfBrushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(2, 4, 2, 4),
            Margin = new Thickness(0),
            IsUndoEnabled = true,
            UndoLimit = -1
        };
        _editor.Text = UnifiedNoteText.Combine(_note.TitleText, _note.Text);
        _editor.TextChanged += (_, _) =>
        {
            if (_suppressChange || _editor.IsKeyboardFocusWithin && _editor.IsReadOnly) return;
            var parts = UnifiedNoteText.Split(_editor.Text);
            _note.TitleText = parts.Title;
            _note.Text = parts.Body;
            // Mirroring the hidden title editor must not trigger another full model flush.
            _suppressChange = true;
            try { _titleEditor.Text = parts.Title; }
            finally { _suppressChange = false; }
            _titleViewer.Text = parts.Title;
            _viewer.Text = parts.Body;
            // Keep the model current even before deferred startup initialization completes.
            // Subsequent flushes reuse this package until text or formatting changes.
            _note.FormattedTextXamlPackage = _editor.SaveFormatting();
            MarkChanged();
        };
        _editor.PreviewKeyDown += OnEditorPreviewKeyDown;
        _editor.PreviewMouseWheel += OnUnifiedEditorPreviewMouseWheel;
        _editor.PreviewMouseRightButtonDown += (_, _) =>
        {
            // The formatting menu has dozens of controls. Build it only when it is first used,
            // instead of once for every desktop note during application startup.
            _editor.ContextMenu ??= BuildUnifiedEditorContextMenu();
        };

        var textHost = new Grid();
        textHost.Children.Add(_viewer);
        textHost.Children.Add(_editor);
        InitializeOverlayLayers(textHost);
        Grid.SetRow(textHost, 0);
        body.Children.Add(textHost);

        _editPanelSplitter = new GridSplitter
        {
            Height = 8,
            HorizontalAlignment = WpfHorizontalAlignment.Stretch,
            VerticalAlignment = WpfVerticalAlignment.Center,
            ResizeDirection = GridResizeDirection.Rows,
            ResizeBehavior = GridResizeBehavior.PreviousAndNext,
            ShowsPreview = true,
            Cursor = Cursors.SizeNS,
            Background = new SolidColorBrush(WpfColor.FromArgb(120, 80, 72, 120)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(180, 255, 255, 255)),
            BorderThickness = new Thickness(0, 1, 0, 1),
            ToolTip = UiText.T("本文欄とメディア欄の境界を上下にドラッグして調整", "Drag up/down to resize the text and media areas")
        };
        _editPanelSplitter.DragStarted += (_, _) => _editPanelSplitAdjusted = true;
        _editPanelSplitter.DragCompleted += (_, _) =>
        {
            _editPanelSplitAdjusted = true;
            CaptureEditPanelSplitFromActuals();
            MarkChanged();
        };
        Grid.SetRow(_editPanelSplitter, 1);
        body.Children.Add(_editPanelSplitter);

        _cardsPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
        _cardsScroller = new ScrollViewer
        {
            Content = _cardsPanel,
            MaxHeight = 180,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = false
        };
        Grid.SetRow(_cardsScroller, 2);
        body.Children.Add(_cardsScroller);

        _thumbnailImage = new Image
        {
            Visibility = WpfVisibility.Collapsed,
            Stretch = Stretch.UniformToFill,
            HorizontalAlignment = WpfHorizontalAlignment.Stretch,
            VerticalAlignment = WpfVerticalAlignment.Stretch,
            SnapsToDevicePixels = true,
            IsHitTestVisible = true,
            ToolTip = UiText.T("右クリックでメディアメニュー", "Right-click for media menu")
        };
        _thumbnailImage.PreviewMouseLeftButtonDown += OnThumbnailLeftButtonDown;
        _thumbnailImage.PreviewMouseRightButtonUp += OnThumbnailRightButtonUp;
        _thumbnailImage.MouseEnter += OnThumbnailMouseEnter;
        _thumbnailImage.MouseMove += OnThumbnailMouseMove;
        _thumbnailImage.MouseLeave += OnThumbnailMouseLeave;
        Grid.SetRow(_thumbnailImage, 0);
        Grid.SetRowSpan(_thumbnailImage, 3);
        Panel.SetZIndex(_thumbnailImage, 1000);
        body.Children.Add(_thumbnailImage);

        _thumbnailMediaBadge = new Border
        {
            Width = 30,
            Height = 30,
            Margin = new Thickness(6),
            Padding = new Thickness(1),
            HorizontalAlignment = WpfHorizontalAlignment.Left,
            VerticalAlignment = WpfVerticalAlignment.Top,
            CornerRadius = new CornerRadius(15),
            BorderThickness = new Thickness(2),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(245, 32, 32, 36)),
            Background = new SolidColorBrush(WpfColor.FromArgb(235, 252, 252, 248)),
            Visibility = WpfVisibility.Collapsed,
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(WpfColor.FromArgb(245, 0, 0, 0)),
                HorizontalAlignment = WpfHorizontalAlignment.Center,
                VerticalAlignment = WpfVerticalAlignment.Center,
                TextAlignment = TextAlignment.Center
            }
        };
        Grid.SetRow(_thumbnailMediaBadge, 0);
        Grid.SetRowSpan(_thumbnailMediaBadge, 3);
        Panel.SetZIndex(_thumbnailMediaBadge, 1001);
        body.Children.Add(_thumbnailMediaBadge);

        Grid.SetRow(body, 3);
        grid.Children.Add(body);

        _leftResizeGrip = CreateBottomLeftResizeGrip();
        Grid.SetRow(_leftResizeGrip, 4);
        grid.Children.Add(_leftResizeGrip);

        _resizeGrip = new ResizeGrip
        {
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = WpfVerticalAlignment.Bottom,
            Width = 24,
            Height = 24,
            Opacity = 0.78,
            ToolTip = UiText.T("枠または右下をドラッグして付箋サイズを変更", "Drag the frame or bottom-right corner to resize the note")
        };
        _resizeGrip.PreviewMouseLeftButtonDown += (_, _) => _isUserResizingWindow = true;
        _resizeGrip.PreviewMouseLeftButtonUp += (_, _) => CompleteUserWindowResize();
        _resizeGrip.LostMouseCapture += (_, _) => CompleteUserWindowResize();
        Grid.SetRow(_resizeGrip, 4);
        grid.Children.Add(_resizeGrip);

        _root.Child = grid;
        Content = _root;
        UiText.ApplyToWindow(this);

        ContextMenu = null;

        // Ctrl+V is handled in PreviewKeyDown only when focus is not in an editor.
        // This keeps normal TextBox paste behavior and avoids double insertion.
        PreviewMouseWheel += OnStickyPreviewMouseWheel;
        PreviewKeyDown += OnStickyPreviewKeyDown;

        MouseRightButtonUp += OnStickyRightButtonUp;

        PreviewMouseDown += OnWindowPreviewMouseDown;
        PreviewMouseLeftButtonUp += OnStickyPreviewMouseLeftButtonUp;
        MouseLeftButtonDown += OnStickyMouseLeftButtonDown;
        MouseMove += OnStickyMouseMove;
        MouseLeftButtonUp += OnStickyMouseLeftButtonUp;

        PreviewDrop += OnPreviewDrop;
        PreviewDragOver += OnPreviewDragOver;
        Drop += OnDrop;
        DragOver += OnDragOver;
        LocationChanged += (_, _) => MarkChanged();
        SizeChanged += (_, _) =>
        {
            // Persist size changes only while an explicit user resize operation is active.
            if (_isUserResizingWindow)
            {
                _note.IsUserSized = true;
                MarkChanged();
            }
        };
        SourceInitialized += (_, _) =>
        {
            if (PresentationSource.FromVisual(this) is WpfHwndSource source)
            {
                source.AddHook(HandleWindowResizeMessage);
            }
        };
        Loaded += (_, _) =>
        {
            // Rich formatting and media cards are intentionally hydrated after all note shells
            // have had a chance to appear. ContextIdle keeps input and normal rendering ahead of
            // image/audio/video/WebView construction.
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(InitializeDeferredStartupContent));
        };
        ContentRendered += (_, _) => EnsurePersistedDisplayCycleModeRestored();
        Closing += (_, _) =>
        {
            HideThumbnailHoverPreview();
            // 終了時は再描画を伴う StopInlinePreview() を呼ばず、
            // タイマーとWebView2だけを静かに止めて終了を優先する。
            StopStickyMediaPlayback(release: true);
            StopMediaCarouselTimers();
            foreach (var block in _note.Blocks.ToList())
            {
                StopInlineBrowserForBlock(block.Id);
            }
            _inlinePreviewBlockId = null;
            FlushToModel();
        };
        Deactivated += (_, _) =>
        {
            // Any loss of focus immediately ends overlay editing. The note returns to
            // the clean display state with every layer fully visible and no layer button selected.
            LeaveOverlayEditingForFocusLoss();

            if (_winFormsMenuOpen)
            {
                return;
            }

            FlushToModel();

            // v0.3.24: focus loss must not stop audio/video playback.

            if (!_note.IsEditMode && _isSelectedForResize)
            {
                _isSelectedForResize = false;
                UpdateVisualMode();
            }
        };

        ApplyNoteTextStyle();
        UpdateTimestampLabel();
        UpdateAlarmStatusLabel();
        SetEditMode(true, focusEditor: false, renderCards: false);
        ApplyEffectiveNoteOpacity();
        UpdateAlarmButtonVisual();
        UpdateBackgroundTimerState();
        Closed += (_, _) =>
        {
            _reminderTimer.Stop();
            _browserRefreshTimer.Stop();
            _reminderMediaPlayer?.Close();
            _reminderMediaPlayer = null;
            foreach (var browser in _inlineBrowsers.Values)
            {
                try { browser.Dispose(); } catch { }
            }
            _inlineBrowsers.Clear();
            _inlineBrowserNavigatedUrls.Clear();
            _inlineBrowserNavigationStarting.Clear();

            foreach (var menu in _pendingMenuDispose.ToList())
            {
                try { menu.Dispose(); } catch { }
            }
            _pendingMenuDispose.Clear();
        };
    }

    private void InitializeDeferredStartupContent()
    {
        if (_startupContentInitialized) return;

        _suppressChange = true;
        try
        {
            if (!_editor.TryLoadFormatting(_note.FormattedTextXamlPackage))
            {
                _editor.ApplyTitleDefaults(GetTitleFontSize(), MakeBrush(GetTitleFontColor(), 255));
            }
            _editor.ResetUndoHistory();
            RenderCards();
            _startupContentInitialized = true;
        }
        finally
        {
            _suppressChange = false;
        }

        EnsurePersistedDisplayCycleModeRestored();
    }

    private void OpenReminderSettings()
    {
        var dialog = new ReminderSettingsWindow(_note)
        {
            Owner = this
        };

        var result = dialog.ShowDialog();
        if (Equals(dialog.Tag, "Test"))
        {
            FlashPanel();
            PlayReminderSound();
            MarkChanged();
            return;
        }

        if (result == true)
        {
            MarkChanged();
            UpdateAlarmButtonVisual();
            UpdateBackgroundTimerState();
        }
    }

    private bool HasBrowserRefreshWork()
    {
        return _note.Blocks.Any(x =>
            x.Type == NoteBlockType.Url &&
            x.BrowserRefreshMinutes > 0);
    }

    private void UpdateBackgroundTimerState()
    {
        if (_note.ReminderEnabled)
        {
            if (!_reminderTimer.IsEnabled) _reminderTimer.Start();
        }
        else
        {
            _reminderTimer.Stop();
        }

        if (HasBrowserRefreshWork())
        {
            if (!_browserRefreshTimer.IsEnabled) _browserRefreshTimer.Start();
        }
        else
        {
            _browserRefreshTimer.Stop();
        }
    }

    private void CheckReminder()
    {
        if (!_note.ReminderEnabled)
        {
            return;
        }

        var now = DateTime.Now;
        UpdateAlarmStatusLabel();
        var mode = string.IsNullOrWhiteSpace(_note.ReminderMode) ? "OneTime" : _note.ReminderMode;

        if (string.Equals(mode, "Daily", StringComparison.OrdinalIgnoreCase))
        {
            CheckDailyReminder(now);
            return;
        }

        if (string.Equals(mode, "HourlyMinute", StringComparison.OrdinalIgnoreCase))
        {
            CheckHourlyMinuteReminder(now);
            return;
        }

        CheckOneTimeOrTimerReminder(now);
    }

    private void CheckDailyReminder(DateTime now)
    {
        if (!TimeSpan.TryParse(_note.ReminderDailyTime, CultureInfo.InvariantCulture, out var dailyTime))
        {
            return;
        }

        var todayAt = now.Date + dailyTime;
        if (now < todayAt || now - todayAt > TimeSpan.FromMinutes(1))
        {
            return;
        }

        if (_note.ReminderLastFiredAt?.Date == now.Date)
        {
            return;
        }

        FireReminder(now);
    }

    private void CheckHourlyMinuteReminder(DateTime now)
    {
        var minute = Math.Clamp(_note.ReminderHourlyMinute, 0, 59);
        if (now.Minute != minute)
        {
            return;
        }

        if (!TimeSpan.TryParse(_note.ReminderActiveStartTime, CultureInfo.InvariantCulture, out var start))
        {
            start = new TimeSpan(9, 0, 0);
        }

        if (!TimeSpan.TryParse(_note.ReminderActiveEndTime, CultureInfo.InvariantCulture, out var end))
        {
            end = new TimeSpan(18, 0, 0);
        }

        if (!IsTimeOfDayInsideRange(now.TimeOfDay, start, end))
        {
            return;
        }

        var last = _note.ReminderLastFiredAt;
        if (last is not null &&
            last.Value.Date == now.Date &&
            last.Value.Hour == now.Hour &&
            last.Value.Minute == now.Minute)
        {
            return;
        }

        FireReminder(now);
    }

    private void CheckOneTimeOrTimerReminder(DateTime now)
    {
        if (_note.ReminderAt is not DateTime reminderAt)
        {
            return;
        }

        if (now < reminderAt)
        {
            return;
        }

        if (_note.ReminderLastFiredAt is not null && _note.ReminderLastFiredAt >= reminderAt)
        {
            return;
        }

        FireReminder(now);
        _note.ReminderEnabled = false;
        _reminderTimer.Stop();
        UpdateAlarmStatusLabel();
    }

    private static bool IsTimeOfDayInsideRange(TimeSpan current, TimeSpan start, TimeSpan end)
    {
        if (start <= end)
        {
            return current >= start && current <= end;
        }

        // 例: 22:00 ～ 05:00 のように日跨ぎの時間帯。
        return current >= start || current <= end;
    }

    private void FireReminder(DateTime firedAt)
    {
        _note.ReminderLastFiredAt = firedAt;
        Show();
        WindowState = WindowState.Normal;
        Topmost = true;
        Activate();
        Topmost = _note.Topmost;
        FlashPanel();
        PlayReminderSound();
        MarkChanged();
        UpdateAlarmButtonVisual();
        UpdateAlarmStatusLabel();
    }

    private void PlayReminderSound()
    {
        if (!_note.ReminderSoundEnabled)
        {
            return;
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(_note.ReminderSoundPath) && File.Exists(_note.ReminderSoundPath))
            {
                PlayReminderSoundFile(_note.ReminderSoundPath);
                return;
            }

            SystemSounds.Exclamation.Play();
        }
        catch
        {
            try
            {
                SystemSounds.Beep.Play();
            }
            catch
            {
            }
        }
    }

    private void PlayReminderSoundFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();

        if (ext == ".wav")
        {
            using var player = new SoundPlayer(path);
            player.Play();
            return;
        }

        _reminderMediaPlayer?.Close();
        _reminderMediaPlayer = new MediaPlayer();
        _reminderMediaPlayer.MediaEnded += (_, _) =>
        {
            _reminderMediaPlayer?.Close();
            _reminderMediaPlayer = null;
        };
        _reminderMediaPlayer.MediaFailed += (_, _) =>
        {
            _reminderMediaPlayer?.Close();
            _reminderMediaPlayer = null;
            try
            {
                SystemSounds.Beep.Play();
            }
            catch
            {
            }
        };

        _reminderMediaPlayer.Volume = 1.0;
        _reminderMediaPlayer.Open(new Uri(path, UriKind.Absolute));
        _reminderMediaPlayer.Play();
    }

    private void UpdateAlarmButtonVisual()
    {
        if (_alarmButton is null)
        {
            return;
        }

        _alarmButton.Content = _note.ReminderEnabled ? "⏰*" : "⏰";
        _alarmButton.ToolTip = _note.ReminderEnabled ? UiText.T("時刻指定アラーム: 有効", "Scheduled alarm: enabled") : UiText.T("時刻指定アラーム", "Scheduled alarm");
    }

    public string GetPlainSummary(int maxChars = 160)
    {
        var title = string.IsNullOrWhiteSpace(_note.TitleText) ? UiText.T("(タイトルなし)", "(No title)") : _note.TitleText.Trim();
        var body = (_note.Text ?? string.Empty).Replace("\r\n", " ").Replace("\n", " ").Trim();
        var media = _note.Blocks.Count > 0 ? " / " + UiText.AttachmentCount(_note.Blocks.Count) : string.Empty;
        var text = string.IsNullOrWhiteSpace(body) ? title + media : title + " - " + body + media;
        return text.Length > maxChars ? text[..maxChars] + "..." : text;
    }

    public void SetDesktopMultiSelection(bool selected)
    {
        if (_desktopMultiSelected == selected)
        {
            return;
        }

        _desktopMultiSelected = selected;
        if (selected)
        {
            // Multi-selection and thumbnail preview are mutually exclusive.  Leaving a pinned
            // preview alive while the note is selected can steal mouse input and makes a
            // selected note look as though it is not participating in arrange operations.
            HideThumbnailHoverPreview();
        }

        // Selection is only a border/effect decoration.  Do not call UpdateVisualMode() here:
        // it rebuilds all cards/media and made repeated region selection progressively heavy.
        ApplyDesktopSelectionDecoration();
    }

    public void ResetDesktopSelectionInteractionState(bool clearSelectionVisual)
    {
        _desktopSelectionClearPending = false;
        _dragCandidate = false;
        _dragMoved = false;
        if (clearSelectionVisual)
        {
            SetDesktopMultiSelection(false);
        }
    }

    private void ApplyDesktopSelectionDecoration()
    {
        if (_desktopMultiSelected)
        {
            _root.BorderThickness = new Thickness(3);
            _root.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(245, 255, 156, 32));
            _root.Effect = new DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 0,
                Opacity = 0.55,
                Color = WpfColor.FromRgb(255, 156, 32)
            };
            return;
        }

        // Restore only the visual properties overridden by the selection decoration.
        // Keep the rest of the note tree untouched so images/video/text are not re-rendered.
        var edit = true;
        var fillMediaMode = HasFillMediaBlock();
        var selectedForResize = edit || _isSelectedForResize;
        _root.BorderThickness = fillMediaMode ? new Thickness(1) : selectedForResize ? new Thickness(2) : new Thickness(0);
        _root.BorderBrush = edit
            ? new SolidColorBrush(WpfColor.FromArgb(210, 92, 82, 255))
            : selectedForResize
                ? new SolidColorBrush(WpfColor.FromArgb(150, 92, 132, 255))
                : WpfBrushes.Transparent;
        _root.Effect = edit
            ? new DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 4,
                Opacity = 0.28,
                Color = WpfColor.FromRgb(30, 26, 18)
            }
            : null;
    }

    public void FlashPaletteHighlight(int flashes = 3)
    {
        Show();
        WindowState = WindowState.Normal;

        var remaining = Math.Max(1, flashes) * 2;
        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(160)
        };

        timer.Tick += (_, _) =>
        {
            var on = remaining % 2 == 0;
            SetPaletteHighlight(on);
            remaining--;

            if (remaining <= 0)
            {
                timer.Stop();
                SetPaletteHighlight(false);
            }
        };

        timer.Start();
    }

    public void SetPaletteHoverHighlight(bool highlighted)
    {
        // ホーバー強調は表示中の付箋だけに適用し、表示状態・Z順・モデルを変更しない。
        if (highlighted)
        {
            if (!IsVisible || WindowState == WindowState.Minimized)
            {
                return;
            }

            _root.BorderThickness = new Thickness(3);
            _root.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(235, 255, 156, 32));
            _root.Effect = new DropShadowEffect
            {
                BlurRadius = 18,
                ShadowDepth = 0,
                Opacity = 0.65,
                Color = WpfColor.FromRgb(255, 156, 32)
            };
            return;
        }

        UpdateVisualMode();
    }

    public void SetPaletteHighlight(bool highlighted)
    {
        if (highlighted)
        {
            Show();
            var previousTopmost = Topmost;
            Topmost = true;
            Activate();
            Topmost = previousTopmost || _note.Topmost;
            _root.BorderThickness = new Thickness(3);
            _root.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(235, 255, 156, 32));
            _root.Effect = new DropShadowEffect
            {
                BlurRadius = 18,
                ShadowDepth = 0,
                Opacity = 0.65,
                Color = WpfColor.FromRgb(255, 156, 32)
            };
            return;
        }

        UpdateVisualMode();
    }

    public void PlaceBehindNormalWindows()
    {
        if (_note.Topmost)
        {
            return;
        }

        try
        {
            var handle = new WpfInteropWindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
            {
                SetWindowPos(handle, HwndBottom, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate | SwpNoOwnerZOrder);
            }
        }
        catch
        {
            // 背面配置に失敗しても付箋動作は継続。
        }
    }

    private static DependencyObject? GetParentDependencyObject(DependencyObject? source)
    {
        if (source is null)
        {
            return null;
        }

        if (source is ContentElement contentElement)
        {
            var contentParent = ContentOperations.GetParent(contentElement);
            if (contentParent is not null)
            {
                return contentParent;
            }

            if (contentElement is FrameworkContentElement frameworkContentElement)
            {
                return frameworkContentElement.Parent;
            }

            return null;
        }

        if (source is Visual || source is System.Windows.Media.Media3D.Visual3D)
        {
            return VisualTreeHelper.GetParent(source);
        }

        if (source is FrameworkElement frameworkElement)
        {
            return frameworkElement.Parent;
        }

        return null;
    }

    private bool IsMouseInsideTitleArea(DependencyObject? source)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, _titleViewer) || ReferenceEquals(source, _titleEditor))
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private bool IsMouseInsideBodyArea(DependencyObject? source)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, _viewer) || ReferenceEquals(source, _editor))
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private bool IsMouseInsideCardArea(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Border border && border.Tag is Guid)
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private bool IsMouseInsideTimestampArea(DependencyObject? source)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, _timestampLabel) || ReferenceEquals(source, _alarmStatusLabel))
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        UserInteracted?.Invoke(this, EventArgs.Empty);

        var modifiers = Keyboard.Modifiers;
        if ((modifiers & ModifierKeys.Control) != 0 && e.Key is Key.Z or Key.Y)
        {
            if (_layerMode == NoteLayerMode.Shape || _layerMode == NoteLayerMode.Image)
            {
                var changed = e.Key == Key.Z ? UndoOverlayEdit() : RedoOverlayEdit();
                if (changed) e.Handled = true;
                return;
            }

            if (_layerMode == NoteLayerMode.Text && _editor.IsKeyboardFocusWithin)
            {
                if (e.Key == Key.Z && _editor.CanUndo) _editor.Undo();
                else if (e.Key == Key.Y && _editor.CanRedo) _editor.Redo();
                e.Handled = true;
                return;
            }
        }

        if (modifiers == ModifierKeys.None && e.Key == Key.Delete && DeleteSelectedOverlay())
        {
            e.Handled = true;
            return;
        }
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.P)
        {
            var block = GetSelectedPlayableMediaBlock();
            if (block is not null) StartOrToggleStickyMediaPlayback(block, continuous: false);
            e.Handled = true;
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.A && !_note.IsEditMode)
        {
            var block = GetSelectedPlayableMediaBlock();
            if (block is not null) StartStickyMediaPlaylist(block);
            e.Handled = true;
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.O)
        {
            var block = GetCurrentCarouselMediaBlock();
            if (block is not null)
            {
                if (block.Type == NoteBlockType.Image)
                {
                    OpenImagePreviewExternally(block);
                }
                else
                {
                    TryOpenPreview(block);
                }
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.F5)
        {
            RefreshCurrentNoteContent();
            e.Handled = true;
        }
    }

    private static string NormalizeBrowserUrl(string source)
    {
        var text = (source ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        text = text.Replace("（元ファイルなし）", string.Empty, StringComparison.OrdinalIgnoreCase)
                   .Replace("(元ファイルなし)", string.Empty, StringComparison.OrdinalIgnoreCase)
                   .Trim();

        if (text.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text;
        }

        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
            (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
             uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
             uri.Scheme.Equals(Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase)))
        {
            return uri.AbsoluteUri;
        }

        return string.Empty;
    }

    private static bool IsHeavyInlineBrowserUrl(string source)
    {
        // v0.2.66: X/Twitter を含む特定ドメインの付箋内ブラウザ抑止は廃止。
        // WebView2プロセス増加対策は Navigate 重複抑制/自動サムネイル停止側で維持する。
        return false;
    }

    private void StopInlineBrowserForBlock(Guid blockId)
    {
        if (_inlinePreviewBlockId == blockId)
        {
            _inlinePreviewBlockId = null;
        }

        if (_inlineBrowsers.TryGetValue(blockId, out var browser))
        {
            try
            {
                DetachElementFromParent(browser);
            }
            catch
            {
            }

            try
            {
                browser.Dispose();
            }
            catch
            {
            }

            _inlineBrowsers.Remove(blockId);
        }

        _inlineBrowserNavigatedUrls.Remove(blockId);
        _inlineBrowserNavigationStarting.Remove(blockId);
        _browserRefreshStatusLabels.Remove(blockId);
        _browserZoomLabels.Remove(blockId);
        _browserColorSchemeLabels.Remove(blockId);
        _stickySaverNavigationHookedBlocks.Remove(blockId);
    }

    private static void DetachElementFromParent(UIElement element)
    {
        try
        {
            if (VisualTreeHelper.GetParent(element) is Panel panel)
            {
                panel.Children.Remove(element);
                return;
            }

            if (LogicalTreeHelper.GetParent(element) is Panel logicalPanel)
            {
                logicalPanel.Children.Remove(element);
                return;
            }

            if (LogicalTreeHelper.GetParent(element) is ContentControl contentControl &&
                ReferenceEquals(contentControl.Content, element))
            {
                contentControl.Content = null;
            }
        }
        catch
        {
        }
    }

    private async Task NavigateInlineBrowserAsync(WebView2 browser, NoteBlock block, bool force = false)
    {
        if (IsHeavyInlineBrowserUrl(block.Source))
        {
            StopInlineBrowserForBlock(block.Id);
            return;
        }

        var url = NormalizeBrowserUrl(block.Source);
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        if (!force &&
            _inlineBrowserNavigatedUrls.TryGetValue(block.Id, out var currentUrl) &&
            string.Equals(currentUrl, url, StringComparison.OrdinalIgnoreCase))
        {
            // 同じURLへ毎回NavigateするとWebView2側のプロセス/ロードが増えやすいので抑制。
            return;
        }

        if (!force && _inlineBrowserNavigationStarting.Contains(block.Id))
        {
            return;
        }

        _inlineBrowserNavigationStarting.Add(block.Id);
        var isInitialNavigation = !_inlineBrowserNavigatedUrls.ContainsKey(block.Id);
        var initialGateHeld = false;

        try
        {
            if (isInitialNavigation)
            {
                await BrowserInitialNavigationGate.WaitAsync();
                initialGateHeld = true;
            }

            await browser.EnsureCoreWebView2Async(await WebView2EnvironmentService.GetEnvironmentAsync());
            var core = browser.CoreWebView2;
            if (core == null)
            {
                return;
            }

            if (_stickySaverNavigationHookedBlocks.Add(block.Id))
            {
                core.NavigationStarting += async (_, e) =>
                {
                    await ApplyBrowserColorSchemeAsync(browser, block, e.Uri);
                };
                core.NavigationCompleted += async (_, _) =>
                {
                    await ApplyBrowserColorSchemeAsync(browser, block);
                    if (browser.Visibility != WpfVisibility.Visible)
                    {
                        browser.Visibility = WpfVisibility.Visible;
                    }
                    _ = ApplyStickySaverBrowserVisualAsync(browser, _stickySaverVisualLevel);
                    CaptureCurrentBrowserPageTitle(block, browser);
                };
                core.WebMessageReceived += (_, e) =>
                {
                    try
                    {
                        if (string.Equals(e.TryGetWebMessageAsString(), "MvSticky.UserInteracted", StringComparison.Ordinal))
                        {
                            UserInteracted?.Invoke(this, EventArgs.Empty);
                        }
                    }
                    catch
                    {
                    }
                };
                _ = core.AddScriptToExecuteOnDocumentCreatedAsync("""
                    (() => {
                      const notify = () => {
                        try { chrome.webview.postMessage('MvSticky.UserInteracted'); } catch (_) {}
                      };
                      window.addEventListener('pointerdown', notify, true);
                      window.addEventListener('wheel', notify, { capture: true, passive: true });
                      window.addEventListener('keydown', notify, true);
                    })();
                    """);
            }

            var browserExtensionInstalledNow = await BrowserExtensionRuntimeService.EnsureSavedExtensionsInstalledAsync(core.Profile);
            await ApplyBrowserColorSchemeAsync(browser, block, url);
            try
            {
                browser.ZoomFactor = block.MediaZoom is >= 0.25 and <= 5.0 ? block.MediaZoom : 1.0;
            }
            catch
            {
            }

            var alreadyAtUrl = false;
            try
            {
                alreadyAtUrl = string.Equals(core.Source, url, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
            }

            if (force || !alreadyAtUrl)
            {
                core.Navigate(url);
            }
            else if (browserExtensionInstalledNow > 0)
            {
                core.Reload();
            }

            _inlineBrowserNavigatedUrls[block.Id] = url;
            block.BrowserLastRefreshAt = DateTime.Now;
            block.BrowserLastAutoRefreshSkippedAt = null;
            UpdateBrowserRefreshStatusLabel(block);
            _ = ApplyStickySaverBrowserVisualAsync(browser, _stickySaverVisualLevel);
            MarkChanged();
        }
        catch
        {
        }
        finally
        {
            if (initialGateHeld)
            {
                // Space first navigations slightly so browser renderer creation does not burst.
                try { await Task.Delay(BrowserInitialNavigationStagger); } catch { }
                BrowserInitialNavigationGate.Release();
            }
            _inlineBrowserNavigationStarting.Remove(block.Id);
        }
    }

    private async Task ApplyBrowserColorSchemeAsync(WebView2 browser, NoteBlock block, string? url = null)
    {
        try
        {
            var targetUrl = string.IsNullOrWhiteSpace(url) ? GetCurrentBrowserUrl(block) : url;
            await BrowserColorSchemeStore.ApplyAsync(browser, targetUrl);
            UpdateBrowserColorSchemeLabel(block, targetUrl);
        }
        catch
        {
        }
    }

    private void UpdateBrowserColorSchemeLabel(NoteBlock block, string? url = null)
    {
        if (!_browserColorSchemeLabels.TryGetValue(block.Id, out var label)) return;
        var currentUrl = string.IsNullOrWhiteSpace(url) ? GetCurrentBrowserUrl(block) : url;
        label.Text = BrowserColorSchemeStore.GetDisplayText(currentUrl, block.MediaFillNote);
        var host = BrowserColorSchemeStore.NormalizeHost(currentUrl);
        var siteMode = BrowserColorSchemeStore.GetSiteMode(currentUrl);
        label.ToolTip = siteMode.HasValue
            ? UiText.T($"WebView2配色: {siteMode.Value}（サイト別: {host}）", $"WebView2 color scheme: {siteMode.Value} (site override: {host})")
            : UiText.T($"WebView2配色: {BrowserColorSchemeStore.GetEffectiveMode(currentUrl)}（既定設定）", $"WebView2 color scheme: {BrowserColorSchemeStore.GetEffectiveMode(currentUrl)} (default)");
    }

    private async Task ApplyBrowserColorSchemeToOpenNotesAsync()
    {
        // A site/default setting also applies to other open notes. Applying the
        // media feature updates responsive pages without reloading their forms.
        foreach (var window in System.Windows.Application.Current.Windows.OfType<StickyNoteWindow>().ToArray())
        {
            foreach (var current in window._note.Blocks.Where(x => x.Type == NoteBlockType.Url).ToArray())
            {
                window.UpdateBrowserColorSchemeLabel(current);
                if (window._inlineBrowsers.TryGetValue(current.Id, out var browser) && browser.CoreWebView2 is not null)
                    await window.ApplyBrowserColorSchemeAsync(browser, current);
            }
        }
    }

    private void AddBrowserDarkModeMenu(WinFormsContextMenuStrip menu, NoteBlock block)
    {
        var url = GetCurrentBrowserUrl(block);
        var site = new WinFormsToolStripMenuItem(UiText.T("ダークモード（このサイト）", "Dark mode (this site)"));
        var defaults = new WinFormsToolStripMenuItem(UiText.T("ダークモード（既定）", "Dark mode (default)"));
        foreach (var mode in new[] { BrowserColorSchemeMode.Dark, BrowserColorSchemeMode.Light })
        {
            var label = mode == BrowserColorSchemeMode.Dark ? "On" : "Off";
            var item = CreateWinFormsMenuItem(label, () =>
            {
                if (BrowserColorSchemeStore.SetSiteMode(GetCurrentBrowserUrl(block), mode))
                    _ = ApplyBrowserColorSchemeToOpenNotesAsync();
            });
            item.Checked = BrowserColorSchemeStore.GetEffectiveMode(url) == mode;
            item.Enabled = !string.IsNullOrWhiteSpace(BrowserColorSchemeStore.NormalizeHost(url));
            site.DropDownItems.Add(item);
            var defaultItem = CreateWinFormsMenuItem(label, () =>
            {
                BrowserColorSchemeStore.SetDefaultMode(mode);
                _ = ApplyBrowserColorSchemeToOpenNotesAsync();
            });
            defaultItem.Checked = BrowserColorSchemeStore.GetDefaultMode() == mode;
            defaults.DropDownItems.Add(defaultItem);
        }
        site.DropDownItems.Add(new WinFormsToolStripSeparator());
        var reset = CreateWinFormsMenuItem(UiText.T("既定設定を使う", "Use default setting"), () =>
        {
            BrowserColorSchemeStore.RemoveSiteMode(GetCurrentBrowserUrl(block));
            _ = ApplyBrowserColorSchemeToOpenNotesAsync();
        });
        reset.Checked = !BrowserColorSchemeStore.GetSiteMode(url).HasValue;
        site.DropDownItems.Add(reset);
        menu.Items.Add(site);
        menu.Items.Add(defaults);
    }

    public void SetStickySaverVisualLevel(double level)
    {
        _stickySaverVisualLevel = Math.Clamp(level, 0.1, 1.0);
        ApplyEffectiveNoteOpacity();
    }

    private double GetManualOpacityLevel()
    {
        return _note.ManualOpacityPercent is >= 10 and <= 90
            ? _note.ManualOpacityPercent / 100.0
            : 1.0;
    }

    private void ApplyEffectiveNoteOpacity()
    {
        // Manual per-note opacity remains active even after Sticky Saver wakes the note.
        // While Sticky Saver is dimming, the lower of the two levels wins.
        var effective = Math.Clamp(Math.Min(GetManualOpacityLevel(), _stickySaverVisualLevel), 0.1, 1.0);
        try
        {
            Opacity = effective;
        }
        catch
        {
        }

        foreach (var browser in _inlineBrowsers.Values.ToArray())
        {
            _ = ApplyStickySaverBrowserVisualAsync(browser, effective);
        }
    }

    private static async Task ApplyStickySaverBrowserVisualAsync(WebView2 browser, double level)
    {
        try
        {
            if (browser.CoreWebView2 is null)
            {
                return;
            }

            var normalized = Math.Clamp(level, 0.1, 1.0);
            if (normalized >= 0.999)
            {
                await browser.CoreWebView2.ExecuteScriptAsync("""
                    (() => {
                      const root = document.documentElement;
                      if (!root) return;
                      root.style.removeProperty('filter');
                      root.style.removeProperty('opacity');
                      root.style.removeProperty('transition');
                    })();
                    """);
                return;
            }

            var brightness = Math.Clamp(0.18 + normalized * 0.82, 0.18, 1.0);
            var saturation = Math.Clamp(0.20 + normalized * 0.80, 0.20, 1.0);
            var opacity = Math.Clamp(0.35 + normalized * 0.65, 0.35, 1.0);
            var brightnessText = brightness.ToString("0.###", CultureInfo.InvariantCulture);
            var saturationText = saturation.ToString("0.###", CultureInfo.InvariantCulture);
            var opacityText = opacity.ToString("0.###", CultureInfo.InvariantCulture);
            var script = string.Concat(
                "(() => {",
                "const root = document.documentElement;",
                "if (!root) return;",
                "root.style.setProperty('transition', 'filter 280ms linear, opacity 280ms linear', 'important');",
                "root.style.setProperty('filter', 'brightness(", brightnessText, ") saturate(", saturationText, ")', 'important');",
                "root.style.setProperty('opacity', '", opacityText, "', 'important');",
                "})();");
            await browser.CoreWebView2.ExecuteScriptAsync(script);
        }
        catch
        {
        }
    }

    private void RefreshCurrentNoteContent()
    {
        FlushToModel();
        ApplyNoteTextStyle();
        UpdateTimestampLabel();
        UpdateAlarmStatusLabel();

        var targetUrl = _inlinePreviewBlockId is Guid activeId
            ? _note.Blocks.FirstOrDefault(x => x.Id == activeId && x.Type == NoteBlockType.Url)
            : null;
        targetUrl ??= GetPrimaryFillMediaBlock() is NoteBlock fillUrl && fillUrl.Type == NoteBlockType.Url
            ? fillUrl
            : _note.Blocks.FirstOrDefault(x => x.Type == NoteBlockType.Url);

        if (targetUrl is not null)
        {
            _ = ReloadBrowserContentAsync(targetUrl, forceNavigateIfNeeded: true);
        }
        else
        {
            // BitmapImage is created with OnLoad, so rebuilding cards reloads image,
            // video thumbnail, audio artwork and file-card presentation from disk.
            RenderCards();
            InvalidateMeasure();
            InvalidateVisual();
            UpdateLayout();
        }
    }

    private void RefreshInlineBrowserOrSelectedUrl()
    {
        if (_inlinePreviewBlockId is Guid id && _note.Blocks.FirstOrDefault(x => x.Id == id) is NoteBlock inlineBlock)
        {
            _ = ReloadBrowserContentAsync(inlineBlock, forceNavigateIfNeeded: true);
            return;
        }

        var targetUrl = GetPrimaryFillMediaBlock() is NoteBlock fillUrl && fillUrl.Type == NoteBlockType.Url
            ? fillUrl
            : _note.Blocks.FirstOrDefault(x => x.Type == NoteBlockType.Url);

        if (targetUrl is not null)
        {
            _ = ReloadBrowserContentAsync(targetUrl, forceNavigateIfNeeded: true);
        }
    }

    private async Task ReloadBrowserContentAsync(NoteBlock block, bool forceNavigateIfNeeded = false)
    {
        if (block.Type != NoteBlockType.Url)
        {
            return;
        }

        block.BrowserThumbnailMode = false;
        block.BrowserInlineMode = true;
        _inlinePreviewBlockId = block.Id;
        block.BrowserLastRefreshAt = DateTime.Now;

        try
        {
            if (_inlineBrowsers.TryGetValue(block.Id, out var browser))
            {
                await browser.EnsureCoreWebView2Async(await WebView2EnvironmentService.GetEnvironmentAsync());
                if (browser.CoreWebView2 is not null)
                {
                    await ApplyBrowserColorSchemeAsync(browser, block);
                    try
                    {
                        browser.ZoomFactor = block.MediaZoom is >= 0.25 and <= 5.0 ? block.MediaZoom : 1.0;
                    }
                    catch
                    {
                    }

                    var currentSource = string.Empty;
                    try { currentSource = browser.CoreWebView2.Source ?? string.Empty; } catch { }
                    browser.CoreWebView2.Reload();
                    if (!string.IsNullOrWhiteSpace(currentSource))
                    {
                        _inlineBrowserNavigatedUrls[block.Id] = currentSource;
                    }
                    block.BrowserLastRefreshAt = DateTime.Now;
                    block.BrowserLastAutoRefreshSkippedAt = null;
                    UpdateBrowserRefreshStatusLabel(block);
                    ForceWebView2Layout(browser);
                    _ = StabilizeInlineBrowserLayoutAsync(null, browser);
                }
                else if (forceNavigateIfNeeded)
                {
                    await NavigateInlineBrowserAsync(browser, block, force: true);
                }
            }
            else
            {
                // まだインラインWebView2が作られていない場合は、RenderCardsで生成してからNavigateする。
                RenderCards();
            }
        }
        catch
        {
            if (forceNavigateIfNeeded && _inlineBrowsers.TryGetValue(block.Id, out var browser))
            {
                try
                {
                    await NavigateInlineBrowserAsync(browser, block, force: true);
                }
                catch
                {
                }
            }
        }
        finally
        {
            UpdateBrowserZoomLabel(block);
            MarkChanged();
        }
    }

    private static void ForceWebView2Layout(WebView2 browser)
    {
        try
        {
            browser.InvalidateMeasure();
            browser.InvalidateArrange();
            browser.InvalidateVisual();
            browser.UpdateLayout();
        }
        catch
        {
        }
    }

    private void ResizeInlineBrowserToHost(Grid host, WebView2 browser)
    {
        try
        {
            var w = host.ActualWidth > 1 ? host.ActualWidth : browser.Width;
            var h = host.ActualHeight > 1 ? host.ActualHeight : browser.Height;
            browser.Width = Math.Max(1, w);
            browser.Height = Math.Max(1, h);
            ForceWebView2Layout(browser);
        }
        catch
        {
        }
    }

    private async Task StabilizeInlineBrowserLayoutAsync(Grid? host, WebView2 browser)
    {
        try
        {
            for (var i = 0; i < 3; i++)
            {
                await Task.Delay(i == 0 ? 60 : 180);
                await Dispatcher.InvokeAsync(() =>
                {
                    if (host is not null)
                    {
                        ResizeInlineBrowserToHost(host, browser);
                    }
                    else
                    {
                        ForceWebView2Layout(browser);
                    }
                }, DispatcherPriority.ApplicationIdle);
            }
        }
        catch
        {
        }
    }

    private async Task<bool> IsBrowserPlayingMediaAsync(WebView2 browser)
    {
        try
        {
            if (browser.CoreWebView2 is null)
            {
                return false;
            }

            var result = await browser.CoreWebView2.ExecuteScriptAsync("""
                (() => {
                    try {
                        const seen = new Set();
                        const media = [];
                        const scan = (root) => {
                            if (!root || seen.has(root)) return;
                            seen.add(root);
                            try {
                                root.querySelectorAll && root.querySelectorAll('video,audio').forEach(m => media.push(m));
                                root.querySelectorAll && root.querySelectorAll('*').forEach(el => {
                                    if (el.shadowRoot) scan(el.shadowRoot);
                                });
                            } catch(e) {}
                        };
                        scan(document);
                        const active = media.find(m =>
                            !m.paused &&
                            !m.ended &&
                            !m.seeking &&
                            m.readyState >= 2 &&
                            isFinite(m.currentTime || 0) &&
                            (isNaN(m.duration) || !isFinite(m.duration) || m.duration <= 0 || m.currentTime < m.duration)
                        );
                        if (!active) return { playing: false, count: media.length };
                        return {
                            playing: true,
                            count: media.length,
                            currentTime: Number(active.currentTime || 0),
                            duration: Number(isFinite(active.duration) ? active.duration : 0),
                            volume: Number(active.volume ?? 1),
                            muted: !!active.muted
                        };
                    } catch(e) {
                        return { playing: false, error: String(e) };
                    }
                })();
                """);

            var text = result?.Trim() ?? string.Empty;
            return text.Contains("\"playing\":true", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(text, "true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private void MarkBrowserAutoRefreshSkipped(NoteBlock block, DateTime now)
    {
        if (block.BrowserLastAutoRefreshSkippedAt is DateTime lastSkip &&
            now - lastSkip < TimeSpan.FromSeconds(20))
        {
            return;
        }

        block.BrowserLastAutoRefreshSkippedAt = now;
        UpdateBrowserRefreshStatusLabel(block);
        MarkChanged();
    }

    private static bool IsInsidePlaybackControl(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is FrameworkElement fe && string.Equals(fe.Tag as string, "MvStickyPlaybackControl", StringComparison.Ordinal))
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private void AttachMediaViewportHandlers(FrameworkElement element, NoteBlock block, bool isBrowser)
    {
        element.Focusable = true;
        _mediaViewportElements[block.Id] = element;

        if (isBrowser)
        {
            // WebView2の通常クリック/スクロール/入力を奪わない。
            // ブラウザ内ズームだけ Ctrl+ホイール で処理する。
            element.PreviewMouseWheel += (_, e) =>
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    AdjustBrowserZoom(block, element as WebView2, e.Delta);
                    e.Handled = true;
                }
            };

            // マウスの戻る/進むボタンをWebView2の履歴移動へ割り当てる。
            element.PreviewMouseDown += (_, e) =>
            {
                if (e.ChangedButton == MouseButton.XButton1)
                {
                    TryGoBackInlineBrowser(element as WebView2);
                    e.Handled = true;
                }
                else if (e.ChangedButton == MouseButton.XButton2)
                {
                    TryGoForwardInlineBrowser(element as WebView2);
                    e.Handled = true;
                }
            };

            return;
        }

        element.PreviewMouseWheel += (_, e) =>
        {
            if (IsInsidePlaybackControl(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                AdjustMediaZoom(block, element, e.Delta);
                e.Handled = true;
                return;
            }

            var step = Math.Max(36, Math.Abs(e.Delta) / 120.0 * 56.0);
            if (PanMediaViewport(block, element, 0, e.Delta > 0 ? step : -step))
            {
                e.Handled = true;
                return;
            }

            ScrollCardsByWheel(e.Delta);
            e.Handled = true;
        };

        element.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (IsInsidePlaybackControl(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (e.ClickCount >= 2)
            {
                HandleMediaDoubleClick(block);
                e.Handled = true;
                return;
            }

            _mediaPanBlock = block;
            _mediaPanElement = element;
            _mediaPanStart = e.GetPosition(this);
            _mediaPanMoved = false;
            _mediaPanStartOffsetX = block.MediaOffsetX;
            _mediaPanStartOffsetY = block.MediaOffsetY;
            element.CaptureMouse();
            element.Focus();
            e.Handled = true;
        };

        element.PreviewMouseMove += (_, e) =>
        {
            if (IsInsidePlaybackControl(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (_mediaPanBlock != block || _mediaPanElement != element || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var p = e.GetPosition(this);
            var dx = p.X - _mediaPanStart.X;
            var dy = p.Y - _mediaPanStart.Y;

            if (!_mediaPanMoved && Math.Abs(dx) < 5 && Math.Abs(dy) < 5)
            {
                return;
            }

            _mediaPanMoved = true;
            var (clampedX, clampedY) = ClampMediaViewportOffsets(block, element, _mediaPanStartOffsetX + dx, _mediaPanStartOffsetY + dy);
            block.MediaOffsetX = clampedX;
            block.MediaOffsetY = clampedY;
            ApplyMediaViewportTransform(element, block);
            MarkChanged();

            e.Handled = true;
        };

        element.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (IsInsidePlaybackControl(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (_mediaPanBlock == block)
            {
                try
                {
                    element.ReleaseMouseCapture();
                }
                catch
                {
                }

                var wasMoved = _mediaPanMoved;
                _mediaPanBlock = null;
                _mediaPanElement = null;
                _mediaPanMoved = false;

                if (wasMoved)
                {
                    MarkChanged();
                }
                else
                {
                    TryOpenPreview(block);
                }

                e.Handled = true;
            }
        };

        element.LostMouseCapture += (_, _) =>
        {
            if (_mediaPanBlock == block)
            {
                _mediaPanBlock = null;
                _mediaPanElement = null;
                _mediaPanMoved = false;
            }
        };
    }

    private void AdjustMediaZoom(NoteBlock block, FrameworkElement element, int wheelDelta)
    {
        var current = block.MediaZoom is >= 0.25 and <= 4.0 ? block.MediaZoom : 1.0;
        var factor = wheelDelta > 0 ? 1.15 : 1.0 / 1.15;
        block.MediaZoom = Math.Clamp(current * factor, 0.25, 4.0);
        var (clampedX, clampedY) = ClampMediaViewportOffsets(block, element, block.MediaOffsetX, block.MediaOffsetY);
        block.MediaOffsetX = clampedX;
        block.MediaOffsetY = clampedY;
        ApplyMediaViewportTransform(element, block);
        MarkChanged();
    }

    private void AdjustBrowserZoom(NoteBlock block, WebView2? browser, int wheelDelta)
    {
        var current = block.MediaZoom is >= 0.25 and <= 5.0 ? block.MediaZoom : 1.0;
        var factor = wheelDelta > 0 ? 1.10 : 1.0 / 1.10;
        block.MediaZoom = Math.Clamp(current * factor, 0.25, 5.0);

        if (browser is not null)
        {
            try
            {
                browser.ZoomFactor = block.MediaZoom;
            }
            catch
            {
            }
        }

        UpdateBrowserZoomLabel(block);
        MarkChanged();
    }

    private string GetBrowserZoomText(NoteBlock block)
    {
        var zoom = block.MediaZoom is >= 0.25 and <= 5.0 ? block.MediaZoom : 1.0;
        return $"{Math.Round(zoom * 100):0}%";
    }

    private void UpdateBrowserZoomLabel(NoteBlock block)
    {
        if (_browserZoomLabels.TryGetValue(block.Id, out var label))
        {
            label.Text = GetBrowserZoomText(block);
        }
    }

    private void UpdateBrowserZoomFromControl(NoteBlock block, WebView2 browser)
    {
        try
        {
            var zoom = browser.ZoomFactor;
            if (zoom >= 0.25 && zoom <= 5.0 && Math.Abs(block.MediaZoom - zoom) > 0.001)
            {
                block.MediaZoom = zoom;
                UpdateBrowserZoomLabel(block);
                MarkChanged();
            }
        }
        catch
        {
        }
    }

    private void ScrollCardsByWheel(int wheelDelta)
    {
        var amount = Math.Max(36, Math.Abs(wheelDelta) / 120.0 * 56.0);
        var next = wheelDelta > 0
            ? Math.Max(0, _cardsScroller.VerticalOffset - amount)
            : _cardsScroller.VerticalOffset + amount;
        _cardsScroller.ScrollToVerticalOffset(next);
    }

    private static FrameworkElement? FindClippedViewportAncestor(DependencyObject? origin)
    {
        while (origin is not null)
        {
            if (origin is FrameworkElement element && element.ClipToBounds && element.ActualWidth > 1 && element.ActualHeight > 1)
            {
                return element;
            }

            origin = GetParentDependencyObject(origin);
        }

        return null;
    }

    private (double X, double Y) ClampMediaViewportOffsets(NoteBlock block, FrameworkElement element, double desiredX, double desiredY)
    {
        try
        {
            var zoom = block.MediaZoom is >= 0.25 and <= 4.0 ? block.MediaZoom : 1.0;
            var elementWidth = element.ActualWidth > 1 ? element.ActualWidth : (double.IsNaN(element.Width) ? 0 : element.Width);
            var elementHeight = element.ActualHeight > 1 ? element.ActualHeight : (double.IsNaN(element.Height) ? 0 : element.Height);
            var viewport = FindClippedViewportAncestor(GetParentDependencyObject(element));
            var viewportWidth = viewport?.ActualWidth > 1 ? viewport.ActualWidth : elementWidth;
            var viewportHeight = viewport?.ActualHeight > 1 ? viewport.ActualHeight : elementHeight;
            if (elementWidth <= 1 || elementHeight <= 1 || viewportWidth <= 1 || viewportHeight <= 1)
            {
                return (Math.Clamp(desiredX, -4000, 4000), Math.Clamp(desiredY, -4000, 4000));
            }

            var scaledWidth = elementWidth * zoom;
            var scaledHeight = elementHeight * zoom;
            var keepVisibleX = Math.Min(28.0, Math.Max(8.0, viewportWidth / 8.0));
            var keepVisibleY = Math.Min(28.0, Math.Max(8.0, viewportHeight / 8.0));
            var maxX = Math.Max(0, (scaledWidth + viewportWidth) / 2.0 - keepVisibleX);
            var maxY = Math.Max(0, (scaledHeight + viewportHeight) / 2.0 - keepVisibleY);
            return (Math.Clamp(desiredX, -maxX, maxX), Math.Clamp(desiredY, -maxY, maxY));
        }
        catch
        {
            return (Math.Clamp(desiredX, -4000, 4000), Math.Clamp(desiredY, -4000, 4000));
        }
    }

    private bool PanMediaViewport(NoteBlock block, FrameworkElement element, double deltaX, double deltaY)
    {
        var (clampedX, clampedY) = ClampMediaViewportOffsets(block, element, block.MediaOffsetX + deltaX, block.MediaOffsetY + deltaY);
        if (Math.Abs(clampedX - block.MediaOffsetX) < 0.01 && Math.Abs(clampedY - block.MediaOffsetY) < 0.01)
        {
            return false;
        }

        block.MediaOffsetX = clampedX;
        block.MediaOffsetY = clampedY;
        ApplyMediaViewportTransform(element, block);
        MarkChanged();
        return true;
    }

    private bool TryGetBlockFromVisual(DependencyObject? source, out NoteBlock? block)
    {
        while (source is not null)
        {
            if (source is Border border && border.Tag is Guid id)
            {
                block = _note.Blocks.FirstOrDefault(x => x.Id == id);
                return block is not null;
            }

            source = GetParentDependencyObject(source);
        }

        block = null;
        return false;
    }

    private bool IsInsideMediaViewportElement(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is FrameworkElement element && _mediaViewportElements.Values.Any(x => ReferenceEquals(x, element)))
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private bool HandleHorizontalTiltUnderMouse(int delta)
    {
        var hit = InputHitTest(Mouse.GetPosition(this)) as DependencyObject;
        if (!TryGetBlockFromVisual(hit, out var block) || block is null)
        {
            return false;
        }

        // Tilt wheels often emit a full 120-unit notch. Keep horizontal movement
        // deliberately slow so fine positioning remains possible.
        var amount = Math.Max(8, Math.Abs(delta) / 120.0 * 18.0);
        var signed = delta > 0 ? amount : -amount;

        if (block.Type == NoteBlockType.Url && _inlineBrowsers.TryGetValue(block.Id, out var browser) && block.BrowserInlineMode)
        {
            TryScrollInlineBrowser(browser, signed, 0);
            return true;
        }

        if (_mediaViewportElements.TryGetValue(block.Id, out var element))
        {
            return PanMediaViewport(block, element, signed, 0);
        }

        return false;
    }

    private static bool TryGoBackInlineBrowser(WebView2? browser)
    {
        if (browser?.CoreWebView2 is null)
        {
            return false;
        }

        try
        {
            if (!browser.CoreWebView2.CanGoBack)
            {
                return false;
            }

            browser.CoreWebView2.GoBack();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryGoForwardInlineBrowser(WebView2? browser)
    {
        if (browser?.CoreWebView2 is null)
        {
            return false;
        }

        try
        {
            if (!browser.CoreWebView2.CanGoForward)
            {
                return false;
            }

            browser.CoreWebView2.GoForward();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private bool TryHandleInlineBrowserMouseHistory(MouseButton changedButton, DependencyObject? source)
    {
        if (changedButton != MouseButton.XButton1 && changedButton != MouseButton.XButton2)
        {
            return false;
        }

        if (_inlinePreviewBlockId is not Guid blockId || !_inlineBrowsers.TryGetValue(blockId, out var browser))
        {
            return false;
        }

        if (!IsMouseInsideInlineCard(source))
        {
            return false;
        }

        return changedButton == MouseButton.XButton1
            ? TryGoBackInlineBrowser(browser)
            : TryGoForwardInlineBrowser(browser);
    }

    private static void ApplyMediaViewportTransform(FrameworkElement element, NoteBlock block)
    {
        var zoom = block.MediaZoom is >= 0.25 and <= 4.0 ? block.MediaZoom : 1.0;
        var group = new TransformGroup();
        group.Children.Add(new ScaleTransform(zoom, zoom));
        group.Children.Add(new TranslateTransform(block.MediaOffsetX, block.MediaOffsetY));
        element.RenderTransformOrigin = new Point(0.5, 0.5);
        element.RenderTransform = group;
    }

    private static void ResetMediaViewport(NoteBlock block)
    {
        block.MediaZoom = 1.0;
        block.MediaOffsetX = 0;
        block.MediaOffsetY = 0;
    }

    private static void TryScrollInlineBrowser(WebView2 browser, double dx, double dy)
    {
        try
        {
            var script = FormattableString.Invariant($"window.scrollBy({dx:0.##}, {dy:0.##});");
            _ = browser.ExecuteScriptAsync(script);
        }
        catch
        {
        }
    }

    private void OnInlineBrowserPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F5)
        {
            return;
        }

        if (sender is WebView2 browser)
        {
            var blockId = _inlineBrowsers.FirstOrDefault(x => ReferenceEquals(x.Value, browser)).Key;
            if (blockId != Guid.Empty && _note.Blocks.FirstOrDefault(x => x.Id == blockId) is NoteBlock noteBlock)
            {
                _ = ReloadBrowserContentAsync(noteBlock, forceNavigateIfNeeded: true);
            }
        }

        e.Handled = true;
    }


    private WpfContextMenu BuildUnifiedEditorContextMenu()
    {
        return BuildUnifiedEditorFormattingMenu();
    }

    private void OnUnifiedEditorPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
        {
            // 通常ホイールはRichTextBox本来のスクロールへ任せる。
            return;
        }

        HandleUnifiedTextCtrlWheel(e);
    }

    private void HandleUnifiedTextCtrlWheel(MouseWheelEventArgs e)
    {
        e.Handled = true;
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            CycleEditorFontColor(e.Delta);
            return;
        }

        _pendingTextCtrlWheelDirection += e.Delta > 0 ? 1 : -1;
        _activityLog.Write("Info", "TextCtrlWheel", "Queued", _note.Id,
            detail: $"Delta={e.Delta}; Pending={_pendingTextCtrlWheelDirection}; Selection={_editor.HasSelection}; TextLength={_editor.Text.Length}");
        if (_textCtrlWheelPending)
        {
            return;
        }

        _textCtrlWheelPending = true;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(ApplyPendingTextCtrlWheel));
    }

    private void ApplyPendingTextCtrlWheel()
    {
        var direction = Math.Clamp(_pendingTextCtrlWheelDirection, -4, 4);
        _pendingTextCtrlWheelDirection = 0;
        _textCtrlWheelPending = false;
        if (direction == 0 || !_editor.IsVisible || _textCtrlWheelFormatting)
        {
            return;
        }

        var started = DateTime.UtcNow;
        try
        {
            _textCtrlWheelFormatting = true;
            _suppressChange = true;
            var fallback = _note.FontSize is >= 8 and <= 96 ? _note.FontSize : _editor.FontSize;
            var hadSelection = _editor.HasSelection;
            _activityLog.Write("Info", "TextCtrlWheel", "ApplyStart", _note.Id,
                detail: $"Direction={direction}; Selection={hadSelection}; Fallback={fallback:0.##}");

            var currentSize = _editor.GetSelectionOrBodyFontSize(fallback);
            var newSize = Math.Clamp(currentSize + direction, 8, 96);
            _editor.ApplySelectionOrBodyFontSize(newSize);
            if (!hadSelection)
            {
                _note.FontSize = Math.Clamp(newSize, 8, 72);
                _viewer.FontSize = _note.FontSize;
            }

            ScheduleTextCtrlWheelFormattingPersist();
            _activityLog.Write("Info", "TextCtrlWheel", "ApplySuccess", _note.Id,
                detail: $"NewSize={newSize:0.##}; ElapsedMs={(DateTime.UtcNow-started).TotalMilliseconds:0}");
        }
        catch (Exception ex)
        {
            _activityLog.Write("Error", "TextCtrlWheel", "ApplyFailed", _note.Id,
                errorCode: ex.GetType().Name, detail: ex.ToString());
        }
        finally
        {
            _suppressChange = false;
            _textCtrlWheelFormatting = false;
        }

        MarkChanged();
    }

    private void ScheduleTextCtrlWheelFormattingPersist()
    {
        _textCtrlWheelPersistTimer ??= new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(700)
        };
        _textCtrlWheelPersistTimer.Stop();
        _textCtrlWheelPersistTimer.Tick -= PersistTextCtrlWheelFormatting;
        _textCtrlWheelPersistTimer.Tick += PersistTextCtrlWheelFormatting;
        _textCtrlWheelPersistTimer.Start();
    }

    private void PersistTextCtrlWheelFormatting(object? sender, EventArgs e)
    {
        _textCtrlWheelPersistTimer?.Stop();
        try
        {
            _note.FormattedTextXamlPackage = _editor.SaveFormatting();
            _activityLog.Write("Info", "TextCtrlWheel", "PersistSuccess", _note.Id,
                detail: $"PackageLength={_note.FormattedTextXamlPackage?.Length ?? 0}");
            MarkChanged();
        }
        catch (Exception ex)
        {
            _activityLog.Write("Error", "TextCtrlWheel", "PersistFailed", _note.Id,
                errorCode: ex.GetType().Name, detail: ex.ToString());
        }
    }

    private void OnStickyPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt)
        {
            CycleNoteColor(e.Delta);
            e.Handled = true;
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
        {
            return;
        }

        var source = e.OriginalSource as DependencyObject;

        // PreviewMouseWheelは親Windowから先にトンネルする。
        // RichTextBox領域をここで先に処理し、従来のHandleBodyWheel/再描画へ流さない。
        if (IsMouseInsideBodyArea(source))
        {
            HandleUnifiedTextCtrlWheel(e);
            return;
        }

        // PreviewMouseWheel tunnels from the Window before the media element sees it.
        // Route Ctrl+wheel directly to the active media viewport so it never falls
        // through to card-font resizing.
        if (TryGetBlockFromVisual(source, out var mediaBlock) && mediaBlock is not null)
        {
            if (mediaBlock.Type != NoteBlockType.Url && _mediaViewportElements.TryGetValue(mediaBlock.Id, out var mediaElement))
            {
                AdjustMediaZoom(mediaBlock, mediaElement, e.Delta);
                e.Handled = true;
                return;
            }

            if (mediaBlock.Type == NoteBlockType.Url && _inlineBrowsers.TryGetValue(mediaBlock.Id, out var browser))
            {
                AdjustBrowserZoom(mediaBlock, browser, e.Delta);
                e.Handled = true;
                return;
            }
        }

        if (IsMouseInsideTimestampArea(source))
        {
            HandleTimestampWheel(e);
            return;
        }

        if (IsMouseInsideTitleArea(source))
        {
            HandleTitleWheel(e);
            return;
        }

        if (IsMouseInsideCardArea(source))
        {
            HandleCardWheel(e);
            return;
        }

        HandleBodyWheel(e);
    }

    private void HandleBodyWheel(MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            var current = Array.IndexOf(FontColorCycle, GetBodyFontColor());
            var next = current < 0 ? 0 : (current + (e.Delta > 0 ? 1 : FontColorCycle.Length - 1)) % FontColorCycle.Length;
            _note.FontColor = FontColorCycle[next];
            ApplyNoteTextStyle();
            RenderCards();
            MarkChanged();
            e.Handled = true;
            return;
        }

        _note.FontSize = Math.Clamp(GetBodyFontSize() + (e.Delta > 0 ? 1.0 : -1.0), 8, 72);
        ApplyNoteTextStyle();
        RenderCards();
        MarkChanged();
        e.Handled = true;
    }

    private void HandleTitleWheel(MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            var current = Array.FindIndex(FontColorCycle, x => string.Equals(x, GetTitleFontColor(), StringComparison.OrdinalIgnoreCase));
            var next = current < 0 ? 0 : (current + (e.Delta > 0 ? 1 : FontColorCycle.Length - 1)) % FontColorCycle.Length;
            _note.TitleFontColor = FontColorCycle[next];
            ApplyNoteTextStyle();
            MarkChanged();
            e.Handled = true;
            return;
        }

        _note.TitleFontSize = Math.Clamp(GetTitleFontSize() + (e.Delta > 0 ? 1.0 : -1.0), 8, 86);
        ApplyNoteTextStyle();
        MarkChanged();
        e.Handled = true;
    }

    private void HandleCardWheel(MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            var current = Array.FindIndex(FontColorCycle, x => string.Equals(x, GetCardFontColor(), StringComparison.OrdinalIgnoreCase));
            var next = current < 0 ? 0 : (current + (e.Delta > 0 ? 1 : FontColorCycle.Length - 1)) % FontColorCycle.Length;
            _note.CardFontColor = FontColorCycle[next];
            RenderCards();
            MarkChanged();
            e.Handled = true;
            return;
        }

        _note.CardFontSize = Math.Clamp(GetCardFontSize() + (e.Delta > 0 ? 1.0 : -1.0), 8, 56);
        RenderCards();
        MarkChanged();
        e.Handled = true;
    }

    private void HandleTimestampWheel(MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            CycleTimestampColor(e.Delta);
            e.Handled = true;
            return;
        }

        var current = _note.TimestampFontSize is >= 7 and <= 36 ? _note.TimestampFontSize : 10.8;
        _note.TimestampFontSize = Math.Clamp(current + (e.Delta > 0 ? 1.0 : -1.0), 7, 36);
        UpdateTimestampLabel();
        MarkChanged();
        e.Handled = true;
    }

    private void OnTimestampPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
        {
            return;
        }

        HandleTimestampWheel(e);
    }

    private void CycleTimestampColor(int wheelDelta)
    {
        var currentColor = GetTimestampFontColor();
        var current = Array.FindIndex(FontColorCycle, x => string.Equals(x, currentColor, StringComparison.OrdinalIgnoreCase));
        var next = current < 0
            ? 0
            : (current + (wheelDelta > 0 ? 1 : FontColorCycle.Length - 1)) % FontColorCycle.Length;

        _note.TimestampFontColor = FontColorCycle[next];
        UpdateTimestampLabel();
        MarkChanged();
    }

    private void CycleNoteColor(int wheelDelta)
    {
        var colors = RecentCustomNoteColors
            .Concat(PresetNoteColors)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (colors.Count == 0)
        {
            return;
        }

        var current = colors.FindIndex(x => string.Equals(x, _note.Color, StringComparison.OrdinalIgnoreCase));
        var next = current < 0
            ? 0
            : (current + (wheelDelta > 0 ? 1 : colors.Count - 1)) % colors.Count;

        _note.Color = colors[next];
        UpdateVisualMode();
        MarkChanged();
    }

    private async void FlashPanel()
    {
        var oldOpacity = _root.Opacity;
        for (var i = 0; i < 10; i++)
        {
            _root.Opacity = i % 2 == 0 ? 0.25 : oldOpacity;
            await System.Threading.Tasks.Task.Delay(500);
        }
        _root.Opacity = oldOpacity;
    }

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        UserInteracted?.Invoke(this, EventArgs.Empty);

        if (e.ChangedButton == MouseButton.Left)
        {
            // Selecting another sticky note must leave all other overlay-capable notes in
            // clean display mode. This intentionally runs on note clicks only, so popups,
            // color pickers and the shape-text dialog do not cancel the current edit mode.
            foreach (var other in System.Windows.Application.Current.Windows.OfType<StickyNoteWindow>())
            {
                if (!ReferenceEquals(other, this)) other.LeaveOverlayEditingForOtherNoteSelection();
            }
        }

        if ((e.ChangedButton == MouseButton.XButton1 || e.ChangedButton == MouseButton.XButton2) &&
            TryHandleInlineBrowserMouseHistory(e.ChangedButton, e.OriginalSource as DependencyObject))
        {
            e.Handled = true;
            return;
        }

        // A plain click on an unselected sticky is also the escape gesture for an existing
        // Ctrl/region multi-selection. Do this on Window.PreviewMouseDown because media/editor
        // children can consume the later MouseUp/MouseDown events. Never clear when clicking an
        // already-selected sticky: that click may be the start of a group drag.
        if (e.ChangedButton == MouseButton.Left &&
            (Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control &&
            !_desktopMultiSelected &&
            (SelectedNotesCountProvider?.Invoke() ?? 0) > 0)
        {
            DesktopSelectionClearRequested?.Invoke(this, EventArgs.Empty);
            _desktopSelectionClearPending = false;
            _dragCandidate = false;
            _dragMoved = false;
        }

        // Handle desktop multi-selection on the earliest Window preview event. Child editors,
        // images and media surfaces may consume MouseLeftButtonDown, so the bubbling handler
        // cannot be relied on for Ctrl+click. This also prevents header DragMove from winning
        // before the Ctrl selection gesture is processed.
        if (e.ChangedButton == MouseButton.Left &&
            (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            _desktopSelectionClearPending = false;
            _dragCandidate = false;
            _dragMoved = false;
            DesktopSelectionToggleRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
            return;
        }

        if (e.ChangedButton == MouseButton.Left)
        {
            // Delay normal-click clearing until mouse-up so a selected note can still begin a
            // group drag without losing the other selected notes.
            _desktopSelectionClearPending = true;
        }

        if (e.ChangedButton == MouseButton.Left && e.ClickCount >= 2 && TryToggleDisplayCycleFromTitleBar(e))
        {
            return;
        }

        if (e.ChangedButton == MouseButton.Left && TryBeginHeaderDrag(e))
        {
            return;
        }

        if (e.ChangedButton == MouseButton.Left && !_note.IsEditMode && !_isSelectedForResize)
        {
            _isSelectedForResize = true;
            UpdateVisualMode();
        }

        // v0.3.24: clicking outside a media card no longer stops playback.
        // Browser inline previews retain their own explicit close behavior.
    }

    private bool IsMouseInsideInlineCard(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Border border && border.Tag is Guid id && id == _inlinePreviewBlockId)
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private void StopInlinePreview(bool defer = false)
    {
        if (_inlinePreviewBlockId is null)
        {
            return;
        }

        StopMediaCarouselTimers();
        var blockId = _inlinePreviewBlockId.Value;
        _inlinePreviewBlockId = null;

        // WebView2 は通常のWPF要素ではなく内部HWNDを持つため、
        // インライン表示を閉じるだけで RenderCards() へ進むと、
        // 付箋外クリック/Deactivate直後に白いWebView2描画面だけが残ることがあります。
        // 表示モードへ戻す前に、対象URLのWebView2を明示的にDetach/Disposeします。
        StopInlineBrowserForBlock(blockId);

        if (defer)
        {
            _ = Dispatcher.BeginInvoke(new Action(RenderCards));
        }
        else
        {
            RenderCards();
        }
    }

    private void CloseInlineBrowsersExcept(Guid? keepBlockId = null)
    {
        foreach (var urlBlock in _note.Blocks.Where(x => x.Type == NoteBlockType.Url && x.Id != keepBlockId).ToList())
        {
            if (urlBlock.BrowserInlineMode || _inlineBrowsers.ContainsKey(urlBlock.Id))
            {
                urlBlock.BrowserInlineMode = false;
                StopInlineBrowserForBlock(urlBlock.Id);
            }
        }
    }

    private void CloseNonBrowserInlinePreview()
    {
        if (_inlinePreviewBlockId is Guid id &&
            _note.Blocks.FirstOrDefault(x => x.Id == id) is NoteBlock block &&
            block.Type != NoteBlockType.Url)
        {
            _inlinePreviewBlockId = null;
        }
    }

    private static bool IsTextInputElement(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is WpfTextBox || source is RichTextBox)
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private static bool IsInsideButtonElement(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is WpfButton)
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private static bool IsInteractiveHeaderElement(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is WpfButton || source is System.Windows.Controls.CheckBox || source is WpfTextBox || source is RichTextBox)
            {
                return true;
            }

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private bool TryToggleDisplayCycleFromTitleBar(MouseButtonEventArgs e)
    {
        if (IsInteractiveHeaderElement(e.OriginalSource as DependencyObject))
        {
            return false;
        }

        var point = e.GetPosition(_timestampGrid);
        if (point.X < 0 || point.Y < 0 || point.X > _timestampGrid.ActualWidth || point.Y > _timestampGrid.ActualHeight)
        {
            return false;
        }

        if (HasBrowserFrame())
        {
            // Browser notes behave like ordinary windows: title-bar double-click toggles
            // maximized/restored state instead of entering the note display-size cycle.
            if (_displayCycleMode != StickyDisplayCycleMode.Normal)
            {
                ApplyDisplayCycleMode(StickyDisplayCycleMode.Normal, persist: true);
            }
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            _desktopSelectionClearPending = false;
            _dragCandidate = false;
            _dragMoved = false;
            e.Handled = true;
            return true;
        }

        ToggleDisplayCycleMode();
        _desktopSelectionClearPending = false;
        _dragCandidate = false;
        _dragMoved = false;
        e.Handled = true;
        return true;
    }

    private void ToggleDisplayCycleMode()
    {
        switch (_displayCycleMode)
        {
            case StickyDisplayCycleMode.Normal:
                _normalDisplayBounds = new Rect(Left, Top, Width, Height);
                ApplyDisplayCycleMode(StickyDisplayCycleMode.DoubleSize, persist: true);
                break;

            case StickyDisplayCycleMode.DoubleSize:
                ApplyDisplayCycleMode(StickyDisplayCycleMode.Thumbnail, persist: true);
                break;

            default:
                ApplyDisplayCycleMode(StickyDisplayCycleMode.Normal, persist: true);
                break;
        }
    }


public void ToggleThumbnailDisplayFromPalette()
{
    if (HasBrowserFrame())
    {
        return;
    }

    if (_displayCycleMode == StickyDisplayCycleMode.Thumbnail)
    {
        ApplyDisplayCycleMode(StickyDisplayCycleMode.Normal, persist: true);
        return;
    }

    if (_displayCycleMode == StickyDisplayCycleMode.DoubleSize)
    {
        ApplyDisplayCycleMode(StickyDisplayCycleMode.Normal, persist: false);
    }
    else
    {
        _normalDisplayBounds = new Rect(Left, Top, Width, Height);
    }

    ApplyDisplayCycleMode(StickyDisplayCycleMode.Thumbnail, persist: true);
}

    private void EnsurePersistedDisplayCycleModeRestored()
    {
        if (_displayCycleRestoreApplied || !_startupContentInitialized)
        {
            return;
        }

        RestorePersistedDisplayCycleMode();
        _displayCycleRestoreApplied = true;
    }

    private void RestorePersistedDisplayCycleMode()
    {
        var saved = HasBrowserFrame() ? StickyDisplayCycleMode.Normal : _startupDisplayCycleMode;
        if (saved == StickyDisplayCycleMode.Normal)
        {
            _displayCycleMode = StickyDisplayCycleMode.Normal;
            return;
        }

        // _normalDisplayBounds was initialized from the stored normal Width/Height in the
        // constructor. Thumbnail capture must happen before shrinking the live window.
        ApplyDisplayCycleMode(saved, persist: false);
    }

    private static StickyDisplayCycleMode ParseDisplayCycleMode(string? value)
        => Enum.TryParse<StickyDisplayCycleMode>(value, ignoreCase: true, out var mode)
            ? mode
            : StickyDisplayCycleMode.Normal;

    private void ApplyDisplayCycleMode(StickyDisplayCycleMode mode, bool persist)
    {
        if (mode == StickyDisplayCycleMode.Normal)
        {
            _displayCycleMode = StickyDisplayCycleMode.Normal;
            _thumbnailImage.Visibility = WpfVisibility.Collapsed;
            _thumbnailMediaBadge.Visibility = WpfVisibility.Collapsed;
            _thumbnailImage.Source = null;
            _thumbnailSnapshot = null;
            _thumbnailHoverSnapshot = null;
            HideThumbnailHoverPreview();
            MinWidth = 180;
            MinHeight = 120;
            ResizeMode = WpfResizeMode.CanResizeWithGrip;
            _resizeGrip.Visibility = WpfVisibility.Visible;
            _leftResizeGrip.Visibility = WpfVisibility.Visible;
            _titleHost.Visibility = WpfVisibility.Visible;
            _alarmStatusLabel.Visibility = WpfVisibility.Visible;
            _alarmButton.Visibility = WpfVisibility.Visible;
            _hideButton.Visibility = WpfVisibility.Visible;
            _deleteButton.Visibility = WpfVisibility.Visible;
            ApplyTransientWindowBounds(Left, Top, _normalDisplayBounds.Width, _normalDisplayBounds.Height);
            RefreshDisplayCycleMediaLayout();
            UpdateTimestampLabel();
        }
        else if (mode == StickyDisplayCycleMode.DoubleSize)
        {
            _displayCycleMode = StickyDisplayCycleMode.DoubleSize;
            _thumbnailImage.Visibility = WpfVisibility.Collapsed;
            _thumbnailMediaBadge.Visibility = WpfVisibility.Collapsed;
            _thumbnailImage.Source = null;
            _thumbnailSnapshot = null;
            _thumbnailHoverSnapshot = null;
            HideThumbnailHoverPreview();
            MinWidth = 180;
            MinHeight = 120;
            ResizeMode = WpfResizeMode.CanResizeWithGrip;
            _resizeGrip.Visibility = WpfVisibility.Visible;
            _leftResizeGrip.Visibility = WpfVisibility.Visible;
            _titleHost.Visibility = WpfVisibility.Visible;
            _alarmStatusLabel.Visibility = WpfVisibility.Visible;
            _alarmButton.Visibility = WpfVisibility.Visible;
            _hideButton.Visibility = WpfVisibility.Visible;
            _deleteButton.Visibility = WpfVisibility.Visible;
            ApplyTransientWindowBounds(_normalDisplayBounds.Left, _normalDisplayBounds.Top, _normalDisplayBounds.Width * 2.0, _normalDisplayBounds.Height * 2.0);
            RefreshDisplayCycleMediaLayout();
            UpdateTimestampLabel();
        }
        else
        {
            _thumbnailHoverSnapshot = CaptureBodyGridBitmapSource();
            _thumbnailSnapshot = _thumbnailHoverSnapshot is null ? null : AutoCropThumbnailBitmap(_thumbnailHoverSnapshot) ?? _thumbnailHoverSnapshot;
            _displayCycleMode = StickyDisplayCycleMode.Thumbnail;
            ResizeMode = WpfResizeMode.NoResize;
            MinWidth = 96;
            MinHeight = 96;
            _resizeGrip.Visibility = WpfVisibility.Collapsed;
            _leftResizeGrip.Visibility = WpfVisibility.Collapsed;
            _titleHost.Visibility = WpfVisibility.Collapsed;
            _alarmStatusLabel.Visibility = WpfVisibility.Collapsed;
            _alarmButton.Visibility = WpfVisibility.Collapsed;
            _hideButton.Visibility = WpfVisibility.Collapsed;
            _deleteButton.Visibility = WpfVisibility.Collapsed;
            _thumbnailImage.Source = _thumbnailSnapshot;
            _thumbnailImage.Visibility = _thumbnailSnapshot is null ? WpfVisibility.Collapsed : WpfVisibility.Visible;
            UpdateThumbnailMediaBadge();
            ApplyTransientWindowBounds(_normalDisplayBounds.Left, _normalDisplayBounds.Top, 128, 128);
            UpdateTimestampLabel();
        }

        _note.DisplayCycleMode = _displayCycleMode.ToString();
        if (persist)
        {
            _displayCycleRestoreApplied = true;
            // Display-cycle changes are UI state, not note-content edits. Request a local save
            // without touching UpdatedAt or starting cloud synchronization.
            NoteChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void UpdateThumbnailMediaBadge()
    {
        if (_displayCycleMode != StickyDisplayCycleMode.Thumbnail || _thumbnailSnapshot is null)
        {
            _thumbnailMediaBadge.Visibility = WpfVisibility.Collapsed;
            return;
        }

        var block = GetCurrentCarouselMediaBlock() ?? _note.Blocks.FirstOrDefault();
        var icon = GetThumbnailMediaBadgeIcon(block);
        if (string.IsNullOrWhiteSpace(icon))
        {
            _thumbnailMediaBadge.Visibility = WpfVisibility.Collapsed;
            return;
        }

        if (_thumbnailMediaBadge.Child is TextBlock text)
        {
            text.Text = icon;
        }
        _thumbnailMediaBadge.ToolTip = icon switch
        {
            "🎬" => UiText.T("動画", "Video"),
            "🎵" => UiText.T("音楽", "Audio"),
            "🔗" => UiText.T("URLリンク", "URL link"),
            _ => null
        };
        _thumbnailMediaBadge.Visibility = WpfVisibility.Visible;
    }

    private static string GetThumbnailMediaBadgeIcon(NoteBlock? block)
    {
        if (block is null) return string.Empty;
        if (block.Type == NoteBlockType.Video) return "🎬";
        if (block.Type == NoteBlockType.Audio) return "🎵";
        if (block.Type == NoteBlockType.Url || (block.Type == NoteBlockType.Image && !string.IsNullOrWhiteSpace(block.LinkUrl))) return "🔗";
        return string.Empty;
    }

    private void ApplyTransientWindowBounds(double left, double top, double width, double height)
    {
        Left = left;
        Top = top;
        Width = Math.Max(MinWidth, width);
        Height = Math.Max(MinHeight, height);
    }

    private void RefreshDisplayCycleMediaLayout()
    {
        if (!IsLoaded)
        {
            return;
        }

        UpdateLayout();
        RenderCards();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (!IsLoaded) return;
            UpdateLayout();
            RenderCards();
        }));
    }


    public BitmapSource? GetPaletteThumbnailContentSnapshot()
    {
        if (_displayCycleMode != StickyDisplayCycleMode.Thumbnail || _thumbnailHoverSnapshot is null)
        {
            return null;
        }

        return _thumbnailHoverSnapshot;
    }

    private void OnThumbnailLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_desktopMultiSelected || (SelectedNotesCountProvider?.Invoke() ?? 0) > 0)
        {
            HideThumbnailHoverPreview();
            return;
        }

        if (_displayCycleMode != StickyDisplayCycleMode.Thumbnail || _thumbnailHoverSnapshot is null)
        {
            return;
        }

        var currentBlock = GetCurrentCarouselMediaBlock() ?? _note.Blocks.FirstOrDefault();

        // Thumbnail mode uses a captured Image instead of the original media element, so
        // media click contracts have to be forwarded explicitly. Audio keeps the thumbnail
        // visible while toggling the same persistent player used by normal/double-size notes.
        if (currentBlock?.Type == NoteBlockType.Audio)
        {
            HideThumbnailHoverPreview();
            if (e.ClickCount == 1)
            {
                StartOrToggleStickyMediaPlayback(currentBlock, continuous: false, preserveThumbnailDisplay: true);
            }

            // A second click belongs to the same double-click gesture. Do not immediately
            // toggle playback back to pause or pin the hover preview over the thumbnail.
            e.Handled = true;
            return;
        }

        // Video thumbnails behave like MvView's transient player: one click opens a separate
        // auto-playing preview window, another click closes it, and activating any other
        // window stops playback and closes the transient preview.
        if (currentBlock?.Type == NoteBlockType.Video)
        {
            HideThumbnailHoverPreview();
            if (e.ClickCount == 1)
            {
                if (TryResolveReadableMediaSource(currentBlock, out var videoPath, out var diagnostic))
                {
                    if (!PreviewWindow.ToggleThumbnailVideo(currentBlock, videoPath))
                    {
                        ShowMediaAccessError(new[] { $"{GetCarouselDisplayTitle(currentBlock)}: {diagnostic}" });
                    }
                }
                else
                {
                    ShowMediaAccessError(new[] { $"{GetCarouselDisplayTitle(currentBlock)}: {diagnostic}" });
                }
            }

            e.Handled = true;
            return;
        }

        // Linked images keep their established double-click contract (open LinkUrl). A plain
        // image now uses double-click to leave thumbnail mode and open MvSticky's inline image
        // preview, while single-click/hover still provides the lightweight enlarged snapshot.
        if (e.ClickCount >= 2 && currentBlock?.Type == NoteBlockType.Image)
        {
            HideThumbnailHoverPreview();
            if (TryGetImageLinkUrl(currentBlock, out _))
            {
                HandleMediaDoubleClick(currentBlock);
            }
            else
            {
                ApplyDisplayCycleMode(StickyDisplayCycleMode.Normal, persist: true);
                TryOpenPreview(currentBlock);
            }

            e.Handled = true;
            return;
        }

        // A click is an explicit preview request. Keep that preview open even when the popup
        // itself appears beneath the pointer and causes MouseLeave on the thumbnail image.
        // This also makes the first click of a double-click reliably show the preview.
        ShowThumbnailHoverPreview();
        _thumbnailPreviewPinnedByClick = _thumbnailHoverPreviewWindow is not null;
        PositionThumbnailHoverPreview();

        // Do not mark the event handled: normal note selection/drag processing must still work.
    }

    private void OnThumbnailMouseEnter(object sender, MouseEventArgs e)
    {
        if (_desktopMultiSelected || (SelectedNotesCountProvider?.Invoke() ?? 0) > 0)
        {
            HideThumbnailHoverPreview();
            return;
        }

        if (_displayCycleMode != StickyDisplayCycleMode.Thumbnail || _thumbnailHoverSnapshot is null)
        {
            return;
        }

        if (_thumbnailPreviewPinnedByClick && _thumbnailHoverPreviewWindow is not null)
        {
            PositionThumbnailHoverPreview();
            return;
        }

        ShowThumbnailHoverPreview();
        PositionThumbnailHoverPreview();
    }

    private void OnThumbnailMouseMove(object sender, MouseEventArgs e)
    {
        if (_desktopMultiSelected || (SelectedNotesCountProvider?.Invoke() ?? 0) > 0)
        {
            HideThumbnailHoverPreview();
            return;
        }

        if (_thumbnailHoverPreviewWindow is null)
        {
            return;
        }

        PositionThumbnailHoverPreview();
    }

    private void OnThumbnailMouseLeave(object sender, MouseEventArgs e)
    {
        if (!_thumbnailPreviewPinnedByClick)
        {
            HideThumbnailHoverPreview();
        }
    }

    private void ShowThumbnailHoverPreview()
    {
        HideThumbnailHoverPreview();
        if (_thumbnailHoverSnapshot is null)
        {
            return;
        }

        var settings = new SettingsStore().Load();
        if (!settings.ThumbnailHoverPreviewEnabled)
        {
            return;
        }

        var scale = Math.Clamp(settings.ThumbnailHoverScale, 0.25, 4.0);
        Brush noteBackground = new SolidColorBrush(Color.FromRgb(255, 252, 224));
        try
        {
            if (ColorConverter.ConvertFromString(_note.Color) is Color noteColor)
            {
                noteBackground = new SolidColorBrush(noteColor);
            }
        }
        catch
        {
            // Keep the light fallback background when an old/invalid color value is loaded.
        }

        _thumbnailHoverPreviewWindow = new ThumbnailHoverPreviewWindow(_thumbnailHoverSnapshot, scale, noteBackground);
        _thumbnailHoverPreviewWindow.Show();
    }

    private void PositionThumbnailHoverPreview()
    {
        var preview = _thumbnailHoverPreviewWindow;
        if (preview is null)
        {
            return;
        }

        var cursor = WinFormsCursor.Position;
        var cursorDip = PointFromScreen(new Point(cursor.X, cursor.Y));
        var screenX = Left + cursorDip.X;
        var screenY = Top + cursorDip.Y;

        var screen = System.Windows.Forms.Screen.FromPoint(cursor);
        var wa = screen.WorkingArea;
        var waTopLeftDip = PointFromScreen(new Point(wa.Left, wa.Top));
        var waBottomRightDip = PointFromScreen(new Point(wa.Right, wa.Bottom));
        var workLeft = Left + waTopLeftDip.X;
        var workTop = Top + waTopLeftDip.Y;
        var workRight = Left + waBottomRightDip.X;
        var workBottom = Top + waBottomRightDip.Y;

        const double offset = 18.0;
        var left = screenX + offset;
        var top = screenY + offset;
        if (left + preview.Width > workRight)
        {
            left = screenX - preview.Width - offset;
        }
        if (top + preview.Height > workBottom)
        {
            top = screenY - preview.Height - offset;
        }

        preview.Left = Math.Max(workLeft, Math.Min(left, workRight - preview.Width));
        preview.Top = Math.Max(workTop, Math.Min(top, workBottom - preview.Height));
    }

    private void HideThumbnailHoverPreview()
    {
        _thumbnailPreviewPinnedByClick = false;
        if (_thumbnailHoverPreviewWindow is null)
        {
            return;
        }

        try { _thumbnailHoverPreviewWindow.Close(); } catch { }
        _thumbnailHoverPreviewWindow = null;
    }

    private BitmapSource? CaptureThumbnailBodySnapshot()
    {
        var source = CaptureBodyGridBitmapSource();
        if (source is null || source.PixelWidth <= 0 || source.PixelHeight <= 0)
        {
            return null;
        }

        return AutoCropThumbnailBitmap(source) ?? source;
    }

    private BitmapSource? CaptureMediaFocusedThumbnailSnapshot()
    {
        var block = GetCurrentCarouselMediaBlock();
        if (block is null)
        {
            return null;
        }

        var visual = CreateMediaFocusedThumbnailVisual(block);
        if (visual is null)
        {
            return null;
        }

        try
        {
            visual.Measure(new Size(128, 128));
            visual.Arrange(new Rect(0, 0, 128, 128));
            visual.UpdateLayout();

            var bitmap = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private FrameworkElement? CreateMediaFocusedThumbnailVisual(NoteBlock block)
    {
        var mediaVisual = CreateStandaloneThumbnailMediaVisual(block);
        if (mediaVisual is null)
        {
            return null;
        }

        var root = new Grid
        {
            Width = 128,
            Height = 128,
            Background = MakeBrush(_note.Color, 255),
            ClipToBounds = true,
            SnapsToDevicePixels = true
        };

        root.Children.Add(mediaVisual);
        root.Children.Add(new Border
        {
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(210, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Background = WpfBrushes.Transparent
        });

        return root;
    }

    private FrameworkElement? CreateStandaloneThumbnailMediaVisual(NoteBlock block)
    {
        if (block.Type == NoteBlockType.Image && File.Exists(block.Source))
        {
            var imageSource = LoadBitmapSource(block.Source, 256);
            if (imageSource is not null)
            {
                return CreateThumbnailImageElement(imageSource);
            }
        }

        if (block.Type == NoteBlockType.Video)
        {
            var thumb = TryCreateShellThumbnailImage(block.Source, width: 256, height: 256);
            if (thumb is FrameworkElement element)
            {
                PrepareThumbnailFrameworkElement(element);
                return element;
            }
        }

        if (block.Type == NoteBlockType.Audio)
        {
            if (TryCreateAudioArtworkImage(block.Source) is FrameworkElement art)
            {
                PrepareThumbnailFrameworkElement(art);
                return art;
            }
        }

        if (block.Type == NoteBlockType.Url && !string.IsNullOrWhiteSpace(block.BrowserThumbnailPath) && File.Exists(block.BrowserThumbnailPath))
        {
            var imageSource = LoadBitmapSource(block.BrowserThumbnailPath, 256);
            if (imageSource is not null)
            {
                return CreateThumbnailImageElement(imageSource);
            }
        }

        return null;
    }

    private static FrameworkElement CreateThumbnailImageElement(ImageSource source)
    {
        return new WpfImage
        {
            Source = source,
            Stretch = Stretch.UniformToFill,
            HorizontalAlignment = WpfHorizontalAlignment.Stretch,
            VerticalAlignment = WpfVerticalAlignment.Stretch,
            ClipToBounds = true
        };
    }

    private static void PrepareThumbnailFrameworkElement(FrameworkElement element)
    {
        element.Width = 128;
        element.Height = 128;
        element.HorizontalAlignment = WpfHorizontalAlignment.Stretch;
        element.VerticalAlignment = WpfVerticalAlignment.Stretch;
        if (element is WpfImage image)
        {
            image.Stretch = Stretch.UniformToFill;
            image.ClipToBounds = true;
        }
    }

    private static BitmapSource? LoadBitmapSource(string path, int decodePixelWidth)
    {
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(path, UriKind.Absolute);
            bi.DecodePixelWidth = decodePixelWidth;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch
        {
            return null;
        }
    }

    private BitmapSource? CaptureBodyGridBitmapSource()
    {
        try
        {
            UpdateLayout();
            var width = Math.Max(1.0, _bodyGrid.ActualWidth);
            var height = Math.Max(1.0, _bodyGrid.ActualHeight);
            var dpi = VisualTreeHelper.GetDpi(this);
            var pixelWidth = Math.Max(1, (int)Math.Ceiling(width * dpi.DpiScaleX));
            var pixelHeight = Math.Max(1, (int)Math.Ceiling(height * dpi.DpiScaleY));
            var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            bitmap.Render(_bodyGrid);
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private static BitmapSource? AutoCropThumbnailBitmap(BitmapSource source)
    {
        try
        {
            var formatted = source.Format == PixelFormats.Bgra32
                ? source
                : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            if (formatted.CanFreeze && !formatted.IsFrozen)
            {
                formatted.Freeze();
            }

            var width = formatted.PixelWidth;
            var height = formatted.PixelHeight;
            if (width <= 8 || height <= 8)
            {
                return formatted;
            }

            var stride = width * 4;
            var pixels = new byte[stride * height];
            formatted.CopyPixels(pixels, stride, 0);

            static (double r, double g, double b) sample(byte[] data, int stride, int x, int y)
            {
                var idx = y * stride + x * 4;
                return (data[idx + 2], data[idx + 1], data[idx]);
            }

            var corners = new[]
            {
                sample(pixels, stride, 0, 0),
                sample(pixels, stride, Math.Max(0, width - 1), 0),
                sample(pixels, stride, 0, Math.Max(0, height - 1)),
                sample(pixels, stride, Math.Max(0, width - 1), Math.Max(0, height - 1))
            };
            var bgR = corners.Average(c => c.r);
            var bgG = corners.Average(c => c.g);
            var bgB = corners.Average(c => c.b);
            const double threshold = 26.0;

            var minX = width;
            var minY = height;
            var maxX = -1;
            var maxY = -1;

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var idx = y * stride + x * 4;
                    var b = pixels[idx];
                    var g = pixels[idx + 1];
                    var r = pixels[idx + 2];
                    var a = pixels[idx + 3];
                    if (a < 24)
                    {
                        continue;
                    }

                    var diff = Math.Abs(r - bgR) + Math.Abs(g - bgG) + Math.Abs(b - bgB);
                    if (diff < threshold)
                    {
                        continue;
                    }

                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
            }

            if (maxX < minX || maxY < minY)
            {
                return formatted;
            }

            var paddingX = Math.Max(6, width / 40);
            var paddingY = Math.Max(6, height / 40);
            minX = Math.Max(0, minX - paddingX);
            minY = Math.Max(0, minY - paddingY);
            maxX = Math.Min(width - 1, maxX + paddingX);
            maxY = Math.Min(height - 1, maxY + paddingY);

            var cropWidth = Math.Max(1, maxX - minX + 1);
            var cropHeight = Math.Max(1, maxY - minY + 1);

            if (cropWidth >= width - 2 && cropHeight >= height - 2)
            {
                return formatted;
            }

            var cropped = new CroppedBitmap(formatted, new Int32Rect(minX, minY, cropWidth, cropHeight));
            cropped.Freeze();
            return cropped;
        }
        catch
        {
            return source;
        }
    }

    private BitmapSource? CaptureThumbnailBodyVisualFallback()
    {
        return CaptureBodyGridBitmapSource();
    }

    private bool TryBeginHeaderDrag(MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || IsInteractiveHeaderElement(e.OriginalSource as DependencyObject))
        {
            return false;
        }

        var point = e.GetPosition(_timestampGrid);
        if (point.X < 0 || point.Y < 0 || point.X > _timestampGrid.ActualWidth || point.Y > _timestampGrid.ActualHeight)
        {
            return false;
        }

        _dragCandidate = false;
        _dragMoved = false;
        DesktopGroupDragStarted?.Invoke(this, EventArgs.Empty);
        var beforeLeft = Left;
        var beforeTop = Top;
        try
        {
            DragMove();
            if (Math.Abs(Left - beforeLeft) > 0.1 || Math.Abs(Top - beforeTop) > 0.1)
            {
                MarkChanged();
            }
            e.Handled = true;
            return true;
        }
        catch (InvalidOperationException)
        {
            _dragCandidate = false;
            _dragMoved = false;
            return false;
        }
        finally
        {
            DesktopGroupDragCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnStickyPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            return;
        }

        if (_desktopSelectionClearPending && !_dragMoved)
        {
            DesktopSelectionClearRequested?.Invoke(this, EventArgs.Empty);
            _desktopSelectionClearPending = false;
            _dragCandidate = false;
        }
    }

    private void OnStickyMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (IsOverlayInteractionSource(e.OriginalSource as DependencyObject))
        {
            _dragCandidate = false;
            return;
        }

        if (IsTextInputElement(e.OriginalSource as DependencyObject))
        {
            // Text selection/caret wins. The RichTextBox background margin remains a drag surface.
            if (!ReferenceEquals(e.OriginalSource, _editor) || _editor.Selection is { IsEmpty: false })
            {
                DesktopSelectionClearRequested?.Invoke(this, EventArgs.Empty);
                return;
            }
        }

        _desktopSelectionClearPending = true;
        _dragStart = e.GetPosition(this);
        _dragCandidate = true;
        _dragMoved = false;
    }

    private void OnStickyMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragCandidate || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var current = e.GetPosition(this);
        var dx = Math.Abs(current.X - _dragStart.X);
        var dy = Math.Abs(current.Y - _dragStart.Y);

        if (dx < 5 && dy < 5)
        {
            return;
        }

        _dragMoved = true;
        _dragCandidate = false;
        if (_desktopSelectionClearPending && !_desktopMultiSelected)
        {
            DesktopSelectionClearRequested?.Invoke(this, EventArgs.Empty);
        }
        _desktopSelectionClearPending = false;

        DesktopGroupDragStarted?.Invoke(this, EventArgs.Empty);
        try
        {
            DragMove();
            MarkChanged();
        }
        catch
        {
            // ドラッグ開始タイミングによって失敗する場合は無視。
        }
        finally
        {
            DesktopGroupDragCompleted?.Invoke(this, EventArgs.Empty);
        }

        e.Handled = true;
    }

    private void OnStickyMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_desktopSelectionClearPending && !_dragMoved)
        {
            DesktopSelectionClearRequested?.Invoke(this, EventArgs.Empty);
        }
        _desktopSelectionClearPending = false;
        _dragCandidate = false;
    }

    public void UpdateCloudSyncProgress(string state, int percent)
    {
        _note.CloudSyncState = state;
        _note.CloudSyncProgressPercent = Math.Max(0, Math.Min(100, percent));
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(() => UpdateCloudSyncStatusDisplay()); return; }
        UpdateCloudSyncStatusDisplay();
    }

    private void UpdateCloudSyncStatusDisplay()
    {
        if (_cloudSyncStatusLabel is null || _cloudSyncProgressBar is null) return;
        _cloudSyncStatusLabel.Text = _note.CloudSyncState switch
        {
            "Waiting" => UiText.T("同期待ち", "Waiting"),
            "Checking" => UiText.T("Drive接続確認中", "Checking Drive"),
            "Preparing" => UiText.T("転送準備中", "Preparing"),
            "Transferring" => UiText.T("転送中", "Transferring"),
            "Completed" => UiText.T("同期済", "Synced"),
            "UpdateWaiting" => UiText.T("更新待ち", "Update waiting"),
            "Deleting" or "DeleteWaiting" => UiText.T("削除中", "Deleting"),
            "ReconnectRequired" => UiText.T("Driveへ接続確認", "Reconnect Drive"),
            "SizeExceeded" => UiText.T("上限サイズ超過", "Size exceeded"),
            "Failed" => UiText.T("転送失敗", "Failed"),
            "Offline" => UiText.T("オフライン", "Offline"),
            "RetryWaiting" => UiText.T("再試行待ち", "Retry waiting"),
            "Paused" => UiText.T("一時停止", "Paused"),
            "Deleted" => UiText.T("同期対象外", "Not synced"),
            _ => _note.CloudSyncEnabled ? UiText.T("同期待ち", "Waiting") : string.Empty
        };
        var active = _note.CloudSyncState is "Transferring" or "Preparing" or "Checking";
        _cloudSyncProgressBar.Visibility = active ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _cloudSyncProgressBar.IsIndeterminate = active && _note.CloudSyncProgressPercent <= 0;
        _cloudSyncProgressBar.Value = _note.CloudSyncProgressPercent;
    }

    private UIElement BuildHeader()
    {
        _modeLabel = new TextBlock { Visibility = WpfVisibility.Collapsed };
        return new Grid { Height = 0, Visibility = WpfVisibility.Collapsed };
    }

    private WpfButton MakeHeaderButton(string text, string tooltip)
    {
        var button = new WpfButton
        {
            Content = text,
            Width = 22,
            Height = 18,
            Margin = new Thickness(2, 0, 0, 0),
            Padding = new Thickness(0),
            ToolTip = tooltip,
            FontSize = 11,
            Background = new SolidColorBrush(WpfColor.FromArgb(40, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(90, 60, 50, 25)),
            BorderThickness = new Thickness(1)
        };

        button.Style = CreateRoundedHeaderButtonStyle();
        return button;
    }

    private static System.Windows.Style CreateRoundedHeaderButtonStyle()
    {
        var template = new ControlTemplate(typeof(WpfButton));

        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, WpfHorizontalAlignment.Center);
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, WpfVerticalAlignment.Center);
        presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        border.AppendChild(presenter);

        template.VisualTree = border;

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(WpfColor.FromArgb(75, 255, 255, 255))));
        hover.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(WpfColor.FromArgb(150, 70, 80, 120))));
        template.Triggers.Add(hover);

        var pressed = new Trigger { Property = WpfButton.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(WpfColor.FromArgb(110, 255, 255, 255))));
        template.Triggers.Add(pressed);

        return new System.Windows.Style(typeof(WpfButton))
        {
            Setters =
            {
                new Setter(Control.TemplateProperty, template),
                new Setter(Control.FocusVisualStyleProperty, null)
            }
        };
    }

    private void OnTitleBarRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || IsInteractiveHeaderElement(e.OriginalSource as DependencyObject))
        {
            return;
        }

        ShowNoteContextMenuWinForms();
        e.Handled = true;
    }

    private void OnThumbnailRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_displayCycleMode != StickyDisplayCycleMode.Thumbnail)
        {
            return;
        }

        var block = GetThumbnailContextMediaBlock();
        if (block is not null)
        {
            ShowBlockContextMenuWinForms(block);
        }
        else
        {
            ShowNoteContextMenuWinForms();
        }

        e.Handled = true;
    }

    private NoteBlock? GetThumbnailContextMediaBlock()
    {
        var current = GetCurrentCarouselMediaBlock();
        if (current is not null)
        {
            return current;
        }

        return _note.Blocks.FirstOrDefault(x => x.Type is NoteBlockType.Audio or NoteBlockType.Video)
            ?? _note.Blocks.FirstOrDefault(x => x.Type == NoteBlockType.Image)
            ?? _note.Blocks.FirstOrDefault(x => x.Type is NoteBlockType.File or NoteBlockType.Url);
    }

    private void RestoreNormalDisplayForInlineMediaPlayback()
    {
        if (_displayCycleMode != StickyDisplayCycleMode.Thumbnail)
        {
            return;
        }

        ApplyDisplayCycleMode(StickyDisplayCycleMode.Normal, persist: true);
    }

    private void RefreshContextMenu()
    {
        // WinForms ContextMenuStripを右クリック時に動的生成するため、事前再構築は不要。
        ContextMenu = null;
    }

    private void OnStickyRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || IsOverlayInteractionSource(e.OriginalSource as DependencyObject))
        {
            return;
        }

        ShowNoteContextMenuWinForms();
        e.Handled = true;
    }

    private void ShowNoteContextMenuWinForms()
    {
        if ((SelectedNotesCountProvider?.Invoke() ?? 0) > 0)
        {
            ShowSelectedNotesContextMenuWinForms();
            return;
        }

        var menu = CreateDarkWinFormsMenu();
        AddWinFormsMenuTitle(menu, UiText.T("付箋メニュー", "Note menu"));
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add(CreateWinFormsMenuItem("全文コピー（Ctrl+A)", () =>
        {
            var text = string.Join(Environment.NewLine, new[]
            {
                _note.TitleText,
                _note.Text,
                string.Join(Environment.NewLine, _note.Blocks.Select(GetPreferredDisplaySource))
            }.Where(x => !string.IsNullOrWhiteSpace(x)));
            WpfClipboard.SetText(text);
        }));

        menu.Items.Add(CreateWinFormsMenuItem("選択をコピー（Ctrl+C)", () =>
        {
            var selected = _editor.IsVisible ? _editor.SelectedText : string.Empty;
            if (string.IsNullOrEmpty(selected) && _titleEditor.IsVisible)
            {
                selected = _titleEditor.SelectedText;
            }
            if (!string.IsNullOrEmpty(selected))
            {
                WpfClipboard.SetText(selected);
            }
        }));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("イメージとしてコピー", "Copy as image"), CopyNoteNormalViewAsImage));
        menu.Items.Add(CreateWinFormsMenuItem("貼付け（Ctrl+V)", PasteFromClipboard));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("Keepへ貼付け", "Paste to Keep"), PasteNoteToGoogleKeep));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("Gmailへ貼付け", "Paste to Gmail"), PasteNoteToMail));
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add(CreateWinFormsMenuItem("この付箋をキャプチャ（Ctrl+P)", CaptureThisNote));
        menu.Items.Add(new WinFormsToolStripSeparator());

        var topmost = CreateWinFormsMenuItem("常に前面", () =>
        {
            _note.Topmost = !_note.Topmost;
            Topmost = _note.Topmost;
            MarkChanged();
        });
        topmost.Checked = _note.Topmost;
        menu.Items.Add(topmost);

        var noteOpacityMenu = new WinFormsToolStripMenuItem(UiText.T("付箋透過度", "Note opacity"));
        AddWinFormsMenuTitle(noteOpacityMenu, UiText.T("付箋透過度", "Note opacity"));
        AddPerNoteOpacityItem(noteOpacityMenu, UiText.T("なし", "None"), 0);
        noteOpacityMenu.DropDownItems.Add(new WinFormsToolStripSeparator());
        for (var percent = 10; percent <= 90; percent += 10)
        {
            AddPerNoteOpacityItem(noteOpacityMenu, $"{percent}%", percent);
        }
        menu.Items.Add(noteOpacityMenu);

        var stickySaverDisabled = CreateWinFormsMenuItem("付箋セーバーを無効", () =>
        {
            _note.StickySaverDisabled = !_note.StickySaverDisabled;
            if (_note.StickySaverDisabled)
            {
                SetStickySaverVisualLevel(1.0);
            }
            else
            {
                UserInteracted?.Invoke(this, EventArgs.Empty);
            }
            MarkChanged();
        });
        stickySaverDisabled.Checked = _note.StickySaverDisabled;
        stickySaverDisabled.CheckOnClick = false;
        stickySaverDisabled.ToolTipText = UiText.T(
            "チェックすると、この付箋だけ付箋セーバーの対象外になります。",
            "When checked, this note is excluded from Sticky Saver.");
        menu.Items.Add(stickySaverDisabled);

        menu.Items.Add(CreateWinFormsMenuItem("この付箋を非表示", Hide));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("この付箋のコピーを作る", "Duplicate this note"), () => NoteDuplicateRequested?.Invoke(this, EventArgs.Empty)));
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add(CreateWinFormsMenuItem("添付元を開く", OpenAllExistingSources));
        menu.Items.Add(new WinFormsToolStripSeparator());

        var colors = new WinFormsToolStripMenuItem(UiText.T("付箋の色", "Note color"));
        BuildWinFormsNoteColorMenu(colors);
        menu.Items.Add(colors);

        var fontMenu = new WinFormsToolStripMenuItem(UiText.T("付箋のフォント", "Note font"));
        BuildWinFormsFontMenu(fontMenu);
        menu.Items.Add(fontMenu);
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("図形追加", "Add shape layer"), AddShapeLayer));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("イメージ追加", "Add image"), AddOverlayImage));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("ブラウザ枠を追加", "Add browser frame"), AddBrowserFrame));

        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(CreateWinFormsMenuItem("この付箋を削除", () => NoteDeleteRequested?.Invoke(this, EventArgs.Empty)));
        ShowDarkWinFormsMenu(menu);
    }

    private void ShowSelectedNotesContextMenuWinForms()
    {
        var menu = CreateDarkWinFormsMenu();
        AddWinFormsMenuTitle(menu, UiText.T("選択付箋", "Selected notes"));
        if ((SelectedNotesCountProvider?.Invoke() ?? 0) >= 2)
        {
            menu.Items.Add(CreateWinFormsMenuItem(UiText.T("グループトレイ（新規）", "Group tray (new)"), () => SelectedNotesCommandRequested?.Invoke("GroupTrayNew")));
            var addToTray = new WinFormsToolStripMenuItem(UiText.T("グループトレイ（追加）", "Group tray (add)"));
            var trays = SelectedNotesGroupTraysProvider?.Invoke() ?? Array.Empty<(Guid Id, string Title)>();
            foreach (var tray in trays)
            {
                var id = tray.Id;
                addToTray.DropDownItems.Add(CreateWinFormsMenuItem(tray.Title, () => SelectedNotesCommandRequested?.Invoke("GroupTrayAdd:" + id.ToString("D"))));
            }
            if (trays.Count == 0) addToTray.Enabled = false;
            menu.Items.Add(addToTray);
        }
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("グループ外す", "Remove from group"), () => SelectedNotesCommandRequested?.Invoke("GroupTrayRemove")));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("選択付箋を上端合わせ", "Align selected notes to top"), () => SelectedNotesCommandRequested?.Invoke("AlignTop")));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("選択付箋を左端合わせ", "Align selected notes to left"), () => SelectedNotesCommandRequested?.Invoke("AlignLeft")));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("選択付箋を右端合わせ", "Align selected notes to right"), () => SelectedNotesCommandRequested?.Invoke("AlignRight")));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("選択付箋を下端合わせ", "Align selected notes to bottom"), () => SelectedNotesCommandRequested?.Invoke("AlignBottom")));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("選択付箋幅合わせ", "Match selected note width"), () => SelectedNotesCommandRequested?.Invoke("MatchWidth")));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("選択付箋高さ合わせ", "Match selected note height"), () => SelectedNotesCommandRequested?.Invoke("MatchHeight")));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("均等割", "Distribute evenly"), () => SelectedNotesCommandRequested?.Invoke("Distribute")));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("左から寄せて整列", "Pack from left"), () => SelectedNotesCommandRequested?.Invoke("PackLeft")));
        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("上から寄せて整列", "Pack from top"), () => SelectedNotesCommandRequested?.Invoke("PackTop")));
        ShowDarkWinFormsMenu(menu);
    }

    private void AddPerNoteOpacityItem(WinFormsToolStripMenuItem parent, string label, int percent)
    {
        var item = CreateWinFormsMenuItem(label, () =>
        {
            _note.ManualOpacityPercent = percent;
            ApplyEffectiveNoteOpacity();
            MarkChanged();
        });
        item.Checked = _note.ManualOpacityPercent == percent;
        item.CheckOnClick = false;
        parent.DropDownItems.Add(item);
    }

    private void BuildWinFormsNoteColorMenu(WinFormsToolStripMenuItem parent)
    {
        AddWinFormsMenuTitle(parent, UiText.T("付箋の色", "Note color"));

        for (var i = 0; i < RecentCustomNoteColors.Count; i++)
        {
            var index = i;
            var color = RecentCustomNoteColors[i];
            var item = CreateWinFormsMenuItem("追加色 " + (i + 1) + "  " + color, () =>
            {
                _note.Color = color;
                UpdateVisualMode();
                MarkChanged();
            });
            item.Image = CreateWinFormsColorSwatch(color);
            item.MouseUp += (_, e) =>
            {
                if (e.Button == WinFormsMouseButtons.Right)
                {
                    ReplaceCustomColorSlot(index);
                }
            };
            parent.DropDownItems.Add(item);
        }

        if (RecentCustomNoteColors.Count > 0)
        {
            parent.DropDownItems.Add(new WinFormsToolStripSeparator());
        }

        AddWinFormsNoteColorItem(parent, "パステル黄色", "#FFFFF6A8");
        AddWinFormsNoteColorItem(parent, "パステルグリーン", "#FFD8FFB8");
        AddWinFormsNoteColorItem(parent, "パステルブルー", "#FFCDEBFF");
        AddWinFormsNoteColorItem(parent, "パステルピンク", "#FFFFD1EA");
        AddWinFormsNoteColorItem(parent, "パステルラベンダー", "#FFE7D5FF");
        AddWinFormsNoteColorItem(parent, "パステルピーチ", "#FFFFD8B8");
        AddWinFormsNoteColorItem(parent, "パステルミント", "#FFCFFFF1");
        AddWinFormsNoteColorItem(parent, "パステルクリーム", "#FFFFF1C6");

        parent.DropDownItems.Add(new WinFormsToolStripSeparator());
        parent.DropDownItems.Add(CreateWinFormsMenuItem("その他の色...", () =>
        {
            var picked = PickColor(_note.Color);
            if (picked is not null)
            {
                AddOrPromoteCustomColor(picked);
                _note.Color = picked;
                UpdateVisualMode();
                MarkChanged();
            }
        }));

        var opacityMenu = new WinFormsToolStripMenuItem(UiText.T("透明度", "Opacity"));
        foreach (var pair in new[] { ("100%", 1.0), ("90%", 0.9), ("80%", 0.8), ("70%", 0.7), ("60%", 0.6), ("50%", 0.5), ("35%", 0.35) })
        {
            opacityMenu.DropDownItems.Add(CreateWinFormsMenuItem(pair.Item1, () =>
            {
                _note.PanelOpacity = pair.Item2;
                UpdateVisualMode();
                MarkChanged();
            }));
        }
        parent.DropDownItems.Add(opacityMenu);
    }

    private void AddWinFormsNoteColorItem(WinFormsToolStripMenuItem parent, string label, string color)
    {
        var item = CreateWinFormsMenuItem(label, () =>
        {
            _note.Color = color;
            UpdateVisualMode();
            MarkChanged();
        });
        item.Image = CreateWinFormsColorSwatch(color);
        parent.DropDownItems.Add(item);
    }

    private void BuildWinFormsFontMenu(WinFormsToolStripMenuItem parent)
    {
        AddWinFormsMenuTitle(parent, UiText.T("フォント", "Font"));

        var familyMenu = new WinFormsToolStripMenuItem(UiText.T("フォントタイプ", "Font family"));
        AddWinFormsMenuTitle(familyMenu, UiText.T("フォントタイプ", "Font family"));
        foreach (var font in new[] { "Yu Gothic UI", "Meiryo", "Segoe UI", "Consolas", "Impact", "MS Gothic", "BIZ UDPGothic" })
        {
            var fontName = font;
            familyMenu.DropDownItems.Add(CreateWinFormsMenuItem(fontName, () =>
            {
                _note.FontFamily = fontName;
                ApplyNoteTextStyle();
                MarkChanged();
            }));
        }
        parent.DropDownItems.Add(familyMenu);

        var sizeMenu = new WinFormsToolStripMenuItem(UiText.T("フォントサイズ", "Font size"));
        AddWinFormsMenuTitle(sizeMenu, UiText.T("フォントサイズ", "Font size"));
        foreach (var size in new double[] { 10, 12, 14, 15, 16, 18, 20, 24, 28, 36 })
        {
            sizeMenu.DropDownItems.Add(CreateWinFormsMenuItem(size.ToString(CultureInfo.InvariantCulture), () =>
            {
                _note.FontSize = size;
                ApplyNoteTextStyle();
                MarkChanged();
            }));
        }
        parent.DropDownItems.Add(sizeMenu);

        var colorMenu = new WinFormsToolStripMenuItem(UiText.T("フォント色", "Font color"));
        AddWinFormsMenuTitle(colorMenu, UiText.T("フォント色", "Font color"));
        for (var i = 0; i < RecentCustomFontColors.Count; i++)
        {
            var index = i;
            var color = RecentCustomFontColors[i];
            var item = CreateWinFormsMenuItem("追加色 " + (i + 1) + "  " + color, () =>
            {
                _note.FontColor = color;
                ApplyNoteTextStyle();
                RenderCards();
                MarkChanged();
            });
            item.Image = CreateWinFormsColorSwatch(color);
            item.MouseUp += (_, e) =>
            {
                if (e.Button == WinFormsMouseButtons.Right)
                {
                    ReplaceCustomFontColorSlot(index);
                }
            };
            colorMenu.DropDownItems.Add(item);
        }

        if (RecentCustomFontColors.Count > 0)
        {
            colorMenu.DropDownItems.Add(new WinFormsToolStripSeparator());
        }

        AddWinFormsFontColorItem(colorMenu, "黒", "#FF000000");
        AddWinFormsFontColorItem(colorMenu, "青", "#FF0000FF");
        AddWinFormsFontColorItem(colorMenu, "赤", "#FFFF0000");
        AddWinFormsFontColorItem(colorMenu, "緑", "#FF00FF00");
        AddWinFormsFontColorItem(colorMenu, "水色", "#FF00FFFF");
        AddWinFormsFontColorItem(colorMenu, "黄色", "#FFFFFF00");
        AddWinFormsFontColorItem(colorMenu, "灰色", "#FF808080");
        AddWinFormsFontColorItem(colorMenu, "白", "#FFFFFFFF");

        colorMenu.DropDownItems.Add(new WinFormsToolStripSeparator());
        colorMenu.DropDownItems.Add(CreateWinFormsMenuItem("その他の色...", () =>
        {
            var picked = PickColor(GetBodyFontColor());
            if (picked is not null)
            {
                AddOrPromoteCustomFontColor(picked);
                _note.FontColor = picked;
                ApplyNoteTextStyle();
                RenderCards();
                MarkChanged();
            }
        }));

        parent.DropDownItems.Add(colorMenu);
    }

    private void AddWinFormsFontColorItem(WinFormsToolStripMenuItem parent, string label, string color)
    {
        var item = CreateWinFormsMenuItem(label, () =>
        {
            _note.FontColor = color;
            ApplyNoteTextStyle();
            RenderCards();
            MarkChanged();
        });
        item.Image = CreateWinFormsColorSwatch(color);
        parent.DropDownItems.Add(item);
    }

    private void ReloadInlineBrowser(NoteBlock block)
    {
        _ = ReloadBrowserContentAsync(block, forceNavigateIfNeeded: true);
    }

    private async Task CopyCurrentBrowserViewToNewNoteAsync(NoteBlock block)
    {
        if (block.Type != NoteBlockType.Url || IsHeavyInlineBrowserUrl(block.Source))
        {
            return;
        }

        block.BrowserThumbnailMode = false;
        block.BrowserInlineMode = true;
        _inlinePreviewBlockId = block.Id;

        if (!_inlineBrowsers.TryGetValue(block.Id, out var browser))
        {
            RenderCards();
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
            _inlineBrowsers.TryGetValue(block.Id, out browser);
        }

        if (browser is null)
        {
            return;
        }

        try
        {
            await browser.EnsureCoreWebView2Async(await WebView2EnvironmentService.GetEnvironmentAsync());

            Directory.CreateDirectory(MediaStorageService.MediaCopiesDirectory);
            var path = Path.Combine(
                MediaStorageService.MediaCopiesDirectory,
                "browser_capture_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + "_" + Guid.NewGuid().ToString("N")[..8] + ".png");

            await using (var stream = File.Create(path))
            {
                await browser.CoreWebView2.CapturePreviewAsync(
                    Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,
                    stream);
            }

            var sourceUrl = string.Empty;
            try
            {
                sourceUrl = browser.CoreWebView2.Source ?? string.Empty;
            }
            catch
            {
            }

            if (string.IsNullOrWhiteSpace(sourceUrl))
            {
                sourceUrl = block.Source;
            }

            var title = UiText.T("ブラウザキャプチャ", "Browser capture");
            try
            {
                if (Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri) && !string.IsNullOrWhiteSpace(uri.Host))
                {
                    title = uri.Host;
                }
            }
            catch
            {
            }

            BrowserImageCopyRequested?.Invoke(
                this,
                new BrowserImageCopyRequestedEventArgs(path, sourceUrl, title, Left, Top, ActualWidth, ActualHeight));
        }
        catch
        {
            // キャプチャに失敗した場合は何もしない。WebView2 Runtime/サイト保護/描画タイミングの影響を想定。
        }
    }

    private string BuildNoteTextForExternalPaste()
    {
        return string.Join(Environment.NewLine, new[]
        {
            _note.TitleText,
            _note.Text,
            string.Join(Environment.NewLine, _note.OverlayItems
                .Where(x => !string.IsNullOrWhiteSpace(x.Text))
                .Select(x => x.Text)),
            string.Join(Environment.NewLine, _note.Blocks.Select(GetPreferredDisplaySource))
        }.Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    private BitmapSource? CaptureNoteNormalViewBitmapSource()
    {
        var previousPanelVisibility = _layerModePanel.Visibility;
        try
        {
            // Capture the note exactly as a non-editing note: all content layers at 100%,
            // no layer toolbar or selection/editing chrome in the copied bitmap.
            EnterOverlayDisplayMode();
            _selectedOverlayId = null;
            _layerModePanel.Visibility = Visibility.Collapsed;
            UpdateLayout();
            Dispatcher.Invoke(() => { }, DispatcherPriority.Render);

            var handle = new WpfInteropWindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero || !GetWindowRect(handle, out var rect) || rect.Width <= 0 || rect.Height <= 0)
                return null;

            using var bitmap = new DrawingBitmap(rect.Width, rect.Height);
            using (var graphics = DrawingGraphics.FromImage(bitmap))
                graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, bitmap.Size);

            var hBitmap = bitmap.GetHbitmap();
            try
            {
                var source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                    hBitmap,
                    IntPtr.Zero,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally
            {
                DeleteObject(hBitmap);
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            // Focus loss intentionally leaves the note in normal display mode. Restore only the
            // toolbar visibility that belongs to that display state.
            _layerModePanel.Visibility = previousPanelVisibility == Visibility.Visible && _note.OverlayItems.Count > 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            UpdateLayout();
        }
    }

    private void CopyNoteNormalViewAsImage()
    {
        var source = CaptureNoteNormalViewBitmapSource();
        if (source is null) return;
        try { WpfClipboard.SetImage(source); } catch { }
    }

    private byte[]? CaptureNoteNormalViewPngBytes()
    {
        var source = CaptureNoteNormalViewBitmapSource();
        if (source is null) return null;
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            return stream.ToArray();
        }
        catch
        {
            return null;
        }
    }

    private async Task TryAutoPasteClipboardToForegroundAppAsync(int firstDelayMs = 2200)
    {
        try
        {
            await Task.Delay(firstDelayMs);
            System.Windows.Forms.SendKeys.SendWait("^v");
        }
        catch
        {
            // Keep the clipboard contents available so manual Ctrl+V still works.
        }
    }

    private void PasteNoteToGoogleKeep()
    {
        // Keep receives the current note as an image on the clipboard. After Keep is opened,
        // try a single delayed Ctrl+V so the user usually gets the image pasted automatically.
        CopyNoteNormalViewAsImage();

        try
        {
            Process.Start(new ProcessStartInfo("https://keep.google.com/") { UseShellExecute = true });
            _ = TryAutoPasteClipboardToForegroundAppAsync();
        }
        catch
        {
            // The bitmap remains on the clipboard so the user can open Keep manually and paste it.
        }
    }

    private async void PasteNoteToMail()
    {
        var gmail = new GmailDraftService();
        if (!gmail.HasGmailComposeAuthorization)
        {
            var choice = WpfMessageBox.Show(
                UiText.T(
                    "Gmailへ画像付き下書きを作成するには、現在のGoogle DriveアカウントへGmail下書き権限を追加する必要があります。\n\n" +
                    "Google Cloud側で次の準備をしてください。\n" +
                    "1. Gmail APIを有効化\n" +
                    "2. Google Auth Platform > Data Access で gmail.compose を追加\n\n" +
                    "［はい］Google Cloud設定ページを開く\n" +
                    "［いいえ］設定済みなので同じGoogleアカウントで再認証する\n" +
                    "［キャンセル］中止",
                    "To create a Gmail draft with the note image, Gmail draft permission must be added to the current Google Drive account.\n\n" +
                    "Prepare Google Cloud first:\n" +
                    "1. Enable the Gmail API\n" +
                    "2. Add gmail.compose under Google Auth Platform > Data Access\n\n" +
                    "Yes: open Google Cloud setup pages\n" +
                    "No: settings are ready; re-authorize the same Google account\n" +
                    "Cancel: stop"),
                UiText.T("Gmail権限の設定", "Gmail permission setup"),
                WpfMessageBoxButton.YesNoCancel,
                WpfMessageBoxImage.Information);

            if (choice == WpfMessageBoxResult.Cancel) return;
            if (choice == WpfMessageBoxResult.Yes)
            {
                OpenGmailCloudSetupPages();
                return;
            }

            try
            {
                await gmail.AuthorizeGmailAsync(CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                WpfMessageBox.Show(
                    UiText.T($"Gmail権限の再取得に失敗しました。\n\n{ex.Message}", $"Failed to re-authorize Gmail.\n\n{ex.Message}"),
                    "MvSticky",
                    WpfMessageBoxButton.OK,
                    WpfMessageBoxImage.Warning);
                return;
            }
        }

        var subject = string.IsNullOrWhiteSpace(_note.TitleText)
            ? UiText.T("MvSticky付箋", "MvSticky note")
            : _note.TitleText.Trim();
        var body = BuildNoteTextForExternalPaste();
        var hasVisualContent = _note.OverlayItems.Count > 0 || _note.Blocks.Any(x => x.Type == NoteBlockType.Image);
        byte[]? png = null;
        if (hasVisualContent)
        {
            png = CaptureNoteNormalViewPngBytes();
            if (png is null || png.Length == 0)
            {
                WpfMessageBox.Show(
                    UiText.T("付箋イメージを作成できませんでした。Gmail下書きは作成していません。", "Could not render the note image. No Gmail draft was created."),
                    "MvSticky",
                    WpfMessageBoxButton.OK,
                    WpfMessageBoxImage.Warning);
                return;
            }
        }

        try
        {
            await gmail.CreateDraftAsync(subject, body, png, CancellationToken.None);
            Process.Start(new ProcessStartInfo("https://mail.google.com/mail/u/0/#drafts") { UseShellExecute = true });
            WpfMessageBox.Show(
                hasVisualContent
                    ? UiText.T("Gmailに文章＋付箋イメージの下書きを作成しました。\n送信は行っていません。Gmailで内容を確認してください。", "Created a Gmail draft containing the text and note image.\nNothing was sent. Review it in Gmail.")
                    : UiText.T("Gmailに下書きを作成しました。\n送信は行っていません。Gmailで内容を確認してください。", "Created a Gmail draft.\nNothing was sent. Review it in Gmail."),
                "MvSticky",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Information);
        }
        catch (GmailApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden || ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            var choice = WpfMessageBox.Show(
                UiText.T(
                    "Gmail APIを利用できません。Google Cloud側でGmail APIまたはgmail.composeスコープが未設定の可能性があります。\n\nGoogle Cloud設定ページを開きますか？",
                    "Gmail API is unavailable. Gmail API or the gmail.compose scope may not be configured in Google Cloud.\n\nOpen the Google Cloud setup pages?"),
                UiText.T("Gmail API設定が必要です", "Gmail API setup required"),
                WpfMessageBoxButton.YesNo,
                WpfMessageBoxImage.Warning);
            if (choice == WpfMessageBoxResult.Yes) OpenGmailCloudSetupPages();
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Gmail下書き権限", StringComparison.Ordinal))
        {
            WpfMessageBox.Show(
                UiText.T("Gmail権限が確認できません。もう一度［Gmailへ貼付け］を選び、同じGoogleアカウントでGmail権限を再取得してください。", "Gmail permission could not be confirmed. Choose Paste to Gmail again and re-authorize Gmail for the same Google account."),
                "MvSticky",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(
                UiText.T($"Gmail下書きの作成に失敗しました。\n\n{ex.Message}", $"Failed to create the Gmail draft.\n\n{ex.Message}"),
                "MvSticky",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Error);
        }
    }

    private static void OpenGmailCloudSetupPages()
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://console.cloud.google.com/apis/library/gmail.googleapis.com") { UseShellExecute = true });
        }
        catch { }
        try
        {
            Process.Start(new ProcessStartInfo("https://console.cloud.google.com/auth/scopes") { UseShellExecute = true });
        }
        catch { }
    }

    private void CaptureThisNote()
    {
        try
        {
            var handle = new WpfInteropWindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero || !GetWindowRect(handle, out var rect) || rect.Width <= 0 || rect.Height <= 0)
            {
                MessageBox.Show(
                    UiText.T("付箋キャプチャに失敗しました。", "Failed to capture this note."),
                    "MvSticky",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var captureDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "MvSticky",
                "NoteCaptures");
            Directory.CreateDirectory(captureDir);

            var safeTitle = string.IsNullOrWhiteSpace(_note.TitleText) ? "note" : _note.TitleText.Trim();
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                safeTitle = safeTitle.Replace(c, '_');
            }

            if (safeTitle.Length > 32)
            {
                safeTitle = safeTitle[..32];
            }

            var path = Path.Combine(
                captureDir,
                "MvSticky_note_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + "_" + safeTitle + ".png");

            using (var bitmap = new DrawingBitmap(rect.Width, rect.Height))
            {
                using (var graphics = DrawingGraphics.FromImage(bitmap))
                {
                    graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, bitmap.Size);
                }

                bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);

                try
                {
                    var hBitmap = bitmap.GetHbitmap();
                    try
                    {
                        var source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                            hBitmap,
                            IntPtr.Zero,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        source.Freeze();

                        var data = new DataObject();
                        data.SetData(WpfDataFormats.Bitmap, source);
                        data.SetText(path);
                        WpfClipboard.SetDataObject(data, true);
                    }
                    finally
                    {
                        DeleteObject(hBitmap);
                    }
                }
                catch
                {
                    try { WpfClipboard.SetText(path); } catch { }
                }
            }

            MessageBox.Show(
                UiText.T("付箋をキャプチャしました。画像ファイルを保存し、パスをクリップボードへコピーしました。", "Captured this note. The image file was saved and its path was copied to the clipboard.") + Environment.NewLine + path,
                "MvSticky",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                UiText.T("付箋キャプチャに失敗しました。", "Failed to capture this note.") + Environment.NewLine + ex.Message,
                "MvSticky",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ShowBlockContextMenuWinForms(NoteBlock block)
    {
        var menu = CreateDarkWinFormsMenu();
        var fileSource = GetPreferredExistingSource(block);
        var fileExt = Path.GetExtension(fileSource ?? string.Empty).ToLowerInvariant();
        var isDocument = block.Type == NoteBlockType.File &&
            (fileExt == ".pdf" || fileExt == ".md" || fileExt == ".markdown");

        if (block.Type == NoteBlockType.Url && !IsHeavyInlineBrowserUrl(block.Source))
        {
            AddWinFormsMenuTitle(menu, UiText.T("URLメディア", "URL media"));
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem("ブラウザ更新（F5)", () => ReloadInlineBrowser(block)));
            AddBrowserDarkModeMenu(menu, block);

            var browserOpen = new WinFormsToolStripMenuItem(UiText.T("ブラウザで開く", "Open in browser"));
            browserOpen.DropDownItems.Add(CreateWinFormsMenuItem("Chrome", () => OpenUrlInSpecificBrowser(block, "chrome")));
            browserOpen.DropDownItems.Add(CreateWinFormsMenuItem("Edge", () => OpenUrlInSpecificBrowser(block, "edge")));
            browserOpen.DropDownItems.Add(CreateWinFormsMenuItem("FireFox", () => OpenUrlInSpecificBrowser(block, "firefox")));
            menu.Items.Add(browserOpen);
            menu.Items.Add(CreateWinFormsMenuItem("プレビュー／開く（Ctrl+O)", () => TryOpenPreview(block)));
            menu.Items.Add(new WinFormsToolStripSeparator());

            AddOpenSourceLocationMenuItems(menu, block);
            menu.Items.Add(new WinFormsToolStripSeparator());

            menu.Items.Add(CreateWinFormsMenuItem("新規付箋へ画像コピー（Ctrl+N)", () => _ = CopyCurrentBrowserViewToNewNoteAsync(block)));
            menu.Items.Add(CreateWinFormsMenuItem("メディアをコピー（Ctrl+C)", () => CopyBlockToClipboard(block, copyAsFileDrop: true)));
            menu.Items.Add(CreateWinFormsMenuItem("パス／URLをコピー（Ctrl+U)", () => CopyBlockToClipboard(block, copyAsFileDrop: false)));
            menu.Items.Add(new WinFormsToolStripSeparator());

            var refreshLabel = block.BrowserRefreshMinutes > 0
                ? $"ブラウザ定期更新 {block.BrowserRefreshMinutes} 分（Ctrl+W)"
                : "ブラウザ定期更新 30 分（Ctrl+W)";
            menu.Items.Add(CreateWinFormsMenuItem(refreshLabel, () => OpenBrowserRefreshSettings(block)));

            var timer = CreateWinFormsMenuItem("ブラウザタイマー更新（Ctrl+T)", () =>
            {
                block.BrowserShowTimer = !block.BrowserShowTimer;
                RenderCards();
                MarkChanged();
            });
            timer.Checked = block.BrowserShowTimer;
            menu.Items.Add(timer);
            menu.Items.Add(new WinFormsToolStripSeparator());

            AddFillNoteToggleMenuItem(menu, block);
            AddWinFormsMediaSizeSubmenu(menu, block, "表示メディアサイズ設定");
            menu.Items.Add(CreateWinFormsMenuItem("内部ブラウザ拡張機能を管理", () => OpenBrowserExtensionManager(block)));
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem("このメディアを削除（Ctrl+Del)", () => DeleteMediaBlock(block)));

            ShowDarkWinFormsMenu(menu);
            return;
        }

        if (block.Type == NoteBlockType.Audio || block.Type == NoteBlockType.Video)
        {
            AddWinFormsMenuTitle(menu, block.Type == NoteBlockType.Audio
                ? UiText.T("音楽メディア", "Audio media")
                : UiText.T("動画メディア", "Video media"));
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem(UiText.T("付箋内で再生（Ctrl+P)", "Play in note (Ctrl+P)"), () => StartOrToggleStickyMediaPlayback(block, continuous: false)));
            menu.Items.Add(CreateWinFormsMenuItem(UiText.T("付箋内メディアを連続再生（Ctrl+A)", "Play note media continuously (Ctrl+A)"), () => StartStickyMediaPlaylist(block)));
            menu.Items.Add(CreateWinFormsMenuItem(UiText.T("外部プレイヤーで開く", "Open in external player"), () => OpenBlockWithDefaultApp(block)));
            menu.Items.Add(CreateWinFormsMenuItem("プレビュー／開く（Ctrl+O)", () => OpenBlockWithDefaultApp(block)));
            menu.Items.Add(new WinFormsToolStripSeparator());

            menu.Items.Add(CreateWinFormsMenuItem("メディアをコピー（Ctrl+C)", () => CopyBlockToClipboard(block, copyAsFileDrop: true)));
            menu.Items.Add(CreateWinFormsMenuItem("パス／URLをコピー（Ctrl+U)", () => CopyBlockToClipboard(block, copyAsFileDrop: false)));
            AddOpenSourceLocationMenuItems(menu, block);
            menu.Items.Add(new WinFormsToolStripSeparator());

            AddFillNoteToggleMenuItem(menu, block);
            AddWinFormsMediaSizeSubmenu(menu, block, "表示メディアサイズ設定");
            menu.Items.Add(CreateWinFormsMenuItem("内部ブラウザ拡張機能を管理", () => OpenBrowserExtensionManager(block)));
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem("このメディアを削除（Ctrl+Del)", () => DeleteMediaBlock(block)));

            ShowDarkWinFormsMenu(menu);
            return;
        }

        if (block.Type == NoteBlockType.Image)
        {
            AddWinFormsMenuTitle(menu, UiText.T("画像メディア", "Image media"));
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem("プレビュー／開く（Ctrl+O)", () => OpenImagePreviewExternally(block)));

            var ocrMenu = new WinFormsToolStripMenuItem(UiText.T("OCR", "OCR"));
            ocrMenu.DropDownItems.Add(CreateWinFormsMenuItem("OCRしてクリップボードへコピー", () => _ = OcrImageToClipboardAsync(block)));
            ocrMenu.DropDownItems.Add(CreateWinFormsMenuItem("OCR結果を表示", () => _ = ShowImageOcrResultAsync(block)));
            ocrMenu.DropDownItems.Add(CreateWinFormsMenuItem("OCR設定／Install確認", ShowOcrSettings));
            menu.Items.Add(ocrMenu);
            menu.Items.Add(new WinFormsToolStripSeparator());

            menu.Items.Add(CreateWinFormsMenuItem("メディアをコピー（Ctrl+C)", () => CopyBlockToClipboard(block, copyAsFileDrop: true)));
            menu.Items.Add(CreateWinFormsMenuItem("パス／URLをコピー（Ctrl+U)", () => CopyBlockToClipboard(block, copyAsFileDrop: false)));
            AddOpenSourceLocationMenuItems(menu, block);
            menu.Items.Add(new WinFormsToolStripSeparator());

            AddFillNoteToggleMenuItem(menu, block);
            AddWinFormsMediaSizeSubmenu(menu, block, "表示メディアサイズ設定");
            menu.Items.Add(CreateWinFormsMenuItem("内部ブラウザ拡張機能を管理", () => OpenBrowserExtensionManager(block)));
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem(UiText.T("図形編集モード", "Overlay edit mode"), () => EnableOverlayEditingFromImageBlock(block)));
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem("このメディアを削除（Ctrl+Del)", () => DeleteMediaBlock(block)));

            ShowDarkWinFormsMenu(menu);
            return;
        }

        if (isDocument)
        {
            AddWinFormsMenuTitle(menu, UiText.T("MD／PDFメディア", "MD / PDF media"));
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem("プレビュー／開く（Ctrl+O)", () => TryOpenPreview(block)));
            menu.Items.Add(CreateWinFormsMenuItem("ページ毎に画像表示", () => _ = ShowDocumentPagesAsync(block)));
            menu.Items.Add(new WinFormsToolStripSeparator());

            menu.Items.Add(CreateWinFormsMenuItem("メディアをコピー（Ctrl+C)", () => CopyBlockToClipboard(block, copyAsFileDrop: true)));
            menu.Items.Add(CreateWinFormsMenuItem("パス／URLをコピー（Ctrl+U)", () => CopyBlockToClipboard(block, copyAsFileDrop: false)));
            AddOpenSourceLocationMenuItems(menu, block);
            menu.Items.Add(new WinFormsToolStripSeparator());

            AddFillNoteToggleMenuItem(menu, block);
            AddWinFormsMediaSizeSubmenu(menu, block, "表示メディアサイズ設定");
            menu.Items.Add(CreateWinFormsMenuItem("内部ブラウザ拡張機能を管理", () => OpenBrowserExtensionManager(block)));
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem("このメディアを削除（Ctrl+Del)", () => DeleteMediaBlock(block)));

            ShowDarkWinFormsMenu(menu);
            return;
        }

        AddWinFormsMenuTitle(menu, UiText.T("メディア", "Media"));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(CreateWinFormsMenuItem("プレビュー／開く（Ctrl+O)", () => TryOpenPreview(block)));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(CreateWinFormsMenuItem("メディアをコピー（Ctrl+C)", () => CopyBlockToClipboard(block, copyAsFileDrop: true)));
        menu.Items.Add(CreateWinFormsMenuItem("パス／URLをコピー（Ctrl+U)", () => CopyBlockToClipboard(block, copyAsFileDrop: false)));
        AddOpenSourceLocationMenuItems(menu, block);
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add(CreateWinFormsMenuItem("このメディアを削除（Ctrl+Del)", () => DeleteMediaBlock(block)));
        ShowDarkWinFormsMenu(menu);
    }

    private void AddFillNoteToggleMenuItem(WinFormsContextMenuStrip menu, NoteBlock block)
    {
        var label = block.MediaFillNote
            ? "付箋内メディア全表示切替（枠内表示）（Ctrl+X)"
            : "付箋内メディア全表示切替（Ctrl+X)";
        menu.Items.Add(CreateWinFormsMenuItem(label, () =>
        {
            block.MediaFillNote = !block.MediaFillNote;
            RenderCards();
            MarkChanged();
        }));
    }

    private static Size GetDocumentPageMediaSize(string imagePath, double preferredWidth)
    {
        const double defaultWidth = 430;
        const double minWidth = 280;
        const double maxWidth = 760;
        const double minHeight = 240;
        const double maxHeight = 980;

        var width = preferredWidth > 0
            ? Math.Clamp(preferredWidth, minWidth, maxWidth)
            : defaultWidth;

        try
        {
            using var stream = File.OpenRead(imagePath);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames.FirstOrDefault();
            if (frame is not null && frame.PixelWidth > 0 && frame.PixelHeight > 0)
            {
                var height = width * frame.PixelHeight / frame.PixelWidth;
                return new Size(width, Math.Clamp(height, minHeight, maxHeight));
            }
        }
        catch
        {
            // 画像寸法を取得できない場合はA4相当の比率へフォールバック。
        }

        return new Size(width, Math.Clamp(width * 1.414, minHeight, maxHeight));
    }

    private async Task ShowDocumentPagesAsync(NoteBlock block)
    {
        var source = GetPreferredExistingSource(block);
        if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
        {
            MessageBox.Show(UiText.T("ファイルが見つかりません。", "File not found."), "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var window = new DocumentPageGalleryWindow(source)
            {
                Owner = this
            };
            window.Show();

            var result = await DocumentPageImageService.CreatePageImagesAsync(source);
            var added = 0;
            for (var i = 0; i < result.PageImagePaths.Count; i++)
            {
                var pagePath = result.PageImagePaths[i];
                var marker = source + "#page=" + (i + 1).ToString(CultureInfo.InvariantCulture);
                var exists = _note.Blocks.Any(x =>
                    x.Type == NoteBlockType.Image &&
                    string.Equals(x.OriginalSource, marker, StringComparison.OrdinalIgnoreCase));
                if (exists) continue;

                var pageSize = GetDocumentPageMediaSize(pagePath, block.MediaWidth);
                _note.Blocks.Add(new NoteBlock
                {
                    Type = NoteBlockType.Image,
                    Source = pagePath,
                    OriginalSource = marker,
                    Title = $"{Path.GetFileName(source)} - {UiText.T("ページ", "Page")} {i + 1}",
                    // 元のMD/PDFカードの高さを引き継ぐと、縦長ページが巨大な枠の中央へ寄ってしまう。
                    // 生成画像自身の縦横比から文書ページ用の表示サイズを決める。
                    MediaWidth = pageSize.Width,
                    MediaHeight = pageSize.Height,
                    MediaZoom = 1.0,
                    MediaOffsetX = 0,
                    MediaOffsetY = 0
                });
                added++;
            }

            if (added > 0)
            {
                RenderCards();
                MarkChanged();
                MessageBox.Show(
                    UiText.T($"{added} ページを画像として付箋へ追加しました。右側のサムネイルから選択できます。",
                             $"Added {added} page image(s) to the note. Select them from the thumbnails on the right."),
                    "MvSticky",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else if (!string.IsNullOrWhiteSpace(result.Warning))
            {
                MessageBox.Show(result.Warning, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else if (result.PageImagePaths.Count > 0)
            {
                MessageBox.Show(
                    UiText.T("ページ画像はすでにこの付箋へ追加されています。", "These page images are already attached to this note."),
                    "MvSticky",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(UiText.T("ページ表示を開始できませんでした。", "Could not open page view.") + Environment.NewLine + ex.Message,
                "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void AddOpenSourceLocationMenuItems(WinFormsContextMenuStrip menu, NoteBlock block)
    {
        menu.Items.Add(CreateWinFormsMenuItem("コピー元の場所を開く", () =>
        {
            var preferred = GetPreferredExistingSource(block);
            if (File.Exists(preferred))
            {
                var dir = Path.GetDirectoryName(preferred);
                if (!string.IsNullOrWhiteSpace(dir)) OpenSource(dir);
            }
            else
            {
                OpenSource(preferred);
            }
        }));

        menu.Items.Add(CreateWinFormsMenuItem("保存コピーの場所を開く", () =>
        {
            if (File.Exists(block.Source))
            {
                var dir = Path.GetDirectoryName(block.Source);
                if (!string.IsNullOrWhiteSpace(dir)) OpenSource(dir);
            }
            else
            {
                OpenSource(block.Source);
            }
        }));

        if (block.Type == NoteBlockType.Image)
        {
            menu.Items.Add(new WinFormsToolStripSeparator());
            menu.Items.Add(CreateWinFormsMenuItem(
                UiText.T("イメージにLinkを付ける", "Add link to image"),
                () => EditImageLinkUrl(block)));
        }

        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("メディアを再リンク...", "Relink media..."), () => RelinkMediaBlock(block)));
    }

    private void EditImageLinkUrl(NoteBlock block)
    {
        if (block.Type != NoteBlockType.Image)
        {
            return;
        }

        var dialog = new WpfWindow
        {
            Title = UiText.T("イメージにLinkを付ける", "Add link to image"),
            Owner = this,
            Width = 520,
            Height = 190,
            ResizeMode = WpfResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(WpfColor.FromRgb(34, 35, 39)),
            Foreground = WpfBrushes.White,
            ShowInTaskbar = false
        };

        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var guide = new TextBlock
        {
            Text = UiText.T(
                "画像をダブルクリックしたときに開くURLを入力してください。空欄で保存するとLinkを解除します。",
                "Enter the URL to open when this image is double-clicked. Save an empty value to remove the link."),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(230, 230, 235))
        };
        Grid.SetRow(guide, 0);
        root.Children.Add(guide);

        var input = new WpfTextBox
        {
            Text = block.LinkUrl ?? string.Empty,
            MinHeight = 30,
            FontSize = 14,
            Padding = new Thickness(7, 4, 7, 4),
            Background = new SolidColorBrush(WpfColor.FromRgb(24, 25, 29)),
            Foreground = WpfBrushes.White,
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(95, 100, 112)),
            BorderThickness = new Thickness(1)
        };
        Grid.SetRow(input, 1);
        root.Children.Add(input);

        var buttons = new StackPanel
        {
            Orientation = WpfOrientation.Horizontal,
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0)
        };
        var ok = new WpfButton
        {
            Content = UiText.T("保存", "Save"),
            Width = 88,
            Height = 30,
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        var cancel = new WpfButton
        {
            Content = UiText.T("キャンセル", "Cancel"),
            Width = 88,
            Height = 30,
            IsCancel = true
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        Grid.SetRow(buttons, 2);
        root.Children.Add(buttons);
        dialog.Content = root;

        ok.Click += (_, _) =>
        {
            var value = input.Text.Trim();
            if (value.Length > 0 && (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                                     (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
            {
                WpfMessageBox.Show(
                    dialog,
                    UiText.T("http:// または https:// で始まるURLを入力してください。", "Enter a URL beginning with http:// or https://."),
                    "MvSticky",
                    WpfMessageBoxButton.OK,
                    WpfMessageBoxImage.Warning);
                input.Focus();
                input.SelectAll();
                return;
            }

            block.LinkUrl = value;
            dialog.DialogResult = true;
        };

        dialog.Loaded += (_, _) =>
        {
            input.Focus();
            input.SelectAll();
        };

        if (dialog.ShowDialog() == true)
        {
            if (_displayCycleMode == StickyDisplayCycleMode.Thumbnail)
            {
                UpdateThumbnailMediaBadge();
            }
            RenderCards();
            MarkChanged();
        }
    }

    private void RelinkMediaBlock(NoteBlock block)
    {
        var dialog = new OpenFileDialog
        {
            Title = UiText.T("再リンクするメディアを選択", "Select media to relink"),
            CheckFileExists = true,
            Multiselect = false,
            FileName = GetCarouselDisplayTitle(block)
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (!CanReadFile(dialog.FileName, out var readError))
            {
                ShowMediaAccessError(new[] { $"{Path.GetFileName(dialog.FileName)}: {readError}" });
                return;
            }

            var managedCopy = MediaStorageService.CopyFileToMediaStore(dialog.FileName);
            if (!CanReadFile(managedCopy, out var copyError))
            {
                throw new IOException($"Managed copy verification failed: {copyError}");
            }

            block.OriginalSource = dialog.FileName;
            block.Source = managedCopy;
            if (string.IsNullOrWhiteSpace(block.Title))
            {
                block.Title = Path.GetFileName(dialog.FileName);
            }
            RenderCards();
            MarkChanged();
        }
        catch (Exception ex)
        {
            WriteMediaDiagnostic("Relink media", dialog.FileName, ex);
            MessageBox.Show(
                UiText.T("メディアの再リンクに失敗しました。", "Failed to relink the media.") +
                $"{Environment.NewLine}{ex.GetType().Name} (0x{ex.HResult:X8})",
                "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void DeleteMediaBlock(NoteBlock block)
    {
        var targetId = block.Id;
        if (!ShowDeleteMediaConfirmation(block)) return;
        var target = _note.Blocks.FirstOrDefault(x => x.Id == targetId);
        if (target is null) return;
        StopInlineBrowserForBlock(targetId);
        if (_playbackBlockId == targetId) StopStickyMediaPlayback(release: false);
        if (_inlinePreviewBlockId == targetId) _inlinePreviewBlockId = null;
        if (!_note.Blocks.Remove(target)) return;
        ClampMediaCarouselIndex();
        RenderCards();
        MarkChanged();
    }

    private bool ShowDeleteMediaConfirmation(NoteBlock block)
    {
        var dialog = new Window
        {
            Title = UiText.T("メディア削除の確認", "Confirm media removal"), Width = 480, Height = 390,
            Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            Background = new SolidColorBrush(Color.FromRgb(30, 30, 34))
        };
        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(220) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        UIElement preview;
        var path = GetPreferredExistingSource(block);
        try
        {
            if (block.Type == NoteBlockType.Image && File.Exists(path))
            {
                preview = new Image { Source = new BitmapImage(new Uri(path)), Stretch = Stretch.Uniform };
            }
            else if (block.Type == NoteBlockType.Url && File.Exists(block.BrowserThumbnailPath))
            {
                preview = new Image { Source = new BitmapImage(new Uri(block.BrowserThumbnailPath)), Stretch = Stretch.Uniform };
            }
            else
            {
                preview = new TextBlock { Text = GetIcon(block.Type), FontSize = 72, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            }
        }
        catch
        {
            preview = new TextBlock { Text = GetIcon(block.Type), FontSize = 72, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }
        Grid.SetRow(preview, 0); root.Children.Add(preview);
        var name = new TextBlock { Text = string.IsNullOrWhiteSpace(block.Title) ? Path.GetFileName(path) : block.Title, Foreground = Brushes.White, FontSize = 15, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 4) };
        Grid.SetRow(name, 1); root.Children.Add(name);
        var message = new TextBlock { Text = UiText.T($"種類: {block.Type}\nこのメディアを付箋から削除しますか？\n実ファイルは削除されません。", $"Type: {block.Type}\nRemove this media from the note?\nThe actual file will not be deleted."), Foreground = Brushes.Gainsboro, TextWrapping = TextWrapping.Wrap };
        Grid.SetRow(message, 2); root.Children.Add(message);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var cancel = new Button { Content = UiText.T("キャンセル", "Cancel"), Width = 100, Height = 32, IsDefault = true, IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
        var remove = new Button { Content = UiText.T("削除", "Remove"), Width = 100, Height = 32, Background = new SolidColorBrush(Color.FromRgb(150, 45, 45)), Foreground = Brushes.White };
        cancel.Click += (_, _) => { dialog.DialogResult = false; dialog.Close(); };
        remove.Click += (_, _) => { remove.IsEnabled = false; dialog.DialogResult = true; dialog.Close(); };
        buttons.Children.Add(cancel); buttons.Children.Add(remove); Grid.SetRow(buttons, 3); root.Children.Add(buttons);
        dialog.Content = root;
        dialog.Loaded += (_, _) => cancel.Focus();
        return dialog.ShowDialog() == true;
    }
    private async Task OcrImageToClipboardAsync(NoteBlock block)
    {
        if (block.Type != NoteBlockType.Image)
        {
            return;
        }

        try
        {
            var imagePath = GetPreferredExistingSource(block);
            var text = await TesseractOcrService.RecognizeAsync(imagePath).ConfigureAwait(true);
            if (string.IsNullOrWhiteSpace(text))
            {
                MessageBox.Show(
                    UiText.T("OCR結果は空でした。", "OCR returned no text."),
                    "MvSticky OCR",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            WpfClipboard.SetText(text);
            MessageBox.Show(
                UiText.T("OCR結果をクリップボードへコピーしました。", "OCR text was copied to the clipboard."),
                "MvSticky OCR",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                UiText.T("OCRに失敗しました。\n", "OCR failed.\n") + ex.Message,
                "MvSticky OCR",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            ShowOcrSettings();
        }
    }

    private async Task ShowImageOcrResultAsync(NoteBlock block)
    {
        if (block.Type != NoteBlockType.Image)
        {
            return;
        }

        try
        {
            var imagePath = GetPreferredExistingSource(block);
            var text = await TesseractOcrService.RecognizeAsync(imagePath).ConfigureAwait(true);
            ShowOcrResultWindow(text);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                UiText.T("OCRに失敗しました。\n", "OCR failed.\n") + ex.Message,
                "MvSticky OCR",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            ShowOcrSettings();
        }
    }

    private void ShowOcrSettings()
    {
        try
        {
            var window = new OcrSettingsWindow { Owner = this };
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                UiText.T("OCR設定画面を開けませんでした。\n", "Could not open OCR settings.\n") + ex.Message,
                "MvSticky OCR",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ShowOcrResultWindow(string text)
    {
        var window = new WpfWindow
        {
            Title = UiText.T("MvSticky OCR結果", "MvSticky OCR Result"),
            Width = 720,
            Height = 520,
            MinWidth = 480,
            MinHeight = 320,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(WpfColor.FromRgb(18, 18, 22))
        };

        var root = new DockPanel { Margin = new Thickness(12) };
        window.Content = root;

        var buttons = new StackPanel
        {
            Orientation = WpfOrientation.Horizontal,
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0)
        };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        var copy = new WpfButton
        {
            Content = UiText.T("コピー", "Copy"),
            MinWidth = 92,
            Height = 32,
            Margin = new Thickness(6, 0, 0, 0)
        };
        copy.Click += (_, _) => WpfClipboard.SetText(text ?? string.Empty);
        buttons.Children.Add(copy);

        var close = new WpfButton
        {
            Content = UiText.T("閉じる", "Close"),
            MinWidth = 92,
            Height = 32,
            Margin = new Thickness(6, 0, 0, 0)
        };
        close.Click += (_, _) => window.Close();
        buttons.Children.Add(close);

        var box = new WpfTextBox
        {
            Text = text ?? string.Empty,
            AcceptsReturn = true,
            AcceptsTab = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = new SolidColorBrush(WpfColor.FromRgb(28, 30, 38)),
            Foreground = WpfBrushes.WhiteSmoke,
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(80, 86, 110)),
            FontFamily = new FontFamily("Yu Gothic UI"),
            FontSize = 14,
            Padding = new Thickness(8)
        };
        root.Children.Add(box);

        window.Show();
    }


    private void AddWinFormsMediaDisplayMenu(WinFormsContextMenuStrip menu, NoteBlock block)
    {
        menu.Items.Add(CreateWinFormsMenuItem(block.MediaFillNote ? "枠内表示" : "付箋内全表示", () =>
        {
            block.MediaFillNote = !block.MediaFillNote;
            RenderCards();
            MarkChanged();
        }));

        AddWinFormsMediaSizeSubmenu(menu, block, UiText.T("メディアサイズ", "Media size"));
    }

    private void AddWinFormsMediaSizeSubmenu(WinFormsContextMenuStrip menu, NoteBlock block, string header)
    {
        var size = new WinFormsToolStripMenuItem(UiText.Translate(header));
        AddWinFormsMenuTitle(size, header);
        size.DropDownItems.Add(CreateWinFormsMenuItem("小さめ", () => SetMediaPreset(block, 0.62, 0.70)));
        size.DropDownItems.Add(CreateWinFormsMenuItem("標準", () => SetMediaPreset(block, 1.0, 1.0)));
        size.DropDownItems.Add(CreateWinFormsMenuItem("大きめ", () => SetMediaPreset(block, 1.25, 1.25)));
        size.DropDownItems.Add(CreateWinFormsMenuItem("特大", () => SetMediaPreset(block, 1.60, 1.55)));
        size.DropDownItems.Add(new WinFormsToolStripSeparator());
        size.DropDownItems.Add(CreateWinFormsMenuItem("少し大きく", () => GrowMediaSize(block, 40)));
        size.DropDownItems.Add(CreateWinFormsMenuItem("少し小さく", () => GrowMediaSize(block, -40)));
        size.DropDownItems.Add(new WinFormsToolStripSeparator());
        size.DropDownItems.Add(CreateWinFormsMenuItem("横幅を少し広げる", () => GrowMediaWidth(block, 40)));
        size.DropDownItems.Add(CreateWinFormsMenuItem("横幅を少し縮める", () => GrowMediaWidth(block, -40)));
        size.DropDownItems.Add(CreateWinFormsMenuItem("横幅をリセット", () => ResetMediaWidth(block)));
        size.DropDownItems.Add(new WinFormsToolStripSeparator());
        size.DropDownItems.Add(CreateWinFormsMenuItem("縦幅を少し広げる", () => GrowMediaHeight(block, 40)));
        size.DropDownItems.Add(CreateWinFormsMenuItem("縦幅を少し縮める", () => GrowMediaHeight(block, -40)));
        size.DropDownItems.Add(CreateWinFormsMenuItem("縦幅をリセット", () => ResetMediaHeight(block)));
        size.DropDownItems.Add(new WinFormsToolStripSeparator());
        size.DropDownItems.Add(CreateWinFormsMenuItem("サイズをリセット", () => ResetMediaSize(block)));
        size.DropDownItems.Add(CreateWinFormsMenuItem("中身の拡縮/位置をリセット", () =>
        {
            block.MediaZoom = 1.0;
            block.MediaOffsetX = 0;
            block.MediaOffsetY = 0;
            RenderCards();
            MarkChanged();
        }));
        menu.Items.Add(size);
    }


    private static void AddWinFormsMenuTitle(WinFormsContextMenuStrip menu, string title)
    {
        AddWinFormsMenuTitle(menu.Items, title);
    }

    private static void AddWinFormsMenuTitle(WinFormsToolStripMenuItem parent, string title)
    {
        AddWinFormsMenuTitle(parent.DropDownItems, title);
    }

    private static void AddWinFormsMenuTitle(System.Windows.Forms.ToolStripItemCollection items, string title)
    {
        var titleItem = new WinFormsToolStripMenuItem(UiText.Translate(title))
        {
            Enabled = false,
            Tag = "MvStickyMenuTitle"
        };
        items.Add(titleItem);
        items.Add(new WinFormsToolStripSeparator());
    }

    private WinFormsContextMenuStrip CreateDarkWinFormsMenu()
    {
        var menu = new WinFormsContextMenuStrip
        {
            BackColor = DrawingColor.FromArgb(32, 32, 34),
            ForeColor = DrawingColor.WhiteSmoke,
            Font = new DrawingFont("Yu Gothic UI", 10.2f, DrawingFontStyle.Regular),
            ShowImageMargin = false,
            ShowCheckMargin = true
        };
        menu.Renderer = new DarkToolStripRenderer();
        return menu;
    }

    private void ShowDarkWinFormsMenu(WinFormsContextMenuStrip menu)
    {
        if (_winFormsMenuOpen)
        {
            // 連続右クリック/再入でContextMenuStripが重なると不安定になりやすいので抑制。
            try
            {
                menu.Dispose();
            }
            catch
            {
            }

            return;
        }

        StyleWinFormsMenu(menu);
        _winFormsMenuOpen = true;

        menu.Closed += (_, _) =>
        {
            _winFormsMenuOpen = false;
            QueueWinFormsMenuDispose(menu);
        };

        try
        {
            menu.Show(WinFormsCursor.Position);
        }
        catch
        {
            _winFormsMenuOpen = false;
            QueueWinFormsMenuDispose(menu);
        }
    }

    private void QueueWinFormsMenuDispose(WinFormsContextMenuStrip menu)
    {
        // 閉じた瞬間にDisposeすると、サブメニュー/内部ハンドル破棄と競合してWPFアプリが不安定になることがある。
        // そのためDispatcherで遅延破棄する。
        _pendingMenuDispose.Add(menu);

        var cleanupTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1200)
        };

        cleanupTimer.Tick += (_, _) =>
        {
            cleanupTimer.Stop();
            try
            {
                _pendingMenuDispose.Remove(menu);
                menu.Dispose();
            }
            catch
            {
            }
        };

        cleanupTimer.Start();
    }

    private WinFormsToolStripMenuItem CreateWinFormsMenuItem(string text, Action action)
    {
        var item = new WinFormsToolStripMenuItem(UiText.Translate(text));
        item.Click += (_, _) =>
        {
            try
            {
                Dispatcher.Invoke(action);
            }
            catch
            {
                // メニュー実行でアプリを落とさない。
            }
        };
        return item;
    }

    private static void StyleWinFormsMenu(System.Windows.Forms.ToolStripDropDown menu)
    {
        menu.BackColor = DrawingColor.FromArgb(32, 32, 34);
        menu.ForeColor = DrawingColor.WhiteSmoke;
        menu.Font = new DrawingFont("Yu Gothic UI", 10.2f, DrawingFontStyle.Regular);
        menu.Renderer = new DarkToolStripRenderer();
        menu.Padding = new System.Windows.Forms.Padding(0);
        menu.Margin = new System.Windows.Forms.Padding(0);
        AttachRoundedWinFormsMenuRegion(menu);

        if (menu is System.Windows.Forms.ToolStripDropDownMenu dropDown)
        {
            // 色チップがあるメニューだけImageMarginを残す。チェック項目を含む
            // メニューでは、共通スタイル処理後も左側のチェック欄を維持する。
            var menuItems = dropDown.Items.OfType<WinFormsToolStripMenuItem>().ToList();
            var hasImages = menuItems.Any(x => x.Image is not null);
            var hasCheckItems = menuItems.Any(x =>
                x.Checked ||
                x.CheckOnClick ||
                string.Equals(x.Text, UiText.Translate("常に前面"), StringComparison.Ordinal) ||
                string.Equals(x.Text, UiText.Translate("付箋セーバーを無効"), StringComparison.Ordinal));
            dropDown.ShowImageMargin = hasImages;
            dropDown.ShowCheckMargin = hasCheckItems;
            dropDown.Padding = new System.Windows.Forms.Padding(0);
            dropDown.Margin = new System.Windows.Forms.Padding(0);
        }

        foreach (WinFormsToolStripItem item in menu.Items)
        {
            item.BackColor = DrawingColor.FromArgb(32, 32, 34);
            var isTitle = Equals(item.Tag, "MvStickyMenuTitle");
            item.ForeColor = isTitle ? DrawingColor.FromArgb(255, 218, 120) : (item.Enabled ? DrawingColor.WhiteSmoke : DrawingColor.FromArgb(160, 160, 166));
            item.Font = new DrawingFont("Yu Gothic UI", 10.2f, isTitle || item.Font.Bold ? DrawingFontStyle.Bold : DrawingFontStyle.Regular);
            item.Padding = new System.Windows.Forms.Padding(8, 4, 8, 4);
            item.AutoSize = true;
            item.Margin = new System.Windows.Forms.Padding(0);

            if (item is WinFormsToolStripMenuItem menuItem && !isTitle)
            {
                StyleWinFormsMenu(menuItem.DropDown);
                AttachTightSubmenuPosition(menuItem);
            }
        }
    }

    private static void AttachTightSubmenuPosition(WinFormsToolStripMenuItem menuItem)
    {
        if (Equals(menuItem.Tag, "MvStickyTightSubmenuAttached"))
        {
            return;
        }

        menuItem.Tag = "MvStickyTightSubmenuAttached";

        menuItem.DropDownOpening += (_, _) =>
        {
            try
            {
                StyleWinFormsMenu(menuItem.DropDown);
            }
            catch
            {
            }
        };

        menuItem.DropDownOpened += (_, _) =>
        {
            try
            {
                if (menuItem.Owner is null)
                {
                    return;
                }

                // WinForms既定だと親メニューとサブメニューの間に数px隙間が出る環境があるため、親項目右端へ寄せ直す。
                var screen = menuItem.Owner.PointToScreen(new DrawingPoint(menuItem.Bounds.Right - 20, menuItem.Bounds.Top - 1));
                menuItem.DropDown.Padding = new System.Windows.Forms.Padding(0);
                menuItem.DropDown.Margin = new System.Windows.Forms.Padding(0);
                menuItem.DropDown.Location = screen;
                ApplyRoundedWinFormsMenuRegion(menuItem.DropDown);
            }
            catch
            {
            }
        };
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

    private static DrawingBitmap CreateWinFormsColorSwatch(string color)
    {
        var bitmap = new DrawingBitmap(16, 16);
        using var g = DrawingGraphics.FromImage(bitmap);
        g.Clear(DrawingColor.FromArgb(32, 32, 34));
        using var brush = new DrawingSolidBrush(ParseDrawingColor(color));
        using var pen = new DrawingPen(DrawingColor.FromArgb(220, 230, 230, 230));
        g.FillRectangle(brush, 2, 2, 12, 12);
        g.DrawRectangle(pen, 2, 2, 12, 12);
        return bitmap;
    }

    private static DrawingColor ParseDrawingColor(string color)
    {
        try
        {
            var text = color.Trim().TrimStart('#');
            if (text.Length == 8)
            {
                return DrawingColor.FromArgb(
                    Convert.ToByte(text.Substring(0, 2), 16),
                    Convert.ToByte(text.Substring(2, 2), 16),
                    Convert.ToByte(text.Substring(4, 2), 16),
                    Convert.ToByte(text.Substring(6, 2), 16));
            }

            if (text.Length == 6)
            {
                return DrawingColor.FromArgb(
                    255,
                    Convert.ToByte(text.Substring(0, 2), 16),
                    Convert.ToByte(text.Substring(2, 2), 16),
                    Convert.ToByte(text.Substring(4, 2), 16));
            }
        }
        catch
        {
        }

        return DrawingColor.White;
    }

    private sealed class DarkToolStripRenderer : System.Windows.Forms.ToolStripProfessionalRenderer
    {
        public DarkToolStripRenderer() : base(new DarkColorTable())
        {
        }

        protected override void OnRenderMenuItemBackground(System.Windows.Forms.ToolStripItemRenderEventArgs e)
        {
            var color = e.Item.Selected
                ? DrawingColor.FromArgb(54, 60, 74)
                : DrawingColor.FromArgb(32, 32, 34);
            using var brush = new DrawingSolidBrush(color);
            e.Graphics.FillRectangle(brush, new System.Drawing.Rectangle(DrawingPoint.Empty, e.Item.Size));
        }

        protected override void OnRenderItemText(System.Windows.Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Equals(e.Item.Tag, "MvStickyMenuTitle") ? DrawingColor.FromArgb(255, 218, 120) : (e.Item.Enabled ? DrawingColor.WhiteSmoke : DrawingColor.FromArgb(160, 160, 166));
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
            using var pen = new DrawingPen(DrawingColor.FromArgb(74, 78, 92));
            var y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }

        protected override void OnRenderToolStripBorder(System.Windows.Forms.ToolStripRenderEventArgs e)
        {
            using var pen = new DrawingPen(DrawingColor.FromArgb(84, 88, 104));
            var rect = new System.Drawing.Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using var path = CreateRoundedRectanglePath(rect, 8);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawPath(pen, path);
        }
    }

    private sealed class DarkColorTable : System.Windows.Forms.ProfessionalColorTable
    {
        public override DrawingColor MenuBorder => DrawingColor.FromArgb(84, 88, 104);
        public override DrawingColor MenuItemBorder => DrawingColor.FromArgb(72, 98, 136);
        public override DrawingColor MenuItemSelected => DrawingColor.FromArgb(54, 60, 74);
        public override DrawingColor MenuItemSelectedGradientBegin => DrawingColor.FromArgb(54, 60, 74);
        public override DrawingColor MenuItemSelectedGradientEnd => DrawingColor.FromArgb(54, 60, 74);
        public override DrawingColor MenuItemPressedGradientBegin => DrawingColor.FromArgb(46, 52, 64);
        public override DrawingColor MenuItemPressedGradientEnd => DrawingColor.FromArgb(46, 52, 64);
        public override DrawingColor ToolStripDropDownBackground => DrawingColor.FromArgb(32, 32, 34);
        public override DrawingColor ImageMarginGradientBegin => DrawingColor.FromArgb(32, 32, 34);
        public override DrawingColor ImageMarginGradientMiddle => DrawingColor.FromArgb(32, 32, 34);
        public override DrawingColor ImageMarginGradientEnd => DrawingColor.FromArgb(32, 32, 34);
    }

    private void AddOrPromoteCustomColor(string color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return;
        }

        RecentCustomNoteColors.RemoveAll(x => string.Equals(x, color, StringComparison.OrdinalIgnoreCase));
        RecentCustomNoteColors.Insert(0, color);
        while (RecentCustomNoteColors.Count > 8)
        {
            RecentCustomNoteColors.RemoveAt(RecentCustomNoteColors.Count - 1);
        }

        SaveRecentCustomNoteColors();
        RefreshContextMenu();
    }

    private void AddOrPromoteCustomFontColor(string color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return;
        }

        RecentCustomFontColors.RemoveAll(x => string.Equals(x, color, StringComparison.OrdinalIgnoreCase));
        RecentCustomFontColors.Insert(0, color);
        while (RecentCustomFontColors.Count > 8)
        {
            RecentCustomFontColors.RemoveAt(RecentCustomFontColors.Count - 1);
        }

        SaveRecentCustomFontColors();
        RefreshContextMenu();
    }

    private static System.Windows.Style CreateSafeDarkMenuItemStyle()
    {
        var style = new System.Windows.Style(typeof(WpfMenuItem));
        style.Setters.Add(new Setter(Control.ForegroundProperty, DarkMenuForeground));
        style.Setters.Add(new Setter(Control.BackgroundProperty, DarkMenuBackground));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 12.0));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 5, 10, 5)));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 26.0));
        return style;
    }

    private static readonly WpfBrush DarkMenuBackground = new SolidColorBrush(WpfColor.FromRgb(32, 33, 36));
    private static readonly WpfBrush DarkMenuHoverBackground = new SolidColorBrush(WpfColor.FromRgb(60, 70, 88));
    private static readonly WpfBrush DarkMenuForeground = new SolidColorBrush(WpfColor.FromRgb(245, 245, 245));
    private static readonly WpfBrush DarkMenuBorder = new SolidColorBrush(WpfColor.FromRgb(80, 84, 94));

    private static void ApplyDarkContextMenuStyle(WpfContextMenu menu)
    {
        // WPF標準テンプレートは触らず、内部リソース名に合わせて黒系へ寄せる。
        menu.Background = DarkMenuBackground;
        menu.Foreground = DarkMenuForeground;
        menu.BorderBrush = DarkMenuBorder;
        menu.BorderThickness = new Thickness(1);
        menu.FontFamily = new System.Windows.Media.FontFamily("Yu Gothic UI");
        menu.FontSize = 16.0;
        menu.Padding = new Thickness(2, 2, 2, 2);
        ApplyDarkMenuResources(menu.Resources);
        ApplySimpleDarkMenuItems(menu.Items);
    }

    private static void AddWpfMenuTitle(WpfContextMenu menu, string title)
    {
        var titleItem = new WpfMenuItem { Header = title, IsEnabled = false, FontWeight = FontWeights.Bold };
        menu.Items.Insert(0, titleItem);
        menu.Items.Insert(1, new Separator());
    }

    private static void TryApplyDarkContextMenuStyle(WpfContextMenu menu)
    {
        try
        {
            ApplyDarkContextMenuStyle(menu);
        }
        catch
        {
            // 見た目調整に失敗しても、右クリックメニュー自体は必ず出す。
        }
    }

    private static void ApplyDarkMenuResources(ResourceDictionary resources)
    {
        // SystemColors系
        resources[SystemColors.HighlightBrushKey] = DarkMenuHoverBackground;
        resources[SystemColors.HighlightTextBrushKey] = DarkMenuForeground;
        resources[SystemColors.MenuBrushKey] = DarkMenuBackground;
        resources[SystemColors.MenuTextBrushKey] = DarkMenuForeground;
        resources[SystemColors.ControlBrushKey] = DarkMenuBackground;
        resources[SystemColors.ControlTextBrushKey] = DarkMenuForeground;
        resources[SystemColors.WindowBrushKey] = DarkMenuBackground;
        resources[SystemColors.WindowTextBrushKey] = DarkMenuForeground;
        resources[SystemColors.ControlLightBrushKey] = DarkMenuBackground;
        resources[SystemColors.ControlLightLightBrushKey] = DarkMenuBackground;
        resources[SystemColors.ControlDarkBrushKey] = DarkMenuBorder;
        resources[SystemColors.ControlDarkDarkBrushKey] = DarkMenuBorder;

        // Aero2/PresentationFramework系の内部キー。存在しない環境では単なる未使用リソースになる。
        resources["Menu.Static.Background"] = DarkMenuBackground;
        resources["Menu.Static.Border"] = DarkMenuBorder;
        resources["Menu.Static.Foreground"] = DarkMenuForeground;
        resources["Menu.Static.Separator"] = DarkMenuBorder;
        resources["MenuItem.Static.Background"] = DarkMenuBackground;
        resources["MenuItem.Static.Border"] = DarkMenuBackground;
        resources["MenuItem.Static.Foreground"] = DarkMenuForeground;
        resources["MenuItem.Highlight.Background"] = DarkMenuHoverBackground;
        resources["MenuItem.Highlight.Border"] = new SolidColorBrush(WpfColor.FromRgb(52, 167, 232));
        resources["MenuItem.Selected.Background"] = DarkMenuHoverBackground;
        resources["MenuItem.Selected.Border"] = new SolidColorBrush(WpfColor.FromRgb(52, 167, 232));
        resources["MenuItem.Disabled.Foreground"] = new SolidColorBrush(WpfColor.FromRgb(150, 150, 156));
        resources["MenuItem.Separator.Background"] = DarkMenuBorder;
        resources["MenuItem.GlyphPanel.Background"] = DarkMenuBackground;
    }

    private static void ApplySimpleDarkMenuItems(ItemCollection items)
    {
        foreach (var obj in items.Cast<object>().ToList())
        {
            if (obj is WpfSeparator separator)
            {
                // 標準Separatorの左アイコン列が白く出るため、WPF側では削除。
                items.Remove(separator);
                continue;
            }

            if (obj is WpfMenuItem item)
            {
                item.Foreground = DarkMenuForeground;
                item.Background = DarkMenuBackground;
                item.FontFamily = new System.Windows.Media.FontFamily("Yu Gothic UI");
                item.FontSize = 16.0;
                item.Padding = new Thickness(12, 7, 12, 7);
                item.MinHeight = 32;
                ApplyDarkMenuResources(item.Resources);

                // 非カラー項目は本当にアイコン無しに戻す。
                // 色メニュー項目だけ CreateColorMenuIcon の色チップを残す。
                if (item.Icon is Border border && Equals(border.Tag, "MvStickyDarkSpacer"))
                {
                    item.Icon = null;
                }

                if (item.Items.Count > 0)
                {
                    ApplySimpleDarkMenuItems(item.Items);
                }
            }
        }
    }

    private WpfContextMenu BuildContextMenu()
    {
        var menu = new WpfContextMenu();

        var copyAll = new WpfMenuItem { Header = UiText.T("全文コピー（Ctrl+A)", "Copy all (Ctrl+A)") };
        copyAll.Click += (_, _) =>
        {
            var text = string.Join(Environment.NewLine, new[]
            {
                _note.TitleText,
                _note.Text,
                string.Join(Environment.NewLine, _note.Blocks.Select(GetPreferredDisplaySource))
            }.Where(x => !string.IsNullOrWhiteSpace(x)));
            WpfClipboard.SetText(text);
        };
        menu.Items.Add(copyAll);

        var copySelected = new WpfMenuItem { Header = UiText.T("選択をコピー（Ctrl+C)", "Copy selection (Ctrl+C)") };
        copySelected.Click += (_, _) =>
        {
            var selected = _editor.IsVisible ? _editor.SelectedText : string.Empty;
            if (string.IsNullOrEmpty(selected) && _titleEditor.IsVisible)
            {
                selected = _titleEditor.SelectedText;
            }
            if (!string.IsNullOrEmpty(selected))
            {
                WpfClipboard.SetText(selected);
            }
        };
        menu.Items.Add(copySelected);

        var copyImage = new WpfMenuItem { Header = UiText.T("イメージとしてコピー", "Copy as image") };
        copyImage.Click += (_, _) => CopyNoteNormalViewAsImage();
        menu.Items.Add(copyImage);

        var paste = new WpfMenuItem { Header = UiText.T("貼付け（Ctrl+V)", "Paste (Ctrl+V)") };
        paste.Click += (_, _) => PasteFromClipboard();
        menu.Items.Add(paste);
        menu.Items.Add(new WpfSeparator());

        var keepPaste = new WpfMenuItem { Header = UiText.T("Keepへ貼付け", "Paste to Keep") };
        keepPaste.Click += (_, _) => PasteNoteToGoogleKeep();
        menu.Items.Add(keepPaste);

        var mailPaste = new WpfMenuItem { Header = UiText.T("Gmailへ貼付け", "Paste to Gmail") };
        mailPaste.Click += (_, _) => PasteNoteToMail();
        menu.Items.Add(mailPaste);
        menu.Items.Add(new WpfSeparator());

        var capture = new WpfMenuItem { Header = UiText.T("この付箋をキャプチャ（Ctrl+P)", "Capture this note (Ctrl+P)") };
        capture.Click += (_, _) => CaptureThisNote();
        menu.Items.Add(capture);
        menu.Items.Add(new WpfSeparator());

        var topmost = new WpfMenuItem { Header = "常に前面", IsCheckable = true, IsChecked = _note.Topmost };
        topmost.Click += (_, _) =>
        {
            _note.Topmost = topmost.IsChecked;
            Topmost = _note.Topmost;
            MarkChanged();
        };
        menu.Items.Add(topmost);

        var hide = new WpfMenuItem { Header = "この付箋を非表示" };
        hide.Click += (_, _) => Hide();
        menu.Items.Add(hide);

        var duplicate = new WpfMenuItem { Header = UiText.T("この付箋のコピーを作る", "Duplicate this note") };
        duplicate.Click += (_, _) => NoteDuplicateRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(duplicate);

        menu.Items.Add(new WpfSeparator());

        var openFolder = new WpfMenuItem { Header = "添付元を開く" };
        openFolder.Click += (_, _) => OpenAllExistingSources();
        menu.Items.Add(openFolder);

        menu.Items.Add(new WpfSeparator());

        var colors = new WpfMenuItem { Header = "付箋の色" };
        for (var i = 0; i < RecentCustomNoteColors.Count; i++)
        {
            AddCustomColorItem(colors, i);
        }
        if (RecentCustomNoteColors.Count > 0)
        {
            colors.Items.Add(new WpfSeparator());
        }
        AddColorItem(colors, "パステル黄色", "#FFFFF6A8");
        AddColorItem(colors, "パステルグリーン", "#FFD8FFB8");
        AddColorItem(colors, "パステルブルー", "#FFCDEBFF");
        AddColorItem(colors, "パステルピンク", "#FFFFD1EA");
        AddColorItem(colors, "パステルラベンダー", "#FFE7D5FF");
        AddColorItem(colors, "パステルピーチ", "#FFFFD8B8");
        AddColorItem(colors, "パステルミント", "#FFCFFFF1");
        AddColorItem(colors, "パステルクリーム", "#FFFFF1C6");
        colors.Items.Add(new WpfSeparator());
        var otherNoteColor = new WpfMenuItem { Header = "その他の色..." };
        otherNoteColor.Click += (_, _) =>
        {
            var picked = PickColor(_note.Color);
            if (picked is not null)
            {
                AddOrPromoteCustomColor(picked);
                _note.Color = picked;
                UpdateVisualMode();
                MarkChanged();
            }
        };
        colors.Items.Add(otherNoteColor);

        var opacityMenu = new WpfMenuItem { Header = "透明度" };
        foreach (var pair in new[] { ("100%", 1.0), ("90%", 0.9), ("80%", 0.8), ("70%", 0.7), ("60%", 0.6), ("50%", 0.5), ("35%", 0.35) })
        {
            var item = new WpfMenuItem { Header = pair.Item1 };
            item.Click += (_, _) =>
            {
                _note.PanelOpacity = pair.Item2;
                UpdateVisualMode();
                MarkChanged();
            };
            opacityMenu.Items.Add(item);
        }
        colors.Items.Add(opacityMenu);

        menu.Items.Add(colors);

        var fontMenu = new WpfMenuItem { Header = "フォント" };

        var familyMenu = new WpfMenuItem { Header = "フォントタイプ" };
        foreach (var font in new[] { "Yu Gothic UI", "Meiryo", "Segoe UI", "Consolas", "Impact", "MS Gothic", "BIZ UDPGothic" })
        {
            AddFontFamilyItem(familyMenu, font);
        }
        fontMenu.Items.Add(familyMenu);

        var sizeMenu = new WpfMenuItem { Header = "フォントサイズ" };
        foreach (var size in new double[] { 10, 12, 14, 15, 16, 18, 20, 24, 28, 36 })
        {
            AddFontSizeItem(sizeMenu, size);
        }
        fontMenu.Items.Add(sizeMenu);

        var colorMenu = new WpfMenuItem { Header = "フォント色" };
        for (var i = 0; i < RecentCustomFontColors.Count; i++)
        {
            AddCustomFontColorItem(colorMenu, i);
        }
        if (RecentCustomFontColors.Count > 0)
        {
            colorMenu.Items.Add(new WpfSeparator());
        }
        AddFontColorItem(colorMenu, "黒", "#FF000000");
        AddFontColorItem(colorMenu, "青", "#FF0000FF");
        AddFontColorItem(colorMenu, "赤", "#FFFF0000");
        AddFontColorItem(colorMenu, "緑", "#FF00FF00");
        AddFontColorItem(colorMenu, "水色", "#FF00FFFF");
        AddFontColorItem(colorMenu, "黄色", "#FFFFFF00");
        AddFontColorItem(colorMenu, "灰色", "#FF808080");
        AddFontColorItem(colorMenu, "白", "#FFFFFFFF");
        colorMenu.Items.Add(new WpfSeparator());
        var otherFontColor = new WpfMenuItem { Header = "その他の色..." };
        otherFontColor.Click += (_, _) =>
        {
            var picked = PickColor(GetBodyFontColor());
            if (picked is not null)
            {
                AddOrPromoteCustomFontColor(picked);
                _note.FontColor = picked;
                ApplyNoteTextStyle();
                RenderCards();
                MarkChanged();
            }
        };
        colorMenu.Items.Add(otherFontColor);
        fontMenu.Items.Add(colorMenu);

        menu.Items.Add(fontMenu);
        menu.Items.Add(new WpfSeparator());

        var addShape = new WpfMenuItem { Header = UiText.T("図形追加", "Add shape layer") };
        addShape.Click += (_, _) => AddShapeLayer();
        menu.Items.Add(addShape);
        var addImage = new WpfMenuItem { Header = UiText.T("イメージ追加", "Add image") };
        addImage.Click += (_, _) => AddOverlayImage();
        menu.Items.Add(addImage);
        var addBrowser = new WpfMenuItem { Header = UiText.T("ブラウザ枠を追加", "Add browser frame") };
        addBrowser.Click += (_, _) => AddBrowserFrame();
        menu.Items.Add(addBrowser);

        menu.Items.Add(new WpfSeparator());

        var delete = new WpfMenuItem { Header = "この付箋を削除" };
        delete.Click += (_, _) => NoteDeleteRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(delete);

        AddWpfMenuTitle(menu, UiText.T("MvSticky 付箋メニュー", "MvSticky Note Menu"));
        TryApplyDarkContextMenuStyle(menu);
        return menu;
    }

    private static string? PickColor(string initialColor)
    {
        try
        {
            using var dialog = new WinFormsColorDialog
            {
                FullOpen = true,
                AnyColor = true,
                Color = ToDrawingColor(initialColor)
            };

            if (dialog.ShowDialog() == WinFormsDialogResult.OK)
            {
                var c = dialog.Color;
                return $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
            }
        }
        catch
        {
            // ColorDialogが開けない場合は変更しない。
        }

        return null;
    }

    private static DrawingColor ToDrawingColor(string color)
    {
        try
        {
            var converted = WpfColorConverter.ConvertFromString(color);
            if (converted is WpfColor c)
            {
                return DrawingColor.FromArgb(c.A, c.R, c.G, c.B);
            }
        }
        catch
        {
        }

        return DrawingColor.FromArgb(255, 255, 243, 163);
    }

    private void AddCustomColorItem(WpfMenuItem parent, int index)
    {
        if (index < 0 || index >= RecentCustomNoteColors.Count)
        {
            return;
        }

        var color = RecentCustomNoteColors[index];
        var item = new WpfMenuItem
        {
            Header = "追加色 " + (index + 1) + "  " + color,
            Icon = CreateColorMenuIcon(color),
            ToolTip = "左クリックで適用 / 右クリックでこの追加色を変更",
            StaysOpenOnClick = true
        };

        item.Click += (_, _) =>
        {
            _note.Color = color;
            UpdateVisualMode();
            MarkChanged();
        };

        item.PreviewMouseRightButtonDown += (_, e) =>
        {
            e.Handled = true;
            ReplaceCustomColorSlot(index);
        };

        item.PreviewMouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
        };

        parent.Items.Add(item);
    }

    private void ReplaceCustomColorSlot(int index)
    {
        if (index < 0 || index >= RecentCustomNoteColors.Count)
        {
            return;
        }

        var oldColor = RecentCustomNoteColors[index];
        var picked = PickColor(oldColor);
        if (picked is null)
        {
            return;
        }

        RecentCustomNoteColors[index] = picked;

        var normalized = RecentCustomNoteColors
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();

        RecentCustomNoteColors.Clear();
        RecentCustomNoteColors.AddRange(normalized);
        SaveRecentCustomNoteColors();

        _note.Color = picked;
        UpdateVisualMode();
        MarkChanged();
        RefreshContextMenu();
    }

    private void AddColorItem(WpfMenuItem parent, string label, string color)
    {
        var item = new WpfMenuItem
        {
            Header = label,
            Icon = CreateColorMenuIcon(color)
        };
        item.Click += (_, _) =>
        {
            _note.Color = color;
            UpdateVisualMode();
            MarkChanged();
        };
        parent.Items.Add(item);
    }

    private static UIElement CreateColorMenuIcon(string color)
    {
        return new Grid
        {
            Width = 22,
            Height = 20,
            Background = DarkMenuBackground,
            Children =
            {
                new Border
                {
                    Width = 13,
                    Height = 13,
                    CornerRadius = new CornerRadius(2),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(WpfColor.FromArgb(170, 220, 220, 220)),
                    Background = MakeBrush(color, 255),
                    HorizontalAlignment = WpfHorizontalAlignment.Center,
                    VerticalAlignment = WpfVerticalAlignment.Center
                }
            }
        };
    }

    private static List<string> LoadRecentCustomNoteColors()
    {
        try
        {
            if (!File.Exists(CustomColorsPath))
            {
                return new List<string>();
            }

            return File.ReadAllLines(CustomColorsPath)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static void SaveRecentCustomNoteColors()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CustomColorsPath)!);
            File.WriteAllLines(CustomColorsPath, RecentCustomNoteColors.Take(8));
        }
        catch
        {
            // 色履歴の保存に失敗しても付箋動作は継続。
        }
    }

    private static List<string> LoadRecentCustomFontColors()
    {
        try
        {
            if (!File.Exists(CustomFontColorsPath))
            {
                return new List<string>();
            }

            return File.ReadAllLines(CustomFontColorsPath)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static void SaveRecentCustomFontColors()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CustomFontColorsPath)!);
            File.WriteAllLines(CustomFontColorsPath, RecentCustomFontColors.Take(8));
        }
        catch
        {
            // フォント色履歴の保存に失敗しても付箋動作は継続。
        }
    }

    private void AddFontFamilyItem(WpfMenuItem parent, string fontFamily)
    {
        var item = new WpfMenuItem { Header = fontFamily };
        item.Click += (_, _) =>
        {
            _note.FontFamily = fontFamily;
            ApplyNoteTextStyle();
            MarkChanged();
        };
        parent.Items.Add(item);
    }

    private void AddFontSizeItem(WpfMenuItem parent, double fontSize)
    {
        var item = new WpfMenuItem { Header = fontSize.ToString(CultureInfo.InvariantCulture) };
        item.Click += (_, _) =>
        {
            _note.FontSize = fontSize;
            ApplyNoteTextStyle();
            MarkChanged();
        };
        parent.Items.Add(item);
    }

    private void AddCustomFontColorItem(WpfMenuItem parent, int index)
    {
        if (index < 0 || index >= RecentCustomFontColors.Count)
        {
            return;
        }

        var color = RecentCustomFontColors[index];
        var item = new WpfMenuItem
        {
            Header = "追加色 " + (index + 1) + "  " + color,
            Icon = CreateColorMenuIcon(color),
            ToolTip = "左クリックで適用 / 右クリックでこの追加色を変更",
            StaysOpenOnClick = true
        };

        item.Click += (_, _) =>
        {
            _note.FontColor = color;
            ApplyNoteTextStyle();
            RenderCards();
            MarkChanged();
        };

        item.PreviewMouseRightButtonDown += (_, e) =>
        {
            e.Handled = true;
            ReplaceCustomFontColorSlot(index);
        };

        item.PreviewMouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
        };

        parent.Items.Add(item);
    }

    private void ReplaceCustomFontColorSlot(int index)
    {
        if (index < 0 || index >= RecentCustomFontColors.Count)
        {
            return;
        }

        var oldColor = RecentCustomFontColors[index];
        var picked = PickColor(oldColor);
        if (picked is null)
        {
            return;
        }

        RecentCustomFontColors[index] = picked;

        var normalized = RecentCustomFontColors
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();

        RecentCustomFontColors.Clear();
        RecentCustomFontColors.AddRange(normalized);
        SaveRecentCustomFontColors();

        _note.FontColor = picked;
        ApplyNoteTextStyle();
        RenderCards();
        MarkChanged();
        RefreshContextMenu();
    }

    private void AddFontColorItem(WpfMenuItem parent, string label, string color)
    {
        var item = new WpfMenuItem
        {
            Header = label,
            Icon = CreateColorMenuIcon(color)
        };
        item.Click += (_, _) =>
        {
            _note.FontColor = color;
            ApplyNoteTextStyle();
            RenderCards();
            MarkChanged();
        };
        parent.Items.Add(item);
    }

    private double GetBodyFontSize()
    {
        return _note.FontSize is >= 8 and <= 72 ? _note.FontSize : 15;
    }

    private string GetBodyFontColor()
    {
        return string.IsNullOrWhiteSpace(_note.FontColor) ? "#FF262219" : _note.FontColor;
    }

    private double GetTitleFontSize()
    {
        return _note.TitleFontSize is >= 8 and <= 86 ? _note.TitleFontSize : GetBodyFontSize() * 1.2;
    }

    private string GetTitleFontColor()
    {
        return string.IsNullOrWhiteSpace(_note.TitleFontColor) ? GetBodyFontColor() : _note.TitleFontColor;
    }

    private double GetCardFontSize()
    {
        return _note.CardFontSize is >= 8 and <= 56 ? _note.CardFontSize : Math.Max(11, GetBodyFontSize() * 0.92);
    }

    private string GetCardFontColor()
    {
        return string.IsNullOrWhiteSpace(_note.CardFontColor) ? GetBodyFontColor() : _note.CardFontColor;
    }

    private static string GetApplicationVersion()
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
        }

        return version ?? string.Empty;
    }

    private string BuildWindowTitle()
    {
        var version = GetApplicationVersion();
        var versionText = string.IsNullOrWhiteSpace(version) ? string.Empty : $" v{version}";
        var noteTitle = string.IsNullOrWhiteSpace(_note.TitleText)
            ? UiText.T("付箋", "Note")
            : _note.TitleText.Trim().Replace('\r', ' ').Replace('\n', ' ');
        if (noteTitle.Length > 48)
        {
            noteTitle = noteTitle[..48] + "…";
        }

        var stamp = _note.CreatedAt.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        return $"MvSticky{versionText} - {noteTitle} - {UiText.T("作成", "Created")} {stamp}";
    }

    private void UpdateWindowTitle()
    {
        Title = BuildWindowTitle();
    }

    private void UpdateTimestampLabel()
    {
        var stamp = _note.CreatedAt.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        var fillMediaMode = HasFillMediaBlock();
        var timestampSize = _note.TimestampFontSize is >= 7 and <= 36
            ? _note.TimestampFontSize
            : 10.8;
        if (_displayCycleMode == StickyDisplayCycleMode.Thumbnail)
        {
            timestampSize = Math.Min(timestampSize, 10);
        }

        _timestampLabel.Text = stamp;
        _timestampLabel.FontSize = timestampSize;
        _timestampLabel.FontWeight = _note.IsEditMode ? FontWeights.SemiBold : FontWeights.Normal;
        _timestampLabel.Opacity = fillMediaMode ? 0.72 : _note.IsEditMode ? 1.0 : 0.82;
        _timestampLabel.Margin = fillMediaMode ? new Thickness(1, 0, 1, 1) : _note.IsEditMode ? new Thickness(2, 0, 2, 6) : new Thickness(2, 0, 2, 2);
        _timestampLabel.Foreground = MakeBrush(GetTimestampFontColor(), 255);

        UpdateWindowTitle();
        UpdateAlarmStatusLabel();
    }

    private string GetTimestampFontColor()
    {
        return string.IsNullOrWhiteSpace(_note.TimestampFontColor)
            ? (string.IsNullOrWhiteSpace(_note.FontColor) ? "#FF262219" : _note.FontColor)
            : _note.TimestampFontColor;
    }

    private void UpdateAlarmStatusLabel()
    {
        if (_alarmStatusLabel is null)
        {
            return;
        }

        if (!_note.ReminderEnabled)
        {
            _alarmStatusLabel.Text = string.Empty;
            _alarmStatusLabel.ToolTip = null;
            _alarmStatusLabel.Visibility = WpfVisibility.Collapsed;
            return;
        }

        var now = DateTime.Now;
        var next = GetNextReminderAt(now);
        var description = GetReminderDescription();
        var shortStatus = next is null
            ? "⏰ " + description
            : "⏰ 次 " + next.Value.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);

        _alarmStatusLabel.Visibility = WpfVisibility.Visible;
        _alarmStatusLabel.Text = shortStatus;
        _alarmStatusLabel.ToolTip = next is null
            ? description
            : description + " / 次 " + next.Value.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        _alarmStatusLabel.FontSize = _timestampLabel.FontSize;
        _alarmStatusLabel.FontWeight = FontWeights.SemiBold;
        _alarmStatusLabel.Foreground = next is not null && next.Value - now <= TimeSpan.FromMinutes(1) && next.Value >= now
            ? MakeBrush("#FFFF4040", 255)
            : MakeBrush(GetTimestampFontColor(), 255);
    }

    private string GetReminderDescription()
    {
        var mode = string.IsNullOrWhiteSpace(_note.ReminderMode) ? "OneTime" : _note.ReminderMode;
        if (string.Equals(mode, "Daily", StringComparison.OrdinalIgnoreCase))
        {
            return "毎日 " + _note.ReminderDailyTime;
        }

        if (string.Equals(mode, "HourlyMinute", StringComparison.OrdinalIgnoreCase))
        {
            return $"毎時{Math.Clamp(_note.ReminderHourlyMinute, 0, 59):00}分 {_note.ReminderActiveStartTime}-{_note.ReminderActiveEndTime}";
        }

        if (string.Equals(mode, "Timer", StringComparison.OrdinalIgnoreCase))
        {
            return $"{Math.Max(1, _note.ReminderTimerMinutes)}分タイマー";
        }

        return "ワンタイム";
    }

    private DateTime? GetNextReminderAt(DateTime now)
    {
        if (!_note.ReminderEnabled)
        {
            return null;
        }

        var mode = string.IsNullOrWhiteSpace(_note.ReminderMode) ? "OneTime" : _note.ReminderMode;
        if (string.Equals(mode, "Daily", StringComparison.OrdinalIgnoreCase))
        {
            if (!TimeSpan.TryParse(_note.ReminderDailyTime, CultureInfo.InvariantCulture, out var dailyTime))
            {
                return null;
            }

            var next = now.Date + dailyTime;
            return next >= now ? next : next.AddDays(1);
        }

        if (string.Equals(mode, "HourlyMinute", StringComparison.OrdinalIgnoreCase))
        {
            return GetNextHourlyMinuteReminderAt(now);
        }

        return _note.ReminderAt is DateTime at && at >= now ? at : null;
    }

    private DateTime? GetNextHourlyMinuteReminderAt(DateTime now)
    {
        var minute = Math.Clamp(_note.ReminderHourlyMinute, 0, 59);
        if (!TimeSpan.TryParse(_note.ReminderActiveStartTime, CultureInfo.InvariantCulture, out var start))
        {
            start = new TimeSpan(9, 0, 0);
        }

        if (!TimeSpan.TryParse(_note.ReminderActiveEndTime, CultureInfo.InvariantCulture, out var end))
        {
            end = new TimeSpan(18, 0, 0);
        }

        var baseHour = now.Minute <= minute ? now.Hour : now.Hour + 1;
        for (var i = 0; i < 48; i++)
        {
            var candidate = now.Date.AddHours(baseHour + i).AddMinutes(minute);
            if (candidate < now)
            {
                continue;
            }

            if (IsTimeOfDayInsideRange(candidate.TimeOfDay, start, end))
            {
                return candidate;
            }
        }

        return null;
    }

    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5)
        {
            RefreshCurrentNoteContent();
            e.Handled = true;
            return;
        }

        // Enter is always a normal line break. Ctrl+Enter is intentionally left to RichTextBox as well.
    }


    private UIElement CreateBottomLeftResizeGrip()
    {
        var thumb = new Thumb
        {
            HorizontalAlignment = WpfHorizontalAlignment.Stretch,
            VerticalAlignment = WpfVerticalAlignment.Stretch,
            Background = WpfBrushes.Transparent,
            Cursor = Cursors.SizeNESW,
            ToolTip = UiText.T("枠または左下をドラッグして付箋サイズを変更", "Drag the frame or bottom-left corner to resize the note")
        };

        double startLeft = 0;
        double startWidth = 0;
        double startHeight = 0;
        double totalX = 0;
        double totalY = 0;

        thumb.DragStarted += (_, _) =>
        {
            _isUserResizingWindow = true;
            startLeft = Left;
            startWidth = ActualWidth > 0 ? ActualWidth : Width;
            startHeight = ActualHeight > 0 ? ActualHeight : Height;
            totalX = 0;
            totalY = 0;
        };
        thumb.DragDelta += (_, e) =>
        {
            totalX += e.HorizontalChange;
            totalY += e.VerticalChange;

            var newWidth = Math.Max(MinWidth, startWidth - totalX);
            var appliedWidthDelta = startWidth - newWidth;
            Left = startLeft + appliedWidthDelta;
            Width = newWidth;
            Height = Math.Max(MinHeight, startHeight + totalY);
        };
        thumb.DragCompleted += (_, _) => CompleteUserWindowResize();
        thumb.LostMouseCapture += (_, _) => CompleteUserWindowResize();

        // Do not mirror the native ResizeGrip control itself. Depending on the
        // active Windows theme its template can turn into a white square when a
        // negative transform is applied. Draw the mirrored dot pattern explicitly
        // and keep an invisible Thumb above it for the actual resize operation.
        thumb.Opacity = 0;

        var dots = new WpfCanvas
        {
            Width = 24,
            Height = 24,
            IsHitTestVisible = false,
            Opacity = 0.82
        };

        // Bottom-left triangular pattern, mirrored from the standard bottom-right grip.
        var dotPositions = new (double X, double Y)[]
        {
            (3, 19), (7, 19), (11, 19), (15, 19), (19, 19),
            (3, 15), (7, 15), (11, 15), (15, 15),
            (3, 11), (7, 11), (11, 11),
            (3, 7),  (7, 7),
            (3, 3)
        };

        foreach (var (x, y) in dotPositions)
        {
            var dot = new Border
            {
                Width = 2.4,
                Height = 2.4,
                CornerRadius = new CornerRadius(1.2),
                Background = WpfBrushes.White,
                SnapsToDevicePixels = true
            };
            WpfCanvas.SetLeft(dot, x);
            WpfCanvas.SetTop(dot, y);
            dots.Children.Add(dot);
        }

        var host = new Grid
        {
            Width = 24,
            Height = 24,
            HorizontalAlignment = WpfHorizontalAlignment.Left,
            VerticalAlignment = WpfVerticalAlignment.Bottom,
            Background = WpfBrushes.Transparent,
            ClipToBounds = true
        };
        host.Children.Add(dots);
        host.Children.Add(thumb);
        return host;
    }

    private bool IsFrameResizeEnabled()
    {
        return _note.IsEditMode || _isSelectedForResize;
    }

    private int GetResizeFramePixels()
    {
        var dpiScale = 1.0;
        if (PresentationSource.FromVisual(this) is { CompositionTarget: not null } source)
        {
            dpiScale = source.CompositionTarget.TransformToDevice.M11;
        }

        return Math.Max(8, (int)Math.Round(ResizeFrameDip * dpiScale));
    }

    private int HitTestResizeFrame(IntPtr hwnd, IntPtr lParam)
    {
        if (!GetWindowRect(hwnd, out var rect) || rect.Width <= 0 || rect.Height <= 0)
        {
            return HtClient;
        }

        var x = GetSignedLoWord(lParam);
        var y = GetSignedHiWord(lParam);
        if (x < rect.Left || x > rect.Right || y < rect.Top || y > rect.Bottom)
        {
            return HtClient;
        }

        var frame = GetResizeFramePixels();
        var topCommandAreaHeight = (int)Math.Round(44 * (PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M22 ?? 1.0));
        var topCommandAreaWidth = (int)Math.Round(104 * (PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1.0));
        if (y <= rect.Top + topCommandAreaHeight && x >= rect.Right - topCommandAreaWidth)
        {
            // Keep the hide/delete/alarm buttons clickable. The rest of the frame remains resizable.
            return HtClient;
        }

        var onLeft = x <= rect.Left + frame;
        var onRight = x >= rect.Right - frame;
        var onTop = y <= rect.Top + frame;
        var onBottom = y >= rect.Bottom - frame;

        if (onTop && onLeft) return HtTopLeft;
        if (onTop && onRight) return HtTopRight;
        if (onBottom && onLeft) return HtBottomLeft;
        if (onBottom && onRight) return HtBottomRight;
        if (onLeft) return HtLeft;
        if (onRight) return HtRight;
        if (onTop) return HtTop;
        if (onBottom) return HtBottom;
        return HtClient;
    }

    private static int GetSignedLoWord(IntPtr value)
    {
        return unchecked((short)((long)value & 0xffff));
    }

    private static int GetSignedHiWord(IntPtr value)
    {
        return unchecked((short)(((long)value >> 16) & 0xffff));
    }

    private IntPtr HandleWindowResizeMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmNcHitTest && IsFrameResizeEnabled())
        {
            var hit = HitTestResizeFrame(hwnd, lParam);
            if (hit != HtClient)
            {
                handled = true;
                return new IntPtr(hit);
            }
        }

        if (message == WmMouseHWheel)
        {
            var delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
            if (HandleHorizontalTiltUnderMouse(delta))
            {
                handled = true;
                return IntPtr.Zero;
            }
        }

        if (message == WmEnterSizeMove)
        {
            _isUserResizingWindow = true;
        }
        else if (message == WmExitSizeMove)
        {
            CompleteUserWindowResize();
        }

        return IntPtr.Zero;
    }

    private void CompleteUserWindowResize()
    {
        if (!_isUserResizingWindow)
        {
            return;
        }

        _isUserResizingWindow = false;
        _note.IsUserSized = true;
        FlushToModel();
        MarkChanged();
    }

    private (double Width, double Height, double ModelWidth, double ModelHeight) CaptureStableWindowSize()
    {
        return (Width, Height, _note.Width, _note.Height);
    }

    private void RestoreStableWindowSize((double Width, double Height, double ModelWidth, double ModelHeight) size)
    {
        // Rendering is size-neutral; this guard also protects against future asynchronous
        // media/browser callbacks accidentally persisting a transient layout size.
        if (_isUserResizingWindow)
        {
            return;
        }

        Width = size.Width;
        Height = size.Height;
        _note.Width = size.ModelWidth;
        _note.Height = size.ModelHeight;
    }

    private void SetEditMode(bool edit, bool focusEditor = true, bool renderCards = true)
    {
        _note.IsEditMode = true;
        _viewer.Visibility = WpfVisibility.Collapsed;
        _editor.Visibility = HasFillMediaBlock() ? WpfVisibility.Collapsed : WpfVisibility.Visible;
        _titleEditor.Visibility = WpfVisibility.Collapsed;
        _titleViewer.Visibility = WpfVisibility.Collapsed;
        UpdateVisualMode(renderCards);
        UpdateTimestampLabel();
        if (focusEditor && _editor.Visibility == WpfVisibility.Visible)
        {
            _editor.Focus();
            _editor.CaretIndex = _editor.Text.Length;
        }
    }

    private void UpdateVisualMode(bool renderCards = true)
    {
        var edit = true;
        var fillMediaMode = HasFillMediaBlock();
        var selectedForResize = edit || _isSelectedForResize;

        _header.Visibility = WpfVisibility.Collapsed;
        _resizeGrip.Visibility = selectedForResize ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _leftResizeGrip.Visibility = selectedForResize ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        ApplyTextMediaRows(edit, fillMediaMode);
        ResizeMode = selectedForResize ? WpfResizeMode.CanResizeWithGrip : WpfResizeMode.NoResize;

        _root.BorderThickness = fillMediaMode ? new Thickness(1) : selectedForResize ? new Thickness(2) : new Thickness(0);
        _root.BorderBrush = edit
            ? new SolidColorBrush(WpfColor.FromArgb(210, 92, 82, 255))
            : selectedForResize
                ? new SolidColorBrush(WpfColor.FromArgb(150, 92, 132, 255))
                : WpfBrushes.Transparent;
        _root.Padding = fillMediaMode ? new Thickness(2) : edit ? new Thickness(8) : selectedForResize ? new Thickness(8) : new Thickness(10);
        var panelOpacity = Math.Clamp(_note.PanelOpacity <= 0 ? 1.0 : _note.PanelOpacity, 0.20, 1.0);
        var visualColor = LightenForTransparency(_note.Color, 1.0 - panelOpacity);
        var alpha = (byte)Math.Clamp((edit ? 245 : 225) * (0.62 + panelOpacity * 0.38), 120, 255);
        _root.Background = MakeBrush(visualColor, alpha);
        _root.Opacity = 1.0;
        _titleEditor.Visibility = WpfVisibility.Collapsed;
        _titleViewer.Visibility = WpfVisibility.Collapsed;
        _viewer.Visibility = WpfVisibility.Collapsed;
        _editor.Visibility = fillMediaMode ? WpfVisibility.Collapsed : WpfVisibility.Visible;
        _alarmButton.Visibility = edit ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _root.Effect = edit
            ? new DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 4,
                Opacity = 0.28,
                Color = WpfColor.FromRgb(30, 26, 18)
            }
            : null;

        if (_desktopMultiSelected)
        {
            ApplyDesktopSelectionDecoration();
        }

        _cardsPanel.Margin = fillMediaMode
            ? new Thickness(0)
            : edit
                ? (ShouldMinimizeEmptyBodyTextArea(fillMediaMode) ? new Thickness(0) : new Thickness(0, 4, 0, 0))
                : new Thickness(0, 0, 0, 0);
        UpdateCardsScrollerSizing(edit, fillMediaMode);
        UpdateAlarmStatusLabel();
        if (renderCards) RenderCards();
    }

    private bool HasSavedEditPanelSplit()
    {
        return _note.EditTextAreaHeight >= 24 && _note.EditMediaAreaHeight >= 24;
    }

    private bool HasBodyText()
    {
        return !string.IsNullOrWhiteSpace(_note.Text);
    }

    private bool IsMediaDominantNote()
    {
        return _note.Blocks.Count > 0 && !HasBodyText();
    }

    private bool IsEffectiveFullDisplay(NoteBlock block)
    {
        return block.MediaFillNote || IsMediaDominantNote();
    }

    private bool ShouldMinimizeEmptyBodyTextArea(bool fillMediaMode)
    {
        // Media/browser-centric notes without body text should not reserve an empty
        // editor strip above the preview area. The title is already shown as a media
        // overlay, so keeping this row collapsed avoids the unwanted blank band.
        return !fillMediaMode && _note.Blocks.Count > 0 && !HasBodyText();
    }

    private bool ShouldUseSavedDisplaySplit(bool fillMediaMode)
    {
        // 本文が空の付箋では、過去に保存された本文/メディア比率に引きずられないようにする。
        // タイトルだけ + メディアの付箋は、本文欄を最小化してメディアを上詰め表示する。
        return !fillMediaMode
            && !_note.IsEditMode
            && _note.Blocks.Count > 0
            && _note.IsUserSized
            && HasSavedEditPanelSplit()
            && HasBodyText();
    }

    private void ApplyTextMediaRows(bool edit, bool fillMediaMode)
    {
        var hasMedia = _note.Blocks.Count > 0;
        var canSplit = hasMedia && !fillMediaMode;
        var useSavedSplit = HasSavedEditPanelSplit();
        var minimizeEmptyBody = ShouldMinimizeEmptyBodyTextArea(fillMediaMode);
        var useDisplaySplit = !edit && canSplit && _note.IsUserSized && useSavedSplit && !minimizeEmptyBody;

        var showSplitter = edit && canSplit && !minimizeEmptyBody;
        _splitterRow.Height = showSplitter ? new GridLength(8) : new GridLength(0);
        _editPanelSplitter.Visibility = showSplitter ? WpfVisibility.Visible : WpfVisibility.Collapsed;

        if (fillMediaMode)
        {
            _textRow.MinHeight = 0;
            _cardsRow.MinHeight = 0;
            _textRow.Height = new GridLength(0);
            _cardsRow.Height = new GridLength(1, GridUnitType.Star);
            return;
        }

        _textRow.MinHeight = minimizeEmptyBody ? 0 : (edit || useDisplaySplit ? 36 : 0);
        _cardsRow.MinHeight = canSplit && (edit || useDisplaySplit || minimizeEmptyBody) ? 44 : 0;

        if (edit)
        {
            if (canSplit)
            {
                if (minimizeEmptyBody)
                {
                    // 本文が空のメディア/ブラウザ付箋では、タイトルはメディア上の
                    // オーバーレイで見せるため、空の本文行や区切り線を作らない。
                    _textRow.Height = new GridLength(0);
                    _cardsRow.Height = new GridLength(1, GridUnitType.Star);
                }
                else if (useSavedSplit)
                {
                    _textRow.Height = new GridLength(Math.Max(1, _note.EditTextAreaHeight), GridUnitType.Star);
                    _cardsRow.Height = new GridLength(Math.Max(1, _note.EditMediaAreaHeight), GridUnitType.Star);
                }
                else
                {
                    _textRow.Height = new GridLength(1.0, GridUnitType.Star);
                    _cardsRow.Height = new GridLength(0.42, GridUnitType.Star);
                }
            }
            else
            {
                _textRow.Height = new GridLength(1, GridUnitType.Star);
                _cardsRow.Height = new GridLength(0);
            }
            return;
        }

        if (minimizeEmptyBody)
        {
            _textRow.Height = new GridLength(0);
            _cardsRow.Height = new GridLength(1, GridUnitType.Star);
            return;
        }

        if (useDisplaySplit)
        {
            _textRow.Height = new GridLength(Math.Max(1, _note.EditTextAreaHeight), GridUnitType.Star);
            _cardsRow.Height = new GridLength(Math.Max(1, _note.EditMediaAreaHeight), GridUnitType.Star);
            return;
        }

        // Keep display content inside the existing client area. Auto rows can feed a
        // media DesiredSize back into the Window measure pass and cause growth loops.
        _textRow.Height = HasBodyText() ? new GridLength(0.38, GridUnitType.Star) : new GridLength(0);
        _cardsRow.Height = hasMedia ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
    }

    private void UpdateCardsScrollerSizing(bool edit, bool fillMediaMode)
    {
        var hasCarousel = HasMediaCarousel();
        var clientHeight = Math.Max(80, (ActualHeight > 0 ? ActualHeight : _note.Height) - 58);

        // Cards are constrained to the current note viewport. Overflow scrolls inside the note;
        // it must never increase Window.Width or Window.Height.
        _cardsScroller.MaxHeight = clientHeight;
        _cardsScroller.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        _cardsScroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;

        if (hasCarousel)
        {
            ClampScrollOffsetForCarousel();
        }
    }

    private void CaptureEditPanelSplitFromActuals()
    {
        if (!_note.IsEditMode || _note.Blocks.Count == 0 || HasFillMediaBlock())
        {
            return;
        }

        var textHeight = _textRow.ActualHeight;
        var mediaHeight = _cardsRow.ActualHeight;
        if (textHeight < 24 || mediaHeight < 24)
        {
            return;
        }

        if (!HasBodyText())
        {
            // 本文が空の状態で大きな本文欄比率を保存すると、
            // タイトルだけのメディア付箋が次回以降も下がって表示される。
            // 空本文では最小本文欄として保存し、メディア領域を優先する。
            _note.EditTextAreaHeight = 44;
            _note.EditMediaAreaHeight = Math.Round(Math.Max(120, mediaHeight), 1);
        }
        else
        {
            _note.EditTextAreaHeight = Math.Round(textHeight, 1);
            _note.EditMediaAreaHeight = Math.Round(mediaHeight, 1);
        }

        _note.IsUserSized = true;
    }

    private void ApplyNoteTextStyle()
    {
        var fontFamily = string.IsNullOrWhiteSpace(_note.FontFamily) ? "Yu Gothic UI" : _note.FontFamily;
        var fontSize = _note.FontSize is >= 8 and <= 72 ? _note.FontSize : 15;
        var fontColor = string.IsNullOrWhiteSpace(_note.FontColor) ? "#FF262219" : _note.FontColor;

        try
        {
            _viewer.FontFamily = new FontFamily(fontFamily);
            _editor.FontFamily = new FontFamily(fontFamily);
            _titleViewer.FontFamily = new FontFamily(fontFamily);
            _titleEditor.FontFamily = new FontFamily(fontFamily);
        }
        catch
        {
            _viewer.FontFamily = new FontFamily("Yu Gothic UI");
            _editor.FontFamily = new FontFamily("Yu Gothic UI");
            _titleViewer.FontFamily = new FontFamily("Yu Gothic UI");
            _titleEditor.FontFamily = new FontFamily("Yu Gothic UI");
        }

        var titleSize = GetTitleFontSize();
        var titleColor = GetTitleFontColor();

        _viewer.FontSize = fontSize;
        _editor.FontSize = fontSize;
        _titleViewer.FontSize = titleSize;
        _titleEditor.FontSize = titleSize;
        _viewer.Foreground = MakeBrush(fontColor, 255);
        _editor.Foreground = MakeBrush(fontColor, 255);
        _titleViewer.Foreground = MakeBrush(titleColor, 255);
        _titleEditor.Foreground = MakeBrush(titleColor, 255);
        _timestampLabel.Foreground = MakeBrush(GetTimestampFontColor(), 255);
        _alarmStatusLabel.Foreground = MakeBrush(GetTimestampFontColor(), 255);
        _modeLabel.Foreground = MakeBrush(fontColor, 255);
    }

    private void OnPreviewDragOver(object sender, WpfDragEventArgs e)
    {
        if (IsInsidePlaybackControl(e.OriginalSource as DependencyObject))
        {
            // The playback controller is an operation-only surface. Never allow
            // external file/text drops or internal thumbnail reordering to fall
            // through to the note-level media import handlers.
            e.Effects = WpfDragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (IsInternalCarouselDrag(e.Data))
        {
            // Let the thumbnail item receive PreviewDragOver/PreviewDrop first.
            // The bubbling DragOver/Drop handlers below will still block this from
            // falling through to the normal external file/text drop path.
            e.Effects = WpfDragDropEffects.Move;
            return;
        }

        OnDragOver(sender, e);
    }

    private void OnPreviewDrop(object sender, WpfDragEventArgs e)
    {
        if (IsInsidePlaybackControl(e.OriginalSource as DependencyObject))
        {
            // The playback controller is an operation-only surface. Never allow
            // external file/text drops or internal thumbnail reordering to fall
            // through to the note-level media import handlers.
            e.Effects = WpfDragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (IsInternalCarouselDrag(e.Data))
        {
            // Do not handle the tunnel event here. The target thumbnail owns the
            // actual reorder. If the drop misses a thumbnail, OnDrop will consume
            // the internal drag so it will not be treated as a copied file/path.
            e.Effects = WpfDragDropEffects.Move;
            return;
        }

        var wasEditMode = _note.IsEditMode;
        var stableSize = CaptureStableWindowSize();
        var added = ProcessDropData(e);

        if (added)
        {
            RenderCards();
            RestoreStableWindowSize(stableSize);
            MarkChanged();

            if (wasEditMode)
            {
                FlushToModel();
                SetEditMode(false, focusEditor: false);
            }

            e.Handled = true;
        }
    }

    private void OnDragOver(object sender, WpfDragEventArgs e)
    {
        if (IsInsidePlaybackControl(e.OriginalSource as DependencyObject))
        {
            // The playback controller is an operation-only surface. Never allow
            // external file/text drops or internal thumbnail reordering to fall
            // through to the note-level media import handlers.
            e.Effects = WpfDragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (IsInternalCarouselDrag(e.Data))
        {
            e.Effects = WpfDragDropEffects.Move;
            e.Handled = true;
            return;
        }

        if (e.Data.GetDataPresent(WpfDataFormats.FileDrop) || e.Data.GetDataPresent(WpfDataFormats.Text))
        {
            e.Effects = WpfDragDropEffects.Copy;
        }
        else
        {
            e.Effects = WpfDragDropEffects.None;
        }
        e.Handled = true;
    }

    private void OnDrop(object sender, WpfDragEventArgs e)
    {
        if (IsInsidePlaybackControl(e.OriginalSource as DependencyObject))
        {
            // The playback controller is an operation-only surface. Never allow
            // external file/text drops or internal thumbnail reordering to fall
            // through to the note-level media import handlers.
            e.Effects = WpfDragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (IsInternalCarouselDrag(e.Data))
        {
            e.Effects = WpfDragDropEffects.Move;
            e.Handled = true;
            return;
        }

        var stableSize = CaptureStableWindowSize();
        var added = ProcessDropData(e);

        if (added)
        {
            RenderCards();
            RestoreStableWindowSize(stableSize);
            MarkChanged();
            e.Handled = true;
        }
    }

    private bool ProcessDropData(WpfDragEventArgs e)
    {
        if (_suppressInternalMediaDrop || IsInternalCarouselDrag(e.Data))
        {
            return false;
        }

        var added = false;
        if (e.Data.GetDataPresent(WpfDataFormats.FileDrop))
        {
            var files = (string[]?)e.Data.GetData(WpfDataFormats.FileDrop);
            if (files is not null)
            {
                added = TryAddMediaFiles(files.Where(File.Exists));
            }
        }
        else if (e.Data.GetDataPresent(WpfDataFormats.Text))
        {
            var text = (e.Data.GetData(WpfDataFormats.Text) as string)?.Trim();
            if (!string.IsNullOrWhiteSpace(text))
            {
                added = AddTextOrPathFromClipboardLikeData(text);
            }
        }

        return added;
    }


    private void OnStickyPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || (Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
        {
            return;
        }

        // Let the focused editing control perform its native paste operation.
        if (_note.IsEditMode && Keyboard.FocusedElement is TextBoxBase)
        {
            return;
        }

        if (IsAccidentalMediaImportSuppressed())
        {
            e.Handled = true;
            return;
        }

        PasteFromClipboard();
        e.Handled = true;
    }

    private void PasteFromClipboard()
    {
        var stableSize = CaptureStableWindowSize();

        // Playback controls are embedded inside the media card. On some mouse/IME
        // configurations a control click can be followed by a routed paste command.
        // Never treat that synthetic follow-up as a user-requested media import.
        if (IsAccidentalMediaImportSuppressed())
        {
            return;
        }

        var added = false;

        try
        {
            if (WpfClipboard.ContainsFileDropList())
            {
                var files = WpfClipboard.GetFileDropList();
                added = TryAddMediaFiles(files.Cast<string>().Where(File.Exists));
            }
            else if (WpfClipboard.ContainsImage())
            {
                var image = WpfClipboard.GetImage();
                if (image is not null)
                {
                    var storedPath = MediaStorageService.SaveClipboardImage(image);
                    _note.Blocks.Add(CreateBlockFromFile(storedPath, string.Empty));
                    added = true;
                }
            }
            else if (WpfClipboard.ContainsText())
            {
                var clipText = WpfClipboard.GetText()?.Trim();
                if (!string.IsNullOrWhiteSpace(clipText))
                {
                    added = AddTextOrPathFromClipboardLikeData(clipText);
                }
            }
        }
        catch
        {
            // クリップボードは他プロセスが掴んでいることがあるため、失敗時は何もしない。
        }

        try
        {
            if (added)
            {
                RenderCards();
                RestoreStableWindowSize(stableSize);
                MarkChanged();
            }
        }
        finally
        {
            RestoreStableWindowSize(stableSize);
        }
    }

    private bool HasBrowserFrame()
        => _note.Blocks.Any(x => x.Type == NoteBlockType.Url);

    private void AddBrowserFrame()
    {
        if (_displayCycleMode != StickyDisplayCycleMode.Normal)
        {
            ApplyDisplayCycleMode(StickyDisplayCycleMode.Normal, persist: false);
        }

        const string initialUrl = "https://www.google.com/";
        var block = new NoteBlock
        {
            Type = NoteBlockType.Url,
            Source = initialUrl,
            OriginalSource = initialUrl,
            Title = initialUrl,
            BrowserInlineMode = true,
            BrowserThumbnailMode = false
        };
        _note.Blocks.Add(block);
        _inlinePreviewBlockId = block.Id;
        RenderCards();
        MarkChanged();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (!IsLoaded) return;
            RenderCards();
        }));
    }

    private bool AddTextOrPathFromClipboardLikeData(string text)
    {
        var lines = text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim().Trim('"'))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();

        if (lines.Count > 0 && lines.All(MediaStorageService.LooksLikeLocalFilePath))
        {
            return TryAddMediaFiles(lines);
        }

        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeFile))
        {
            var urlBlock = new NoteBlock
            {
                Type = NoteBlockType.Url,
                Source = text,
                OriginalSource = text,
                Title = text
            };
            if (MediaDuplicateService.ContainsDuplicateMedia(_note, urlBlock))
            {
                ShowDuplicateMediaNotice(1);
                return false;
            }
            _note.Blocks.Add(urlBlock);
            _ = RefreshUrlThumbnailAsync(urlBlock, force: false);
            return true;
        }

        _note.Text = string.IsNullOrWhiteSpace(_note.Text) ? text : _note.Text + Environment.NewLine + text;
        _suppressChange = true;
        _editor.Text = UnifiedNoteText.Combine(_note.TitleText, _note.Text);
        _viewer.Text = _note.Text;
        _suppressChange = false;
        return true;
    }

    private bool TryAddMediaFiles(IEnumerable<string> paths)
    {
        var unique = new List<string>();
        var names = new HashSet<string>(_note.Blocks
            .Where(x => x.Type != NoteBlockType.Url)
            .Select(MediaDuplicateService.GetMediaComparisonName), StringComparer.OrdinalIgnoreCase);
        var duplicateCount = 0;
        foreach (var path in paths)
        {
            var name = Path.GetFileName(path.Trim().Trim('"'));
            if (string.IsNullOrWhiteSpace(name) || !names.Add(name)) { duplicateCount++; continue; }
            unique.Add(path);
        }
        foreach (var path in unique)
        {
            var storedPath = CopyMediaSafely(path);
            _note.Blocks.Add(CreateBlockFromFile(storedPath, path));
        }
        if (duplicateCount > 0) ShowDuplicateMediaNotice(duplicateCount);
        return unique.Count > 0;
    }

    private static void ShowDuplicateMediaNotice(int count)
    {
        MessageBox.Show(count == 1
            ? UiText.T("同じ名前のメディアは、この付箋にすでに登録されています。", "Media with the same name is already attached to this note.")
            : UiText.T($"重複していた{count}件を追加しませんでした。", $"{count} duplicate items were not added."),
            "MvSticky", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static string CopyMediaSafely(string path)
    {
        try
        {
            return MediaStorageService.CopyFileToMediaStore(path);
        }
        catch
        {
            // コピーできない場合は元ファイルへのリンクとして保持。
            return path;
        }
    }

    private static NoteBlock CreateBlockFromFile(string path, string originalSource = "")
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var type = ext switch
        {
            ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp" => NoteBlockType.Image,
            ".mp3" or ".wav" or ".flac" or ".m4a" or ".aac" or ".ogg" => NoteBlockType.Audio,
            ".mp4" or ".mkv" or ".mov" or ".avi" or ".webm" or ".wmv" => NoteBlockType.Video,
            _ => NoteBlockType.File
        };
        var displaySource = ResolveDisplaySource(path, originalSource);
        return new NoteBlock
        {
            Type = type,
            Source = path,
            OriginalSource = originalSource ?? string.Empty,
            Title = Path.GetFileName(displaySource),
            // Apply the existing "fill note" presentation only to newly added visual media.
            MediaFillNote = type is NoteBlockType.Image or NoteBlockType.Video
        };
    }

    private void RenderCards()
    {
        StopMediaCarouselTimers();
        ClampMediaCarouselIndex();

        _cardsPanel.Children.Clear();
        var fillMediaMode = HasFillMediaBlock();
        ApplyTextMediaRows(_note.IsEditMode, fillMediaMode);
        _cardsPanel.Margin = fillMediaMode ? new Thickness(0) : _note.IsEditMode ? new Thickness(0, 4, 0, 0) : new Thickness(0, 0, 0, 0);
        UpdateCardsScrollerSizing(_note.IsEditMode, fillMediaMode);

        var carouselMedia = GetCarouselMediaBlocks().ToList();
        var carouselRendered = false;

        foreach (var block in _note.Blocks.ToList())
        {
            // ブラウザURLはカルーセル対象外。画像/動画/音楽が複数ある場合だけ1つのメディア束カードにまとめる。
            if (carouselMedia.Count > 1 && IsCarouselMedia(block))
            {
                if (!carouselRendered)
                {
                    _cardsPanel.Children.Add(BuildMediaCarouselCard(carouselMedia));
                    carouselRendered = true;
                }

                continue;
            }

            // URLは付箋内WebView2表示を標準にしたため、自動サムネイル取得は行わない。
            // ここで隠しWebView2キャプチャを走らせると msedgewebview2 プロセスが増えやすい。
            _cardsPanel.Children.Add(BuildCard(block));
        }

        if (carouselRendered)
        {
            ClampScrollOffsetForCarousel();
        }

    }

    private static bool IsCarouselMedia(NoteBlock block)
    {
        // ブラウザURLは対象外。画像・動画・音楽だけを付箋内メディア束にまとめる。
        return block.Type is NoteBlockType.Image or NoteBlockType.Video or NoteBlockType.Audio;
    }

    private IEnumerable<NoteBlock> GetCarouselMediaBlocks()
    {
        return _note.Blocks.Where(IsCarouselMedia);
    }

    private List<NoteBlock> GetCarouselMediaList()
    {
        return GetCarouselMediaBlocks().ToList();
    }

    private void OpenAllCarouselMediaWithDefaultPlayer()
    {
        var paths = new List<string>();
        var failures = new List<string>();
        foreach (var block in GetCarouselMediaList())
        {
            if (TryResolveReadableMediaSource(block, out var path, out var diagnostic))
            {
                if (!paths.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    paths.Add(path);
                }
            }
            else
            {
                failures.Add($"{GetCarouselDisplayTitle(block)}: {diagnostic}");
            }
        }

        if (paths.Count == 0)
        {
            ShowMediaAccessError(failures);
            return;
        }

        try
        {
            var playlistPath = CreateCarouselPlaylistFile(paths);
            if (!CanReadFile(playlistPath, out var playlistError))
            {
                throw new IOException($"Playlist verification failed: {playlistError}");
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = playlistPath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            WriteMediaDiagnostic("Open carousel playlist", string.Empty, ex);
            // 関連付けがない場合などは、検証済みの各メディアを通常Openへフォールバック。
            foreach (var path in paths)
            {
                OpenSource(path);
            }
        }

        if (failures.Count > 0)
        {
            ShowMediaAccessError(failures, partialSuccess: true);
        }
    }

    private static string CreateCarouselPlaylistFile(IReadOnlyList<string> paths)
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MvSticky",
            "Playlists");
        Directory.CreateDirectory(dir);

        var path = Path.Combine(dir, "MvSticky_media_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".m3u8");
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.WriteLine("#EXTM3U");
        foreach (var mediaPath in paths)
        {
            writer.WriteLine("#EXTINF:-1," + Path.GetFileName(mediaPath));
            writer.WriteLine(mediaPath);
        }
        writer.Flush();
        stream.Flush(flushToDisk: true);
        return path;
    }

    private bool HasMediaCarousel()
    {
        // Count() で全走査せず、2件目があるかだけを見る。
        return GetCarouselMediaBlocks().Skip(1).Any();
    }

    private void ResetCarouselOuterScroll()
    {
        if (!HasMediaCarousel())
        {
            return;
        }

        try
        {
            _cardsScroller.ScrollToTop();
            _cardsScroller.ScrollToLeftEnd();
        }
        catch
        {
            // ScrollViewerの再計測中でも落とさない。
        }
    }

    private void ClampScrollOffsetForCarousel()
    {
        if (!HasMediaCarousel())
        {
            return;
        }

        _ = Dispatcher.BeginInvoke(new Action(ResetCarouselOuterScroll), DispatcherPriority.Loaded);
    }

    private void ClampMediaCarouselIndex()
    {
        var list = _note.Blocks.Where(IsCarouselMedia).ToList();
        var count = list.Count;
        if (count <= 0)
        {
            _note.MediaCarouselIndex = 0;
            return;
        }

        if (_inlinePreviewBlockId is Guid activeId)
        {
            var activeIndex = list.FindIndex(x => x.Id == activeId);
            if (activeIndex >= 0)
            {
                _note.MediaCarouselIndex = activeIndex;
            }
        }

        if (_note.MediaCarouselIndex < 0)
        {
            _note.MediaCarouselIndex = 0;
        }
        else if (_note.MediaCarouselIndex >= count)
        {
            _note.MediaCarouselIndex = count - 1;
        }
    }

    private NoteBlock? GetCurrentCarouselMediaBlock()
    {
        var list = GetCarouselMediaList();
        if (list.Count == 0)
        {
            return null;
        }

        ClampMediaCarouselIndex();
        return list[Math.Clamp(_note.MediaCarouselIndex, 0, list.Count - 1)];
    }

    private void MoveMediaCarousel(int delta)
    {
        var list = GetCarouselMediaList();
        if (list.Count == 0)
        {
            return;
        }

        var next = (_note.MediaCarouselIndex + delta) % list.Count;
        if (next < 0)
        {
            next += list.Count;
        }

        SelectMediaCarouselIndex(next, startPlayback: true);
    }

    private void SelectMediaCarouselIndex(int index, bool startPlayback)
    {
        var list = GetCarouselMediaList();
        if (list.Count == 0)
        {
            return;
        }

        var clamped = Math.Clamp(index, 0, list.Count - 1);
        var block = list[clamped];
        _note.MediaCarouselIndex = clamped;
        _inlinePreviewBlockId = startPlayback ? block.Id : null;
        RenderCards();
        MarkChanged();
    }

    private void ReorderMediaCarousel(Guid draggedBlockId, int targetIndex)
    {
        var positions = _note.Blocks
            .Select((block, index) => new { block, index })
            .Where(x => IsCarouselMedia(x.block))
            .ToList();
        if (positions.Count <= 1)
        {
            return;
        }

        var sourceIndex = positions.FindIndex(x => x.block.Id == draggedBlockId);
        if (sourceIndex < 0)
        {
            return;
        }

        var clampedTarget = Math.Clamp(targetIndex, 0, positions.Count - 1);
        if (sourceIndex == clampedTarget)
        {
            SelectMediaCarouselIndex(clampedTarget, startPlayback: false);
            return;
        }

        var ordered = positions.Select(x => x.block).ToList();
        var moving = ordered[sourceIndex];
        ordered.RemoveAt(sourceIndex);
        if (clampedTarget > sourceIndex)
        {
            clampedTarget--;
        }
        clampedTarget = Math.Clamp(clampedTarget, 0, ordered.Count);
        ordered.Insert(clampedTarget, moving);

        for (var i = 0; i < positions.Count; i++)
        {
            _note.Blocks[positions[i].index] = ordered[i];
        }

        _note.MediaCarouselIndex = ordered.FindIndex(x => x.Id == draggedBlockId);
        if (_note.MediaCarouselIndex < 0)
        {
            _note.MediaCarouselIndex = 0;
        }

        _inlinePreviewBlockId = draggedBlockId;
        RenderCards();
        MarkChanged();
    }

    private static bool TryGetCarouselDragBlockId(IDataObject data, Guid expectedNoteId, out Guid blockId)
    {
        blockId = Guid.Empty;
        try
        {
            if (!data.GetDataPresent(CarouselDragBlockIdFormat) || !data.GetDataPresent(CarouselDragNoteIdFormat))
            {
                return false;
            }

            var noteText = data.GetData(CarouselDragNoteIdFormat) as string;
            if (!Guid.TryParse(noteText, out var noteId) || noteId != expectedNoteId)
            {
                return false;
            }

            var blockText = data.GetData(CarouselDragBlockIdFormat) as string;
            return Guid.TryParse(blockText, out blockId);
        }
        catch
        {
            return false;
        }
    }

    private bool IsInternalCarouselDrag(IDataObject data)
    {
        return TryGetCarouselDragBlockId(data, _note.Id, out _);
    }

    private void ShowMediaCarouselListPopup(IReadOnlyList<NoteBlock> mediaBlocks)
    {
        if (mediaBlocks.Count == 0)
        {
            return;
        }

        var menu = CreateDarkWinFormsMenu();
        menu.ShowCheckMargin = true;
        for (var i = 0; i < mediaBlocks.Count; i++)
        {
            var index = i;
            var block = mediaBlocks[i];
            var source = GetPreferredDisplaySource(block);
            var name = Path.GetFileName(source);
            if (string.IsNullOrWhiteSpace(name))
            {
                name = source;
            }

            var label = $"{index + 1}/{mediaBlocks.Count}  {GetMediaKindLabel(block)}  {name}";
            var item = CreateWinFormsMenuItem(label, () => SelectMediaCarouselIndex(index, startPlayback: true));
            item.Checked = index == Math.Clamp(_note.MediaCarouselIndex, 0, mediaBlocks.Count - 1);
            item.ToolTipText = source;
            menu.Items.Add(item);
        }

        ShowDarkWinFormsMenu(menu);
    }

    private void StopMediaCarouselTimers()
    {
        try
        {
            _mediaCarouselImageTimer?.Stop();
        }
        catch
        {
        }

        try
        {
            _mediaCarouselProgressTimer?.Stop();
        }
        catch
        {
        }

        _mediaCarouselImageTimer = null;
        _mediaCarouselProgressTimer = null;
    }

    private void StartMediaCarouselImageTimer(NoteBlock block, int mediaCount)
    {
        if (_note.IsEditMode || mediaCount <= 1 || _inlinePreviewBlockId != block.Id)
        {
            return;
        }

        _mediaCarouselImageTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _mediaCarouselImageTimer.Tick += (_, _) =>
        {
            StopMediaCarouselTimers();
            MoveMediaCarousel(1);
        };
        _mediaCarouselImageTimer.Start();
    }

    private static string GetMediaKindLabel(NoteBlock block)
    {
        return block.Type switch
        {
            NoteBlockType.Image => "画像",
            NoteBlockType.Video => "動画",
            NoteBlockType.Audio => "音楽",
            _ => "メディア"
        };
    }

    private static string FormatMediaTime(TimeSpan value)
    {
        if (value.TotalHours >= 1)
        {
            return value.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        }

        return value.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
    }

    private double EstimateCardsHeight()
    {
        if (_note.Blocks.Count == 0)
        {
            return 0;
        }

        var carouselMedia = GetCarouselMediaList();
        var renderedCount = 0;
        var total = 0.0;
        var carouselEstimated = false;

        foreach (var block in _note.Blocks)
        {
            if (carouselMedia.Count > 1 && IsCarouselMedia(block))
            {
                if (!carouselEstimated)
                {
                    var current = GetCurrentCarouselMediaBlock() ?? block;
                    var defaultHeight = GetCarouselDefaultMediaHeight(current, _inlinePreviewBlockId == current.Id);
                    total += GetCarouselMediaFrameHeight(current, defaultHeight) + 44;
                    renderedCount++;
                    carouselEstimated = true;
                }

                continue;
            }

            total += EstimateBlockHeight(block);
            renderedCount++;
        }

        return total + Math.Max(0, renderedCount - 1) * 4;
    }

    private double EstimateBlockHeight(NoteBlock block)
    {
        return GetBlockMediaHeight(block, GetDefaultMediaHeight(block)) + 56;
    }

    private double EstimateTextHeight()
    {
        if (string.IsNullOrWhiteSpace(_note.Text))
        {
            return 0;
        }

        var size = _note.FontSize is >= 8 and <= 72 ? _note.FontSize : 15;
        var width = EstimateTextMeasureWidth();
        return MeasureWrappedTextHeight(_note.Text, size, width) + 14;
    }

    private double EstimateTitleHeight()
    {
        if (string.IsNullOrWhiteSpace(_note.TitleText))
        {
            return 0;
        }

        var size = _note.FontSize is >= 8 and <= 72 ? _note.FontSize : 15;
        var width = EstimateTextMeasureWidth();
        return MeasureWrappedTextHeight(_note.TitleText, size * 1.2, width) + 10;
    }

    private double EstimateTextMeasureWidth()
    {
        var width = ActualWidth > 0 ? ActualWidth : _note.Width;
        return Math.Max(120, width - 44);
    }

    private double MeasureWrappedTextHeight(string text, double fontSize, double maxWidth)
    {
        try
        {
            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var fontFamily = string.IsNullOrWhiteSpace(_note.FontFamily) ? "Yu Gothic UI" : _note.FontFamily;
            var typeface = new Typeface(
                new FontFamily(fontFamily),
                FontStyles.Normal,
                FontWeights.Normal,
                FontStretches.Normal);

            var formatted = new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                WpfBrushes.Black,
                dpi)
            {
                MaxTextWidth = maxWidth,
                Trimming = TextTrimming.None
            };

            return formatted.Height;
        }
        catch
        {
            var lines = text.Replace("\r\n", "\n").Split('\n').Length;
            var approxCharsPerLine = Math.Max(8, (int)(maxWidth / Math.Max(8, fontSize * 0.7)));
            var wrappedLines = text
                .Replace("\r\n", "\n")
                .Split('\n')
                .Sum(line => Math.Max(1, (int)Math.Ceiling(line.Length / (double)approxCharsPerLine)));
            return Math.Max(lines, wrappedLines) * fontSize * 1.55;
        }
    }

    private static string GetPreferredExistingSource(NoteBlock block)
    {
        // 表示互換用。再生・既定アプリ起動には TryResolveReadableMediaSource を使用する。
        if (File.Exists(block.Source))
        {
            return block.Source;
        }

        if (!string.IsNullOrWhiteSpace(block.OriginalSource) && File.Exists(block.OriginalSource))
        {
            return block.OriginalSource;
        }

        return !string.IsNullOrWhiteSpace(block.Source) ? block.Source : block.OriginalSource;
    }

    private static bool TryResolveReadableMediaSource(NoteBlock block, out string path, out string diagnostic)
    {
        path = string.Empty;
        var tried = new List<string>();

        foreach (var candidate in new[] { block.Source, block.OriginalSource })
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            var normalized = candidate.Trim().Trim('"');
            if (tried.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }
            tried.Add(normalized);

            if (CanReadFile(normalized, out var error))
            {
                path = normalized;
                diagnostic = string.Empty;
                return true;
            }

            diagnostic = error;
            WriteMediaDiagnostic("Resolve readable media", normalized, error);
        }

        diagnostic = tried.Count == 0
            ? UiText.T("ファイルパスが登録されていません。", "No file path is registered.")
            : UiText.T("保存コピーと元ファイルのどちらも読み取れません。", "Neither the managed copy nor the original file can be read.");
        return false;
    }

    private static bool CanReadFile(string path, out string error)
    {
        error = string.Empty;
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                error = "FileNotFound";
                return false;
            }

            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            _ = stream.Length;
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name} (0x{ex.HResult:X8})";
            WriteMediaDiagnostic("Read test", path, ex);
            return false;
        }
    }

    private static void WriteMediaDiagnostic(string operation, string path, Exception ex)
        => WriteMediaDiagnostic(operation, path, $"{ex.GetType().Name} HRESULT=0x{ex.HResult:X8}: {ex.Message}");

    private static void WriteMediaDiagnostic(string operation, string path, string detail)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MvSticky", "Logs");
            Directory.CreateDirectory(dir);
            var safePath = string.IsNullOrWhiteSpace(path) ? "(none)" : Path.GetFileName(path);
            File.AppendAllText(Path.Combine(dir, "media_access.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{operation}] {safePath} {detail}{Environment.NewLine}", Encoding.UTF8);
        }
        catch
        {
            Debug.WriteLine($"MvSticky media diagnostic failed: {operation} {detail}");
        }
    }

    private static void ShowMediaAccessError(IReadOnlyList<string> failures, bool partialSuccess = false)
    {
        var heading = partialSuccess
            ? UiText.T("一部のメディアを開けませんでした。", "Some media files could not be opened.")
            : UiText.T("再生できるメディアファイルが見つかりません。", "No playable media files were found.");
        var details = failures.Count == 0 ? string.Empty : Environment.NewLine + string.Join(Environment.NewLine, failures.Take(8));
        MessageBox.Show(
            heading + details + Environment.NewLine + Environment.NewLine +
            UiText.T("保存コピーまたは元ファイルを確認し、必要ならメディアの右クリックメニューから再リンクしてください。",
                     "Check the managed copy or original file, then use Relink from the media context menu if needed."),
            "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static string GetPreferredDisplaySource(NoteBlock block)
    {
        if (!string.IsNullOrWhiteSpace(block.OriginalSource))
        {
            if (File.Exists(block.OriginalSource))
            {
                return block.OriginalSource;
            }

            if (File.Exists(block.Source))
            {
                return block.OriginalSource + "  (元ファイルなし / 保存コピー使用)";
            }

            return block.OriginalSource + "  (元ファイルなし)";
        }

        return block.Source;
    }

    private static string ResolveDisplaySource(string path, string originalSource)
    {
        if (!string.IsNullOrWhiteSpace(originalSource))
        {
            return originalSource;
        }

        return path;
    }

    private double GetDisplayCycleMediaScale()
        => _displayCycleMode == StickyDisplayCycleMode.DoubleSize ? 2.0 : 1.0;

    private double GetAvailableMediaHeight()
    {
        var noteHeight = ActualHeight > 0 ? ActualHeight : _normalDisplayBounds.Height * GetDisplayCycleMediaScale();
        var titleHeight = EstimateTitleHeight();
        var textHeight = EstimateTextHeight();
        var reserved = _note.IsEditMode ? 150.0 : 92.0;
        return Math.Max(120, noteHeight - titleHeight - textHeight - reserved);
    }

    private double GetMediaPreviewWidth()
    {
        var available = ActualWidth > 0 ? ActualWidth - 72 : _note.Width - 72;
        // 付箋枠を横に広げた時、メディアも一緒に広がるようにする。
        // 以前は最大360pxで止めていたが、v0.2.86以降は未指定メディアは付箋幅へ追従する。
        return Math.Max(180, available);
    }

    private double GetMaxMediaWidth()
    {
        var available = ActualWidth > 0 ? ActualWidth - 72 : _note.Width - 72;
        return Math.Max(180, available);
    }

    private double GetFillMediaWidth()
    {
        // 付箋内全表示では、通常カード用の -72px 余白を使わず、外枠2pt + 内枠1pt程度だけ残す。
        var available = ActualWidth > 0 ? ActualWidth - 8 : _note.Width - 8;
        return Math.Max(180, available);
    }

    private double GetBlockMediaWidth(NoteBlock block)
    {
        var max = GetMaxMediaWidth();
        if (IsEffectiveFullDisplay(block))
        {
            return GetFillMediaWidth();
        }

        return block.MediaWidth > 0
            ? Math.Clamp(block.MediaWidth * GetDisplayCycleMediaScale(), 120, max)
            : GetMediaPreviewWidth();
    }

    private double GetCarouselMediaFrameWidth(NoteBlock block)
    {
        if (IsEffectiveFullDisplay(block))
        {
            return GetFillMediaWidth();
        }

        // 複数メディア束は、明示的なメディア幅が残っていても付箋幅へ追従させる。
        // 右側サムネール列を含めた外枠幅として使う。
        return Math.Max(GetBlockMediaWidth(block), GetMaxMediaWidth());
    }

    private double GetCarouselMediaFrameHeight(NoteBlock block, double defaultHeight)
    {
        if (IsEffectiveFullDisplay(block))
        {
            return GetBlockMediaHeight(block, defaultHeight);
        }

        var explicitHeight = block.MediaHeight > 0
            ? block.MediaHeight * GetDisplayCycleMediaScale()
            : defaultHeight;
        var stretchHeight = explicitHeight;

        // 複数メディア束は、外側ScrollViewerではなく実際の表示行に収まる高さへ合わせる。
        // 以前は付箋全体の高さから大きく見積もり、外側ScrollViewerが勝手にスクロールして
        // 上部の ◀ / n/N / ▶ / ☷ / ☰ 操作バーが隠れることがあった。
        var scrollerHeight = _cardsScroller.ActualHeight;
        if (!_note.IsEditMode && scrollerHeight > 100)
        {
            var controlBarAndMargins = block.MediaFillNote ? 30.0 : 44.0;
            stretchHeight = Math.Max(defaultHeight, scrollerHeight - controlBarAndMargins);
        }
        else
        {
            var noteHeight = ActualHeight > 0 ? ActualHeight : _note.Height;
            var titleHeight = EstimateTitleHeight();
            var textHeight = EstimateTextHeight();
            var topAndPadding = _note.IsEditMode ? 170.0 : 126.0;
            stretchHeight = Math.Max(defaultHeight, noteHeight - titleHeight - textHeight - topAndPadding);
        }

        // ユーザー指定より利用可能領域が大きい場合だけ追従して伸ばす。
        var baseHeight = Math.Max(explicitHeight, stretchHeight);
        return Math.Clamp(baseHeight, 120, 900);
    }

    private double GetBlockMediaHeight(NoteBlock block, double defaultHeight)
    {
        if (block.Type == NoteBlockType.Url && block.MediaFillNote)
        {
            // In browser full-display mode the requested height includes the address bar.
            // Reserve the timestamp row, bottom resize-grip row, borders and padding so the
            // WebView2 HWND cannot cover the note's bottom frame or the resize control.
            var measuredCardsHeight = _cardsScroller.ActualHeight;
            if (measuredCardsHeight > 96)
            {
                return Math.Max(96, measuredCardsHeight - 2);
            }

            var noteHeight = ActualHeight > 0 ? ActualHeight : _note.Height;
            return Math.Max(96, noteHeight - 62);
        }

        if (IsEffectiveFullDisplay(block))
        {
            var available = ActualHeight > 0 ? ActualHeight - 26 : _note.Height - 26;
            return Math.Max(160, available);
        }

        var scale = GetDisplayCycleMediaScale();
        if (block.MediaHeight > 0)
        {
            return Math.Clamp(block.MediaHeight * scale, 70, 1200);
        }

        var effectiveDefault = defaultHeight * scale;
        if (_displayCycleMode == StickyDisplayCycleMode.DoubleSize && block.Type == NoteBlockType.Image)
        {
            var native = TryGetBitmapPixelSize(block.Source);
            if (native is Size nativeSize && nativeSize.Height > effectiveDefault)
            {
                effectiveDefault = Math.Min(nativeSize.Height, GetAvailableMediaHeight());
            }
        }

        return Math.Clamp(effectiveDefault, 70, 1200);
    }

    private static Size? TryGetBitmapPixelSize(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            var frame = decoder.Frames.FirstOrDefault();
            return frame is null || frame.PixelWidth <= 0 || frame.PixelHeight <= 0
                ? null
                : new Size(frame.PixelWidth, frame.PixelHeight);
        }
        catch
        {
            return null;
        }
    }

    private void SetMediaPreset(NoteBlock block, double widthRatio, double heightRatio)
    {
        block.MediaFillNote = false;
        block.MediaWidth = Math.Max(120, GetMaxMediaWidth() * widthRatio);
        block.MediaHeight = Math.Max(70, GetDefaultMediaHeight(block) * heightRatio);
        RenderCards();
        CaptureEditPanelSplitFromActuals();
        MarkChanged();
    }

    private void GrowMediaSize(NoteBlock block, double delta)
    {
        block.MediaFillNote = false;
        var currentWidth = GetBlockMediaWidth(block);
        var currentHeight = GetBlockMediaHeight(block, GetDefaultMediaHeight(block));
        block.MediaWidth = Math.Clamp(currentWidth + delta, 120, GetMaxMediaWidth());
        block.MediaHeight = Math.Clamp(currentHeight + delta * 0.58, 70, 1200);
        RenderCards();
        CaptureEditPanelSplitFromActuals();
        MarkChanged();
    }

    private void GrowMediaWidth(NoteBlock block, double delta)
    {
        block.MediaFillNote = false;
        var currentWidth = GetBlockMediaWidth(block);
        block.MediaWidth = Math.Round(Math.Clamp(currentWidth + delta, 120, GetMaxMediaWidth()), 1);
        RenderCards();
        CaptureEditPanelSplitFromActuals();
        MarkChanged();
    }

    private void ResetMediaWidth(NoteBlock block)
    {
        block.MediaFillNote = false;
        block.MediaWidth = 0;
        RenderCards();
        CaptureEditPanelSplitFromActuals();
        MarkChanged();
    }

    private void GrowMediaHeight(NoteBlock block, double delta)
    {
        block.MediaFillNote = false;
        var currentHeight = GetBlockMediaHeight(block, GetDefaultMediaHeight(block));
        block.MediaHeight = Math.Round(Math.Clamp(currentHeight + delta, 70, 1200), 1);
        RenderCards();
        CaptureEditPanelSplitFromActuals();
        MarkChanged();
    }

    private void ResetMediaHeight(NoteBlock block)
    {
        block.MediaFillNote = false;
        block.MediaHeight = 0;
        RenderCards();
        CaptureEditPanelSplitFromActuals();
        MarkChanged();
    }

    private void ResetMediaSize(NoteBlock block)
    {
        block.MediaFillNote = false;
        block.MediaWidth = 0;
        block.MediaHeight = 0;
        ResetMediaViewport(block);
        RenderCards();
        CaptureEditPanelSplitFromActuals();
        MarkChanged();
    }

    private double GetDefaultMediaHeight(NoteBlock block)
    {
        var inline = block.Type == NoteBlockType.Url || _inlinePreviewBlockId == block.Id;
        return block.Type switch
        {
            NoteBlockType.Image => 220,
            NoteBlockType.Video => inline ? 205 : 150,
            NoteBlockType.Audio => inline ? 170 : 132,
            NoteBlockType.Url => inline ? 260 : 150,
            NoteBlockType.File => 82,
            _ => 100
        };
    }

    private bool HasFillMediaBlock()
    {
        if (IsMediaDominantNote())
        {
            return true;
        }

        if (_note.IsEditMode)
        {
            return false;
        }

        var carouselMedia = GetCarouselMediaList();
        if (carouselMedia.Count > 1)
        {
            return GetCurrentCarouselMediaBlock()?.MediaFillNote == true;
        }

        return _note.Blocks.Any(x => x.MediaFillNote && IsResizableMedia(x));
    }

    private NoteBlock? GetPrimaryFillMediaBlock()
    {
        var carouselMedia = GetCarouselMediaList();
        if (carouselMedia.Count > 1)
        {
            var current = GetCurrentCarouselMediaBlock();
            return current?.MediaFillNote == true ? current : null;
        }

        return _note.Blocks.FirstOrDefault(x => x.MediaFillNote && IsResizableMedia(x));
    }


    private UIElement? CreateMediaTitleOverlay(NoteBlock block)
    {
        var title = _note.TitleText?.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        return new Border
        {
            HorizontalAlignment = WpfHorizontalAlignment.Left,
            VerticalAlignment = WpfVerticalAlignment.Top,
            Margin = new Thickness(8, 8, 84, 0),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(WpfColor.FromArgb(190, 0, 0, 0)),
            Padding = new Thickness(10, 4, 10, 4),
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = title,
                Foreground = WpfBrushes.White,
                FontSize = Math.Clamp(GetTitleFontSize(), 14, 30),
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                MaxWidth = Math.Max(120, GetBlockMediaWidth(block) - 120)
            }
        };
    }

    private void AddMediaTitleOverlay(Panel panel, NoteBlock block, int columnSpan = 1)
    {
        var overlay = CreateMediaTitleOverlay(block);
        if (overlay is null)
        {
            return;
        }

        if (columnSpan > 1)
        {
            Grid.SetColumnSpan(overlay, columnSpan);
        }

        panel.Children.Add(overlay);
    }

    private UIElement CreateMediaModeBadge(NoteBlock block)
    {
        var labels = new List<string>();

        if (IsEffectiveFullDisplay(block))
        {
            labels.Add("付箋内全表示");
        }
        else
        {
            labels.Add("通常表示");
        }

        if (block.MediaZoom is > 1.01 or < 0.99)
        {
            labels.Add($"表示 {block.MediaZoom:0.0}x");
        }

        if (block.Type == NoteBlockType.Url)
        {
            if (block.BrowserLoopEnabled)
            {
                labels.Add("ループ表示");
            }

            if (block.BrowserRefreshMinutes > 0)
            {
                labels.Add($"定期更新 {block.BrowserRefreshMinutes}分");
            }

            if (block.BrowserShowTimer)
            {
                var stamp = block.BrowserLastRefreshAt is DateTime last
                    ? last.ToString("HH:mm", CultureInfo.InvariantCulture)
                    : "--:--";
                labels.Add("タイマー表示 " + stamp);
            }
        }

        var compact = IsEffectiveFullDisplay(block);
        return new Border
        {
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = WpfVerticalAlignment.Top,
            Margin = compact ? new Thickness(0, 2, 2, 0) : new Thickness(0, 5, 5, 0),
            CornerRadius = new CornerRadius(compact ? 9 : 12),
            Background = new SolidColorBrush(WpfColor.FromArgb(205, 20, 20, 20)),
            Padding = compact ? new Thickness(5, 1, 5, 1) : new Thickness(8, 2, 8, 2),
            Child = new TextBlock
            {
                Text = "▣ " + string.Join(" / ", labels),
                FontSize = compact ? 9 : 10,
                Foreground = WpfBrushes.White,
                TextWrapping = TextWrapping.NoWrap
            }
        };
    }

    private WpfButton CreateBlockMenuButton(NoteBlock block)
    {
        var button = new WpfButton
        {
            Content = "☰",
            Width = 30,
            Height = 24,
            Padding = new Thickness(0),
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            ToolTip = "メニュー",
            Background = new SolidColorBrush(WpfColor.FromArgb(210, 24, 24, 28)),
            Foreground = WpfBrushes.White,
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(190, 230, 230, 235)),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = WpfVerticalAlignment.Top,
            Margin = new Thickness(0, 4, 4, 0),
            Focusable = false
        };

        button.Click += (_, e) =>
        {
            ShowBlockContextMenuWinForms(block);
            e.Handled = true;
        };

        button.PreviewMouseLeftButtonDown += (_, e) =>
        {
            ShowBlockContextMenuWinForms(block);
            e.Handled = true;
        };
        button.PreviewMouseRightButtonDown += (_, e) =>
        {
            ShowBlockContextMenuWinForms(block);
            e.Handled = true;
        };

        return button;
    }

    private UIElement BuildMediaCarouselCard(IReadOnlyList<NoteBlock> mediaBlocks)
    {
        ClampMediaCarouselIndex();
        var currentIndex = Math.Clamp(_note.MediaCarouselIndex, 0, mediaBlocks.Count - 1);
        var block = mediaBlocks[currentIndex];
        var isActive = _inlinePreviewBlockId == block.Id;
        var compactFill = IsEffectiveFullDisplay(block);

        var border = new Border
        {
            Margin = compactFill ? new Thickness(0) : _note.IsEditMode ? new Thickness(0, 4, 0, 0) : new Thickness(0, 2, 0, 0),
            Padding = compactFill ? new Thickness(1) : new Thickness(6),
            CornerRadius = compactFill ? new CornerRadius(1) : new CornerRadius(7),
            BorderThickness = compactFill ? new Thickness(0) : new Thickness(1),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(90, 60, 50, 30)),
            Background = compactFill
                ? WpfBrushes.Transparent
                : new SolidColorBrush(WpfColor.FromArgb(_note.IsEditMode ? (byte)72 : (byte)52, 255, 255, 255)),
            Tag = block.Id
        };

        var root = new Grid();

        var defaultHeight = GetCarouselDefaultMediaHeight(block, isActive) * GetDisplayCycleMediaScale();
        var frameWidth = GetCarouselMediaFrameWidth(block);
        var frameHeight = GetCarouselMediaFrameHeight(block, defaultHeight);
        var thumbnailStripWidth = compactFill ? 82.0 : 104.0;
        var previewWidth = mediaBlocks.Count > 1
            ? Math.Max(160, frameWidth - thumbnailStripWidth - 8)
            : frameWidth;

        UIElement preview;
        FrameworkElement? previewElement = null;
        if (block.Type == NoteBlockType.Image && File.Exists(block.Source))
        {
            preview = CreateImageCardPreview(block, previewWidth, frameHeight)
                      ?? CreateMissingMediaPanel("画像を表示できません", "🎨", blackBadgeText: true);
            if (isActive)
            {
                StartMediaCarouselImageTimer(block, mediaBlocks.Count);
            }
        }
        else if (block.Type == NoteBlockType.Video)
        {
            preview = CreateVideoCardPreview(block, isActive, previewWidth, frameHeight);
        }
        else if (block.Type == NoteBlockType.Audio)
        {
            preview = CreateAudioCardPreview(block, isActive, previewWidth, frameHeight);
        }
        else
        {
            preview = CreateFileCardPreview(block.Source, previewWidth, GetCardFontColor(), GetCardFontSize());
        }

        previewElement = preview as FrameworkElement;
        var mediaContent = mediaBlocks.Count > 1
            ? CreateMediaCarouselFrame(mediaBlocks, currentIndex, block, preview, frameWidth, frameHeight, thumbnailStripWidth, compactFill)
            : preview;

        var contentHost = new Grid();
        contentHost.Children.Add(mediaContent);

        var overlayButtons = new StackPanel
        {
            Orientation = WpfOrientation.Horizontal,
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = WpfVerticalAlignment.Top,
            Margin = new Thickness(0, 4, 4, 0)
        };

        var prev = CreateCarouselArrowButton("◀", () => MoveMediaCarousel(-1));
        prev.ToolTip = UiText.T("前のメディア", "Previous media");
        overlayButtons.Children.Add(prev);

        var next = CreateCarouselArrowButton("▶", () => MoveMediaCarousel(1));
        next.ToolTip = UiText.T("次のメディア", "Next media");
        overlayButtons.Children.Add(next);

        var listButton = CreateCarouselArrowButton("☷", () => ShowMediaCarouselListPopup(mediaBlocks));
        listButton.ToolTip = UiText.T("格納メディアリスト", "Stored media list");
        overlayButtons.Children.Add(listButton);

        var menuButton = CreateBlockMenuButton(block);
        menuButton.Width = 30;
        menuButton.Height = 23;
        menuButton.Margin = new Thickness(0);
        overlayButtons.Children.Add(menuButton);

        contentHost.Children.Add(overlayButtons);
        root.Children.Add(contentHost);

        if (ShouldShowMediaSizeResizeGrip(block, previewElement))
        {
            var sizePanel = new StackPanel { Orientation = WpfOrientation.Vertical };
            root.Children.Clear();
            sizePanel.Children.Add(contentHost);
            sizePanel.Children.Add(CreateMediaWidthResizeGrip(block, previewElement!));
            sizePanel.Children.Add(CreateMediaHeightResizeGrip(block, previewElement!, 0));
            root.Children.Add(sizePanel);
        }

        border.PreviewMouseRightButtonUp += (_, e) =>
        {
            ShowBlockContextMenuWinForms(block);
            e.Handled = true;
        };

        border.PreviewMouseLeftButtonDown += (_, e) =>
        {
            var originalSource = e.OriginalSource as DependencyObject;
            if (IsInsideButtonElement(originalSource) || IsInsideMediaViewportElement(originalSource))
            {
                return;
            }

            if (e.ClickCount >= 2)
            {
                HandleMediaDoubleClick(block);
                _dragMoved = false;
                _dragBlock = null;
                e.Handled = true;
                return;
            }

            _dragStart = e.GetPosition(this);
            _dragBlock = block;
            _dragMoved = false;
        };

        border.PreviewMouseMove += (_, e) =>
        {
            if (IsInsideMediaViewportElement(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (_isMediaHeightResizing || _isMediaWidthResizing || _carouselThumbDragBlockId.HasValue || _dragBlock != block || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var current = e.GetPosition(this);
            var dx = Math.Abs(current.X - _dragStart.X);
            var dy = Math.Abs(current.Y - _dragStart.Y);
            if (dx < 8 && dy < 8)
            {
                return;
            }

            StartMediaDrag(border, block);
            _dragBlock = null;
            _dragCandidate = false;
            _dragMoved = true;
            e.Handled = true;
        };

        border.MouseLeftButtonUp += (_, e) =>
        {
            var source = e.OriginalSource as DependencyObject;
            if (IsInsideButtonElement(source) || IsInsidePlaybackControl(source))
            {
                _dragMoved = false;
                _dragBlock = null;
                e.Handled = true;
                return;
            }

            if (_isMediaHeightResizing || _isMediaWidthResizing)
            {
                e.Handled = true;
                return;
            }

            if (!_dragMoved)
            {
                TryOpenPreview(block);
                e.Handled = true;
            }

            _dragMoved = false;
            _dragBlock = null;
        };

        border.Child = root;
        return border;
    }

    private static double GetCarouselDefaultMediaHeight(NoteBlock block, bool isActive)
    {
        return block.Type switch
        {
            NoteBlockType.Image => 220,
            NoteBlockType.Video => isActive ? 205 : 150,
            NoteBlockType.Audio => isActive ? 170 : 132,
            _ => 150
        };
    }

    private UIElement CreateMediaCarouselFrame(
        IReadOnlyList<NoteBlock> mediaBlocks,
        int currentIndex,
        NoteBlock currentBlock,
        UIElement preview,
        double frameWidth,
        double frameHeight,
        double thumbnailStripWidth,
        bool compactFill)
    {
        var frame = new Border
        {
            Width = frameWidth,
            Height = frameHeight,
            Margin = compactFill ? new Thickness(0) : new Thickness(0, 4, 0, 0),
            CornerRadius = new CornerRadius(compactFill ? 2 : 6),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(95, 255, 255, 255)),
            Background = new SolidColorBrush(WpfColor.FromArgb(48, 0, 0, 0)),
            ClipToBounds = true,
            ToolTip = UiText.T("右側のサムネール一覧からメディアを選択できます", "Select media from the thumbnail list on the right")
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(thumbnailStripWidth) });

        var previewLayer = new Grid { ClipToBounds = true };
        previewLayer.Children.Add(preview);
        Border? titleOverlay = null;
        if (ShouldCreateMediaCarouselTitleOverlay(currentBlock))
        {
            titleOverlay = CreateMediaCarouselTitleOverlay(mediaBlocks, currentIndex, frameWidth - thumbnailStripWidth, frameHeight);
            previewLayer.Children.Add(titleOverlay);
        }
        Grid.SetColumn(previewLayer, 0);
        grid.Children.Add(previewLayer);

        var strip = CreateMediaCarouselThumbnailStrip(mediaBlocks, currentIndex, frameHeight, thumbnailStripWidth);
        if (titleOverlay is not null)
        {
            strip.MouseEnter += (_, _) => titleOverlay.Visibility = WpfVisibility.Visible;
            strip.MouseLeave += (_, _) =>
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    if (!strip.IsMouseOver && !titleOverlay.IsMouseOver)
                    {
                        titleOverlay.Visibility = WpfVisibility.Collapsed;
                    }
                }));
            };
            titleOverlay.MouseLeave += (_, _) =>
            {
                if (!strip.IsMouseOver)
                {
                    titleOverlay.Visibility = WpfVisibility.Collapsed;
                }
            };
        }
        Grid.SetColumn(strip, 1);
        grid.Children.Add(strip);

        frame.PreviewMouseRightButtonUp += (_, e) =>
        {
            ShowBlockContextMenuWinForms(currentBlock);
            e.Handled = true;
        };

        frame.Child = grid;
        return frame;
    }

    private static bool ShouldCreateMediaCarouselTitleOverlay(NoteBlock currentBlock)
        => currentBlock.Type is NoteBlockType.Audio or NoteBlockType.Video;

    private Border CreateMediaCarouselTitleOverlay(IReadOnlyList<NoteBlock> mediaBlocks, int currentIndex, double previewWidth, double previewHeight)
    {
        var panel = new StackPanel { Orientation = WpfOrientation.Vertical };
        for (var i = 0; i < mediaBlocks.Count; i++)
        {
            var index = i;
            var title = GetCarouselDisplayTitle(mediaBlocks[i]);
            var selected = i == currentIndex;
            var row = new Border
            {
                Margin = new Thickness(0, 0, 0, 4),
                Padding = new Thickness(10, 7, 10, 7),
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(selected ? 3 : 0, 0, 0, 0),
                BorderBrush = new SolidColorBrush(WpfColor.FromRgb(124, 255, 138)),
                Background = new SolidColorBrush(selected ? WpfColor.FromArgb(92, 8, 90, 28) : WpfColor.FromArgb(20, 255, 255, 255)),
                Cursor = Cursors.Hand,
                ToolTip = title
            };
            row.Child = new TextBlock
            {
                Text = $"{index + 1}. {title}",
                FontSize = Math.Clamp(previewWidth / 28.0, 14, 18),
                FontWeight = selected ? FontWeights.Bold : FontWeights.Normal,
                Foreground = WpfBrushes.White,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 48
            };
            row.MouseLeftButtonUp += (_, e) =>
            {
                SelectMediaCarouselIndex(index, startPlayback: false);
                e.Handled = true;
            };
            panel.Children.Add(row);
        }

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = panel
        };

        return new Border
        {
            Visibility = WpfVisibility.Collapsed,
            Width = Math.Max(180, previewWidth * 0.82),
            MaxHeight = Math.Max(120, previewHeight * 0.78),
            HorizontalAlignment = WpfHorizontalAlignment.Left,
            VerticalAlignment = WpfVerticalAlignment.Top,
            Margin = new Thickness(14),
            Padding = new Thickness(10),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(165, 255, 255, 255)),
            Background = new SolidColorBrush(WpfColor.FromArgb(128, 12, 12, 16)),
            Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Opacity = 0.35 },
            Child = scroll
        };
    }

    private static string GetCarouselDisplayTitle(NoteBlock block)
    {
        var title = block.Title?.Trim().Trim('"');
        if (!string.IsNullOrWhiteSpace(title))
        {
            return Path.GetFileNameWithoutExtension(title);
        }

        foreach (var source in new[] { block.OriginalSource, block.Source })
        {
            if (string.IsNullOrWhiteSpace(source)) continue;
            var name = Path.GetFileNameWithoutExtension(source.Trim().Trim('"'));
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }

        return UiText.T("タイトルなし", "Untitled");
    }

    private UIElement CreateMediaCarouselThumbnailStrip(IReadOnlyList<NoteBlock> mediaBlocks, int currentIndex, double frameHeight, double stripWidth)
    {
        var scroll = new ScrollViewer
        {
            Width = stripWidth,
            Height = frameHeight,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Background = new SolidColorBrush(WpfColor.FromArgb(74, 20, 20, 24)),
            Padding = new Thickness(4, 4, 4, 4)
        };

        var panel = new StackPanel
        {
            Orientation = WpfOrientation.Vertical
        };

        for (var i = 0; i < mediaBlocks.Count; i++)
        {
            var index = i;
            var block = mediaBlocks[i];
            var item = CreateMediaCarouselThumbnailItem(block, index, mediaBlocks.Count, index == currentIndex, stripWidth - 16);
            item.AllowDrop = true;
            item.PreviewMouseLeftButtonDown += (_, e) =>
            {
                _dragBlock = null;
                _dragCandidate = false;
                _dragMoved = false;
                _carouselThumbDragBlockId = block.Id;
                _carouselThumbDragStartIndex = index;
                _carouselThumbDragStartPoint = e.GetPosition(this);
                _carouselThumbDragStarted = false;
                item.CaptureMouse();
                e.Handled = true;
            };
            item.PreviewMouseMove += (_, e) =>
            {
                if (_carouselThumbDragBlockId != block.Id || e.LeftButton != MouseButtonState.Pressed)
                {
                    return;
                }

                var current = e.GetPosition(this);
                var dx = Math.Abs(current.X - _carouselThumbDragStartPoint.X);
                var dy = Math.Abs(current.Y - _carouselThumbDragStartPoint.Y);
                if (dx < 8 && dy < 8)
                {
                    return;
                }

                _carouselThumbDragStarted = true;
                item.ReleaseMouseCapture();
                var data = new DataObject();
                data.SetData(CarouselDragBlockIdFormat, block.Id.ToString("D"));
                data.SetData(CarouselDragNoteIdFormat, _note.Id.ToString("D"));
                DragDrop.DoDragDrop(item, data, DragDropEffects.Move);
                _carouselThumbDragBlockId = null;
                _carouselThumbDragStartIndex = -1;
                _carouselThumbDragStarted = false;
                e.Handled = true;
            };
            item.PreviewMouseLeftButtonUp += (_, e) =>
            {
                item.ReleaseMouseCapture();
                if (_carouselThumbDragBlockId == block.Id && !_carouselThumbDragStarted)
                {
                    SelectMediaCarouselIndex(index, startPlayback: true);
                }

                _carouselThumbDragBlockId = null;
                _carouselThumbDragStartIndex = -1;
                _carouselThumbDragStarted = false;
                e.Handled = true;
            };
            item.PreviewDragOver += (_, e) =>
            {
                if (TryGetCarouselDragBlockId(e.Data, _note.Id, out var draggedId) && draggedId != block.Id)
                {
                    e.Effects = DragDropEffects.Move;
                    e.Handled = true;
                }
            };
            item.PreviewDrop += (_, e) =>
            {
                if (TryGetCarouselDragBlockId(e.Data, _note.Id, out var draggedId))
                {
                    var targetInsertIndex = index;
                    if (item.ActualHeight > 0 && e.GetPosition(item).Y > item.ActualHeight / 2.0)
                    {
                        targetInsertIndex = index + 1;
                    }

                    ReorderMediaCarousel(draggedId, targetInsertIndex);
                    e.Effects = DragDropEffects.Move;
                    e.Handled = true;
                }
            };
            item.PreviewMouseRightButtonUp += (_, e) =>
            {
                SelectMediaCarouselIndex(index, startPlayback: false);
                ShowBlockContextMenuWinForms(block);
                e.Handled = true;
            };
            panel.Children.Add(item);
        }

        scroll.Content = panel;
        return scroll;
    }

    private Border CreateMediaCarouselThumbnailItem(NoteBlock block, int index, int total, bool selected, double width)
    {
        var source = GetPreferredDisplaySource(block);
        var name = Path.GetFileName(source);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = source;
        }

        var item = new Border
        {
            Width = Math.Max(60, width),
            Height = 82,
            Margin = new Thickness(0, 0, 0, 6),
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(selected ? 2 : 1),
            BorderBrush = selected
                ? new SolidColorBrush(WpfColor.FromRgb(255, 174, 66))
                : new SolidColorBrush(WpfColor.FromArgb(115, 255, 255, 255)),
            Background = new SolidColorBrush(selected ? WpfColor.FromArgb(110, 255, 174, 66) : WpfColor.FromArgb(58, 255, 255, 255)),
            ToolTip = $"{index + 1}/{total}  {GetMediaKindLabel(block)}\n{source}",
            Cursor = Cursors.Hand
        };

        var grid = new Grid
        {
            ClipToBounds = true
        };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(19) });

        var visual = CreateMediaCarouselThumbnailVisual(block);
        Grid.SetRow(visual, 0);
        grid.Children.Add(visual);

        var badgeIcon = GetThumbnailMediaBadgeIcon(block);
        if (!string.IsNullOrWhiteSpace(badgeIcon))
        {
            var badge = new Border
            {
                Width = 24,
                Height = 24,
                Margin = new Thickness(4),
                HorizontalAlignment = WpfHorizontalAlignment.Left,
                VerticalAlignment = WpfVerticalAlignment.Top,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1.5),
                BorderBrush = new SolidColorBrush(WpfColor.FromArgb(245, 32, 32, 36)),
                Background = new SolidColorBrush(WpfColor.FromArgb(235, 252, 252, 248)),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = badgeIcon,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(WpfColor.FromArgb(245, 0, 0, 0)),
                    HorizontalAlignment = WpfHorizontalAlignment.Center,
                    VerticalAlignment = WpfVerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center
                }
            };
            Grid.SetRow(badge, 0);
            Panel.SetZIndex(badge, 5);
            grid.Children.Add(badge);
        }

        var label = new TextBlock
        {
            Text = $"{index + 1}. {Path.GetFileNameWithoutExtension(name)}",
            FontSize = 9,
            Foreground = WpfBrushes.White,
            Background = new SolidColorBrush(WpfColor.FromArgb(150, 0, 0, 0)),
            Padding = new Thickness(3, 1, 3, 1),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = WpfVerticalAlignment.Stretch
        };
        Grid.SetRow(label, 1);
        grid.Children.Add(label);

        item.Child = grid;
        return item;
    }

    private UIElement CreateMediaCarouselThumbnailVisual(NoteBlock block)
    {
        try
        {
            if (block.Type == NoteBlockType.Image && File.Exists(block.Source))
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(block.Source, UriKind.Absolute);
                bi.DecodePixelWidth = 160;
                bi.EndInit();
                bi.Freeze();

                return new WpfImage
                {
                    Source = bi,
                    Stretch = Stretch.UniformToFill,
                    HorizontalAlignment = WpfHorizontalAlignment.Stretch,
                    VerticalAlignment = WpfVerticalAlignment.Stretch,
                    ClipToBounds = true
                };
            }

            if (block.Type == NoteBlockType.Video)
            {
                var thumb = TryCreateShellThumbnailImage(block.Source, width: 160, height: 100);
                if (thumb is not null)
                {
                    return thumb;
                }
            }

            if (block.Type == NoteBlockType.Audio)
            {
                var art = TryCreateAudioArtworkImage(block.Source);
                if (art is not null)
                {
                    return art;
                }
            }
        }
        catch
        {
            // サムネール生成に失敗してもフォールバック表示へ進む。
        }

        var fallback = new Grid
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(32, 34, 38))
        };
        fallback.Children.Add(new TextBlock
        {
            Text = block.Type switch
            {
                NoteBlockType.Image => "IMG",
                NoteBlockType.Video => "MOV",
                NoteBlockType.Audio => "♪",
                _ => "MEDIA"
            },
            FontSize = block.Type == NoteBlockType.Audio ? 22 : 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(WpfColor.FromArgb(230, 255, 255, 255)),
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            VerticalAlignment = WpfVerticalAlignment.Center
        });
        return fallback;
    }

    private WpfButton CreateCarouselArrowButton(string text, Action action)
    {
        var button = new WpfButton
        {
            Content = text,
            Width = 30,
            Height = 23,
            Padding = new Thickness(0),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(WpfColor.FromArgb(210, 24, 24, 28)),
            Foreground = WpfBrushes.White,
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(180, 230, 230, 235)),
            BorderThickness = new Thickness(1),
            Focusable = false
        };

        button.PreviewMouseLeftButtonDown += (_, e) =>
        {
            action();
            e.Handled = true;
        };
        button.Click += (_, e) =>
        {
            // キーボード操作やテーマ差でClickだけ来た場合の保険。
            action();
            e.Handled = true;
        };
        return button;
    }

    private UIElement BuildCard(NoteBlock block)
    {
        var compactFill = IsEffectiveFullDisplay(block);
        var border = new Border
        {
            Margin = compactFill ? new Thickness(0) : _note.IsEditMode ? new Thickness(0, 4, 0, 0) : new Thickness(0, 2, 0, 0),
            Padding = compactFill ? new Thickness(0) : _note.IsEditMode ? new Thickness(7) : new Thickness(6),
            CornerRadius = compactFill ? new CornerRadius(1) : new CornerRadius(6),
            BorderThickness = compactFill ? new Thickness(0) : new Thickness(1),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(70, 60, 50, 30)),
            Background = compactFill
                ? WpfBrushes.Transparent
                : new SolidColorBrush(WpfColor.FromArgb(_note.IsEditMode ? (byte)72 : (byte)52, 255, 255, 255)),
            Tag = block.Id
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var textPanel = new StackPanel { Orientation = WpfOrientation.Vertical };

        var heavyInlineUrl = block.Type == NoteBlockType.Url && IsHeavyInlineBrowserUrl(block.Source);
        if (block.Type == NoteBlockType.Url && heavyInlineUrl)
        {
            block.BrowserThumbnailMode = true;
            block.BrowserInlineMode = false;
            StopInlineBrowserForBlock(block.Id);
        }

        // URLカードを描画するたびにBrowserInlineMode/_inlinePreviewBlockIdを強制ONにすると、
        // 画像・動画・音声をクリックしても直後の再描画でURL側がアクティブに戻り、
        // メディアのシングルクリック再生/停止が効かなくなる。
        // ここでは保存済み状態だけを参照し、状態変更はTryOpenPreview/メニュー操作側で行う。
        var inline = block.Type == NoteBlockType.Url
            ? !heavyInlineUrl && block.BrowserInlineMode
            : _inlinePreviewBlockId == block.Id;
        FrameworkElement? mediaPreviewElement = null;
        double mediaPreviewHeightOffset = 0.0;

        if (block.Type == NoteBlockType.Image && File.Exists(block.Source))
        {
            var image = CreateImageCardPreview(block, GetBlockMediaWidth(block), GetBlockMediaHeight(block, 220));
            if (image is not null)
            {
                textPanel.Children.Add(image);
                mediaPreviewElement = image as FrameworkElement;
            }
        }
        else if (block.Type == NoteBlockType.Video)
        {
            var video = CreateVideoCardPreview(block, inline, GetBlockMediaWidth(block), GetBlockMediaHeight(block, inline ? 205 : 150));
            textPanel.Children.Add(video);
            mediaPreviewElement = video as FrameworkElement;
        }
        else if (block.Type == NoteBlockType.Audio)
        {
            var audio = CreateAudioCardPreview(block, inline, GetBlockMediaWidth(block), GetBlockMediaHeight(block, inline ? 170 : 132));
            textPanel.Children.Add(audio);
            mediaPreviewElement = audio as FrameworkElement;
        }
        else if (block.Type == NoteBlockType.Url)
        {
            var urlWidth = GetBlockMediaWidth(block);
            var requestedUrlHeight = GetBlockMediaHeight(block, inline ? 260 : 150);
            var urlHeight = requestedUrlHeight;

            if (heavyInlineUrl)
            {
                var heavy = CreateHeavyUrlPlaceholder(block, urlWidth, Math.Max(110, urlHeight));
                textPanel.Children.Add(heavy);
                mediaPreviewElement = heavy as FrameworkElement;
            }
            else
            {
                if (inline)
                {
                    var addressBar = CreateInlineBrowserAddressBar(block);
                    if (addressBar is FrameworkElement addressBarElement)
                    {
                        addressBarElement.Margin = compactFill ? new Thickness(0, 0, 0, 1) : new Thickness(0, 2, 0, 2);
                    }

                    textPanel.Children.Add(addressBar);
                    var addressReserve = (IsEffectiveFullDisplay(block) ? 28 : 34) + 2;
                    urlHeight = Math.Max(80, requestedUrlHeight - addressReserve);
                    mediaPreviewHeightOffset = requestedUrlHeight - urlHeight;
                }

                var urlPreview = CreateUrlCardPreview(block, urlWidth, urlHeight, GetCardFontColor(), GetCardFontSize(), inline);
                textPanel.Children.Add(urlPreview);
                mediaPreviewElement = urlPreview as FrameworkElement;
            }
        }
        else if (block.Type == NoteBlockType.File)
        {
            textPanel.Children.Add(CreateFileCardPreview(block.Source, GetMediaPreviewWidth(), GetCardFontColor(), GetCardFontSize()));
        }

        if (ShouldShowMediaSizeResizeGrip(block, mediaPreviewElement))
        {
            textPanel.Children.Add(CreateMediaWidthResizeGrip(block, mediaPreviewElement!));
        }

        if (ShouldShowMediaHeightResizeGrip(block, mediaPreviewElement))
        {
            textPanel.Children.Add(CreateMediaHeightResizeGrip(block, mediaPreviewElement!, mediaPreviewHeightOffset));
        }

        Grid.SetColumn(textPanel, 0);
        grid.Children.Add(textPanel);

        border.PreviewMouseRightButtonUp += (_, e) =>
        {
            try
            {
                ShowBlockContextMenuWinForms(block);
                e.Handled = true;
            }
            catch
            {
                // 右クリックメニュー生成失敗でアプリを落とさない。
            }
        };

        border.PreviewMouseLeftButtonDown += (_, e) =>
        {
            var originalSource = e.OriginalSource as DependencyObject;
            if (IsInsideButtonElement(originalSource) || IsInsideMediaViewportElement(originalSource))
            {
                return;
            }

            if (e.ClickCount >= 2)
            {
                HandleMediaDoubleClick(block);
                _dragMoved = false;
                _dragBlock = null;
                e.Handled = true;
                return;
            }

            _dragStart = e.GetPosition(this);
            _dragBlock = block;
            _dragMoved = false;
        };

        border.PreviewMouseMove += (_, e) =>
        {
            if (IsInsideMediaViewportElement(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (_isMediaHeightResizing || _isMediaWidthResizing || _carouselThumbDragBlockId.HasValue || _dragBlock != block || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var current = e.GetPosition(this);
            var dx = Math.Abs(current.X - _dragStart.X);
            var dy = Math.Abs(current.Y - _dragStart.Y);
            if (dx < 8 && dy < 8)
            {
                return;
            }

            StartMediaDrag(border, block);
            _dragBlock = null;
            _dragCandidate = false;
            _dragMoved = true;
            e.Handled = true;
        };

        border.MouseLeftButtonUp += (_, e) =>
        {
            var source = e.OriginalSource as DependencyObject;
            if (IsInsideButtonElement(source) || IsInsidePlaybackControl(source))
            {
                // Playback controls live inside the media card. Do not let their
                // mouse-up bubble into the card click handler, otherwise the
                // media card is opened/toggled a second time and may also reach
                // unrelated attachment/duplicate handling paths.
                _dragMoved = false;
                _dragBlock = null;
                e.Handled = true;
                return;
            }

            if (_isMediaHeightResizing || _isMediaWidthResizing)
            {
                e.Handled = true;
                return;
            }

            if (!_dragMoved)
            {
                TryOpenPreview(block);
                e.Handled = true;
            }

            _dragMoved = false;
            _dragBlock = null;
        };

        if (IsResizableMedia(block))
        {
            var menuButton = CreateBlockMenuButton(block);
            Panel.SetZIndex(menuButton, 100);
            grid.Children.Add(menuButton);
        }

        border.Child = grid;
        return border;
    }

    private bool ShouldShowMediaSizeResizeGrip(NoteBlock block, FrameworkElement? mediaPreviewElement)
    {
        return _note.IsEditMode &&
               mediaPreviewElement is not null &&
               !IsEffectiveFullDisplay(block) &&
               !IsMediaDominantNote() &&
               IsResizableMedia(block);
    }

    private bool ShouldShowMediaHeightResizeGrip(NoteBlock block, FrameworkElement? mediaPreviewElement)
    {
        return ShouldShowMediaSizeResizeGrip(block, mediaPreviewElement);
    }

    private UIElement CreateMediaWidthResizeGrip(NoteBlock block, FrameworkElement previewElement)
    {
        var grip = new Border
        {
            Width = 86,
            Height = 10,
            MinHeight = 10,
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            Margin = new Thickness(0, 5, 0, 0),
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(WpfColor.FromArgb(125, 52, 72, 92)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(130, 255, 255, 255)),
            BorderThickness = new Thickness(1, 0, 1, 0),
            Cursor = Cursors.SizeWE,
            ToolTip = UiText.T("メディアの横幅を左右にドラッグして調整", "Drag left or right to resize the media width")
        };

        grip.Child = new TextBlock
        {
            Text = "↔",
            Foreground = new SolidColorBrush(WpfColor.FromArgb(210, 255, 255, 255)),
            FontSize = 10,
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            VerticalAlignment = WpfVerticalAlignment.Center,
            IsHitTestVisible = false
        };

        grip.MouseLeftButtonDown += (_, e) =>
        {
            _isMediaWidthResizing = true;
            _isMediaHeightResizing = false;
            _mediaHeightResizeBlock = null;
            _mediaWidthResizeBlock = block;
            _mediaWidthResizeStart = e.GetPosition(this);
            _mediaWidthResizeStartWidth = GetBlockMediaWidth(block);
            block.MediaFillNote = false;
            if (block.MediaWidth <= 0)
            {
                block.MediaWidth = _mediaWidthResizeStartWidth;
            }

            _dragBlock = null;
            _dragMoved = true;
            grip.CaptureMouse();
            e.Handled = true;
        };

        grip.MouseMove += (_, e) =>
        {
            if (!_isMediaWidthResizing || _mediaWidthResizeBlock != block)
            {
                return;
            }

            if (e.LeftButton != MouseButtonState.Pressed)
            {
                FinishMediaWidthResize(grip);
                e.Handled = true;
                return;
            }

            var current = e.GetPosition(this);
            var dx = current.X - _mediaWidthResizeStart.X;
            var newWidth = Math.Round(Math.Clamp(_mediaWidthResizeStartWidth + dx, 120, GetMaxMediaWidth()), 1);
            block.MediaWidth = newWidth;

            previewElement.Width = newWidth;
            previewElement.MaxWidth = newWidth;
            previewElement.InvalidateMeasure();
            _cardsScroller.InvalidateMeasure();
            _cardsPanel.InvalidateMeasure();
            e.Handled = true;
        };

        grip.MouseLeftButtonUp += (_, e) =>
        {
            if (_isMediaWidthResizing && _mediaWidthResizeBlock == block)
            {
                FinishMediaWidthResize(grip);
                e.Handled = true;
            }
        };

        return grip;
    }

    private void FinishMediaWidthResize(UIElement captureElement)
    {
        if (!_isMediaWidthResizing)
        {
            return;
        }

        _isMediaWidthResizing = false;
        _mediaWidthResizeBlock = null;
        captureElement.ReleaseMouseCapture();
        CaptureEditPanelSplitFromActuals();
        RenderCards();
        MarkChanged();
    }

    private UIElement CreateMediaHeightResizeGrip(NoteBlock block, FrameworkElement previewElement, double previewHeightOffset)
    {
        var grip = new Border
        {
            Height = 10,
            MinHeight = 10,
            Margin = new Thickness(0),
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(WpfColor.FromArgb(125, 72, 72, 78)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(130, 255, 255, 255)),
            BorderThickness = new Thickness(0, 1, 0, 1),
            Cursor = Cursors.SizeNS,
            ToolTip = "メディアの縦幅を上下にドラッグして調整"
        };

        grip.MouseLeftButtonDown += (_, e) =>
        {
            _isMediaHeightResizing = true;
            _isMediaWidthResizing = false;
            _mediaWidthResizeBlock = null;
            _mediaHeightResizeBlock = block;
            _mediaHeightResizeStart = e.GetPosition(this);
            _mediaHeightResizeStartHeight = GetBlockMediaHeight(block, GetDefaultMediaHeight(block));
            block.MediaFillNote = false;
            if (block.MediaHeight <= 0)
            {
                block.MediaHeight = _mediaHeightResizeStartHeight;
            }

            _dragBlock = null;
            _dragMoved = true;
            grip.CaptureMouse();
            e.Handled = true;
        };

        grip.MouseMove += (_, e) =>
        {
            if (!_isMediaHeightResizing || _mediaHeightResizeBlock != block)
            {
                return;
            }

            if (e.LeftButton != MouseButtonState.Pressed)
            {
                FinishMediaHeightResize(grip);
                e.Handled = true;
                return;
            }

            var current = e.GetPosition(this);
            var dy = current.Y - _mediaHeightResizeStart.Y;
            var newHeight = Math.Round(Math.Clamp(_mediaHeightResizeStartHeight + dy, 70, 1200), 1);
            block.MediaHeight = newHeight;

            var visualHeight = Math.Max(40, newHeight - previewHeightOffset);
            previewElement.Height = visualHeight;
            previewElement.MaxHeight = visualHeight;
            previewElement.InvalidateMeasure();
            _cardsScroller.InvalidateMeasure();
            _cardsPanel.InvalidateMeasure();
            e.Handled = true;
        };

        grip.MouseLeftButtonUp += (_, e) =>
        {
            if (_isMediaHeightResizing && _mediaHeightResizeBlock == block)
            {
                FinishMediaHeightResize(grip);
                e.Handled = true;
            }
        };

        return grip;
    }

    private void FinishMediaHeightResize(UIElement captureElement)
    {
        if (!_isMediaHeightResizing)
        {
            return;
        }

        _isMediaHeightResizing = false;
        _mediaHeightResizeBlock = null;
        captureElement.ReleaseMouseCapture();
        CaptureEditPanelSplitFromActuals();
        RenderCards();
        MarkChanged();
    }

    private void OpenBlockWithDefaultApp(NoteBlock block)
    {
        if (!TryResolveReadableMediaSource(block, out var target, out var diagnostic))
        {
            ShowMediaAccessError(new[] { $"{GetCarouselDisplayTitle(block)}: {diagnostic}" });
            return;
        }

        OpenSource(target);
    }

    private void HandleMediaDoubleClick(NoteBlock block)
    {
        if (block.Type == NoteBlockType.Image && TryGetImageLinkUrl(block, out var linkUrl))
        {
            OpenSource(linkUrl);
            return;
        }

        OpenBlockWithDefaultApp(block);
    }

    private static bool TryGetImageLinkUrl(NoteBlock block, out string linkUrl)
    {
        linkUrl = (block.LinkUrl ?? string.Empty).Trim();
        return block.Type == NoteBlockType.Image &&
               Uri.TryCreate(linkUrl, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    private void OpenUrlInSpecificBrowser(NoteBlock block, string browserName)
    {
        var url = NormalizeBrowserUrl(block.Source);
        if (string.IsNullOrWhiteSpace(url))
        {
            url = GetPreferredExistingSource(block);
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        var candidates = GetBrowserExecutableCandidates(browserName);
        foreach (var candidate in candidates)
        {
            try
            {
                var fileName = Environment.ExpandEnvironmentVariables(candidate);
                var isPath = fileName.Contains(Path.DirectorySeparatorChar) || fileName.Contains(Path.AltDirectorySeparatorChar);
                if (isPath && !File.Exists(fileName))
                {
                    continue;
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = "--new-window \"" + url + "\"",
                    UseShellExecute = !isPath
                });
                return;
            }
            catch
            {
            }
        }

        OpenSource(url);
    }

    private static IEnumerable<string> GetBrowserExecutableCandidates(string browserName)
    {
        return browserName.ToLowerInvariant() switch
        {
            "chrome" => new[]
            {
                @"%ProgramFiles%\Google\Chrome\Application\chrome.exe",
                @"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe",
                @"%LOCALAPPDATA%\Google\Chrome\Application\chrome.exe",
                "chrome.exe"
            },
            "edge" => new[]
            {
                @"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe",
                @"%ProgramFiles%\Microsoft\Edge\Application\msedge.exe",
                @"%LOCALAPPDATA%\Microsoft\Edge\Application\msedge.exe",
                "msedge.exe"
            },
            "firefox" => new[]
            {
                @"%ProgramFiles%\Mozilla Firefox\firefox.exe",
                @"%ProgramFiles(x86)%\Mozilla Firefox\firefox.exe",
                @"%LOCALAPPDATA%\Mozilla Firefox\firefox.exe",
                "firefox.exe"
            },
            _ => Array.Empty<string>()
        };
    }

    private void StartMediaDrag(UIElement dragSource, NoteBlock block)
    {
        try
        {
            var data = new DataObject();
            var preferred = GetPreferredExistingSource(block);
            if (File.Exists(preferred))
            {
                data.SetData(WpfDataFormats.FileDrop, new[] { preferred });
            }

            data.SetText(preferred);
            _suppressInternalMediaDrop = true;
            DragDrop.DoDragDrop(dragSource, data, WpfDragDropEffects.Copy);
        }
        catch
        {
            // D&D開始に失敗してもアプリは継続。
        }
        finally
        {
            _suppressInternalMediaDrop = false;
        }
    }

    private WpfContextMenu BuildBlockContextMenu(NoteBlock block)
    {
        var menu = new WpfContextMenu();

        var preview = new WpfMenuItem { Header = "プレビュー/開く" };
        preview.Click += (_, _) => TryOpenPreview(block);
        menu.Items.Add(preview);

        if (block.Type == NoteBlockType.Url)
        {
            var copyCurrent = new WpfMenuItem
            {
                Header = "現在表示を新規付箋へコピー"
            };
            copyCurrent.Click += (_, _) => _ = CopyCurrentBrowserViewToNewNoteAsync(block);
            menu.Items.Add(copyCurrent);
        }

        if (IsResizableMedia(block))
        {
            AddMediaDisplayMenu(menu, block);
            menu.Items.Add(new WpfSeparator());
        }

        if (block.Type == NoteBlockType.Url)
        {
            var refreshNow = new WpfMenuItem { Header = "ブラウザを更新" };
            refreshNow.Click += (_, _) => ReloadInlineBrowser(block);
            menu.Items.Add(refreshNow);

            var setDisplayedUrl = new WpfMenuItem { Header = "表示されたURLを設定" };
            setDisplayedUrl.Click += (_, _) => SetBlockUrlToCurrentBrowser(block);
            menu.Items.Add(setDisplayedUrl);

            var refresh = new WpfMenuItem
            {
                Header = block.BrowserRefreshMinutes > 0
                    ? $"ブラウザ内定期更新: {block.BrowserRefreshMinutes}分"
                    : "ブラウザ内定期更新..."
            };
            refresh.Click += (_, _) => OpenBrowserRefreshSettings(block);
            menu.Items.Add(refresh);

            var timer = new WpfMenuItem
            {
                Header = "ブラウザ内タイマー表示",
                IsCheckable = true,
                IsChecked = block.BrowserShowTimer
            };
            timer.Click += (_, _) =>
            {
                block.BrowserShowTimer = !block.BrowserShowTimer;
                RenderCards();
                MarkChanged();
            };
            menu.Items.Add(timer);

            var loop = new WpfMenuItem
            {
                Header = "ループ表示",
                IsCheckable = true,
                IsChecked = block.BrowserLoopEnabled
            };
            loop.Click += (_, _) =>
            {
                block.BrowserLoopEnabled = !block.BrowserLoopEnabled;
                RenderCards();
                MarkChanged();
            };
            menu.Items.Add(loop);

            menu.Items.Add(new WpfSeparator());
        }

        var copyMedia = new WpfMenuItem { Header = "メディアをクリップボードへコピー" };
        copyMedia.Click += (_, _) => CopyBlockToClipboard(block, copyAsFileDrop: true);
        menu.Items.Add(copyMedia);

        var copyPath = new WpfMenuItem { Header = "パス/URLをコピー" };
        copyPath.Click += (_, _) => CopyBlockToClipboard(block, copyAsFileDrop: false);
        menu.Items.Add(copyPath);

        var openFolder = new WpfMenuItem { Header = "コピー元の場所を開く" };
        openFolder.Click += (_, _) =>
        {
            var preferred = GetPreferredExistingSource(block);
            if (File.Exists(preferred))
            {
                var dir = Path.GetDirectoryName(preferred);
                if (!string.IsNullOrWhiteSpace(dir)) OpenSource(dir);
            }
            else
            {
                OpenSource(preferred);
            }
        };
        menu.Items.Add(openFolder);

        var openStoredCopy = new WpfMenuItem { Header = "保存コピーの場所を開く" };
        openStoredCopy.Click += (_, _) =>
        {
            if (File.Exists(block.Source))
            {
                var dir = Path.GetDirectoryName(block.Source);
                if (!string.IsNullOrWhiteSpace(dir)) OpenSource(dir);
            }
            else
            {
                OpenSource(block.Source);
            }
        };
        menu.Items.Add(openStoredCopy);

        menu.Items.Add(new WpfSeparator());

        var remove = new WpfMenuItem { Header = "このメディアを削除" };
        remove.Click += (_, _) =>
        {
            _note.Blocks.Remove(block);
            RenderCards();
            MarkChanged();
        };
        menu.Items.Add(remove);

        AddWpfMenuTitle(menu, UiText.T("MvSticky メディア操作", "MvSticky Media Actions"));
        TryApplyDarkContextMenuStyle(menu);
        return menu;
    }

    private static bool IsResizableMedia(NoteBlock block)
    {
        return block.Type is NoteBlockType.Url or NoteBlockType.Image or NoteBlockType.Video or NoteBlockType.Audio;
    }

    private void AddMediaDisplayMenu(WpfContextMenu menu, NoteBlock block)
    {
        var full = new WpfMenuItem
        {
            Header = block.MediaFillNote ? "枠内表示" : "付箋内全表示"
        };
        full.Click += (_, _) =>
        {
            block.MediaFillNote = !block.MediaFillNote;
            RenderCards();
            MarkChanged();
        };
        menu.Items.Add(full);

        var size = new WpfMenuItem { Header = "メディアサイズ" };
        size.Items.Add(CreateMediaSizeMenuItem("小さめ", block, 0.62, 0.70));
        size.Items.Add(CreateMediaSizeMenuItem("標準", block, 1.0, 1.0));
        size.Items.Add(CreateMediaSizeMenuItem("大きめ", block, 1.25, 1.25));
        size.Items.Add(CreateMediaSizeMenuItem("特大", block, 1.60, 1.55));
        size.Items.Add(new WpfSeparator());

        var grow = new WpfMenuItem { Header = "少し大きく" };
        grow.Click += (_, _) => GrowMediaSize(block, 40);
        size.Items.Add(grow);

        var shrink = new WpfMenuItem { Header = "少し小さく" };
        shrink.Click += (_, _) => GrowMediaSize(block, -40);
        size.Items.Add(shrink);

        size.Items.Add(new WpfSeparator());

        var growWidth = new WpfMenuItem { Header = "横幅を少し広げる" };
        growWidth.Click += (_, _) => GrowMediaWidth(block, 40);
        size.Items.Add(growWidth);

        var shrinkWidth = new WpfMenuItem { Header = "横幅を少し縮める" };
        shrinkWidth.Click += (_, _) => GrowMediaWidth(block, -40);
        size.Items.Add(shrinkWidth);

        var resetWidth = new WpfMenuItem { Header = "横幅をリセット" };
        resetWidth.Click += (_, _) => ResetMediaWidth(block);
        size.Items.Add(resetWidth);

        size.Items.Add(new WpfSeparator());

        var growHeight = new WpfMenuItem { Header = "縦幅を少し広げる" };
        growHeight.Click += (_, _) => GrowMediaHeight(block, 40);
        size.Items.Add(growHeight);

        var shrinkHeight = new WpfMenuItem { Header = "縦幅を少し縮める" };
        shrinkHeight.Click += (_, _) => GrowMediaHeight(block, -40);
        size.Items.Add(shrinkHeight);

        var resetHeight = new WpfMenuItem { Header = "縦幅をリセット" };
        resetHeight.Click += (_, _) => ResetMediaHeight(block);
        size.Items.Add(resetHeight);

        size.Items.Add(new WpfSeparator());

        var reset = new WpfMenuItem { Header = "サイズをリセット" };
        reset.Click += (_, _) => ResetMediaSize(block);
        size.Items.Add(reset);

        var resetViewport = new WpfMenuItem { Header = "中身の拡縮/位置をリセット" };
        resetViewport.Click += (_, _) =>
        {
            ResetMediaViewport(block);
            RenderCards();
            MarkChanged();
        };
        size.Items.Add(resetViewport);

        menu.Items.Add(size);
    }

    private WpfMenuItem CreateMediaSizeMenuItem(string header, NoteBlock block, double widthRatio, double heightRatio)
    {
        var item = new WpfMenuItem { Header = header };
        item.Click += (_, _) => SetMediaPreset(block, widthRatio, heightRatio);
        return item;
    }

    private void OpenBrowserRefreshSettings(NoteBlock block)
    {
        var dialog = new BrowserRefreshSettingsWindow(block)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            if (block.BrowserRefreshMinutes > 0)
            {
                _ = RefreshUrlThumbnailAsync(block, force: true);
            }

            RenderCards();
            MarkChanged();
            UpdateBackgroundTimerState();
        }
    }

    private async Task RefreshUrlThumbnailAsync(NoteBlock block, bool force, bool fitCurrentFrame = false)
    {
        var browserUrl = NormalizeBrowserUrl(block.Source);
        if (block.Type != NoteBlockType.Url || string.IsNullOrWhiteSpace(browserUrl))
        {
            return;
        }

        if (!force && !string.IsNullOrWhiteSpace(block.BrowserThumbnailPath) && File.Exists(block.BrowserThumbnailPath))
        {
            return;
        }

        _refreshingUrlBlocks.Add(block.Id);
        _ = Dispatcher.BeginInvoke(new Action(RenderCards));

        try
        {
            Directory.CreateDirectory(BrowserThumbnailDir);
            var path = GetBrowserThumbnailPath(block);

            var viewportWidth = (int)Math.Round(GetBlockMediaWidth(block));
            var viewportHeight = (int)Math.Round(GetBlockMediaHeight(block, GetDefaultMediaHeight(block)));
            viewportWidth = Math.Clamp(viewportWidth, 320, 2400);
            viewportHeight = Math.Clamp(viewportHeight, 180, 1800);

            var zoom = block.MediaZoom is >= 0.25 and <= 5.0 ? block.MediaZoom : 1.0;
            if (fitCurrentFrame)
            {
                // F5でサムネイル再撮影する場合は、古い内部ズーム/移動を残さず枠いっぱいに戻す。
                ResetMediaViewport(block);
                zoom = 1.0;
            }

            var capture = new WebThumbnailCaptureWindow();
            await capture.CaptureAsync(browserUrl, path, viewportWidth, viewportHeight, zoom);

            block.BrowserThumbnailPath = path;
            block.BrowserLastRefreshAt = DateTime.Now;
            block.BrowserLastAutoRefreshSkippedAt = null;
        }
        catch
        {
            // WebView2 Runtime未導入、サイト側ブロック、ネットワーク失敗などは付箋表示を維持して無視。
        }
        finally
        {
            _refreshingUrlBlocks.Remove(block.Id);
            Dispatcher.Invoke(() =>
            {
                RenderCards();
                MarkChanged();
            });
        }
    }

    private static string GetBrowserThumbnailPath(NoteBlock block)
    {
        return Path.Combine(BrowserThumbnailDir, block.Id.ToString("N") + ".png");
    }

    private async Task CheckBrowserRefreshesAsync()
    {
        // A slow WebView script/navigation can outlive the timer interval.
        if (_browserRefreshCheckInProgress) return;
        _browserRefreshCheckInProgress = true;
        try
        {
            var now = DateTime.Now;
            foreach (var block in _note.Blocks.Where(x => x.Type == NoteBlockType.Url && x.BrowserRefreshMinutes > 0 && !IsHeavyInlineBrowserUrl(x.Source)).ToList())
            {
                var last = block.BrowserLastRefreshAt ?? DateTime.MinValue;
                if (now - last < TimeSpan.FromMinutes(Math.Max(1, block.BrowserRefreshMinutes)))
                {
                    continue;
                }

                if (_inlineBrowsers.TryGetValue(block.Id, out var browser))
                {
                    if (await IsBrowserPlayingMediaAsync(browser))
                    {
                        // YouTubeなどで動画/音声を視聴中の場合は、自動更新で再生を壊さない。
                        MarkBrowserAutoRefreshSkipped(block, now);
                        continue;
                    }

                    await ReloadBrowserContentAsync(block, forceNavigateIfNeeded: true);
                }
                else
                {
                    _ = RefreshUrlThumbnailAsync(block, force: true);
                }
            }

            foreach (var pair in _inlineBrowsers.ToList())
            {
                var block = _note.Blocks.FirstOrDefault(x => x.Id == pair.Key);
                if (block is null)
                {
                    try { pair.Value.Dispose(); } catch { }
                    _inlineBrowsers.Remove(pair.Key);
                    _browserRefreshStatusLabels.Remove(pair.Key);
                    _browserZoomLabels.Remove(pair.Key);
                    _browserColorSchemeLabels.Remove(pair.Key);
                    continue;
                }

                if (block.BrowserLoopEnabled && block.BrowserRefreshMinutes > 0 && block.BrowserLastRefreshAt is DateTime last &&
                    now - last >= TimeSpan.FromMinutes(Math.Max(1, block.BrowserRefreshMinutes)))
                {
                    if (await IsBrowserPlayingMediaAsync(pair.Value))
                    {
                        MarkBrowserAutoRefreshSkipped(block, now);
                        continue;
                    }

                    await ReloadBrowserContentAsync(block, forceNavigateIfNeeded: true);
                }
            }
        }
        catch
        {
            // 自動更新タイマーの例外で付箋全体を落とさない。
        }
        finally { _browserRefreshCheckInProgress = false; }
    }

    private static void CopyBlockToClipboard(NoteBlock block, bool copyAsFileDrop)
    {
        try
        {
            var preferred = GetPreferredExistingSource(block);
            if (copyAsFileDrop && File.Exists(preferred))
            {
                var collection = new System.Collections.Specialized.StringCollection
                {
                    preferred
                };
                WpfClipboard.SetFileDropList(collection);
                return;
            }

            WpfClipboard.SetText(preferred);
        }
        catch
        {
            // クリップボードが他プロセスに使用されている場合は無視。
        }
    }

    private void TryOpenPreview(NoteBlock block)
    {
        if (block.Type == NoteBlockType.Url)
        {
            if (IsHeavyInlineBrowserUrl(block.Source))
            {
                OpenBlockWithDefaultApp(block);
                return;
            }

            var isCurrentInline = block.BrowserInlineMode;
            if (isCurrentInline)
            {
                block.BrowserInlineMode = false;
                StopInlineBrowserForBlock(block.Id);
                RenderCards();
                MarkChanged();
                return;
            }

            CloseInlineBrowsersExcept(block.Id);
            CloseNonBrowserInlinePreview();
            block.BrowserThumbnailMode = false;
            block.BrowserInlineMode = true;
            _inlinePreviewBlockId = block.Id;
            block.BrowserLastRefreshAt = DateTime.Now;
            RenderCards();
            MarkChanged();
            return;
        }

        if (block.Type == NoteBlockType.Audio || block.Type == NoteBlockType.Video)
        {
            StartOrToggleStickyMediaPlayback(block, continuous: false);
            return;
        }

        if (block.Type == NoteBlockType.Image)
        {
            var opening = _inlinePreviewBlockId != block.Id;
            if (opening)
            {
                CloseInlineBrowsersExcept();
                _inlinePreviewBlockId = block.Id;
            }
            else
            {
                _inlinePreviewBlockId = null;
            }

            RenderCards();
            MarkChanged();
            return;
        }

        if (TryStartExternalPreview(block.Source))
        {
            return;
        }

        if (TryResolveReadableMediaSource(block, out var playablePath, out var diagnostic))
        {
            OpenSource(playablePath);
        }
        else
        {
            ShowMediaAccessError(new[] { $"{GetCarouselDisplayTitle(block)}: {diagnostic}" });
        }
    }

    private static bool IsDocumentPageImage(NoteBlock block)
    {
        return block.Type == NoteBlockType.Image &&
               !string.IsNullOrWhiteSpace(block.OriginalSource) &&
               block.OriginalSource.Contains("#page=", StringComparison.OrdinalIgnoreCase);
    }

    private UIElement? CreateImageCardPreview(NoteBlock block, double previewWidth, double previewHeight)
    {
        var path = block.Source;
        try
        {
            if (!File.Exists(path))
            {
                return CreateMissingMediaPanel("画像ファイルが見つかりません", "🎨", blackBadgeText: true);
            }

            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(path, UriKind.Absolute);
            bi.DecodePixelWidth = (int)Math.Max(240, previewWidth * 1.4);
            bi.EndInit();
            bi.Freeze();

            var root = new Grid
            {
                Width = previewWidth,
                Height = previewHeight,
                MinHeight = Math.Min(120, previewHeight),
                MaxHeight = previewHeight,
                Margin = new Thickness(0),
                ClipToBounds = true
            };

            var image = new WpfImage
            {
                Source = bi,
                MaxHeight = previewHeight,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = WpfHorizontalAlignment.Center,
                VerticalAlignment = IsDocumentPageImage(block)
                    ? WpfVerticalAlignment.Top
                    : WpfVerticalAlignment.Center
            };
            ApplyMediaViewportTransform(image, block);
            AttachMediaViewportHandlers(image, block, isBrowser: false);

            root.Children.Add(new Border
            {
                Background = new SolidColorBrush(WpfColor.FromArgb(35, 0, 0, 0)),
                CornerRadius = new CornerRadius(4),
                ClipToBounds = true,
                Child = image
            });

            root.Children.Add(CreateBadge("🎨", WpfColor.FromArgb(230, 255, 255, 255), WpfColor.FromArgb(230, 25, 25, 25)));
            root.Children.Add(CreateMediaModeBadge(block));
            AddMediaTitleOverlay(root, block);
            return root;
        }
        catch
        {
            return CreateMissingMediaPanel("画像を表示できません", "🎨", blackBadgeText: true);
        }
    }

    private UIElement CreateVideoCardPreview(NoteBlock block, bool inlinePreview, double previewWidth, double previewHeight)
    {
        var source = block.Source;

        var root = new Border
        {
            Width = previewWidth,
            Height = previewHeight,
            Margin = new Thickness(0),
            CornerRadius = new CornerRadius(block.MediaFillNote ? 2 : 5),
            Background = new SolidColorBrush(WpfColor.FromRgb(33, 34, 38)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(120, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            ClipToBounds = true
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });

        var left = CreateFilmStrip(previewHeight);
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var center = new Grid
        {
            ClipToBounds = true,
            Background = new SolidColorBrush(WpfColor.FromRgb(28, 29, 33))
        };

        if (inlinePreview && _playbackBlockId == block.Id)
        {
            center.Children.Add(CreateStickyMediaPlaybackSurface(block, isVideo: true));
        }
        else
        {
            center.Children.Add(CreateVideoThumbnailLayer(source));
        }

        AddVideoThumbnailOverlays(center, source, showPlay: !inlinePreview);
        ApplyMediaViewportTransform(center, block);
        AttachMediaViewportHandlers(center, block, isBrowser: false);

        Grid.SetColumn(center, 1);
        grid.Children.Add(center);

        var right = CreateFilmStrip(previewHeight);
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);

        var modeBadge = CreateMediaModeBadge(block);
        Grid.SetColumnSpan(modeBadge, 3);
        grid.Children.Add(modeBadge);
        AddMediaTitleOverlay(grid, block, 3);

        root.Child = grid;
        return root;
    }

    private static void ResetVideoThumbnail(Grid center, string source)
    {
        try
        {
            foreach (var child in center.Children.OfType<WpfMediaElement>().ToList())
            {
                try
                {
                    child.Stop();
                }
                catch
                {
                }
            }

            center.Children.Clear();
            center.Children.Add(CreateVideoThumbnailLayer(source));
            AddVideoThumbnailOverlays(center, source, showPlay: true);
        }
        catch
        {
            // 停止後のサムネイル復帰に失敗してもアプリは継続。
        }
    }

    private static void AddVideoThumbnailOverlays(Grid center, string source, bool showPlay)
    {
        if (showPlay)
        {
            center.Children.Add(CreatePlayTriangle());
        }

        center.Children.Add(new TextBlock
        {
            Text = Path.GetExtension(source).ToUpperInvariant().TrimStart('.'),
            FontSize = 10,
            Foreground = new SolidColorBrush(WpfColor.FromArgb(210, 255, 255, 255)),
            Background = new SolidColorBrush(WpfColor.FromArgb(95, 0, 0, 0)),
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = WpfVerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 8, 6),
            Padding = new Thickness(4, 1, 4, 1)
        });

        if (VideoLikelyHasAudio(source))
        {
            center.Children.Add(CreateBadge("♫", WpfColor.FromArgb(215, 38, 38, 38), WpfColor.FromArgb(245, 255, 255, 255)));
        }
    }

    private static UIElement CreateVideoThumbnailLayer(string source)
    {
        var thumb = TryCreateShellThumbnailImage(source, width: 520, height: 300);
        if (thumb is not null)
        {
            return new Border
            {
                Background = new SolidColorBrush(WpfColor.FromRgb(18, 19, 22)),
                Child = thumb
            };
        }

        return new Grid
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(28, 29, 33))
        };
    }

    private static WpfImage? TryCreateShellThumbnailImage(string path, int width, int height)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        IntPtr hBitmap = IntPtr.Zero;
        try
        {
            var guid = typeof(IShellItemImageFactory).GUID;
            SHCreateItemFromParsingName(path, IntPtr.Zero, ref guid, out var factory);

            factory.GetImage(
                new NativeSize { cx = width, cy = height },
                ShellItemImageFactoryFlags.BiggerSizeOk,
                out hBitmap);

            if (hBitmap == IntPtr.Zero)
            {
                return null;
            }

            var source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();

            return new WpfImage
            {
                Source = source,
                Stretch = Stretch.UniformToFill,
                HorizontalAlignment = WpfHorizontalAlignment.Stretch,
                VerticalAlignment = WpfVerticalAlignment.Stretch,
                ClipToBounds = true
            };
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
            {
                DeleteObject(hBitmap);
            }
        }
    }

    private UIElement CreateAudioCardPreview(NoteBlock block, bool inlinePreview, double previewWidth, double previewHeight)
    {
        var source = block.Source;
        var root = new Border
        {
            Width = previewWidth,
            Height = previewHeight,
            Margin = new Thickness(0),
            CornerRadius = new CornerRadius(block.MediaFillNote ? 2 : 5),
            Background = new SolidColorBrush(WpfColor.FromArgb(135, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(80, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            ClipToBounds = true
        };

        var grid = new Grid();

        var artwork = TryCreateAudioArtworkImage(source);
        if (artwork is not null)
        {
            grid.Children.Add(artwork);
            grid.Children.Add(new Border
            {
                Background = new SolidColorBrush(WpfColor.FromArgb(80, 0, 0, 0))
            });
        }
        else
        {
            grid.Children.Add(CreateAudioFallbackVisual());
        }

        grid.Children.Add(new TextBlock
        {
            Text = "♪  AUDIO",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Opacity = artwork is null ? 0.70 : 0.90,
            Foreground = artwork is null
                ? new SolidColorBrush(WpfColor.FromRgb(30, 30, 30))
                : new SolidColorBrush(WpfColor.FromRgb(245, 245, 245)),
            VerticalAlignment = WpfVerticalAlignment.Center,
            HorizontalAlignment = WpfHorizontalAlignment.Center
        });

        grid.Children.Add(CreateBadge("♪", WpfColor.FromArgb(215, 255, 255, 255), WpfColor.FromArgb(245, 0, 0, 0)));

        if (inlinePreview && _playbackBlockId == block.Id)
        {
            grid.Children.Add(CreateStickyMediaPlaybackSurface(block, isVideo: false));
        }

        grid.Children.Add(CreateMediaModeBadge(block));
        AddMediaTitleOverlay(grid, block);
        ApplyMediaViewportTransform(grid, block);
        AttachMediaViewportHandlers(grid, block, isBrowser: false);

        root.Child = grid;
        return root;
    }

    private static UIElement CreateAudioFallbackVisual()
    {
        var grid = new Grid();

        var bars = new StackPanel
        {
            Orientation = WpfOrientation.Horizontal,
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            VerticalAlignment = WpfVerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 20),
            Opacity = 0.38
        };
        foreach (var h in new[] { 10, 18, 26, 16, 22, 12, 28, 19, 14, 21, 11 })
        {
            bars.Children.Add(new Border
            {
                Width = 5,
                Height = h,
                Margin = new Thickness(2, 0, 2, 0),
                Background = new SolidColorBrush(WpfColor.FromRgb(30, 30, 30)),
                CornerRadius = new CornerRadius(2)
            });
        }
        grid.Children.Add(bars);

        return grid;
    }

    private static UIElement? TryCreateAudioArtworkImage(string source)
    {
        try
        {
            var bytes = TryReadId3v2AttachedPicture(source);
            if (bytes is null || bytes.Length == 0)
            {
                return null;
            }

            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.StreamSource = new MemoryStream(bytes);
            bi.DecodePixelWidth = 420;
            bi.EndInit();
            bi.Freeze();

            return new WpfImage
            {
                Source = bi,
                Stretch = Stretch.UniformToFill,
                HorizontalAlignment = WpfHorizontalAlignment.Stretch,
                VerticalAlignment = WpfVerticalAlignment.Stretch,
                ClipToBounds = true
            };
        }
        catch
        {
            return null;
        }
    }

    private static byte[]? TryReadId3v2AttachedPicture(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        using var fs = File.OpenRead(path);
        Span<byte> header = stackalloc byte[10];
        if (fs.Read(header) != 10)
        {
            return null;
        }

        if (header[0] != (byte)'I' || header[1] != (byte)'D' || header[2] != (byte)'3')
        {
            return null;
        }

        var major = header[3];
        var tagSize = ReadSynchsafeInt(header.Slice(6, 4));
        if (tagSize <= 0 || tagSize > 32 * 1024 * 1024)
        {
            return null;
        }

        var tag = new byte[tagSize];
        var read = fs.Read(tag, 0, tag.Length);
        if (read <= 0)
        {
            return null;
        }

        var offset = 0;
        while (offset + 10 <= read)
        {
            var frameId = System.Text.Encoding.ASCII.GetString(tag, offset, 4);
            if (string.IsNullOrWhiteSpace(frameId) || frameId.All(c => c == '\0'))
            {
                break;
            }

            var frameSize = major == 4
                ? ReadSynchsafeInt(new ReadOnlySpan<byte>(tag, offset + 4, 4))
                : ReadBigEndianInt(new ReadOnlySpan<byte>(tag, offset + 4, 4));

            if (frameSize <= 0 || offset + 10 + frameSize > read)
            {
                break;
            }

            if (frameId == "APIC")
            {
                var picture = ExtractApicPayload(tag, offset + 10, frameSize);
                if (picture is not null)
                {
                    return picture;
                }
            }

            offset += 10 + frameSize;
        }

        return null;
    }

    private static byte[]? ExtractApicPayload(byte[] tag, int start, int length)
    {
        if (length < 8)
        {
            return null;
        }

        var pos = start + 1; // text encoding
        var end = start + length;

        while (pos < end && tag[pos] != 0)
        {
            pos++;
        }
        pos++; // MIME null terminator

        if (pos >= end)
        {
            return null;
        }

        pos++; // picture type

        while (pos < end && tag[pos] != 0)
        {
            pos++;
        }
        pos++; // description null terminator

        if (pos >= end)
        {
            return null;
        }

        var imageLength = end - pos;
        var image = new byte[imageLength];
        Buffer.BlockCopy(tag, pos, image, 0, imageLength);
        return image;
    }

    private static int ReadSynchsafeInt(ReadOnlySpan<byte> bytes)
    {
        return ((bytes[0] & 0x7F) << 21) |
               ((bytes[1] & 0x7F) << 14) |
               ((bytes[2] & 0x7F) << 7) |
               (bytes[3] & 0x7F);
    }

    private static int ReadBigEndianInt(ReadOnlySpan<byte> bytes)
    {
        return (bytes[0] << 24) |
               (bytes[1] << 16) |
               (bytes[2] << 8) |
               bytes[3];
    }

    private UIElement CreateHeavyUrlPlaceholder(NoteBlock block, double width, double height)
    {
        var panel = new Border
        {
            Width = width,
            Height = height,
            Margin = new Thickness(0),
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(100, 80, 80, 80)),
            Background = new SolidColorBrush(WpfColor.FromArgb(150, 24, 26, 30))
        };

        var stack = new StackPanel { Orientation = WpfOrientation.Vertical };
        stack.Children.Add(new TextBlock
        {
            Text = "このURLは付箋内ブラウザを停止しています",
            Foreground = WpfBrushes.White,
            FontWeight = FontWeights.SemiBold,
            FontSize = Math.Max(12, GetCardFontSize())
        });
        stack.Children.Add(new TextBlock
        {
            Text = "X / Twitter系ページはWebView2内で重くなりやすいため、安全のため外部ブラウザで開いてください。",
            Foreground = new SolidColorBrush(WpfColor.FromRgb(210, 214, 226)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
            FontSize = Math.Max(10, GetCardFontSize() - 2)
        });
        stack.Children.Add(new TextBlock
        {
            Text = NormalizeBrowserUrl(block.Source),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(170, 205, 255)),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 8, 0, 0),
            FontSize = Math.Max(10, GetCardFontSize() - 2)
        });
        stack.Children.Add(new TextBlock
        {
            Text = "ダブルクリックで外部ブラウザを開きます。右クリックメニューから削除できます。",
            Foreground = new SolidColorBrush(WpfColor.FromRgb(210, 214, 226)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
            FontSize = Math.Max(10, GetCardFontSize() - 3)
        });

        panel.Child = stack;
        return panel;
    }

    private UIElement CreateUrlCardPreview(NoteBlock block, double previewWidth, double height, string fontColor, double fontSize, bool inlinePreview)
    {
        var url = block.Source;
        var host = "URL";
        try
        {
            var normalized = NormalizeBrowserUrl(url);
            if (!string.IsNullOrWhiteSpace(normalized) && Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
            {
                host = string.IsNullOrWhiteSpace(uri.Host) ? uri.Scheme : uri.Host;
            }
        }
        catch
        {
        }

        var effectiveFullDisplay = IsEffectiveFullDisplay(block);
        var root = new Border
        {
            Width = previewWidth,
            Height = height,
            Margin = new Thickness(0),
            CornerRadius = new CornerRadius(effectiveFullDisplay ? 0 : 5),
            Background = effectiveFullDisplay
                ? WpfBrushes.Transparent
                : new SolidColorBrush(WpfColor.FromArgb(120, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(80, 0, 0, 0)),
            BorderThickness = effectiveFullDisplay ? new Thickness(0) : new Thickness(1),
            ClipToBounds = true
        };

        var grid = new Grid { ClipToBounds = true };
        var footerHeight = effectiveFullDisplay || inlinePreview ? 0 : 42;
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Math.Max(80, height - footerHeight)) });
        grid.RowDefinitions.Add(new RowDefinition { Height = footerHeight > 0 ? GridLength.Auto : new GridLength(0) });

        if (inlinePreview)
        {
            var browser = CreateInlineBrowser(block, previewWidth, Math.Max(80, height - footerHeight));
            Grid.SetRow(browser, 0);
            grid.Children.Add(browser);
        }
        else
        {
            var thumb = CreateBrowserThumbnailLayer(block, previewWidth, Math.Max(80, height - footerHeight));
            Grid.SetRow(thumb, 0);
            grid.Children.Add(thumb);
        }

        var footer = new Grid
        {
            Height = 42,
            Background = new SolidColorBrush(WpfColor.FromArgb(150, 245, 255, 250)),
            Margin = new Thickness(0)
        };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var icon = new TextBlock
        {
            Text = inlinePreview ? "🌐" : "URL",
            FontSize = inlinePreview ? 20 : 12,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            VerticalAlignment = WpfVerticalAlignment.Center,
            Foreground = MakeBrush(fontColor, 255)
        };
        Grid.SetColumn(icon, 0);
        footer.Children.Add(icon);

        var panel = new StackPanel
        {
            VerticalAlignment = WpfVerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        var foreground = MakeBrush(fontColor, 255);
        panel.Children.Add(new TextBlock
        {
            Text = host,
            FontSize = Math.Max(10, fontSize),
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = foreground
        });
        panel.Children.Add(new TextBlock
        {
            Text = url,
            FontSize = Math.Max(8, fontSize - 2),
            Opacity = 0.72,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = foreground
        });
        Grid.SetColumn(panel, 1);
        footer.Children.Add(panel);

        if (block.BrowserShowTimer)
        {
            footer.Children.Add(CreateBrowserTimerBadge(block));
        }

        if (footerHeight > 0)
        {
            Grid.SetRow(footer, 1);
            grid.Children.Add(footer);
        }

        grid.Children.Add(CreateMediaModeBadge(block));
        AddMediaTitleOverlay(grid, block);

        root.Child = grid;
        return root;
    }

    private UIElement CreateBrowserThumbnailLayer(NoteBlock block, double previewWidth, double previewHeight)
    {
        var grid = new Grid
        {
            Width = previewWidth,
            Height = previewHeight,
            Background = new SolidColorBrush(WpfColor.FromRgb(24, 26, 30)),
            ClipToBounds = true
        };

        if (!string.IsNullOrWhiteSpace(block.BrowserThumbnailPath) && File.Exists(block.BrowserThumbnailPath))
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(block.BrowserThumbnailPath, UriKind.Absolute);
                bi.DecodePixelWidth = (int)Math.Max(240, previewWidth * 1.4);
                bi.EndInit();
                bi.Freeze();

                var image = new WpfImage
                {
                    Source = bi,
                    Stretch = Stretch.UniformToFill,
                    HorizontalAlignment = WpfHorizontalAlignment.Center,
                    VerticalAlignment = WpfVerticalAlignment.Center
                };
                ApplyMediaViewportTransform(image, block);
                AttachMediaViewportHandlers(image, block, isBrowser: false);
                grid.Children.Add(image);
            }
            catch
            {
                grid.Children.Add(CreateInlineMessage("URLサムネイルを表示できません"));
            }
        }
        else
        {
            grid.Children.Add(CreateInlineMessage(UiText.T(
                "WebView2でサムネイル準備中...",
                "Preparing WebView2 thumbnail...")));
        }

        if (block.BrowserRefreshMinutes > 0)
        {
            grid.Children.Add(CreateSmallCornerBadge($"更新 {block.BrowserRefreshMinutes}分"));
        }

        if (block.BrowserLoopEnabled)
        {
            grid.Children.Add(CreateSmallCornerBadge("LOOP", bottom: true));
        }

        if (string.IsNullOrWhiteSpace(block.BrowserThumbnailPath) || !File.Exists(block.BrowserThumbnailPath))
        {
            AttachMediaViewportHandlers(grid, block, isBrowser: false);
        }

        return grid;
    }

    private UIElement CreateInlineBrowser(NoteBlock block, double previewWidth, double height)
    {
        var browserHost = new Grid
        {
            Width = previewWidth,
            Height = height,
            MaxWidth = previewWidth,
            MaxHeight = height,
            Background = new SolidColorBrush(WpfColor.FromRgb(24, 26, 30)),
            ClipToBounds = true
        };

        var url = NormalizeBrowserUrl(block.Source);
        if (string.IsNullOrWhiteSpace(url))
        {
            browserHost.Children.Add(CreateInlineMessage("このURLは付箋内ブラウザで表示できません"));
            return browserHost;
        }

        // While WebView2 initializes, show the latest captured page instead of an empty frame.
        // Hide only the first WebView2 surface until NavigationCompleted so its initial white
        // background does not cover the cached page preview.
        var showStartupThumbnail =
            !_inlineBrowserNavigatedUrls.ContainsKey(block.Id) &&
            !string.IsNullOrWhiteSpace(block.BrowserThumbnailPath) &&
            File.Exists(block.BrowserThumbnailPath);
        if (showStartupThumbnail)
        {
            var startupPreview = LoadBitmapSource(
                block.BrowserThumbnailPath,
                (int)Math.Max(320, previewWidth * 1.4));
            if (startupPreview is not null)
            {
                browserHost.Children.Add(new WpfImage
                {
                    Source = startupPreview,
                    Stretch = Stretch.UniformToFill,
                    IsHitTestVisible = false
                });
            }
        }

        try
        {
            if (!_inlineBrowsers.TryGetValue(block.Id, out var browser))
            {
                browser = new WebView2
                {
                    DefaultBackgroundColor = System.Drawing.Color.White
                };
                browser.ZoomFactorChanged += (_, _) => UpdateBrowserZoomFromControl(block, browser);
                _inlineBrowsers[block.Id] = browser;
            }

            DetachElementFromParent(browser);

            browser.Width = previewWidth;
            browser.Height = height;
            if (showStartupThumbnail)
            {
                browser.Visibility = WpfVisibility.Hidden;
            }
            else if (browser.Visibility != WpfVisibility.Visible)
            {
                browser.Visibility = WpfVisibility.Visible;
            }
            browserHost.Loaded += (_, _) =>
            {
                ResizeInlineBrowserToHost(browserHost, browser);
                _ = Dispatcher.BeginInvoke(new Action(() => ResizeInlineBrowserToHost(browserHost, browser)), DispatcherPriority.ApplicationIdle);
                _ = StabilizeInlineBrowserLayoutAsync(browserHost, browser);
            };
            browserHost.SizeChanged += (_, _) =>
            {
                ResizeInlineBrowserToHost(browserHost, browser);
                _ = StabilizeInlineBrowserLayoutAsync(browserHost, browser);
            };
            try
            {
                browser.ZoomFactor = block.MediaZoom is >= 0.25 and <= 5.0 ? block.MediaZoom : 1.0;
            }
            catch
            {
            }

            browser.PreviewKeyDown -= OnInlineBrowserPreviewKeyDown;
            browser.PreviewKeyDown += OnInlineBrowserPreviewKeyDown;

            if (!Equals(browser.Tag, "MvStickyWebView2DirectOperation"))
            {
                AttachMediaViewportHandlers(browser, block, isBrowser: true);
                browser.Tag = "MvStickyWebView2DirectOperation";
            }

            browserHost.Children.Add(browser);
            _ = NavigateInlineBrowserAsync(browser, block);
        }
        catch
        {
            browserHost.Children.Add(CreateInlineMessage("このURLは付箋内ブラウザで表示できません"));
        }

        if (block.BrowserLoopEnabled)
        {
            browserHost.Children.Add(CreateSmallCornerBadge("LOOP", bottom: true));
        }

        return browserHost;
    }

    private UIElement CreateInlineBrowserAddressBar(NoteBlock block)
    {
        var compact = IsEffectiveFullDisplay(block);
        var bar = new Grid
        {
            Background = new SolidColorBrush(WpfColor.FromArgb(245, 18, 19, 24)),
            Margin = new Thickness(0),
            Height = compact ? 28 : 34
        };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var home = CreateAddressBarButton("⌂", 30);
        home.ToolTip = UiText.T("設定URLに戻る", "Go to the saved URL");
        home.FontSize = compact ? 13 : 15;
        home.Click += (_, _) =>
        {
            NavigateInlineBrowserHome(block);
        };
        Grid.SetColumn(home, 0);
        bar.Children.Add(home);

        var browserRefresh = CreateAddressBarButton("↻", 30);
        browserRefresh.ToolTip = UiText.T("ブラウザ内を更新", "Reload the browser content");
        browserRefresh.FontSize = compact ? 13 : 15;
        browserRefresh.Click += (_, _) => _ = ReloadBrowserContentAsync(block, forceNavigateIfNeeded: true);
        ApplyBrowserRefreshButtonState(browserRefresh, block);
        Grid.SetColumn(browserRefresh, 1);
        bar.Children.Add(browserRefresh);

        var box = new WpfTextBox
        {
            Text = block.Source,
            Margin = new Thickness(4, compact ? 2 : 3, 4, compact ? 2 : 3),
            Padding = new Thickness(6, 2, 6, 2),
            FontSize = compact ? 11 : 12,
            Background = new SolidColorBrush(WpfColor.FromRgb(30, 32, 38)),
            Foreground = WpfBrushes.White,
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(86, 90, 108)),
            CaretBrush = WpfBrushes.White,
            VerticalContentAlignment = WpfVerticalAlignment.Center
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                NavigateFromAddressBar(block, box.Text);
                e.Handled = true;
            }
        };
        box.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
        };
        Grid.SetColumn(box, 2);
        bar.Children.Add(box);

        var status = new TextBlock
        {
            Text = GetBrowserRefreshStatusText(block),
            Foreground = _refreshingUrlBlocks.Contains(block.Id)
                ? new SolidColorBrush(WpfColor.FromRgb(255, 220, 90))
                : new SolidColorBrush(WpfColor.FromRgb(190, 194, 208)),
            FontSize = compact ? 12 : 13.2,
            VerticalAlignment = WpfVerticalAlignment.Center,
            Margin = new Thickness(4, 0, 6, 0)
        };
        _browserRefreshStatusLabels[block.Id] = status;
        Grid.SetColumn(status, 3);
        bar.Children.Add(status);

        var zoom = new TextBlock
        {
            Text = GetBrowserZoomText(block),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(170, 216, 255)),
            FontSize = compact ? 11 : 12,
            VerticalAlignment = WpfVerticalAlignment.Center,
            Margin = new Thickness(2, 0, 6, 0),
            ToolTip = UiText.T("ブラウザ拡大率（Ctrl+ホイールで変更）", "Browser zoom (change with Ctrl+mouse wheel)")
        };
        _browserZoomLabels[block.Id] = zoom;
        Grid.SetColumn(zoom, 4);
        bar.Children.Add(zoom);

        var colorScheme = new TextBlock
        {
            Text = BrowserColorSchemeStore.GetDisplayText(GetCurrentBrowserUrl(block), compact),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(255, 218, 120)),
            FontSize = compact ? 10.5 : 11.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = WpfVerticalAlignment.Center,
            Margin = new Thickness(2, 0, 6, 0),
            ToolTip = UiText.T("WebView2配色（右上メニューでダークモードを設定）", "WebView2 color scheme (configure dark mode in the top-right menu)")
        };
        _browserColorSchemeLabels[block.Id] = colorScheme;
        Grid.SetColumn(colorScheme, 5);
        bar.Children.Add(colorScheme);
        UpdateBrowserColorSchemeLabel(block);

        var go = CreateAddressBarButton("移動", compact ? 42 : 48);
        go.Click += (_, _) => NavigateFromAddressBar(block, box.Text);
        Grid.SetColumn(go, 6);
        bar.Children.Add(go);

        var refresh = CreateAddressBarButton("更新", compact ? 42 : 48);
        refresh.ToolTip = UiText.T("ブラウザ内を更新", "Reload the browser content");
        refresh.Click += (_, _) => _ = ReloadBrowserContentAsync(block, forceNavigateIfNeeded: true);
        ApplyBrowserRefreshButtonState(refresh, block);
        Grid.SetColumn(refresh, 7);
        bar.Children.Add(refresh);

        var favorite = CreateAddressBarButton("★", 30);
        favorite.ToolTip = UiText.T("お気に入り", "Favorites");
        favorite.FontSize = compact ? 13 : 14;
        favorite.Foreground = new SolidColorBrush(WpfColor.FromRgb(255, 226, 86));
        favorite.Click += (_, _) => ShowBrowserFavoritesMenu(block);
        Grid.SetColumn(favorite, 8);
        bar.Children.Add(favorite);

        var extensions = CreateAddressBarButton("🧩", 32);
        extensions.ToolTip = UiText.T("内部ブラウザ拡張機能", "Inline browser extensions");
        extensions.FontSize = compact ? 12 : 14;
        extensions.Click += (_, _) => OpenBrowserExtensionManager(block);
        extensions.PreviewMouseRightButtonDown += async (_, e) =>
        {
            e.Handled = true;
            await BrowserExtensionQuickMenuService.ShowAsync(
                extensions,
                () => _inlineBrowsers.TryGetValue(block.Id, out var browser) ? browser : null,
                this,
                () => OpenBrowserExtensionManager(block),
                () => DiagnoseBrowserImagesAsync(block),
                () => ReloadBrokenBrowserImagesAsync(block),
                () => ReloadBrowserContentAsync(block, forceNavigateIfNeeded: true),
                () => GetCurrentBrowserUrl(block),
                () => ApplyBrowserColorSchemeToOpenNotesAsync(),
                () => UpdateBrowserColorSchemeLabel(block));
        };
        Grid.SetColumn(extensions, 9);
        bar.Children.Add(extensions);

        var menu = CreateAddressBarButton("☰", 30);
        menu.ToolTip = UiText.T("メニュー", "Menu");
        menu.Click += (_, _) => ShowBlockContextMenuWinForms(block);
        menu.PreviewMouseLeftButtonDown += (_, e) =>
        {
            ShowBlockContextMenuWinForms(block);
            e.Handled = true;
        };
        Grid.SetColumn(menu, 10);
        bar.Children.Add(menu);

        return bar;
    }

    private void ShowBrowserFavoritesMenu(NoteBlock block)
    {
        if (block.Type != NoteBlockType.Url)
        {
            return;
        }

        var menu = CreateDarkWinFormsMenu();
        WinFormsToolStripMenuItem? hoveredFavoriteItem = null;

        menu.KeyDown += (_, e) =>
        {
            if (e.KeyCode == System.Windows.Forms.Keys.Delete && hoveredFavoriteItem?.Tag is Guid favoriteId)
            {
                BrowserFavorites.Remove(favoriteId);
                menu.Close();
                e.Handled = true;
            }
        };

        menu.Items.Add(CreateWinFormsMenuItem("お気に入りに登録", () =>
        {
            var url = GetCurrentBrowserUrl(block);
            if (string.IsNullOrWhiteSpace(url))
            {
                url = NormalizeBrowserUrl(block.Source);
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            BrowserFavorites.AddOrUpdate(url, GetCurrentBrowserTitle(block, url));
            MarkChanged();
        }));
        menu.Items.Add(new WinFormsToolStripSeparator());

        var favorites = BrowserFavorites.Load();
        if (favorites.Count == 0)
        {
            var empty = new WinFormsToolStripMenuItem("登録お気に入りなし")
            {
                Enabled = false
            };
            menu.Items.Add(empty);
        }
        else
        {
            foreach (var favorite in favorites)
            {
                var label = CreateFavoriteMenuLabel(favorite);
                var item = CreateWinFormsMenuItem(label, () =>
                {
                    BrowserFavorites.Touch(favorite.Id);
                    NavigateFromAddressBar(block, favorite.Url);
                });
                item.Tag = favorite.Id;
                item.ToolTipText = favorite.Url + "\nマウスを乗せてDeleteで削除";
                item.MouseEnter += (_, _) => hoveredFavoriteItem = item;
                menu.Items.Add(item);
            }
        }

        ShowDarkWinFormsMenu(menu);
    }

    private static string CreateFavoriteMenuLabel(BrowserFavorite favorite)
    {
        var title = string.IsNullOrWhiteSpace(favorite.Title) ? favorite.Url : favorite.Title.Trim();
        title = title.Replace("\r", " ").Replace("\n", " ");
        if (title.Length > 42) title = title[..42] + "...";
        return "★ " + title;
    }

    private string GetCurrentBrowserUrl(NoteBlock block)
    {
        try
        {
            if (_inlineBrowsers.TryGetValue(block.Id, out var browser) && browser.CoreWebView2 is not null)
            {
                var source = browser.CoreWebView2.Source;
                if (!string.IsNullOrWhiteSpace(source))
                {
                    return source;
                }
            }
        }
        catch
        {
        }

        return NormalizeBrowserUrl(block.Source);
    }

    private void CaptureCurrentBrowserPageTitle(NoteBlock block, Microsoft.Web.WebView2.Wpf.WebView2 browser)
    {
        try
        {
            var title = browser.CoreWebView2?.DocumentTitle?.Trim();
            if (string.IsNullOrWhiteSpace(title) || string.Equals(block.Title, title, StringComparison.Ordinal))
            {
                return;
            }

            block.Title = title;
            block.BrowserLastRefreshAt = DateTime.Now;
            if (!_suppressChange)
            {
                _note.UpdatedAt = DateTime.Now;
                NoteChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        catch
        {
            // A transient WebView2 shutdown/navigation race must not affect browsing.
        }
    }

    private string GetCurrentBrowserTitle(NoteBlock block, string fallbackUrl)
    {
        try
        {
            if (_inlineBrowsers.TryGetValue(block.Id, out var browser) && browser.CoreWebView2 is not null)
            {
                var title = browser.CoreWebView2.DocumentTitle;
                if (!string.IsNullOrWhiteSpace(title))
                {
                    return title;
                }
            }
        }
        catch
        {
        }

        try
        {
            var uri = new Uri(fallbackUrl);
            return string.IsNullOrWhiteSpace(uri.Host) ? fallbackUrl : uri.Host;
        }
        catch
        {
            return fallbackUrl;
        }
    }

    private void OpenBrowserExtensionManager(NoteBlock block)
    {
        var window = new BrowserExtensionManagerWindow(
            () => _inlineBrowsers.TryGetValue(block.Id, out var browser) ? browser : null,
            url => NavigateFromAddressBar(block, url))
        {
            Owner = this
        };
        window.Show();
    }


    private async Task<string> DiagnoseBrowserImagesAsync(NoteBlock block)
    {
        if (!_inlineBrowsers.TryGetValue(block.Id, out var browser) || browser.CoreWebView2 is null)
        {
            return "付箋内ブラウザがまだ作成されていません。";
        }

        const string script = @"(() => {
            const images = Array.from(document.images || []);
            const broken = images.filter(x => x.complete && x.naturalWidth === 0);
            const pending = images.filter(x => !x.complete);
            const hidden = images.filter(x => { const r=x.getBoundingClientRect(); const s=getComputedStyle(x); return r.width < 2 || r.height < 2 || s.display === 'none' || s.visibility === 'hidden'; });
            const hosts = {};
            for (const img of broken) { try { const u=new URL(img.currentSrc || img.src, location.href); hosts[u.host]=(hosts[u.host]||0)+1; } catch {} }
            return { total: images.length, loaded: images.filter(x=>x.naturalWidth>0).length, broken: broken.length, pending: pending.length, hidden: hidden.length, hosts };
        })();";
        try
        {
            var json = await browser.CoreWebView2.ExecuteScriptAsync(script);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var total = root.TryGetProperty("total", out var t) ? t.GetInt32() : 0;
            var loaded = root.TryGetProperty("loaded", out var l) ? l.GetInt32() : 0;
            var broken = root.TryGetProperty("broken", out var b) ? b.GetInt32() : 0;
            var pending = root.TryGetProperty("pending", out var p) ? p.GetInt32() : 0;
            var hidden = root.TryGetProperty("hidden", out var h) ? h.GetInt32() : 0;
            var sb = new StringBuilder();
            sb.AppendLine($"画像: 合計 {total} / 読込済み {loaded} / 失敗 {broken} / 読込中 {pending} / 非表示候補 {hidden}");
            if (root.TryGetProperty("hosts", out var hosts) && hosts.ValueKind == JsonValueKind.Object)
            {
                foreach (var host in hosts.EnumerateObject()) sb.AppendLine($"- {host.Name}: {host.Value.GetInt32()}件失敗");
            }
            if (broken == 0 && loaded < total) sb.AppendLine("失敗画像が0件の場合、拡張機能CSSによる非表示や遅延読込の可能性があります。");
            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            return "画像診断に失敗しました: " + ex.Message;
        }
    }

    private async Task ReloadBrokenBrowserImagesAsync(NoteBlock block)
    {
        if (!_inlineBrowsers.TryGetValue(block.Id, out var browser) || browser.CoreWebView2 is null) return;
        const string script = @"(() => {
            let count = 0;
            for (const img of Array.from(document.images || [])) {
                if ((!img.complete || img.naturalWidth === 0) && (img.currentSrc || img.src)) {
                    const src = img.currentSrc || img.src;
                    img.removeAttribute('src');
                    requestAnimationFrame(() => { img.src = src; });
                    count++;
                }
            }
            window.dispatchEvent(new Event('scroll'));
            return count;
        })();";
        try { await browser.CoreWebView2.ExecuteScriptAsync(script); } catch { }
    }

    private string GetBrowserRefreshStatusText(NoteBlock block)
    {
        var next = GetBrowserNextRefreshAt(block);
        var nextText = next is DateTime nextAt
            ? nextAt.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
            : "--:--:--";

        if (_refreshingUrlBlocks.Contains(block.Id))
        {
            return "更新中... → " + nextText;
        }

        var lastText = block.BrowserLastRefreshAt is DateTime last
            ? last.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
            : "未更新";

        var text = "更新 " + lastText + " → " + nextText;
        if (block.BrowserLastAutoRefreshSkippedAt is DateTime skipped &&
            DateTime.Now - skipped < TimeSpan.FromMinutes(2))
        {
            text += " / 再生中抑止";
        }

        return text;
    }

    private void UpdateBrowserRefreshStatusLabel(NoteBlock block)
    {
        if (_browserRefreshStatusLabels.TryGetValue(block.Id, out var label))
        {
            label.Text = GetBrowserRefreshStatusText(block);
        }
    }

    private static DateTime? GetBrowserNextRefreshAt(NoteBlock block)
    {
        var last = block.BrowserLastRefreshAt;
        if (last is null)
        {
            return null;
        }

        if (block.BrowserRefreshMinutes > 0)
        {
            return last.Value.AddMinutes(Math.Max(1, block.BrowserRefreshMinutes));
        }

        return last.Value;
    }

    private static bool HasBrowserLoopRefresh(NoteBlock block)
    {
        return block.BrowserLoopEnabled && block.BrowserRefreshMinutes > 0;
    }

    private static bool HasBrowserOneShotOrScheduledRefresh(NoteBlock block)
    {
        return !block.BrowserLoopEnabled && block.BrowserRefreshMinutes > 0;
    }

    private static void ApplyBrowserRefreshButtonState(WpfButton button, NoteBlock block)
    {
        if (HasBrowserLoopRefresh(block))
        {
            button.FontWeight = FontWeights.Bold;
            button.Foreground = new SolidColorBrush(WpfColor.FromRgb(255, 232, 80));
            button.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(255, 210, 64));
            return;
        }

        if (HasBrowserOneShotOrScheduledRefresh(block))
        {
            button.FontWeight = FontWeights.Bold;
            button.Foreground = new SolidColorBrush(WpfColor.FromRgb(90, 235, 120));
            button.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(80, 210, 110));
        }
    }

    private WpfButton CreateAddressBarButton(string text, double width)
    {
        return new WpfButton
        {
            Content = text,
            Width = width,
            Height = 24,
            Margin = new Thickness(2, 3, 2, 3),
            Padding = new Thickness(0),
            FontSize = 11,
            Background = new SolidColorBrush(WpfColor.FromRgb(38, 42, 52)),
            Foreground = WpfBrushes.White,
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(94, 100, 122)),
            BorderThickness = new Thickness(1),
            Focusable = false
        };
    }

    private void SetBlockUrlToCurrentBrowser(NoteBlock block)
    {
        if (block.Type != NoteBlockType.Url)
        {
            return;
        }

        var currentUrl = GetCurrentBrowserUrl(block);
        if (string.IsNullOrWhiteSpace(currentUrl))
        {
            currentUrl = block.Source;
        }

        var normalized = NormalizeBrowserUrl(currentUrl);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        block.Source = normalized;
        block.OriginalSource = normalized;

        var title = GetCurrentBrowserTitle(block, normalized);
        block.Title = string.IsNullOrWhiteSpace(title) ? normalized : title;
        block.BrowserLastRefreshAt = DateTime.Now;
        block.BrowserInlineMode = true;
        block.BrowserThumbnailMode = false;

        _inlinePreviewBlockId = block.Id;
        _inlineBrowserNavigatedUrls[block.Id] = normalized;
        _inlineBrowserNavigationStarting.Remove(block.Id);

        RenderCards();
        MarkChanged();
    }

    private void NavigateInlineBrowserHome(NoteBlock block)
    {
        if (block.Type != NoteBlockType.Url)
        {
            return;
        }

        var homeUrl = NormalizeBrowserUrl(block.Source);
        if (string.IsNullOrWhiteSpace(homeUrl))
        {
            return;
        }

        block.BrowserThumbnailMode = false;
        block.BrowserInlineMode = true;
        block.BrowserLastRefreshAt = DateTime.Now;
        _inlinePreviewBlockId = block.Id;
        _inlineBrowserNavigatedUrls.Remove(block.Id);
        _inlineBrowserNavigationStarting.Remove(block.Id);

        if (_inlineBrowsers.TryGetValue(block.Id, out var browser))
        {
            _ = NavigateInlineBrowserAsync(browser, block, force: true);
        }
        else
        {
            RenderCards();
        }

        MarkChanged();
    }

    private void NavigateFromAddressBar(NoteBlock block, string rawUrl)
    {
        var normalized = NormalizeBrowserUrl(rawUrl);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        block.Source = normalized;
        block.OriginalSource = normalized;
        block.Title = normalized;
        block.BrowserLastRefreshAt = DateTime.Now;

        _inlineBrowserNavigatedUrls.Remove(block.Id);
        _inlineBrowserNavigationStarting.Remove(block.Id);

        if (_inlineBrowsers.TryGetValue(block.Id, out var browser))
        {
            _ = NavigateInlineBrowserAsync(browser, block, force: true);
        }

        RenderCards();
        MarkChanged();
    }

    private static UIElement CreateBrowserTimerBadge(NoteBlock block)
    {
        var text = "未更新";
        if (block.BrowserLastRefreshAt is DateTime last)
        {
            var next = block.BrowserRefreshMinutes > 0
                ? last.AddMinutes(Math.Max(1, block.BrowserRefreshMinutes))
                : last;
            text = "更新 " + last.ToString("HH:mm", CultureInfo.InvariantCulture) +
                   " → " + next.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        return new Border
        {
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = WpfVerticalAlignment.Top,
            Margin = new Thickness(0, 3, 5, 0),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(WpfColor.FromArgb(190, 20, 20, 20)),
            Padding = new Thickness(8, 2, 8, 2),
            Child = new TextBlock
            {
                Text = UiText.Translate(text),
                FontSize = 12,
                Foreground = WpfBrushes.White
            }
        };
    }

    private static UIElement CreateSmallCornerBadge(string text, bool bottom = false)
    {
        return new Border
        {
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = bottom ? WpfVerticalAlignment.Bottom : WpfVerticalAlignment.Top,
            Margin = new Thickness(0, 5, 5, 5),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(WpfColor.FromArgb(210, 20, 20, 20)),
            Padding = new Thickness(8, 2, 8, 2),
            Child = new TextBlock
            {
                Text = UiText.Translate(text),
                FontSize = 10,
                Foreground = WpfBrushes.White
            }
        };
    }

    private static UIElement CreateFileCardPreview(string source, double previewWidth, string fontColor, double fontSize)
    {
        var ext = Path.GetExtension(source).ToLowerInvariant();
        var (icon, label) = ext switch
        {
            ".pdf" => ("PDF", "PDF document"),
            ".md" or ".markdown" => ("MD", "Markdown document"),
            _ => ("FILE", "File")
        };

        var root = new Border
        {
            Width = previewWidth,
            Height = 82,
            Margin = new Thickness(0, 4, 0, 0),
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(WpfColor.FromArgb(120, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(80, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            ClipToBounds = true
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var docIcon = new Border
        {
            Width = 44,
            Height = 52,
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(140, 0, 0, 0)),
            Background = new SolidColorBrush(ext == ".pdf"
                ? WpfColor.FromArgb(230, 255, 225, 225)
                : WpfColor.FromArgb(230, 225, 238, 255)),
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            VerticalAlignment = WpfVerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = icon,
                FontSize = icon.Length > 2 ? 10 : 14,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = WpfHorizontalAlignment.Center,
                VerticalAlignment = WpfVerticalAlignment.Center
            }
        };
        Grid.SetColumn(docIcon, 0);
        grid.Children.Add(docIcon);

        var panel = new StackPanel
        {
            VerticalAlignment = WpfVerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        var foreground = MakeBrush(fontColor, 255);
        panel.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = Math.Max(10, fontSize),
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = foreground
        });
        panel.Children.Add(new TextBlock
        {
            Text = Path.GetFileName(source),
            FontSize = Math.Max(8, fontSize - 2),
            Opacity = 0.72,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = foreground
        });
        Grid.SetColumn(panel, 1);
        grid.Children.Add(panel);

        root.Child = grid;
        return root;
    }

    private static TextBlock CreateMediaProgressText()
    {
        return new TextBlock
        {
            Text = "00:00/--:--",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = WpfBrushes.White,
            Background = new SolidColorBrush(WpfColor.FromArgb(150, 0, 0, 0)),
            HorizontalAlignment = WpfHorizontalAlignment.Left,
            VerticalAlignment = WpfVerticalAlignment.Bottom,
            Margin = new Thickness(8, 0, 0, 7),
            Padding = new Thickness(6, 2, 6, 2)
        };
    }

    private void SetupMediaProgressTimer(WpfMediaElement media, TextBlock progressText)
    {
        void UpdateText()
        {
            try
            {
                var pos = media.Position;
                var dur = media.NaturalDuration.HasTimeSpan ? media.NaturalDuration.TimeSpan : TimeSpan.Zero;
                progressText.Text = dur > TimeSpan.Zero
                    ? $"{FormatMediaTime(pos)}/{FormatMediaTime(dur)}"
                    : $"{FormatMediaTime(pos)}/--:--";
            }
            catch
            {
                progressText.Text = "00:00/--:--";
            }
        }

        media.MediaOpened += (_, _) => UpdateText();
        _mediaCarouselProgressTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };
        _mediaCarouselProgressTimer.Tick += (_, _) => UpdateText();
        _mediaCarouselProgressTimer.Start();
    }

    private static WpfMediaElement CreateInlineMediaElement(string source, bool isAudioOnly)
    {
        var media = new WpfMediaElement
        {
            Source = new Uri(source, UriKind.Absolute),
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Stop,
            Stretch = Stretch.Uniform,
            Volume = isAudioOnly ? 0.75 : 0.45,
            HorizontalAlignment = WpfHorizontalAlignment.Stretch,
            VerticalAlignment = WpfVerticalAlignment.Stretch
        };

        if (isAudioOnly)
        {
            media.Width = 1;
            media.Height = 1;
            media.Opacity = 0;
        }

        media.Loaded += (_, _) =>
        {
            try
            {
                media.Position = TimeSpan.Zero;
                media.Play();
            }
            catch
            {
                // 再生できない形式はMediaFailed側、または無音失敗として扱う。
            }
        };
        media.MediaOpened += (_, _) =>
        {
            try
            {
                media.Position = TimeSpan.Zero;
                media.Play();
            }
            catch
            {
            }
        };

        return media;
    }

    private static UIElement CreatePlayTriangle()
    {
        return new TextBlock
        {
            Text = "▶",
            FontSize = 42,
            Foreground = new SolidColorBrush(WpfColor.FromArgb(235, 255, 255, 255)),
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            VerticalAlignment = WpfVerticalAlignment.Center
        };
    }

    private static UIElement CreateInlineMessage(string message)
    {
        return new TextBlock
        {
            Text = message,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(WpfColor.FromArgb(220, 255, 255, 255)),
            Background = new SolidColorBrush(WpfColor.FromArgb(90, 0, 0, 0)),
            Margin = new Thickness(8),
            Padding = new Thickness(6),
            VerticalAlignment = WpfVerticalAlignment.Bottom,
            HorizontalAlignment = WpfHorizontalAlignment.Stretch
        };
    }

    private static UIElement CreateMissingMediaPanel(string message, string badge, bool blackBadgeText)
    {
        var root = new Grid
        {
            Width = 260,
            Height = 92,
            Margin = new Thickness(0, 4, 0, 0),
            Background = new SolidColorBrush(WpfColor.FromArgb(65, 255, 255, 255))
        };
        root.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 13,
            Opacity = 0.7,
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            VerticalAlignment = WpfVerticalAlignment.Center
        });
        root.Children.Add(CreateBadge(
            badge,
            WpfColor.FromArgb(230, 255, 255, 255),
            blackBadgeText ? WpfColor.FromArgb(245, 0, 0, 0) : WpfColor.FromArgb(245, 255, 255, 255)));
        return root;
    }

    private static UIElement CreateFilmStrip(double height)
    {
        // v0.2.90: 動画カードを縦に伸ばした時、シネマ穴が上下で足りなく見えないように、
        // StackPanelの固定Margin積み上げではなくUniformGridで高さ全体へ均等配置する。
        // 旧式より概ね2コマ前後多く出る密度にして、上下端まで自然に埋める。
        var safeHeight = Math.Max(80.0, height);
        var holeCount = Math.Max(7, (int)Math.Floor(safeHeight / 22.0) + 1);

        var panel = new UniformGrid
        {
            Rows = holeCount,
            Columns = 1,
            Background = new SolidColorBrush(WpfColor.FromRgb(16, 17, 19)),
            VerticalAlignment = WpfVerticalAlignment.Stretch
        };

        for (var i = 0; i < holeCount; i++)
        {
            panel.Children.Add(new Border
            {
                Width = 8,
                Height = 8,
                Margin = new Thickness(6, 2, 6, 2),
                HorizontalAlignment = WpfHorizontalAlignment.Center,
                VerticalAlignment = WpfVerticalAlignment.Center,
                Background = new SolidColorBrush(WpfColor.FromArgb(185, 255, 255, 255)),
                CornerRadius = new CornerRadius(1)
            });
        }

        return panel;
    }

    private static UIElement CreateBadge(string text, WpfColor background, WpfColor foreground)
    {
        var badge = new Border
        {
            Background = new SolidColorBrush(background),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(4, 1, 4, 1),
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = WpfVerticalAlignment.Top,
            Margin = new Thickness(0, 7, 7, 0),
            Child = new TextBlock
            {
                Text = UiText.Translate(text),
                FontSize = 13,
                Foreground = new SolidColorBrush(foreground),
                FontWeight = FontWeights.SemiBold
            }
        };
        Panel.SetZIndex(badge, 10);
        return badge;
    }

    private static bool VideoLikelyHasAudio(string source)
    {
        var ext = Path.GetExtension(source).ToLowerInvariant();
        return ext is ".mp4" or ".mkv" or ".mov" or ".avi" or ".webm" or ".wmv" or ".m4v";
    }

    private IReadOnlyList<string> GetImagePreviewPaths(NoteBlock currentBlock)
    {
        var ordered = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfReadable(NoteBlock block)
        {
            if (TryResolveReadableMediaSource(block, out var path, out _) && seen.Add(path))
            {
                ordered.Add(path);
            }
        }

        AddIfReadable(currentBlock);
        foreach (var block in _note.Blocks.Where(x => x.Type == NoteBlockType.Image && x.Id != currentBlock.Id))
        {
            AddIfReadable(block);
        }

        return ordered;
    }

    private void OpenImagePreviewExternally(NoteBlock currentBlock)
    {
        if (!TryResolveReadableMediaSource(currentBlock, out var currentPath, out var diagnostic))
        {
            ShowMediaAccessError(new[] { $"{GetCarouselDisplayTitle(currentBlock)}: {diagnostic}" });
            return;
        }

        var sources = GetImagePreviewPaths(currentBlock);
        if (sources.Count == 0)
        {
            ShowMediaAccessError(new[] { $"{GetCarouselDisplayTitle(currentBlock)}: FileNotFound" });
            return;
        }

        if (TryStartExternalPreview(sources))
        {
            return;
        }

        OpenSource(currentPath);
    }

    private static bool TryStartExternalPreview(string source)
        => TryStartExternalPreview(new[] { source });

    private static bool TryStartExternalPreview(IReadOnlyList<string> sources)
    {
        if (sources.Count == 0)
        {
            return false;
        }

        var candidates = FindExternalPreviewExecutables()
            .Concat(new[] { "ExpHover.exe", "HoverPreview.exe", "MvHover.exe", "MvHoverPreview.exe" })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (TryStartExternalPreviewCandidates(candidates, sources))
        {
            return true;
        }

        // 複数引数を受け取れない/起動に失敗する旧プレビュー実装向けに、現在画像1枚だけで再試行する。
        return sources.Count > 1 && TryStartExternalPreviewCandidates(candidates, new[] { sources[0] });
    }

    private static bool TryStartExternalPreviewCandidates(IEnumerable<string> candidates, IReadOnlyList<string> sources)
    {
        foreach (var exe in candidates)
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = exe,
                    UseShellExecute = false
                };
                foreach (var source in sources)
                {
                    startInfo.ArgumentList.Add(source);
                }

                Process.Start(startInfo);
                return true;
            }
            catch
            {
                // 次候補を試す。ArgumentListを使うため空白、日本語、括弧、&を個別引数として保持できる。
            }
        }

        return false;
    }

    private static IEnumerable<string> FindExternalPreviewExecutables()
    {
        var results = new List<string>();
        var names = new[] { "ExpHover", "HoverPreview", "MvHover", "MvHoverPreview" };
        var exeNames = names.Select(n => n + ".exe").ToArray();

        foreach (var processName in names)
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                try
                {
                    var path = process.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                    {
                        results.Add(path);
                    }
                }
                catch
                {
                    // 権限や32/64bit差でMainModuleが読めない場合がある。
                }
                finally
                {
                    process.Dispose();
                }
            }
        }

        var candidates = new List<string>
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory()
        };

        var baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var parent = Directory.GetParent(baseDir);
        if (parent is not null) candidates.Add(parent.FullName);
        if (parent?.Parent is not null) candidates.Add(parent.Parent.FullName);

        var toolRoots = new[] { @"D:\tools", @"C:\tools" };
        candidates.AddRange(toolRoots);

        foreach (var dir in candidates.Where(d => !string.IsNullOrWhiteSpace(d)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var exeName in exeNames)
            {
                try
                {
                    var path = Path.Combine(dir, exeName);
                    if (File.Exists(path))
                    {
                        results.Add(path);
                    }
                }
                catch
                {
                    // 不正なパスなどは無視して次候補を試す。
                }
            }
        }

        return results
            .Where(File.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string GetIcon(NoteBlockType type) => type switch
    {
        NoteBlockType.Url => "🔗",
        NoteBlockType.Image => "🖼",
        NoteBlockType.Audio => "🎵",
        NoteBlockType.Video => "🎬",
        _ => "📄"
    };

    private void OpenAllExistingSources()
    {
        foreach (var block in _note.Blocks)
        {
            if (File.Exists(block.Source))
            {
                var dir = Path.GetDirectoryName(block.Source);
                if (!string.IsNullOrWhiteSpace(dir)) OpenSource(dir);
            }
        }
    }

    private static void OpenSource(string source)
    {
        try
        {
            if (File.Exists(source) || Directory.Exists(source) || Uri.TryCreate(source, UriKind.Absolute, out _))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = source,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            WriteMediaDiagnostic("Shell open", source, ex);
            MessageBox.Show(
                UiText.T("ファイルを開けませんでした。アクセス権または既定アプリの設定を確認してください。",
                         "The file could not be opened. Check its permissions and the default app association.") +
                $"\n{Path.GetFileName(source)}\n{ex.GetType().Name} (0x{ex.HResult:X8})",
                "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static string LightenForTransparency(string color, double amount)
    {
        try
        {
            amount = Math.Clamp(amount, 0.0, 1.0);
            var converted = WpfColorConverter.ConvertFromString(color);
            if (converted is not WpfColor parsed)
            {
                return color;
            }

            byte Blend(byte value)
            {
                return (byte)Math.Clamp(value + (255 - value) * amount * 0.65, 0, 255);
            }

            return $"#{parsed.A:X2}{Blend(parsed.R):X2}{Blend(parsed.G):X2}{Blend(parsed.B):X2}";
        }
        catch
        {
            return color;
        }
    }

    private static WpfBrush MakeBrush(string color, byte? alphaOverride = null)
    {
        try
        {
            var converted = WpfColorConverter.ConvertFromString(color);
            if (converted is WpfColor c)
            {
                if (alphaOverride.HasValue)
                {
                    c.A = alphaOverride.Value;
                }
                return new SolidColorBrush(c);
            }
        }
        catch { }

        return new SolidColorBrush(WpfColor.FromArgb(alphaOverride ?? (byte)255, 255, 243, 163));
    }

    /// <summary>
    /// Applies layout changes made by desktop/palette multi-selection without changing
    /// the current display-cycle mode.  Width/height are the normal-mode bounds;
    /// Thumbnail and DoubleSize remain transient visual states.
    /// </summary>
    public void ApplyArrangedNormalBounds(double left, double top, double width, double height)
    {
        width = Math.Max(180.0, width);
        height = Math.Max(120.0, height);
        _normalDisplayBounds = new Rect(left, top, width, height);

        _note.Left = left;
        _note.Top = top;
        _note.Width = width;
        _note.Height = height;
        _note.DisplayCycleMode = _displayCycleMode.ToString();

        switch (_displayCycleMode)
        {
            case StickyDisplayCycleMode.DoubleSize:
                ApplyTransientWindowBounds(left, top, width * 2.0, height * 2.0);
                break;

            case StickyDisplayCycleMode.Thumbnail:
                ApplyTransientWindowBounds(left, top, 128.0, 128.0);
                break;

            default:
                ApplyTransientWindowBounds(left, top, width, height);
                break;
        }
    }

    public Rect GetCurrentDesktopDisplayBounds()
    {
        var width = ActualWidth > 1.0 ? ActualWidth : Width;
        var height = ActualHeight > 1.0 ? ActualHeight : Height;
        return new Rect(Left, Top, Math.Max(1.0, width), Math.Max(1.0, height));
    }

    public void SyncPaletteVisualStateToModel()
    {
        if (_displayCycleMode == StickyDisplayCycleMode.Normal && WindowState == WindowState.Normal)
        {
            _normalDisplayBounds = new Rect(Left, Top, Width, Height);
        }
        else
        {
            _normalDisplayBounds = new Rect(Left, Top, _normalDisplayBounds.Width, _normalDisplayBounds.Height);
        }

        _note.Left = _normalDisplayBounds.Left;
        _note.Top = _normalDisplayBounds.Top;
        _note.Width = _normalDisplayBounds.Width;
        _note.Height = _normalDisplayBounds.Height;
        _note.DisplayCycleMode = _displayCycleMode.ToString();
    }

    public void FlushToModel()
    {
        if (_note.IsEditMode && (_editPanelSplitAdjusted || HasSavedEditPanelSplit()))
        {
            CaptureEditPanelSplitFromActuals();
        }

        var unifiedParts = UnifiedNoteText.Split(_editor.Text);
        _note.TitleText = unifiedParts.Title;
        _note.Text = unifiedParts.Body;
        if (_startupContentInitialized)
        {
            _note.FormattedTextXamlPackage = _editor.SaveFormatting();
        }
        if (_displayCycleMode == StickyDisplayCycleMode.Normal && WindowState == WindowState.Normal)
        {
            _normalDisplayBounds = new Rect(Left, Top, Width, Height);
        }
        else
        {
            // Double-size and thumbnail are transient display modes. Moving the note is
            // preserved, but their temporary width/height must never replace the normal size.
            _normalDisplayBounds = new Rect(Left, Top, _normalDisplayBounds.Width, _normalDisplayBounds.Height);
        }
        _note.Left = _normalDisplayBounds.Left;
        _note.Top = _normalDisplayBounds.Top;
        _note.Width = _normalDisplayBounds.Width;
        _note.Height = _normalDisplayBounds.Height;
        // Before the first deferred restore completes, preserve the mode that came from
        // notes.json. Startup layout/location events are allowed to persist geometry, but they
        // must never downgrade a persisted Thumbnail/DoubleSize state to Normal.
        _note.DisplayCycleMode = !_displayCycleRestoreApplied && _startupDisplayCycleMode != StickyDisplayCycleMode.Normal
            ? _startupDisplayCycleMode.ToString()
            : _displayCycleMode.ToString();
        _note.Topmost = Topmost;
        _note.UpdatedAt = DateTime.Now;
    }

    private void MarkChanged()
    {
        if (_suppressChange) return;
        FlushToModel();
        UpdateTimestampLabel();
        NoteChanged?.Invoke(this, EventArgs.Empty);
    }
    public void RefreshFromModel()
    {
        _startupContentInitialized = true;
        RenderCards();
        RenderOverlayItems();
        _suppressChange = true;
        _viewer.Text = _note.Text;
        _editor.Text = UnifiedNoteText.Combine(_note.TitleText, _note.Text);
        if (!_editor.TryLoadFormatting(_note.FormattedTextXamlPackage))
        {
            _editor.ApplyTitleDefaults(GetTitleFontSize(), MakeBrush(GetTitleFontColor(), 255));
        }
        _editor.ResetUndoHistory();
        _suppressChange = false;
    }

}
