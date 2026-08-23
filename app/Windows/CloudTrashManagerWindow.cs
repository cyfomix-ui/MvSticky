using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using MvSticky.Cloud;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class CloudTrashManagerWindow : Window
{
    private readonly ICloudTransferService _service;
    private readonly DataGrid _grid;
    private readonly TextBlock _status;
    private readonly ProgressBar _progress;
    private readonly Button _deleteButton;
    private readonly List<Row> _rows = new();
    private bool _busy;

    private static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(12, 14, 18));
    private static readonly Brush Panel = new SolidColorBrush(Color.FromRgb(21, 24, 30));
    private static readonly Brush Border = new SolidColorBrush(Color.FromRgb(86, 93, 103));
    private static readonly Brush Header = new SolidColorBrush(Color.FromRgb(31, 35, 43));
    private static readonly Brush Danger = new SolidColorBrush(Color.FromRgb(123, 47, 46));

    public CloudTrashManagerWindow(ICloudTransferService service)
    {
        _service = service;
        Title = UiText.T("MvSticky ドライブのゴミ箱", "MvSticky Drive Trash");
        Width = 720;
        Height = 560;
        MinWidth = 560;
        MinHeight = 390;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Bg;
        Foreground = Brushes.White;

        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var refresh = DarkButton(UiText.T("更新", "Refresh"));
        refresh.Click += async (_, _) => await ReloadAsync();
        DockPanel.SetDock(refresh, Dock.Left);
        top.Children.Add(refresh);
        var hint = new TextBlock
        {
            Text = UiText.T("30日を過ぎたデータは接続時に自動消去されます。", "Items older than 30 days are removed automatically when Drive is accessed."),
            Foreground = new SolidColorBrush(Color.FromRgb(185, 191, 200)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        };
        top.Children.Add(hint);
        root.Children.Add(top);

        _grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserResizeColumns = true,
            CanUserSortColumns = true,
            SelectionMode = DataGridSelectionMode.Single,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            Background = Panel,
            Foreground = Brushes.White,
            BorderBrush = Border,
            GridLinesVisibility = DataGridGridLinesVisibility.All,
            HorizontalGridLinesBrush = Border,
            VerticalGridLinesBrush = Border,
            RowBackground = Bg,
            AlternatingRowBackground = Panel
        };
        _grid.Columns.Add(TextColumn(UiText.T("付箋", "Note"), nameof(Row.Title), 260));
        _grid.Columns.Add(TextColumn(UiText.T("ゴミ箱へ移動", "Deleted"), nameof(Row.DeletedText), 145));
        _grid.Columns.Add(TextColumn(UiText.T("自動消去予定", "Auto delete"), nameof(Row.PurgeText), 145));
        _grid.Columns.Add(TextColumn(UiText.T("ファイル", "Files"), nameof(Row.FileCount), 70));
        _grid.Columns.Add(TextColumn(UiText.T("サイズ", "Size"), nameof(Row.SizeText), 90));
        _grid.ColumnHeaderStyle = HeaderStyle();
        _grid.CellStyle = CellStyle();
        Grid.SetRow(_grid, 1);
        root.Children.Add(_grid);

        var bottom = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        bottom.ColumnDefinitions.Add(new ColumnDefinition());
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _status = new TextBlock { Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
        bottom.Children.Add(_status);
        _progress = new ProgressBar { Height = 18, Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed, Margin = new Thickness(8, 0, 8, 0) };
        Grid.SetColumn(_progress, 1);
        bottom.Children.Add(_progress);
        _deleteButton = DarkButton(UiText.T("🗑 消去", "🗑 Delete"));
        _deleteButton.Background = Danger;
        _deleteButton.ToolTip = UiText.T("選択したゴミ箱データを完全に消去", "Permanently delete the selected trash item");
        _deleteButton.Click += async (_, _) => await DeleteSelectedAsync();
        Grid.SetColumn(_deleteButton, 2);
        bottom.Children.Add(_deleteButton);
        Grid.SetRow(bottom, 2);
        root.Children.Add(bottom);

        Content = root;
        UiText.ApplyToWindow(this);
        Loaded += async (_, _) => await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        if (_busy) return;
        SetBusy(true, UiText.T("ゴミ箱を確認中…", "Loading trash..."));
        try
        {
            var purged = await _service.PurgeExpiredTrashAsync(CancellationToken.None);
            var items = await _service.ListTrashAsync(CancellationToken.None);
            _rows.Clear();
            _rows.AddRange(items.Select(x => new Row(x)));
            _grid.ItemsSource = null;
            _grid.ItemsSource = _rows;
            _status.Text = purged > 0
                ? UiText.T($"期限切れ {purged} 件を自動消去しました。残り {_rows.Count} 件", $"Purged {purged} expired items. {_rows.Count} remaining")
                : UiText.T($"{_rows.Count} 件", $"{_rows.Count} items");
        }
        catch (Exception ex) { _status.Text = UiText.T("取得失敗: ", "Load failed: ") + ex.Message; }
        finally { SetBusy(false, _status.Text); }
    }

    private async Task DeleteSelectedAsync()
    {
        if (_busy || _grid.SelectedItem is not Row row) return;
        var message = UiText.T(
            $"付箋『{row.Title}』をゴミ箱から完全に消去しますか？\n\nこの操作は取り消せません。\nサイズ: {row.SizeText}",
            $"Permanently delete '{row.Title}' from Drive trash?\n\nThis cannot be undone.\nSize: {row.SizeText}");
        if (MessageBox.Show(message, UiText.T("完全に消去", "Permanently delete"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        SetBusy(true, UiText.T("完全に消去中…", "Deleting permanently..."));
        try
        {
            var progress = new Progress<CloudTransferProgress>(p => { _status.Text = p.Stage; _progress.Value = Math.Clamp(p.Percent, 0, 100); });
            var result = await _service.PermanentlyDeleteTrashNoteAsync(row.NoteId, progress, CancellationToken.None);
            if (!result.Success) throw new InvalidOperationException(result.ErrorMessage);
            _rows.Remove(row);
            _grid.ItemsSource = null;
            _grid.ItemsSource = _rows;
            _status.Text = UiText.T("完全に消去しました。", "Permanently deleted.");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false, _status.Text); }
    }

    private void SetBusy(bool busy, string text)
    {
        _busy = busy;
        _status.Text = text;
        _progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        _deleteButton.IsEnabled = !busy;
        if (!busy) _progress.Value = 0;
    }

    private static Button DarkButton(string text) => new() { Content = text, Padding = new Thickness(12, 5, 12, 5), MinHeight = 34, Background = Header, Foreground = Brushes.White, BorderBrush = Border };
    private static DataGridTextColumn TextColumn(string header, string binding, double width) => new() { Header = header, Binding = new Binding(binding), Width = new DataGridLength(width), IsReadOnly = true };
    private static Style HeaderStyle(){var style=new Style(typeof(DataGridColumnHeader));style.Setters.Add(new Setter(Control.BackgroundProperty,Header));style.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));style.Setters.Add(new Setter(Control.BorderBrushProperty,Border));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(6,4,6,4)));return style;}
    private static Style CellStyle(){var style=new Style(typeof(DataGridCell));style.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));style.Setters.Add(new Setter(Control.BorderBrushProperty,Border));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(6,3,6,3)));return style;}
    private static string HumanBytes(long n) => n >= 1L << 30 ? $"{n / (double)(1L << 30):0.##} GB" : n >= 1L << 20 ? $"{n / (double)(1L << 20):0.##} MB" : n >= 1L << 10 ? $"{n / 1024d:0.##} KB" : $"{n} B";

    private sealed class Row
    {
        public Row(CloudTrashNoteInfo item){NoteId=item.NoteId;Title=string.IsNullOrWhiteSpace(item.Title)?UiText.T("（無題）","(Untitled)"):item.Title;DeletedText=item.DeletedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");PurgeText=item.PurgeAfterUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");FileCount=item.FileCount;SizeBytes=item.SizeBytes;}
        public Guid NoteId { get; }
        public string Title { get; }
        public string DeletedText { get; }
        public string PurgeText { get; }
        public int FileCount { get; }
        public long SizeBytes { get; }
        public string SizeText => HumanBytes(SizeBytes);
    }
}
