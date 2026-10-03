using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class GroupTrayWindow : Window
{
    private static readonly IntPtr HwndBottom = new(1);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private readonly TextBlock _title;
    private readonly RowDefinition _titleRow;
    public double TitleBarHeight => _titleRow.Height.Value;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr handle, IntPtr after, int x, int y, int width, int height, uint flags);

    public Guid TrayId { get; }
    public event Action<Guid>? DragStarted;
    public event Action<Guid>? DragCompleted;
    public event Action<Guid>? RenameRequested;
    public event Action<Guid, int, bool>? TitleAppearanceChangeRequested;
    public event Action<Guid>? DeleteRequested;

    public GroupTrayWindow(Guid trayId, string title)
    {
        TrayId = trayId;
        Title = title;
        Width = 280;
        Height = 180;
        MinWidth = 180;
        MinHeight = 100;
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;

        var frame = new Border
        {
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1.5),
            BorderBrush = new SolidColorBrush(Color.FromArgb(125, 130, 175, 225)),
            Background = new SolidColorBrush(Color.FromArgb(19, 120, 160, 215))
        };
        var grid = new Grid();
        _titleRow = new RowDefinition { Height = new GridLength(34) };
        grid.RowDefinitions.Add(_titleRow);
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var header = new Border
        {
            CornerRadius = new CornerRadius(15, 15, 0, 0),
            Background = new SolidColorBrush(Color.FromArgb(80, 55, 78, 112)),
            Padding = new Thickness(12, 5, 12, 5),
            Cursor = Cursors.SizeAll,
            ToolTip = UiText.T("Ctrl+クリックで名前変更。ホイールで文字サイズ、Shift+ホイールで文字色を変更。ドラッグで付箋をまとめて移動。", "Ctrl+click to rename. Wheel changes title size; Shift+wheel changes title color. Drag to move notes together.")
        };
        _title = new TextBlock
        {
            Text = title,
            FontWeight = FontWeights.SemiBold,
            FontSize = 14,
            Foreground = Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Child = _title;
        header.MouseLeftButtonDown += (_, e) =>
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 || e.ClickCount >= 2)
            {
                e.Handled = true;
                RenameRequested?.Invoke(TrayId);
                return;
            }
            DragStarted?.Invoke(TrayId);
            try { DragMove(); }
            catch (InvalidOperationException) { }
            finally { DragCompleted?.Invoke(TrayId); }
            e.Handled = true;
        };
        header.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            TitleAppearanceChangeRequested?.Invoke(TrayId, e.Delta,
                (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
        };
        var menu = new ContextMenu();
        var rename = new MenuItem { Header = UiText.T("タイトルを変更", "Rename tray") };
        rename.Click += (_, _) => RenameRequested?.Invoke(TrayId);
        var delete = new MenuItem { Header = UiText.T("グループトレイを解除", "Remove group tray") };
        delete.Click += (_, _) => DeleteRequested?.Invoke(TrayId);
        menu.Items.Add(rename);
        menu.Items.Add(delete);
        header.ContextMenu = menu;
        grid.Children.Add(header);
        frame.Child = grid;
        Content = frame;
        SourceInitialized += (_, _) => SendBehindNotes();
    }

    public void SetTrayTitle(string title)
    {
        Title = title;
        _title.Text = title;
    }

    public void SetTitleAppearance(double fontSize, string fontColor)
    {
        _title.FontSize = double.IsFinite(fontSize) ? Math.Clamp(fontSize, 8, 86) : 14;
        try { _title.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fontColor)); }
        catch (Exception ex) when (ex is FormatException or ArgumentException or NotSupportedException)
        {
            _title.Foreground = Brushes.White;
        }
        _titleRow.Height = new GridLength(Math.Max(34, Math.Ceiling(_title.FontSize * 1.5) + 10));
    }

    public void SetTrayBounds(Rect bounds)
    {
        Left = bounds.Left;
        Top = bounds.Top;
        Width = Math.Max(MinWidth, bounds.Width);
        Height = Math.Max(MinHeight, bounds.Height);
    }

    public void SendBehindNotes()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
            SetWindowPos(handle, HwndBottom, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
    }
}
