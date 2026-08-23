using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MvSticky.Cloud;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class StructuredLogWindow : Window
{
    private readonly string _path;
    private readonly Grid _root;
    private readonly RowDefinition _splitterRow;
    private readonly RowDefinition _detailRow;
    private readonly DataGrid _grid;
    private readonly GridSplitter _splitter;
    private readonly TreeView _tree;
    private readonly TextBox _search;
    private readonly ComboBox _level;
    private readonly ComboBox _sizePreset;
    private readonly TextBlock _status;
    private readonly DispatcherTimer _timer;
    private List<LogRow> _rows = new();
    private double _savedDetailHeight = 240;

    private static readonly Regex SecretKey = new("access[_-]?token|refresh[_-]?token|client[_-]?secret|authorization|bearer|password|cookie|firebase.*token|oauth.*code|authorization[_-]?code", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(10, 12, 16));
    private static readonly Brush PanelBackground = new SolidColorBrush(Color.FromRgb(17, 20, 26));
    private static readonly Brush HeaderBackground = new SolidColorBrush(Color.FromRgb(28, 31, 38));
    private static readonly Brush InputBackground = new SolidColorBrush(Color.FromRgb(22, 25, 31));
    private static readonly Brush BorderGray = new SolidColorBrush(Color.FromRgb(98, 104, 112));
    private static readonly Brush HoverBackground = new SolidColorBrush(Color.FromRgb(40, 48, 58));
    private static readonly Brush SelectedBackground = new SolidColorBrush(Color.FromRgb(36, 103, 92));
    private static readonly Brush SelectedInactiveBackground = new SolidColorBrush(Color.FromRgb(42, 67, 65));
    private static readonly Brush SoftGray = new SolidColorBrush(Color.FromRgb(180, 188, 198));

    public StructuredLogWindow(string title, string path)
    {
        _path = path;
        Title = title;
        Width = 650;
        Height = 720;
        MinWidth = 560;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        Background = WindowBackground;
        Foreground = Brushes.White;

        _root = new Grid { Margin = new Thickness(12) };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _splitterRow = new RowDefinition { Height = new GridLength(0) };
        _detailRow = new RowDefinition { Height = new GridLength(0) };
        _root.RowDefinitions.Add(_splitterRow);
        _root.RowDefinitions.Add(_detailRow);

        var bar = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 8) };
        var refresh = CreateButton(UiText.T("更新", "Refresh")); refresh.Click += (_, _) => Reload(); bar.Children.Add(refresh);
        var open = CreateButton(UiText.T("ログフォルダ", "Log folder")); open.Click += (_, _) => OpenLogFolder(); bar.Children.Add(open);
        var copy = CreateButton(UiText.T("コピー", "Copy")); bar.Children.Add(copy);

        _level = CreateComboBox(118);
        _level.ItemsSource = new[] { UiText.T("すべて", "All"), "Error", "Warning", "Info", "Success" };
        _level.SelectedIndex = 0;
        _level.SelectionChanged += (_, _) => ApplyFilter();
        bar.Children.Add(_level);

        _sizePreset = CreateComboBox(112);
        _sizePreset.ItemsSource = new[] { UiText.T("狭い", "Narrow"), UiText.T("標準", "Standard"), UiText.T("広い", "Wide") };
        _sizePreset.SelectedIndex = 0;
        _sizePreset.SelectionChanged += (_, _) => ApplySizePreset();
        bar.Children.Add(_sizePreset);

        _search = new TextBox { MinWidth = 180, Margin = new Thickness(6, 0, 6, 0), Padding = new Thickness(8, 5, 8, 5), Background = InputBackground, Foreground = Brushes.White, BorderBrush = BorderGray, CaretBrush = Brushes.White };
        _search.TextChanged += (_, _) => ApplyFilter();
        bar.Children.Add(_search);
        _status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = SoftGray };
        bar.Children.Add(_status);
        _root.Children.Add(bar);

        _grid = new DataGrid
        {
            AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single,
            SelectionUnit = DataGridSelectionUnit.FullRow, HeadersVisibility = DataGridHeadersVisibility.Column,
            Background = PanelBackground, Foreground = Brushes.White, BorderBrush = BorderGray,
            GridLinesVisibility = DataGridGridLinesVisibility.All, HorizontalGridLinesBrush = BorderGray,
            VerticalGridLinesBrush = BorderGray, RowBackground = WindowBackground, AlternatingRowBackground = PanelBackground,
            CanUserResizeColumns = true, CanUserSortColumns = true, EnableRowVirtualization = true
        };
        foreach (var c in new[]
        {
            (Ja: "日時", En: "Time", Path: "Time", Width: 150d),
            (Ja: "レベル", En: "Level", Path: "Level", Width: 82d),
            (Ja: "処理", En: "Action", Path: "Action", Width: 130d),
            (Ja: "付箋", En: "Note", Path: "Title", Width: 160d),
            (Ja: "noteId", En: "noteId", Path: "ShortNoteId", Width: 90d),
            (Ja: "ファイル", En: "File", Path: "FileName", Width: 160d),
            (Ja: "状態", En: "State", Path: "State", Width: 110d),
            (Ja: "進捗", En: "Progress", Path: "Progress", Width: 85d),
            (Ja: "サイズ", En: "Size", Path: "SizeText", Width: 95d),
            (Ja: "結果", En: "Result", Path: "Result", Width: 120d),
            (Ja: "エラー", En: "Error", Path: "ErrorCode", Width: 115d)
        })
            _grid.Columns.Add(new DataGridTextColumn { Header = UiText.T(c.Ja, c.En), Binding = new Binding(c.Path), Width = new DataGridLength(c.Width) });
        _grid.ColumnHeaderStyle = CreateColumnHeaderStyle();
        _grid.CellStyle = CreateCellStyle();
        _grid.RowStyle = CreateRowStyle();
        _grid.SelectionChanged += (_, _) => ShowTree(_grid.SelectedItem as LogRow);
        _grid.PreviewMouseLeftButtonDown += OnGridMouseLeftButtonDown;
        _grid.PreviewKeyDown += OnGridPreviewKeyDown;
        _grid.MouseDoubleClick += (_, _) => { if (_tree is { Visibility: Visibility.Visible }) _tree.Focus(); };
        copy.Click += (_, _) => { if (_grid.SelectedItem is LogRow r) Clipboard.SetText(Redact(r.Raw)); };
        Grid.SetRow(_grid, 1);
        _root.Children.Add(_grid);

        _splitter = new GridSplitter { Height = 5, HorizontalAlignment = HorizontalAlignment.Stretch, Background = BorderGray, Visibility = Visibility.Collapsed };
        _splitter.DragCompleted += (_, _) => { if (_detailRow.Height.Value > 0) _savedDetailHeight = _detailRow.ActualHeight; };
        Grid.SetRow(_splitter, 2);
        _root.Children.Add(_splitter);

        _tree = new TreeView { Background = PanelBackground, Foreground = Brushes.White, BorderBrush = BorderGray, Visibility = Visibility.Collapsed };
        _tree.ItemContainerStyle = CreateTreeItemStyle();
        Grid.SetRow(_tree, 3);
        _root.Children.Add(_tree);

        Content = _root;
        UiText.ApplyToWindow(this);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _timer.Tick += (_, _) => Reload(false);
        Loaded += (_, _) => { ApplySizePreset(); Reload(); _timer.Start(); };
        Closed += (_, _) => _timer.Stop();
    }

    private void OnGridMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
        var row = FindParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.Item == _grid.SelectedItem)
        {
            _grid.SelectedItem = null;
            e.Handled = true;
        }
    }

    private void OnGridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        _grid.SelectedItem = null;
        _grid.Focus();
        e.Handled = true;
    }

    private static T? FindParent<T>(DependencyObject? item) where T : DependencyObject
    {
        while (item is not null)
        {
            if (item is T match) return match;
            item = VisualTreeHelper.GetParent(item);
        }
        return null;
    }

    private void ShowTree(LogRow? row)
    {
        _tree.Items.Clear();
        if (row is null)
        {
            _savedDetailHeight = _detailRow.ActualHeight > 0 ? _detailRow.ActualHeight : _savedDetailHeight;
            _tree.Visibility = Visibility.Collapsed;
            _splitter.Visibility = Visibility.Collapsed;
            _splitterRow.Height = new GridLength(0);
            _detailRow.Height = new GridLength(0);
            return;
        }
        try
        {
            using var doc = JsonDocument.Parse(row.Raw);
            _tree.Items.Add(BuildNode(UiText.T("ログイベント", "Log event"), doc.RootElement));
        }
        catch
        {
            _tree.Items.Add(new TreeViewItem { Header = UiText.T("解析不能", "Unparsed"), Items = { new TreeViewItem { Header = Redact(row.Raw) } } });
        }
        _tree.Visibility = Visibility.Visible;
        _splitter.Visibility = Visibility.Visible;
        _splitterRow.Height = new GridLength(5);
        _detailRow.Height = new GridLength(Math.Clamp(_savedDetailHeight, 120, Math.Max(160, ActualHeight * .45)));
    }

    private static Button CreateButton(string text) => new() { Content = text, MinHeight = 34, Margin = new Thickness(0,0,6,0), Padding = new Thickness(10,4,10,4), Background = InputBackground, Foreground = Brushes.White, BorderBrush = BorderGray };
    private static ComboBox CreateComboBox(double width) => new() { Width = width, Margin = new Thickness(6,0,6,0), Background = InputBackground, Foreground = Brushes.White, BorderBrush = BorderGray, Padding = new Thickness(6,3,6,3), ItemContainerStyle = CreateComboBoxItemStyle() };

    private static Style CreateComboBoxItemStyle()
    {
        var s = new Style(typeof(ComboBoxItem));
        s.Setters.Add(new Setter(Control.BackgroundProperty, InputBackground));
        s.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        s.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9,6,9,6)));
        var hover = new Trigger { Property = ComboBoxItem.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, HoverBackground)); hover.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White)); s.Triggers.Add(hover);
        var selected = new Trigger { Property = ComboBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.BackgroundProperty, SelectedBackground)); selected.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White)); selected.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold)); s.Triggers.Add(selected);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(Control.ForegroundProperty, SoftGray)); disabled.Setters.Add(new Setter(Control.OpacityProperty, .75)); s.Triggers.Add(disabled);
        return s;
    }

    private static Style CreateColumnHeaderStyle()
    {
        var s = new Style(typeof(DataGridColumnHeader));
        s.Setters.Add(new Setter(Control.BackgroundProperty, HeaderBackground)); s.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        s.Setters.Add(new Setter(Control.BorderBrushProperty, BorderGray)); s.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(.5))); s.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6,4,6,4)));
        return s;
    }

    private static Style CreateCellStyle()
    {
        var s = new Style(typeof(DataGridCell));
        s.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent)); s.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        s.Setters.Add(new Setter(Control.BorderBrushProperty, BorderGray)); s.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(.5))); s.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6,3,6,3)));
        return s;
    }

    private static Style CreateRowStyle()
    {
        var s = new Style(typeof(DataGridRow));
        s.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White)); s.Setters.Add(new Setter(Control.BackgroundProperty, WindowBackground));
        var hover = new Trigger { Property = DataGridRow.IsMouseOverProperty, Value = true }; hover.Setters.Add(new Setter(Control.BackgroundProperty, HoverBackground)); s.Triggers.Add(hover);
        var selected = new MultiTrigger(); selected.Conditions.Add(new Condition(DataGridRow.IsSelectedProperty, true)); selected.Conditions.Add(new Condition(Selector.IsSelectionActiveProperty, true));
        selected.Setters.Add(new Setter(Control.BackgroundProperty, SelectedBackground)); selected.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White)); selected.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.LightGreen)); selected.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(4,0,0,0))); s.Triggers.Add(selected);
        var inactive = new MultiTrigger(); inactive.Conditions.Add(new Condition(DataGridRow.IsSelectedProperty, true)); inactive.Conditions.Add(new Condition(Selector.IsSelectionActiveProperty, false));
        inactive.Setters.Add(new Setter(Control.BackgroundProperty, SelectedInactiveBackground)); inactive.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White)); inactive.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(3,0,0,0))); inactive.Setters.Add(new Setter(Control.BorderBrushProperty, SoftGray)); s.Triggers.Add(inactive);
        return s;
    }

    private static Style CreateTreeItemStyle()
    {
        var s = new Style(typeof(TreeViewItem)); s.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White)); s.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent)); return s;
    }

    private void ApplySizePreset()
    {
        var preset = _sizePreset.SelectedIndex;
        Width = preset switch { 1 => 880, 2 => 1160, _ => 650 };
    }

    private void OpenLogFolder()
    {
        var directory = Path.GetDirectoryName(_path);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) { _status.Text = UiText.T("ログフォルダが見つかりません", "Log folder was not found"); return; }
        Process.Start(new ProcessStartInfo("explorer.exe", directory) { UseShellExecute = true });
    }

    private void Reload(bool reset = true)
    {
        try
        {
            var selected = (_grid.SelectedItem as LogRow)?.Raw;
            _rows = ReadRows();
            ApplyFilter();
            if (!reset && selected is not null)
            {
                var filtered = _grid.ItemsSource as IEnumerable<LogRow>;
                _grid.SelectedItem = filtered?.FirstOrDefault(x => x.Raw == selected);
            }
            if (_grid.SelectedItem is null) ShowTree(null);
            _status.Text = UiText.T($"{_rows.Count:N0} 件 / {Path.GetFileName(_path)}", $"{_rows.Count:N0} items / {Path.GetFileName(_path)}");
        }
        catch (Exception ex) { _status.Text = UiText.T("読込失敗: ", "Load failed: ") + ex.Message; }
    }

    private List<LogRow> ReadRows()
    {
        if (!File.Exists(_path)) return new();
        var result = new List<LogRow>();
        foreach (var line in File.ReadLines(_path).TakeLast(10000))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try { using var doc = JsonDocument.Parse(line); result.Add(LogRow.From(doc.RootElement, Redact(line))); }
            catch { result.Add(LogRow.Unparsed(Redact(line))); }
        }
        result.Reverse(); return result;
    }

    private void ApplyFilter()
    {
        var q = _search.Text.Trim(); var lv = _level.SelectedItem?.ToString();
        _grid.ItemsSource = _rows.Where(r => (_level.SelectedIndex == 0 || string.Equals(r.Level, lv, StringComparison.OrdinalIgnoreCase)) && (q.Length == 0 || r.SearchText.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    private static TreeViewItem BuildNode(string name, JsonElement e)
    {
        var item = new TreeViewItem { Header = name, IsExpanded = true };
        if (e.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in e.EnumerateObject()) item.Items.Add(BuildNode(p.Name, SecretKey.IsMatch(p.Name) ? JsonDocument.Parse("\"[REDACTED]\"").RootElement : p.Value));
        }
        else if (e.ValueKind == JsonValueKind.Array) { var i = 0; foreach (var x in e.EnumerateArray()) item.Items.Add(BuildNode($"[{i++}]", x)); }
        else item.Header = $"{name} : {FormatValue(e)}";
        return item;
    }

    private static string FormatValue(JsonElement e) => e.ValueKind switch { JsonValueKind.String => e.GetString() ?? "", JsonValueKind.Number => e.ToString(), JsonValueKind.True => "true", JsonValueKind.False => "false", JsonValueKind.Null => "null", _ => e.ToString() };
    private static string Redact(string text) => Regex.Replace(text, @"(?i)(access[_-]?token|refresh[_-]?token|client[_-]?secret|authorization|bearer|password|cookie|firebase[^""\r\n]*token|oauth[^""\r\n]*code|authorization[_-]?code)(""?\s*[:=]\s*""?)[^"",}\s]+", "$1$2[REDACTED]");

    private sealed record LogRow(string Time,string Level,string Action,string Title,string ShortNoteId,string FileName,string State,string Progress,string SizeText,string Result,string ErrorCode,string Raw,string SearchText)
    {
        public static LogRow Unparsed(string raw) => new("","Warning","解析不能","","","","","","","解析不能","",raw,raw);
        public static LogRow From(JsonElement e,string raw)
        {
            string S(params string[] n) { foreach (var k in n) if (e.TryGetProperty(k,out var v)) return v.ToString(); return ""; }
            var time=S("TimestampUtc","Timestamp","timestamp","Time"); if(DateTimeOffset.TryParse(time,out var dto)) time=dto.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
            var id=S("NoteId","noteId"); var size=S("Size","SizeBytes","size"); var sizeText=long.TryParse(size,out var bytes)?Human(bytes):size;
            var state=FormatState(S("State","Status","status")); var progress=FormatProgress(S("Progress","progress","Percent"),S("TransferredBytes"),size);
            var title=S("NoteTitle","Title","title"); var action=S("Operation","Action","action","Category"); var level=S("Level","level");
            var result=S("Result","Success","success"); var err=S("ErrorCode","errorCode"); var file=S("FileName","fileName");
            var search=string.Join(" ",title,file,err,action,state,raw); return new(time,level,action,title,id.Length>10?id[..8]+"…":id,file,state,progress,sizeText,result,err,raw,search);
        }
        private static string FormatState(string value)
        {
            if (Enum.TryParse<CloudSyncJobState>(value, true, out var parsed)) return Label(parsed);
            if (int.TryParse(value, out var number) && Enum.IsDefined(typeof(CloudSyncJobState), number)) return Label((CloudSyncJobState)number);
            return value;
        }
        private static string Label(CloudSyncJobState s) => s switch { CloudSyncJobState.Waiting=>"待機",CloudSyncJobState.Checking=>"確認中",CloudSyncJobState.Transferring=>"転送中",CloudSyncJobState.Completed=>"同期済",CloudSyncJobState.Unchanged=>"変更なし",CloudSyncJobState.RetryWaiting=>"再試行待ち",CloudSyncJobState.Failed=>"失敗",CloudSyncJobState.DeleteWaiting=>"削除待ち",CloudSyncJobState.Deleted=>"削除済み",CloudSyncJobState.Cancelled=>"キャンセル",_=>s.ToString() };
        private static string FormatProgress(string value,string transferred,string total)
        {
            if (double.TryParse(value,out var n)) return n<=1&&n>0?$"{n*100:0}%":$"{n:0}%";
            if (long.TryParse(transferred,out var done)&&long.TryParse(total,out var all)&&all>0) return $"{done*100d/all:0}%";
            return value;
        }
        private static string Human(long n)=>n>=1L<<30?$"{n/(double)(1L<<30):0.##} GB":n>=1<<20?$"{n/(double)(1<<20):0.##} MB":n>=1<<10?$"{n/1024d:0.##} KB":$"{n} B";
    }
}
