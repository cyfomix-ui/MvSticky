using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using MvSticky.Cloud;
using MvSticky.Models;
using WinFormsControl = System.Windows.Forms.Control;
using WinFormsScreen = System.Windows.Forms.Screen;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class NotePaletteWindow : Window
{
    private IReadOnlyList<StickyNote> _notes;
    private readonly Dictionary<Guid, BitmapSource> _noteCaptures;
    private readonly Func<IReadOnlyList<StickyNote>>? _liveNotesProvider;
    private readonly Func<IReadOnlyDictionary<Guid, BitmapSource>>? _captureProvider;
    private readonly Action<Guid?> _hoverNote;
    private readonly Action<Guid> _activateNote;
    private readonly Action<Guid> _flashNote;
    private readonly Action<Guid> _deleteNote;
    private readonly Action<Guid> _toggleThumbnailDisplay;
    private readonly Action<Guid, double, double, double, double, bool> _updateNoteLayout;
    private readonly Action _commitNoteLayoutChanges;
    private readonly Action<IReadOnlyCollection<Guid>> _bringNotesToFront;
    private readonly Action<IReadOnlyCollection<Guid>> _sendNotesToBack;
    private readonly Action<IReadOnlyCollection<Guid>> _toggleNotesVisibility;
    private readonly Action<string>? _selectedNotesCommand;
    private readonly Canvas _mapCanvas;
    private readonly ListBox _listBox;
    private readonly Dictionary<Guid, Border> _mapMarkers = new();
    private readonly Dictionary<Guid, Border> _mapMarkerOverlays = new();
    private readonly List<NotePaletteItem> _items;
    private readonly ICloudTransferService? _mobileInboxService;
    private readonly Func<IReadOnlySet<Guid>>? _mobileInboxLocalIds;
    private readonly Func<CloudNoteDocument, int, int, Task<bool>>? _placeMobileNote;
    private readonly Border _mobileInboxPanel;
    private readonly Action? _openDriveManager;
    private readonly ICloudAccountSessionService? _accountSession;
    private readonly Button _accountButton = new();
    private readonly TextBlock _accountInitial = new();
    private readonly TextBlock _accountName = new();
    private readonly Image _accountImage = new();
    private static readonly HttpClient AccountImageHttp = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly WrapPanel _mobileInboxItems = new() { Margin = new Thickness(4, 4, 4, 2) };
    private readonly TextBlock _mobileInboxStatus = new()
    {
        Margin = new Thickness(0, 0, 0, 6),
        Foreground = new SolidColorBrush(Color.FromRgb(182, 216, 226)),
        FontSize = 11
    };
    private Point _mobileInboxDragStart;
    private bool _mobileInboxReloadBusy;
    private bool _mobileInboxOperationBusy;
    private bool _mobileInboxDragging;
    private readonly Func<Guid, string, Task<bool>>? _assignLocalNoteToDevice;
    private Point _paletteDragStart;
    private Guid? _paletteDragNoteId;
    private bool _suppressListSelectionSync;
    private readonly HashSet<Guid> _selectedNoteIds = new();
    private readonly List<DraggedNoteState> _draggedNotes = new();
    private readonly List<ScreenDipRect> _screenDipRects = new();
    private readonly Rectangle _selectionRectangle = new()
    {
        Stroke = new SolidColorBrush(Color.FromRgb(199, 99, 226)),
        Fill = new SolidColorBrush(Color.FromArgb(36, 199, 99, 226)),
        StrokeThickness = 1.5,
        StrokeDashArray = new DoubleCollection { 4, 2 },
        Visibility = Visibility.Collapsed,
        IsHitTestVisible = false
    };
    private Point _selectionStartMapPoint;
    private bool _isSelectionBoxActive;
    private bool _ctrlSelectionClickActive;
    private Guid? _selectedNoteId;
    private Guid? _hoveredNoteId;
    private Border? _mapNotePreview;
    private Guid? _mapNotePreviewId;
    private StickyNote? _draggingNote;
    private Border? _draggingMarker;
    private Point _dragStartMapPoint;
    private Point _dragLastMapPoint;
    private double _dragStartNoteLeft;
    private double _dragStartNoteTop;
    private double _dragPreviewLeft;
    private double _dragPreviewTop;
    private bool _isDraggingMarker;
    private bool _endingMarkerDrag;
    private TranslateTransform? _draggingMarkerTransform;
    private double _dragGroupDeltaLeft;
    private double _dragGroupDeltaTop;
    private double _dragGroupMinLeft;
    private double _dragGroupMinTop;
    private double _dragGroupMaxRight;
    private double _dragGroupMaxBottom;
    private NewMobileNotesWindow? _newMobileNotesWindow;
    private double _mapScale = 1.0;
    private double _mapVirtualLeft;
    private double _mapVirtualTop;
    private double _mapOffsetX;
    private double _mapOffsetY;
    private double _mapVirtualRight;
    private double _mapVirtualBottom;

    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(22, 23, 28));
    private static readonly Brush PanelBackground = new SolidColorBrush(Color.FromRgb(34, 35, 42));
    private static readonly Brush PanelBorder = new SolidColorBrush(Color.FromRgb(86, 88, 104));
    private static readonly Brush MainForeground = new SolidColorBrush(Color.FromRgb(238, 238, 242));
    private static readonly Brush SubForeground = new SolidColorBrush(Color.FromRgb(180, 184, 198));
    private static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(92, 132, 255));
    private static readonly Brush OrangeAccent = new SolidColorBrush(Color.FromRgb(255, 156, 32));

    public NotePaletteWindow(
        IReadOnlyList<StickyNote> notes,
        IReadOnlyDictionary<Guid, BitmapSource>? noteCaptures,
        Action<Guid?> hoverNote,
        Action<Guid> activateNote,
        Action<Guid> flashNote,
        Action<Guid> deleteNote,
        Action<Guid> toggleThumbnailDisplay,
        Action<Guid, double, double, double, double, bool> updateNoteLayout,
        Action commitNoteLayoutChanges,
        Action<IReadOnlyCollection<Guid>> bringNotesToFront,
        Action<IReadOnlyCollection<Guid>> sendNotesToBack,
        Action<IReadOnlyCollection<Guid>> toggleNotesVisibility,
        Action<string>? selectedNotesCommand = null,
        ICloudTransferService? mobileInboxService = null,
        Func<IReadOnlySet<Guid>>? mobileInboxLocalIds = null,
        Func<CloudNoteDocument, int, int, Task<bool>>? placeMobileNote = null,
        Action? openDriveManager = null,
        Func<Guid, string, Task<bool>>? assignLocalNoteToDevice = null,
        Func<IReadOnlyList<StickyNote>>? liveNotesProvider = null,
        Func<IReadOnlyDictionary<Guid, BitmapSource>>? captureProvider = null)
    {
        _notes = notes;
        _liveNotesProvider = liveNotesProvider;
        _captureProvider = captureProvider;
        _noteCaptures = noteCaptures is null
            ? new Dictionary<Guid, BitmapSource>()
            : new Dictionary<Guid, BitmapSource>(noteCaptures);
        _hoverNote = hoverNote;
        _activateNote = activateNote;
        _flashNote = flashNote;
        _deleteNote = deleteNote;
        _toggleThumbnailDisplay = toggleThumbnailDisplay;
        _updateNoteLayout = updateNoteLayout;
        _commitNoteLayoutChanges = commitNoteLayoutChanges;
        _bringNotesToFront = bringNotesToFront;
        _sendNotesToBack = sendNotesToBack;
        _toggleNotesVisibility = toggleNotesVisibility;
        _selectedNotesCommand = selectedNotesCommand;
        _items = _notes
            .OrderByDescending(n => n.UpdatedAt)
            .Select((n, i) => new NotePaletteItem(n, i + 1))
            .ToList();
        _mobileInboxService = mobileInboxService;
        _mobileInboxLocalIds = mobileInboxLocalIds;
        _placeMobileNote = placeMobileNote;
        _openDriveManager = openDriveManager;
        _assignLocalNoteToDevice = assignLocalNoteToDevice;
        _accountSession = mobileInboxService as ICloudAccountSessionService;
        _mobileInboxPanel = CreateMobileInboxPanel();
        _mobileInboxPanel.Visibility = Visibility.Collapsed;

        Title = GetWindowTitle();
        // 付箋マップを主領域として使えるサイズで開きつつ、小さい作業領域からはみ出さない。
        var availableWidth = Math.Max(360, SystemParameters.WorkArea.Width - 40);
        var availableHeight = Math.Max(340, SystemParameters.WorkArea.Height - 60);
        Width = Math.Min(1060, availableWidth);
        Height = Math.Min(620, availableHeight);
        MinWidth = Math.Min(640, Width);
        MinHeight = Math.Min(420, Height);
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        Topmost = true;
        Background = WindowBackground;
        Foreground = MainForeground;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.F5) return;
            RefreshPaletteFromLiveNotes();
            e.Handled = true;
        };

        var root = new Grid { Margin = new Thickness(12), Background = WindowBackground };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68, GridUnitType.Star), MinWidth = 220 });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32, GridUnitType.Star), MinWidth = 180 });

        var titleRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock
        {
            Text = "MvSticky 付箋マップ",
            FontSize = 21.5,
            FontFamily = new FontFamily("Segoe UI Rounded"),
            FontWeight = FontWeights.Bold,
            Foreground = MainForeground,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleRow.Children.Add(title);

        var actionsHost = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (_mobileInboxService is not null && _mobileInboxLocalIds is not null && _placeMobileNote is not null)
        {
            actionsHost.Children.Add(CreateSmartphoneNotesButton());
        }
        if (_openDriveManager is not null)
        {
            actionsHost.Children.Add(CreateDriveManagerButton());
        }
        Grid.SetColumn(actionsHost, 1);
        titleRow.Children.Add(actionsHost);

        ConfigureAccountButton();
        Grid.SetColumn(_accountButton, 2);
        titleRow.Children.Add(_accountButton);
        Grid.SetColumnSpan(titleRow, 3);
        root.Children.Add(titleRow);

        _mapCanvas = new Canvas
        {
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            ClipToBounds = true
        };
        _mapCanvas.AllowDrop = true;
        _mapCanvas.DragOver += MapCanvas_DragOver;
        _mapCanvas.Drop += async (_, e) => await HandleMobileInboxDropAsync(e);
        _mapCanvas.PreviewMouseLeftButtonDown += MapCanvas_PreviewMouseLeftButtonDown;
        _mapCanvas.PreviewMouseMove += MapCanvas_PreviewMouseMove;
        _mapCanvas.PreviewMouseLeftButtonUp += MapCanvas_PreviewMouseLeftButtonUp;

        var mapBorder = new Border
        {
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            Child = _mapCanvas
        };
        var mapHost = new Grid();
        mapHost.Children.Add(mapBorder);
        Grid.SetRow(mapHost, 1);
        Grid.SetColumn(mapHost, 0);
        root.Children.Add(mapHost);

        _listBox = new ListBox
        {
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            Foreground = MainForeground,
            BorderBrush = PanelBorder,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        _listBox.Resources[typeof(ScrollBar)] = CreateSlimScrollBarStyle();
        _listBox.ItemTemplate = CreateItemTemplate();
        _listBox.ItemsSource = _items;
        _listBox.SelectionChanged += (_, _) =>
        {
            if (_suppressListSelectionSync)
            {
                return;
            }

            if (_listBox.SelectedItem is NotePaletteItem item)
            {
                // リスト側へ選択が移ったら、マップ上の拡大プレビューは閉じる。
                HideMapNotePreview();
                SelectMapMarker(item.Id);
            }
        };
        _listBox.MouseDoubleClick += (_, _) =>
        {
            if (_listBox.SelectedItem is NotePaletteItem item)
            {
                _activateNote(item.Id);
                Close();
            }
        };
        _listBox.PreviewMouseMove += (_, e) =>
        {
            var item = GetPaletteItemFromSource(e.OriginalSource as DependencyObject);
            SetHoveredNote(item?.Id, scrollListIntoView: false);
            if (_assignLocalNoteToDevice is not null && e.LeftButton == MouseButtonState.Pressed && _paletteDragNoteId.HasValue)
            {
                var current = e.GetPosition(_listBox);
                if (Math.Abs(current.X - _paletteDragStart.X) >= SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(current.Y - _paletteDragStart.Y) >= SystemParameters.MinimumVerticalDragDistance)
                {
                    var data = new DataObject();
                    data.SetData("MvSticky.LocalNoteId", _paletteDragNoteId.Value.ToString("D"));
                    DragDrop.DoDragDrop(_listBox, data, DragDropEffects.Copy);
                    _paletteDragNoteId = null;
                }
            }
        };
        _listBox.MouseLeave += (_, _) => SetHoveredNote(null, scrollListIntoView: false);
        _listBox.PreviewMouseLeftButtonDown += (_, e) =>
        {
            var item = GetPaletteItemFromSource(e.OriginalSource as DependencyObject);
            _paletteDragNoteId = item?.Id;
            _paletteDragStart = e.GetPosition(_listBox);
        };
        _listBox.PreviewMouseLeftButtonUp += (_, e) =>
        {
            var item = GetPaletteItemFromSource(e.OriginalSource as DependencyObject);
            if (item is not null)
            {
                SelectMapMarker(item.Id);
            }
            _paletteDragNoteId = null;
        };
        _listBox.PreviewMouseRightButtonUp += (_, e) =>
        {
            var item = GetPaletteItemFromSource(e.OriginalSource as DependencyObject);
            if (item is not null)
            {
                SelectMapMarker(item.Id);
                ShowPaletteItemContextMenu(item);
                e.Handled = true;
            }
        };
        var splitter = new GridSplitter
        {
            Width = 6,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            ResizeDirection = GridResizeDirection.Columns,
            ResizeBehavior = GridResizeBehavior.PreviousAndNext,
            Cursor = Cursors.SizeWE,
            Background = new SolidColorBrush(Color.FromRgb(55, 57, 66)),
            Margin = new Thickness(1, 0, 1, 0)
        };
        splitter.DragCompleted += (_, _) => RenderMap();
        Grid.SetRow(splitter, 1);
        Grid.SetColumn(splitter, 1);
        root.Children.Add(splitter);

        Grid.SetRow(_listBox, 1);
        Grid.SetColumn(_listBox, 2);
        _listBox.Margin = new Thickness(6, 0, 0, 0);
        ScrollViewer.SetHorizontalScrollBarVisibility(_listBox, ScrollBarVisibility.Disabled);
        root.Children.Add(_listBox);

        Content = root;
        UiText.ApplyToWindow(this);

        Loaded += async (_, _) =>
        {
            RenderMap();
            await LoadAccountProfileAsync();
            await ReloadMobileInboxAsync();
        };
        SizeChanged += (_, _) => RenderMap();
        Activated += (_, _) => Topmost = true;
        Closed += (_, _) =>
        {
            SetHoveredNote(null, scrollListIntoView: false);
            _newMobileNotesWindow?.Close();
            // Captures live only for this palette session; release BitmapSource references on close.
            _noteCaptures.Clear();
            _mapMarkers.Clear();
            _mapMarkerOverlays.Clear();
        };
    }

    private static string GetWindowTitle()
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

        var suffix = UiText.T("付箋パレット", "Note Palette");
        return string.IsNullOrWhiteSpace(version)
            ? "MvSticky " + suffix
            : "MvSticky Ver " + version + " " + suffix;
    }

    private static Style CreateSlimScrollBarStyle()
    {
        var style = new Style(typeof(ScrollBar));

        var vertical = new Trigger
        {
            Property = ScrollBar.OrientationProperty,
            Value = Orientation.Vertical
        };
        vertical.Setters.Add(new Setter(FrameworkElement.WidthProperty, 8.0));
        vertical.Setters.Add(new Setter(Control.WidthProperty, 8.0));
        vertical.Setters.Add(new Setter(Control.MinWidthProperty, 8.0));
        vertical.Setters.Add(new Setter(Control.MaxWidthProperty, 8.0));
        style.Triggers.Add(vertical);

        var horizontal = new Trigger
        {
            Property = ScrollBar.OrientationProperty,
            Value = Orientation.Horizontal
        };
        horizontal.Setters.Add(new Setter(FrameworkElement.HeightProperty, 8.0));
        horizontal.Setters.Add(new Setter(Control.HeightProperty, 8.0));
        horizontal.Setters.Add(new Setter(Control.MinHeightProperty, 8.0));
        horizontal.Setters.Add(new Setter(Control.MaxHeightProperty, 8.0));
        style.Triggers.Add(horizontal);

        return style;
    }

    private static DataTemplate CreateItemTemplate()
    {
        var template = new DataTemplate(typeof(NotePaletteItem));

        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.MarginProperty, new Thickness(2));
        border.SetValue(Border.PaddingProperty, new Thickness(7, 5, 7, 5));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(NotePaletteItem.ItemBackground)));
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(NotePaletteItem.ItemBorderBrush)));
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding(nameof(NotePaletteItem.ItemBorderThickness)));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));

        var row = new FrameworkElementFactory(typeof(DockPanel));
        row.SetValue(DockPanel.LastChildFillProperty, true);

        var index = new FrameworkElementFactory(typeof(TextBlock));
        index.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(NotePaletteItem.IndexText)));
        index.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
        index.SetValue(FrameworkElement.WidthProperty, 40.0);
        index.SetValue(DockPanel.DockProperty, Dock.Left);
        index.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
        index.SetValue(TextBlock.ForegroundProperty, OrangeAccent);
        index.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        index.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Right);

        var stack = new FrameworkElementFactory(typeof(StackPanel));
        stack.SetValue(StackPanel.OrientationProperty, Orientation.Vertical);
        stack.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);

        var title = new FrameworkElementFactory(typeof(TextBlock));
        title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(NotePaletteItem.Title)));
        title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        title.SetValue(TextBlock.ForegroundProperty, MainForeground);
        title.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        title.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);

        var sub = new FrameworkElementFactory(typeof(TextBlock));
        sub.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(NotePaletteItem.Subtitle)));
        sub.SetValue(TextBlock.FontSizeProperty, 11.0);
        sub.SetValue(TextBlock.ForegroundProperty, SubForeground);
        sub.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        sub.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);

        stack.AppendChild(title);
        stack.AppendChild(sub);
        row.AppendChild(index);
        row.AppendChild(stack);
        border.AppendChild(row);
        template.VisualTree = border;
        return template;
    }

    private FrameworkElement CreateMapBottomActions()
    {
        var host = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 18, 18)
        };
        host.Children.Add(_mobileInboxPanel);
        return host;
    }

    private Button CreateHeaderActionButton(string text, string toolTip)
    {
        var button = new Button
        {
            Content = text,
            MinWidth = 112,
            Height = 42,
            Padding = new Thickness(16, 0, 16, 0),
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromRgb(45, 52, 64)),
            Foreground = MainForeground,
            BorderBrush = new SolidColorBrush(Color.FromRgb(103, 124, 156)),
            BorderThickness = new Thickness(1),
            FontWeight = FontWeights.SemiBold,
            ToolTip = toolTip
        };

        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
        borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Background))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(BorderBrush))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding(nameof(BorderThickness))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });

        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        presenterFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenterFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenterFactory.SetBinding(ContentPresenter.MarginProperty, new System.Windows.Data.Binding(nameof(Padding))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.AppendChild(presenterFactory);

        button.Template = new ControlTemplate(typeof(Button))
        {
            VisualTree = borderFactory
        };

        return button;
    }

    private static ControlTemplate CreateRoundMiniButtonTemplate()
    {
        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Button.Background))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(Button.BorderBrush))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding(nameof(Button.BorderThickness))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        presenterFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenterFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        borderFactory.AppendChild(presenterFactory);
        return new ControlTemplate(typeof(Button)) { VisualTree = borderFactory };
    }

    private Button CreateSmartphoneNotesButton()
    {
        var button = CreateHeaderActionButton(
            UiText.T("スマホ付箋", "Mobile notes"),
            UiText.T("スマホ付箋ウィンドウを開く", "Open mobile notes window"));
        button.Click += (_, _) => OpenMobileNotesWindow();
        return button;
    }

    private Button CreateDriveManagerButton()
    {
        var button = CreateHeaderActionButton(
            UiText.T("ドライブ管理", "Drive Manager"),
            UiText.T("Google Driveの付箋と転送状態を管理", "Manage Google Drive notes and transfers"));

        button.Click += (_, _) =>
        {
            Topmost = false;
            _openDriveManager?.Invoke();
        };
        return button;
    }

    private void OpenMobileNotesWindow()
    {
        if (_mobileInboxService is null || _mobileInboxLocalIds is null || _placeMobileNote is null)
        {
            return;
        }

        if (_newMobileNotesWindow is not null)
        {
            if (!_newMobileNotesWindow.IsVisible)
            {
                _newMobileNotesWindow.Show();
            }
            _newMobileNotesWindow.Activate();
            return;
        }

        async Task<bool> PlaceAndRefreshAsync(CloudNoteDocument note, int x, int y)
        {
            var placed = await _placeMobileNote(note, x, y);
            if (placed)
            {
                RefreshPaletteFromLiveNotes();
                await ReloadMobileInboxAsync();
            }
            return placed;
        }

        var window = new NewMobileNotesWindow(_mobileInboxService, _mobileInboxLocalIds, PlaceAndRefreshAsync, _assignLocalNoteToDevice)
        {
            Owner = this,
            ShowInTaskbar = false,
            Topmost = true,
            WindowStartupLocation = WindowStartupLocation.Manual
        };

        var left = Left + Math.Max(20, (ActualWidth - window.Width) / 2);
        var top = Top + 64;
        window.Left = Math.Max(SystemParameters.VirtualScreenLeft + 10, left);
        window.Top = Math.Max(SystemParameters.VirtualScreenTop + 10, top);
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_newMobileNotesWindow, window))
            {
                _newMobileNotesWindow = null;
            }
        };

        _newMobileNotesWindow = window;
        window.Show();
    }

    private void ConfigureAccountButton()
    {
        _accountButton.MinWidth = 70;
        _accountButton.Height = 62;
        _accountButton.Padding = new Thickness(6, 4, 6, 4);
        _accountButton.Margin = new Thickness(8, 0, 0, 0);
        _accountButton.Background = new SolidColorBrush(Color.FromRgb(28, 31, 38));
        _accountButton.BorderBrush = new SolidColorBrush(Color.FromRgb(99, 109, 128));
        _accountButton.BorderThickness = new Thickness(1);
        _accountButton.ToolTip = UiText.T("Googleアカウントを選択", "Select Google account");
        _accountButton.IsEnabled = _accountSession is not null;

        var clip = new EllipseGeometry(new Point(18, 18), 18, 18);
        _accountImage.Width = 36;
        _accountImage.Height = 36;
        _accountImage.Stretch = Stretch.UniformToFill;
        _accountImage.Clip = clip;
        _accountImage.Visibility = Visibility.Collapsed;
        _accountInitial.FontSize = 17;
        _accountInitial.FontWeight = FontWeights.SemiBold;
        _accountInitial.Foreground = MainForeground;
        _accountInitial.HorizontalAlignment = HorizontalAlignment.Center;
        _accountInitial.VerticalAlignment = VerticalAlignment.Center;
        _accountInitial.Text = "G";
        _accountName.FontSize = 10.5;
        _accountName.Foreground = SubForeground;
        _accountName.TextAlignment = TextAlignment.Center;
        _accountName.TextTrimming = TextTrimming.CharacterEllipsis;
        _accountName.MaxWidth = 88;
        _accountName.Text = UiText.T("未接続", "No account");
        var avatar = new Grid { Width = 36, Height = 36, HorizontalAlignment = HorizontalAlignment.Center };
        avatar.Children.Add(_accountInitial);
        avatar.Children.Add(_accountImage);
        var content = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center };
        content.Children.Add(avatar);
        content.Children.Add(_accountName);
        _accountButton.Content = content;
        _accountButton.Click += async (_, _) => await SelectGoogleAccountAsync();
    }

    private async Task LoadAccountProfileAsync()
    {
        if (_accountSession is null) return;
        try
        {
            var profile = await _accountSession.GetActiveAccountProfileAsync(CancellationToken.None);
            await ApplyAccountProfileAsync(profile);
        }
        catch
        {
            _accountInitial.Text = "G";
            _accountImage.Visibility = Visibility.Collapsed;
        }
    }

    private async Task SelectGoogleAccountAsync()
    {
        if (_accountSession is null || !_accountButton.IsEnabled) return;
        _accountButton.IsEnabled = false;
        var previousToolTip = _accountButton.ToolTip;
        _accountButton.ToolTip = UiText.T("Googleアカウントを選択しています…", "Selecting Google account...");
        try
        {
            var profile = await _accountSession.SelectAccountAsync(CancellationToken.None);
            await ApplyAccountProfileAsync(profile);
            await ReloadMobileInboxAsync();
        }
        catch (OperationCanceledException)
        {
            // Google画面を閉じた場合は、現在のアカウントと表示をそのまま維持する。
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, UiText.T("Googleアカウント", "Google account"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _accountButton.ToolTip = previousToolTip;
            _accountButton.IsEnabled = true;
        }
    }

    private static string ShortAccountLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return string.Empty;
        var trimmed = label.Trim();
        var at = trimmed.IndexOf('@');
        if (at > 0) trimmed = trimmed[..at];
        return trimmed.Length <= 12 ? trimmed : trimmed[..12] + "…";
    }

    private async Task ApplyAccountProfileAsync(CloudAccountProfile? profile)
    {
        var label = profile?.DisplayName;
        if (string.IsNullOrWhiteSpace(label)) label = profile?.Email;
        var safeLabel = ShortAccountLabel(label);
        _accountInitial.Text = string.IsNullOrWhiteSpace(label) ? "G" : label.Trim()[0].ToString().ToUpperInvariant();
        _accountName.Text = string.IsNullOrWhiteSpace(safeLabel) ? UiText.T("未接続", "No account") : safeLabel;
        _accountButton.ToolTip = string.IsNullOrWhiteSpace(profile?.Email)
            ? UiText.T("Googleアカウントを選択", "Select Google account")
            : profile!.Email + "\n" + UiText.T("クリックしてアカウントを選択", "Click to select an account");
        _accountImage.Visibility = Visibility.Collapsed;
        _accountImage.Source = null;
        if (string.IsNullOrWhiteSpace(profile?.PictureUrl)) return;
        try
        {
            var bytes = await AccountImageHttp.GetByteArrayAsync(profile.PictureUrl);
            using var stream = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            _accountImage.Source = bitmap;
            _accountImage.Visibility = Visibility.Visible;
        }
        catch
        {
            _accountImage.Source = null;
            _accountImage.Visibility = Visibility.Collapsed;
        }
    }

    private Border CreateMobileInboxPanel()
    {
        var panel = new Border
        {
            Width = 390,
            Height = 196,
            Margin = new Thickness(10, 0, 0, 0),
            Padding = new Thickness(10, 8, 10, 10),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            CornerRadius = new CornerRadius(18),
            BorderThickness = new Thickness(2),
            BorderBrush = new SolidColorBrush(Color.FromRgb(199, 99, 226)),
            Background = new SolidColorBrush(Color.FromArgb(228, 31, 33, 40)),
            Visibility = _mobileInboxService is null || _mobileInboxLocalIds is null || _placeMobileNote is null ? Visibility.Collapsed : Visibility.Visible
        };

        var root = new DockPanel();
        var header = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 6) };
        var refresh = new Button
        {
            Content = "↻",
            Width = 32,
            Height = 32,
            Margin = new Thickness(8, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = UiText.T("スマホ付箋を更新", "Refresh mobile notes"),
            Background = new SolidColorBrush(Color.FromRgb(45, 52, 64)),
            Foreground = MainForeground,
            BorderBrush = new SolidColorBrush(Color.FromRgb(103, 124, 156)),
            BorderThickness = new Thickness(1),
            FontWeight = FontWeights.Bold,
            Template = CreateRoundMiniButtonTemplate()
        };
        refresh.Click += async (_, _) => await ReloadMobileInboxAsync();
        DockPanel.SetDock(refresh, Dock.Right);
        header.Children.Add(refresh);
        var title = new TextBlock
        {
            Text = UiText.T("新規スマホ付箋", "New mobile notes"),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = MainForeground,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(title);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        DockPanel.SetDock(_mobileInboxStatus, Dock.Top);
        root.Children.Add(_mobileInboxStatus);

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _mobileInboxItems
        };
        root.Children.Add(scroll);

        panel.Child = root;
        return panel;
    }

    private async Task ReloadMobileInboxAsync()
    {
        if (_mobileInboxService is null || _mobileInboxLocalIds is null || _placeMobileNote is null || _mobileInboxReloadBusy)
        {
            return;
        }

        var localIds = _mobileInboxLocalIds();
        var cache = MobileNotesInboxCacheService.Load()
            .Where(x => !localIds.Contains(x.NoteId))
            .OrderByDescending(x => x.RemoteUpdatedAtUtc)
            .ToList();
        RenderMobileInbox(cache, fromCache: true);

        _mobileInboxReloadBusy = true;
        _mobileInboxStatus.Text = cache.Count == 0
            ? UiText.T("Drive上の新規スマホ付箋を確認中…", "Checking new mobile notes on Drive...")
            : UiText.T($"キャッシュ {cache.Count}件を表示中 / Drive更新確認中…", $"Showing {cache.Count} cached item(s) / checking Drive...");
        try
        {
            var remote = (await _mobileInboxService.ListManagedNotesAsync(CancellationToken.None))
                .Where(x => !localIds.Contains(x.NoteId))
                .OrderByDescending(x => x.CreatedOrTransferred())
                .ToList();
            var cachedById = cache.ToDictionary(x => x.NoteId);
            var merged = new List<MobileNotesInboxCacheEntry>();
            foreach (var info in remote)
            {
                var remoteStamp = MobileNotesInboxCacheService.GetRemoteStamp(info);
                if (cachedById.TryGetValue(info.NoteId, out var cached) && cached.RemoteUpdatedAtUtc >= remoteStamp)
                {
                    merged.Add(cached);
                    continue;
                }

                var doc = await _mobileInboxService.GetManagedNoteDocumentAsync(info.NoteId, CancellationToken.None);
                if (doc is null) continue;
                byte[] preview = Array.Empty<byte>();
                try { preview = await _mobileInboxService.GetManagedPreviewAsync(info.NoteId, CancellationToken.None) ?? Array.Empty<byte>(); }
                catch { }
                merged.Add(new MobileNotesInboxCacheEntry
                {
                    NoteId = info.NoteId,
                    RemoteUpdatedAtUtc = remoteStamp,
                    Document = doc,
                    PreviewBytes = preview
                });
                RenderMobileInbox(merged, fromCache: false);
            }

            // Drive更新中にPCへ配置された付箋が遅い応答で一覧へ戻らないよう、最新IDで再フィルタする。
            var latestLocalIds = _mobileInboxLocalIds();
            merged = merged.Where(x => !latestLocalIds.Contains(x.NoteId)).ToList();
            MobileNotesInboxCacheService.Save(merged);
            RenderMobileInbox(merged, fromCache: false);
        }
        catch (Exception ex)
        {
            _mobileInboxStatus.Text = cache.Count > 0
                ? UiText.T($"キャッシュ {cache.Count}件を表示中 / 更新失敗: ", $"Showing {cache.Count} cached item(s) / refresh failed: ") + ex.Message
                : UiText.T("取得失敗: ", "Load failed: ") + ex.Message;
        }
        finally
        {
            _mobileInboxReloadBusy = false;
        }
    }

    private void RenderMobileInbox(IEnumerable<MobileNotesInboxCacheEntry> entries, bool fromCache)
    {
        var list = entries.OrderByDescending(x => x.RemoteUpdatedAtUtc).ToList();
        _mobileInboxItems.Children.Clear();
        foreach (var entry in list)
        {
            _mobileInboxItems.Children.Add(CreateMobileInboxCard(entry.Document, entry.PreviewBytes));
        }
        SetMobileInboxStatus(list.Count, fromCache ? UiText.T("キャッシュ", "Cache") : UiText.T("Drive更新", "Drive refreshed"));
    }

    private void SetMobileInboxStatus(int count, string prefix)
    {
        _mobileInboxStatus.Text = count == 0
            ? UiText.T("新規スマホ付箋はありません。", "No new mobile notes.")
            : UiText.T($"{prefix}: {count}件 / 掴んで実モニターへ配置", $"{prefix}: {count} item(s) / drag onto a display");
    }

    private FrameworkElement CreateMobileInboxCard(CloudNoteDocument note, byte[]? previewBytes)
    {
        var deviceName = MobileDevicePresentation.DetectDeviceName(note);
        var border = new Border
        {
            Width = 116,
            Height = 118,
            Margin = new Thickness(4),
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(2),
            BorderBrush = MobileDevicePresentation.GetDeviceBorderBrush(deviceName),
            Background = MobileDevicePresentation.GetDeviceCardBrush(deviceName),
            Tag = note,
            Cursor = Cursors.Arrow,
            ToolTip = UiText.T("付箋全体をドラッグして実モニターへ配置", "Drag the whole note onto a display")
        };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        if (previewBytes is { Length: > 0 })
        {
            try
            {
                using var stream = new MemoryStream(previewBytes);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                grid.Children.Add(new Image
                {
                    Source = bitmap,
                    Stretch = Stretch.UniformToFill,
                    ClipToBounds = true,
                    Margin = new Thickness(-2, -2, -2, 4)
                });
            }
            catch
            {
            }
        }

        var title = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(note.Title) ? UiText.T("（無題）", "(Untitled)") : note.Title,
            FontSize = 9,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.Black,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxHeight = 26
        };
        Grid.SetRow(title, 1);
        var deviceTag = new TextBlock
        {
            Text = deviceName,
            FontSize = 8.4,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.Black,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 98
        };
        Grid.SetRow(deviceTag, 2);
        var hint = new TextBlock
        {
            Text = UiText.T("D&D", "D&D"),
            FontSize = 9,
            Foreground = new SolidColorBrush(Color.FromRgb(36, 96, 76)),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        Grid.SetRow(hint, 3);
        grid.Children.Add(title);
        grid.Children.Add(deviceTag);
        grid.Children.Add(hint);
        border.Child = grid;

        border.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ChangedButton != MouseButton.Left) return;
            _mobileInboxDragStart = e.GetPosition(border);
        };
        border.PreviewMouseMove += async (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _mobileInboxOperationBusy || _mobileInboxDragging || _placeMobileNote is null)
            {
                return;
            }

            var p = e.GetPosition(border);
            if (Math.Abs(p.X - _mobileInboxDragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(p.Y - _mobileInboxDragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            _mobileInboxDragging = true;
            GiveFeedbackEventHandler feedback = (_, args) =>
            {
                Mouse.SetCursor(Cursors.SizeAll);
                args.UseDefaultCursors = false;
                args.Handled = true;
            };
            border.GiveFeedback += feedback;
            try
            {
                var data = new DataObject();
                data.SetData(typeof(CloudNoteDocument), note);
                data.SetData("MvSticky.MobileNote", note.NoteId.ToString("D"));
                var effect = DragDrop.DoDragDrop(border, data, DragDropEffects.Copy);
                if (effect == DragDropEffects.None)
                {
                    var px = WinFormsControl.MousePosition;
                    if (!IsScreenPointInsidePaletteWindow(px.X, px.Y))
                    {
                        _mobileInboxStatus.Text = UiText.T("PCへ付箋を展開中…", "Placing note on PC...");
                        var placed = await _placeMobileNote(note, px.X, px.Y);
                        if (placed)
                        {
                            // Drive再読込を待たず、配置済みIDでキャッシュを即時除外して表示を確定する。
                            var latestLocalIds = _mobileInboxLocalIds?.Invoke() ?? new HashSet<Guid>();
                            var remaining = MobileNotesInboxCacheService.Load()
                                .Where(x => !latestLocalIds.Contains(x.NoteId))
                                .ToList();
                            MobileNotesInboxCacheService.Save(remaining);
                            RenderMobileInbox(remaining, fromCache: true);
                            RefreshPaletteFromLiveNotes();
                        }
                    }
                }
            }
            finally
            {
                border.GiveFeedback -= feedback;
                _mobileInboxDragging = false;
                Cursor = Cursors.Arrow;
                Mouse.SetCursor(Cursors.Arrow);
            }
        };
        border.MouseRightButtonUp += (_, e) =>
        {
            ShowMobileInboxDriveDeleteMenu(border, note);
            e.Handled = true;
        };
        return border;
    }

    private bool IsScreenPointInsidePaletteWindow(int screenX, int screenY)
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is null) return false;
        var topLeft = PointToScreen(new Point(0, 0));
        var bottomRight = PointToScreen(new Point(ActualWidth, ActualHeight));
        return screenX >= topLeft.X && screenX <= bottomRight.X && screenY >= topLeft.Y && screenY <= bottomRight.Y;
    }

    private void ShowMobileInboxDriveDeleteMenu(FrameworkElement target, CloudNoteDocument note)
    {
        if (_mobileInboxService is null) return;
        var menu = new ContextMenu
        {
            Padding = new Thickness(3)
        };
        AddMvStickyMenuHeader(menu, UiText.T("MvSticky スマホ付箋操作", "MvSticky Mobile Note Actions"));
        var delete = new MenuItem { Header = UiText.T("ドライブ上から削除", "Delete from Drive") };
        delete.Click += async (_, _) =>
        {
            var answer = MessageBox.Show(
                this,
                UiText.T("このスマホ付箋をGoogle Drive上から削除しますか？\nPCへ配置済みの付箋は削除しません。", "Delete this mobile note from Google Drive?\nA note already placed on the PC will not be deleted."),
                "MvSticky",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
            Cursor = Cursors.Wait;
            _mobileInboxOperationBusy = true;
            try
            {
                var result = await _mobileInboxService.DeleteManagedNoteAsync(note.NoteId, null, CancellationToken.None);
                if (!result.Success) throw new InvalidOperationException(result.ErrorMessage);
                var remaining = MobileNotesInboxCacheService.Load().Where(x => x.NoteId != note.NoteId).ToList();
                MobileNotesInboxCacheService.Save(remaining);
                RenderMobileInbox(remaining, fromCache: true);
                _mobileInboxStatus.Text = UiText.T("Drive上から削除しました。スマホ付箋一覧を更新しました。", "Deleted from Drive. The mobile note list was updated.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                _mobileInboxOperationBusy = false;
                Cursor = Cursors.Arrow;
            }
        };
        menu.Items.Add(delete);
        menu.PlacementTarget = target;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private static Brush TryBrush(string? value, Color fallback)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            try
            {
                return (Brush)new BrushConverter().ConvertFromString(value)!;
            }
            catch
            {
            }
        }

        return new SolidColorBrush(fallback);
    }

    private void MapCanvas_DragOver(object? sender, DragEventArgs e)
    {
        e.Effects = _placeMobileNote is not null && e.Data.GetDataPresent(typeof(CloudNoteDocument))
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private async Task HandleMobileInboxDropAsync(DragEventArgs e)
    {
        if (_placeMobileNote is null || !e.Data.GetDataPresent(typeof(CloudNoteDocument)))
        {
            return;
        }

        if (e.Data.GetData(typeof(CloudNoteDocument)) is not CloudNoteDocument note)
        {
            return;
        }

        var point = e.GetPosition(_mapCanvas);
        if (!TryMapPointToVirtualDip(point, out var dip))
        {
            return;
        }

        var device = DipsToDevicePixels(dip.X, dip.Y);
        var placed = await _placeMobileNote(note, (int)Math.Round(device.X), (int)Math.Round(device.Y));
        if (placed)
        {
            RefreshPaletteFromLiveNotes();
            await ReloadMobileInboxAsync();
        }

        e.Effects = placed ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private bool TryMapPointToVirtualDip(Point mapPoint, out Point dip)
    {
        dip = default;
        if (_mapScale <= 0)
        {
            return false;
        }

        var x = _mapVirtualLeft + ((mapPoint.X - _mapOffsetX) / _mapScale);
        var y = _mapVirtualTop + ((mapPoint.Y - _mapOffsetY) / _mapScale);
        x = Math.Max(_mapVirtualLeft, Math.Min(_mapVirtualRight, x));
        y = Math.Max(_mapVirtualTop, Math.Min(_mapVirtualBottom, y));
        dip = new Point(x, y);
        return true;
    }

    private void ShowSelectedNotesContextMenu(FrameworkElement placementTarget)
    {
        var menu = new ContextMenu
        {
            Padding = new Thickness(3),
            PlacementTarget = placementTarget,
            Placement = PlacementMode.MousePoint
        };
        AddMvStickyMenuHeader(menu, UiText.T("MvSticky 選択付箋整列", "MvSticky Selected Note Layout"));

        AddSelectedNotesCommandMenuItem(menu, UiText.T("選択付箋を上端合わせ", "Align selected notes to top"), "AlignTop", _selectedNoteIds.Count >= 2);
        AddSelectedNotesCommandMenuItem(menu, UiText.T("選択付箋を左端合わせ", "Align selected notes to left"), "AlignLeft", _selectedNoteIds.Count >= 2);
        AddSelectedNotesCommandMenuItem(menu, UiText.T("選択付箋を右端合わせ", "Align selected notes to right"), "AlignRight", _selectedNoteIds.Count >= 2);
        AddSelectedNotesCommandMenuItem(menu, UiText.T("選択付箋を下端合わせ", "Align selected notes to bottom"), "AlignBottom", _selectedNoteIds.Count >= 2);
        menu.Items.Add(new Separator());
        AddSelectedNotesCommandMenuItem(menu, UiText.T("選択付箋幅合わせ", "Match selected note width"), "MatchWidth", _selectedNoteIds.Count >= 2);
        AddSelectedNotesCommandMenuItem(menu, UiText.T("選択付箋高さ合わせ", "Match selected note height"), "MatchHeight", _selectedNoteIds.Count >= 2);
        AddSelectedNotesCommandMenuItem(menu, UiText.T("均等割", "Distribute evenly"), "Distribute", _selectedNoteIds.Count >= 3);
        menu.Items.Add(new Separator());
        AddSelectedNotesCommandMenuItem(menu, UiText.T("左から寄せて整列", "Pack from left"), "PackLeft", _selectedNoteIds.Count >= 2);
        AddSelectedNotesCommandMenuItem(menu, UiText.T("上から寄せて整列", "Pack from top"), "PackTop", _selectedNoteIds.Count >= 2);
        menu.IsOpen = true;
    }

    private void AddSelectedNotesCommandMenuItem(ContextMenu menu, string text, string command, bool enabled)
    {
        var item = new MenuItem
        {
            Header = text,
            IsEnabled = enabled,
            Background = new SolidColorBrush(Color.FromRgb(32, 33, 36)),
            Foreground = new SolidColorBrush(Color.FromRgb(245, 245, 245)),
            Padding = new Thickness(12, 6, 12, 6)
        };
        item.Click += (_, _) =>
        {
            _selectedNotesCommand?.Invoke(command);
            Dispatcher.BeginInvoke(new Action(RefreshPaletteFromLiveNotes), System.Windows.Threading.DispatcherPriority.Background);
        };
        menu.Items.Add(item);
    }

    private void ShowPaletteItemContextMenu(NotePaletteItem item)
    {
        var menu = new ContextMenu
        {
            Padding = new Thickness(3)
        };
        AddMvStickyMenuHeader(menu, UiText.T("MvSticky 付箋パレット操作", "MvSticky Note Palette Actions"));

        var show = new MenuItem { Header = UiText.T("この付箋を表示", "Show this note") };
        show.Click += (_, _) =>
        {
            _activateNote(item.Id);
            Close();
        };
        menu.Items.Add(show);

        var flash = new MenuItem { Header = UiText.T("この付箋を点滅", "Flash this note") };
        flash.Click += (_, _) =>
        {
            _flashNote(item.Id);
        };
        menu.Items.Add(flash);

        menu.Items.Add(new Separator());

        var delete = new MenuItem
        {
            Header = UiText.T("この付箋を削除", "Delete this note")
        };
        delete.Click += (_, _) =>
        {
            _deleteNote(item.Id);
            Close();
        };
        menu.Items.Add(delete);

        foreach (var obj in menu.Items)
        {
            if (obj is MenuItem mi)
            {
                mi.Background = new SolidColorBrush(Color.FromRgb(32, 33, 36));
                mi.Foreground = new SolidColorBrush(Color.FromRgb(245, 245, 245));
                mi.Padding = new Thickness(12, 6, 12, 6);
            }
        }

        menu.PlacementTarget = _listBox;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    public void RefreshFromLiveNotes()
    {
        RefreshPaletteFromLiveNotes();
    }

    private void RefreshPaletteFromLiveNotes()
    {
        var selectedId = (_listBox.SelectedItem as NotePaletteItem)?.Id;
        if (_liveNotesProvider is not null)
        {
            _notes = _liveNotesProvider()
                .GroupBy(n => n.Id)
                .Select(g => g.First())
                .ToList();
        }
        if (_captureProvider is not null)
        {
            _noteCaptures.Clear();
            foreach (var pair in _captureProvider())
            {
                _noteCaptures[pair.Key] = pair.Value;
            }
        }
        _selectedNoteIds.RemoveWhere(id => _notes.All(n => n.Id != id));
        if (_selectedNoteId.HasValue && _notes.All(n => n.Id != _selectedNoteId.Value))
        {
            _selectedNoteId = null;
        }
        _items.Clear();
        _items.AddRange(_notes
            .OrderByDescending(n => n.UpdatedAt)
            .Select((n, i) => new NotePaletteItem(n, i + 1)));
        _listBox.ItemsSource = null;
        _listBox.ItemsSource = _items;
        if (selectedId.HasValue)
        {
            _listBox.SelectedItem = _items.FirstOrDefault(x => x.Id == selectedId.Value);
        }
        RenderMap();
    }

    private void RenderMap()
    {
        if (!IsLoaded)
        {
            return;
        }

        if (_draggingNote is not null)
        {
            return;
        }

        _mapCanvas.Children.Clear();
        _mapMarkers.Clear();
        _mapMarkerOverlays.Clear();
        _screenDipRects.Clear();

        var screens = WinFormsScreen.AllScreens
            .Select(ToDipRect)
            .ToList();
        _screenDipRects.AddRange(screens);

        if (screens.Count == 0)
        {
            return;
        }

        var left = screens.Min(s => s.Left);
        var top = screens.Min(s => s.Top);
        var right = screens.Max(s => s.Right);
        var bottom = screens.Max(s => s.Bottom);
        _mapVirtualLeft = left;
        _mapVirtualTop = top;
        _mapVirtualRight = right;
        _mapVirtualBottom = bottom;
        var totalW = Math.Max(1, right - left);
        var totalH = Math.Max(1, bottom - top);

        var w = Math.Max(1, _mapCanvas.ActualWidth);
        var h = Math.Max(1, _mapCanvas.ActualHeight);
        var scale = Math.Min((w - 20) / totalW, (h - 20) / totalH);
        if (double.IsNaN(scale) || scale <= 0)
        {
            scale = 0.08;
        }

        var ox = (w - totalW * scale) / 2;
        var oy = Math.Max(10, (h - totalH * scale) / 2);
        _mapScale = scale;
        _mapOffsetX = ox;
        _mapOffsetY = oy;

        foreach (var screen in screens)
        {
            var rect = new Border
            {
                Width = screen.Width * scale,
                Height = screen.Height * scale,
                BorderBrush = PanelBorder,
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(35, 36, 40)),
                Tag = screen
            };
            rect.MouseRightButtonUp += (_, e) =>
            {
                ShowMonitorContextMenu(screen);
                e.Handled = true;
            };
            Canvas.SetLeft(rect, ox + (screen.Left - left) * scale);
            Canvas.SetTop(rect, oy + (screen.Top - top) * scale);
            _mapCanvas.Children.Add(rect);

            var label = new TextBlock
            {
                Text = screen.Name,
                Foreground = SubForeground,
                FontSize = 10,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(label, ox + (screen.Left - left) * scale + 4);
            Canvas.SetTop(label, oy + (screen.Top - top) * scale + 4);
            _mapCanvas.Children.Add(label);
        }

        foreach (var note in _notes)
        {
            // notes.json の Width/Height は通常表示サイズを保持する。付箋マップでは
            // 現在の表示モードに合わせた実配置サイズを描画する。
            var displayWidth = GetDisplayedNoteWidth(note);
            var displayHeight = GetDisplayedNoteHeight(note);
            var mapBounds = GetNoteMapBounds(note, displayWidth, displayHeight);
            var nw = Math.Max(10, mapBounds.Width * scale);
            var nh = Math.Max(8, mapBounds.Height * scale);
            var highlighted = _hoveredNoteId == note.Id || _selectedNoteIds.Contains(note.Id);
            var markerContent = new Grid
            {
                ClipToBounds = true,
                IsHitTestVisible = false
            };

            if (_noteCaptures.TryGetValue(note.Id, out var capture))
            {
                var image = new Image
                {
                    Source = capture,
                    Stretch = Stretch.UniformToFill,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    IsHitTestVisible = false
                };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                markerContent.Children.Add(image);
            }

            var overlay = new Border
            {
                Background = highlighted
                    ? new SolidColorBrush(Color.FromArgb(38, 255, 156, 32))
                    : Brushes.Transparent,
                IsHitTestVisible = false
            };
            markerContent.Children.Add(overlay);

            var hasCapture = _noteCaptures.ContainsKey(note.Id);
            var marker = new Border
            {
                Width = nw,
                Height = nh,
                BorderBrush = highlighted ? OrangeAccent : Accent,
                BorderThickness = new Thickness(highlighted ? 3 : 2),
                Background = hasCapture
                    ? Brushes.Transparent
                    : highlighted
                        ? new SolidColorBrush(Color.FromArgb(150, 255, 156, 32))
                        : new SolidColorBrush(Color.FromArgb(110, 92, 132, 255)),
                ClipToBounds = true,
                Child = markerContent,
                ToolTip = MakeTitle(note),
                Tag = note.Id
            };
            marker.MouseEnter += (_, _) => SetHoveredNote(note.Id, scrollListIntoView: true);
            marker.MouseLeave += (_, _) =>
            {
                if (_isDraggingMarker || ReferenceEquals(_draggingMarker, marker))
                {
                    return;
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_hoveredNoteId == note.Id && !marker.IsMouseOver && _draggingMarker is null)
                    {
                        SetHoveredNote(null, scrollListIntoView: false);
                    }
                }));
            };
            marker.MouseLeftButtonDown += (_, e) =>
            {
                var modifiers = Keyboard.Modifiers;
                var ctrlOnly = (modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == ModifierKeys.Control;
                if (ctrlOnly)
                {
                    _ctrlSelectionClickActive = true;
                    HideMapNotePreview();
                    ToggleSelection(note.Id);
                    e.Handled = true;
                    return;
                }

                if (!_selectedNoteIds.Contains(note.Id) || _selectedNoteIds.Count <= 1)
                {
                    SetSingleSelection(note.Id);
                }
                else
                {
                    _selectedNoteId = note.Id;
                    UpdateListSelectionFromPrimarySelection();
                    UpdateMapMarkerHighlights();
                }

                BeginMarkerDrag(note, marker, e.GetPosition(_mapCanvas));
                e.Handled = true;
            };
            marker.MouseMove += (_, e) =>
            {
                if (_draggingNote is null || !ReferenceEquals(_draggingMarker, marker) || !marker.IsMouseCaptured)
                {
                    return;
                }

                var p = e.GetPosition(_mapCanvas);
                _dragLastMapPoint = p;
                var dx = p.X - _dragStartMapPoint.X;
                var dy = p.Y - _dragStartMapPoint.Y;
                if (!_isDraggingMarker && Math.Abs(dx) < 4 && Math.Abs(dy) < 4)
                {
                    return;
                }

                _isDraggingMarker = true;
                UpdateDraggedMarkerPreview(p);
                e.Handled = true;
            };
            marker.MouseLeftButtonUp += (_, e) =>
            {
                if (_ctrlSelectionClickActive)
                {
                    _ctrlSelectionClickActive = false;
                    HideMapNotePreview();
                    SetHoveredNote(marker.IsMouseOver ? note.Id : null, scrollListIntoView: false);
                    e.Handled = true;
                    return;
                }

                if (_draggingNote is not null && ReferenceEquals(_draggingMarker, marker))
                {
                    _endingMarkerDrag = true;
                    var clickedNoteId = note.Id;
                    var wasDragging = _isDraggingMarker;
                    marker.ReleaseMouseCapture();

                    if (wasDragging)
                    {
                        UpdateDraggedMarkerPreview(_dragLastMapPoint);
                        var finalStates = _draggedNotes
                            .Select(state => new
                            {
                                state.Note,
                                state.Marker,
                                MapLeft = state.StartLeft + _dragGroupDeltaLeft,
                                MapTop = state.StartTop + _dragGroupDeltaTop,
                                state.MapWidth,
                                state.MapHeight,
                                Width = state.Note.Width,
                                Height = state.Note.Height
                            })
                            .Select(state =>
                            {
                                var position = MapPositionToNotePosition(
                                    state.MapLeft,
                                    state.MapTop,
                                    state.MapWidth,
                                    state.MapHeight);
                                return new
                                {
                                    state.Note,
                                    state.Marker,
                                    state.MapLeft,
                                    state.MapTop,
                                    Left = position.X,
                                    Top = position.Y,
                                    state.Width,
                                    state.Height
                                };
                            })
                            .ToList();

                        foreach (var state in finalStates)
                        {
                            CommitDraggedMarkerVisual(state.Marker, state.MapLeft, state.MapTop);
                        }

                        ClearMarkerDragState();
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            try
                            {
                                foreach (var state in finalStates)
                                {
                                    _updateNoteLayout(state.Note.Id, state.Left, state.Top, state.Width, state.Height, true);
                                }
                                _commitNoteLayoutChanges();
                            }
                            catch
                            {
                            }
                            RenderMap();
                        }));
                    }
                    else if (e.ClickCount >= 2)
                    {
                        ClearMarkerDragState();
                        HideMapNotePreview();
                        _toggleThumbnailDisplay(clickedNoteId);
                        Dispatcher.BeginInvoke(new Action(RefreshPaletteFromLiveNotes), System.Windows.Threading.DispatcherPriority.Background);
                    }
                    else
                    {
                        ClearMarkerDragState();
                        ShowMapNotePreview(clickedNoteId, e.GetPosition(_mapCanvas));
                    }

                    SetHoveredNote(marker.IsMouseOver ? clickedNoteId : null, scrollListIntoView: marker.IsMouseOver);
                    e.Handled = true;
                    return;
                }

                e.Handled = true;
            };
            marker.MouseRightButtonUp += (_, e) =>
            {
                HideMapNotePreview();
                if (!_selectedNoteIds.Contains(note.Id))
                {
                    SetSingleSelection(note.Id);
                }
                else
                {
                    _selectedNoteId = note.Id;
                    UpdateListSelectionFromPrimarySelection();
                    UpdateMapMarkerHighlights();
                }
                if (_selectedNoteIds.Count >= 2)
                {
                    ShowSelectedNotesContextMenu(marker);
                }
                else
                {
                    ShowPaletteItemContextMenu(_items.FirstOrDefault(x => x.Id == note.Id) ?? new NotePaletteItem(note, 0));
                }
                e.Handled = true;
            };
            marker.LostMouseCapture += (_, _) =>
            {
                if (!ReferenceEquals(_draggingMarker, marker))
                {
                    return;
                }

                if (_endingMarkerDrag)
                {
                    return;
                }

                foreach (var state in _draggedNotes)
                {
                    state.Marker.RenderTransform = null;
                }

                ClearMarkerDragState();
                SetHoveredNote(marker.IsMouseOver ? note.Id : null, scrollListIntoView: marker.IsMouseOver);
            };

            Canvas.SetLeft(marker, ox + (mapBounds.Left - left) * scale);
            Canvas.SetTop(marker, oy + (mapBounds.Top - top) * scale);
            _mapMarkers[note.Id] = marker;
            _mapMarkerOverlays[note.Id] = overlay;
            _mapCanvas.Children.Add(marker);
        }

        _selectionRectangle.Visibility = Visibility.Collapsed;
        _mapCanvas.Children.Add(_selectionRectangle);
        UpdateMapMarkerHighlights();
    }

    private static double GetDisplayedNoteWidth(StickyNote note)
    {
        var mode = note.DisplayCycleMode?.Trim();
        if (string.Equals(mode, "Thumbnail", StringComparison.OrdinalIgnoreCase))
        {
            return 128.0;
        }
        if (string.Equals(mode, "DoubleSize", StringComparison.OrdinalIgnoreCase))
        {
            return Math.Max(1.0, note.Width) * 2.0;
        }
        return Math.Max(1.0, note.Width);
    }

    private static double GetDisplayedNoteHeight(StickyNote note)
    {
        var mode = note.DisplayCycleMode?.Trim();
        if (string.Equals(mode, "Thumbnail", StringComparison.OrdinalIgnoreCase))
        {
            return 128.0;
        }
        if (string.Equals(mode, "DoubleSize", StringComparison.OrdinalIgnoreCase))
        {
            return Math.Max(1.0, note.Height) * 2.0;
        }
        return Math.Max(1.0, note.Height);
    }

    private void ShowMapNotePreview(Guid noteId, Point anchorPoint)
    {
        HideMapNotePreview();
        if (!_noteCaptures.TryGetValue(noteId, out var capture))
        {
            return;
        }

        var availableWidth = Math.Max(160.0, _mapCanvas.ActualWidth - 24.0);
        var availableHeight = Math.Max(120.0, _mapCanvas.ActualHeight - 24.0);
        var aspect = capture.PixelHeight > 0 ? (double)capture.PixelWidth / capture.PixelHeight : 1.0;
        var previewWidth = Math.Min(520.0, availableWidth * 0.62);
        var previewHeight = previewWidth / Math.Max(0.1, aspect);
        if (previewHeight > Math.Min(420.0, availableHeight * 0.72))
        {
            previewHeight = Math.Min(420.0, availableHeight * 0.72);
            previewWidth = previewHeight * Math.Max(0.1, aspect);
        }

        var image = new Image
        {
            Source = capture,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        _mapNotePreview = new Border
        {
            Width = Math.Max(120.0, previewWidth),
            Height = Math.Max(90.0, previewHeight),
            BorderBrush = OrangeAccent,
            BorderThickness = new Thickness(3),
            Background = new SolidColorBrush(Color.FromRgb(13, 14, 18)),
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(4),
            Child = image,
            IsHitTestVisible = false
        };
        _mapNotePreviewId = noteId;
        Panel.SetZIndex(_mapNotePreview, 10000);

        const double gap = 14.0;
        var left = anchorPoint.X + gap;
        var top = anchorPoint.Y + gap;
        if (left + _mapNotePreview.Width > _mapCanvas.ActualWidth - 8)
        {
            left = anchorPoint.X - _mapNotePreview.Width - gap;
        }
        if (top + _mapNotePreview.Height > _mapCanvas.ActualHeight - 8)
        {
            top = anchorPoint.Y - _mapNotePreview.Height - gap;
        }
        left = Math.Max(8, Math.Min(left, Math.Max(8, _mapCanvas.ActualWidth - _mapNotePreview.Width - 8)));
        top = Math.Max(8, Math.Min(top, Math.Max(8, _mapCanvas.ActualHeight - _mapNotePreview.Height - 8)));

        Canvas.SetLeft(_mapNotePreview, left);
        Canvas.SetTop(_mapNotePreview, top);
        _mapCanvas.Children.Add(_mapNotePreview);
    }

    private void HideMapNotePreview()
    {
        if (_mapNotePreview is not null)
        {
            _mapCanvas.Children.Remove(_mapNotePreview);
        }
        _mapNotePreview = null;
        _mapNotePreviewId = null;
    }

    private void BeginMarkerDrag(StickyNote clickedNote, Border clickedMarker, Point startPoint)
    {
        _draggedNotes.Clear();
        _draggingNote = clickedNote;
        _draggingMarker = clickedMarker;
        _dragStartMapPoint = startPoint;
        _dragLastMapPoint = startPoint;
        var clickedBounds = GetNoteMapBounds(clickedNote);
        _dragStartNoteLeft = clickedBounds.Left;
        _dragStartNoteTop = clickedBounds.Top;
        _dragPreviewLeft = clickedBounds.Left;
        _dragPreviewTop = clickedBounds.Top;
        _dragGroupDeltaLeft = 0;
        _dragGroupDeltaTop = 0;
        _isDraggingMarker = false;
        _endingMarkerDrag = false;

        var dragNotes = GetNotesToDrag(clickedNote);
        var dragBounds = dragNotes.ToDictionary(n => n.Id, n => GetNoteMapBounds(n));
        _dragGroupMinLeft = dragBounds.Values.Min(b => b.Left);
        _dragGroupMinTop = dragBounds.Values.Min(b => b.Top);
        _dragGroupMaxRight = dragBounds.Values.Max(b => b.Right);
        _dragGroupMaxBottom = dragBounds.Values.Max(b => b.Bottom);

        foreach (var note in dragNotes)
        {
            if (!_mapMarkers.TryGetValue(note.Id, out var marker))
            {
                continue;
            }

            var transform = new TranslateTransform();
            marker.RenderTransform = transform;
            var bounds = dragBounds[note.Id];
            _draggedNotes.Add(new DraggedNoteState(
                note, marker, transform, bounds.Left, bounds.Top, bounds.Width, bounds.Height));
            if (ReferenceEquals(marker, clickedMarker))
            {
                _draggingMarkerTransform = transform;
            }
        }

        if (_draggingMarkerTransform is null)
        {
            _draggingMarkerTransform = new TranslateTransform();
            clickedMarker.RenderTransform = _draggingMarkerTransform;
        }

        clickedMarker.CaptureMouse();
    }

    private IReadOnlyList<StickyNote> GetNotesToDrag(StickyNote clickedNote)
    {
        if (_selectedNoteIds.Contains(clickedNote.Id) && _selectedNoteIds.Count > 1)
        {
            var selected = _notes.Where(n => _selectedNoteIds.Contains(n.Id) && _mapMarkers.ContainsKey(n.Id)).ToList();
            if (selected.Count > 0)
            {
                return selected;
            }
        }

        return new[] { clickedNote };
    }

    private void ShowMonitorContextMenu(ScreenDipRect screen)
    {
        var notesOnScreen = GetNotesOnScreen(screen).ToList();
        var selectedOnScreen = notesOnScreen.Where(n => _selectedNoteIds.Contains(n.Id)).ToList();
        var menu = new ContextMenu
        {
            PlacementTarget = _mapCanvas,
            Placement = PlacementMode.MousePoint
        };
        AddMvStickyMenuHeader(menu, UiText.T("MvSticky モニター内付箋操作", "MvSticky Monitor Note Actions"));

        AddMonitorMenuItem(menu, UiText.T("モニター内全付箋選択", "Select all notes on monitor"), () => SelectNotes(notesOnScreen.Select(n => n.Id)), notesOnScreen.Count > 0);
        menu.Items.Add(new Separator());
        AddMonitorMenuItem(menu, UiText.T("選択付箋を上端合わせ", "Align selected notes to top"), () => AlignSelectedNotes(selectedOnScreen, screen, AlignOperation.Top), selectedOnScreen.Count >= 2);
        AddMonitorMenuItem(menu, UiText.T("選択付箋を左端合わせ", "Align selected notes to left"), () => AlignSelectedNotes(selectedOnScreen, screen, AlignOperation.Left), selectedOnScreen.Count >= 2);
        AddMonitorMenuItem(menu, UiText.T("選択付箋を右端合わせ", "Align selected notes to right"), () => AlignSelectedNotes(selectedOnScreen, screen, AlignOperation.Right), selectedOnScreen.Count >= 2);
        AddMonitorMenuItem(menu, UiText.T("選択付箋を下端合わせ", "Align selected notes to bottom"), () => AlignSelectedNotes(selectedOnScreen, screen, AlignOperation.Bottom), selectedOnScreen.Count >= 2);
        menu.Items.Add(new Separator());
        AddMonitorMenuItem(menu, UiText.T("選択付箋幅合わせ", "Match selected note width"), () => AlignSelectedNotes(selectedOnScreen, screen, AlignOperation.MatchWidth), selectedOnScreen.Count >= 2);
        AddMonitorMenuItem(menu, UiText.T("選択付箋高さ合わせ", "Match selected note height"), () => AlignSelectedNotes(selectedOnScreen, screen, AlignOperation.MatchHeight), selectedOnScreen.Count >= 2);
        AddMonitorMenuItem(menu, UiText.T("均等割", "Distribute evenly"), () => AlignSelectedNotes(selectedOnScreen, screen, AlignOperation.Distribute), selectedOnScreen.Count >= 3);
        menu.Items.Add(new Separator());
        AddMonitorMenuItem(menu, UiText.T("左上から順にタイル貼り", "Tile from top-left"), () => AlignSelectedNotes(selectedOnScreen, screen, AlignOperation.Tile), selectedOnScreen.Count >= 1);
        menu.Items.Add(new Separator());
        AddMonitorMenuItem(menu, UiText.T("選択付箋を最前面", "Bring selected notes to front"), () => _bringNotesToFront(selectedOnScreen.Select(n => n.Id).ToArray()), selectedOnScreen.Count >= 1);
        AddMonitorMenuItem(menu, UiText.T("選択付箋を最後面", "Send selected notes to back"), () => _sendNotesToBack(selectedOnScreen.Select(n => n.Id).ToArray()), selectedOnScreen.Count >= 1);
        AddMonitorMenuItem(menu, UiText.T("選択付箋を表示／非表示", "Show/hide selected notes"), () => _toggleNotesVisibility(selectedOnScreen.Select(n => n.Id).ToArray()), selectedOnScreen.Count >= 1);
        menu.IsOpen = true;
    }

    private static void AddMonitorMenuItem(ContextMenu menu, string text, Action onClick, bool enabled)
    {
        var item = new MenuItem { Header = text, IsEnabled = enabled };
        item.Click += (_, _) => onClick();
        menu.Items.Add(item);
    }

    private static void AddMvStickyMenuHeader(ContextMenu menu, string title)
    {
        menu.Background = new SolidColorBrush(Color.FromRgb(32, 33, 36));
        menu.Foreground = new SolidColorBrush(Color.FromRgb(245, 245, 245));
        menu.BorderBrush = new SolidColorBrush(Color.FromRgb(80, 84, 94));
        menu.BorderThickness = new Thickness(1);
        menu.FontFamily = new FontFamily("Yu Gothic UI");
        menu.FontSize = 16;
        menu.Items.Add(new MenuItem { Header = title, IsEnabled = false, FontWeight = FontWeights.Bold });
        menu.Items.Add(new Separator());
    }

    private IReadOnlyList<StickyNote> GetNotesOnScreen(ScreenDipRect screen)
    {
        return _notes.Where(n => IsNoteOnScreen(n, screen)).ToList();
    }

    private bool IsNoteOnScreen(StickyNote note, ScreenDipRect screen)
    {
        var bounds = GetNoteMapBounds(note);
        var centerX = bounds.Left + bounds.Width / 2.0;
        var centerY = bounds.Top + bounds.Height / 2.0;
        return centerX >= screen.Left && centerX <= screen.Right && centerY >= screen.Top && centerY <= screen.Bottom;
    }

    private void UpdateDraggedMarkerPreview(Point mapPoint)
    {
        if (_draggingNote is null || _draggingMarker is null || _mapScale <= 0)
        {
            return;
        }

        var deltaLeft = (mapPoint.X - _dragStartMapPoint.X) / _mapScale;
        var deltaTop = (mapPoint.Y - _dragStartMapPoint.Y) / _mapScale;
        var minDeltaLeft = _mapVirtualLeft - _dragGroupMinLeft;
        var maxDeltaLeft = _mapVirtualRight - _dragGroupMaxRight;
        var minDeltaTop = _mapVirtualTop - _dragGroupMinTop;
        var maxDeltaTop = _mapVirtualBottom - _dragGroupMaxBottom;

        deltaLeft = Math.Min(Math.Max(deltaLeft, minDeltaLeft), maxDeltaLeft);
        deltaTop = Math.Min(Math.Max(deltaTop, minDeltaTop), maxDeltaTop);

        _dragGroupDeltaLeft = deltaLeft;
        _dragGroupDeltaTop = deltaTop;
        _dragPreviewLeft = _dragStartNoteLeft + deltaLeft;
        _dragPreviewTop = _dragStartNoteTop + deltaTop;

        var dx = deltaLeft * _mapScale;
        var dy = deltaTop * _mapScale;
        foreach (var state in _draggedNotes)
        {
            state.Transform.X = dx;
            state.Transform.Y = dy;
        }
    }

    private void CommitDraggedMarkerVisual(Border marker, double left, double top)
    {
        marker.RenderTransform = null;
        Canvas.SetLeft(marker, _mapOffsetX + (left - _mapVirtualLeft) * _mapScale);
        Canvas.SetTop(marker, _mapOffsetY + (top - _mapVirtualTop) * _mapScale);
    }

    private void ClearMarkerDragState()
    {
        foreach (var state in _draggedNotes)
        {
            state.Marker.RenderTransform = null;
        }

        _draggedNotes.Clear();
        _draggingNote = null;
        _draggingMarker = null;
        _draggingMarkerTransform = null;
        _dragGroupDeltaLeft = 0;
        _dragGroupDeltaTop = 0;
        _isDraggingMarker = false;
        _endingMarkerDrag = false;
    }

    private void MapCanvas_PreviewMouseLeftButtonDown(object? sender, MouseButtonEventArgs e)
    {
        if (TryGetMarkerFromSource(e.OriginalSource as DependencyObject) is not null)
        {
            return;
        }

        HideMapNotePreview();

        var modifiers = Keyboard.Modifiers;
        var ctrlShift = (modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift);
        if (ctrlShift)
        {
            _isSelectionBoxActive = true;
            _selectionStartMapPoint = e.GetPosition(_mapCanvas);
            _selectionRectangle.Visibility = Visibility.Visible;
            UpdateSelectionRectangleVisual(_selectionStartMapPoint);
            _mapCanvas.CaptureMouse();
            e.Handled = true;
            return;
        }

        if (modifiers == ModifierKeys.None)
        {
            ClearSelection();
            e.Handled = true;
        }
    }

    private void MapCanvas_PreviewMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_isSelectionBoxActive)
        {
            return;
        }

        UpdateSelectionRectangleVisual(e.GetPosition(_mapCanvas));
        e.Handled = true;
    }

    private void MapCanvas_PreviewMouseLeftButtonUp(object? sender, MouseButtonEventArgs e)
    {
        if (!_isSelectionBoxActive)
        {
            return;
        }

        var end = e.GetPosition(_mapCanvas);
        CompleteSelectionRectangle(end, additive: true);
        _mapCanvas.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void UpdateSelectionRectangleVisual(Point currentPoint)
    {
        var x = Math.Min(_selectionStartMapPoint.X, currentPoint.X);
        var y = Math.Min(_selectionStartMapPoint.Y, currentPoint.Y);
        var width = Math.Abs(currentPoint.X - _selectionStartMapPoint.X);
        var height = Math.Abs(currentPoint.Y - _selectionStartMapPoint.Y);
        Canvas.SetLeft(_selectionRectangle, x);
        Canvas.SetTop(_selectionRectangle, y);
        _selectionRectangle.Width = width;
        _selectionRectangle.Height = height;
    }

    private void CompleteSelectionRectangle(Point endPoint, bool additive)
    {
        _isSelectionBoxActive = false;
        _selectionRectangle.Visibility = Visibility.Collapsed;
        var rect = new Rect(_selectionStartMapPoint, endPoint);
        if (rect.Width < 2 || rect.Height < 2)
        {
            return;
        }

        var selected = _mapMarkers
            .Where(pair => rect.IntersectsWith(new Rect(Canvas.GetLeft(pair.Value), Canvas.GetTop(pair.Value), pair.Value.ActualWidth > 0 ? pair.Value.ActualWidth : pair.Value.Width, pair.Value.ActualHeight > 0 ? pair.Value.ActualHeight : pair.Value.Height)))
            .Select(pair => pair.Key)
            .ToList();

        if (!additive)
        {
            _selectedNoteIds.Clear();
        }

        foreach (var id in selected)
        {
            _selectedNoteIds.Add(id);
        }

        _selectedNoteId = selected.Count > 0
            ? selected[^1]
            : _selectedNoteIds.Count > 0 ? _selectedNoteIds.First() : null;
        UpdateListSelectionFromPrimarySelection();
        UpdateMapMarkerHighlights();
    }

    private Border? TryGetMarkerFromSource(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Border border && border.Tag is Guid id && _mapMarkers.TryGetValue(id, out var known) && ReferenceEquals(border, known))
            {
                return border;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private void ClearSelection()
    {
        HideMapNotePreview();
        _selectedNoteIds.Clear();
        _selectedNoteId = null;
        UpdateListSelectionFromPrimarySelection();
        UpdateMapMarkerHighlights();
    }

    private void SetSingleSelection(Guid? noteId)
    {
        _selectedNoteIds.Clear();
        if (noteId is not null)
        {
            _selectedNoteIds.Add(noteId.Value);
        }
        _selectedNoteId = noteId;
        UpdateListSelectionFromPrimarySelection();
        UpdateMapMarkerHighlights();
    }

    private void SelectNotes(IEnumerable<Guid> noteIds)
    {
        _selectedNoteIds.Clear();
        foreach (var id in noteIds.Where(id => _notes.Any(n => n.Id == id)))
        {
            _selectedNoteIds.Add(id);
        }

        _selectedNoteId = _selectedNoteIds.Count > 0 ? _selectedNoteIds.First() : null;
        UpdateListSelectionFromPrimarySelection();
        UpdateMapMarkerHighlights();
    }

    private void ToggleSelection(Guid noteId)
    {
        if (_selectedNoteIds.Contains(noteId))
        {
            _selectedNoteIds.Remove(noteId);
            if (_selectedNoteId == noteId)
            {
                _selectedNoteId = _selectedNoteIds.Count > 0 ? _selectedNoteIds.First() : null;
            }
        }
        else
        {
            _selectedNoteIds.Add(noteId);
            _selectedNoteId = noteId;
        }

        UpdateListSelectionFromPrimarySelection();
        UpdateMapMarkerHighlights();
    }

    private void UpdateListSelectionFromPrimarySelection()
    {
        var item = _selectedNoteId is null ? null : _items.FirstOrDefault(x => x.Id == _selectedNoteId.Value);
        if (ReferenceEquals(_listBox.SelectedItem, item))
        {
            return;
        }

        _suppressListSelectionSync = true;
        try
        {
            _listBox.SelectedItem = item;
        }
        finally
        {
            _suppressListSelectionSync = false;
        }
    }

    private IReadOnlyList<StickyNote> GetSelectedNotes()
    {
        return _notes.Where(n => _selectedNoteIds.Contains(n.Id)).ToList();
    }

    private StickyNote? GetPrimarySelectedNote()
    {
        if (_selectedNoteId is not null)
        {
            return _notes.FirstOrDefault(n => n.Id == _selectedNoteId.Value);
        }

        return GetSelectedNotes().FirstOrDefault();
    }

    private enum AlignOperation
    {
        Top,
        Left,
        Right,
        Bottom,
        MatchWidth,
        MatchHeight,
        Distribute,
        Tile
    }

    private void AlignSelectedNotes(IReadOnlyList<StickyNote> notes, ScreenDipRect screen, AlignOperation operation)
    {
        if (notes.Count == 0)
        {
            return;
        }

        var primary = notes.FirstOrDefault(n => n.Id == _selectedNoteId) ?? notes[0];
        var updates = new List<(StickyNote Note, double Left, double Top, double Width, double Height)>();

        switch (operation)
        {
            case AlignOperation.Top:
            {
                var top = notes.Min(n => n.Top);
                updates.AddRange(notes.Select(n => (n, n.Left, top, n.Width, n.Height)));
                break;
            }
            case AlignOperation.Left:
            {
                var left = notes.Min(n => n.Left);
                updates.AddRange(notes.Select(n => (n, left, n.Top, n.Width, n.Height)));
                break;
            }
            case AlignOperation.Right:
            {
                var right = notes.Max(n => n.Left + n.Width);
                updates.AddRange(notes.Select(n => (n, right - n.Width, n.Top, n.Width, n.Height)));
                break;
            }
            case AlignOperation.Bottom:
            {
                var bottom = notes.Max(n => n.Top + n.Height);
                updates.AddRange(notes.Select(n => (n, n.Left, bottom - n.Height, n.Width, n.Height)));
                break;
            }
            case AlignOperation.MatchWidth:
            {
                updates.AddRange(notes.Select(n => (n, n.Left, n.Top, primary.Width, n.Height)));
                break;
            }
            case AlignOperation.MatchHeight:
            {
                updates.AddRange(notes.Select(n => (n, n.Left, n.Top, n.Width, primary.Height)));
                break;
            }
            case AlignOperation.Distribute:
            {
                var minLeft = notes.Min(n => n.Left);
                var maxRight = notes.Max(n => n.Left + n.Width);
                var minTop = notes.Min(n => n.Top);
                var maxBottom = notes.Max(n => n.Top + n.Height);
                var horizontalRange = maxRight - minLeft;
                var verticalRange = maxBottom - minTop;
                if (horizontalRange >= verticalRange)
                {
                    var ordered = notes.OrderBy(n => n.Left).ToList();
                    var firstCenter = ordered.First().Left + ordered.First().Width / 2.0;
                    var lastCenter = ordered.Last().Left + ordered.Last().Width / 2.0;
                    var step = ordered.Count <= 1 ? 0 : (lastCenter - firstCenter) / (ordered.Count - 1);
                    for (var i = 0; i < ordered.Count; i++)
                    {
                        var note = ordered[i];
                        var center = firstCenter + step * i;
                        updates.Add((note, center - note.Width / 2.0, note.Top, note.Width, note.Height));
                    }
                }
                else
                {
                    var ordered = notes.OrderBy(n => n.Top).ToList();
                    var firstCenter = ordered.First().Top + ordered.First().Height / 2.0;
                    var lastCenter = ordered.Last().Top + ordered.Last().Height / 2.0;
                    var step = ordered.Count <= 1 ? 0 : (lastCenter - firstCenter) / (ordered.Count - 1);
                    for (var i = 0; i < ordered.Count; i++)
                    {
                        var note = ordered[i];
                        var center = firstCenter + step * i;
                        updates.Add((note, note.Left, center - note.Height / 2.0, note.Width, note.Height));
                    }
                }
                break;
            }
            case AlignOperation.Tile:
            {
                var ordered = notes.OrderBy(n => n.Top).ThenBy(n => n.Left).ToList();
                var x = screen.SourceLeft + 8;
                var y = screen.SourceTop + 8;
                var rowHeight = 0.0;
                foreach (var note in ordered)
                {
                    if (x + note.Width > screen.SourceRight - 8 && x > screen.SourceLeft + 8)
                    {
                        x = screen.SourceLeft + 8;
                        y += rowHeight + 8;
                        rowHeight = 0;
                    }

                    updates.Add((note, x, y, note.Width, note.Height));
                    x += note.Width + 8;
                    rowHeight = Math.Max(rowHeight, note.Height);
                }
                break;
            }
        }

        ApplyNoteLayoutChanges(updates, screen);
    }

    private void ApplyNoteLayoutChanges(IEnumerable<(StickyNote Note, double Left, double Top, double Width, double Height)> updates, ScreenDipRect screen)
    {
        foreach (var update in updates)
        {
            var left = update.Left;
            var top = update.Top;
            var width = update.Width;
            var height = update.Height;
            ClampToScreen(screen, ref left, ref top, width, height);
            _updateNoteLayout(update.Note.Id, left, top, width, height, true);
        }

        _commitNoteLayoutChanges();
        RenderMap();
    }

    private static void ClampToScreen(ScreenDipRect screen, ref double left, ref double top, double width, double height)
    {
        var maxLeft = Math.Max(screen.SourceLeft, screen.SourceRight - width);
        var maxTop = Math.Max(screen.SourceTop, screen.SourceBottom - height);
        left = Math.Min(Math.Max(left, screen.SourceLeft), maxLeft);
        top = Math.Min(Math.Max(top, screen.SourceTop), maxTop);
    }

    private ScreenDipRect ToDipRect(WinFormsScreen screen)
    {
        var bounds = DisplayBoundsService.GetPhysicalBounds(screen);
        var noteBounds = DisplayBoundsService.GetNoteCoordinateBounds(screen);
        var topLeft = DevicePixelsToDips(bounds.Left, bounds.Top);
        var bottomRight = DevicePixelsToDips(bounds.Right, bounds.Bottom);
        return new ScreenDipRect(
            screen.DeviceName,
            topLeft.X,
            topLeft.Y,
            Math.Max(1, bottomRight.X - topLeft.X),
            Math.Max(1, bottomRight.Y - topLeft.Y),
            noteBounds.Left,
            noteBounds.Top,
            Math.Max(1, noteBounds.Width),
            Math.Max(1, noteBounds.Height));
    }

    private Rect GetNoteMapBounds(StickyNote note)
    {
        return GetNoteMapBounds(note, GetDisplayedNoteWidth(note), GetDisplayedNoteHeight(note));
    }

    private Rect GetNoteMapBounds(StickyNote note, double width, double height)
    {
        var screen = FindSourceScreen(note);
        if (screen is null)
        {
            return new Rect(note.Left, note.Top, width, height);
        }

        var scaleX = screen.Width / screen.SourceWidth;
        var scaleY = screen.Height / screen.SourceHeight;
        return new Rect(
            screen.Left + (note.Left - screen.SourceLeft) * scaleX,
            screen.Top + (note.Top - screen.SourceTop) * scaleY,
            Math.Max(1, width * scaleX),
            Math.Max(1, height * scaleY));
    }

    private ScreenDipRect? FindSourceScreen(StickyNote note)
    {
        var home = _screenDipRects.FirstOrDefault(s =>
            string.Equals(s.Name, note.HomeScreenDeviceName, StringComparison.OrdinalIgnoreCase));
        if (home is not null)
        {
            return home;
        }

        var centerX = note.Left + Math.Max(1, note.Width) / 2.0;
        var centerY = note.Top + Math.Max(1, note.Height) / 2.0;
        return _screenDipRects.FirstOrDefault(s =>
            centerX >= s.SourceLeft && centerX <= s.SourceRight &&
            centerY >= s.SourceTop && centerY <= s.SourceBottom);
    }

    private Point MapPositionToNotePosition(double mapLeft, double mapTop, double mapWidth, double mapHeight)
    {
        var centerX = mapLeft + mapWidth / 2.0;
        var centerY = mapTop + mapHeight / 2.0;
        var screen = _screenDipRects.FirstOrDefault(s =>
            centerX >= s.Left && centerX <= s.Right && centerY >= s.Top && centerY <= s.Bottom)
            ?? _screenDipRects.OrderBy(s => DistanceSquaredToRect(centerX, centerY, s)).FirstOrDefault();

        if (screen is null)
        {
            return new Point(mapLeft, mapTop);
        }

        return new Point(
            screen.SourceLeft + (mapLeft - screen.Left) * screen.SourceWidth / screen.Width,
            screen.SourceTop + (mapTop - screen.Top) * screen.SourceHeight / screen.Height);
    }

    private static double DistanceSquaredToRect(double x, double y, ScreenDipRect screen)
    {
        var dx = x < screen.Left ? screen.Left - x : x > screen.Right ? x - screen.Right : 0;
        var dy = y < screen.Top ? screen.Top - y : y > screen.Bottom ? y - screen.Bottom : 0;
        return dx * dx + dy * dy;
    }

    private Point DevicePixelsToDips(double x, double y)
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            return source.CompositionTarget.TransformFromDevice.Transform(new Point(x, y));
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        return new Point(x / Math.Max(0.01, dpi.DpiScaleX), y / Math.Max(0.01, dpi.DpiScaleY));
    }

    private Point DipsToDevicePixels(double x, double y)
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            return source.CompositionTarget.TransformToDevice.Transform(new Point(x, y));
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        return new Point(x * Math.Max(0.01, dpi.DpiScaleX), y * Math.Max(0.01, dpi.DpiScaleY));
    }

    private sealed class ScreenDipRect
    {
        public ScreenDipRect(
            string name,
            double left,
            double top,
            double width,
            double height,
            double sourceLeft,
            double sourceTop,
            double sourceWidth,
            double sourceHeight)
        {
            Name = name;
            Left = left;
            Top = top;
            Width = width;
            Height = height;
            SourceLeft = sourceLeft;
            SourceTop = sourceTop;
            SourceWidth = sourceWidth;
            SourceHeight = sourceHeight;
        }

        public string Name { get; }
        public double Left { get; }
        public double Top { get; }
        public double Width { get; }
        public double Height { get; }
        public double Right => Left + Width;
        public double Bottom => Top + Height;
        public double SourceLeft { get; }
        public double SourceTop { get; }
        public double SourceWidth { get; }
        public double SourceHeight { get; }
        public double SourceRight => SourceLeft + SourceWidth;
        public double SourceBottom => SourceTop + SourceHeight;
    }

    private sealed class DraggedNoteState
    {
        public DraggedNoteState(
            StickyNote note,
            Border marker,
            TranslateTransform transform,
            double startLeft,
            double startTop,
            double mapWidth,
            double mapHeight)
        {
            Note = note;
            Marker = marker;
            Transform = transform;
            StartLeft = startLeft;
            StartTop = startTop;
            MapWidth = mapWidth;
            MapHeight = mapHeight;
        }

        public StickyNote Note { get; }
        public Border Marker { get; }
        public TranslateTransform Transform { get; }
        public double StartLeft { get; }
        public double StartTop { get; }
        public double MapWidth { get; }
        public double MapHeight { get; }
    }

    private NotePaletteItem? GetPaletteItemFromSource(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ListBoxItem item)
            {
                return item.DataContext as NotePaletteItem;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private void SetHoveredNote(Guid? noteId, bool scrollListIntoView)
    {
        if (_hoveredNoteId == noteId)
        {
            return;
        }

        var previous = _hoveredNoteId;
        _hoveredNoteId = noteId;

        var previousItem = previous is null ? null : _items.FirstOrDefault(x => x.Id == previous.Value);
        if (previousItem is not null)
        {
            previousItem.IsHovered = false;
        }

        var currentItem = noteId is null ? null : _items.FirstOrDefault(x => x.Id == noteId.Value);
        if (currentItem is not null)
        {
            currentItem.IsHovered = true;
            if (scrollListIntoView)
            {
                _listBox.ScrollIntoView(currentItem);
            }
        }

        UpdateMapMarkerHighlights();
        _hoverNote(noteId);
    }

    private void SelectMapMarker(Guid? noteId)
    {
        SetSingleSelection(noteId);
    }

    private void UpdateMapMarkerHighlights()
    {
        foreach (var pair in _mapMarkers)
        {
            var highlighted = (_hoveredNoteId is not null && pair.Key == _hoveredNoteId.Value)
                || _selectedNoteIds.Contains(pair.Key);
            pair.Value.BorderBrush = highlighted ? OrangeAccent : Accent;
            pair.Value.BorderThickness = new Thickness(highlighted ? 3 : 2);

            var hasCapture = _noteCaptures.ContainsKey(pair.Key);
            pair.Value.Background = hasCapture
                ? Brushes.Transparent
                : highlighted
                    ? new SolidColorBrush(Color.FromArgb(150, 255, 156, 32))
                    : new SolidColorBrush(Color.FromArgb(110, 92, 132, 255));

            if (_mapMarkerOverlays.TryGetValue(pair.Key, out var overlay))
            {
                overlay.Background = highlighted
                    ? new SolidColorBrush(Color.FromArgb(38, 255, 156, 32))
                    : Brushes.Transparent;
            }
        }
    }

    private static string MakeTitle(StickyNote note)
    {
        var browserTitle = GetBrowserDisplayTitle(note);
        if (!string.IsNullOrWhiteSpace(browserTitle))
        {
            return browserTitle;
        }

        return string.IsNullOrWhiteSpace(note.TitleText)
            ? UiText.T("(タイトルなし)", "(No title)")
            : note.TitleText.Trim();
    }

    private static string GetBrowserDisplayTitle(StickyNote note)
    {
        // Native MvSticky browser cards keep the current page title in NoteBlock.Title.
        foreach (var block in note.Blocks.Where(x => x.Type == NoteBlockType.Url))
        {
            var title = NormalizeBrowserListTitle(block.Title, block.Source);
            if (!string.IsNullOrWhiteSpace(title))
            {
                return title;
            }
        }

        // A window-capture note can also represent a browser.  In that case LinkUrl is set
        // and the captured window title is stored in NoteBlock.Title.
        foreach (var block in note.Blocks.Where(x => x.Type == NoteBlockType.Image && !string.IsNullOrWhiteSpace(x.LinkUrl)))
        {
            var title = NormalizeBrowserListTitle(block.Title, block.LinkUrl);
            if (!string.IsNullOrWhiteSpace(title))
            {
                return title;
            }
        }

        return string.Empty;
    }

    private static string NormalizeBrowserListTitle(string? title, string? url)
    {
        var candidate = (title ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(candidate) &&
            !Uri.TryCreate(candidate, UriKind.Absolute, out _))
        {
            return candidate;
        }

        var address = (url ?? string.Empty).Trim();
        if (Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
            (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
             uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return string.IsNullOrWhiteSpace(uri.Host) ? address : uri.Host;
        }

        return candidate;
    }

    private sealed class NotePaletteItem : INotifyPropertyChanged
    {
        private bool _isHovered;

        public StickyNote Note { get; }
        public Guid Id => Note.Id;
        public int Index { get; }
        public string IndexText => Index.ToString(CultureInfo.InvariantCulture) + ".";
        public string Title { get; }
        public string Subtitle { get; }
        public Brush ItemBackground => _isHovered
            ? new SolidColorBrush(Color.FromRgb(58, 66, 92))
            : PanelBackground;
        public Brush ItemBorderBrush => _isHovered ? OrangeAccent : PanelBorder;
        public Thickness ItemBorderThickness => new(_isHovered ? 2 : 1);
        public bool IsHovered
        {
            get => _isHovered;
            set
            {
                if (_isHovered == value)
                {
                    return;
                }

                _isHovered = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsHovered)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ItemBackground)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ItemBorderBrush)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ItemBorderThickness)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public NotePaletteItem(StickyNote note, int index)
        {
            Note = note;
            Index = index;
            Title = MakeTitle(note);
            var text = (note.Text ?? string.Empty).Replace("\r\n", " ").Replace("\n", " ").Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                text = note.Blocks.Count > 0 ? UiText.AttachmentCount(note.Blocks.Count) : UiText.UpdatedShort(note.UpdatedAt);
            }
            Subtitle = text.Length > 60 ? text[..60] + "..." : text;
        }
    }
}
