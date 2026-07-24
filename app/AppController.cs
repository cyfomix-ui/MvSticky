using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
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
using WinFormsTimer = System.Windows.Forms.Timer;
using WinFormsToolStripSeparator = System.Windows.Forms.ToolStripSeparator;

namespace MvSticky;

public sealed class AppController : IDisposable
{
    private static readonly string[] PastelPalette =
    {
        "#FFFFF6A8", // bright yellow
        "#FFD8FFB8", // bright green
        "#FFCDEBFF", // bright blue
        "#FFFFD1EA", // bright pink
        "#FFE7D5FF", // bright lavender
        "#FFFFD8B8", // bright peach
        "#FFCFFFF1", // bright mint
        "#FFFFF1C6"  // bright cream
    };

    private readonly NoteStore _store = new();
    private readonly DeletedNoteStore _deletedNoteStore = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly ExternalBackupService _externalBackupService = new();
    private readonly ObservableCollection<StickyNote> _notes = new();
    private readonly Dictionary<Guid, StickyNoteWindow> _windows = new();
    private readonly WinFormsNotifyIcon _trayIcon;
    private WinFormsTimer? _traySingleClickTimer;
    private AppSettings _settings;
    private bool _isExiting;
    private IntPtr _mouseHookHandle = IntPtr.Zero;
    private LowLevelMouseProc? _mouseProc;
    private int _desktopClickCount;
    private DateTime _lastDesktopClickAt = DateTime.MinValue;
    private DrawingPoint _lastDesktopClickPoint = DrawingPoint.Empty;
    private WinFormsContextMenuStrip? _desktopQuickMenu;
    private NotePaletteWindow? _notePaletteWindow;
    private NoteMiniPreviewWindow? _noteMiniPreviewWindow;
    private Guid? _paletteHoveredNoteId;
    private readonly System.Windows.Threading.DispatcherTimer _saveDebounceTimer = new() { Interval = TimeSpan.FromMilliseconds(750) };
    private readonly System.Windows.Threading.DispatcherTimer _periodicSaveTimer = new() { Interval = TimeSpan.FromMinutes(2) };
    private bool _saveDirty;
    private bool _saveInProgress;
    private bool _saveAgain;
    private bool _saveErrorShown;

    private const int WhMouseLl = 14;
    private const int WmLButtonDown = 0x0201;
    private const int GaRoot = 2;

    private enum DeleteNoteChoice
    {
        Cancel,
        DeleteToHistory,
        DeleteForever
    }

    public AppController(bool suppressWelcomeNote = false)
    {
        _settings = _settingsStore.Load();
        _trayIcon = CreateTrayIcon();
        _saveDebounceTimer.Tick += (_, _) => { _saveDebounceTimer.Stop(); SaveNow(); };
        _periodicSaveTimer.Tick += (_, _) => { if (_saveDirty) SaveNow(); };
        _periodicSaveTimer.Start();
        LoadNotes(createWelcomeNote: !suppressWelcomeNote);
        PromptForBackupDirectoryIfNeeded();
        InstallDesktopTripleClickHook();
    }

    private void PromptForBackupDirectoryIfNeeded()
    {
        if (_settings.BackupEnabled || _settings.BackupPromptSuppressed) return;
        var result = WpfMessageBox.Show(UiText.T(
            "付箋データの破損やシステムドライブ障害に備え、別ドライブへのバックアップを推奨します。バックアップ先を設定しますか？",
            "To protect against note-data corruption or system-drive failure, an external-drive backup is recommended. Configure it now?"),
            "MvSticky", WpfMessageBoxButton.YesNoCancel, WpfMessageBoxImage.Information);
        if (result == WpfMessageBoxResult.Yes)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = UiText.T("MvStickyバックアップ先を選択", "Select MvSticky backup directory"),
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true
            };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                _settings.BackupDirectory = dialog.SelectedPath;
                _settings.BackupEnabled = true;
                var sourceRoot = Path.GetPathRoot(_store.DataDirectory);
                var backupRoot = Path.GetPathRoot(dialog.SelectedPath);
                if (string.Equals(sourceRoot, backupRoot, StringComparison.OrdinalIgnoreCase))
                    WpfMessageBox.Show(UiText.T("同じドライブが選択されています。物理ディスク障害への対策には別ドライブを推奨します。", "The same drive was selected. Choose another drive to protect against physical disk failure."), "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Warning);
                _settingsStore.Save(_settings);
            }
        }
        else if (result == WpfMessageBoxResult.Cancel)
        {
            _settings.BackupPromptSuppressed = true;
            _settingsStore.Save(_settings);
        }
    }

    public void CreateNoteNearCursor()
    {
        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        CreateNoteAt(dip.X + 14, dip.Y + 14, startInEditMode: false);
    }

    public void CreateNoteAboveTrayIcon()
    {
        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        var width = SafeNoteWidth();
        var height = SafeNoteHeight();
        CreateNoteAt(dip.X - width + 42, dip.Y - height - 48, startInEditMode: false);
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

    private void PlaceAllShownNotesBehind()
    {
        foreach (var pair in _windows.ToArray())
        {
            var note = _notes.FirstOrDefault(n => n.Id == pair.Key);
            if (note is not null)
            {
                // 「全付箋を貼付け」は、常に前面指定も解除してデスクトップ寄りへ戻す。
                note.Topmost = false;
            }

            var window = pair.Value;
            if (window is null || !window.IsVisible)
            {
                continue;
            }

            try
            {
                window.Topmost = false;
                window.PlaceBehindNormalWindows();
            }
            catch
            {
                // 背面化に失敗しても、他の付箋処理は続行する。
            }
        }

        Save();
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

    private static string GetTrayTooltipText()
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

        return string.IsNullOrWhiteSpace(version) ? "MvSticky" : "MvSticky Ver " + version;
    }

    private static void ApplyDarkWinFormsMenuStyle(WinFormsContextMenuStrip menu)
    {
        UiText.ApplyToToolStrip(menu);
        menu.BackColor = DrawingColor.FromArgb(24, 24, 28);
        menu.ForeColor = DrawingColor.WhiteSmoke;
        menu.Font = new DrawingFont("Yu Gothic UI", 8.5f, DrawingFontStyle.Regular);
        menu.ShowImageMargin = false;
        menu.Renderer = new DarkToolStripRenderer();
        AttachRoundedWinFormsMenuRegion(menu);

        foreach (System.Windows.Forms.ToolStripItem item in menu.Items)
        {
            StyleDarkToolStripItem(item);
        }
    }

    private static void StyleDarkToolStripItem(System.Windows.Forms.ToolStripItem item)
    {
        item.BackColor = DrawingColor.FromArgb(24, 24, 28);
        item.ForeColor = item.Enabled ? DrawingColor.WhiteSmoke : DrawingColor.FromArgb(160, 160, 166);
        item.Font = new DrawingFont("Yu Gothic UI", 8.5f, item.Font.Bold ? DrawingFontStyle.Bold : DrawingFontStyle.Regular);
        item.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);

        if (item is System.Windows.Forms.ToolStripMenuItem menuItem)
        {
            menuItem.DropDown.BackColor = DrawingColor.FromArgb(24, 24, 28);
            menuItem.DropDown.ForeColor = DrawingColor.WhiteSmoke;
            menuItem.DropDown.Renderer = new DarkToolStripRenderer();
            AttachRoundedWinFormsMenuRegion(menuItem.DropDown);
            foreach (System.Windows.Forms.ToolStripItem child in menuItem.DropDownItems)
            {
                StyleDarkToolStripItem(child);
            }
        }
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

    private sealed class DarkToolStripRenderer : System.Windows.Forms.ToolStripProfessionalRenderer
    {
        public DarkToolStripRenderer() : base(new DarkColorTable())
        {
        }

        protected override void OnRenderMenuItemBackground(System.Windows.Forms.ToolStripItemRenderEventArgs e)
        {
            var color = e.Item.Enabled && e.Item.Selected
                ? DrawingColor.FromArgb(52, 58, 72)
                : DrawingColor.FromArgb(24, 24, 28);
            using var brush = new DrawingSolidBrush(color);
            e.Graphics.FillRectangle(brush, new System.Drawing.Rectangle(DrawingPoint.Empty, e.Item.Size));
        }

        protected override void OnRenderItemText(System.Windows.Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? DrawingColor.WhiteSmoke : DrawingColor.FromArgb(160, 160, 166);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(System.Windows.Forms.ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new DrawingPen(DrawingColor.FromArgb(78, 82, 96));
            var y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, 6, y, e.Item.Width - 6, y);
        }

        protected override void OnRenderToolStripBorder(System.Windows.Forms.ToolStripRenderEventArgs e)
        {
            using var pen = new DrawingPen(DrawingColor.FromArgb(78, 82, 96));
            var rect = new System.Drawing.Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using var path = CreateRoundedRectanglePath(rect, 8);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawPath(pen, path);
        }
    }

    private sealed class DarkColorTable : System.Windows.Forms.ProfessionalColorTable
    {
        public override DrawingColor MenuBorder => DrawingColor.FromArgb(78, 82, 96);
        public override DrawingColor MenuItemBorder => DrawingColor.FromArgb(72, 90, 130);
        public override DrawingColor MenuItemSelected => DrawingColor.FromArgb(52, 58, 72);
        public override DrawingColor MenuItemSelectedGradientBegin => DrawingColor.FromArgb(52, 58, 72);
        public override DrawingColor MenuItemSelectedGradientEnd => DrawingColor.FromArgb(52, 58, 72);
        public override DrawingColor MenuItemPressedGradientBegin => DrawingColor.FromArgb(42, 46, 58);
        public override DrawingColor MenuItemPressedGradientEnd => DrawingColor.FromArgb(42, 46, 58);
        public override DrawingColor ToolStripDropDownBackground => DrawingColor.FromArgb(24, 24, 28);
        public override DrawingColor ImageMarginGradientBegin => DrawingColor.FromArgb(24, 24, 28);
        public override DrawingColor ImageMarginGradientMiddle => DrawingColor.FromArgb(24, 24, 28);
        public override DrawingColor ImageMarginGradientEnd => DrawingColor.FromArgb(24, 24, 28);
    }

    private WinFormsNotifyIcon CreateTrayIcon()
    {
        var menu = new WinFormsContextMenuStrip();
        var versionItem = new System.Windows.Forms.ToolStripMenuItem(GetTrayTooltipText())
        {
            Enabled = false,
            CheckOnClick = false
        };
        menu.Items.Add(versionItem);
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add("付箋検索", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenSearchDialog));
        menu.Items.Add("削除付箋履歴", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenDeletedNoteHistory));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add("新規付箋", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(CreateNoteAboveTrayIcon));
        menu.Items.Add("全付箋を表示", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(ShowAllNotes));
        menu.Items.Add("全付箋を貼付け", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(PlaceAllShownNotesBehind));
        menu.Items.Add("メインモニタに移動", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(MoveAllNotesToPrimaryMonitor));
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add("デスクトップ右クリックに『新規付箋』を追加", null, (_, _) =>
        {
            try
            {
                ShellContextMenuService.RegisterDesktopMenu();
                WpfMessageBox.Show(UiText.T("デスクトップ/フォルダ背景の右クリックメニューに『MvSticky 新規付箋』を追加しました。\n\nWin11では『その他のオプションを確認』側に表示される場合があります。", "Added 'New MvSticky note' to the desktop/folder background context menu.\n\nOn Windows 11 it may appear under 'Show more options'."), "MvSticky");
            }
            catch (Exception ex)
            {
                WpfMessageBox.Show(UiText.T("登録に失敗しました。\n", "Registration failed.\n") + ex.Message, "MvSticky");
            }
        });
        menu.Items.Add("デスクトップ右クリックから削除", null, (_, _) =>
        {
            ShellContextMenuService.UnregisterDesktopMenu();
            WpfMessageBox.Show(UiText.T("デスクトップ右クリックメニューから削除しました。", "Removed it from the desktop context menu."), "MvSticky");
        });
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add("保存フォルダを開く", null, (_, _) => Process.Start("explorer.exe", _store.DataDirectory));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add("MvStickyについて", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenAbout));
        var helpMenu = new System.Windows.Forms.ToolStripMenuItem("Help");
        helpMenu.DropDownItems.Add("MvStickyでできること", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(() => OpenHelpDocument(HelpDocumentTopic.Features)));
        helpMenu.DropDownItems.Add("MvStickyの使い方", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(() => OpenHelpDocument(HelpDocumentTopic.Usage)));
        menu.Items.Add(helpMenu);
        menu.Items.Add("設定", null, (_, _) => WpfApplication.Current.Dispatcher.Invoke(OpenSettings));
        menu.Items.Add(new WinFormsToolStripSeparator());
        menu.Items.Add("終了", null, (_, _) => Exit());

        ApplyDarkWinFormsMenuStyle(menu);

        var icon = new WinFormsNotifyIcon
        {
            Text = GetTrayTooltipText(),
            Icon = LoadTrayIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };
        _traySingleClickTimer = new WinFormsTimer
        {
            Interval = Math.Max(120, WinFormsSystemInformation.DoubleClickTime + 40)
        };
        _traySingleClickTimer.Tick += (_, _) =>
        {
            _saveDebounceTimer.Stop();
        _periodicSaveTimer.Stop();
        _traySingleClickTimer?.Stop();
            WpfApplication.Current.Dispatcher.BeginInvoke(ShowNotePalette);
        };

        icon.MouseClick += (_, e) =>
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Left)
            {
                return;
            }

            // NotifyIcon はダブルクリック時にも先に MouseClick を通知するため、
            // シングルクリック処理をダブルクリック判定時間だけ保留する。
            _saveDebounceTimer.Stop();
        _periodicSaveTimer.Stop();
        _traySingleClickTimer?.Stop();
            _traySingleClickTimer?.Start();
        };
        icon.DoubleClick += (_, _) =>
        {
            // ダブルクリック時は保留中の付箋マップ表示を必ず取り消し、
            // 新規付箋だけを作成する。
            _saveDebounceTimer.Stop();
        _periodicSaveTimer.Stop();
        _traySingleClickTimer?.Stop();
            WpfApplication.Current.Dispatcher.BeginInvoke(CreateNoteAboveTrayIcon);
        };
        return icon;
    }

    private void ShowDesktopQuickMenu(int screenX, int screenY)
    {
        // 既存メニューが残っている場合も、アプリ終了やDisposeはせずメニューだけ閉じる。
        _desktopQuickMenu?.Close();

        var menu = new WinFormsContextMenuStrip
        {
            AutoClose = true
        };
        _desktopQuickMenu = menu;
        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(_desktopQuickMenu, menu))
            {
                _desktopQuickMenu = null;
            }
        };

        var titleItem = menu.Items.Add("MvSticky");
        titleItem.Enabled = false;
        titleItem.Font = new DrawingFont(titleItem.Font, DrawingFontStyle.Bold);
        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add("新規付箋", null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.Invoke(() =>
            {
                var dip = ScreenPixelsToDips(screenX, screenY);
                CreateNoteAt(dip.X, dip.Y, startInEditMode: false);
            });
        });

        menu.Items.Add(new WinFormsToolStripSeparator());

        menu.Items.Add("付箋検索", null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.Invoke(OpenSearchDialog);
        });
        menu.Items.Add("削除付箋履歴", null, (_, _) =>
        {
            WpfApplication.Current.Dispatcher.Invoke(OpenDeletedNoteHistory);
        });

        ApplyDarkWinFormsMenuStyle(menu);
        menu.Show(new DrawingPoint(screenX, screenY));
    }

    private void ShowNotePalette()
    {
        _notePaletteWindow?.Close();
        _noteMiniPreviewWindow?.Close();

        // The palette is Topmost, so capture every visible note before showing it. This also
        // keeps palette redraw/hover/resize operations independent from capture work.
        WpfApplication.Current.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
        var noteCaptures = CaptureVisibleNoteWindows();

        var window = new NotePaletteWindow(
            _notes.ToList(),
            noteCaptures,
            HighlightNoteFromPalette,
            ActivateNoteFromPalette,
            FlashNoteFromPalette,
            DeleteNoteFromPalette,
            MoveNoteFromPalette);

        PlaceWindowAboveTray(window);
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_notePaletteWindow, window))
            {
                _notePaletteWindow = null;
            }

            HighlightNoteFromPalette(null);
            _noteMiniPreviewWindow?.Close();
            _noteMiniPreviewWindow = null;
        };

        _notePaletteWindow = window;
        window.Show();
    }

    private IReadOnlyDictionary<Guid, System.Windows.Media.Imaging.BitmapSource> CaptureVisibleNoteWindows()
    {
        var captures = new Dictionary<Guid, System.Windows.Media.Imaging.BitmapSource>();

        foreach (var note in _notes)
        {
            if (!_windows.TryGetValue(note.Id, out var noteWindow)
                || !noteWindow.IsLoaded
                || !noteWindow.IsVisible
                || noteWindow.WindowState == System.Windows.WindowState.Minimized)
            {
                continue;
            }

            try
            {
                // WebView2/video surfaces are best represented by the composed screen image.
                // Plain WPF notes prefer PrintWindow so unrelated overlapping windows are avoided.
                var hasHostedOrAcceleratedContent = note.Blocks.Any(block =>
                    block.Type is NoteBlockType.Url or NoteBlockType.Video);
                var mode = hasHostedOrAcceleratedContent
                    ? NoteWindowCaptureMode.ScreenThenPrintWindow
                    : NoteWindowCaptureMode.PrintWindowThenScreen;

                var png = NoteWindowCaptureService.TryCapturePng(noteWindow, 160, 640, mode);
                var bitmap = NoteWindowCaptureService.TryCreateBitmapSource(png);
                if (bitmap is not null)
                {
                    captures[note.Id] = bitmap;
                }
            }
            catch
            {
                // One inaccessible/closing note falls back to the palette's solid marker.
            }
        }

        return captures;
    }

    private void HighlightNoteFromPalette(Guid? noteId)
    {
        if (_paletteHoveredNoteId == noteId)
        {
            return;
        }

        var previous = _paletteHoveredNoteId;
        _paletteHoveredNoteId = noteId;

        // 対象が変わったときだけ前後2枚を更新し、MouseMoveごとの全付箋再描画を避ける。
        if (previous is not null && _windows.TryGetValue(previous.Value, out var previousWindow))
        {
            previousWindow.SetPaletteHoverHighlight(false);
        }

        if (noteId is not null && _windows.TryGetValue(noteId.Value, out var currentWindow))
        {
            currentWindow.SetPaletteHoverHighlight(true);
        }
    }

    private void ActivateNoteFromPalette(Guid noteId)
    {
        BringNoteToFront(noteId);
        HighlightNoteFromPalette(null);
    }

    private void FlashNoteFromPalette(Guid noteId)
    {
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null)
        {
            return;
        }

        ShowNote(note);
        if (_windows.TryGetValue(noteId, out var window))
        {
            window.FlashPaletteHighlight(3);
        }
    }

    private void MoveNoteFromPalette(Guid noteId, double left, double top, bool commit)
    {
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null)
        {
            return;
        }

        note.Left = left;
        note.Top = top;

        // ドラッグ中はマップ側だけ軽く動かし、実ウィンドウと保存はDrop確定時だけ行う。
        // 連続保存で付箋やWebView2が重くなるのを避ける。
        if (!commit)
        {
            return;
        }

        if (_windows.TryGetValue(noteId, out var window))
        {
            window.Left = left;
            window.Top = top;
        }

        Save();
    }

    private void ShowNoteMiniPreview(StickyNote note)
    {
        if (_noteMiniPreviewWindow is null)
        {
            _noteMiniPreviewWindow = new NoteMiniPreviewWindow
            {
                ShowActivated = false
            };
            _noteMiniPreviewWindow.NoteClicked += id => FlashNoteFromPalette(id);
        }

        _noteMiniPreviewWindow.SetNote(note);
        PlaceWindowAboveTray(_noteMiniPreviewWindow);
        if (!_noteMiniPreviewWindow.IsVisible)
        {
            _noteMiniPreviewWindow.Show();
        }
    }

    private void OpenSearchDialog()
    {
        var window = new NoteSearchWindow(_notes.ToList(), BringNoteToFront, HighlightNoteFromPalette, FlashNoteFromPalette)
        {
            WindowStartupLocation = System.Windows.WindowStartupLocation.Manual
        };

        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        var pos = ClampToVirtualDesktop(dip.X + 16, dip.Y + 16, window.Width, window.Height);
        window.Left = pos.X;
        window.Top = pos.Y;

        var owner = WpfApplication.Current.Windows.OfType<WpfWindow>()
            .FirstOrDefault(w => w.IsVisible && w is not NoteSearchWindow);
        if (owner is not null)
        {
            window.Owner = owner;
        }

        window.ShowDialog();
    }

    private void OpenDeletedNoteHistory()
    {
        var window = new DeletedNoteHistoryWindow(
            _deletedNoteStore.Load(),
            RestoreDeletedNote,
            id => _deletedNoteStore.Remove(id))
        {
            WindowStartupLocation = System.Windows.WindowStartupLocation.Manual
        };

        var p = WinFormsControl.MousePosition;
        var dip = ScreenPixelsToDips(p.X, p.Y);
        var pos = ClampToVirtualDesktop(dip.X + 16, dip.Y + 16, window.Width, window.Height);
        window.Left = pos.X;
        window.Top = pos.Y;

        var owner = WpfApplication.Current.Windows.OfType<WpfWindow>()
            .FirstOrDefault(w => w.IsVisible && w is not DeletedNoteHistoryWindow);
        if (owner is not null)
        {
            window.Owner = owner;
        }

        window.ShowDialog();
    }

    private bool RestoreDeletedNote(Guid deletedEntryId)
    {
        var note = _deletedNoteStore.Restore(deletedEntryId);
        if (note is null)
        {
            return false;
        }

        if (_notes.Any(x => x.Id == note.Id))
        {
            note.Id = Guid.NewGuid();
        }

        note.Left += 28;
        note.Top += 28;
        note.UpdatedAt = DateTime.Now;
        note.IsEditMode = false;
        ApplyMissingDefaults(note);
        _notes.Add(note);
        ShowNote(note);
        Save();
        return true;
    }

    private void BringNoteToFront(Guid noteId)
    {
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null)
        {
            return;
        }

        ShowNote(note);
        if (!_windows.TryGetValue(note.Id, out var window))
        {
            return;
        }

        window.Show();
        window.WindowState = System.Windows.WindowState.Normal;
        window.Topmost = true;
        window.Activate();
        window.Focus();
        window.Topmost = note.Topmost;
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


    private static void OpenHelpDocument(HelpDocumentTopic topic)
    {
        try
        {
            HelpDocumentService.Open(topic);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(UiText.T("ヘルプを開けませんでした。\n", "Failed to open Help.\n") + ex.Message, "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
        }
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

    private void PlaceWindowAboveTray(WpfWindow window)
    {
        var p = WinFormsControl.MousePosition;
        var screen = WinFormsScreen.FromPoint(p);
        var work = screen.WorkingArea;

        var topLeft = ScreenPixelsToDips(work.Left, work.Top);
        var bottomRight = ScreenPixelsToDips(work.Right, work.Bottom);
        var cursorDip = ScreenPixelsToDips(p.X, p.Y);

        var left = cursorDip.X - window.Width + 40;
        var top = cursorDip.Y - window.Height - 16;

        var minLeft = topLeft.X + 8;
        var minTop = topLeft.Y + 8;
        var maxLeft = Math.Max(minLeft, bottomRight.X - window.Width - 8);
        var maxTop = Math.Max(minTop, bottomRight.Y - window.Height - 8);

        window.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual;
        window.Left = Math.Min(Math.Max(left, minLeft), maxLeft);
        window.Top = Math.Min(Math.Max(top, minTop), maxTop);
    }

    private void OpenSettings()
    {
        var window = new SettingsWindow(_settings);
        PlaceWindowAboveTray(window);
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
        var loadResult = _store.Load();
        var loaded = loadResult.Notes;
        if (!loadResult.IsSuccess)
        {
            var newest = loadResult.RecoveryCandidates.FirstOrDefault();
            var detail = newest is null
                ? UiText.T("利用可能な正常バックアップは見つかりませんでした。", "No valid backup was found.")
                : UiText.T($"最新バックアップ: {newest.LastWriteTime:g} / {newest.NoteCount}件", $"Latest backup: {newest.LastWriteTime:g} / {newest.NoteCount} notes");
            var result = WpfMessageBox.Show(
                UiText.T($"付箋データを読み込めませんでした。自動保存は停止しています。\n\n破損ファイル: {loadResult.SourcePath}\n{detail}\n\nはい: 最新バックアップから復元\nいいえ: 新規データとして開始\nキャンセル: 終了",
                    $"Could not load note data. Automatic saving is stopped.\n\nDamaged file: {loadResult.SourcePath}\n{detail}\n\nYes: restore latest backup\nNo: start with new data\nCancel: exit"),
                "MvSticky", WpfMessageBoxButton.YesNoCancel, WpfMessageBoxImage.Error);
            if (result == WpfMessageBoxResult.Yes && newest is not null)
            {
                if (!_store.TryRestore(newest.Path, out loaded, out var restoreError))
                {
                    WpfMessageBox.Show(restoreError, "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
                    WpfApplication.Current.Shutdown();
                    return;
                }
            }
            else if (result == WpfMessageBoxResult.No)
            {
                _store.AllowNewStore();
                loaded = new List<StickyNote>();
            }
            else
            {
                WpfApplication.Current.Shutdown();
                return;
            }
        }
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
                Text = UiText.T("MvSticky v0.3.24\n\nダブルクリックで編集\n画像/URL/MP3/MP4をDropできます。", "MvSticky v0.3.24\n\nDouble-click to edit\nYou can drop images, URLs, MP3, and MP4 files."),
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
        window.NoteChanged += (_, _) => RequestSave();
        window.NoteDeleteRequested += (_, _) => DeleteNote(note.Id);
        window.BrowserImageCopyRequested += (_, e) => CreateNoteFromBrowserCapture(e);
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

    private void CreateNoteFromBrowserCapture(BrowserImageCopyRequestedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.ImagePath) || !File.Exists(e.ImagePath))
        {
            return;
        }

        var width = Math.Min(Math.Max(e.Width, SafeNoteWidth()), 1000);
        var height = Math.Min(Math.Max(e.Height, SafeNoteHeight()), 780);
        var pos = ClampToVirtualDesktop(e.Left + 32, e.Top + 32, width, height);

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
            IsEditMode = false,
            TitleText = string.IsNullOrWhiteSpace(e.Title) ? UiText.T("ブラウザキャプチャ", "Browser capture") : e.Title,
            Text = string.IsNullOrWhiteSpace(e.SourceUrl) ? string.Empty : e.SourceUrl
        };

        note.Blocks.Add(new NoteBlock
        {
            Type = NoteBlockType.Image,
            Source = e.ImagePath,
            OriginalSource = string.Empty,
            Title = string.IsNullOrWhiteSpace(e.SourceUrl) ? Path.GetFileName(e.ImagePath) : e.SourceUrl,
            MediaWidth = Math.Max(220, width - 36),
            MediaHeight = Math.Max(160, height - 120),
            MediaFillNote = false
        });

        ApplyMissingDefaults(note);
        _notes.Add(note);
        ShowNote(note);
        Save();
    }

    private void DeleteNoteFromPalette(Guid noteId)
    {
        _noteMiniPreviewWindow?.Close();
        _noteMiniPreviewWindow = null;
        HighlightNoteFromPalette(null);
        DeleteNote(noteId);
    }


    private static DeleteNoteChoice ShowDeleteNoteDialog(WpfWindow owner)
    {
        var dialog = new WpfWindow
        {
            Title = "MvSticky",
            Width = 430,
            Height = 210,
            WindowStartupLocation = System.Windows.WindowStartupLocation.CenterOwner,
            ResizeMode = System.Windows.ResizeMode.NoResize,
            ShowInTaskbar = false,
            Owner = owner,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 30, 34))
        };

        var root = new System.Windows.Controls.Grid
        {
            Margin = new System.Windows.Thickness(16)
        };
        root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new System.Windows.GridLength(1, System.Windows.GridUnitType.Star) });
        root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = System.Windows.GridLength.Auto });

        var message = new System.Windows.Controls.TextBlock
        {
            Text = UiText.T("この付箋を削除しますか？\n通常削除なら『削除付箋履歴』から復元できます。\n『完全に削除』は履歴へ残しません。", "Delete this note?\nNormal deletion can be restored from Deleted note history.\n'Delete forever' will not keep history."),
            Foreground = System.Windows.Media.Brushes.WhiteSmoke,
            TextWrapping = System.Windows.TextWrapping.Wrap,
            FontSize = 14,
            VerticalAlignment = System.Windows.VerticalAlignment.Center
        };
        System.Windows.Controls.Grid.SetRow(message, 0);
        root.Children.Add(message);

        var buttons = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new System.Windows.Thickness(0, 14, 0, 0)
        };

        DeleteNoteChoice choice = DeleteNoteChoice.Cancel;

        System.Windows.Controls.Button MakeButton(string text, DeleteNoteChoice value, bool danger = false)
        {
            var button = new System.Windows.Controls.Button
            {
                Content = text,
                MinWidth = danger ? 112 : 88,
                Height = 32,
                Margin = new System.Windows.Thickness(8, 0, 0, 0),
                Padding = new System.Windows.Thickness(10, 2, 10, 2),
                Background = new System.Windows.Media.SolidColorBrush(danger ? System.Windows.Media.Color.FromRgb(95, 28, 34) : System.Windows.Media.Color.FromRgb(45, 48, 58)),
                Foreground = System.Windows.Media.Brushes.WhiteSmoke,
                BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(105, 110, 128))
            };
            button.Click += (_, _) =>
            {
                choice = value;
                dialog.DialogResult = true;
                dialog.Close();
            };
            return button;
        }

        buttons.Children.Add(MakeButton(UiText.T("削除", "Delete"), DeleteNoteChoice.DeleteToHistory));
        buttons.Children.Add(MakeButton(UiText.T("完全に削除", "Delete forever"), DeleteNoteChoice.DeleteForever, danger: true));
        buttons.Children.Add(MakeButton(UiText.T("キャンセル", "Cancel"), DeleteNoteChoice.Cancel));
        System.Windows.Controls.Grid.SetRow(buttons, 1);
        root.Children.Add(buttons);

        dialog.Content = root;
        dialog.ShowDialog();
        return choice;
    }

    private void DeleteNote(Guid noteId)
    {
        if (!_windows.TryGetValue(noteId, out var window)) return;
        var choice = ShowDeleteNoteDialog(window);
        if (choice == DeleteNoteChoice.Cancel) return;

        window.FlushToModel();
        var note = _notes.FirstOrDefault(n => n.Id == noteId);
        if (note is not null)
        {
            if (choice == DeleteNoteChoice.DeleteToHistory)
            {
                try
                {
                    // The confirmation dialog is already closed here, so capture the actual note before closing it.
                    var capturedPng = NoteWindowCaptureService.TryCapturePng(window);
                    _deletedNoteStore.Add(note, capturedPng);
                }
                catch
                {
                    // 履歴保存に失敗しても、削除操作自体は従来通り継続する。
                }
            }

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
        if (note.CreatedAt <= DateTime.MinValue.AddYears(1)) note.CreatedAt = note.UpdatedAt <= DateTime.MinValue.AddYears(1) ? DateTime.Now : note.UpdatedAt;
        if (note.Width <= 0) note.Width = SafeNoteWidth();
        if (note.Height <= 0) note.Height = SafeNoteHeight();
        if (string.IsNullOrWhiteSpace(note.Color)) note.Color = GetNextPastelColor();
        if (string.IsNullOrWhiteSpace(note.FontFamily)) note.FontFamily = SafeFontFamily(_settings.DefaultFontFamily);
        if (note.FontSize <= 0) note.FontSize = SafeFontSize(_settings.DefaultFontSize);
        if (string.IsNullOrWhiteSpace(note.FontColor)) note.FontColor = SafeFontColor(_settings.DefaultFontColor);
        if (note.TitleFontSize <= 0) note.TitleFontSize = note.FontSize * 1.2;
        if (string.IsNullOrWhiteSpace(note.TitleFontColor)) note.TitleFontColor = note.FontColor;
        if (note.CardFontSize <= 0) note.CardFontSize = Math.Max(11, note.FontSize * 0.92);
        if (string.IsNullOrWhiteSpace(note.CardFontColor)) note.CardFontColor = note.FontColor;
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

    private void InstallDesktopTripleClickHook()
    {
        try
        {
            _mouseProc = DesktopMouseHookCallback;
            _mouseHookHandle = SetWindowsHookEx(WhMouseLl, _mouseProc, GetModuleHandle(null), 0);
        }
        catch
        {
            _mouseHookHandle = IntPtr.Zero;
        }
    }

    private IntPtr DesktopMouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam.ToInt32() == WmLButtonDown)
        {
            try
            {
                var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                HandleDesktopLeftClick(data.pt.X, data.pt.Y);
            }
            catch
            {
                // フック内例外でアプリを落とさない。
            }
        }

        return CallNextHookEx(_mouseHookHandle, nCode, wParam, lParam);
    }

    private bool HandlePalettePreviewOutsideClick(int screenX, int screenY)
    {
        var palette = _notePaletteWindow;
        var preview = _noteMiniPreviewWindow;

        if (palette is null && preview is null)
        {
            return false;
        }

        var insidePalette = palette is not null && palette.IsVisible && IsPointInsideWindow(palette, screenX, screenY);
        var insidePreview = preview is not null && preview.IsVisible && IsPointInsideWindow(preview, screenX, screenY);

        if (palette is not null && palette.IsVisible && !insidePalette && !insidePreview)
        {
            WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                _noteMiniPreviewWindow?.Close();
                _noteMiniPreviewWindow = null;
                _notePaletteWindow?.Close();
                _notePaletteWindow = null;
                HighlightNoteFromPalette(null);
            }));

            _desktopClickCount = 0;
            return true;
        }

        if (preview is not null && preview.IsVisible && !insidePreview)
        {
            WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (ReferenceEquals(_noteMiniPreviewWindow, preview))
                {
                    preview.Close();
                    _noteMiniPreviewWindow = null;
                }
            }));

            _desktopClickCount = 0;
            return true;
        }

        return false;
    }

    private bool IsPointInsideWindow(WpfWindow window, int screenX, int screenY)
    {
        try
        {
            var p = ScreenPixelsToDips(screenX, screenY);
            return p.X >= window.Left &&
                   p.X <= window.Left + window.ActualWidth &&
                   p.Y >= window.Top &&
                   p.Y <= window.Top + window.ActualHeight;
        }
        catch
        {
            return false;
        }
    }

    private bool CloseDesktopQuickMenuIfOutside(int screenX, int screenY)
    {
        var menu = _desktopQuickMenu;
        if (menu is null || !menu.Visible)
        {
            return false;
        }

        if (menu.Bounds.Contains(screenX, screenY))
        {
            return false;
        }

        WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (ReferenceEquals(_desktopQuickMenu, menu))
            {
                menu.Close();
            }
        }));

        _desktopClickCount = 0;
        return true;
    }

    private void HandleDesktopLeftClick(int screenX, int screenY)
    {
        if (CloseDesktopQuickMenuIfOutside(screenX, screenY))
        {
            return;
        }

        if (HandlePalettePreviewOutsideClick(screenX, screenY))
        {
            return;
        }

        if (!IsDesktopPoint(screenX, screenY))
        {
            _desktopClickCount = 0;
            return;
        }

        var now = DateTime.Now;
        var dx = Math.Abs(screenX - _lastDesktopClickPoint.X);
        var dy = Math.Abs(screenY - _lastDesktopClickPoint.Y);
        var closeEnough = dx <= 8 && dy <= 8;
        var fastEnough = (now - _lastDesktopClickAt).TotalMilliseconds <= 900;

        if (closeEnough && fastEnough)
        {
            _desktopClickCount++;
        }
        else
        {
            _desktopClickCount = 1;
        }

        _lastDesktopClickAt = now;
        _lastDesktopClickPoint = new DrawingPoint(screenX, screenY);

        if (_desktopClickCount >= 3)
        {
            _desktopClickCount = 0;
            WpfApplication.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                ShowDesktopQuickMenu(screenX, screenY);
            }));
        }
    }

    private static bool IsDesktopPoint(int screenX, int screenY)
    {
        var hwnd = WindowFromPoint(new NativePoint { X = screenX, Y = screenY });
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        var root = GetAncestor(hwnd, GaRoot);
        var rootClass = GetWindowClassName(root == IntPtr.Zero ? hwnd : root);
        return string.Equals(rootClass, "Progman", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(rootClass, "WorkerW", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetWindowClassName(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        return GetClassName(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : string.Empty;
    }

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public NativePoint pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(NativePoint point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, int gaFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    private void RequestSave()
    {
        _saveDirty = true;
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    private void Save()
    {
        _saveDirty = true;
        SaveNow();
    }

    private void SaveNow()
    {
        if (_store.IsSavingBlocked) return;
        if (_saveInProgress) { _saveAgain = true; return; }
        _saveInProgress = true;
        try
        {
            do
            {
                _saveAgain = false;
                foreach (var win in _windows.Values) win.FlushToModel();
                _store.Save(_notes);
                try
                {
                    _externalBackupService.Backup(_settings, _store.DataDirectory, _notes.ToList(), createHistory: true);
                    if (_settings.BackupEnabled)
                    {
                        _settings.LastSuccessfulBackupAt = DateTime.Now;
                        _settings.LastBackupError = string.Empty;
                    }
                }
                catch (Exception backupEx)
                {
                    _settings.LastBackupError = backupEx.Message;
                }
                _saveDirty = false;
                _saveErrorShown = false;
            } while (_saveAgain);
        }
        catch (Exception ex)
        {
            _saveDirty = true;
            if (!_saveErrorShown)
            {
                _saveErrorShown = true;
                WpfMessageBox.Show(UiText.T("付箋データの保存に失敗しました。\n", "Failed to save note data.\n") + ex.Message,
                    "MvSticky", WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
            }
        }
        finally { _saveInProgress = false; }
    }

    private void Exit()
    {
        _isExiting = true;
        Save();
        foreach (var win in _windows.Values.ToList())
        {
            win.Close();
        }
        _notePaletteWindow?.Close();
        _noteMiniPreviewWindow?.Close();
        UninstallDesktopTripleClickHook();
        _saveDebounceTimer.Stop();
        _periodicSaveTimer.Stop();
        _traySingleClickTimer?.Stop();
        _traySingleClickTimer?.Dispose();
        _traySingleClickTimer = null;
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
        _notePaletteWindow?.Close();
        _noteMiniPreviewWindow?.Close();
        UninstallDesktopTripleClickHook();
        _saveDebounceTimer.Stop();
        _periodicSaveTimer.Stop();
        _traySingleClickTimer?.Stop();
        _traySingleClickTimer?.Dispose();
        _traySingleClickTimer = null;
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
    }

    private void UninstallDesktopTripleClickHook()
    {
        if (_mouseHookHandle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            UnhookWindowsHookEx(_mouseHookHandle);
        }
        catch
        {
        }

        _mouseHookHandle = IntPtr.Zero;
    }
}
