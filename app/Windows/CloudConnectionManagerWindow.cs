using System;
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

public sealed class CloudConnectionManagerWindow : Window
{
    private readonly ICloudTransferService _service;
    private readonly DataGrid _grid;
    private readonly TextBlock _status;
    private readonly Button _refresh;
    private readonly Border _loadingOverlay = new();
    private readonly TextBlock _loadingTitle = new();
    private readonly TextBlock _loadingDetail = new();
    private readonly ProgressBar _loadingProgress = new() { IsIndeterminate = true, Width = 420, Height = 12 };
    private readonly Button _retryButton = new();
    private bool _loadedOnce;
    private bool _busy;
    private static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(12,14,18));
    private static readonly Brush Panel = new SolidColorBrush(Color.FromRgb(21,24,30));
    private static readonly Brush Border = new SolidColorBrush(Color.FromRgb(82,90,101));
    public CloudConnectionManagerWindow(ICloudTransferService service)
    {
        _service=service;Title=UiText.T("MvSticky 接続管理","MvSticky Connection Manager");Width=930;Height=560;MinWidth=700;MinHeight=380;ResizeMode=ResizeMode.CanResizeWithGrip;WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Bg;Foreground=Brushes.White;
        var root=new Grid{Margin=new Thickness(12)};root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition());root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        _refresh=new Button{Content=UiText.T("更新","Refresh"),Padding=new Thickness(16,8,16,8),Margin=new Thickness(0,0,0,8),HorizontalAlignment=HorizontalAlignment.Left,Background=Panel,Foreground=Brushes.White,BorderBrush=Border};_refresh.Click+=async(_,_)=>await ReloadAsync();root.Children.Add(_refresh);
        _grid=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserResizeColumns=true,CanUserSortColumns=true,SelectionMode=DataGridSelectionMode.Single,SelectionUnit=DataGridSelectionUnit.FullRow,Background=Panel,Foreground=Brushes.White,BorderBrush=Border,GridLinesVisibility=DataGridGridLinesVisibility.All,HorizontalGridLinesBrush=Border,VerticalGridLinesBrush=Border,RowBackground=Bg,AlternatingRowBackground=Panel};
        _grid.Columns.Add(Column(UiText.T("項番","No."),nameof(Row.No),55));_grid.Columns.Add(Column(UiText.T("端末ID","Device ID"),nameof(Row.DeviceId),110));_grid.Columns.Add(Column(UiText.T("端末名","Device name"),nameof(Row.DeviceName),190));_grid.Columns.Add(Column(UiText.T("種類","Client"),nameof(Row.Client),120));_grid.Columns.Add(Column(UiText.T("接続日時","Connected"),nameof(Row.Connected),165));_grid.Columns.Add(Column(UiText.T("切断日時","Disconnected"),nameof(Row.Disconnected),165));_grid.Columns.Add(Column(UiText.T("最終確認","Last seen"),nameof(Row.LastSeen),165));_grid.Columns.Add(Column(UiText.T("状態","Status"),nameof(Row.Status),90));_grid.ColumnHeaderStyle=HeaderStyle();_grid.RowStyle=RowStyle();_grid.CellStyle=CellStyle();Grid.SetRow(_grid,1);root.Children.Add(_grid);
        _status=new TextBlock{Margin=new Thickness(0,8,0,0),Foreground=Brushes.White};Grid.SetRow(_status,2);root.Children.Add(_status);

        _loadingOverlay.Background=new SolidColorBrush(Color.FromArgb(210,8,11,16));
        _loadingOverlay.Visibility=Visibility.Collapsed;
        var card=new Border{Background=new SolidColorBrush(Color.FromRgb(26,30,37)),BorderBrush=Border,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Padding=new Thickness(38),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,MinWidth=620};
        var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
        _loadingTitle.Text=UiText.T("接続履歴を確認しています…","Checking connection history...");
        _loadingTitle.FontSize=24;_loadingTitle.FontWeight=FontWeights.Bold;_loadingTitle.TextAlignment=TextAlignment.Center;
        stack.Children.Add(_loadingTitle);
        _loadingDetail.Text=UiText.T("接続端末、接続日時、最終確認状態を取得しています","Loading devices, connection times and last-seen status");
        _loadingDetail.Margin=new Thickness(0,14,0,22);_loadingDetail.Foreground=Brushes.Gainsboro;_loadingDetail.TextAlignment=TextAlignment.Center;
        stack.Children.Add(_loadingDetail);
        _loadingProgress.Foreground=new SolidColorBrush(Color.FromRgb(36,105,88));_loadingProgress.Background=new SolidColorBrush(Color.FromRgb(58,64,74));
        stack.Children.Add(_loadingProgress);
        _retryButton.Content=UiText.T("再試行","Retry");_retryButton.Margin=new Thickness(0,18,0,0);_retryButton.Padding=new Thickness(18,8,18,8);_retryButton.Visibility=Visibility.Collapsed;_retryButton.Click+=async(_,_)=>await ReloadAsync();
        stack.Children.Add(_retryButton);card.Child=stack;_loadingOverlay.Child=card;Grid.SetRow(_loadingOverlay,1);System.Windows.Controls.Panel.SetZIndex(_loadingOverlay,10);root.Children.Add(_loadingOverlay);

        Content=root;
        UiText.ApplyToWindow(this);
        Loaded+=async(_,_)=>{if(!_loadedOnce)await ReloadAsync();};
    }
    private static Style HeaderStyle()
    {
        var style=new Style(typeof(DataGridColumnHeader));
        style.Setters.Add(new Setter(Control.BackgroundProperty,new SolidColorBrush(Color.FromRgb(31,35,43))));
        style.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));
        style.Setters.Add(new Setter(Control.BorderBrushProperty,Border));
        style.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.SemiBold));
        style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,6,8,6)));
        return style;
    }
    private static Style CellStyle()
    {
        var style=new Style(typeof(DataGridCell));
        style.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));
        style.Setters.Add(new Setter(Control.BorderBrushProperty,Border));
        style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(6,3,6,3)));
        return style;
    }
    private static Style RowStyle()
    {
        var style=new Style(typeof(DataGridRow));
        style.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));
        var selected=new Trigger{Property=DataGridRow.IsSelectedProperty,Value=true};
        selected.Setters.Add(new Setter(Control.BackgroundProperty,new SolidColorBrush(Color.FromRgb(31,91,77))));
        selected.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));
        style.Triggers.Add(selected);
        return style;
    }
    private static DataGridTextColumn Column(string header,string path,double width)=>new(){Header=header,Binding=new Binding(path),Width=new DataGridLength(width),MinWidth=Math.Min(width,55)};
    private async Task ReloadAsync()
    {
        if(_busy)return;
        _busy=true;_refresh.IsEnabled=false;_grid.IsEnabled=false;
        _loadingOverlay.Visibility=Visibility.Visible;_loadingProgress.Visibility=Visibility.Visible;_retryButton.Visibility=Visibility.Collapsed;
        _loadingTitle.Text=UiText.T("接続履歴を確認しています…","Checking connection history...");
        _loadingDetail.Text=UiText.T("接続端末、接続日時、最終確認状態を取得しています","Loading devices, connection times and last-seen status");
        _status.Text=UiText.T("接続履歴を取得中…","Loading connection history...");
        try
        {
            var values=await _service.ListConnectionsAsync(CancellationToken.None);
            var now=DateTime.UtcNow;
            _grid.ItemsSource=values.Select((x,i)=>new Row(i+1,x,now)).ToList();
            _status.Text=UiText.T($"{values.Count} 件の接続履歴",$"{values.Count} connection record(s)");
            _loadedOnce=true;_loadingOverlay.Visibility=Visibility.Collapsed;
        }
        catch(Exception ex)
        {
            _status.Text=UiText.T("取得失敗: ","Load failed: ")+ex.Message;
            _loadingTitle.Text=UiText.T("接続履歴を取得できませんでした","Could not load connection history");
            _loadingDetail.Text=ex.Message;_loadingProgress.Visibility=Visibility.Collapsed;_retryButton.Visibility=Visibility.Visible;
        }
        finally
        {
            _busy=false;_refresh.IsEnabled=true;_grid.IsEnabled=true;
        }
    }
    private sealed class Row
    {
        public Row(int no,CloudConnectionInfo x,DateTime now){No=no;DeviceId=x.DeviceId;DeviceName=x.DeviceName;Client=string.IsNullOrWhiteSpace(x.Client)?x.Platform:$"{x.Client} / {x.Platform}";Connected=Local(x.ConnectedAtUtc);Disconnected=x.DisconnectedAtUtc is DateTime d?Local(d):"-";LastSeen=Local(x.LastSeenAtUtc);Status=x.DisconnectedAtUtc is not null?UiText.T("切断","Disconnected"):(now-x.LastSeenAtUtc.ToUniversalTime())<TimeSpan.FromMinutes(10)?UiText.T("接続中","Connected"):UiText.T("確認待ち","Stale");}
        public int No{get;} public string DeviceId{get;} public string DeviceName{get;} public string Client{get;} public string Connected{get;} public string Disconnected{get;} public string LastSeen{get;} public string Status{get;}
        private static string Local(DateTime value)=>value==default?"-":value.ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss");
    }
}
