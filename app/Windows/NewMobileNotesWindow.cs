using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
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
    private readonly Func<Guid, string, Task<bool>>? _assignLocalNoteToDevice;
    private readonly TextBlock _status = new() { Margin = new Thickness(10, 0, 0, 0), Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
    private readonly TabControl _tabs = new() { Background = new SolidColorBrush(Color.FromRgb(12, 14, 18)), BorderThickness = new Thickness(0) };
    private readonly List<MobileNotesInboxCacheEntry> _visibleEntries = new();
    private readonly Border _dropGuideBorder = new()
    {
        Margin = new Thickness(12, 0, 12, 10),
        Padding = new Thickness(12, 8, 12, 8),
        CornerRadius = new CornerRadius(12),
        BorderThickness = new Thickness(1),
        BorderBrush = new SolidColorBrush(Color.FromRgb(83, 116, 158)),
        Background = new SolidColorBrush(Color.FromArgb(42, 52, 68, 94)),
        Child = new TextBlock
        {
            Text = UiText.T("ヒント: 実配置付箋は機種タブの中へD&Dすると、その機種名を付けてDrive転送待ちにできます。", "Tip: Drag a desktop note into a device tab to mark it for that device and queue it for Drive transfer."),
            Foreground = new SolidColorBrush(Color.FromRgb(214, 232, 255)),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 11.5
        }
    };
    private Point _dragStart;
    private bool _reloadBusy;
    private bool _operationBusy;
    private bool _dragging;
    private List<MobileNotesInboxCacheEntry>? _pendingEntries;

    public NewMobileNotesWindow(
        ICloudTransferService service,
        Func<IReadOnlySet<Guid>> localIds,
        Func<CloudNoteDocument, int, int, Task<bool>> placeNote,
        Func<Guid, string, Task<bool>>? assignLocalNoteToDevice = null)
    {
        _service = service;
        _localIds = localIds;
        _placeNote = placeNote;
        _assignLocalNoteToDevice = assignLocalNoteToDevice;
        Title = UiText.T("新規スマホ付箋", "New mobile notes");
        Width = 1220;
        Height = 860;
        MinWidth = 900;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = false;
        Topmost = true;
        Background = new SolidColorBrush(Color.FromRgb(10, 12, 18));
        Foreground = Brushes.White;

        var root = new DockPanel();
        var top = new DockPanel { Margin = new Thickness(12, 12, 12, 8), LastChildFill = true };
        var refresh = CreateSoftActionButton(UiText.T("更新", "Refresh"));
        refresh.Click += async (_, _) => await ReloadAsync();
        DockPanel.SetDock(refresh, Dock.Left);
        top.Children.Add(refresh);
        top.Children.Add(_status);
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var guide = new TextBlock
        {
            Text = UiText.T("付箋カード全体を掴んで、デスクトップ／付箋マップへD&Dしてください。", "Drag the entire note card onto the desktop or note map."),
            Margin = new Thickness(18, 0, 18, 10),
            Foreground = new SolidColorBrush(Color.FromRgb(190, 232, 216)),
            TextWrapping = TextWrapping.Wrap
        };
        DockPanel.SetDock(guide, Dock.Top);
        root.Children.Add(guide);

        if (_assignLocalNoteToDevice is not null)
        {
            DockPanel.SetDock(_dropGuideBorder, Dock.Bottom);
            root.Children.Add(_dropGuideBorder);
        }

        _tabs.Margin = new Thickness(12, 0, 12, 12);
        _tabs.ItemContainerStyle = CreateTabItemStyle();
        root.Children.Add(_tabs);
        Content = root;
        UiText.ApplyToWindow(this);
        Loaded += async (_, _) => await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        if (_reloadBusy) return;
        var local = _localIds();
        var cache = MobileNotesInboxCacheService.Load()
            .Where(x => !local.Contains(x.NoteId))
            .OrderByDescending(x => x.RemoteUpdatedAtUtc)
            .ToList();
        RenderEntries(cache);
        _status.Text = cache.Count == 0
            ? UiText.T("Driveを確認中…", "Checking Drive...")
            : UiText.T($"キャッシュ {cache.Count}件を表示中 / Drive更新確認中…", $"Showing {cache.Count} cached item(s) / checking Drive...");
        _reloadBusy = true;
        try
        {
            var remote = (await _service.ListManagedNotesAsync(CancellationToken.None))
                .Where(x => !local.Contains(x.NoteId))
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
                var doc = await _service.GetManagedNoteDocumentAsync(info.NoteId, CancellationToken.None);
                if (doc is null) continue;
                byte[] preview = Array.Empty<byte>();
                try { preview = await _service.GetManagedPreviewAsync(info.NoteId, CancellationToken.None) ?? Array.Empty<byte>(); } catch { }
                merged.Add(new MobileNotesInboxCacheEntry { NoteId = info.NoteId, RemoteUpdatedAtUtc = remoteStamp, Document = doc, PreviewBytes = preview });
                RenderEntries(merged);
                _status.Text = UiText.T($"{merged.Count}件を順次表示中…", $"Showing {merged.Count} item(s)…");
            }
            // Drive取得中にPCへD&D配置された付箋を、古い取得結果で一覧へ復活させない。
            var latestLocalIds = _localIds();
            merged = merged.Where(x => !latestLocalIds.Contains(x.NoteId)).ToList();
            MobileNotesInboxCacheService.Save(merged);
            RenderEntries(merged);
            _status.Text = UiText.T($"{merged.Count}件 / 最新", $"{merged.Count} item(s) / up to date");
        }
        catch (Exception ex)
        {
            _status.Text = cache.Count > 0
                ? UiText.T($"キャッシュ {cache.Count}件を表示中 / 更新失敗: ", $"Showing {cache.Count} cached item(s) / refresh failed: ") + ex.Message
                : UiText.T("取得失敗: ", "Load failed: ") + ex.Message;
        }
        finally { _reloadBusy = false; }
    }

    private void RenderEntries(IEnumerable<MobileNotesInboxCacheEntry> entries)
    {
        if (_dragging)
        {
            _pendingEntries = entries.ToList();
            return;
        }
        _pendingEntries = null;
        _visibleEntries.Clear();
        _visibleEntries.AddRange(entries
            .Where(x => !_localIds().Contains(x.NoteId))
            .OrderByDescending(x => x.RemoteUpdatedAtUtc));

        var selectedKey = (_tabs.SelectedItem as TabItem)?.Tag as string ?? "All";
        _tabs.Items.Clear();
        _tabs.Items.Add(CreateDeviceTab("All", UiText.T("全体", "All"), _visibleEntries));
        foreach (var device in MobileDevicePresentation.BuildDeviceTabs(_visibleEntries.Select(x => x.Document)))
        {
            var deviceEntries = _visibleEntries.Where(x => string.Equals(MobileDevicePresentation.DetectDeviceName(x.Document), device, StringComparison.OrdinalIgnoreCase)).ToList();
            _tabs.Items.Add(CreateDeviceTab(device, device, deviceEntries));
        }

        foreach (var item in _tabs.Items.OfType<TabItem>())
        {
            if (string.Equals(item.Tag as string, selectedKey, StringComparison.OrdinalIgnoreCase))
            {
                _tabs.SelectedItem = item;
                break;
            }
        }
        if (_tabs.SelectedItem is null && _tabs.Items.Count > 0)
        {
            _tabs.SelectedIndex = 0;
        }
    }

    private TabItem CreateDeviceTab(string key, string headerText, IReadOnlyList<MobileNotesInboxCacheEntry> entries)
    {
        var isAll = string.Equals(key, "All", StringComparison.OrdinalIgnoreCase);
        var wrap = new WrapPanel { Margin = new Thickness(6) };
        foreach (var entry in entries)
        {
            wrap.Children.Add(CreateCard(entry.Document, entry.PreviewBytes));
        }
        if (entries.Count == 0)
        {
            wrap.Children.Add(new Border
            {
                Margin = new Thickness(14),
                Padding = new Thickness(18, 14, 18, 14),
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(74, 80, 96)),
                Background = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                Child = new TextBlock
                {
                    Text = UiText.T("このタブのスマホ付箋はありません。", "There are no mobile notes in this tab."),
                    Foreground = new SolidColorBrush(Color.FromRgb(220, 226, 235))
                }
            });
        }

        var host = new Border
        {
            Margin = new Thickness(0, 6, 0, 0),
            Padding = new Thickness(4),
            Background = new SolidColorBrush(Color.FromRgb(10, 12, 18)),
            BorderBrush = isAll ? new SolidColorBrush(Color.FromRgb(66, 74, 94)) : MobileDevicePresentation.GetDeviceBorderBrush(key),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            AllowDrop = !isAll && _assignLocalNoteToDevice is not null,
            Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = wrap }
        };
        if (!isAll && _assignLocalNoteToDevice is not null)
        {
            host.ToolTip = UiText.T($"この機種タブにPC付箋をドロップすると「{key}」向け転送として扱います。", $"Drop a PC note here to mark it for {key}.");
            host.DragOver += (_, e) =>
            {
                e.Effects = e.Data.GetDataPresent("MvSticky.LocalNoteId") ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            host.Drop += async (_, e) =>
            {
                if (!e.Data.GetDataPresent("MvSticky.LocalNoteId")) return;
                var raw = e.Data.GetData("MvSticky.LocalNoteId") as string;
                if (!Guid.TryParse(raw, out var noteId)) return;
                var ok = await _assignLocalNoteToDevice(noteId, key);
                _status.Text = ok
                    ? UiText.T($"PC付箋を「{key}」向け転送待ちに設定しました。", $"The PC note is queued for {key}.")
                    : UiText.T("PC付箋の機種割り当てに失敗しました。", "Could not assign the PC note to the device.");
                e.Handled = true;
            };
        }

        var tab = new TabItem
        {
            Header = headerText,
            Tag = key,
            Content = host,
            BorderThickness = new Thickness(1.5),
            BorderBrush = isAll ? new SolidColorBrush(Color.FromRgb(118, 137, 174)) : MobileDevicePresentation.GetDeviceBorderBrush(key),
            Background = isAll ? new SolidColorBrush(Color.FromRgb(38, 45, 59)) : MobileDevicePresentation.GetDeviceTabBrush(key),
            Foreground = isAll ? Brushes.White : Brushes.Black
        };
        return tab;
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
        if (_operationBusy)
        {
            return false;
        }

        _operationBusy = true;
        try
        {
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
            _operationBusy = false;
        }
    }

    private FrameworkElement CreateCard(CloudNoteDocument note, byte[]? previewBytes)
    {
        var deviceName = MobileDevicePresentation.DetectDeviceName(note);
        var border = new Border
        {
            Width = 260,
            Height = 250,
            Margin = new Thickness(10),
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(2),
            BorderBrush = MobileDevicePresentation.GetDeviceBorderBrush(deviceName),
            Background = MobileDevicePresentation.GetDeviceCardBrush(deviceName),
            Tag = note,
            Cursor = Cursors.Arrow,
            ToolTip = UiText.T("付箋全体をドラッグしてデスクトップまたは付箋マップへD&D", "Drag the whole note card onto the desktop or note map")
        };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(136) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        if (previewBytes is { Length: > 0 })
        {
            try
            {
                using var stream = new MemoryStream(previewBytes);
                var bitmap = new BitmapImage();
                bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze();
                grid.Children.Add(new Image { Source = bitmap, Stretch = Stretch.UniformToFill, ClipToBounds = true, Margin = new Thickness(-7, -7, -7, 6) });
            }
            catch { }
        }
        else
        {
            grid.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(42, 0, 0, 0)), Margin = new Thickness(-7, -7, -7, 6), Child = new TextBlock { Text = "📝", FontSize = 42, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
        }
        var title = new TextBlock { Text = string.IsNullOrWhiteSpace(note.Title) ? UiText.T("（無題）", "(Untitled)") : note.Title, FontSize = 17, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(title, 1);
        var deviceLabel = new Border
        {
            Background = MobileDevicePresentation.GetDeviceBorderBrush(deviceName),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(9, 2, 9, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock
            {
                Text = deviceName,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 180
            }
        };
        Grid.SetRow(deviceLabel, 2);
        grid.Children.Add(title);
        grid.Children.Add(deviceLabel);
        border.Child = grid;
        border.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ChangedButton != MouseButton.Left) return;
            _dragStart = e.GetPosition(border);
        };
        border.PreviewMouseMove += async (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _operationBusy || _dragging) return;
            var p = e.GetPosition(border);
            if (Math.Abs(p.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(p.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            _dragging = true;
            DragDropEffects effect = DragDropEffects.None;
            GiveFeedbackEventHandler feedback = (_, args) =>
            {
                // デスクトップはWPFのDropターゲットではないため既定では禁止マークになる。
                // 外部DropはMvSticky側で処理するので、D&D中は常に移動可能と分かるカーソールを表示する。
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
                effect = DragDrop.DoDragDrop(border, data, DragDropEffects.Copy);
            }
            finally
            {
                border.GiveFeedback -= feedback;
                _dragging = false;
                Cursor = Cursors.Arrow;
                Mouse.SetCursor(Cursors.Arrow);
                if (_pendingEntries is { } pending)
                {
                    _pendingEntries = null;
                    RenderEntries(pending);
                }
            }

            var px = WinFormsControl.MousePosition;
            if (_localIds().Contains(note.NoteId))
            {
                RemovePlacedNote(note.NoteId);
                return;
            }

            // 付箋マップ等のWPF Drop先が受理した場合は、そのDrop処理に任せる。
            if (effect != DragDropEffects.None) return;

            // Windowsデスクトップ等はカスタムDataObjectを受理しないため、
            // ウィンドウ外でDropされた場合だけ現在の画面座標へ展開する。
            if (!IsScreenPointInsideWindow(px.X, px.Y))
            {
                _status.Text = UiText.T("PCへ付箋を展開中…", "Placing note on PC...");
                var placed = await PlaceOnDesktopAsync(note, px.X, px.Y);
                Cursor = Cursors.Arrow;
                Mouse.SetCursor(Cursors.Arrow);
                if (placed)
                {
                    _status.Text = _visibleEntries.Count == 0
                        ? UiText.T("配置しました。新規スマホ付箋はありません。", "Placed. No new mobile notes.")
                        : UiText.T($"配置しました。残り {_visibleEntries.Count}件", $"Placed. {_visibleEntries.Count} item(s) remaining.");
                }
            }
        };
        border.MouseRightButtonUp += (_, e) =>
        {
            ShowDriveDeleteContextMenu(border, note);
            e.Handled = true;
        };
        return border;
    }

    private void ShowDriveDeleteContextMenu(FrameworkElement target, CloudNoteDocument note)
    {
        var menu = new ContextMenu
        {
            Background = new SolidColorBrush(Color.FromRgb(32, 33, 36)),
            Foreground = new SolidColorBrush(Color.FromRgb(245, 245, 245)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(80, 84, 94)),
            FontFamily = new FontFamily("Yu Gothic UI"),
            FontSize = 16,
            Padding = new Thickness(3)
        };
        menu.Items.Add(new MenuItem { Header = UiText.T("MvSticky スマホ付箋操作", "MvSticky Mobile Note Actions"), IsEnabled = false, FontWeight = FontWeights.Bold });
        menu.Items.Add(new Separator());
        var delete = new MenuItem { Header = UiText.T("ドライブ上から削除", "Delete from Drive") };
        delete.Click += async (_, _) => await DeleteFromDriveAsync(note);
        menu.Items.Add(delete);
        menu.PlacementTarget = target;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private async Task DeleteFromDriveAsync(CloudNoteDocument note)
    {
        if (_operationBusy) return;
        var result = MessageBox.Show(
            this,
            UiText.T("このスマホ付箋をGoogle Drive上から削除しますか？\nPCへ配置済みの付箋はこの操作では削除しません。", "Delete this mobile note from Google Drive?\nA note already placed on the PC is not deleted by this operation."),
            "MvSticky",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;

        _operationBusy = true;
        Cursor = Cursors.Wait;
        try
        {
            var deleteResult = await _service.DeleteManagedNoteAsync(note.NoteId, null, CancellationToken.None);
            if (!deleteResult.Success)
            {
                throw new InvalidOperationException(deleteResult.ErrorMessage);
            }
            var remaining = MobileNotesInboxCacheService.Load().Where(x => x.NoteId != note.NoteId).ToList();
            MobileNotesInboxCacheService.Save(remaining);
            RenderEntries(remaining);
            _status.Text = UiText.T("Drive上から削除しました。", "Deleted from Drive.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _operationBusy = false;
            Cursor = Cursors.Arrow;
        }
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

    private static Button CreateSoftActionButton(string text)
    {
        var button = new Button
        {
            Content = text,
            Padding = new Thickness(18, 8, 18, 8),
            MinHeight = 40,
            MinWidth = 72,
            Margin = new Thickness(0, 0, 10, 0),
            Background = new SolidColorBrush(Color.FromRgb(45, 52, 64)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(103, 124, 156)),
            BorderThickness = new Thickness(1),
            FontWeight = FontWeights.SemiBold
        };
        button.Template = CreateRoundedButtonTemplate(14);
        return button;
    }

    private static ControlTemplate CreateRoundedButtonTemplate(double radius)
    {
        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Control.Background))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(Control.BorderBrush))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding(nameof(Control.BorderThickness))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });

        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        presenterFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenterFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenterFactory.SetBinding(ContentPresenter.MarginProperty, new System.Windows.Data.Binding(nameof(Control.Padding))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.AppendChild(presenterFactory);
        return new ControlTemplate(typeof(Button)) { VisualTree = borderFactory };
    }

    private static Style CreateTabItemStyle()
    {
        var style = new Style(typeof(TabItem));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        style.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(34, 39, 50))));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(112, 132, 168))));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1.5)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(18, 8, 18, 8)));
        style.Setters.Add(new Setter(Control.TemplateProperty, CreateTabTemplate()));
        return style;
    }

    private static ControlTemplate CreateTabTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.Name = "Bd";
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5, 5, 0, 0));
        border.SetValue(Border.MarginProperty, new Thickness(0, 0, 6, 0));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Control.Background))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(Control.BorderBrush))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding(nameof(Control.BorderThickness))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.Name = "HeaderPresenter";
        presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        var template = new ControlTemplate(typeof(TabItem)) { VisualTree = border };
        var selected = new Trigger { Property = TabItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(37, 104, 151)), "Bd"));
        selected.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(255, 194, 82)), "Bd"));
        selected.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2.0), "Bd"));
        selected.Setters.Add(new Setter(TextElement.ForegroundProperty, Brushes.White, "HeaderPresenter"));
        template.Triggers.Add(selected);
        return template;
    }
}

internal static class CloudManagedNoteInfoExtensions
{
    public static DateTime CreatedOrTransferred(this CloudManagedNoteInfo note) => note.TransferredAtUtc != default ? note.TransferredAtUtc : note.UpdatedAt;
}
