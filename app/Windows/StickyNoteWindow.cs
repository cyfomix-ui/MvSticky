using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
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
using MvSticky.Services;
using WpfResizeMode = System.Windows.ResizeMode;
using WpfWindowStyle = System.Windows.WindowStyle;
using WpfWindow = System.Windows.Window;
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
    private const int WmEnterSizeMove = 0x0231;
    private const int WmExitSizeMove = 0x0232;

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
    private static readonly string[] FontColorCycle = { "#FF000000", "#FF0000FF", "#FFFF0000", "#FF00FF00", "#FF00FFFF", "#FFFFFF00", "#FF808080", "#FFFFFFFF" };
    private readonly StickyNote _note;
    private readonly Border _root;
    private readonly TextBlock _timestampLabel;
    private readonly TextBlock _alarmStatusLabel;
    private readonly UIElement _header;
    private readonly TextBlock _titleViewer;
    private readonly WpfTextBox _titleEditor;
    private readonly WpfButton _alarmButton;
    private readonly ResizeGrip _resizeGrip;
    private readonly UIElement _leftResizeGrip;
    private readonly RowDefinition _textRow;
    private readonly RowDefinition _splitterRow;
    private readonly RowDefinition _cardsRow;
    private readonly GridSplitter _editPanelSplitter;
    private readonly WpfTextBox _editor;
    private readonly TextBlock _viewer;
    private readonly StackPanel _cardsPanel;
    private readonly ScrollViewer _cardsScroller;
    private TextBlock _modeLabel = null!;
    private bool _suppressChange;
    private Point _dragStart;
    private bool _dragCandidate;
    private bool _dragMoved;
    private NoteBlock? _dragBlock;
    private bool _suppressInternalMediaDrop;
    private Guid? _inlinePreviewBlockId;
    private bool _isSelectedForResize;
    private bool _isUserResizingWindow;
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
    private readonly Dictionary<Guid, WebView2> _inlineBrowsers = new();
    private readonly Dictionary<Guid, TextBlock> _browserRefreshStatusLabels = new();
    private readonly Dictionary<Guid, TextBlock> _browserZoomLabels = new();
    private readonly Dictionary<Guid, TextBlock> _browserColorSchemeLabels = new();
    private readonly Dictionary<Guid, string> _inlineBrowserNavigatedUrls = new();
    private readonly HashSet<Guid> _inlineBrowserNavigationStarting = new();
    private readonly HashSet<Guid> _refreshingUrlBlocks = new();
    private readonly List<WinFormsContextMenuStrip> _pendingMenuDispose = new();
    private bool _winFormsMenuOpen;
    private NoteBlock? _mediaPanBlock;
    private FrameworkElement? _mediaPanElement;
    private Point _mediaPanStart;
    private bool _mediaPanMoved;
    private double _mediaPanStartOffsetX;
    private double _mediaPanStartOffsetY;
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
    public event EventHandler<BrowserImageCopyRequestedEventArgs>? BrowserImageCopyRequested;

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

    public StickyNoteWindow(StickyNote note)
    {
        _note = note;
        _reminderTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _reminderTimer.Tick += (_, _) => CheckReminder();

        _browserRefreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _browserRefreshTimer.Tick += async (_, _) => await CheckBrowserRefreshesAsync();

        Title = "MvSticky";
        Width = Math.Max(220, note.Width);
        Height = Math.Max(160, note.Height);
        Left = note.Left;
        Top = note.Top;
        MinWidth = 180;
        MinHeight = 120;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = note.Topmost;
        WindowStyle = WpfWindowStyle.None;
        ResizeMode = note.IsEditMode ? WpfResizeMode.CanResizeWithGrip : WpfResizeMode.NoResize;
        AllowsTransparency = true;
        Background = WpfBrushes.Transparent;
        AllowDrop = true;
        PreviewKeyDown += OnWindowPreviewKeyDown;

        _root = new Border
        {
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(210, 92, 82, 255)),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8),
            Background = MakeBrush(note.Color, 245),
            SnapsToDevicePixels = true
        };

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var timestampGrid = new Grid
        {
            HorizontalAlignment = WpfHorizontalAlignment.Stretch
        };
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
            VerticalAlignment = WpfVerticalAlignment.Center
        };
        _timestampLabel.MouseEnter += (_, _) => _timestampLabel.Tag = "hover";
        _timestampLabel.MouseLeave += (_, _) => _timestampLabel.Tag = null;
        _timestampLabel.PreviewMouseWheel += OnTimestampPreviewMouseWheel;
        Grid.SetColumn(_timestampLabel, 0);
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
        _alarmButton.Visibility = _note.IsEditMode ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _alarmButton.Click += (_, _) => OpenReminderSettings();
        Grid.SetColumn(_alarmButton, 3);
        timestampGrid.Children.Add(_alarmButton);

        var hideButton = MakeHeaderButton("_", UiText.T("この付箋を非表示", "Hide this note"));
        hideButton.FontWeight = FontWeights.Bold;
        hideButton.Click += (_, _) => Hide();
        Grid.SetColumn(hideButton, 4);
        timestampGrid.Children.Add(hideButton);

        var deleteButton = MakeHeaderButton("×", UiText.T("この付箋を削除", "Delete this note"));
        deleteButton.FontWeight = FontWeights.Bold;
        deleteButton.Click += (_, _) => NoteDeleteRequested?.Invoke(this, EventArgs.Empty);
        Grid.SetColumn(deleteButton, 5);
        timestampGrid.Children.Add(deleteButton);

        Grid.SetRow(timestampGrid, 0);
        grid.Children.Add(timestampGrid);

        var titleHost = new Grid();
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
        titleHost.Children.Add(_titleViewer);
        titleHost.Children.Add(_titleEditor);
        Grid.SetRow(titleHost, 1);
        grid.Children.Add(titleHost);

        _header = BuildHeader();
        Grid.SetRow(_header, 2);
        grid.Children.Add(_header);

        var body = new Grid();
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

        _editor = new WpfTextBox
        {
            Text = _note.Text,
            AcceptsReturn = true,
            AcceptsTab = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = new SolidColorBrush(WpfColor.FromArgb(75, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(90, 70, 60, 40)),
            Padding = new Thickness(6),
            Margin = new Thickness(0, 6, 0, 6)
        };
        _editor.TextChanged += (_, _) =>
        {
            if (_suppressChange) return;
            _note.Text = _editor.Text;
            _viewer.Text = _editor.Text;
            MarkChanged();
        };
        _editor.PreviewKeyDown += OnEditorPreviewKeyDown;

        var textHost = new Grid();
        textHost.Children.Add(_viewer);
        textHost.Children.Add(_editor);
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
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Grid.SetRow(_cardsScroller, 2);
        body.Children.Add(_cardsScroller);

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
            ToolTip = UiText.T("右下をドラッグして付箋サイズを変更", "Drag the bottom-right corner to resize the note")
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

        MouseDoubleClick += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.Left && !_note.IsEditMode)
            {
                SetEditMode(true);
                e.Handled = true;
            }
        };
        MouseRightButtonUp += OnStickyRightButtonUp;

        PreviewMouseDown += OnWindowPreviewMouseDown;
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
        Closing += (_, _) =>
        {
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
            if (_winFormsMenuOpen)
            {
                return;
            }

            if (_note.IsEditMode && ContextMenu?.IsOpen != true)
            {
                FlushToModel();
                SetEditMode(false, focusEditor: false);
            }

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
        RenderCards();
        SetEditMode(_note.IsEditMode, focusEditor: false);
        UpdateAlarmButtonVisual();
        _reminderTimer.Start();
        _browserRefreshTimer.Start();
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

    private bool IsMouseInsideTitleArea(DependencyObject? source)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, _titleViewer) || ReferenceEquals(source, _titleEditor))
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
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

            source = VisualTreeHelper.GetParent(source);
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

            source = VisualTreeHelper.GetParent(source);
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

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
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

        if (e.Key == Key.F5)
        {
            RefreshInlineBrowserOrSelectedUrl();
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

        try
        {
            await browser.EnsureCoreWebView2Async(await WebView2EnvironmentService.GetEnvironmentAsync());
            var core = browser.CoreWebView2;
            if (core == null)
            {
                return;
            }

            var browserExtensionInstalledNow = await BrowserExtensionRuntimeService.EnsureSavedExtensionsInstalledAsync(core.Profile);
            ApplyBrowserColorScheme(browser, block, url);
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
            MarkChanged();
        }
        catch
        {
        }
        finally
        {
            _inlineBrowserNavigationStarting.Remove(block.Id);
        }
    }

    private void ApplyBrowserColorScheme(WebView2 browser, NoteBlock block, string? url = null)
    {
        try
        {
            var targetUrl = string.IsNullOrWhiteSpace(url) ? GetCurrentBrowserUrl(block) : url;
            BrowserColorSchemeStore.Apply(browser, targetUrl);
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

    private async Task ApplyBrowserColorSchemeAndReloadAsync(NoteBlock block)
    {
        if (_inlineBrowsers.TryGetValue(block.Id, out var browser) && browser.CoreWebView2 is not null)
        {
            ApplyBrowserColorScheme(browser, block);
        }
        await ReloadBrowserContentAsync(block, forceNavigateIfNeeded: true);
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
                    ApplyBrowserColorScheme(browser, block);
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

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void AttachMediaViewportHandlers(FrameworkElement element, NoteBlock block, bool isBrowser)
    {
        element.Focusable = true;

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
            // WebView2の内部HWND側で拾われる環境もあるが、WPF側へ上がってきた場合も確実に処理する。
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

            AdjustMediaZoom(block, element, e.Delta);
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
                OpenBlockWithDefaultApp(block);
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

            // 小さなブレはクリックとして扱う。ここで即Handledしていたため、
            // 画像/動画/音声のシングルクリックが親カードへ届かず、
            // インライン再生/停止できない状態になっていた。
            if (!_mediaPanMoved && Math.Abs(dx) < 5 && Math.Abs(dy) < 5)
            {
                return;
            }

            _mediaPanMoved = true;
            block.MediaOffsetX = Math.Clamp(_mediaPanStartOffsetX + dx, -4000, 4000);
            block.MediaOffsetY = Math.Clamp(_mediaPanStartOffsetY + dy, -4000, 4000);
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
                    // 非ブラウザメディア内部をクリックした場合も、カードクリックと同じく
                    // シングルクリックでインライン表示/再生、再クリックで停止する。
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
        var current = block.MediaZoom is >= 0.25 and <= 6.0 ? block.MediaZoom : 1.0;
        var factor = wheelDelta > 0 ? 1.10 : 1.0 / 1.10;
        block.MediaZoom = Math.Clamp(current * factor, 0.25, 6.0);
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
        var zoom = block.MediaZoom is >= 0.25 and <= 6.0 ? block.MediaZoom : 1.0;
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

        var current = _note.TimestampFontSize is >= 7 and <= 36 ? _note.TimestampFontSize : (_note.IsEditMode ? 13 : 9);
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
        if ((e.ChangedButton == MouseButton.XButton1 || e.ChangedButton == MouseButton.XButton2) &&
            TryHandleInlineBrowserMouseHistory(e.ChangedButton, e.OriginalSource as DependencyObject))
        {
            e.Handled = true;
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

            source = VisualTreeHelper.GetParent(source);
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
            if (source is WpfTextBox)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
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

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void OnStickyMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (_note.IsEditMode && IsTextInputElement(e.OriginalSource as DependencyObject))
        {
            return;
        }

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

        try
        {
            DragMove();
            MarkChanged();
        }
        catch
        {
            // ドラッグ開始タイミングによって失敗する場合は無視。
        }

        e.Handled = true;
    }

    private void OnStickyMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _dragCandidate = false;
    }

    private UIElement BuildHeader()
    {
        var grid = new Grid { Height = 24 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _modeLabel = new TextBlock
        {
            Text = "VIEW",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(WpfColor.FromArgb(170, 60, 50, 25)),
            VerticalAlignment = WpfVerticalAlignment.Center
        };
        Grid.SetColumn(_modeLabel, 0);
        grid.Children.Add(_modeLabel);

        var editButton = MakeHeaderButton("✎", UiText.T("編集/閲覧を切り替えます", "Toggle edit/view mode"));
        editButton.Click += (_, _) =>
        {
            if (_note.IsEditMode)
            {
                FlushToModel();
            }
            SetEditMode(!_note.IsEditMode);
        };
        Grid.SetColumn(editButton, 1);
        grid.Children.Add(editButton);

        grid.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 1 && e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        };

        return grid;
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

    private void RefreshContextMenu()
    {
        // WinForms ContextMenuStripを右クリック時に動的生成するため、事前再構築は不要。
        ContextMenu = null;
    }

    private void OnStickyRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }

        ShowNoteContextMenuWinForms();
        e.Handled = true;
    }

    private void ShowNoteContextMenuWinForms()
    {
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
        menu.Items.Add(CreateWinFormsMenuItem("貼付け（Ctrl+V)", PasteFromClipboard));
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
        menu.Items.Add(CreateWinFormsMenuItem("この付箋を非表示", Hide));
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
        menu.Items.Add(CreateWinFormsMenuItem("この付箋を削除", () => NoteDeleteRequested?.Invoke(this, EventArgs.Empty)));
        ShowDarkWinFormsMenu(menu);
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
            menu.Items.Add(CreateWinFormsMenuItem("プレビュー／開く（Ctrl+O)", () => TryOpenPreview(block)));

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

        menu.Items.Add(CreateWinFormsMenuItem(UiText.T("メディアを再リンク...", "Relink media..."), () => RelinkMediaBlock(block)));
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
            Font = new DrawingFont("Yu Gothic UI", 8.5f, DrawingFontStyle.Regular),
            ShowImageMargin = false,
            ShowCheckMargin = false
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
        menu.Font = new DrawingFont("Yu Gothic UI", 8.5f, DrawingFontStyle.Regular);
        menu.Renderer = new DarkToolStripRenderer();
        menu.Padding = new System.Windows.Forms.Padding(0);
        menu.Margin = new System.Windows.Forms.Padding(0);
        AttachRoundedWinFormsMenuRegion(menu);

        if (menu is System.Windows.Forms.ToolStripDropDownMenu dropDown)
        {
            // 色チップがあるメニューだけImageMarginを残す。通常メニューは詰める。
            var hasImages = dropDown.Items
                .OfType<WinFormsToolStripMenuItem>()
                .Any(x => x.Image is not null);
            dropDown.ShowImageMargin = hasImages;
            dropDown.ShowCheckMargin = false;
            dropDown.Padding = new System.Windows.Forms.Padding(0);
            dropDown.Margin = new System.Windows.Forms.Padding(0);
        }

        foreach (WinFormsToolStripItem item in menu.Items)
        {
            item.BackColor = DrawingColor.FromArgb(32, 32, 34);
            var isTitle = Equals(item.Tag, "MvStickyMenuTitle");
            item.ForeColor = isTitle ? DrawingColor.FromArgb(255, 218, 120) : (item.Enabled ? DrawingColor.WhiteSmoke : DrawingColor.FromArgb(160, 160, 166));
            item.Font = new DrawingFont("Yu Gothic UI", 8.5f, isTitle || item.Font.Bold ? DrawingFontStyle.Bold : DrawingFontStyle.Regular);
            item.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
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

    private static readonly WpfBrush DarkMenuBackground = new SolidColorBrush(WpfColor.FromRgb(24, 24, 28));
    private static readonly WpfBrush DarkMenuHoverBackground = new SolidColorBrush(WpfColor.FromRgb(44, 48, 58));
    private static readonly WpfBrush DarkMenuForeground = new SolidColorBrush(WpfColor.FromRgb(245, 245, 248));
    private static readonly WpfBrush DarkMenuBorder = new SolidColorBrush(WpfColor.FromRgb(82, 86, 104));

    private static void ApplyDarkContextMenuStyle(WpfContextMenu menu)
    {
        // WPF標準テンプレートは触らず、内部リソース名に合わせて黒系へ寄せる。
        menu.Background = DarkMenuBackground;
        menu.Foreground = DarkMenuForeground;
        menu.BorderBrush = DarkMenuBorder;
        menu.BorderThickness = new Thickness(1);
        menu.FontSize = 10.5;
        menu.Padding = new Thickness(2, 2, 2, 2);
        ApplyDarkMenuResources(menu.Resources);
        ApplySimpleDarkMenuItems(menu.Items);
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
                item.FontSize = 10.5;
                item.Padding = new Thickness(8, 3, 8, 3);
                item.MinHeight = 21;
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

        var copyAll = new WpfMenuItem { Header = "全文コピー" };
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

        var copySelected = new WpfMenuItem { Header = "選択をコピー" };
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

        var paste = new WpfMenuItem { Header = "貼付け" };
        paste.Click += (_, _) => PasteFromClipboard();
        menu.Items.Add(paste);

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

        var delete = new WpfMenuItem { Header = "この付箋を削除" };
        delete.Click += (_, _) => NoteDeleteRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(delete);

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

    private void UpdateTimestampLabel()
    {
        var stamp = _note.UpdatedAt.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        var fillMediaMode = HasFillMediaBlock();
        var timestampSize = _note.TimestampFontSize is >= 7 and <= 36
            ? _note.TimestampFontSize
            : (_note.IsEditMode ? 13 : 9);
        if (fillMediaMode)
        {
            timestampSize = Math.Min(timestampSize, 10);
        }

        _timestampLabel.Text = _note.IsEditMode ? "更新: " + stamp : stamp;
        _timestampLabel.FontSize = timestampSize;
        _timestampLabel.FontWeight = _note.IsEditMode ? FontWeights.SemiBold : FontWeights.Normal;
        _timestampLabel.Opacity = fillMediaMode ? 0.72 : _note.IsEditMode ? 1.0 : 0.82;
        _timestampLabel.Margin = fillMediaMode ? new Thickness(1, 0, 1, 1) : _note.IsEditMode ? new Thickness(2, 0, 2, 6) : new Thickness(2, 0, 2, 2);
        _timestampLabel.Foreground = MakeBrush(GetTimestampFontColor(), 255);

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
        if (e.Key != Key.Enter) return;

        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            return;
        }

        FlushToModel();
        SetEditMode(false);
        e.Handled = true;
    }


    private UIElement CreateBottomLeftResizeGrip()
    {
        var thumb = new Thumb
        {
            HorizontalAlignment = WpfHorizontalAlignment.Stretch,
            VerticalAlignment = WpfVerticalAlignment.Stretch,
            Background = WpfBrushes.Transparent,
            Cursor = Cursors.SizeNESW,
            ToolTip = UiText.T("左下をドラッグして付箋サイズを変更", "Drag the bottom-left corner to resize the note")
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

    private IntPtr HandleWindowResizeMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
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

    private void SetEditMode(bool edit, bool focusEditor = true)
    {
        _note.IsEditMode = edit;
        var fillMediaMode = !edit && HasFillMediaBlock();
        _viewer.Visibility = fillMediaMode || edit ? WpfVisibility.Collapsed : WpfVisibility.Visible;
        _editor.Visibility = edit ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _titleEditor.Text = _note.TitleText;
        _titleViewer.Text = _note.TitleText;
        _titleEditor.Visibility = edit ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _titleViewer.Visibility = !fillMediaMode && !edit && !string.IsNullOrWhiteSpace(_note.TitleText) ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _viewer.Visibility = fillMediaMode ? WpfVisibility.Collapsed : edit ? WpfVisibility.Collapsed : WpfVisibility.Visible;
        _editor.Visibility = edit ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _modeLabel.Text = edit ? "EDIT  /  Enterで終了・Shift+Enterで改行" : "VIEW";
        _modeLabel.Opacity = edit ? 0.95 : 0.0;
        UpdateVisualMode();
        UpdateTimestampLabel();

        if (edit && focusEditor)
        {
            _editor.Focus();
            _editor.CaretIndex = _editor.Text.Length;
        }

        MarkChanged();
    }

    private void UpdateVisualMode()
    {
        var edit = _note.IsEditMode;
        var fillMediaMode = HasFillMediaBlock();
        var selectedForResize = edit || _isSelectedForResize;

        _header.Visibility = edit ? WpfVisibility.Visible : WpfVisibility.Collapsed;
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
        _titleEditor.Visibility = edit ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _titleViewer.Visibility = !fillMediaMode && !edit && !string.IsNullOrWhiteSpace(_note.TitleText) ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _viewer.Visibility = fillMediaMode ? WpfVisibility.Collapsed : edit ? WpfVisibility.Collapsed : WpfVisibility.Visible;
        _editor.Visibility = edit ? WpfVisibility.Visible : WpfVisibility.Collapsed;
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

        _cardsPanel.Margin = fillMediaMode ? new Thickness(0) : edit ? new Thickness(0, 4, 0, 0) : new Thickness(0, 0, 0, 0);
        UpdateCardsScrollerSizing(edit, fillMediaMode);
        UpdateAlarmStatusLabel();
        RenderCards();
    }

    private bool HasSavedEditPanelSplit()
    {
        return _note.EditTextAreaHeight >= 24 && _note.EditMediaAreaHeight >= 24;
    }

    private bool HasBodyText()
    {
        return !string.IsNullOrWhiteSpace(_note.Text);
    }

    private bool ShouldMinimizeEmptyBodyTextArea(bool fillMediaMode)
    {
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

        _splitterRow.Height = edit && canSplit ? new GridLength(8) : new GridLength(0);
        _editPanelSplitter.Visibility = edit && canSplit ? WpfVisibility.Visible : WpfVisibility.Collapsed;

        if (fillMediaMode)
        {
            _textRow.MinHeight = 0;
            _cardsRow.MinHeight = 0;
            _textRow.Height = new GridLength(0);
            _cardsRow.Height = new GridLength(1, GridUnitType.Star);
            return;
        }

        _textRow.MinHeight = edit || useDisplaySplit ? 36 : 0;
        _cardsRow.MinHeight = canSplit && (edit || useDisplaySplit || minimizeEmptyBody) ? 44 : 0;

        if (edit)
        {
            if (canSplit)
            {
                if (minimizeEmptyBody)
                {
                    // 本文が空なら、編集モードでも本文入力欄を1行ぶんに抑える。
                    // 既存の保存済み比率が大きくても、メディア領域を上へ寄せる。
                    _textRow.Height = new GridLength(44);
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
        _cardsScroller.VerticalScrollBarVisibility = hasCarousel && fillMediaMode
            ? ScrollBarVisibility.Disabled
            : ScrollBarVisibility.Auto;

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
        _editor.Text = _note.Text;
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
        if (block.MediaFillNote)
        {
            return GetFillMediaWidth();
        }

        return block.MediaWidth > 0
            ? Math.Clamp(block.MediaWidth, 120, max)
            : GetMediaPreviewWidth();
    }

    private double GetCarouselMediaFrameWidth(NoteBlock block)
    {
        if (block.MediaFillNote)
        {
            return GetFillMediaWidth();
        }

        // 複数メディア束は、明示的なメディア幅が残っていても付箋幅へ追従させる。
        // 右側サムネール列を含めた外枠幅として使う。
        return Math.Max(GetBlockMediaWidth(block), GetMaxMediaWidth());
    }

    private double GetCarouselMediaFrameHeight(NoteBlock block, double defaultHeight)
    {
        if (block.MediaFillNote)
        {
            return GetBlockMediaHeight(block, defaultHeight);
        }

        var explicitHeight = block.MediaHeight > 0 ? block.MediaHeight : defaultHeight;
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
        if (block.MediaFillNote)
        {
            var available = ActualHeight > 0 ? ActualHeight - 26 : _note.Height - 26;
            return Math.Max(160, available);
        }

        return block.MediaHeight > 0
            ? Math.Clamp(block.MediaHeight, 70, 1200)
            : defaultHeight;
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


    private UIElement? CreateFillMediaTitleOverlay(NoteBlock block)
    {
        if (!block.MediaFillNote || string.IsNullOrWhiteSpace(_note.TitleText))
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
                Text = _note.TitleText.Trim(),
                Foreground = WpfBrushes.White,
                FontSize = Math.Clamp(GetTitleFontSize(), 14, 30),
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                MaxWidth = Math.Max(120, GetBlockMediaWidth(block) - 120)
            }
        };
    }

    private void AddFillMediaTitleOverlay(Panel panel, NoteBlock block, int columnSpan = 1)
    {
        var overlay = CreateFillMediaTitleOverlay(block);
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

        if (block.MediaFillNote)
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

        var compact = block.MediaFillNote;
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
        var compactFill = block.MediaFillNote && !_note.IsEditMode;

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
        root.RowDefinitions.Add(new RowDefinition { Height = compactFill ? new GridLength(24) : new GridLength(30) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new Grid
        {
            Margin = compactFill ? new Thickness(0, 0, 0, 1) : new Thickness(0, 0, 0, 4)
        };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });

        var prev = CreateCarouselArrowButton("◀", () => MoveMediaCarousel(-1));
        Grid.SetColumn(prev, 0);
        top.Children.Add(prev);

        var displaySource = GetPreferredDisplaySource(block);
        var title = string.IsNullOrWhiteSpace(block.Title) ? Path.GetFileName(displaySource) : block.Title;
        if (!string.IsNullOrWhiteSpace(block.OriginalSource))
        {
            title = Path.GetFileName(block.OriginalSource);
        }

        var counter = new TextBlock
        {
            Text = $"{currentIndex + 1}/{mediaBlocks.Count}  {GetMediaKindLabel(block)}  {title}",
            FontSize = compactFill ? 10 : Math.Max(10, GetCardFontSize() - 1),
            FontWeight = FontWeights.SemiBold,
            Foreground = MakeBrush(GetCardFontColor(), 255),
            VerticalAlignment = WpfVerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = displaySource
        };
        Grid.SetColumn(counter, 1);
        top.Children.Add(counter);

        var next = CreateCarouselArrowButton("▶", () => MoveMediaCarousel(1));
        Grid.SetColumn(next, 2);
        top.Children.Add(next);

        var listButton = CreateCarouselArrowButton("☷", () => ShowMediaCarouselListPopup(mediaBlocks));
        listButton.ToolTip = UiText.T("格納メディアリスト", "Stored media list");
        Grid.SetColumn(listButton, 3);
        top.Children.Add(listButton);

        var menuButton = CreateBlockMenuButton(block);
        menuButton.Width = 30;
        menuButton.Height = 23;
        menuButton.Margin = new Thickness(0);
        Grid.SetColumn(menuButton, 4);
        top.Children.Add(menuButton);

        Grid.SetRow(top, 0);
        root.Children.Add(top);

        var defaultHeight = GetCarouselDefaultMediaHeight(block, isActive);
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

        Grid.SetRow(mediaContent, 1);
        root.Children.Add(mediaContent);

        if (ShouldShowMediaSizeResizeGrip(block, previewElement))
        {
            var sizePanel = new StackPanel { Orientation = WpfOrientation.Vertical };
            // 編集モードではプレビュー直下に既存の横幅/縦幅グリップを並べる。
            root.Children.Remove(mediaContent);
            sizePanel.Children.Add(mediaContent);
            sizePanel.Children.Add(CreateMediaWidthResizeGrip(block, previewElement!));
            sizePanel.Children.Add(CreateMediaHeightResizeGrip(block, previewElement!, 0));
            Grid.SetRow(sizePanel, 1);
            root.Children.Add(sizePanel);
        }

        border.PreviewMouseRightButtonUp += (_, e) =>
        {
            ShowBlockContextMenuWinForms(block);
            e.Handled = true;
        };

        border.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (IsInsideButtonElement(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (e.ClickCount >= 2)
            {
                OpenBlockWithDefaultApp(block);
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
        var titleOverlay = CreateMediaCarouselTitleOverlay(mediaBlocks, currentIndex, frameWidth - thumbnailStripWidth, frameHeight);
        previewLayer.Children.Add(titleOverlay);
        Grid.SetColumn(previewLayer, 0);
        grid.Children.Add(previewLayer);

        var strip = CreateMediaCarouselThumbnailStrip(mediaBlocks, currentIndex, frameHeight, thumbnailStripWidth);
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
                Background = new SolidColorBrush(selected ? WpfColor.FromArgb(115, 8, 90, 28) : WpfColor.FromArgb(36, 255, 255, 255)),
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
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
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
            Background = new SolidColorBrush(WpfColor.FromArgb(218, 12, 12, 16)),
            Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Opacity = 0.6 },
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
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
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
        var compactFill = block.MediaFillNote && !_note.IsEditMode;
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

        var displaySource = GetPreferredDisplaySource(block);
        var title = string.IsNullOrWhiteSpace(block.Title) ? Path.GetFileName(displaySource) : block.Title;
        if (!string.IsNullOrWhiteSpace(block.OriginalSource))
        {
            title = Path.GetFileName(block.OriginalSource);
        }

        var cardForeground = MakeBrush(GetCardFontColor(), 255);
        var cardFontSize = GetCardFontSize();
        var textPanel = new StackPanel { Orientation = WpfOrientation.Vertical };
        if (!compactFill)
        {
            textPanel.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = cardFontSize,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = cardForeground
            });
            textPanel.Children.Add(new TextBlock
            {
                Text = displaySource,
                FontSize = Math.Max(8, cardFontSize - 2),
                Opacity = 0.7,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = cardForeground,
                Margin = new Thickness(0, 0, 0, 2)
            });
        }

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
                    var addressReserve = (block.MediaFillNote ? 28 : 34) + 2;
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
            if (IsInsideButtonElement(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (e.ClickCount >= 2)
            {
                OpenBlockWithDefaultApp(block);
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
               !block.MediaFillNote &&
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
            Margin = new Thickness(0, 3, 0, 0),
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
                Margin = block.MediaFillNote ? new Thickness(0) : new Thickness(0, 4, 0, 0),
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
            AddFillMediaTitleOverlay(root, block);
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
            Margin = block.MediaFillNote ? new Thickness(0) : new Thickness(0, 4, 0, 0),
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
        AddFillMediaTitleOverlay(grid, block, 3);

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
            Margin = block.MediaFillNote ? new Thickness(0) : new Thickness(0, 4, 0, 0),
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
        AddFillMediaTitleOverlay(grid, block);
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
            Margin = new Thickness(0, 3, 0, 0),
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

        var root = new Border
        {
            Width = previewWidth,
            Height = height,
            Margin = block.MediaFillNote ? new Thickness(0) : new Thickness(0, 4, 0, 0),
            CornerRadius = new CornerRadius(block.MediaFillNote ? 0 : 5),
            Background = block.MediaFillNote
                ? WpfBrushes.Transparent
                : new SolidColorBrush(WpfColor.FromArgb(120, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(80, 0, 0, 0)),
            BorderThickness = block.MediaFillNote ? new Thickness(0) : new Thickness(1),
            ClipToBounds = true
        };

        var grid = new Grid();
        var footerHeight = block.MediaFillNote || inlinePreview ? 0 : 42;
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
        AddFillMediaTitleOverlay(grid, block);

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
            grid.Children.Add(CreateInlineMessage("WebView2でサムネイル準備中..."));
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
            Background = new SolidColorBrush(WpfColor.FromRgb(24, 26, 30)),
            ClipToBounds = true
        };

        var url = NormalizeBrowserUrl(block.Source);
        if (string.IsNullOrWhiteSpace(url))
        {
            browserHost.Children.Add(CreateInlineMessage("このURLは付箋内ブラウザで表示できません"));
            return browserHost;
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
        var compact = block.MediaFillNote;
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
            ToolTip = UiText.T("WebView2配色（パズルボタン右クリックで設定）", "WebView2 color scheme (right-click the puzzle button to configure)")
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
                () => ApplyBrowserColorSchemeAndReloadAsync(block),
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

    private static bool TryStartExternalPreview(string source)
    {
        foreach (var exe in FindExternalPreviewExecutables())
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = QuoteArgument(source),
                    UseShellExecute = false
                });
                return true;
            }
            catch
            {
                // 次候補を試す。
            }
        }

        foreach (var name in new[] { "ExpHover.exe", "HoverPreview.exe", "MvHover.exe", "MvHoverPreview.exe" })
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = name,
                    Arguments = QuoteArgument(source),
                    UseShellExecute = true
                });
                return true;
            }
            catch
            {
                // PATHに無い/起動できない場合は通常Openへフォールバック。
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

    private static string QuoteArgument(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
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

    public void FlushToModel()
    {
        if (_note.IsEditMode && (_editPanelSplitAdjusted || HasSavedEditPanelSplit()))
        {
            CaptureEditPanelSplitFromActuals();
        }

        _note.TitleText = _titleEditor.Text;
        _note.Text = _editor.Text;
        _note.Left = Left;
        _note.Top = Top;
        _note.Width = Width;
        _note.Height = Height;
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
}
