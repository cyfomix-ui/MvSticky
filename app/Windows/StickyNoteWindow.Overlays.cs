using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using MvSticky.Models;
using MvSticky.Services;
using Microsoft.Win32;
using IOPath = System.IO.Path;
using WpfPath = System.Windows.Shapes.Path;
using WpfMessageBox = System.Windows.MessageBox;
using WpfMessageBoxButton = System.Windows.MessageBoxButton;
using WpfMessageBoxImage = System.Windows.MessageBoxImage;

namespace MvSticky.Windows;

public sealed partial class StickyNoteWindow
{
    private enum NoteLayerMode
    {
        Text,
        Display,
        Shape,
        Image
    }

    private static readonly double[] ShapeStrokeWidths = { 1, 2, 3, 5, 8, 12 };
    private static readonly (string Label, string Kind, string Glyph)[] ShapeTools =
    {
        ("自由曲線", "Freehand", "✎"),
        ("直線", "Line", "╱"),
        ("長方形", "Rectangle", "□"),
        ("角丸長方形", "RoundedRectangle", "▢"),
        ("真円", "Circle", "○"),
        ("楕円", "Ellipse", "⬭"),
        ("上矢印", "ArrowUp", "↑"),
        ("下矢印", "ArrowDown", "↓"),
        ("左矢印", "ArrowLeft", "←"),
        ("右矢印", "ArrowRight", "→"),
        ("吹き出し", "Callout", "💬")
    };

    private readonly Canvas _shapeOverlayCanvas = new() { Background = Brushes.Transparent, ClipToBounds = true };
    private readonly Canvas _imageOverlayCanvas = new() { Background = Brushes.Transparent, ClipToBounds = true };
    private readonly Border _layerModePanel = new()
    {
        Background = new SolidColorBrush(Color.FromArgb(215, 35, 35, 35)),
        BorderBrush = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(2),
        Margin = new Thickness(2),
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Top,
        Visibility = Visibility.Collapsed
    };
    private readonly StackPanel _shapeToolPanel = new() { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
    private readonly Dictionary<NoteLayerMode, Button> _layerModeButtons = new();
    private readonly Dictionary<string, Button> _shapeToolButtons = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, FrameworkElement> _overlayElements = new();
    private Button? _shapeChooserButton;
    private Button? _shapeTextButton;
    private Button? _shapeColorButton;
    private Button? _shapeSizeButton;
    private NoteLayerMode _layerMode = NoteLayerMode.Text;
    private string? _pendingShapeKind;
    private string _pendingShapeColor = "#FFFF6A00";
    private double _pendingShapeThickness = 3;
    private static string _lastShapeTextFontFamily = "Yu Gothic UI";
    private static double _lastShapeTextFontSize = 18;
    private string _pendingShapeTextFontFamily = _lastShapeTextFontFamily;
    private double _pendingShapeTextFontSize = _lastShapeTextFontSize;
    private Guid? _selectedOverlayId;
    private Point _shapeDrawStart;
    private NoteOverlayItem? _drawingShape;
    private Polyline? _drawingFreehandVisual;
    private readonly List<Point> _drawingFreehandPoints = new();
    private FrameworkElement? _dragOverlayElement;
    private NoteOverlayItem? _dragOverlayItem;
    private Point _dragOverlayStart;
    private double _dragOverlayItemStartX;
    private double _dragOverlayItemStartY;
    private readonly Stack<List<NoteOverlayItem>> _overlayUndoStack = new();
    private readonly Stack<List<NoteOverlayItem>> _overlayRedoStack = new();
    private bool _suspendOverlayFocusLoss;

    private void InitializeOverlayLayers(Grid textHost)
    {
        // Fixed visual stack: image at the back, shapes in the middle, text at the front.
        // The text controls are transparent, so the lower layers remain visible.
        Panel.SetZIndex(_imageOverlayCanvas, 10);
        Panel.SetZIndex(_shapeOverlayCanvas, 20);
        Panel.SetZIndex(_viewer, 30);
        Panel.SetZIndex(_editor, 30);
        textHost.Children.Add(_imageOverlayCanvas);
        textHost.Children.Add(_shapeOverlayCanvas);

        var root = new StackPanel { Orientation = Orientation.Vertical };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(CreateLayerModeButton("文✏️", "文章編集", NoteLayerMode.Text));
        buttons.Children.Add(CreateLayerModeButton("図📝", "図形編集", NoteLayerMode.Shape));
        buttons.Children.Add(CreateLayerModeButton("絵🎨", "イメージ編集", NoteLayerMode.Image));
        root.Children.Add(buttons);

        BuildShapeToolPanel();
        root.Children.Add(_shapeToolPanel);
        _layerModePanel.Child = root;
        Panel.SetZIndex(_layerModePanel, 50);
        textHost.Children.Add(_layerModePanel);

        _shapeOverlayCanvas.MouseLeftButtonDown += OnShapeCanvasMouseLeftButtonDown;
        _shapeOverlayCanvas.MouseMove += OnShapeCanvasMouseMove;
        _shapeOverlayCanvas.MouseLeftButtonUp += OnShapeCanvasMouseLeftButtonUp;

        RenderOverlayItems();
        SetLayerMode(_note.OverlayItems.Count > 0 ? NoteLayerMode.Display : NoteLayerMode.Text);
    }

    private Button CreateLayerModeButton(string text, string tooltip, NoteLayerMode mode)
    {
        var button = new Button
        {
            Content = text,
            ToolTip = UiText.T(tooltip, tooltip),
            FontSize = 11,
            Padding = new Thickness(4, 2, 4, 2),
            Margin = new Thickness(1),
            MinWidth = 42,
            MinHeight = 24,
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        _layerModeButtons[mode] = button;
        button.Click += (_, _) =>
        {
            // An active button means that layer is being edited. Clicking the same
            // button again clears all selections and returns to the clean display mode.
            SetLayerMode(_layerMode == mode ? NoteLayerMode.Display : mode);
        };
        return button;
    }

    private void BuildShapeToolPanel()
    {
        _shapeToolPanel.Margin = new Thickness(1, 2, 1, 0);
        _shapeToolPanel.HorizontalAlignment = HorizontalAlignment.Right;

        _shapeChooserButton = CreateShapeToolButton("◇", "図形");
        _shapeChooserButton.Click += (_, _) => ShowShapeChooser(_shapeChooserButton);
        _shapeToolPanel.Children.Add(_shapeChooserButton);

        _shapeTextButton = CreateShapeToolButton("T", "文字");
        _shapeTextButton.Click += (_, _) => EditSelectedOverlayShapeText();
        _shapeToolPanel.Children.Add(_shapeTextButton);

        _shapeColorButton = CreateShapeToolButton("●", "色");
        _shapeColorButton.Name = "ShapeStrokeColorButton";
        _shapeColorButton.Click += (_, _) => ShowShapeColorMenu(_shapeColorButton);
        _shapeToolPanel.Children.Add(_shapeColorButton);

        _shapeSizeButton = CreateShapeToolButton("↕", "サイズ");
        _shapeSizeButton.Click += (_, _) => ShowShapeWidthSlider(_shapeSizeButton);
        _shapeToolPanel.Children.Add(_shapeSizeButton);
    }

    private void ShowShapeChooser(Button anchor)
    {
        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true
        };

        var grid = new UniformGrid
        {
            Columns = 2,
            Margin = new Thickness(0)
        };
        _shapeToolButtons.Clear();
        foreach (var tool in ShapeTools)
        {
            var local = tool;
            var button = CreateShapeToolButton(local.Glyph, local.Label);
            button.Margin = new Thickness(0);
            button.Background = string.Equals(_pendingShapeKind, local.Kind, StringComparison.Ordinal)
                ? ToolButtonSelectedBrush
                : LayerButtonNormalBrush;
            _shapeToolButtons[local.Kind] = button;
            button.Click += (_, _) =>
            {
                ToggleShapeTool(local.Kind);
                popup.IsOpen = false;
            };
            grid.Children.Add(button);
        }

        popup.Child = new Border
        {
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            BorderThickness = new Thickness(1),
            BorderBrush = DarkMenuBorder,
            Background = DarkMenuBackground,
            Child = grid
        };
        popup.IsOpen = true;
    }

    private void EditSelectedOverlayShapeText()
    {
        if (_selectedOverlayId is Guid id)
        {
            var selected = _note.OverlayItems.FirstOrDefault(x => x.Id == id && x.Kind != "Image");
            if (selected is not null)
            {
                EditOverlayShapeText(selected);
                return;
            }
        }

        // No selected shape: the T button creates a stand-alone text overlay.
        var result = ShowShapeTextEditorDialog(string.Empty, _lastShapeTextFontFamily, _lastShapeTextFontSize);
        if (result is null || string.IsNullOrWhiteSpace(result.Value.Text)) return;

        PushOverlayUndoState();
        var item = new NoteOverlayItem
        {
            Kind = "Text",
            X = 32,
            Y = 48,
            Width = 200,
            Height = 72,
            StrokeColor = _pendingShapeColor,
            StrokeThickness = _pendingShapeThickness,
            Text = result.Value.Text,
            TextFontFamily = result.Value.FontFamily,
            TextFontSize = result.Value.FontSize,
            ContentDisplayMode = "TextOnly"
        };
        _lastShapeTextFontFamily = result.Value.FontFamily;
        _lastShapeTextFontSize = result.Value.FontSize;
        _pendingShapeTextFontFamily = result.Value.FontFamily;
        _pendingShapeTextFontSize = result.Value.FontSize;
        _note.OverlayItems.Add(item);
        _selectedOverlayId = item.Id;
        RenderOverlayItems();
        MarkChanged();
        if (_layerMode != NoteLayerMode.Shape) SetLayerMode(NoteLayerMode.Shape);
    }

    private Button CreateShapeToolButton(string glyph, string tooltip) => new()
    {
        Content = glyph,
        ToolTip = UiText.T(tooltip, tooltip),
        FontSize = 14,
        Width = 28,
        Height = 26,
        Padding = new Thickness(1),
        Margin = new Thickness(1),
        Foreground = Brushes.White,
        BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)),
        BorderThickness = new Thickness(1)
    };

    private static Brush LayerButtonNormalBrush => new SolidColorBrush(Color.FromArgb(225, 62, 62, 62));
    private static Brush LayerButtonSelectedBrush => new SolidColorBrush(Color.FromRgb(16, 132, 191));
    private static Brush ToolButtonSelectedBrush => new SolidColorBrush(Color.FromRgb(230, 126, 34));

    private void UpdateLayerToolbarVisuals()
    {
        foreach (var pair in _layerModeButtons)
        {
            // Display mode deliberately has no selected layer button.
            var selected = pair.Key == _layerMode;
            pair.Value.Background = selected ? LayerButtonSelectedBrush : LayerButtonNormalBrush;
        }

        _shapeToolPanel.Visibility = _layerMode == NoteLayerMode.Shape ? Visibility.Visible : Visibility.Collapsed;
        foreach (var pair in _shapeToolButtons)
            pair.Value.Background = string.Equals(pair.Key, _pendingShapeKind, StringComparison.Ordinal) ? ToolButtonSelectedBrush : LayerButtonNormalBrush;

        foreach (var child in _shapeToolPanel.Children.OfType<Button>())
            child.Background = LayerButtonNormalBrush;

        if (_shapeChooserButton is not null)
        {
            var selectedTool = ShapeTools.FirstOrDefault(x => string.Equals(x.Kind, _pendingShapeKind, StringComparison.Ordinal));
            _shapeChooserButton.Content = string.IsNullOrWhiteSpace(selectedTool.Kind) ? "◇" : selectedTool.Glyph;
            _shapeChooserButton.Background = string.IsNullOrWhiteSpace(_pendingShapeKind) ? LayerButtonNormalBrush : ToolButtonSelectedBrush;
        }
        if (_shapeColorButton is not null) _shapeColorButton.Foreground = MakeBrush(_pendingShapeColor, 255);
    }

    private void SetLayerMode(NoteLayerMode mode)
    {
        _layerMode = mode;
        var displayMode = mode == NoteLayerMode.Display;
        var textEditMode = mode == NoteLayerMode.Text;

        // Display mode is deliberately non-editing: every layer is fully visible and
        // click-through. A click on the note body switches back to Text editing.
        _editor.IsHitTestVisible = textEditMode;
        _editor.IsReadOnly = !textEditMode;
        _editor.Opacity = displayMode || textEditMode ? 1.0 : 0.58;

        _shapeOverlayCanvas.IsHitTestVisible = mode == NoteLayerMode.Shape;
        _shapeOverlayCanvas.Opacity = displayMode || mode == NoteLayerMode.Shape ? 1.0 : 0.55;
        _imageOverlayCanvas.IsHitTestVisible = mode == NoteLayerMode.Image;
        _imageOverlayCanvas.Opacity = displayMode || mode == NoteLayerMode.Image ? 1.0 : 0.55;

        _layerModePanel.Visibility = (_note.OverlayItems.Count > 0 || mode != NoteLayerMode.Text) ? Visibility.Visible : Visibility.Collapsed;
        if (mode == NoteLayerMode.Text)
        {
            _pendingShapeKind = null;
            _selectedOverlayId = null;
            _shapeOverlayCanvas.Cursor = Cursors.Arrow;
            if (IsLoaded && _editor.IsVisible) _editor.Focus();
        }
        else if (mode == NoteLayerMode.Display)
        {
            _pendingShapeKind = null;
            _selectedOverlayId = null;
            _shapeOverlayCanvas.Cursor = Cursors.Arrow;
            Keyboard.ClearFocus();
        }
        else if (mode != NoteLayerMode.Shape)
        {
            _pendingShapeKind = null;
            _shapeOverlayCanvas.Cursor = Cursors.Arrow;
        }
        UpdateLayerToolbarVisuals();
        RenderOverlayItems();
    }

    private bool IsLayerModePanelInteractionSource(DependencyObject? source)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, _layerModePanel))
                return true;

            source = GetParentDependencyObject(source);
        }

        return false;
    }

    private void LeaveOverlayEditingForOtherNoteSelection()
    {
        if (_note.OverlayItems.Count == 0) return;
        if (_layerMode == NoteLayerMode.Display) return;
        SetLayerMode(NoteLayerMode.Display);
    }

    private void LeaveOverlayEditingForFocusLoss()
    {
        // Owned editor dialogs (for example the shape-text editor) temporarily
        // deactivate the note window. Do not interpret that as leaving this note.
        if (_suspendOverlayFocusLoss) return;
        if (_note.OverlayItems.Count == 0) return;
        if (_layerMode == NoteLayerMode.Display) return;
        SetLayerMode(NoteLayerMode.Display);
    }

    private bool IsOverlayDisplayMode => _layerMode == NoteLayerMode.Display;

    public void EnterOverlayDisplayMode()
    {
        SetLayerMode(NoteLayerMode.Display);
    }

    private void AddShapeLayer()
    {
        SetLayerMode(NoteLayerMode.Shape);
    }

    private void ToggleShapeTool(string kind)
    {
        if (_layerMode != NoteLayerMode.Shape) SetLayerMode(NoteLayerMode.Shape);
        if (string.Equals(_pendingShapeKind, kind, StringComparison.Ordinal))
        {
            // Re-clicking the active drawing tool leaves every layer button unselected
            // and returns to the clean display mode.
            SetLayerMode(NoteLayerMode.Display);
            return;
        }
        _pendingShapeKind = kind;
        _selectedOverlayId = null;
        _shapeOverlayCanvas.Cursor = Cursors.Cross;
        UpdateLayerToolbarVisuals();
        RenderOverlayItems();
    }

    private void ShowShapeColorMenu(Button anchor)
    {
        // Use a Popup instead of ContextMenu so the palette does not inherit the
        // MenuItem icon gutter / padding. Keep the 16 colors tightly packed in
        // two columns and eight rows, followed by the custom-color command.
        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true
        };

        var panel = new StackPanel { Margin = new Thickness(0) };
        var grid = new UniformGrid
        {
            Columns = 2,
            Rows = 8,
            Margin = new Thickness(0)
        };

        foreach (var color in FontColorCycle)
        {
            var localColor = color;
            var selected = string.Equals(localColor, _pendingShapeColor, StringComparison.OrdinalIgnoreCase);
            var swatch = new Button
            {
                Width = 28,
                Height = 24,
                Margin = new Thickness(0),
                Padding = new Thickness(0),
                Background = MakeBrush(localColor, 255),
                BorderBrush = selected ? Brushes.White : Brushes.Gray,
                BorderThickness = new Thickness(selected ? 3 : 1),
                ToolTip = localColor
            };
            swatch.Click += (_, _) =>
            {
                ApplyPendingShapeColor(localColor);
                popup.IsOpen = false;
            };
            grid.Children.Add(swatch);
        }

        panel.Children.Add(grid);

        var other = new Button
        {
            Content = UiText.T("追加色...", "More colors..."),
            Foreground = DarkMenuForeground,
            Background = DarkMenuBackground,
            BorderBrush = DarkMenuBorder,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0),
            Padding = new Thickness(4, 2, 4, 2),
            BorderThickness = new Thickness(0, 1, 0, 0),
            MinHeight = 24
        };
        other.Click += (_, _) =>
        {
            popup.IsOpen = false;
            var picked = PickColor(_pendingShapeColor);
            if (!string.IsNullOrWhiteSpace(picked)) ApplyPendingShapeColor(picked);
        };
        panel.Children.Add(other);

        popup.Child = new Border
        {
            Margin = new Thickness(0),
            Padding = new Thickness(0),
            BorderThickness = new Thickness(1),
            BorderBrush = DarkMenuBorder,
            Background = DarkMenuBackground,
            Child = panel
        };
        popup.IsOpen = true;
    }

    private void ApplyPendingShapeColor(string color)
    {
        _pendingShapeColor = color;
        if (_selectedOverlayId is Guid id)
        {
            var item = _note.OverlayItems.FirstOrDefault(x => x.Id == id && x.Kind != "Image");
            if (item is not null)
            {
                PushOverlayUndoState();
                item.StrokeColor = color;
                MarkChanged();
                RenderOverlayItems();
            }
        }
        UpdateLayerToolbarVisuals();
    }

    private void ShowShapeWidthSlider(Button anchor)
    {
        // Use a compact Popup instead of ContextMenu. This avoids the MenuItem
        // icon gutter / theme padding and keeps the stroke-width selector legible.
        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true
        };

        var currentIndex = Array.FindIndex(ShapeStrokeWidths, x => Math.Abs(x - _pendingShapeThickness) < 0.01);
        if (currentIndex < 0) currentIndex = 2;

        var root = new Grid
        {
            Margin = new Thickness(0),
            Width = 66,
            Height = 154
        };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });

        var slider = new Slider
        {
            Orientation = Orientation.Vertical,
            Minimum = 0,
            Maximum = ShapeStrokeWidths.Length - 1,
            Value = currentIndex,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            TickPlacement = TickPlacement.BottomRight,
            SmallChange = 1,
            LargeChange = 1,
            Height = 138,
            Width = 30,
            Margin = new Thickness(2, 6, 0, 6),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        Grid.SetColumn(slider, 0);
        root.Children.Add(slider);

        var labels = new Grid
        {
            Margin = new Thickness(0, 7, 2, 7)
        };
        for (var i = 0; i < ShapeStrokeWidths.Length; i++)
            labels.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // A vertical WPF Slider increases upward, so place the largest value at the top.
        for (var row = 0; row < ShapeStrokeWidths.Length; row++)
        {
            var width = ShapeStrokeWidths[ShapeStrokeWidths.Length - 1 - row];
            var label = new TextBlock
            {
                Text = width.ToString(CultureInfo.InvariantCulture),
                Foreground = DarkMenuForeground,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(1, 0, 0, 0)
            };
            Grid.SetRow(label, row);
            labels.Children.Add(label);
        }
        Grid.SetColumn(labels, 1);
        root.Children.Add(labels);

        slider.ValueChanged += (_, _) =>
        {
            var index = Math.Clamp((int)Math.Round(slider.Value), 0, ShapeStrokeWidths.Length - 1);
            _pendingShapeThickness = ShapeStrokeWidths[index];
            if (_selectedOverlayId is Guid id)
            {
                var item = _note.OverlayItems.FirstOrDefault(x => x.Id == id && x.Kind != "Image");
                if (item is not null && Math.Abs(item.StrokeThickness - _pendingShapeThickness) > 0.01)
                {
                    PushOverlayUndoState();
                    item.StrokeThickness = _pendingShapeThickness;
                    MarkChanged();
                    RenderOverlayItems();
                }
            }
        };

        popup.Child = new Border
        {
            Margin = new Thickness(0),
            Padding = new Thickness(0),
            BorderThickness = new Thickness(1),
            BorderBrush = DarkMenuBorder,
            Background = DarkMenuBackground,
            Child = root
        };
        popup.IsOpen = true;
    }

    private void RenderOverlayItems()
    {
        _shapeOverlayCanvas.Children.Clear();
        _imageOverlayCanvas.Children.Clear();
        _overlayElements.Clear();

        foreach (var item in _note.OverlayItems.ToList())
        {
            var content = item.Kind == "Image" ? CreateOverlayImage(item) : CreateOverlayShape(item);
            if (content is null) continue;
            var element = CreateSelectableOverlayContainer(content, item);
            Canvas.SetLeft(element, item.X);
            Canvas.SetTop(element, item.Y);
            element.Width = Math.Max(8, item.Width);
            element.Height = Math.Max(8, item.Height);
            element.Opacity = Math.Clamp(item.Opacity, 0.1, 1.0);
            element.Tag = item;
            element.ToolTip = UiText.T("クリック: 選択 / ドラッグ: 移動 / ハンドル: 変形 / 右クリック: 編集", "Click: select / Drag: move / Handles: resize / Right-click: edit");
            HookOverlayEditing(element, item);
            _overlayElements[item.Id] = element;
            if (item.Kind == "Image") _imageOverlayCanvas.Children.Add(element);
            else _shapeOverlayCanvas.Children.Add(element);
        }

        if (_drawingFreehandVisual is not null) _shapeOverlayCanvas.Children.Add(_drawingFreehandVisual);
        _layerModePanel.Visibility = (_note.OverlayItems.Count > 0 || _layerMode != NoteLayerMode.Text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private FrameworkElement CreateOverlayShape(NoteOverlayItem item)
    {
        var grid = new Grid
        {
            Background = Brushes.Transparent,
            ClipToBounds = false,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(item.FlipHorizontal ? -1 : 1, item.FlipVertical ? -1 : 1)
        };

        var mode = string.IsNullOrWhiteSpace(item.ContentDisplayMode) ? "Both" : item.ContentDisplayMode;
        var showShape = !string.Equals(mode, "TextOnly", StringComparison.OrdinalIgnoreCase) && item.Kind != "Text";
        var showText = !string.Equals(mode, "ShapeOnly", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(item.Text);

        if (showShape)
        {
            var shape = CreateBaseShapeElement(item);
            shape.Stroke = MakeBrush(item.StrokeColor, 255);
            shape.StrokeThickness = Math.Clamp(item.StrokeThickness, 1, 20);
            shape.Fill = Brushes.Transparent;
            shape.SnapsToDevicePixels = true;
            shape.IsHitTestVisible = false;
            grid.Children.Add(shape);
        }

        if (showText)
        {
            var textBlock = new TextBlock
            {
                Text = item.Text,
                Foreground = MakeBrush(item.StrokeColor, 255),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(8),
                FontSize = Math.Clamp(item.TextFontSize, 8, 120),
                FontFamily = new FontFamily(string.IsNullOrWhiteSpace(item.TextFontFamily) ? "Yu Gothic UI" : item.TextFontFamily),
                IsHitTestVisible = false
            };
            var viewer = new Viewbox
            {
                StretchDirection = StretchDirection.DownOnly,
                Stretch = Stretch.Uniform,
                Margin = item.Kind == "Text" ? new Thickness(3) : GetShapeTextMargin(item.Kind),
                Child = textBlock,
                IsHitTestVisible = false
            };
            grid.Children.Add(viewer);
        }

        return grid;
    }

    private Shape CreateBaseShapeElement(NoteOverlayItem item)
    {
        switch (item.Kind)
        {
            case "Text":
                return new Rectangle();
            case "RoundedRectangle":
                return new Rectangle { RadiusX = 12, RadiusY = 12 };
            case "Circle":
            case "Ellipse":
                return new Ellipse();
            case "Freehand":
            case "Line":
                var geometry = new StreamGeometry();
                using (var context = geometry.Open())
                {
                    if (item.Points.Count > 0)
                    {
                        context.BeginFigure(new Point(item.Points[0].X * 100, item.Points[0].Y * 100), false, false);
                        foreach (var p in item.Points.Skip(1)) context.LineTo(new Point(p.X * 100, p.Y * 100), true, false);
                    }
                }
                geometry.Freeze();
                return new WpfPath { Data = geometry, Stretch = Stretch.Fill, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            case "ArrowUp":
            case "ArrowDown":
            case "ArrowLeft":
            case "ArrowRight":
                return new WpfPath { Data = CreateArrowGeometry(item.Kind), Stretch = Stretch.Fill, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            case "Callout":
                return new WpfPath { Data = CreateCalloutGeometry(), Stretch = Stretch.Fill, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            default:
                return new Rectangle();
        }
    }

    private static Geometry CreateArrowGeometry(string kind)
    {
        Point[] points = kind switch
        {
            "ArrowUp" => new[] { new Point(50, 0), new Point(100, 45), new Point(70, 45), new Point(70, 100), new Point(30, 100), new Point(30, 45), new Point(0, 45) },
            "ArrowDown" => new[] { new Point(30, 0), new Point(70, 0), new Point(70, 55), new Point(100, 55), new Point(50, 100), new Point(0, 55), new Point(30, 55) },
            "ArrowLeft" => new[] { new Point(0, 50), new Point(45, 0), new Point(45, 30), new Point(100, 30), new Point(100, 70), new Point(45, 70), new Point(45, 100) },
            _ => new[] { new Point(0, 30), new Point(55, 30), new Point(55, 0), new Point(100, 50), new Point(55, 100), new Point(55, 70), new Point(0, 70) }
        };
        var figure = new PathFigure { StartPoint = points[0], IsClosed = true, IsFilled = false };
        for (var i = 1; i < points.Length; i++) figure.Segments.Add(new LineSegment(points[i], true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    private static Geometry CreateCalloutGeometry()
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(new Point(18, 10), false, true);
        context.ArcTo(new Point(90, 10), new Size(8, 8), 0, false, SweepDirection.Clockwise, true, false);
        context.LineTo(new Point(90, 58), true, false);
        context.ArcTo(new Point(58, 58), new Size(8, 8), 0, false, SweepDirection.Clockwise, true, false);
        context.LineTo(new Point(44, 78), true, false);
        context.LineTo(new Point(40, 58), true, false);
        context.LineTo(new Point(18, 58), true, false);
        context.ArcTo(new Point(10, 10), new Size(8, 8), 0, false, SweepDirection.Clockwise, true, false);
        geometry.Freeze();
        return geometry;
    }

    private static Thickness GetShapeTextMargin(string kind) => kind switch
    {
        "ArrowUp" => new Thickness(18, 28, 18, 10),
        "ArrowDown" => new Thickness(18, 10, 18, 28),
        "ArrowLeft" => new Thickness(28, 18, 10, 18),
        "ArrowRight" => new Thickness(10, 18, 28, 18),
        "Callout" => new Thickness(12, 10, 12, 20),
        _ => new Thickness(10)
    };

    private FrameworkElement? CreateOverlayImage(NoteOverlayItem item)
    {
        if (string.IsNullOrWhiteSpace(item.ImagePath) || !File.Exists(item.ImagePath)) return null;
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(item.ImagePath, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            return new Image { Source = bitmap, Stretch = Stretch.Fill, SnapsToDevicePixels = true, IsHitTestVisible = false };
        }
        catch
        {
            return null;
        }
    }

    private FrameworkElement CreateSelectableOverlayContainer(FrameworkElement content, NoteOverlayItem item)
    {
        var grid = new Grid { Background = Brushes.Transparent, ClipToBounds = false };
        grid.Children.Add(content);
        if (_selectedOverlayId == item.Id && IsItemEditableInCurrentLayer(item))
        {
            grid.Children.Add(new Border
            {
                BorderBrush = Brushes.DodgerBlue,
                BorderThickness = new Thickness(1),
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            });
            AddResizeHandles(grid, item);
        }
        return grid;
    }

    private bool IsItemEditableInCurrentLayer(NoteOverlayItem item) =>
        (_layerMode == NoteLayerMode.Shape && item.Kind != "Image") ||
        (_layerMode == NoteLayerMode.Image && item.Kind == "Image");

    private void AddResizeHandles(Grid grid, NoteOverlayItem item)
    {
        foreach (var spec in new[]
        {
            (HorizontalAlignment.Left, VerticalAlignment.Top, -1, -1),
            (HorizontalAlignment.Center, VerticalAlignment.Top, 0, -1),
            (HorizontalAlignment.Right, VerticalAlignment.Top, 1, -1),
            (HorizontalAlignment.Left, VerticalAlignment.Center, -1, 0),
            (HorizontalAlignment.Right, VerticalAlignment.Center, 1, 0),
            (HorizontalAlignment.Left, VerticalAlignment.Bottom, -1, 1),
            (HorizontalAlignment.Center, VerticalAlignment.Bottom, 0, 1),
            (HorizontalAlignment.Right, VerticalAlignment.Bottom, 1, 1)
        })
        {
            var thumb = new Thumb
            {
                Width = 9,
                Height = 9,
                HorizontalAlignment = spec.Item1,
                VerticalAlignment = spec.Item2,
                Background = Brushes.White,
                BorderBrush = Brushes.DodgerBlue,
                BorderThickness = new Thickness(1),
                Cursor = GetResizeCursor(spec.Item3, spec.Item4)
            };
            var horizontal = spec.Item3;
            var vertical = spec.Item4;
            var startX = 0.0;
            var startY = 0.0;
            var startWidth = 0.0;
            var startHeight = 0.0;
            var startFlipHorizontal = false;
            var startFlipVertical = false;
            var startPointer = new Point();
            thumb.DragStarted += (_, _) =>
            {
                _selectedOverlayId = item.Id;
                PushOverlayUndoState();
                startX = item.X;
                startY = item.Y;
                startWidth = item.Width;
                startHeight = item.Height;
                startFlipHorizontal = item.FlipHorizontal;
                startFlipVertical = item.FlipVertical;
                startPointer = Mouse.GetPosition(item.Kind == "Image" ? _imageOverlayCanvas : _shapeOverlayCanvas);
            };
            thumb.DragDelta += (_, _) =>
            {
                // Do not accumulate Thumb.DragDelta values here. The thumb itself moves and
                // can swap sides while mirroring, which makes subsequent delta values jump.
                // Always derive the drag distance from the fixed canvas-space start pointer.
                var canvas = item.Kind == "Image" ? _imageOverlayCanvas : _shapeOverlayCanvas;
                var currentPointer = Mouse.GetPosition(canvas);
                var totalDx = currentPointer.X - startPointer.X;
                var totalDy = currentPointer.Y - startPointer.Y;
                ResizeOverlayItemFromStart(item, horizontal, vertical, startX, startY, startWidth, startHeight, startFlipHorizontal, startFlipVertical, totalDx, totalDy);
            };
            thumb.DragCompleted += (_, _) => { MarkChanged(); RenderOverlayItems(); };
            grid.Children.Add(thumb);
        }
    }

    private static Cursor GetResizeCursor(int h, int v)
    {
        if (h == 0) return Cursors.SizeNS;
        if (v == 0) return Cursors.SizeWE;
        return h == v ? Cursors.SizeNWSE : Cursors.SizeNESW;
    }

    private void ResizeOverlayItemFromStart(
        NoteOverlayItem item,
        int h,
        int v,
        double startX,
        double startY,
        double startWidth,
        double startHeight,
        bool startFlipHorizontal,
        bool startFlipVertical,
        double totalDx,
        double totalDy)
    {
        const double minSize = 8;
        var left = startX;
        var right = startX + startWidth;
        var top = startY;
        var bottom = startY + startHeight;

        if (h < 0) left += totalDx;
        else if (h > 0) right += totalDx;
        if (v < 0) top += totalDy;
        else if (v > 0) bottom += totalDy;

        var signedWidth = right - left;
        var signedHeight = bottom - top;
        var crossedHorizontal = h != 0 && signedWidth < 0;
        var crossedVertical = v != 0 && signedHeight < 0;
        var width = Math.Max(minSize, Math.Abs(signedWidth));
        var height = Math.Max(minSize, Math.Abs(signedHeight));
        var x = Math.Min(left, right);
        var y = Math.Min(top, bottom);

        if (item.Kind == "Circle")
        {
            double side;
            if (h != 0 && v == 0) side = width;
            else if (h == 0 && v != 0) side = height;
            else side = Math.Max(minSize, Math.Min(width, height));
            width = side;
            height = side;
        }

        item.FlipHorizontal = startFlipHorizontal ^ crossedHorizontal;
        item.FlipVertical = startFlipVertical ^ crossedVertical;
        item.X = Math.Max(0, x);
        item.Y = Math.Max(0, y);
        item.Width = width;
        item.Height = height;

        if (_overlayElements.TryGetValue(item.Id, out var element))
        {
            Canvas.SetLeft(element, item.X);
            Canvas.SetTop(element, item.Y);
            element.Width = item.Width;
            element.Height = item.Height;

            // Update the mirrored content immediately while the handle is dragged.
            if (element is Grid container && container.Children.Count > 0 && container.Children[0] is FrameworkElement content)
            {
                content.RenderTransformOrigin = new Point(0.5, 0.5);
                content.RenderTransform = new ScaleTransform(item.FlipHorizontal ? -1 : 1, item.FlipVertical ? -1 : 1);
            }
        }
    }

    private void HookOverlayEditing(FrameworkElement element, NoteOverlayItem item)
    {
        element.MouseLeftButtonDown += (_, e) =>
        {
            if (!IsItemEditableInCurrentLayer(item)) return;
            if (_selectedOverlayId != item.Id)
            {
                _selectedOverlayId = item.Id;
                if (item.Kind != "Image")
                {
                    _pendingShapeColor = item.StrokeColor;
                    _pendingShapeThickness = item.StrokeThickness;
                    _pendingShapeTextFontFamily = string.IsNullOrWhiteSpace(item.TextFontFamily) ? _pendingShapeTextFontFamily : item.TextFontFamily;
                    _pendingShapeTextFontSize = item.TextFontSize > 0 ? item.TextFontSize : _pendingShapeTextFontSize;
                }
                RenderOverlayItems();
                UpdateLayerToolbarVisuals();
                e.Handled = true;
                return;
            }
            PushOverlayUndoState();
            _dragOverlayElement = element;
            _dragOverlayItem = item;
            _dragOverlayStart = e.GetPosition(item.Kind == "Image" ? _imageOverlayCanvas : _shapeOverlayCanvas);
            _dragOverlayItemStartX = item.X;
            _dragOverlayItemStartY = item.Y;
            element.CaptureMouse();
            e.Handled = true;
        };
        element.MouseMove += (_, e) =>
        {
            if (_dragOverlayElement != element || _dragOverlayItem != item || e.LeftButton != MouseButtonState.Pressed) return;
            var canvas = item.Kind == "Image" ? _imageOverlayCanvas : _shapeOverlayCanvas;
            var p = e.GetPosition(canvas);
            item.X = Math.Max(0, _dragOverlayItemStartX + p.X - _dragOverlayStart.X);
            item.Y = Math.Max(0, _dragOverlayItemStartY + p.Y - _dragOverlayStart.Y);
            Canvas.SetLeft(element, item.X);
            Canvas.SetTop(element, item.Y);
            e.Handled = true;
        };
        element.MouseLeftButtonUp += (_, e) =>
        {
            if (_dragOverlayElement != element) return;
            element.ReleaseMouseCapture();
            _dragOverlayElement = null;
            _dragOverlayItem = null;
            MarkChanged();
            e.Handled = true;
        };

        var menu = new ContextMenu();
        if (item.Kind != "Image")
        {
            var colorMenu = new MenuItem { Header = UiText.T("線色", "Stroke color") };
            foreach (var color in FontColorCycle)
            {
                var localColor = color;
                var colorItem = new MenuItem { Header = localColor };
                colorItem.Icon = new Border { Width = 14, Height = 14, Background = MakeBrush(localColor, 255), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
                colorItem.Click += (_, _) => { PushOverlayUndoState(); item.StrokeColor = localColor; _pendingShapeColor = localColor; RenderOverlayItems(); UpdateLayerToolbarVisuals(); MarkChanged(); };
                colorMenu.Items.Add(colorItem);
            }
            menu.Items.Add(colorMenu);

            var widthMenu = new MenuItem { Header = UiText.T("線幅", "Stroke width") };
            foreach (var width in ShapeStrokeWidths)
            {
                var localWidth = width;
                var widthItem = new MenuItem { Header = localWidth.ToString(CultureInfo.InvariantCulture) };
                widthItem.Click += (_, _) => { PushOverlayUndoState(); item.StrokeThickness = localWidth; _pendingShapeThickness = localWidth; RenderOverlayItems(); MarkChanged(); };
                widthMenu.Items.Add(widthItem);
            }
            menu.Items.Add(widthMenu);

            var flipH = new MenuItem { Header = UiText.T("左右反転", "Flip horizontally") };
            flipH.Click += (_, _) =>
            {
                PushOverlayUndoState();
                item.FlipHorizontal = !item.FlipHorizontal;
                RenderOverlayItems();
                MarkChanged();
            };
            menu.Items.Add(flipH);

            var flipV = new MenuItem { Header = UiText.T("上下反転", "Flip vertically") };
            flipV.Click += (_, _) =>
            {
                PushOverlayUndoState();
                item.FlipVertical = !item.FlipVertical;
                RenderOverlayItems();
                MarkChanged();
            };
            menu.Items.Add(flipV);

            var displayMenu = new MenuItem { Header = UiText.T("表示", "Display") };
            AddOverlayDisplayModeMenuItem(displayMenu, item, "Both", UiText.T("図形＋文字", "Shape + text"));
            AddOverlayDisplayModeMenuItem(displayMenu, item, "TextOnly", UiText.T("文字だけ", "Text only"));
            AddOverlayDisplayModeMenuItem(displayMenu, item, "ShapeOnly", UiText.T("図形だけ", "Shape only"));
            menu.Items.Add(displayMenu);

            var textEdit = new MenuItem { Header = UiText.T("図形文字を編集...", "Edit shape text...") };
            textEdit.Click += (_, _) => EditOverlayShapeText(item);
            menu.Items.Add(textEdit);
            menu.Items.Add(new Separator());
        }

        var delete = new MenuItem { Header = UiText.T("このオブジェクトを削除", "Delete this object") };
        delete.Click += (_, _) => DeleteOverlayItem(item);
        menu.Items.Add(delete);
        AddWpfMenuTitle(menu, UiText.T("MvSticky オーバーレイ操作", "MvSticky Overlay Actions"));
        TryApplyDarkContextMenuStyle(menu);
        element.ContextMenu = menu;
    }


    private void AddOverlayDisplayModeMenuItem(MenuItem parent, NoteOverlayItem item, string mode, string label)
    {
        var current = string.IsNullOrWhiteSpace(item.ContentDisplayMode) ? "Both" : item.ContentDisplayMode;
        var menuItem = new MenuItem
        {
            Header = label,
            IsCheckable = true,
            IsChecked = string.Equals(current, mode, StringComparison.OrdinalIgnoreCase)
        };
        menuItem.Click += (_, _) =>
        {
            if (string.Equals(item.ContentDisplayMode, mode, StringComparison.OrdinalIgnoreCase)) return;
            PushOverlayUndoState();
            item.ContentDisplayMode = mode;
            RenderOverlayItems();
            MarkChanged();
        };
        parent.Items.Add(menuItem);
    }

    private void EditOverlayShapeText(NoteOverlayItem item)
    {
        if (item.Kind == "Image") return;
        var result = ShowShapeTextEditorDialog(item.Text, string.IsNullOrWhiteSpace(item.TextFontFamily) ? _pendingShapeTextFontFamily : item.TextFontFamily, item.TextFontSize > 0 ? item.TextFontSize : _pendingShapeTextFontSize);
        if (result is null) return;

        PushOverlayUndoState();
        item.Text = result.Value.Text;
        item.TextFontFamily = result.Value.FontFamily;
        item.TextFontSize = result.Value.FontSize;
        _pendingShapeTextFontFamily = result.Value.FontFamily;
        _pendingShapeTextFontSize = result.Value.FontSize;
        _lastShapeTextFontFamily = result.Value.FontFamily;
        _lastShapeTextFontSize = result.Value.FontSize;
        RenderOverlayItems();
        MarkChanged();
        if (_layerMode != NoteLayerMode.Shape) SetLayerMode(NoteLayerMode.Shape);
    }

    private (string Text, string FontFamily, double FontSize)? ShowShapeTextEditorDialog(string initialText, string initialFontFamily, double initialFontSize)
    {
        var window = new Window
        {
            Title = UiText.T("図形文字", "Shape text"),
            Width = 420,
            Height = 260,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = DarkMenuBackground,
            Foreground = DarkMenuForeground,
            WindowStyle = WindowStyle.ToolWindow,
            ShowInTaskbar = false
        };

        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });

        var fontLabel = new TextBlock { Text = UiText.T("フォント", "Font"), Margin = new Thickness(0,0,8,8), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(fontLabel, 0); Grid.SetColumn(fontLabel, 0); root.Children.Add(fontLabel);
        var fontCombo = new ComboBox { Margin = new Thickness(0,0,12,8), IsEditable = true, MinWidth = 180 };
        foreach (var family in Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)) fontCombo.Items.Add(family);
        fontCombo.Text = string.IsNullOrWhiteSpace(initialFontFamily) ? "Yu Gothic UI" : initialFontFamily;
        Grid.SetRow(fontCombo, 0); Grid.SetColumn(fontCombo, 1); root.Children.Add(fontCombo);

        var sizeLabel = new TextBlock { Text = UiText.T("サイズ", "Size"), Margin = new Thickness(0,0,8,8), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(sizeLabel, 0); Grid.SetColumn(sizeLabel, 2); root.Children.Add(sizeLabel);
        var sizeCombo = new ComboBox { Margin = new Thickness(0,0,0,8), IsEditable = true };
        foreach (var size in new[] { 8, 9, 10, 11, 12, 14, 16, 18, 20, 24, 28, 32, 40, 48, 60, 72 }) sizeCombo.Items.Add(size.ToString(CultureInfo.InvariantCulture));
        sizeCombo.Text = Math.Clamp(initialFontSize, 8, 120).ToString(CultureInfo.InvariantCulture);
        Grid.SetRow(sizeCombo, 0); Grid.SetColumn(sizeCombo, 3); root.Children.Add(sizeCombo);

        var hint = new TextBlock
        {
            Text = UiText.T("文字色は現在の図形色が使われます。", "The current shape color is used for the text."),
            Margin = new Thickness(0,0,0,8),
            Foreground = DarkMenuForeground
        };
        Grid.SetRow(hint, 1); Grid.SetColumn(hint, 0); Grid.SetColumnSpan(hint, 4); root.Children.Add(hint);

        var textBox = new TextBox
        {
            Text = initialText ?? string.Empty,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Background = new SolidColorBrush(Color.FromRgb(36, 36, 40)),
            Foreground = Brushes.White,
            BorderBrush = DarkMenuBorder,
            FontFamily = new FontFamily(fontCombo.Text),
            FontSize = 14
        };
        Grid.SetRow(textBox, 2); Grid.SetColumn(textBox, 0); Grid.SetColumnSpan(textBox, 4); root.Children.Add(textBox);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,10,0,0) };
        var ok = new Button { Content = UiText.T("OK", "OK"), MinWidth = 84, Margin = new Thickness(0,0,8,0), IsDefault = true };
        var clear = new Button { Content = UiText.T("文字を消す", "Clear text"), MinWidth = 96, Margin = new Thickness(0,0,8,0) };
        var cancel = new Button { Content = UiText.T("キャンセル", "Cancel"), MinWidth = 84, IsCancel = true };
        ok.Click += (_, _) => window.DialogResult = true;
        clear.Click += (_, _) => textBox.Text = string.Empty;
        cancel.Click += (_, _) => window.DialogResult = false;
        buttons.Children.Add(ok); buttons.Children.Add(clear); buttons.Children.Add(cancel);
        Grid.SetRow(buttons, 3); Grid.SetColumn(buttons, 0); Grid.SetColumnSpan(buttons, 4); root.Children.Add(buttons);

        window.Content = root;
        bool? dialogResult;
        _suspendOverlayFocusLoss = true;
        try
        {
            dialogResult = window.ShowDialog();
        }
        finally
        {
            _suspendOverlayFocusLoss = false;
        }
        if (dialogResult != true) return null;

        var selectedFamily = string.IsNullOrWhiteSpace(fontCombo.Text) ? "Yu Gothic UI" : fontCombo.Text.Trim();
        if (!double.TryParse(sizeCombo.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var selectedSize)) selectedSize = 18;
        selectedSize = Math.Clamp(selectedSize, 8, 120);
        return (textBox.Text, selectedFamily, selectedSize);
    }

    private void EnableOverlayEditingFromImageBlock(NoteBlock block)
    {
        if (block.Type != NoteBlockType.Image) return;

        var source = GetPreferredExistingSource(block);
        if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
        {
            WpfMessageBox.Show(
                UiText.T("画像ファイルが見つからないため図形編集モードへ切り替えできません。", "The image file could not be found, so overlay edit mode cannot be enabled."),
                "MvSticky",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Warning);
            return;
        }

        // Promote the legacy/media-style image note into the editable three-layer model.
        // The image becomes the back overlay; shapes and rich text render above it.
        var availableWidth = Math.Max(80, ActualWidth > 0 ? ActualWidth - 20 : _note.Width - 20);
        var availableHeight = Math.Max(80, ActualHeight > 0 ? ActualHeight - 54 : _note.Height - 54);
        var width = availableWidth;
        var height = availableHeight;

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(source, UriKind.Absolute);
            bitmap.EndInit();
            if (bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0)
            {
                var imageRatio = bitmap.PixelWidth / (double)bitmap.PixelHeight;
                var areaRatio = availableWidth / availableHeight;
                if (imageRatio > areaRatio) height = Math.Max(40, availableWidth / imageRatio);
                else width = Math.Max(40, availableHeight * imageRatio);
            }
        }
        catch
        {
            // Keep a full-area fallback if metadata cannot be read.
        }

        _note.OverlayItems.Add(new NoteOverlayItem
        {
            Kind = "Image",
            ImagePath = source,
            X = Math.Max(0, (availableWidth - width) / 2),
            Y = Math.Max(0, (availableHeight - height) / 2),
            Width = width,
            Height = height,
            Opacity = 1.0
        });
        _note.Blocks.Remove(block);
        _note.UpdatedAt = DateTime.Now;

        // Removing MediaFillNote restores the text row. Enter Shape mode immediately
        // because this command is explicitly named "図形編集モード".
        UpdateVisualMode();
        RenderOverlayItems();
        SetLayerMode(NoteLayerMode.Shape);
        MarkChanged();
    }

    private void BeginShapeAdd(string kind)
    {
        SetLayerMode(NoteLayerMode.Shape);
        _pendingShapeKind = kind;
        _selectedOverlayId = null;
        _shapeOverlayCanvas.Cursor = Cursors.Cross;
        UpdateLayerToolbarVisuals();
    }

    private void OnShapeCanvasMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_layerMode != NoteLayerMode.Shape || e.OriginalSource != _shapeOverlayCanvas) return;
        if (string.IsNullOrWhiteSpace(_pendingShapeKind))
        {
            _selectedOverlayId = null;
            RenderOverlayItems();
            return;
        }

        _shapeDrawStart = e.GetPosition(_shapeOverlayCanvas);
        if (_pendingShapeKind == "Freehand")
        {
            _drawingFreehandPoints.Clear();
            _drawingFreehandPoints.Add(_shapeDrawStart);
            _drawingFreehandVisual = new Polyline
            {
                Stroke = MakeBrush(_pendingShapeColor, 255),
                StrokeThickness = _pendingShapeThickness,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false
            };
            _drawingFreehandVisual.Points.Add(_shapeDrawStart);
            _shapeOverlayCanvas.Children.Add(_drawingFreehandVisual);
        }
        else
        {
            PushOverlayUndoState();
            _drawingShape = new NoteOverlayItem
            {
                Kind = _pendingShapeKind,
                X = _shapeDrawStart.X,
                Y = _shapeDrawStart.Y,
                Width = 1,
                Height = 1,
                StrokeColor = _pendingShapeColor,
                StrokeThickness = _pendingShapeThickness,
                TextFontFamily = _pendingShapeTextFontFamily,
                TextFontSize = _pendingShapeTextFontSize
            };
            _note.OverlayItems.Add(_drawingShape);
            RenderOverlayItems();
        }
        _shapeOverlayCanvas.CaptureMouse();
        e.Handled = true;
    }

    private void OnShapeCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition(_shapeOverlayCanvas);
        if (_drawingFreehandVisual is not null)
        {
            if (_drawingFreehandPoints.Count == 0 || (p - _drawingFreehandPoints[^1]).Length >= 2)
            {
                _drawingFreehandPoints.Add(p);
                _drawingFreehandVisual.Points.Add(p);
            }
            e.Handled = true;
            return;
        }
        if (_drawingShape is null) return;
        var x = Math.Min(_shapeDrawStart.X, p.X);
        var y = Math.Min(_shapeDrawStart.Y, p.Y);
        var width = Math.Max(8, Math.Abs(p.X - _shapeDrawStart.X));
        var height = Math.Max(8, Math.Abs(p.Y - _shapeDrawStart.Y));
        if (_drawingShape.Kind == "Circle")
        {
            var side = Math.Max(8, Math.Min(width, height));
            width = side;
            height = side;
        }
        if (_drawingShape.Kind == "Line")
        {
            _drawingShape.Points = new List<NoteOverlayPoint>
            {
                new() { X = Math.Clamp((_shapeDrawStart.X - x) / width, 0, 1), Y = Math.Clamp((_shapeDrawStart.Y - y) / height, 0, 1) },
                new() { X = Math.Clamp((p.X - x) / width, 0, 1), Y = Math.Clamp((p.Y - y) / height, 0, 1) }
            };
        }
        _drawingShape.X = x;
        _drawingShape.Y = y;
        _drawingShape.Width = width;
        _drawingShape.Height = height;
        if (_overlayElements.TryGetValue(_drawingShape.Id, out var element))
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            element.Width = width;
            element.Height = height;
        }
        e.Handled = true;
    }

    private void OnShapeCanvasMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_drawingFreehandVisual is not null)
        {
            FinishFreehandDrawing();
            _shapeOverlayCanvas.ReleaseMouseCapture();
            e.Handled = true;
            return;
        }
        if (_drawingShape is null) return;
        _shapeOverlayCanvas.ReleaseMouseCapture();
        _selectedOverlayId = _drawingShape.Id;
        _drawingShape = null;
        MarkChanged();
        RenderOverlayItems();
        e.Handled = true;
    }

    private void FinishFreehandDrawing()
    {
        if (_drawingFreehandPoints.Count >= 2)
        {
            var minX = _drawingFreehandPoints.Min(p => p.X);
            var minY = _drawingFreehandPoints.Min(p => p.Y);
            var maxX = _drawingFreehandPoints.Max(p => p.X);
            var maxY = _drawingFreehandPoints.Max(p => p.Y);
            var width = Math.Max(8, maxX - minX);
            var height = Math.Max(8, maxY - minY);
            var item = new NoteOverlayItem
            {
                Kind = "Freehand",
                X = minX,
                Y = minY,
                Width = width,
                Height = height,
                StrokeColor = _pendingShapeColor,
                StrokeThickness = _pendingShapeThickness,
                TextFontFamily = _pendingShapeTextFontFamily,
                TextFontSize = _pendingShapeTextFontSize,
                Points = _drawingFreehandPoints.Select(p => new NoteOverlayPoint
                {
                    X = Math.Clamp((p.X - minX) / width, 0, 1),
                    Y = Math.Clamp((p.Y - minY) / height, 0, 1)
                }).ToList()
            };
            PushOverlayUndoState();
            _note.OverlayItems.Add(item);
            _selectedOverlayId = item.Id;
            MarkChanged();
        }
        _drawingFreehandVisual = null;
        _drawingFreehandPoints.Clear();
        RenderOverlayItems();
    }

    private static NoteOverlayItem CloneOverlayItem(NoteOverlayItem item) => new()
    {
        Id = item.Id,
        Kind = item.Kind,
        X = item.X,
        Y = item.Y,
        Width = item.Width,
        Height = item.Height,
        StrokeColor = item.StrokeColor,
        StrokeThickness = item.StrokeThickness,
        ImagePath = item.ImagePath,
        Opacity = item.Opacity,
        Text = item.Text,
        TextFontFamily = item.TextFontFamily,
        TextFontSize = item.TextFontSize,
        ContentDisplayMode = item.ContentDisplayMode,
        FlipHorizontal = item.FlipHorizontal,
        FlipVertical = item.FlipVertical,
        Points = item.Points.Select(p => new NoteOverlayPoint { X = p.X, Y = p.Y }).ToList()
    };

    private List<NoteOverlayItem> CaptureOverlayState() =>
        _note.OverlayItems.Select(CloneOverlayItem).ToList();

    private void PushOverlayUndoState()
    {
        _overlayUndoStack.Push(CaptureOverlayState());
        _overlayRedoStack.Clear();
    }

    private void RestoreOverlayState(IReadOnlyList<NoteOverlayItem> state)
    {
        _note.OverlayItems.Clear();
        foreach (var item in state) _note.OverlayItems.Add(CloneOverlayItem(item));
        _selectedOverlayId = null;
        _drawingShape = null;
        _drawingFreehandVisual = null;
        _drawingFreehandPoints.Clear();
        RenderOverlayItems();
        MarkChanged();
    }

    private bool UndoOverlayEdit()
    {
        if (_overlayUndoStack.Count == 0) return false;
        _overlayRedoStack.Push(CaptureOverlayState());
        RestoreOverlayState(_overlayUndoStack.Pop());
        return true;
    }

    private bool RedoOverlayEdit()
    {
        if (_overlayRedoStack.Count == 0) return false;
        _overlayUndoStack.Push(CaptureOverlayState());
        RestoreOverlayState(_overlayRedoStack.Pop());
        return true;
    }

    private bool DeleteSelectedOverlay()
    {
        if (_selectedOverlayId is not Guid id) return false;
        var item = _note.OverlayItems.FirstOrDefault(x => x.Id == id);
        if (item is null || !IsItemEditableInCurrentLayer(item)) return false;
        DeleteOverlayItem(item);
        return true;
    }

    private void DeleteOverlayItem(NoteOverlayItem item)
    {
        PushOverlayUndoState();
        _note.OverlayItems.Remove(item);
        if (_selectedOverlayId == item.Id) _selectedOverlayId = null;

        // Keep overlay image files so Ctrl+Z can restore a deleted image in this edit session.
        // Orphan cleanup is intentionally deferred rather than breaking Undo.
        RenderOverlayItems();
        if (_note.OverlayItems.Count == 0) SetLayerMode(NoteLayerMode.Text);
        MarkChanged();
    }

    private bool IsOverlayInteractionSource(DependencyObject? source)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, _shapeOverlayCanvas) || ReferenceEquals(source, _imageOverlayCanvas) || ReferenceEquals(source, _layerModePanel)) return true;
            source = GetParentDependencyObject(source);
        }
        return false;
    }

    private void AddOverlayImage()
    {
        var dialog = new OpenFileDialog
        {
            Title = UiText.T("付箋に載せるイメージを選択", "Select image to place on note"),
            Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|All files|*.*"
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var root = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky", "OverlayImages", _note.Id.ToString("N"));
            Directory.CreateDirectory(root);
            var ext = IOPath.GetExtension(dialog.FileName);
            var target = IOPath.Combine(root, Guid.NewGuid().ToString("N") + ext);
            File.Copy(dialog.FileName, target, overwrite: false);

            double width = 160;
            double height = 110;
            try
            {
                using var stream = File.OpenRead(target);
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                var frame = decoder.Frames[0];
                if (frame.PixelWidth > 0 && frame.PixelHeight > 0)
                {
                    var ratio = frame.PixelHeight / (double)frame.PixelWidth;
                    height = Math.Clamp(width * ratio, 60, 180);
                }
            }
            catch { }

            var item = new NoteOverlayItem
            {
                Kind = "Image",
                ImagePath = target,
                X = 28,
                Y = 38,
                Width = width,
                Height = height,
                Opacity = 1.0
            };
            PushOverlayUndoState();
            _note.OverlayItems.Add(item);
            _selectedOverlayId = item.Id;
            RenderOverlayItems();
            SetLayerMode(NoteLayerMode.Image);
            MarkChanged();
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(
                UiText.T($"イメージ追加に失敗しました。\n{ex.Message}", $"Failed to add image.\n{ex.Message}"),
                "MvSticky",
                WpfMessageBoxButton.OK,
                WpfMessageBoxImage.Error);
        }
    }
}
