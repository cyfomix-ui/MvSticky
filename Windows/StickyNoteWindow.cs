using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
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
using WinFormsColorDialog = System.Windows.Forms.ColorDialog;
using WinFormsDialogResult = System.Windows.Forms.DialogResult;
using DrawingColor = System.Drawing.Color;
using WpfCanvas = System.Windows.Controls.Canvas;

namespace MvSticky.Windows;

public sealed class StickyNoteWindow : WpfWindow
{
    private readonly StickyNote _note;
    private readonly Border _root;
    private readonly TextBlock _timestampLabel;
    private readonly UIElement _header;
    private readonly ResizeGrip _resizeGrip;
    private readonly RowDefinition _textRow;
    private readonly RowDefinition _cardsRow;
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

    public event EventHandler? NoteChanged;
    public event EventHandler? NoteDeleteRequested;

    private static readonly IntPtr HwndBottom = new IntPtr(1);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoOwnerZOrder = 0x0200;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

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
        AllowsTransparency = false;
        Background = WpfBrushes.Transparent;
        AllowDrop = true;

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
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _timestampLabel = new TextBlock
        {
            Margin = new Thickness(2, 0, 2, 2),
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetRow(_timestampLabel, 0);
        grid.Children.Add(_timestampLabel);

        _header = BuildHeader();
        Grid.SetRow(_header, 1);
        grid.Children.Add(_header);

        var body = new Grid();
        _textRow = new RowDefinition { Height = new GridLength(1, GridUnitType.Star) };
        _cardsRow = new RowDefinition { Height = GridLength.Auto };
        body.RowDefinitions.Add(_textRow);
        body.RowDefinitions.Add(_cardsRow);

        _viewer = new TextBlock
        {
            Text = _note.Text,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 6, 2, 6)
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

        _cardsPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
        _cardsScroller = new ScrollViewer
        {
            Content = _cardsPanel,
            MaxHeight = 180,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Grid.SetRow(_cardsScroller, 1);
        body.Children.Add(_cardsScroller);

        Grid.SetRow(body, 2);
        grid.Children.Add(body);

        _resizeGrip = new ResizeGrip
        {
            HorizontalAlignment = WpfHorizontalAlignment.Right,
            VerticalAlignment = WpfVerticalAlignment.Bottom,
            Width = 16,
            Height = 16,
            Opacity = 0.55
        };
        Grid.SetRow(_resizeGrip, 3);
        grid.Children.Add(_resizeGrip);

        _root.Child = grid;
        Content = _root;

        ContextMenu = BuildContextMenu();

        var pasteCommand = new RoutedCommand("PasteClipboardMedia", typeof(StickyNoteWindow));
        CommandBindings.Add(new CommandBinding(pasteCommand, (_, _) => PasteFromClipboard()));
        InputBindings.Add(new KeyBinding(pasteCommand, new KeyGesture(Key.V, ModifierKeys.Control)));

        MouseDoubleClick += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.Left && !_note.IsEditMode)
            {
                SetEditMode(true);
                e.Handled = true;
            }
        };

        PreviewMouseDown += OnWindowPreviewMouseDown;
        MouseLeftButtonDown += OnStickyMouseLeftButtonDown;
        MouseMove += OnStickyMouseMove;
        MouseLeftButtonUp += OnStickyMouseLeftButtonUp;

        Drop += OnDrop;
        DragOver += OnDragOver;
        LocationChanged += (_, _) => MarkChanged();
        SizeChanged += (_, _) => MarkChanged();
        Closing += (_, _) => FlushToModel();
        Deactivated += (_, _) =>
        {
            if (_note.IsEditMode && ContextMenu?.IsOpen != true)
            {
                FlushToModel();
                SetEditMode(false, focusEditor: false);
            }

            StopInlinePreview();
        };

        ApplyNoteTextStyle();
        UpdateTimestampLabel();
        RenderCards();
        SetEditMode(_note.IsEditMode, focusEditor: false);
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

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_inlinePreviewBlockId is null)
        {
            return;
        }

        if (IsMouseInsideInlineCard(e.OriginalSource as DependencyObject))
        {
            return;
        }

        StopInlinePreview(defer: true);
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

        _inlinePreviewBlockId = null;

        if (defer)
        {
            Dispatcher.BeginInvoke(new Action(RenderCards));
        }
        else
        {
            RenderCards();
        }
    }

    private void OnStickyMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_note.IsEditMode || e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        _dragStart = e.GetPosition(this);
        _dragCandidate = true;
        _dragMoved = false;
    }

    private void OnStickyMouseMove(object sender, MouseEventArgs e)
    {
        if (_note.IsEditMode || !_dragCandidate || e.LeftButton != MouseButtonState.Pressed)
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

        var editButton = MakeHeaderButton("✎", "編集/閲覧を切り替えます");
        editButton.Click += (_, _) => SetEditMode(!_note.IsEditMode);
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
        return new WpfButton
        {
            Content = text,
            Width = 28,
            Height = 22,
            Margin = new Thickness(3, 0, 0, 0),
            Padding = new Thickness(0),
            ToolTip = tooltip,
            Background = new SolidColorBrush(WpfColor.FromArgb(40, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(80, 60, 50, 25))
        };
    }

    private WpfContextMenu BuildContextMenu()
    {
        var menu = new WpfContextMenu();

        var edit = new WpfMenuItem { Header = "編集する" };
        edit.Click += (_, _) => SetEditMode(true);
        menu.Items.Add(edit);

        var finishEdit = new WpfMenuItem { Header = "編集終了" };
        finishEdit.Click += (_, _) => SetEditMode(false);
        menu.Items.Add(finishEdit);

        var paste = new WpfMenuItem { Header = "クリップボードから貼り付け" };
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

        var colors = new WpfMenuItem { Header = "付箋の色" };
        AddColorItem(colors, "黄色", "#FFFFF3A3");
        AddColorItem(colors, "ライトグリーン", "#FFE7F7D6");
        AddColorItem(colors, "ライトブルー", "#FFDCEEFF");
        AddColorItem(colors, "ピンク", "#FFFFDDEC");
        AddColorItem(colors, "ラベンダー", "#FFEDE4FF");
        AddColorItem(colors, "ピーチ", "#FFFFE1D6");
        AddColorItem(colors, "ミント", "#FFEAF7F2");
        colors.Items.Add(new WpfSeparator());
        var otherNoteColor = new WpfMenuItem { Header = "その他の色..." };
        otherNoteColor.Click += (_, _) =>
        {
            var picked = PickColor(_note.Color);
            if (picked is not null)
            {
                _note.Color = picked;
                UpdateVisualMode();
                MarkChanged();
            }
        };
        colors.Items.Add(otherNoteColor);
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
        AddFontColorItem(colorMenu, "黒", "#FF262219");
        AddFontColorItem(colorMenu, "濃紺", "#FF1B2A5B");
        AddFontColorItem(colorMenu, "濃茶", "#FF4A2D18");
        AddFontColorItem(colorMenu, "赤", "#FF8A1F1F");
        AddFontColorItem(colorMenu, "緑", "#FF1F6B38");
        AddFontColorItem(colorMenu, "白", "#FFFFFFFF");
        colorMenu.Items.Add(new WpfSeparator());
        var otherFontColor = new WpfMenuItem { Header = "その他の色..." };
        otherFontColor.Click += (_, _) =>
        {
            var picked = PickColor(_note.FontColor);
            if (picked is not null)
            {
                _note.FontColor = picked;
                ApplyNoteTextStyle();
                MarkChanged();
            }
        };
        colorMenu.Items.Add(otherFontColor);
        fontMenu.Items.Add(colorMenu);

        menu.Items.Add(fontMenu);

        menu.Items.Add(new WpfSeparator());

        var openFolder = new WpfMenuItem { Header = "添付元を開く" };
        openFolder.Click += (_, _) => OpenAllExistingSources();
        menu.Items.Add(openFolder);

        menu.Items.Add(new WpfSeparator());

        var hide = new WpfMenuItem { Header = "付箋を非表示" };
        hide.Click += (_, _) => Hide();
        menu.Items.Add(hide);

        menu.Items.Add(new WpfSeparator());

        var delete = new WpfMenuItem { Header = "この付箋を削除" };
        delete.Click += (_, _) => NoteDeleteRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(delete);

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

    private void AddColorItem(WpfMenuItem parent, string label, string color)
    {
        var item = new WpfMenuItem { Header = label };
        item.Click += (_, _) =>
        {
            _note.Color = color;
            UpdateVisualMode();
            MarkChanged();
        };
        parent.Items.Add(item);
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

    private void AddFontColorItem(WpfMenuItem parent, string label, string color)
    {
        var item = new WpfMenuItem { Header = label };
        item.Click += (_, _) =>
        {
            _note.FontColor = color;
            ApplyNoteTextStyle();
            MarkChanged();
        };
        parent.Items.Add(item);
    }

    private void UpdateTimestampLabel()
    {
        var stamp = _note.UpdatedAt.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        if (_note.IsEditMode)
        {
            _timestampLabel.Text = "更新: " + stamp;
            _timestampLabel.FontSize = 13;
            _timestampLabel.FontWeight = FontWeights.SemiBold;
            _timestampLabel.Opacity = 0.90;
            _timestampLabel.Margin = new Thickness(2, 0, 2, 6);
        }
        else
        {
            _timestampLabel.Text = stamp;
            _timestampLabel.FontSize = 9;
            _timestampLabel.FontWeight = FontWeights.Normal;
            _timestampLabel.Opacity = 0.48;
            _timestampLabel.Margin = new Thickness(2, 0, 2, 2);
        }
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

    private void SetEditMode(bool edit, bool focusEditor = true)
    {
        _note.IsEditMode = edit;
        _viewer.Visibility = edit ? WpfVisibility.Collapsed : WpfVisibility.Visible;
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

        _header.Visibility = edit ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _resizeGrip.Visibility = edit ? WpfVisibility.Visible : WpfVisibility.Collapsed;
        _textRow.Height = edit ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        _cardsRow.Height = GridLength.Auto;
        ResizeMode = edit ? WpfResizeMode.CanResizeWithGrip : WpfResizeMode.NoResize;

        _root.BorderThickness = edit ? new Thickness(2) : new Thickness(0);
        _root.BorderBrush = edit
            ? new SolidColorBrush(WpfColor.FromArgb(210, 92, 82, 255))
            : WpfBrushes.Transparent;
        _root.Padding = edit ? new Thickness(8) : new Thickness(10);
        _root.Background = MakeBrush(_note.Color, edit ? (byte)245 : (byte)185);
        _root.Effect = edit
            ? new DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 4,
                Opacity = 0.28,
                Color = WpfColor.FromRgb(30, 26, 18)
            }
            : null;

        _cardsPanel.Margin = edit ? new Thickness(0, 4, 0, 0) : new Thickness(0, 0, 0, 0);
        _cardsScroller.MaxHeight = edit ? 180 : EstimateCardsHeight() + 20;
        _cardsScroller.VerticalScrollBarVisibility = edit ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        RenderCards();
        AdjustViewHeightToMedia();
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
        }
        catch
        {
            _viewer.FontFamily = new FontFamily("Yu Gothic UI");
            _editor.FontFamily = new FontFamily("Yu Gothic UI");
        }

        _viewer.FontSize = fontSize;
        _editor.FontSize = fontSize;
        _viewer.Foreground = MakeBrush(fontColor, 255);
        _editor.Foreground = MakeBrush(fontColor, 255);
    }

    private void OnDragOver(object sender, WpfDragEventArgs e)
    {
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
        if (_suppressInternalMediaDrop)
        {
            e.Handled = true;
            return;
        }

        var added = false;
        if (e.Data.GetDataPresent(WpfDataFormats.FileDrop))
        {
            var files = (string[]?)e.Data.GetData(WpfDataFormats.FileDrop);
            if (files is not null)
            {
                foreach (var path in files.Where(File.Exists))
                {
                    var storedPath = CopyMediaSafely(path);
                    _note.Blocks.Add(CreateBlockFromFile(storedPath, path));
                    added = true;
                }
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

        if (added)
        {
            RenderCards();
            MarkChanged();
        }
    }

    private void PasteFromClipboard()
    {
        var added = false;

        try
        {
            if (WpfClipboard.ContainsFileDropList())
            {
                var files = WpfClipboard.GetFileDropList();
                foreach (var path in files.Cast<string>().Where(File.Exists))
                {
                    var storedPath = CopyMediaSafely(path);
                    _note.Blocks.Add(CreateBlockFromFile(storedPath, path));
                    added = true;
                }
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

        if (added)
        {
            RenderCards();
            MarkChanged();
        }
    }

    private bool AddTextOrPathFromClipboardLikeData(string text)
    {
        var added = false;
        var lines = text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim().Trim('"'))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();

        if (lines.Count > 0 && lines.All(MediaStorageService.LooksLikeLocalFilePath))
        {
            foreach (var path in lines)
            {
                var storedPath = CopyMediaSafely(path);
                _note.Blocks.Add(CreateBlockFromFile(storedPath, path));
                added = true;
            }

            return added;
        }

        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeFile))
        {
            if (uri.IsFile && File.Exists(uri.LocalPath))
            {
                var storedPath = CopyMediaSafely(uri.LocalPath);
                _note.Blocks.Add(CreateBlockFromFile(storedPath, uri.LocalPath));
            }
            else
            {
                _note.Blocks.Add(new NoteBlock { Type = NoteBlockType.Url, Source = text, Title = text });
            }

            return true;
        }

        _note.Text = string.IsNullOrWhiteSpace(_note.Text) ? text : _note.Text + Environment.NewLine + text;
        _suppressChange = true;
        _editor.Text = _note.Text;
        _viewer.Text = _note.Text;
        _suppressChange = false;
        return true;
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
            Title = Path.GetFileName(displaySource)
        };
    }

    private void RenderCards()
    {
        _cardsPanel.Children.Clear();
        _cardsPanel.Margin = _note.IsEditMode ? new Thickness(0, 4, 0, 0) : new Thickness(0, 0, 0, 0);
        _cardsScroller.MaxHeight = _note.IsEditMode ? 180 : EstimateCardsHeight() + 20;
        _cardsScroller.VerticalScrollBarVisibility = _note.IsEditMode ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;

        foreach (var block in _note.Blocks.ToList())
        {
            _cardsPanel.Children.Add(BuildCard(block));
        }

        AdjustViewHeightToMedia();
    }

    private double EstimateCardsHeight()
    {
        if (_note.Blocks.Count == 0)
        {
            return 0;
        }

        var total = 0.0;
        foreach (var block in _note.Blocks)
        {
            total += EstimateBlockHeight(block);
        }

        return total + Math.Max(0, _note.Blocks.Count - 1) * 4;
    }

    private double EstimateBlockHeight(NoteBlock block)
    {
        var inline = _inlinePreviewBlockId == block.Id;
        return block.Type switch
        {
            NoteBlockType.Image => 258,
            NoteBlockType.Video => inline ? 268 : 214,
            NoteBlockType.Audio => inline ? 240 : 202,
            NoteBlockType.Url => 68,
            NoteBlockType.File => 68,
            _ => 68
        };
    }

    private double EstimateTextHeight()
    {
        if (string.IsNullOrWhiteSpace(_note.Text))
        {
            return 8;
        }

        var lines = _note.Text.Replace("\r\n", "\n").Split('\n').Length;
        var size = _note.FontSize is >= 8 and <= 72 ? _note.FontSize : 15;
        return Math.Min(260, Math.Max(26, lines * size * 1.45 + 12));
    }

    private void AdjustViewHeightToMedia()
    {
        if (_note.IsEditMode)
        {
            return;
        }

        var target = 26 + EstimateTextHeight() + EstimateCardsHeight() + 42;
        if (_note.Blocks.Count == 0)
        {
            target = Math.Max(160, target + 70);
        }

        var maxHeight = Math.Max(240, SystemParameters.WorkArea.Height - 80);
        target = Math.Min(maxHeight, Math.Max(MinHeight, target));

        if (Math.Abs(Height - target) > 8)
        {
            Height = target;
        }
    }

    private static string GetPreferredExistingSource(NoteBlock block)
    {
        if (!string.IsNullOrWhiteSpace(block.OriginalSource) && File.Exists(block.OriginalSource))
        {
            return block.OriginalSource;
        }

        if (File.Exists(block.Source))
        {
            return block.Source;
        }

        if (!string.IsNullOrWhiteSpace(block.OriginalSource))
        {
            return block.OriginalSource;
        }

        return block.Source;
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

    private UIElement BuildCard(NoteBlock block)
    {
        var border = new Border
        {
            Margin = _note.IsEditMode ? new Thickness(0, 4, 0, 0) : new Thickness(0, 2, 0, 0),
            Padding = _note.IsEditMode ? new Thickness(7) : new Thickness(6),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(WpfColor.FromArgb(70, 60, 50, 30)),
            Background = new SolidColorBrush(WpfColor.FromArgb(_note.IsEditMode ? (byte)72 : (byte)52, 255, 255, 255)),
            ContextMenu = BuildBlockContextMenu(block),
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

        var textPanel = new StackPanel { Orientation = WpfOrientation.Vertical };
        textPanel.Children.Add(new TextBlock
        {
            Text = title,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = new SolidColorBrush(WpfColor.FromRgb(35, 30, 22))
        });
        textPanel.Children.Add(new TextBlock
        {
            Text = displaySource,
            FontSize = 10,
            Opacity = 0.7,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = new SolidColorBrush(WpfColor.FromRgb(35, 30, 22)),
            Margin = new Thickness(0, 0, 0, 2)
        });

        var inline = _inlinePreviewBlockId == block.Id;

        if (block.Type == NoteBlockType.Image && File.Exists(block.Source))
        {
            var image = CreateImageCardPreview(block.Source);
            if (image is not null)
            {
                textPanel.Children.Add(image);
            }
        }
        else if (block.Type == NoteBlockType.Video)
        {
            textPanel.Children.Add(CreateVideoCardPreview(block.Source, inline));
        }
        else if (block.Type == NoteBlockType.Audio)
        {
            textPanel.Children.Add(CreateAudioCardPreview(block.Source, inline));
        }

        Grid.SetColumn(textPanel, 0);
        grid.Children.Add(textPanel);

        border.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _dragStart = e.GetPosition(this);
            _dragBlock = block;
            _dragMoved = false;
        };

        border.PreviewMouseMove += (_, e) =>
        {
            if (_dragBlock != block || e.LeftButton != MouseButtonState.Pressed)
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
            if (!_dragMoved)
            {
                TryOpenPreview(block);
                e.Handled = true;
            }

            _dragMoved = false;
            _dragBlock = null;
        };

        border.Child = grid;
        return border;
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

        var remove = new WpfMenuItem { Header = "メディアを削除" };
        remove.Click += (_, _) =>
        {
            _note.Blocks.Remove(block);
            RenderCards();
            MarkChanged();
        };
        menu.Items.Add(remove);

        return menu;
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
        if (block.Type == NoteBlockType.Image ||
            block.Type == NoteBlockType.Video ||
            block.Type == NoteBlockType.Audio)
        {
            _inlinePreviewBlockId = _inlinePreviewBlockId == block.Id ? null : block.Id;
            RenderCards();
            return;
        }

        if (TryStartExternalPreview(block.Source))
        {
            return;
        }

        OpenSource(GetPreferredExistingSource(block));
    }

    private static UIElement? CreateImageCardPreview(string path)
    {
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
            bi.DecodePixelWidth = 420;
            bi.EndInit();
            bi.Freeze();

            var root = new Grid
            {
                Width = 360,
                MinHeight = 120,
                MaxHeight = 220,
                Margin = new Thickness(0, 4, 0, 0),
                ClipToBounds = true
            };

            root.Children.Add(new Border
            {
                Background = new SolidColorBrush(WpfColor.FromArgb(35, 0, 0, 0)),
                CornerRadius = new CornerRadius(4),
                Child = new WpfImage
                {
                    Source = bi,
                    MaxHeight = 220,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = WpfHorizontalAlignment.Center,
                    VerticalAlignment = WpfVerticalAlignment.Center
                }
            });

            root.Children.Add(CreateBadge("🎨", WpfColor.FromArgb(230, 255, 255, 255), WpfColor.FromArgb(230, 25, 25, 25)));
            return root;
        }
        catch
        {
            return CreateMissingMediaPanel("画像を表示できません", "🎨", blackBadgeText: true);
        }
    }

    private static UIElement CreateVideoCardPreview(string source, bool inlinePreview)
    {
        const double previewWidth = 360;
        var previewHeight = inlinePreview ? 205.0 : 150.0;

        var root = new Border
        {
            Width = previewWidth,
            Height = previewHeight,
            Margin = new Thickness(0, 4, 0, 0),
            CornerRadius = new CornerRadius(5),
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

        if (inlinePreview && File.Exists(source))
        {
            var media = CreateInlineMediaElement(source, isAudioOnly: false);
            media.MediaEnded += (_, _) =>
            {
                ResetVideoThumbnail(center, source);
            };
            media.MediaFailed += (_, _) =>
            {
                center.Children.Clear();
                center.Children.Add(CreateVideoThumbnailLayer(source));
                center.Children.Add(CreateInlineMessage("この動画はWPF標準プレイヤーで再生できません"));
                AddVideoThumbnailOverlays(center, source, showPlay: true);
            };
            center.Children.Add(media);
        }
        else
        {
            center.Children.Add(CreateVideoThumbnailLayer(source));
        }

        AddVideoThumbnailOverlays(center, source, showPlay: !inlinePreview);

        Grid.SetColumn(center, 1);
        grid.Children.Add(center);

        var right = CreateFilmStrip(previewHeight);
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);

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

    private static UIElement CreateAudioCardPreview(string source, bool inlinePreview)
    {
        var root = new Border
        {
            Width = 360,
            Height = inlinePreview ? 170 : 132,
            Margin = new Thickness(0, 4, 0, 0),
            CornerRadius = new CornerRadius(5),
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

        if (inlinePreview && File.Exists(source))
        {
            var media = CreateInlineMediaElement(source, isAudioOnly: true);
            media.MediaFailed += (_, _) =>
            {
                grid.Children.Add(CreateInlineMessage("この音声は再生できません"));
            };
            grid.Children.Add(media);
        }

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
            Width = 360,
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
        var panel = new StackPanel
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(16, 17, 19)),
            VerticalAlignment = WpfVerticalAlignment.Stretch
        };

        var holeCount = Math.Max(5, (int)Math.Floor(height / 24.0));
        for (var i = 0; i < holeCount; i++)
        {
            panel.Children.Add(new Border
            {
                Width = 8,
                Height = 8,
                Margin = new Thickness(6, 7, 6, 4),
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
                Text = text,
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
        catch
        {
            // v0.1では開けないソースは無視。後続で通知UIを追加する。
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
