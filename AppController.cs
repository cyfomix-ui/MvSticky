using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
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
using MvSticky.Services;
using MvSticky.Windows;
using WpfVisualTreeHelper = System.Windows.Media.VisualTreeHelper;
using WpfWindow = System.Windows.Window;
using WpfPoint = System.Windows.Point;
using WpfApplication = System.Windows.Application;
using WpfMessageBox = System.Windows.MessageBox;
using WpfMessageBoxButton = System.Windows.MessageBoxButton;
using WpfMessageBoxImage = System.Windows.MessageBoxImage;
using WpfMessageBoxResult = System.Windows.MessageBoxResult;
using WinFormsContextMenuStrip = System.Windows.Forms.ContextMenuStrip;
using WinFormsControl = System.Windows.Forms.Control;
using WinFormsNotifyIcon = System.Windows.Forms.NotifyIcon;
using WinFormsScreen = System.Windows.Forms.Screen;
using WinFormsSystemInformation = System.Windows.Forms.SystemInformation;
using WinFormsToolStripSeparator = System.Windows.Forms.ToolStripSeparator;

namespace MvSticky;

public sealed class AppController : IDisposable
{
    private static readonly string[] PastelPalette =
    {
        "#FFFFF3A3", // yellow
        "#FFE7F7D6", // green
        "#FFDCEEFF", // blue
        "#FFFFDDEC", // pink
        "#FFEDE4FF", // lavender
        "#FFFFE1D6", // peach
        "#FFEAF7F2", // mint
        "#FFFFF8D6"  // cream
    };

    private readonly NoteStore _store = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly ObservableCollection<StickyNote> _notes = new();
    private readonly Dictionary<Guid, StickyNoteWindow> _windows = new();
    private readonly WinFormsNotifyIcon _trayIcon;
    private AppSettings _settings;
    private bool _isExiting;

    public AppController(bool suppressWelcomeNote = false)
    {
        _settings = _settingsStore.Load();
        _trayIcon = CreateTrayIcon();
        LoadNotes(createWelcomeNote: !suppressWelcomeNote);
    }

    public void CreateNoteNearCursor()
    {
        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        CreateNoteAt(dip.X + 14, dip.Y + 14, startInEditMode: true);
    }

    public void CreateNoteAboveTrayIcon()
    {
        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        var width = SafeNoteWidth();
        var height = SafeNoteHeight();
        CreateNoteAt(dip.X - width + 42, dip.Y - height - 48, startInEditMode: true);
    }

    private void CreateNoteAt(double left, double top, bool startInEditMode)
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
            IsEditMode = startInEditMode,
            Text = ""
        };

        _notes.Add(note);
        ShowNote(note);
        Save();
    }

    public void ShowAllNotes()
    {
        foreach (var note in _notes)
        {
            ShowNote(note);
        }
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

    private WinFormsNotifyIcon CreateTrayIcon()
    {
        var menu = new WinFormsContextMenuStrip();
        menu.Items.Add("新規付箋", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(CreateNoteAboveTrayIcon));
        menu.Items.Add("全付箋を表示", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(ShowAllNotes));
        menu.Items.Add("メインモニタに移動", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(MoveAllNotesToPrimaryMonitor));
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add("デスクトップ右クリックに『新規付箋』を追加", null, (_, _) =>
        {
            try
            {
                ShellContextMenuService.RegisterDesktopMenu();
                WpfMessageBox.Show("デスクトップ/フォルダ背景の右クリックメニューに『MvSticky 新規付箋』を追加しました。\n\nWin11では『その他のオプションを確認』側に表示される場合があります。", "MvSticky");
            }
            catch (Exception ex)
            {
                WpfMessageBox.Show($"登録に失敗しました。\n{ex.Message}", "MvSticky");
            }
        });
        menu.Items.Add("デスクトップ右クリックから削除", null, (_, _) =>
        {
            ShellContextMenuService.UnregisterDesktopMenu();
            WpfMessageBox.Show("デスクトップ右クリックメニューから削除しました。", "MvSticky");
        });
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add("保存フォルダを開く", null, (_, _) => Process.Start("explorer.exe", _store.DataDirectory));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add("MvStickyについて", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenAbout));
        menu.Items.Add("設定", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenSettings));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add("終了", null, (_, _) => Exit());

        var icon = new WinFormsNotifyIcon
        {
            Text = "MvSticky",
            Icon = LoadTrayIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };
        icon.DoubleClick += (_, _) => WpfApplication.Current.Dispatcher.Invoke(CreateNoteAboveTrayIcon);
        return icon;
    }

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

    private void OpenAbout()
    {
        var window = new AboutWindow();
        var owner = WpfApplication.Current.Windows.OfType<WpfWindow>().FirstOrDefault(w => w.IsVisible && w is not AboutWindow);
        if (owner is not null)
        {
            window.Owner = owner;
        }

        window.ShowDialog();
    }

    private void OpenSettings()
    {
        var window = new SettingsWindow(_settings);
        var owner = WpfApplication.Current.Windows.OfType<WpfWindow>().FirstOrDefault(w => w.IsVisible && w is not SettingsWindow);
        if (owner is not null)
        {
            window.Owner = owner;
        }

        if (window.ShowDialog() == true)
        {
            _settingsStore.Save(_settings);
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
        var loaded = _store.Load();
        if (loaded.Count == 0 && createWelcomeNote)
        {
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
                Text = "MvSticky v0.1\n\nダブルクリックで編集\n画像/URL/MP3/MP4をDropできます。",
                IsEditMode = false
            };
            loaded.Add(first);
        }

        foreach (var note in loaded)
        {
            ApplyMissingDefaults(note);
            _notes.Add(note);
            ShowNote(note);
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

        var window = new StickyNoteWindow(note);
        window.NoteChanged += (_, _) => Save();
        window.NoteDeleteRequested += (_, _) => DeleteNote(note.Id);
        window.Closed += (_, _) =>
        {
            _windows.Remove(note.Id);
            if (!_isExiting)
            {
                Save();
            }
        };
        _windows[note.Id] = window;
        window.Show();
        window.PlaceBehindNormalWindows();
    }

    private void DeleteNote(Guid noteId)
    {
        if (!_windows.TryGetValue(noteId, out var window)) return;
        var result = WpfMessageBox.Show("この付箋を削除しますか？", "MvSticky", WpfMessageBoxButton.YesNo, WpfMessageBoxImage.Question);
        if (result != WpfMessageBoxResult.Yes) return;

        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is not null)
        {
            _notes.Remove(note);
        }

        _windows.Remove(noteId);
        window.Close();
        Save();
    }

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
        if (note.Width <= 0) note.Width = SafeNoteWidth();
        if (note.Height <= 0) note.Height = SafeNoteHeight();
        if (string.IsNullOrWhiteSpace(note.Color)) note.Color = GetNextPastelColor();
        if (string.IsNullOrWhiteSpace(note.FontFamily)) note.FontFamily = SafeFontFamily(_settings.DefaultFontFamily);
        if (note.FontSize <= 0) note.FontSize = SafeFontSize(_settings.DefaultFontSize);
        if (string.IsNullOrWhiteSpace(note.FontColor)) note.FontColor = SafeFontColor(_settings.DefaultFontColor);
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

    private void Save()
    {
        foreach (var win in _windows.Values)
        {
            win.FlushToModel();
        }
        _store.Save(_notes);
    }

    private void Exit()
    {
        _isExiting = true;
        Save();
        foreach (var win in _windows.Values.ToList())
        {
            win.Close();
        }
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        WpfApplication.Current.Shutdown();
    }

    public void Dispose()
    {
        if (!_isExiting)
        {
            Save();
        }
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
    }
}
