using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MvSticky.Models;
using WinFormsControl = System.Windows.Forms.Control;
using WinFormsScreen = System.Windows.Forms.Screen;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class NotePaletteWindow : Window
{
    private readonly IReadOnlyList<StickyNote> _notes;
    private readonly Dictionary<Guid, BitmapSource> _noteCaptures;
    private readonly Action<Guid?> _hoverNote;
    private readonly Action<Guid> _activateNote;
    private readonly Action<Guid> _flashNote;
    private readonly Action<Guid> _deleteNote;
    private readonly Action<Guid, double, double, bool> _moveNote;
    private readonly Canvas _mapCanvas;
    private readonly ListBox _listBox;
    private readonly Dictionary<Guid, Border> _mapMarkers = new();
    private readonly Dictionary<Guid, Border> _mapMarkerOverlays = new();
    private readonly List<NotePaletteItem> _items;
    private Guid? _selectedNoteId;
    private Guid? _hoveredNoteId;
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
        Action<Guid, double, double, bool> moveNote)
    {
        _notes = notes;
        _noteCaptures = noteCaptures is null
            ? new Dictionary<Guid, BitmapSource>()
            : new Dictionary<Guid, BitmapSource>(noteCaptures);
        _hoverNote = hoverNote;
        _activateNote = activateNote;
        _flashNote = flashNote;
        _deleteNote = deleteNote;
        _moveNote = moveNote;
        _items = _notes
            .OrderByDescending(n => n.UpdatedAt)
            .Select((n, i) => new NotePaletteItem(n, i + 1))
            .ToList();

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

        var root = new Grid { Margin = new Thickness(12), Background = WindowBackground };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68, GridUnitType.Star), MinWidth = 220 });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32, GridUnitType.Star), MinWidth = 180 });

        var title = new TextBlock
        {
            Text = "MvSticky 付箋マップ",
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Foreground = MainForeground,
            Margin = new Thickness(0, 0, 0, 8)
        };
        Grid.SetColumnSpan(title, 3);
        root.Children.Add(title);

        _mapCanvas = new Canvas
        {
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            ClipToBounds = true
        };
        var mapBorder = new Border
        {
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            Child = _mapCanvas
        };
        Grid.SetRow(mapBorder, 1);
        Grid.SetColumn(mapBorder, 0);
        root.Children.Add(mapBorder);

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
            if (_listBox.SelectedItem is NotePaletteItem item)
            {
                // 選択はマップとの同期だけに使い、別プレビューは開かない。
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
        };
        _listBox.MouseLeave += (_, _) => SetHoveredNote(null, scrollListIntoView: false);
        _listBox.PreviewMouseLeftButtonUp += (_, e) =>
        {
            var item = GetPaletteItemFromSource(e.OriginalSource as DependencyObject);
            if (item is not null)
            {
                SelectMapMarker(item.Id);
            }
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

        Loaded += (_, _) => RenderMap();
        SizeChanged += (_, _) => RenderMap();
        Closed += (_, _) =>
        {
            SetHoveredNote(null, scrollListIntoView: false);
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

    private void ShowPaletteItemContextMenu(NotePaletteItem item)
    {
        var menu = new ContextMenu
        {
            Background = WindowBackground,
            Foreground = MainForeground,
            BorderBrush = PanelBorder,
            FontSize = 13,
            Padding = new Thickness(3)
        };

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
                mi.Background = WindowBackground;
                mi.Foreground = MainForeground;
                mi.Padding = new Thickness(12, 6, 12, 6);
            }
        }

        menu.PlacementTarget = _listBox;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private void RenderMap()
    {
        if (!IsLoaded)
        {
            return;
        }

        // マップ上の付箋枠D&D中に再描画でChildrenを作り直すと、
        // MouseCapture喪失・二重確定・重い再描画の原因になるため、
        // ドラッグ中のRenderMapはスキップする。
        if (_draggingNote is not null)
        {
            return;
        }

        _mapCanvas.Children.Clear();
        _mapMarkers.Clear();
        _mapMarkerOverlays.Clear();

        var screens = WinFormsScreen.AllScreens
            .Select(ToDipRect)
            .ToList();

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
        var oy = (h - totalH * scale) / 2;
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
                Background = new SolidColorBrush(Color.FromRgb(35, 36, 40))
            };
            Canvas.SetLeft(rect, ox + (screen.Left - left) * scale);
            Canvas.SetTop(rect, oy + (screen.Top - top) * scale);
            _mapCanvas.Children.Add(rect);

            var label = new TextBlock
            {
                Text = screen.Name,
                Foreground = SubForeground,
                FontSize = 10
            };
            Canvas.SetLeft(label, ox + (screen.Left - left) * scale + 4);
            Canvas.SetTop(label, oy + (screen.Top - top) * scale + 4);
            _mapCanvas.Children.Add(label);
        }

        foreach (var note in _notes)
        {
            var nw = Math.Max(10, note.Width * scale);
            var nh = Math.Max(8, note.Height * scale);
            var highlighted = _hoveredNoteId == note.Id || _selectedNoteId == note.Id;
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

                // 隣接マーカーへ直接移る場合、後続のMouseEnterを先に処理させて不要な解除ちらつきを避ける。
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
                SelectMapMarker(note.Id);
                _draggingNote = note;
                _draggingMarker = marker;
                _dragStartMapPoint = e.GetPosition(_mapCanvas);
                _dragLastMapPoint = _dragStartMapPoint;
                _dragStartNoteLeft = note.Left;
                _dragStartNoteTop = note.Top;
                _dragPreviewLeft = note.Left;
                _dragPreviewTop = note.Top;
                _isDraggingMarker = false;
                _endingMarkerDrag = false;
                _draggingMarkerTransform = new TranslateTransform();
                marker.RenderTransform = _draggingMarkerTransform;
                marker.CaptureMouse();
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
                if (_draggingNote is not null && ReferenceEquals(_draggingMarker, marker))
                {
                    _endingMarkerDrag = true;
                    _dragLastMapPoint = e.GetPosition(_mapCanvas);
                    var wasDragging = _isDraggingMarker;
                    var clickedNoteId = note.Id;

                    if (wasDragging)
                    {
                        UpdateDraggedMarkerPreview(_dragLastMapPoint);
                    }

                    var finalLeft = _dragPreviewLeft;
                    var finalTop = _dragPreviewTop;

                    if (marker.IsMouseCaptured)
                    {
                        marker.ReleaseMouseCapture();
                    }

                    if (wasDragging)
                    {
                        CommitDraggedMarkerVisual(marker, finalLeft, finalTop);
                        ClearMarkerDragState();

                        // 実付箋ウィンドウの移動と保存は、MouseCapture解放後に遅延実行する。
                        // ここで同期的に実付箋を動かすと、WebView2/MediaElementを含む付箋の再レイアウトと
                        // マップ側の入力処理が重なり、2回目以降のD&Dで重くなることがある。
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            try
                            {
                                _moveNote(clickedNoteId, finalLeft, finalTop, true);
                                note.Left = finalLeft;
                                note.Top = finalTop;
                            }
                            catch
                            {
                                // マップ操作でアプリ全体が落ちないよう、移動確定時の例外は握りつぶす。
                                // 次回RenderMap時に保存済み位置へ戻る。
                            }
                        }));
                    }
                    else if (e.ClickCount >= 2)
                    {
                        ClearMarkerDragState();
                        _activateNote(clickedNoteId);
                        Close();
                    }
                    else
                    {
                        // シングルクリックは選択だけ。別プレビューは開かない。
                        ClearMarkerDragState();
                    }

                    SetHoveredNote(marker.IsMouseOver ? clickedNoteId : null, scrollListIntoView: marker.IsMouseOver);
                    e.Handled = true;
                    return;
                }

                e.Handled = true;
            };
            marker.MouseRightButtonUp += (_, e) =>
            {
                SelectMapMarker(note.Id);
                ShowPaletteItemContextMenu(_items.FirstOrDefault(x => x.Id == note.Id) ?? new NotePaletteItem(note, 0));
                e.Handled = true;
            };
            marker.LostMouseCapture += (_, _) =>
            {
                if (!ReferenceEquals(_draggingMarker, marker))
                {
                    return;
                }

                // MouseLeftButtonUp側で既に確定済みの場合、LostMouseCaptureで二重保存しない。
                // ここで再度実付箋移動/Saveを走らせると、2回目以降のD&Dで再描画やWebView2停止処理が重くなる原因になる。
                if (_endingMarkerDrag)
                {
                    return;
                }

                // Escや外部要因でCaptureを失った場合は、安全側に倒してマップ上の仮移動だけ戻す。
                if (_draggingMarker is not null)
                {
                    _draggingMarker.RenderTransform = null;
                }

                ClearMarkerDragState();
                SetHoveredNote(marker.IsMouseOver ? note.Id : null, scrollListIntoView: marker.IsMouseOver);
            };

            // StickyNote.Left/Top/Width/Height はWPFのDIP座標。
            // モニター矩形もDIP化してあるので、150%などのDPI環境でも同じ座標系で描ける。
            Canvas.SetLeft(marker, ox + (note.Left - left) * scale);
            Canvas.SetTop(marker, oy + (note.Top - top) * scale);
            _mapMarkers[note.Id] = marker;
            _mapMarkerOverlays[note.Id] = overlay;
            _mapCanvas.Children.Add(marker);
        }
    }

    private void UpdateDraggedMarkerPreview(Point mapPoint)
    {
        if (_draggingNote is null || _draggingMarker is null || _mapScale <= 0)
        {
            return;
        }

        var newLeft = _dragStartNoteLeft + (mapPoint.X - _dragStartMapPoint.X) / _mapScale;
        var newTop = _dragStartNoteTop + (mapPoint.Y - _dragStartMapPoint.Y) / _mapScale;

        var maxLeft = Math.Max(_mapVirtualLeft, _mapVirtualRight - _draggingNote.Width);
        var maxTop = Math.Max(_mapVirtualTop, _mapVirtualBottom - _draggingNote.Height);
        newLeft = Math.Min(Math.Max(newLeft, _mapVirtualLeft), maxLeft);
        newTop = Math.Min(Math.Max(newTop, _mapVirtualTop), maxTop);

        _dragPreviewLeft = newLeft;
        _dragPreviewTop = newTop;

        // ドラッグ中はCanvas.Left/Topを書き換えず、軽いRenderTransformだけで仮移動する。
        // Canvas上の再レイアウトを連発しないため、付箋数が多い環境でも重くなりにくい。
        var dx = (newLeft - _dragStartNoteLeft) * _mapScale;
        var dy = (newTop - _dragStartNoteTop) * _mapScale;
        if (_draggingMarkerTransform is not null)
        {
            _draggingMarkerTransform.X = dx;
            _draggingMarkerTransform.Y = dy;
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
        if (_draggingMarker is not null)
        {
            _draggingMarker.RenderTransform = null;
        }

        _draggingNote = null;
        _draggingMarker = null;
        _draggingMarkerTransform = null;
        _isDraggingMarker = false;
        _endingMarkerDrag = false;
    }

    private ScreenDipRect ToDipRect(WinFormsScreen screen)
    {
        var topLeft = DevicePixelsToDips(screen.Bounds.Left, screen.Bounds.Top);
        var bottomRight = DevicePixelsToDips(screen.Bounds.Right, screen.Bounds.Bottom);
        return new ScreenDipRect(
            screen.DeviceName,
            topLeft.X,
            topLeft.Y,
            Math.Max(1, bottomRight.X - topLeft.X),
            Math.Max(1, bottomRight.Y - topLeft.Y));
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

    private sealed class ScreenDipRect
    {
        public ScreenDipRect(string name, double left, double top, double width, double height)
        {
            Name = name;
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }

        public string Name { get; }
        public double Left { get; }
        public double Top { get; }
        public double Width { get; }
        public double Height { get; }
        public double Right => Left + Width;
        public double Bottom => Top + Height;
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
        _selectedNoteId = noteId;
        UpdateMapMarkerHighlights();
    }

    private void UpdateMapMarkerHighlights()
    {
        foreach (var pair in _mapMarkers)
        {
            var highlighted = (_hoveredNoteId is not null && pair.Key == _hoveredNoteId.Value)
                || (_selectedNoteId is not null && pair.Key == _selectedNoteId.Value);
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
        return string.IsNullOrWhiteSpace(note.TitleText) ? UiText.T("(タイトルなし)", "(No title)") : note.TitleText.Trim();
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
