using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
    private readonly Canvas _mapCanvas;
    private readonly ListBox _listBox;
    private readonly Dictionary<Guid, Border> _mapMarkers = new();
    private Guid? _selectedNoteId;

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
        Action<Guid> deleteNote)
    {
        _notes = notes;
        _hoverNote = hoverNote;
        _activateNote = activateNote;
        _flashNote = flashNote;
        _showPreview = showPreview;
        _deleteNote = deleteNote;

        Title = "MvSticky 付箋パレット";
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
        _listBox.ItemsSource = _notes.OrderByDescending(n => n.UpdatedAt).Select(n => new NotePaletteItem(n)).ToList();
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
        _listBox.PreviewMouseMove += (_, e) =>
        {
            var item = GetPaletteItemFromSource(e.OriginalSource as DependencyObject);
            if (item is not null)
            {
                SelectMapMarker(item.Id);
            }
        };
        _listBox.PreviewMouseLeftButtonUp += (_, e) =>
        {
            var item = GetPaletteItemFromSource(e.OriginalSource as DependencyObject);
            if (item is not null)
            {
                SelectMapMarker(item.Id);
                _flashNote(item.Id);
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
        _listBox.MouseLeave += (_, _) => _hoverNote(null);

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

        var stack = new FrameworkElementFactory(typeof(StackPanel));
        stack.SetValue(StackPanel.OrientationProperty, Orientation.Vertical);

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
        border.AppendChild(stack);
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
            marker.MouseEnter += (_, _) => _hoverNote(note.Id);
            marker.MouseLeave += (_, _) => _hoverNote(null);
            marker.MouseLeftButtonDown += (_, e) =>
            {
                SelectMapMarker(note.Id);
                _showPreview(note);
                e.Handled = true;
            };
            marker.MouseLeftButtonUp += (_, e) =>
            {
                if (e.ClickCount >= 2)
                {
                    _activateNote(note.Id);
                    Close();
                }
                e.Handled = true;
            };
            marker.MouseRightButtonUp += (_, e) =>
            {
                SelectMapMarker(note.Id);
                ShowPaletteItemContextMenu(new NotePaletteItem(note));
                e.Handled = true;
            };

            // StickyNote.Left/Top/Width/Height はWPFのDIP座標。
            // モニター矩形もDIP化してあるので、150%などのDPI環境でも同じ座標系で描ける。
            Canvas.SetLeft(marker, ox + (note.Left - left) * scale);
            Canvas.SetTop(marker, oy + (note.Top - top) * scale);
            _mapMarkers[note.Id] = marker;
            _mapCanvas.Children.Add(marker);
        }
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
        public string Title { get; }
        public string Subtitle { get; }

        public NotePaletteItem(StickyNote note)
        {
            Note = note;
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
