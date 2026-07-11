using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using MvSticky.Models;
using WinFormsControl = System.Windows.Forms.Control;
using WinFormsScreen = System.Windows.Forms.Screen;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class NotePaletteWindow : Window
{
    private readonly IReadOnlyList<StickyNote> _notes;
    private readonly Action<Guid?> _hoverNote;
    private readonly Action<Guid> _activateNote;
    private readonly Action<Guid> _flashNote;
    private readonly Action<StickyNote> _showPreview;
    private readonly Action<Guid> _deleteNote;
    private readonly Action<Guid, double, double, bool> _moveNote;
    private readonly Canvas _mapCanvas;
    private readonly ListBox _listBox;
    private readonly Dictionary<Guid, Border> _mapMarkers = new();
    private readonly List<NotePaletteItem> _items;
    private Guid? _selectedNoteId;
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
        Action<Guid?> hoverNote,
        Action<Guid> activateNote,
        Action<Guid> flashNote,
        Action<StickyNote> showPreview,
        Action<Guid> deleteNote,
        Action<Guid, double, double, bool> moveNote)
    {
        _notes = notes;
        _hoverNote = hoverNote;
        _activateNote = activateNote;
        _flashNote = flashNote;
        _showPreview = showPreview;
        _deleteNote = deleteNote;
        _moveNote = moveNote;
        _items = _notes
            .OrderByDescending(n => n.UpdatedAt)
            .Select((n, i) => new NotePaletteItem(n, i + 1))
            .ToList();

        Title = GetWindowTitle();
        Width = 620;
        Height = 430;
        MinWidth = 460;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        Topmost = true;
        Background = WindowBackground;
        Foreground = MainForeground;

        var root = new Grid { Margin = new Thickness(12), Background = WindowBackground };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });

        var title = new TextBlock
        {
            Text = "MvSticky 付箋マップ",
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Foreground = MainForeground,
            Margin = new Thickness(0, 0, 0, 8)
        };
        Grid.SetColumnSpan(title, 2);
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
                SelectMapMarker(item.Id);
                _showPreview(item.Note);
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
        // v0.2.96: リスト上のマウス移動では実付箋側の強調を行わない。
        // クリック時だけ実付箋側をオレンジ枠にすることで、マウス移動中の重い再描画を避ける。
        _listBox.PreviewMouseLeftButtonUp += (_, e) =>
        {
            var item = GetPaletteItemFromSource(e.OriginalSource as DependencyObject);
            if (item is not null)
            {
                SelectMapMarker(item.Id);
                _hoverNote(item.Id);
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
        Grid.SetRow(_listBox, 1);
        Grid.SetColumn(_listBox, 1);
        _listBox.Margin = new Thickness(8, 0, 0, 0);
        root.Children.Add(_listBox);

        Content = root;
        UiText.ApplyToWindow(this);

        Loaded += (_, _) => RenderMap();
        SizeChanged += (_, _) => RenderMap();
        Closed += (_, _) => _hoverNote(null);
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
        border.SetValue(Border.BackgroundProperty, PanelBackground);
        border.SetValue(Border.BorderBrushProperty, PanelBorder);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));

        var row = new FrameworkElementFactory(typeof(StackPanel));
        row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

        var index = new FrameworkElementFactory(typeof(TextBlock));
        index.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(NotePaletteItem.IndexText)));
        index.SetValue(FrameworkElement.WidthProperty, 34.0);
        index.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
        index.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
        index.SetValue(TextBlock.ForegroundProperty, OrangeAccent);
        index.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        index.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Right);

        var stack = new FrameworkElementFactory(typeof(StackPanel));
        stack.SetValue(StackPanel.OrientationProperty, Orientation.Vertical);
        stack.SetValue(FrameworkElement.WidthProperty, 155.0);

        var title = new FrameworkElementFactory(typeof(TextBlock));
        title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(NotePaletteItem.Title)));
        title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        title.SetValue(TextBlock.ForegroundProperty, MainForeground);
        title.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

        var sub = new FrameworkElementFactory(typeof(TextBlock));
        sub.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(NotePaletteItem.Subtitle)));
        sub.SetValue(TextBlock.FontSizeProperty, 11.0);
        sub.SetValue(TextBlock.ForegroundProperty, SubForeground);
        sub.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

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
            var marker = new Border
            {
                Width = nw,
                Height = nh,
                BorderBrush = _selectedNoteId == note.Id ? OrangeAccent : Accent,
                BorderThickness = new Thickness(_selectedNoteId == note.Id ? 3 : 2),
                Background = new SolidColorBrush(Color.FromArgb(110, 92, 132, 255)),
                ToolTip = MakeTitle(note),
                Tag = note.Id
            };
            // v0.2.96: マップ上のマウス移動/ホバーでは実付箋側を強調しない。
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
                    var clickedNote = note;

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
                                clickedNote.Left = finalLeft;
                                clickedNote.Top = finalTop;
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
                        ClearMarkerDragState();
                        _hoverNote(clickedNoteId);
                        _showPreview(clickedNote);
                    }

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
            };

            // StickyNote.Left/Top/Width/Height はWPFのDIP座標。
            // モニター矩形もDIP化してあるので、150%などのDPI環境でも同じ座標系で描ける。
            Canvas.SetLeft(marker, ox + (note.Left - left) * scale);
            Canvas.SetTop(marker, oy + (note.Top - top) * scale);
            _mapMarkers[note.Id] = marker;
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

    private void SelectMapMarker(Guid? noteId)
    {
        _selectedNoteId = noteId;

        foreach (var pair in _mapMarkers)
        {
            var selected = noteId is not null && pair.Key == noteId.Value;
            pair.Value.BorderBrush = selected ? OrangeAccent : Accent;
            pair.Value.BorderThickness = new Thickness(selected ? 3 : 2);
            pair.Value.Background = selected
                ? new SolidColorBrush(Color.FromArgb(150, 255, 156, 32))
                : new SolidColorBrush(Color.FromArgb(110, 92, 132, 255));
        }
    }

    private static string MakeTitle(StickyNote note)
    {
        return string.IsNullOrWhiteSpace(note.TitleText) ? UiText.T("(タイトルなし)", "(No title)") : note.TitleText.Trim();
    }

    private sealed class NotePaletteItem
    {
        public StickyNote Note { get; }
        public Guid Id => Note.Id;
        public int Index { get; }
        public string IndexText => Index.ToString(CultureInfo.InvariantCulture) + ".";
        public string Title { get; }
        public string Subtitle { get; }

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
