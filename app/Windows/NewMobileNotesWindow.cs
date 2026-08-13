using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MvSticky.Cloud;
using MvSticky.Services;
using WinFormsControl = System.Windows.Forms.Control;

namespace MvSticky.Windows;

public sealed class NewMobileNotesWindow : Window
{
    private readonly ICloudTransferService _service;
    private readonly Func<IReadOnlySet<Guid>> _localIds;
    private readonly Func<CloudNoteDocument, int, int, Task<bool>> _placeNote;
    private readonly WrapPanel _items = new() { Margin = new Thickness(6) };
    private readonly TextBlock _status = new() { Margin = new Thickness(12), Foreground = Brushes.White };
    private readonly List<MobileNotesInboxCacheEntry> _visibleEntries = new();
    private Point _dragStart;
    private bool _busy;

    public NewMobileNotesWindow(
        ICloudTransferService service,
        Func<IReadOnlySet<Guid>> localIds,
        Func<CloudNoteDocument, int, int, Task<bool>> placeNote)
    {
        _service = service;
        _localIds = localIds;
        _placeNote = placeNote;
        Title = UiText.T("新規スマホ付箋", "New mobile notes");
        Width = 560;
        Height = 280;
        MinWidth = 460;
        MinHeight = 220;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = false;
        Topmost = true;
        Background = new SolidColorBrush(Color.FromRgb(12, 14, 18));
        Foreground = Brushes.White;

        var root = new DockPanel();
        var top = new DockPanel { Margin = new Thickness(10) };
        var refresh = new Button { Content = UiText.T("更新", "Refresh"), Padding = new Thickness(14, 5, 14, 5), MinHeight = 34 };
        refresh.Click += async (_, _) => await ReloadAsync();
        DockPanel.SetDock(refresh, Dock.Left);
        top.Children.Add(refresh);
        top.Children.Add(_status);
        var guide = new TextBlock { Text = UiText.T("D&Dまたは［貼付］で新規付箋サイズのままデスクトップへ配置します。", "Drag & drop or use Paste to place it on the desktop using the default new-note size."), Margin = new Thickness(18, 7, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(170, 220, 200)), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        top.Children.Add(guide);
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _items };
        root.Children.Add(scroll);
        Content = root;
        Loaded += async (_, _) => await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        if (_busy) return;
        var local = _localIds();
        var cache = MobileNotesInboxCacheService.Load()
            .Where(x => !local.Contains(x.NoteId))
            .OrderByDescending(x => x.RemoteUpdatedAtUtc)
            .ToList();
        RenderEntries(cache);
        _status.Text = cache.Count == 0
            ? UiText.T("Driveを確認中…", "Checking Drive...")
            : UiText.T($"キャッシュ {cache.Count}件を表示中 / Drive更新確認中…", $"Showing {cache.Count} cached item(s) / checking Drive...");
        _busy = true;
        try
        {
            var remote = (await _service.ListManagedNotesAsync(CancellationToken.None))
                .Where(x => !local.Contains(x.NoteId))
                .OrderByDescending(x => x.CreatedOrTransferred())
                .ToList();
            var cachedById = cache.ToDictionary(x => x.NoteId);
            var merged = new List<MobileNotesInboxCacheEntry>();
            var changed = false;
            foreach (var info in remote)
            {
                var remoteStamp = MobileNotesInboxCacheService.GetRemoteStamp(info);
                if (cachedById.TryGetValue(info.NoteId, out var cached) && cached.RemoteUpdatedAtUtc >= remoteStamp)
                {
                    merged.Add(cached);
                    continue;
                }
                var doc = await _service.GetManagedNoteDocumentAsync(info.NoteId, CancellationToken.None);
                if (doc is null) continue;
                byte[] preview = Array.Empty<byte>();
                try { preview = await _service.GetManagedPreviewAsync(info.NoteId, CancellationToken.None) ?? Array.Empty<byte>(); } catch { }
                merged.Add(new MobileNotesInboxCacheEntry { NoteId = info.NoteId, RemoteUpdatedAtUtc = remoteStamp, Document = doc, PreviewBytes = preview });
                changed = true;
                RenderEntries(merged);
                _status.Text = UiText.T($"{merged.Count}件を順次表示中…", $"Showing {merged.Count} item(s)…");
            }
            if (merged.Count != cache.Count || cache.Any(x => merged.All(y => y.NoteId != x.NoteId))) changed = true;
            MobileNotesInboxCacheService.Save(merged);
            if (changed || cache.Count == 0) RenderEntries(merged);
            _status.Text = UiText.T($"{merged.Count}件 / 最新", $"{merged.Count} item(s) / up to date");
        }
        catch (Exception ex)
        {
            _status.Text = cache.Count > 0
                ? UiText.T($"キャッシュ {cache.Count}件を表示中 / 更新失敗: ", $"Showing {cache.Count} cached item(s) / refresh failed: ") + ex.Message
                : UiText.T("取得失敗: ", "Load failed: ") + ex.Message;
        }
        finally { _busy = false; }
    }

    private void RenderEntries(IEnumerable<MobileNotesInboxCacheEntry> entries)
    {
        _visibleEntries.Clear();
        _visibleEntries.AddRange(entries
            .Where(x => !_localIds().Contains(x.NoteId))
            .OrderByDescending(x => x.RemoteUpdatedAtUtc));

        _items.Children.Clear();
        foreach (var entry in _visibleEntries)
        {
            _items.Children.Add(CreateCard(entry.Document, entry.PreviewBytes));
        }
    }

    private void RemovePlacedNote(Guid noteId)
    {
        _visibleEntries.RemoveAll(x => x.NoteId == noteId);
        var localIds = _localIds();
        var remainingCache = MobileNotesInboxCacheService.Load()
            .Where(x => x.NoteId != noteId && !localIds.Contains(x.NoteId))
            .ToList();
        MobileNotesInboxCacheService.Save(remainingCache);
        RenderEntries(_visibleEntries.ToList());
        _status.Text = _visibleEntries.Count == 0
            ? UiText.T("新規スマホ付箋はありません。", "No new mobile notes.")
            : UiText.T($"{_visibleEntries.Count}件 / 配置済み付箋は一覧から除外", $"{_visibleEntries.Count} item(s) / placed notes are hidden");
    }

    private async Task<bool> PlaceOnDesktopAsync(CloudNoteDocument note, int screenX, int screenY)
    {
        if (_busy)
        {
            return false;
        }

        _busy = true;
        try
        {
            // 付箋マップ側Dropが先に取り込んだケースも含め、ローカルに存在すれば配置済みとして扱う。
            if (_localIds().Contains(note.NoteId))
            {
                RemovePlacedNote(note.NoteId);
                return true;
            }

            var placed = await _placeNote(note, screenX, screenY);
            if (placed || _localIds().Contains(note.NoteId))
            {
                RemovePlacedNote(note.NoteId);
                return true;
            }

            return false;
        }
        finally
        {
            _busy = false;
        }
    }

    private FrameworkElement CreateCard(CloudNoteDocument note, byte[]? previewBytes)
    {
        var border = new Border
        {
            Width = 210,
            Height = 205,
            Margin = new Thickness(8),
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(98, 108, 123)),
            Background = TryBrush(note.Color, Color.FromRgb(225, 245, 232)),
            Tag = note,
            Cursor = Cursors.Hand,
            ToolTip = UiText.T("デスクトップへドラッグして配置", "Drag to the desktop to place")
        };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(112) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        if (previewBytes is { Length: > 0 })
        {
            try
            {
                using var stream = new MemoryStream(previewBytes);
                var bitmap = new BitmapImage();
                bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze();
                grid.Children.Add(new Image { Source = bitmap, Stretch = Stretch.UniformToFill, ClipToBounds = true, Margin = new Thickness(-7, -7, -7, 5) });
            }
            catch { }
        }
        else
        {
            grid.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(42, 0, 0, 0)), Margin = new Thickness(-7, -7, -7, 5), Child = new TextBlock { Text = "📝", FontSize = 42, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
        }
        var title = new TextBlock { Text = string.IsNullOrWhiteSpace(note.Title) ? UiText.T("（無題）", "(Untitled)") : note.Title, FontSize = 17, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 1) };
        Grid.SetRow(title, 1);
        var footer = new Grid();
        footer.ColumnDefinitions.Add(new ColumnDefinition());
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var dragHint = new TextBlock
        {
            Text = UiText.T("↗ D&D", "↗ D&D"),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(20, 86, 68)),
            VerticalAlignment = VerticalAlignment.Center
        };
        footer.Children.Add(dragHint);
        var pasteButton = new Button
        {
            Content = UiText.T("貼付", "Paste"),
            MinWidth = 48,
            Height = 24,
            Padding = new Thickness(8, 1, 8, 1),
            Margin = new Thickness(6, 0, 0, 0),
            ToolTip = UiText.T("現在のマウス位置へ新規付箋サイズで配置", "Place at the current mouse position using the default new-note size")
        };
        pasteButton.Click += async (_, e) =>
        {
            var px = WinFormsControl.MousePosition;
            await PlaceOnDesktopAsync(note, px.X, px.Y);
            e.Handled = true;
        };
        Grid.SetColumn(pasteButton, 1);
        footer.Children.Add(pasteButton);
        Grid.SetRow(footer, 2);
        grid.Children.Add(title);
        grid.Children.Add(footer);
        border.Child = grid;
        border.PreviewMouseLeftButtonDown += (_, e) => _dragStart = e.GetPosition(border);
        border.MouseLeftButtonDown += async (_, e) =>
        {
            if (e.ClickCount < 2 || FindVisualParent<Button>(e.OriginalSource as DependencyObject) is not null)
            {
                return;
            }

            var px = WinFormsControl.MousePosition;
            await PlaceOnDesktopAsync(note, px.X, px.Y);
            e.Handled = true;
        };
        border.PreviewMouseMove += async (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _busy) return;
            var p = e.GetPosition(border);
            if (Math.Abs(p.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(p.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            var data = new DataObject("MvSticky.MobileNote", note.NoteId.ToString("D"));
            DragDrop.DoDragDrop(border, data, DragDropEffects.Copy);
            var px = WinFormsControl.MousePosition;

            // 付箋マップへDrop済みならローカルIDに入っている。WindowsデスクトップへDropした場合はここで取り込む。
            // 同じスマホ付箋ウィンドウ内へ戻しただけなら配置しない。
            if (_localIds().Contains(note.NoteId) || !IsScreenPointInsideWindow(px.X, px.Y))
            {
                await PlaceOnDesktopAsync(note, px.X, px.Y);
            }
        };
        return border;
    }

    private bool IsScreenPointInsideWindow(int screenX, int screenY)
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is null)
        {
            return false;
        }

        var topLeft = PointToScreen(new Point(0, 0));
        var bottomRight = PointToScreen(new Point(ActualWidth, ActualHeight));
        return screenX >= topLeft.X && screenX <= bottomRight.X && screenY >= topLeft.Y && screenY <= bottomRight.Y;
    }

    private static T? FindVisualParent<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T match)
            {
                return match;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private static Brush TryBrush(string value, Color fallback)
    {
        try { return (Brush)new BrushConverter().ConvertFromString(value)!; }
        catch { return new SolidColorBrush(fallback); }
    }
}

internal static class CloudManagedNoteInfoExtensions
{
    public static DateTime CreatedOrTransferred(this CloudManagedNoteInfo note) => note.TransferredAtUtc != default ? note.TransferredAtUtc : note.UpdatedAt;
}
