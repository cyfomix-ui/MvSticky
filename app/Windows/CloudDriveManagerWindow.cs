using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MvSticky.Cloud;
using MvSticky.Models;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class CloudDriveManagerWindow : Window
{
    private readonly ICloudTransferService _service;
    private readonly Func<Guid, IProgress<CloudTransferProgress>, Task<bool>> _resync;
    private readonly Func<Guid, IProgress<CloudTransferProgress>, Task<bool>> _forceResync;
    private readonly Func<Guid, IProgress<CloudTransferProgress>, Task<bool>> _delete;
    private readonly Func<IReadOnlyList<CloudManagedNoteInfo>> _localNotes;
    private readonly Func<Guid, bool> _showLocalNote;
    private readonly SettingsStore _settingsStore = new();
    private readonly AppSettings _settings;
    private readonly DataGrid _grid;
    private readonly ColumnDefinition _detailColumn;
    private readonly ObservableCollection<CloudDriveManagerRow> _visibleRows = new();
    private readonly List<CloudDriveManagerRow> _parents = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _quota = new();
    private readonly TextBlock _transferSpeed = new();
    private readonly TextBlock _versionDriveInfo = new();
    private readonly Button _accountButton = new();
    private readonly TextBlock _accountInitial = new();
    private readonly TextBlock _accountName = new();
    private readonly Image _accountImage = new();
    private readonly TextBlock _summary = new();
    private readonly TextBlock _detailTitle = new();
    private readonly TextBlock _details = new();
    private readonly TextBlock _thumbnailStatus = new();
    private readonly TextBox _search = new();
    private readonly ComboBox _filter = new();
    private readonly ProgressBar _progress = new() { Minimum = 0, Maximum = 100, Height = 16, Visibility = Visibility.Collapsed };
    private readonly Border _loadingOverlay = new();
    private readonly TextBlock _loadingTitle = new();
    private readonly TextBlock _loadingDetail = new();
    private readonly ProgressBar _loadingProgress = new() { IsIndeterminate = true, Height = 12, Width = 320 };
    private readonly Button _loadingRetryButton = new();
    private readonly List<Control> _interactiveControls = new();
    private readonly WrapPanel _thumbnailPanel = new() { Orientation = Orientation.Horizontal };
    private readonly ProgressBar _detailLoadingBar = new() { Minimum = 0, Maximum = 100, Height = 8, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button _showButton;
    private readonly Button _syncButton;
    private readonly Button _forceTransferButton;
    private readonly Button _deleteButton;
    private readonly Button _restoreOrphanButton;
    private readonly Button _restoreAllOrphansButton;
    private readonly Button _repairConsistencyButton;
    private readonly Button _copyButton;
    private bool _busy;
    private bool _loadingChecks;
    private bool _restoringSelection;
    private double _fontScale;
    private double _lastVerticalOffset;
    private double _lastHorizontalOffset;
    private CancellationTokenSource? _detailCts;
    private ScrollViewer? _gridScrollViewer;
    private Stopwatch? _transferStopwatch;
    private long _lastTransferredBytes;
    private CancellationTokenSource? _reloadCts;
    private bool _initialLoadCompleted;
    private bool _closed;
    private DriveDiagnosticsSummary _lastDriveDiagnosticsSummary = DriveDiagnosticsSummary.Empty;
    private DateTime? _lastDriveAccessAt;

    private static readonly HttpClient AccountImageHttp = new() { Timeout = TimeSpan.FromSeconds(15) };

    private static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(12, 14, 18));
    private static readonly Brush Panel = new SolidColorBrush(Color.FromRgb(24, 28, 34));
    private static readonly Brush PanelAlt = new SolidColorBrush(Color.FromRgb(31, 36, 44));
    private static readonly Brush Border = new SolidColorBrush(Color.FromRgb(90, 96, 108));
    private static readonly Brush Header = new SolidColorBrush(Color.FromRgb(46, 52, 62));
    private static readonly Brush HeaderAlt = new SolidColorBrush(Color.FromRgb(58, 64, 74));
    private static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(36, 105, 88));
    private static readonly Brush Input = new SolidColorBrush(Color.FromRgb(58, 64, 74));
    private static readonly Brush Selection = new SolidColorBrush(Color.FromRgb(76, 86, 100));

    public CloudDriveManagerWindow(ICloudTransferService service, Func<Guid, IProgress<CloudTransferProgress>, Task<bool>> resync, Func<Guid, IProgress<CloudTransferProgress>, Task<bool>> forceResync, Func<Guid, IProgress<CloudTransferProgress>, Task<bool>> delete, Func<IReadOnlyList<CloudManagedNoteInfo>> localNotes, Func<Guid, bool> showLocalNote)
    {
        _service = service;
        _resync = resync;
        _forceResync = forceResync;
        _delete = delete;
        _localNotes = localNotes;
        _showLocalNote = showLocalNote;
        _settings = _settingsStore.Load();
        _fontScale = Math.Clamp(_settings.CloudDriveManagerFontScale <= 0 ? 1.0 : _settings.CloudDriveManagerFontScale, 0.85, 1.8);

        UpdateWindowVersionAndDriveAccess(null);
        Width = _settings.CloudDriveManagerWindowWidth > 640 ? _settings.CloudDriveManagerWindowWidth : 1120;
        Height = _settings.CloudDriveManagerWindowHeight > 440 ? _settings.CloudDriveManagerWindowHeight : 760;
        MinWidth = 860;
        MinHeight = 560;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Bg;
        Foreground = Brushes.White;
        if (double.IsFinite(_settings.CloudDriveManagerWindowLeft) && double.IsFinite(_settings.CloudDriveManagerWindowTop)
            && _settings.CloudDriveManagerWindowLeft >= 0 && _settings.CloudDriveManagerWindowTop >= 0)
        {
            Left = _settings.CloudDriveManagerWindowLeft;
            Top = _settings.CloudDriveManagerWindowTop;
            WindowStartupLocation = WindowStartupLocation.Manual;
        }

        PreviewMouseWheel += OnPreviewMouseWheel;
        Closing += OnClosingSave;
        Loaded += async (_, _) => await LoadAccountProfileAsync();
        Closed += (_, _) => { _closed = true; _reloadCts?.Cancel(); _detailCts?.Cancel(); };

        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var commandPanel = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        var refresh = CreateActionButton(UiText.T("更新", "Refresh"));
        refresh.Click += async (_, _) => await ReloadAsync();
        commandPanel.Children.Add(refresh);
        var expand = CreateActionButton(UiText.T("すべて展開", "Expand all"));
        expand.Click += (_, _) => { foreach (var p in _parents) p.IsExpanded = true; RebuildVisible(); };
        commandPanel.Children.Add(expand);
        var collapse = CreateActionButton(UiText.T("すべて折り畳む", "Collapse all"));
        collapse.Click += (_, _) => { foreach (var p in _parents) p.IsExpanded = false; RebuildVisible(); };
        commandPanel.Children.Add(collapse);
        var trash = CreateActionButton("🗑");
        trash.ToolTip = UiText.T("ドライブのゴミ箱を開く", "Open Drive trash");
        trash.Click += (_, _) => new CloudTrashManagerWindow(_service) { Owner = this }.Show();
        commandPanel.Children.Add(trash);
        var diagnostics = CreateActionButton(UiText.T("Drive診断をコピー", "Copy Drive diagnostics"));
        diagnostics.Click += async (_, _) =>
        {
            try
            {
                var text = await _service.GetDriveDiagnosticsAsync(CancellationToken.None);
                Clipboard.SetText(text);
                _transferSpeed.Text = UiText.T("Drive診断をコピーしました", "Drive diagnostics copied");
            }
            catch (Exception ex) { _transferSpeed.Text = ex.Message; }
        };
        commandPanel.Children.Add(diagnostics);
        _restoreAllOrphansButton = CreateActionButton(UiText.T("孤立JSONを一括復旧", "Restore all orphan JSON"));
        _restoreAllOrphansButton.ToolTip = UiText.T("manifestから外れたDrive JSONを、削除せずまとめてmanifest.jsonへ再登録します", "Register all Drive JSON files that are outside manifest.json back into manifest.json without deleting files");
        _restoreAllOrphansButton.Click += async (_, _) => await RestoreAllOrphansAsync();
        commandPanel.Children.Add(_restoreAllOrphansButton);
        _repairConsistencyButton = CreateActionButton(UiText.T("Drive整合性を修復", "Repair Drive consistency"));
        _repairConsistencyButton.ToolTip = UiText.T("欠損JSONはPC原本から再転送し、残る壊れたmanifest参照と孤立JSONをバックアップ付きで整合させます", "Re-transfer missing JSON from PC sources, then repair stale manifest references and orphan JSON with a manifest backup");
        _repairConsistencyButton.Click += async (_, _) => await RepairDriveConsistencyAsync();
        commandPanel.Children.Add(_repairConsistencyButton);
        _interactiveControls.AddRange(new Control[] { refresh, expand, collapse, trash, diagnostics, _restoreAllOrphansButton, _repairConsistencyButton });
        top.Children.Add(commandPanel);

        var searchPanel = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        ConfigureTextBox(_search, 240, UiText.T("タイトル、ファイル名、NoteIdを検索", "Search title, file or NoteId"));
        _search.Margin = new Thickness(0, 0, 6, 0);
        _search.TextChanged += (_, _) => RebuildVisible();
        searchPanel.Children.Add(_search);
        ConfigureComboBox(_filter, 180);
        _filter.ItemsSource = new[]
        {
            UiText.T("すべて", "All"), UiText.T("問題あり", "Problems"), UiText.T("転送中", "Transferring"),
            UiText.T("一部同期", "Partial"), UiText.T("PCのみ", "PC only"), UiText.T("Driveのみ", "Drive only"),
            UiText.T("転送失敗", "Failed"), UiText.T("同期済み", "Synced"), UiText.T("孤立JSON", "Orphan JSON"), UiText.T("JSON欠損", "Missing JSON")
        };
        _filter.SelectedIndex = 0;
        _filter.SelectionChanged += (_, _) => RebuildVisible();
        searchPanel.Children.Add(_filter);
        _interactiveControls.Add(_search);
        _interactiveControls.Add(_filter);
        Grid.SetColumn(searchPanel, 1);
        top.Children.Add(searchPanel);

        var rightHost = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MinWidth = 390 };
        var rightInfo = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MinWidth = 300 };
        _quota.Foreground = Brushes.Gainsboro;
        _quota.TextAlignment = TextAlignment.Right;
        _quota.TextTrimming = TextTrimming.CharacterEllipsis;
        rightInfo.Children.Add(_quota);
        _transferSpeed.Foreground = new SolidColorBrush(Color.FromRgb(122, 220, 180));
        _transferSpeed.Text = UiText.T("転送：待機中", "Transfer: idle");
        _transferSpeed.TextAlignment = TextAlignment.Right;
        _transferSpeed.TextTrimming = TextTrimming.CharacterEllipsis;
        _transferSpeed.ToolTip = _transferSpeed.Text;
        rightInfo.Children.Add(_transferSpeed);
        _versionDriveInfo.Foreground = Brushes.Gainsboro;
        _versionDriveInfo.TextAlignment = TextAlignment.Right;
        _versionDriveInfo.TextTrimming = TextTrimming.CharacterEllipsis;
        _versionDriveInfo.Text = UiText.T($"MvSticky v{GetApplicationVersion()} / Drive未確認", $"MvSticky v{GetApplicationVersion()} / Drive not checked");
        rightInfo.Children.Add(_versionDriveInfo);
        ConfigureAccountButton();
        rightHost.Children.Add(rightInfo);
        rightHost.Children.Add(_accountButton);
        Grid.SetColumn(rightHost, 2);
        top.Children.Add(rightHost);
        root.Children.Add(top);

        _summary.Margin = new Thickness(2, 0, 0, 8);
        _summary.Foreground = Brushes.Gainsboro;
        _summary.TextWrapping = TextWrapping.Wrap;
        Grid.SetRow(_summary, 1);
        root.Children.Add(_summary);

        var center = new Grid();
        center.ColumnDefinitions.Add(new ColumnDefinition());
        center.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _detailColumn = new ColumnDefinition { Width = new GridLength(_settings.CloudDriveManagerDetailWidth > 280 ? _settings.CloudDriveManagerDetailWidth : 420) };
        center.ColumnDefinitions.Add(_detailColumn);

        _grid = CreateGrid();
        _grid.SelectionChanged += OnSelectionChanged;
        _grid.MouseDoubleClick += (_, _) => ShowSelectedNote();
        _grid.KeyDown += (_, e) => { if (e.Key == Key.Enter) { ShowSelectedNote(); e.Handled = true; } };
        _grid.ContextMenu = CreateGridContextMenu();
        center.Children.Add(_grid);

        var splitter = new GridSplitter
        {
            Width = 6,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = HeaderAlt,
            BorderBrush = Border,
            BorderThickness = new Thickness(1, 0, 1, 0),
            ShowsPreview = true,
            ResizeBehavior = GridResizeBehavior.PreviousAndNext,
            ResizeDirection = GridResizeDirection.Columns,
            Margin = new Thickness(8, 0, 8, 0)
        };
        Grid.SetColumn(splitter, 1);
        center.Children.Add(splitter);

        var detailPanel = new Border
        {
            Background = Panel,
            BorderBrush = Border,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12)
        };
        Grid.SetColumn(detailPanel, 2);
        center.Children.Add(detailPanel);

        var detailGrid = new Grid();
        detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        detailGrid.RowDefinitions.Add(new RowDefinition());
        detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        detailPanel.Child = detailGrid;

        var detailHeader = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        detailHeader.ColumnDefinitions.Add(new ColumnDefinition());
        detailHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _detailTitle.Text = UiText.T("詳細", "Details");
        _detailTitle.FontWeight = FontWeights.Bold;
        _detailTitle.VerticalAlignment = VerticalAlignment.Center;
        _detailTitle.Foreground = Brushes.White;
        detailHeader.Children.Add(_detailTitle);

        var detailButtons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        _showButton = CreateActionButton(UiText.T("付箋を表示", "Show note"));
        _showButton.Click += (_, _) => ShowSelectedNote();
        detailButtons.Children.Add(_showButton);
        _syncButton = CreateActionButton(UiText.T("再同期", "Resync"));
        _syncButton.Click += async (_, _) => { if (_grid.SelectedItem is CloudDriveManagerRow r) await EnableCloudAsync(r); };
        detailButtons.Children.Add(_syncButton);
        _forceTransferButton = CreateActionButton(UiText.T("選択を強制転送", "Force transfer selected"));
        _forceTransferButton.ToolTip = UiText.T("選択した子項目を含む付箋一式をDriveへ再転送します", "Re-upload the complete note containing the selected item");
        _forceTransferButton.Click += async (_, _) => { if (_grid.SelectedItem is CloudDriveManagerRow r) await ForceTransferAsync(r); };
        detailButtons.Children.Add(_forceTransferButton);
        _restoreOrphanButton = CreateActionButton(UiText.T("manifestへ復旧", "Restore to manifest"));
        _restoreOrphanButton.ToolTip = UiText.T("選択した孤立JSONを削除せずmanifest.jsonへ再登録します", "Register the selected orphan JSON back into manifest.json without deleting files");
        _restoreOrphanButton.Click += async (_, _) => { if (_grid.SelectedItem is CloudDriveManagerRow r) await RestoreOrphanAsync(r); };
        detailButtons.Children.Add(_restoreOrphanButton);
        _deleteButton = CreateActionButton(UiText.T("ゴミ箱へ移動", "Move to trash"));
        _deleteButton.Click += async (_, _) => { if (_grid.SelectedItem is CloudDriveManagerRow r) await DisableCloudAsync(r); };
        detailButtons.Children.Add(_deleteButton);
        _copyButton = CreateActionButton(UiText.T("詳細をコピー", "Copy details"));
        _copyButton.Click += (_, _) => Clipboard.SetText(_details.Text ?? string.Empty);
        detailButtons.Children.Add(_copyButton);
        _interactiveControls.AddRange(new Control[] { _showButton, _syncButton, _forceTransferButton, _restoreOrphanButton, _deleteButton, _copyButton });
        Grid.SetColumn(detailButtons, 1);
        detailHeader.Children.Add(detailButtons);
        detailGrid.Children.Add(detailHeader);

        var detailScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = BuildDetailContent()
        };
        Grid.SetRow(detailScroll, 1);
        detailGrid.Children.Add(detailScroll);

        Grid.SetRow(_detailLoadingBar, 2);
        _detailLoadingBar.Foreground = Accent;
        _detailLoadingBar.Background = HeaderAlt;
        detailGrid.Children.Add(_detailLoadingBar);

        Grid.SetRow(center, 2);
        root.Children.Add(center);

        _loadingOverlay.Background = new SolidColorBrush(Color.FromArgb(205, 8, 11, 16));
        _loadingOverlay.Visibility = Visibility.Collapsed;
        _loadingOverlay.HorizontalAlignment = HorizontalAlignment.Stretch;
        _loadingOverlay.VerticalAlignment = VerticalAlignment.Stretch;
        var overlayCard = new Border { Background = Panel, BorderBrush = Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(34), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MinWidth = 430 };
        var overlayStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        _loadingTitle.Text = UiText.T("Google Driveの状態を確認しています…", "Checking Google Drive status...");
        _loadingTitle.FontSize = 21;
        _loadingTitle.FontWeight = FontWeights.Bold;
        _loadingTitle.TextAlignment = TextAlignment.Center;
        overlayStack.Children.Add(_loadingTitle);
        _loadingDetail.Text = UiText.T("付箋JSON、プレビュー、メディア情報を照合しています", "Reconciling note JSON, previews and media metadata");
        _loadingDetail.Margin = new Thickness(0, 10, 0, 18);
        _loadingDetail.Foreground = Brushes.Gainsboro;
        _loadingDetail.TextAlignment = TextAlignment.Center;
        _loadingDetail.TextWrapping = TextWrapping.Wrap;
        overlayStack.Children.Add(_loadingDetail);
        _loadingProgress.Foreground = Accent;
        _loadingProgress.Background = HeaderAlt;
        overlayStack.Children.Add(_loadingProgress);
        _loadingRetryButton.Content = UiText.T("再試行", "Retry");
        _loadingRetryButton.Margin = new Thickness(0, 18, 0, 0);
        _loadingRetryButton.Padding = new Thickness(18, 8, 18, 8);
        _loadingRetryButton.Visibility = Visibility.Collapsed;
        _loadingRetryButton.Click += async (_, _) => await ReloadAsync();
        overlayStack.Children.Add(_loadingRetryButton);
        overlayCard.Child = overlayStack;
        _loadingOverlay.Child = overlayCard;
        Grid.SetRow(_loadingOverlay, 2);
        System.Windows.Controls.Panel.SetZIndex(_loadingOverlay, 20);
        root.Children.Add(_loadingOverlay);

        var bottom = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        bottom.ColumnDefinitions.Add(new ColumnDefinition());
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        _status.VerticalAlignment = VerticalAlignment.Center;
        bottom.Children.Add(_status);
        _progress.Foreground = Accent;
        _progress.Background = HeaderAlt;
        Grid.SetColumn(_progress, 1);
        bottom.Children.Add(_progress);
        Grid.SetRow(bottom, 3);
        root.Children.Add(bottom);

        Content = root;
        UiText.ApplyToWindow(this);
        ApplyFontScale();
        Loaded += async (_, _) =>
        {
            _gridScrollViewer = FindDescendant<ScrollViewer>(_grid);
            await ReloadAsync();
        };
    }

    private UIElement BuildDetailContent()
    {
        var stack = new StackPanel();
        _details.TextWrapping = TextWrapping.Wrap;
        _details.Foreground = Brushes.Gainsboro;
        stack.Children.Add(_details);
        _thumbnailStatus.Margin = new Thickness(0, 12, 0, 6);
        _thumbnailStatus.Foreground = Brushes.Gainsboro;
        stack.Children.Add(_thumbnailStatus);
        var thumbScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _thumbnailPanel,
            Margin = new Thickness(0, 0, 0, 6)
        };
        stack.Children.Add(thumbScroll);
        return stack;
    }


    private static string GetApplicationVersion()
    {
        var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";
        var plus = version.IndexOf('+');
        if (plus >= 0) version = version[..plus];
        version = version.Trim();
        return version.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? version[1..].Trim() : version;
    }

    private void MarkDriveAccessed()
    {
        _lastDriveAccessAt = DateTime.Now;
        UpdateWindowVersionAndDriveAccess(_lastDriveAccessAt);
    }

    private void UpdateWindowVersionAndDriveAccess(DateTime? accessedAt)
    {
        var version = GetApplicationVersion();
        var accessText = accessedAt is null ? UiText.T("Drive未確認", "Drive not checked") : UiText.T($"Drive確認 {accessedAt:yyyy/MM/dd HH:mm:ss}", $"Drive checked {accessedAt:yyyy/MM/dd HH:mm:ss}");
        Title = UiText.T($"MvSticky v{version} ドライブを管理 - {accessText}", $"MvSticky v{version} Drive Manager - {accessText}");
        if (_versionDriveInfo is not null)
        {
            _versionDriveInfo.Text = UiText.T($"MvSticky v{version} / {accessText}", $"MvSticky v{version} / {accessText}");
            _versionDriveInfo.ToolTip = _versionDriveInfo.Text;
        }
    }

    private void ConfigureAccountButton()
    {
        _accountButton.MinWidth = 78;
        _accountButton.Height = 58;
        _accountButton.Padding = new Thickness(6, 4, 6, 4);
        _accountButton.Margin = new Thickness(10, 0, 0, 0);
        _accountButton.Background = new SolidColorBrush(Color.FromRgb(28, 31, 38));
        _accountButton.BorderBrush = new SolidColorBrush(Color.FromRgb(99, 109, 128));
        _accountButton.BorderThickness = new Thickness(1);
        _accountButton.ToolTip = UiText.T("Googleアカウント", "Google account");
        _accountButton.IsEnabled = _service is ICloudAccountSessionService;

        var clip = new EllipseGeometry(new Point(17, 17), 17, 17);
        _accountImage.Width = 34;
        _accountImage.Height = 34;
        _accountImage.Stretch = Stretch.UniformToFill;
        _accountImage.Clip = clip;
        _accountImage.Visibility = Visibility.Collapsed;
        _accountInitial.FontSize = 16;
        _accountInitial.FontWeight = FontWeights.SemiBold;
        _accountInitial.Foreground = Brushes.WhiteSmoke;
        _accountInitial.HorizontalAlignment = HorizontalAlignment.Center;
        _accountInitial.VerticalAlignment = VerticalAlignment.Center;
        _accountInitial.Text = "G";
        _accountName.FontSize = 10;
        _accountName.Foreground = Brushes.Gainsboro;
        _accountName.TextAlignment = TextAlignment.Center;
        _accountName.TextTrimming = TextTrimming.CharacterEllipsis;
        _accountName.MaxWidth = 90;
        _accountName.Text = UiText.T("未接続", "No account");
        var avatar = new Grid { Width = 34, Height = 34, HorizontalAlignment = HorizontalAlignment.Center };
        avatar.Children.Add(_accountInitial);
        avatar.Children.Add(_accountImage);
        var content = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center };
        content.Children.Add(avatar);
        content.Children.Add(_accountName);
        _accountButton.Content = content;
        _accountButton.Click += async (_, _) => await SelectAccountFromManagerAsync();
    }

    private async Task LoadAccountProfileAsync()
    {
        if (_service is not ICloudAccountSessionService session) return;
        try
        {
            await ApplyAccountProfileAsync(await session.GetActiveAccountProfileAsync(CancellationToken.None));
        }
        catch
        {
            _accountInitial.Text = "G";
            _accountName.Text = UiText.T("未接続", "No account");
            _accountImage.Visibility = Visibility.Collapsed;
        }
    }

    private async Task SelectAccountFromManagerAsync()
    {
        if (_service is not ICloudAccountSessionService session || _busy) return;
        _accountButton.IsEnabled = false;
        try
        {
            var profile = await session.SelectAccountAsync(CancellationToken.None);
            await ApplyAccountProfileAsync(profile);
            await ReloadAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _transferSpeed.Text = ex.Message; }
        finally { _accountButton.IsEnabled = true; }
    }

    private async Task ApplyAccountProfileAsync(CloudAccountProfile? profile)
    {
        var label = profile?.DisplayName;
        if (string.IsNullOrWhiteSpace(label)) label = profile?.Email;
        var safeLabel = ShortAccountLabel(label);
        _accountInitial.Text = string.IsNullOrWhiteSpace(label) ? "G" : label.Trim()[0].ToString().ToUpperInvariant();
        _accountName.Text = string.IsNullOrWhiteSpace(safeLabel) ? UiText.T("未接続", "No account") : safeLabel;
        _accountButton.ToolTip = string.IsNullOrWhiteSpace(profile?.Email)
            ? UiText.T("Googleアカウント", "Google account")
            : profile!.Email + "\n" + UiText.T("クリックしてアカウントを選択", "Click to select an account");
        _accountImage.Visibility = Visibility.Collapsed;
        _accountImage.Source = null;
        if (string.IsNullOrWhiteSpace(profile?.PictureUrl)) return;
        try
        {
            var bytes = await AccountImageHttp.GetByteArrayAsync(profile.PictureUrl);
            using var stream = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            _accountImage.Source = bitmap;
            _accountImage.Visibility = Visibility.Visible;
        }
        catch
        {
            _accountImage.Source = null;
            _accountImage.Visibility = Visibility.Collapsed;
        }
    }

    private static string ShortAccountLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return string.Empty;
        var trimmed = label.Trim();
        var at = trimmed.IndexOf('@');
        if (at > 0) trimmed = trimmed[..at];
        return trimmed.Length <= 12 ? trimmed : trimmed[..12] + "…";
    }

    private sealed record DriveDiagnosticsSummary(int ManifestEntries, int NotesJsonFiles, int OrphanJson, int MissingJson)
    {
        internal static readonly DriveDiagnosticsSummary Empty = new(0, 0, 0, 0);

        internal static DriveDiagnosticsSummary Parse(string text)
        {
            return new DriveDiagnosticsSummary(
                ReadInt(text, "SelectedManifestEntries"),
                ReadInt(text, "SelectedNotesJsonFiles"),
                ReadInt(text, "SelectedOrphanJson"),
                ReadInt(text, "SelectedMissingJson"));
        }

        private static int ReadInt(string text, string key)
        {
            foreach (var line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = line.Trim();
                if (!trimmed.StartsWith(key + ":", StringComparison.OrdinalIgnoreCase)) continue;
                return int.TryParse(trimmed[(key.Length + 1)..].Trim(), out var value) ? value : 0;
            }
            return 0;
        }
    }

    private DataGrid CreateGrid()
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = false,
            SelectionMode = DataGridSelectionMode.Single,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            Background = Panel,
            Foreground = Brushes.White,
            BorderBrush = Border,
            GridLinesVisibility = DataGridGridLinesVisibility.All,
            HorizontalGridLinesBrush = Border,
            VerticalGridLinesBrush = Border,
            RowBackground = Bg,
            AlternatingRowBackground = PanelAlt,
            EnableRowVirtualization = true,
            EnableColumnVirtualization = true,
            ItemsSource = _visibleRows,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        grid.SetValue(VirtualizingPanel.IsVirtualizingProperty, true);
        grid.SetValue(VirtualizingPanel.VirtualizationModeProperty, VirtualizationMode.Recycling);
        grid.ColumnHeaderStyle = CreateColumnHeaderStyle();
        grid.CellStyle = CreateCellStyle();
        grid.RowStyle = CreateRowStyle();
        grid.Resources[typeof(ScrollBar)] = CreateScrollBarStyle();
        grid.Resources[typeof(Thumb)] = CreateThumbStyle();
        grid.Resources[typeof(RepeatButton)] = CreateRepeatButtonStyle();
        grid.Columns.Add(ExpandColumn());
        grid.Columns.Add(StatusColumn());
        grid.Columns.Add(TextColumn(UiText.T("付箋 / ファイル", "Note / File"), nameof(CloudDriveManagerRow.DisplayTitle), 250));
        grid.Columns.Add(TextColumn(UiText.T("種類", "Type"), nameof(CloudDriveManagerRow.Kind), 120));
        grid.Columns.Add(TextColumn(UiText.T("ファイル", "File"), nameof(CloudDriveManagerRow.FileName), 190));
        grid.Columns.Add(TextColumn(UiText.T("サイズ", "Size"), nameof(CloudDriveManagerRow.SizeText), 90));
        grid.Columns.Add(TextColumn(UiText.T("更新", "Updated"), nameof(CloudDriveManagerRow.UpdatedText), 140));
        grid.Columns.Add(CloudColumn());
        return grid;
    }

    private async Task ReloadAsync()
    {
        if (_busy || _closed) return;
        _reloadCts?.Cancel();
        _reloadCts = new CancellationTokenSource();
        var token = _reloadCts.Token;
        var selected = (_grid.SelectedItem as CloudDriveManagerRow)?.Key;
        var expanded = _parents.Where(x => x.IsExpanded).Select(x => x.NoteId).ToHashSet();
        CaptureGridOffsets();
        SetBusy(true, UiText.T("Driveを確認中", "Checking Drive"));
        ShowLoadingOverlay(UiText.T("認証確認中", "Checking authentication"), false);
        _loadingChecks = true;
        try
        {
            token.ThrowIfCancellationRequested();
            ShowLoadingOverlay(UiText.T("容量確認中", "Checking storage quota"), false);
            try { _quota.Text = FormatQuota(await _service.GetDriveQuotaAsync(token)); }
            catch (OperationCanceledException) { throw; }
            catch { _quota.Text = UiText.T("容量取得不可", "Storage unavailable"); }

            ShowLoadingOverlay(UiText.T("Drive診断取得中", "Loading Drive diagnostics"), false);
            try
            {
                _lastDriveDiagnosticsSummary = DriveDiagnosticsSummary.Parse(await _service.GetDriveDiagnosticsAsync(token));
                MarkDriveAccessed();
            }
            catch (OperationCanceledException) { throw; }
            catch { _lastDriveDiagnosticsSummary = DriveDiagnosticsSummary.Empty; }

            ShowLoadingOverlay(UiText.T("manifest・付箋一覧取得中", "Loading manifest and note list"), false);
            var drive = await _service.ListManagedNotesAsync(token);
            MarkDriveAccessed();
            var locals = _localNotes();
            // A duplicated local NoteId must not make Drive Manager unusable. This can happen
            // when an old/imported note record remains alongside the currently visible note.
            // Prefer the newest local state and keep the manager available so the user can
            // inspect/repair Drive data instead of failing at ToDictionary().
            var localMap = locals
                .GroupBy(x => x.NoteId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.UpdatedAt)
                          .ThenByDescending(x => x.TransferredAtUtc)
                          .First());
            var driveMap = drive.GroupBy(x => x.NoteId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.IsOrphanJson).First());
            var ids = localMap.Keys.Union(driveMap.Keys).OrderBy(x => x).ToList();
            _parents.Clear();

            var processed = 0;
            foreach (var id in ids)
            {
                token.ThrowIfCancellationRequested();
                processed++;
                ShowLoadingOverlay(UiText.T($"メディア照合中　{processed} / {ids.Count}付箋", $"Reconciling media  {processed} / {ids.Count} notes"), false);
                localMap.TryGetValue(id, out var l);
                driveMap.TryGetValue(id, out var d);
                var source = d?.NoteJsonExists == true ? d : l ?? d!;
                var existsPc = l is not null;
                var driveJson = d?.NoteJsonExists == true;
                var manifestContains = d?.ManifestContainsNote ?? driveJson;
                var managed = (d?.ManagedMedia?.Count > 0 ? d.ManagedMedia : l?.ManagedMedia) ?? Array.Empty<CloudManagedMediaInfo>();
                var declared = (d?.Media?.Count > 0 ? d.Media : l?.Media) ?? Array.Empty<CloudMediaReference>();

                var files = new List<CloudManagerFileState>
                {
                    new()
                    {
                        RelativePath = $"notes/{id:D}.json",
                        FileName = $"{id:D}.json",
                        Kind = UiText.T("付箋JSON", "Note JSON"),
                        ExistsOnDrive = driveJson,
                        Required = true,
                        DriveFileId = d?.NoteJsonFileId ?? string.Empty
                    }
                };

                foreach (var m in managed.Count > 0
                             ? managed
                             : declared.Select(x => new CloudManagedMediaInfo
                             {
                                 RelativePath = x.RelativePath,
                                 Category = x.Category,
                                 SizeBytes = x.SizeBytes,
                                 MimeType = x.MimeType,
                                 ExistsOnDrive = false
                             }).ToList())
                {
                    files.Add(new CloudManagerFileState
                    {
                        RelativePath = m.RelativePath,
                        FileName = Path.GetFileName(m.RelativePath),
                        Kind = CategoryLabel(m.Category),
                        SizeBytes = m.SizeBytes,
                        DriveModifiedTimeUtc = m.ModifiedTimeUtc,
                        ExistsOnDrive = m.ExistsOnDrive,
                        Required = !IsOptionalDerived(m),
                        DriveFileId = m.DriveFileId
                    });
                }

                var runtime = source.SyncStatus switch
                {
                    "Syncing" => CloudManagerSyncState.Transferring,
                    "Pending" => CloudManagerSyncState.TransferWaiting,
                    "RetryWaiting" => CloudManagerSyncState.RetryWaiting,
                    "Failed" => CloudManagerSyncState.TransferFailed,
                    "OrphanJson" => CloudManagerSyncState.OrphanJson,
                    "MissingJson" => CloudManagerSyncState.MissingJson,
                    _ => CloudManagerSyncState.Unknown
                };

                var state = new CloudManagerNoteState
                {
                    NoteId = id,
                    Title = source.Title,
                    ExistsOnPc = existsPc,
                    DriveJsonExists = driveJson,
                    ManifestContainsNote = manifestContains,
                    CloudEnabledOnPc = existsPc && l?.SyncStatus != "Disabled",
                    PcUpdatedAt = l?.UpdatedAt ?? default,
                    DriveJsonModifiedTimeUtc = d?.UpdatedAt,
                    ManifestUpdatedAtUtc = d?.UpdatedAt,
                    LastTransferredAtUtc = source.TransferredAtUtc,
                    ApplicationVersion = source.ApplicationVersion,
                    RuntimeState = runtime,
                    RuntimePercent = runtime == CloudManagerSyncState.Transferring ? 1 : 0,
                    Files = files,
                    ErrorMessage = source.SyncStatus == "Failed" ? UiText.T("前回の転送でエラーが発生しました", "The previous transfer failed") : d?.OrphanReason ?? string.Empty
                };

                var code = CloudManagerStateCalculator.Calculate(state);
                var parent = new CloudDriveManagerRow
                {
                    NoteId = id,
                    IsNote = true,
                    DisplayTitle = string.IsNullOrWhiteSpace(source.Title) ? UiText.T("（無題）", "(Untitled)") : source.Title,
                    Kind = UiText.T("付箋全体", "Whole note"),
                    FileName = files.Count + UiText.T(" ファイル", " files"),
                    SizeBytes = files.Sum(x => x.SizeBytes),
                    UpdatedText = source.UpdatedAt == default ? string.Empty : source.UpdatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                    ExistsOnPc = existsPc,
                    DriveJsonExists = driveJson,
                    ManifestContainsNote = manifestContains,
                    PcUpdatedAt = l?.UpdatedAt ?? default,
                    DriveModifiedTimeUtc = d?.UpdatedAt,
                    ManifestUpdatedAtUtc = d?.UpdatedAt,
                    LastTransferredAtUtc = source.TransferredAtUtc,
                    SourceClient = d?.IsOrphanJson == true ? "Drive orphan" : d?.ApplicationVersion is not null ? "Drive" : "PC",
                    ApplicationVersion = source.ApplicationVersion,
                    PcTotalBytes = files.Sum(x => x.SizeBytes),
                    DriveTotalBytes = files.Where(x => x.ExistsOnDrive).Sum(x => x.SizeBytes),
                    PreviewInfo = source.Preview,
                    IsCloudChecked = manifestContains ? true : driveJson ? null : existsPc ? false : null,
                    CanChangeCloud = existsPc && manifestContains,
                    IsExpanded = expanded.Contains(id),
                    SyncedFileCount = files.Count(x => x.ExistsOnDrive),
                    TotalFileCount = files.Count,
                };
                parent.SetState(code, CloudManagerStateCalculator.Percent(state, code));

                foreach (var f in files.OrderBy(x => GroupOrder(x.Kind, x.RelativePath)).ThenBy(x => x.FileName))
                {
                    var child = new CloudDriveManagerRow
                    {
                        NoteId = id,
                        IsNote = false,
                        ParentRow = parent,
                        DisplayTitle = "    " + f.FileName,
                        Kind = f.Kind,
                        FileName = f.FileName,
                        RelativePath = f.RelativePath,
                        DriveFileId = f.DriveFileId,
                        SizeBytes = f.SizeBytes,
                        UpdatedText = f.DriveModifiedTimeUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? string.Empty,
                        ExistsOnPc = existsPc,
                        DriveJsonExists = f.ExistsOnDrive,
                        ManifestContainsNote = manifestContains,
                        PcUpdatedAt = l?.UpdatedAt ?? default,
                        DriveModifiedTimeUtc = f.DriveModifiedTimeUtc,
                        LastTransferredAtUtc = source.TransferredAtUtc,
                        ApplicationVersion = source.ApplicationVersion,
                        IsCloudChecked = f.ExistsOnDrive,
                        CanChangeCloud = existsPc && manifestContains
                    };
                    child.SyncedFileCount = f.ExistsOnDrive ? 1 : 0;
                    child.TotalFileCount = 1;
                    child.SetState(!manifestContains ? CloudManagerSyncState.OrphanJson : !f.ExistsOnDrive && f.Kind == UiText.T("付箋JSON", "Note JSON") ? CloudManagerSyncState.MissingJson : f.ExistsOnDrive ? CloudManagerSyncState.Synced : existsPc ? CloudManagerSyncState.PcOnly : CloudManagerSyncState.DriveOnly);
                    parent.Children.Add(child);
                }

                _parents.Add(parent);
            }

            ShowLoadingOverlay(UiText.T("画面構築中", "Building the view"), false);
            RebuildVisible();
            UpdateSummary(localMap.Count, _lastDriveDiagnosticsSummary.ManifestEntries);
            _restoringSelection = true;
            if (selected is not null)
            {
                var row = _visibleRows.FirstOrDefault(x => x.Key == selected);
                if (row is not null)
                {
                    _grid.SelectedItem = row;
                    _grid.ScrollIntoView(row);
                }
            }
            _restoringSelection = false;
            RestoreGridOffsets();
            _status.Text = UiText.T($"一覧 {_parents.Count} 件（manifest {_lastDriveDiagnosticsSummary.ManifestEntries} / 実JSON {_lastDriveDiagnosticsSummary.NotesJsonFiles} / 欠損 {_lastDriveDiagnosticsSummary.MissingJson} / 孤立 {_lastDriveDiagnosticsSummary.OrphanJson}）", $"List {_parents.Count} notes (manifest {_lastDriveDiagnosticsSummary.ManifestEntries} / JSON {_lastDriveDiagnosticsSummary.NotesJsonFiles} / missing {_lastDriveDiagnosticsSummary.MissingJson} / orphan {_lastDriveDiagnosticsSummary.OrphanJson})");
            _initialLoadCompleted = true;
            HideLoadingOverlay();
        }
        catch (OperationCanceledException)
        {
            _status.Text = UiText.T("Drive照合を中止しました", "Drive reconciliation cancelled");
            if (_initialLoadCompleted) HideLoadingOverlay();
        }
        catch (Exception ex)
        {
            _status.Text = UiText.T("取得失敗: ", "Load failed: ") + ex.Message;
            if (!_initialLoadCompleted || _parents.Count == 0)
            {
                ShowLoadingError(ex.Message);
            }
            else
            {
                HideLoadingOverlay();
            }
        }
        finally
        {
            _loadingChecks = false;
            SetBusy(false, _status.Text);
        }
    }

    private void ShowLoadingOverlay(string stage, bool failed)
    {
        if (_closed) return;
        _loadingOverlay.Visibility = Visibility.Visible;
        _loadingTitle.Text = failed ? UiText.T("Google Driveを確認できませんでした", "Could not check Google Drive") : UiText.T("Google Driveの状態を確認しています…", "Checking Google Drive status...");
        _loadingDetail.Text = failed
            ? stage
            : UiText.T(
                $"付箋JSON、プレビュー、メディア情報を照合しています\n{stage}",
                $"Reconciling note JSON, previews and media metadata\n{stage}");
        _loadingProgress.Visibility = failed ? Visibility.Collapsed : Visibility.Visible;
        _loadingRetryButton.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowLoadingError(string message) => ShowLoadingOverlay(message, true);

    private void HideLoadingOverlay()
    {
        if (_closed) return;
        _loadingOverlay.Visibility = Visibility.Collapsed;
        _loadingRetryButton.Visibility = Visibility.Collapsed;
    }

    private void SetInteractionEnabled(bool enabled)
    {
        foreach (var control in _interactiveControls) control.IsEnabled = enabled;
        _grid.IsEnabled = enabled;
    }

    private void RebuildVisible()
    {
        var q = _search.Text.Trim();
        var filter = _filter.SelectedIndex;
        _visibleRows.Clear();
        foreach (var p in _parents.OrderByDescending(x => x.PcUpdatedAt == default ? x.DriveModifiedTimeUtc : x.PcUpdatedAt))
        {
            var childMatches = p.Children.Where(c => Matches(c, q) && MatchesFilter(c, filter)).ToList();
            var parentMatch = Matches(p, q) && MatchesFilter(p, filter);
            if (!parentMatch && childMatches.Count == 0) continue;
            _visibleRows.Add(p);
            var showChildren = p.IsExpanded || (!string.IsNullOrWhiteSpace(q) && childMatches.Count > 0) || (filter > 0 && childMatches.Count > 0);
            if (showChildren)
            {
                foreach (var c in p.Children.Where(c => (string.IsNullOrWhiteSpace(q) && filter == 0) || childMatches.Contains(c)))
                {
                    _visibleRows.Add(c);
                }
            }
        }
    }

    private static bool Matches(CloudDriveManagerRow r, string q)
        => string.IsNullOrWhiteSpace(q)
           || r.DisplayTitle.Contains(q, StringComparison.CurrentCultureIgnoreCase)
           || r.FileName.Contains(q, StringComparison.CurrentCultureIgnoreCase)
           || r.NoteId.ToString().Contains(q, StringComparison.OrdinalIgnoreCase);

    private static bool MatchesFilter(CloudDriveManagerRow r, int f) => f switch
    {
        0 => true,
        1 => r.IsProblem,
        2 => r.SyncStateCode == CloudManagerSyncState.Transferring,
        3 => r.SyncStateCode == CloudManagerSyncState.Partial,
        4 => r.SyncStateCode == CloudManagerSyncState.PcOnly,
        5 => r.SyncStateCode == CloudManagerSyncState.DriveOnly,
        6 => r.SyncStateCode == CloudManagerSyncState.TransferFailed,
        7 => r.SyncStateCode == CloudManagerSyncState.Synced,
        8 => r.SyncStateCode == CloudManagerSyncState.OrphanJson,
        9 => r.SyncStateCode == CloudManagerSyncState.MissingJson,
        _ => true
    };

    private void UpdateSummary(int pc, int drive)
    {
        int C(CloudManagerSyncState s) => _parents.Count(x => x.SyncStateCode == s);
        var json = _lastDriveDiagnosticsSummary.NotesJsonFiles;
        var orphan = _lastDriveDiagnosticsSummary.OrphanJson;
        var missing = _lastDriveDiagnosticsSummary.MissingJson;
        var suffixJa = $"　Drive実JSON: {json}　欠損JSON: {missing}　孤立JSON: {orphan}";
        var suffixEn = $"  Drive JSON: {json}  Missing JSON: {missing}  Orphan JSON: {orphan}";
        _summary.Text = UiText.T(
            $"PC付箋: {pc}　Drive付箋(manifest): {drive}{suffixJa}　完全一致: {C(CloudManagerSyncState.Synced)}　JSON欠損: {C(CloudManagerSyncState.MissingJson)}　孤立JSON: {C(CloudManagerSyncState.OrphanJson)}　一部同期: {C(CloudManagerSyncState.Partial)}　PCのみ: {C(CloudManagerSyncState.PcOnly)}　Driveのみ: {C(CloudManagerSyncState.DriveOnly)}　失敗: {C(CloudManagerSyncState.TransferFailed)}　転送中: {C(CloudManagerSyncState.Transferring)}",
            $"PC: {pc}  Drive(manifest): {drive}{suffixEn}  Matched: {C(CloudManagerSyncState.Synced)}  Missing JSON: {C(CloudManagerSyncState.MissingJson)}  Orphan JSON: {C(CloudManagerSyncState.OrphanJson)}  Partial: {C(CloudManagerSyncState.Partial)}  PC only: {C(CloudManagerSyncState.PcOnly)}  Drive only: {C(CloudManagerSyncState.DriveOnly)}  Failed: {C(CloudManagerSyncState.TransferFailed)}  Transferring: {C(CloudManagerSyncState.Transferring)}");
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_restoringSelection) return;
        if (_grid.SelectedItem is not CloudDriveManagerRow row)
        {
            _detailTitle.Text = UiText.T("詳細", "Details");
            _details.Text = string.Empty;
            _thumbnailStatus.Text = string.Empty;
            _thumbnailPanel.Children.Clear();
            UpdateDetailButtons(null);
            return;
        }

        UpdateDetailText(row);
        UpdateDetailButtons(row);
        _ = LoadDetailPreviewsAsync(row);
    }

    private void UpdateDetailText(CloudDriveManagerRow row)
    {
        var p = row.ParentRow ?? row;
        _detailTitle.Text = p.DisplayTitle;
        var sb = new StringBuilder();
        sb.AppendLine($"NoteId: {p.NoteId:D}");
        sb.AppendLine($"{UiText.T("PCに存在", "Exists on PC")}: {YesNo(p.ExistsOnPc)}");
        sb.AppendLine($"Drive JSON: {YesNo(p.DriveJsonExists)}");
        sb.AppendLine($"manifest: {YesNo(p.ManifestContainsNote)}");
        sb.AppendLine($"State: {p.ProgressText}");
        sb.AppendLine($"{UiText.T("PC更新", "PC updated")}: {FormatDate(p.PcUpdatedAt)}");
        sb.AppendLine($"{UiText.T("Drive更新", "Drive updated")}: {FormatDate(p.DriveModifiedTimeUtc)}");
        sb.AppendLine($"{UiText.T("manifest記載時刻", "Manifest time")}: {FormatDate(p.ManifestUpdatedAtUtc)}");
        sb.AppendLine($"{UiText.T("最終転送", "Last transfer")}: {FormatDate(p.LastTransferredAtUtc)}");
        sb.AppendLine($"{UiText.T("ファイル", "Files")}: {p.SyncedFileCount}/{p.TotalFileCount}");
        sb.AppendLine($"PC size: {Human(p.PcTotalBytes)}");
        sb.AppendLine($"Drive size: {Human(p.DriveTotalBytes)}");
        if (!string.IsNullOrWhiteSpace(p.SourceClient)) sb.AppendLine($"SourceClient: {p.SourceClient}");
        sb.AppendLine($"ApplicationVersion: {p.ApplicationVersion}");
        if (p.PreviewInfo is { } preview)
        {
            sb.AppendLine();
            sb.AppendLine(UiText.T("[プレビュー診断]", "[Preview diagnostics]"));
            sb.AppendLine($"PreviewRevision: {preview.PreviewRevision}");
            sb.AppendLine($"GeneratedAtUtc: {FormatDate(preview.GeneratedAtUtc)}");
            sb.AppendLine($"preview-small PC SHA-256: {preview.SmallSha256}");
            sb.AppendLine($"preview-small Drive file ID: {preview.SmallDriveFileId}");
            sb.AppendLine($"preview-small Drive modifiedTime: {FormatDate(preview.SmallModifiedTimeUtc)}");
            sb.AppendLine($"preview-small Drive md5: {preview.SmallMd5Checksum}");
            sb.AppendLine($"preview-large PC SHA-256: {preview.LargeSha256}");
            sb.AppendLine($"preview-large Drive file ID: {preview.LargeDriveFileId}");
            sb.AppendLine($"preview-large Drive modifiedTime: {FormatDate(preview.LargeModifiedTimeUtc)}");
            sb.AppendLine($"preview-large Drive md5: {preview.LargeMd5Checksum}");
            sb.AppendLine($"Luminance: {preview.AverageLuminance:0.00}");
            sb.AppendLine($"Black ratio: {preview.BlackPixelRatio:P1}");
            sb.AppendLine($"Variance: {preview.LuminanceVariance:0.00}");
            sb.AppendLine($"Validation: {preview.ValidationState} {preview.ValidationMessage}");
        }
        if (!string.IsNullOrWhiteSpace(p.ErrorCode)) sb.AppendLine($"ErrorCode: {p.ErrorCode}");
        if (!string.IsNullOrWhiteSpace(p.ErrorMessage)) sb.AppendLine($"Error: {p.ErrorMessage}");
        if (!p.ManifestContainsNote && p.DriveJsonExists)
        {
            sb.AppendLine();
            sb.AppendLine(UiText.T("この付箋JSONはDrive上に残っていますが、現在のmanifest.jsonから参照されていないため、PWAや通常のDrive付箋一覧では表示対象外です。", "This note JSON remains on Drive but is not referenced by the current manifest.json, so it is not part of the normal Drive/PWA note list."));
            sb.AppendLine(UiText.T("PWAへ表示させるには、このJSONをmanifest.jsonへ復旧してからPWA側で更新してください。", "To show it in the PWA, restore this JSON into manifest.json and then refresh the PWA."));
            sb.AppendLine(UiText.T("処理: 1件だけ戻す場合は『manifestへ復旧』、孤立JSONをまとめて戻す場合は上部の『孤立JSONを一括復旧』を押してください。削除やマージは自動では行いません。", "Action: use Restore to manifest for one note, or Restore all orphan JSON at the top for all orphan notes. Files are not deleted or merged automatically."));
        }
        if (!p.ExistsOnPc)
        {
            sb.AppendLine();
            sb.AppendLine(UiText.T("この付箋はDrive上にありますが、PCには取り込まれていません。", "This note exists on Drive but has not been imported to the PC."));
        }
        _details.Text = sb.ToString().TrimEnd();
    }


    private void UpdateDetailButtons(CloudDriveManagerRow? row)
    {
        var p = row?.ParentRow ?? row;
        var has = p is not null;
        var orphan = has && p!.DriveJsonExists && !p.ManifestContainsNote;
        _showButton.IsEnabled = has && p!.ExistsOnPc && !orphan && !_busy;
        _syncButton.IsEnabled = has && p!.ExistsOnPc && !orphan && !_busy;
        _forceTransferButton.IsEnabled = has && p!.ExistsOnPc && !orphan && !_busy;
        _restoreOrphanButton.IsEnabled = orphan && !_busy;
        _restoreAllOrphansButton.IsEnabled = !_busy && _parents.Any(x => x.SyncStateCode == CloudManagerSyncState.OrphanJson) && _lastDriveDiagnosticsSummary.MissingJson == 0;
        _repairConsistencyButton.IsEnabled = !_busy && (_lastDriveDiagnosticsSummary.MissingJson > 0 || _lastDriveDiagnosticsSummary.OrphanJson > 0 || _lastDriveDiagnosticsSummary.ManifestEntries != _lastDriveDiagnosticsSummary.NotesJsonFiles);
        _deleteButton.IsEnabled = has && !_busy;
        _copyButton.IsEnabled = has;
    }

    private async Task RepairDriveConsistencyAsync()
    {
        if (_busy) return;
        var localMissing = _parents.Where(x => x.SyncStateCode == CloudManagerSyncState.MissingJson && x.ExistsOnPc).ToList();
        var unrecoverableMissing = Math.Max(0, _lastDriveDiagnosticsSummary.MissingJson - localMissing.Count);
        var message = UiText.T(
            $"Driveのmanifestと実JSONの整合性を修復します。\n\nPC原本から再転送できる欠損: {localMissing.Count}件\nPC原本がない欠損参照: {unrecoverableMissing}件\n孤立JSON: {_lastDriveDiagnosticsSummary.OrphanJson}件\n\n処理内容:\n1. PC原本がある欠損JSONを先に再転送\n2. 修復前manifestをDriveへバックアップ\n3. 実在する有効JSONからmanifestを再構成\n4. 実体のないmanifest参照だけを除去\n5. 孤立JSONをmanifestへ復旧\n\n付箋JSON・メディア・プレビュー本体は削除しません。続行しますか？",
            $"Repair consistency between Drive manifest and note JSON.\n\nMissing JSON recoverable from PC: {localMissing.Count}\nMissing references without a PC source: {unrecoverableMissing}\nOrphan JSON: {_lastDriveDiagnosticsSummary.OrphanJson}\n\nThe current manifest is backed up first. Existing note/media/preview files are not deleted. Continue?");
        if (MessageBox.Show(message, UiText.T("Drive整合性を修復", "Repair Drive consistency"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        SetBusy(true, UiText.T("Drive整合性を修復中…", "Repairing Drive consistency..."));
        try
        {
            var index = 0;
            foreach (var row in localMissing)
            {
                index++;
                _status.Text = UiText.T($"欠損JSONをPC原本から再転送中 {index}/{localMissing.Count}: {row.DisplayTitle}", $"Re-uploading missing JSON from PC {index}/{localMissing.Count}: {row.DisplayTitle}");
                row.SetState(CloudManagerSyncState.Transferring, 5);
                var ok = await _forceResync(row.NoteId, CreateProgress(row));
                if (!ok) throw new InvalidOperationException(UiText.T($"『{row.DisplayTitle}』の再転送に失敗したため、manifest整理は行いませんでした。", $"Re-upload failed for '{row.DisplayTitle}'. Manifest repair was not performed."));
            }

            var result = await _service.RepairManifestConsistencyAsync(CreateGeneralProgress(), CancellationToken.None);
            if (!result.Success) throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorMessage) ? UiText.T("Drive整合性修復に失敗しました", "Drive consistency repair failed") : result.ErrorMessage);
            _status.Text = result.ErrorMessage;
            SetBusy(false, _status.Text);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }
        finally
        {
            if (_busy) SetBusy(false, _status.Text);
        }
    }

    private async Task RestoreAllOrphansAsync()
    {
        if (_busy) return;
        if (_lastDriveDiagnosticsSummary.MissingJson > 0)
        {
            _status.Text = UiText.T("manifest参照先のJSON欠損があるため、先に『Drive整合性を修復』を実行してください。", "Manifest references missing JSON. Run 'Repair Drive consistency' first.");
            return;
        }
        var count = _parents.Count(x => x.SyncStateCode == CloudManagerSyncState.OrphanJson);
        if (count <= 0)
        {
            _status.Text = UiText.T("復旧対象の孤立JSONはありません。", "There are no orphan JSON files to restore.");
            return;
        }
        var message = UiText.T(
            $"孤立JSON {count}件をmanifest.jsonへ一括復旧しますか？\n\nDrive上の付箋JSON・メディア・プレビューは削除しません。\n複数rootの自動マージは行いません。\n復旧後、PWAで更新すると表示対象になります。",
            $"Restore {count} orphan JSON notes to manifest.json?\n\nThe note JSON, media and previews on Drive are not deleted. Roots are not merged automatically.\nAfter restore, refresh the PWA to show them.");
        if (MessageBox.Show(message, UiText.T("孤立JSONを一括復旧", "Restore all orphan JSON"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        SetBusy(true, UiText.T("孤立JSONを一括復旧中…", "Restoring orphan JSON..."));
        try
        {
            var result = await _service.RestoreAllOrphanNotesToManifestAsync(CreateGeneralProgress(), CancellationToken.None);
            if (!result.Success) throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorMessage) ? UiText.T("孤立JSONの一括復旧に失敗しました", "Restoring orphan JSON failed") : result.ErrorMessage);
            _status.Text = string.IsNullOrWhiteSpace(result.ErrorMessage) ? UiText.T("孤立JSONをmanifestへ一括復旧しました。再読み込みします。", "Orphan JSON notes were restored to manifest. Reloading.") : result.ErrorMessage;
            SetBusy(false, _status.Text);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }
        finally
        {
            if (_busy) SetBusy(false, _status.Text);
        }
    }

    private async Task RestoreOrphanAsync(CloudDriveManagerRow row)
    {
        var p = row.ParentRow ?? row;
        if (_busy || !p.DriveJsonExists || p.ManifestContainsNote) return;
        var message = UiText.T(
            $"孤立JSON『{p.DisplayTitle}』をmanifest.jsonへ再登録しますか？\n\nDrive上の付箋JSON・メディア・プレビューは削除しません。\n複数rootの自動マージは行いません。",
            $"Restore orphan JSON '{p.DisplayTitle}' to manifest.json?\n\nThe note JSON, media and previews on Drive are not deleted. Roots are not merged automatically.");
        if (MessageBox.Show(message, UiText.T("manifestへ復旧", "Restore to manifest"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        SetBusy(true, UiText.T("manifestへ復旧中…", "Restoring to manifest..."));
        p.SetState(CloudManagerSyncState.Transferring, 5);
        try
        {
            var result = await _service.RestoreOrphanNoteToManifestAsync(p.NoteId, CreateProgress(p), CancellationToken.None);
            if (!result.Success) throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorMessage) ? UiText.T("manifest復旧に失敗しました", "Manifest restore failed") : result.ErrorMessage);
            _status.Text = UiText.T("孤立JSONをmanifestへ復旧しました。再読み込みします。", "Orphan JSON was restored to manifest. Reloading.");
            SetBusy(false, _status.Text);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            p.ErrorMessage = ex.Message;
            p.SetState(CloudManagerSyncState.TransferFailed, p.ProgressPercent);
            _status.Text = ex.Message;
        }
        finally
        {
            if (_busy) SetBusy(false, _status.Text);
        }
    }

    private async Task LoadDetailPreviewsAsync(CloudDriveManagerRow row)
    {
        _detailCts?.Cancel();
        _detailCts = new CancellationTokenSource();
        var token = _detailCts.Token;
        var p = row.ParentRow ?? row;
        var candidates = p.Children.Where(IsImagePreviewCandidate).Take(12).ToList();
        _thumbnailPanel.Children.Clear();
        _thumbnailStatus.Text = candidates.Count == 0 ? UiText.T("表示できる画像プレビューはありません", "No image previews") : UiText.T("画像プレビューを読み込み中…", "Loading image previews...");
        _detailLoadingBar.Visibility = candidates.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _detailLoadingBar.Value = 0;
        if (candidates.Count == 0) return;
        var loaded = 0;
        foreach (var candidate in candidates)
        {
            if (token.IsCancellationRequested) return;
            try
            {
                if (string.IsNullOrWhiteSpace(candidate.RelativePath) || !candidate.DriveJsonExists)
                {
                    continue;
                }
                var bytes = await _service.GetManagedMediaAsync(p.NoteId, candidate.RelativePath, token);
                if (bytes is null || bytes.Length == 0)
                {
                    continue;
                }
                var image = CreateImage(bytes);
                if (image is null) continue;
                _thumbnailPanel.Children.Add(CreateThumbnailTile(candidate, image));
                loaded++;
                _detailLoadingBar.Value = loaded * 100d / candidates.Count;
            }
            catch
            {
                // Keep detail pane usable even if a preview file is unavailable.
            }
        }
        _detailLoadingBar.Visibility = Visibility.Collapsed;
        _thumbnailStatus.Text = loaded > 0 ? UiText.T($"画像 {loaded} 件", $"Images {loaded}") : UiText.T("画像プレビューを取得できませんでした", "Could not load image previews");
    }

    private void ShowSelectedNote()
    {
        if (_grid.SelectedItem is not CloudDriveManagerRow r) return;
        var p = r.ParentRow ?? r;
        if (p.DriveJsonExists && !p.ManifestContainsNote)
        {
            _status.Text = UiText.T("この付箋は孤立JSONです。まずmanifestへ復旧してください。", "This is an orphan JSON. Restore it to manifest first.");
            return;
        }
        if (!p.ExistsOnPc)
        {
            _status.Text = UiText.T("この付箋はDrive上にありますが、PCには取り込まれていません", "This note exists on Drive but has not been imported to the PC");
            return;
        }
        if (!_showLocalNote(p.NoteId))
        {
            _status.Text = UiText.T("PC付箋を表示できませんでした", "Could not show the PC note");
        }
    }

    private async Task ForceTransferAsync(CloudDriveManagerRow row)
    {
        var parent = row.ParentRow ?? row;
        if (parent.DriveJsonExists && !parent.ManifestContainsNote)
        {
            _status.Text = UiText.T("孤立JSONは強制転送できません。先にmanifestへ復旧するか、PC原本から再同期してください。", "Orphan JSON cannot be force-transferred. Restore it to manifest first or resync from the PC source.");
            return;
        }
        if (!parent.ExistsOnPc)
        {
            _status.Text = UiText.T("Driveのみの付箋はPCへ自動取り込みせず、強制転送できません", "Drive-only notes are not automatically imported and cannot be force-transferred");
            return;
        }
        var target = row.IsNote ? parent.DisplayTitle : $"{parent.DisplayTitle} / {row.FileName}";
        var message = UiText.T(
            $"『{target}』を含む付箋一式をGoogle Driveへ強制再転送しますか？\n\n選択が子ファイルでも、manifest整合性を保つため付箋一式を再転送します。\nPC原本は変更されません。",
            $"Force re-upload the complete note containing '{target}'?\n\nEven when a child file is selected, the complete note is uploaded to preserve manifest consistency.\nThe PC source data is not changed.");
        if (MessageBox.Show(message, UiText.T("選択を強制転送", "Force transfer selected"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        await EnableCloudAsync(parent, true);
    }

    private async Task EnableCloudAsync(CloudDriveManagerRow row, bool force = false)
    {
        var p = row.ParentRow ?? row;
        if (_busy || !p.ExistsOnPc) return;
        SetBusy(true, UiText.T("転送待ち…", "Waiting to transfer..."));
        p.SetState(CloudManagerSyncState.TransferWaiting);
        try
        {
            var ok = await (force ? _forceResync : _resync)(p.NoteId, CreateProgress(p));
            if (!ok) throw new InvalidOperationException(UiText.T("転送に失敗しました。", "Transfer failed."));
            p.SetState(CloudManagerSyncState.Synced, 100);
            _status.Text = UiText.T($"対象付箋を確認しました: {p.DisplayTitle}", $"Checked target note: {p.DisplayTitle}");
        }
        catch (Exception ex)
        {
            p.ErrorMessage = ex.Message;
            p.SetState(CloudManagerSyncState.TransferFailed, p.ProgressPercent);
            foreach (var child in p.Children.Where(c => c.SyncStateCode == CloudManagerSyncState.Transferring))
            {
                child.ErrorMessage = ex.Message;
                child.SetState(CloudManagerSyncState.TransferFailed, child.ProgressPercent);
            }
            _transferSpeed.Text = UiText.T("転送: 失敗", "Transfer: failed");
            _status.Text = ex.Message;
        }
        finally
        {
            if (_busy) SetBusy(false, _status.Text);
        }
    }

    private async Task DisableCloudAsync(CloudDriveManagerRow row)
    {
        var p = row.ParentRow ?? row;
        if (_busy || !p.ExistsOnPc) return;
        if (!row.IsNote)
        {
            if (string.IsNullOrWhiteSpace(row.RelativePath) || string.IsNullOrWhiteSpace(row.DriveFileId)) return;
            var mediaText = UiText.T($"次のファイルをGoogle Driveから削除しますか？\n\n{row.FileName}\n\nローカルPCに保存されている元ファイルは削除されません。", $"Delete this file from Google Drive?\n\n{row.FileName}\n\nThe original file stored on the local PC will not be deleted.");
            if (MessageBox.Show(mediaText, UiText.T("Google Driveから削除", "Delete from Google Drive"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            SetBusy(true, UiText.T("削除中…", "Deleting..."));
            p.SetState(CloudManagerSyncState.Deleting);
            row.SetState(CloudManagerSyncState.Deleting);
            try
            {
                var result = await _service.DeleteManagedMediaAsync(p.NoteId, row.RelativePath, row.DriveFileId, CreateProgress(p), CancellationToken.None);
                if (!result.Success) throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorMessage) ? UiText.T("削除に失敗しました", "Delete failed") : result.ErrorMessage);
                p.Children.Remove(row);
                _visibleRows.Remove(row);
                p.SyncedFileCount = Math.Max(0, p.SyncedFileCount - 1);
                p.TotalFileCount = Math.Max(0, p.TotalFileCount - 1);
                _status.Text = UiText.T("対象ファイルを確認しました", "Checked target file");
            }
            catch (Exception ex)
            {
                row.ErrorMessage = ex.Message;
                row.SetState(CloudManagerSyncState.TransferFailed, row.ProgressPercent);
                p.ErrorMessage = ex.Message;
                p.SetState(CloudManagerSyncState.TransferFailed, p.ProgressPercent);
                _status.Text = ex.Message;
            }
            finally
            {
                if (_busy) SetBusy(false, _status.Text);
            }
            return;
        }

        var text = p.DriveJsonExists && !p.ManifestContainsNote
            ? UiText.T($"孤立JSON『{p.DisplayTitle}』をGoogle Driveのゴミ箱へ移動しますか？\n\n通常一覧には出ませんがDrive上のJSON実ファイルは移動されます。PCローカルの付箋、添付ファイル、削除履歴は変更されません。", $"Move orphan JSON '{p.DisplayTitle}' to Google Drive trash?\n\nIt is outside the normal manifest list, but the actual Drive JSON file will be moved. The PC note, attachments and deletion history will not be changed.")
            : UiText.T($"付箋『{p.DisplayTitle}』をGoogle Driveのゴミ箱へ移動しますか？\n\nPCローカルの付箋、添付ファイル、削除履歴は変更されません。", $"Move '{p.DisplayTitle}' to Google Drive trash?\n\nThe PC note, attachments and deletion history will not be changed.");
        if (MessageBox.Show(text, UiText.T("ゴミ箱へ移動", "Move to trash"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        SetBusy(true, UiText.T("削除中…", "Deleting..."));
        p.SetState(CloudManagerSyncState.Deleting);
        try
        {
            var ok = await _delete(p.NoteId, CreateProgress(p));
            if (!ok) throw new InvalidOperationException(UiText.T("削除に失敗しました", "Delete failed"));
            _parents.Remove(p);
            _visibleRows.Remove(p);
            foreach (var child in p.Children.ToList()) _visibleRows.Remove(child);
            _status.Text = UiText.T("対象付箋をDriveのゴミ箱へ移動しました", "Moved target note to Drive trash");
        }
        catch (Exception ex)
        {
            p.ErrorMessage = ex.Message;
            p.SetState(CloudManagerSyncState.TransferFailed, p.ProgressPercent);
            _status.Text = ex.Message;
        }
        finally
        {
            if (_busy) SetBusy(false, _status.Text);
        }
    }

    private Progress<CloudTransferProgress> CreateGeneralProgress()
        => new(x =>
        {
            _transferStopwatch ??= Stopwatch.StartNew();
            if (!_transferStopwatch.IsRunning) _transferStopwatch.Restart();
            _progress.Value = Math.Clamp(x.Percent, 0, 100);
            _status.Text = x.Stage + (x.Percent > 0 ? $" {x.Percent}%" : string.Empty) + (string.IsNullOrWhiteSpace(x.CurrentFileName) ? string.Empty : $" · {x.CurrentFileName}");
            var elapsed = Math.Max(0.001, _transferStopwatch.Elapsed.TotalSeconds);
            var bytes = Math.Max(_lastTransferredBytes, x.TransferredBytes);
            _lastTransferredBytes = bytes;
            var sizeText = x.TotalBytes > 0 ? $"{Human(bytes)} / {Human(x.TotalBytes)}" : Human(bytes);
            _transferSpeed.Text = UiText.T(
                $"処理: {x.Stage}　{sizeText}" + (string.IsNullOrWhiteSpace(x.CurrentFileName) ? string.Empty : $"　{x.CurrentFileName}"),
                $"Action: {x.Stage}  {sizeText}" + (string.IsNullOrWhiteSpace(x.CurrentFileName) ? string.Empty : $"  {x.CurrentFileName}"));
        });

    private Progress<CloudTransferProgress> CreateProgress(CloudDriveManagerRow p)
        => new(x =>
        {
            _transferStopwatch ??= Stopwatch.StartNew();
            if (!_transferStopwatch.IsRunning) _transferStopwatch.Restart();
            var name = x.CurrentFileName;
            var state = x.Stage.Contains("再試行") ? CloudManagerSyncState.RetryWaiting
                : x.Stage.Contains("認証") || x.Stage.Contains("ネットワーク") ? CloudManagerSyncState.RetryWaiting
                : x.Stage.Contains("削除") ? CloudManagerSyncState.Deleting
                : x.Stage.Contains("完了") ? CloudManagerSyncState.Synced
                : CloudManagerSyncState.Transferring;
            p.SetState(state, x.Percent, name);
            _status.Text = $"{x.Stage} {x.Percent}%" + (string.IsNullOrWhiteSpace(name) ? string.Empty : $" · {name}");
            _progress.Value = p.ProgressPercent;

            var elapsed = Math.Max(0.001, _transferStopwatch.Elapsed.TotalSeconds);
            var bytes = Math.Max(_lastTransferredBytes, x.TransferredBytes);
            _lastTransferredBytes = bytes;
            var speed = bytes / elapsed;
            var sizeText = x.TotalBytes > 0 ? $"{Human(bytes)} / {Human(x.TotalBytes)}" : Human(bytes);
            _transferSpeed.Text = UiText.T(
                $"転送: {HumanSpeed(speed)}　{sizeText}" + (string.IsNullOrWhiteSpace(name) ? string.Empty : $"　{name}"),
                $"Transfer: {HumanSpeed(speed)}  {sizeText}" + (string.IsNullOrWhiteSpace(name) ? string.Empty : $"  {name}"));

            if (!string.IsNullOrWhiteSpace(name))
            {
                var child = p.Children.FirstOrDefault(c => c.FileName.Equals(name, StringComparison.OrdinalIgnoreCase) || c.RelativePath.EndsWith(name, StringComparison.OrdinalIgnoreCase));
                child?.SetState(state == CloudManagerSyncState.Synced ? CloudManagerSyncState.Synced : CloudManagerSyncState.Transferring, x.Percent, name);
            }

            if (state == CloudManagerSyncState.Synced)
            {
                foreach (var child in p.Children) child.SetState(CloudManagerSyncState.Synced, 100);
                _transferStopwatch.Stop();
            }
        });

    private void SetBusy(bool b, string text)
    {
        _busy = b;
        var isTransfer = b && !text.Contains("Drive", StringComparison.OrdinalIgnoreCase) && !text.Contains("照合", StringComparison.OrdinalIgnoreCase) && !text.Contains("確認", StringComparison.OrdinalIgnoreCase);
        if (isTransfer)
        {
            _transferStopwatch = Stopwatch.StartNew();
            _lastTransferredBytes = 0;
            _transferSpeed.Text = UiText.T("転送：準備中", "Transfer: preparing");
        }
        else if (!b && _transferSpeed.Text.Contains("準備中", StringComparison.Ordinal))
        {
            _transferSpeed.Text = UiText.T("転送：待機中", "Transfer: idle");
        }
        _status.Text = text;
        _progress.Visibility = b ? Visibility.Visible : Visibility.Collapsed;
        SetInteractionEnabled(!b);
        if (b && isTransfer)
        {
            // A transfer may continue in the background, but browsing the cached list
            // must remain available. Only transfer-changing commands stay disabled.
            _grid.IsEnabled = true;
            _search.IsEnabled = true;
            _filter.IsEnabled = true;
        }
        if (!b) _progress.Value = 0;
        UpdateDetailButtons(_grid.SelectedItem as CloudDriveManagerRow);
    }

    private DataGridTemplateColumn ExpandColumn()
    {
        // A TextBlock is used instead of a Button so the Windows light-theme focus
        // rectangle never paints this cell white. Expanding is a local UI operation
        // only; it does not contact Drive or enter the busy state.
        var glyph = new FrameworkElementFactory(typeof(TextBlock));
        glyph.SetBinding(TextBlock.TextProperty, new Binding(nameof(CloudDriveManagerRow.ExpandGlyph)));
        glyph.SetValue(TextBlock.ForegroundProperty, Brushes.Gainsboro);
        glyph.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
        glyph.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        glyph.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        glyph.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
        glyph.SetValue(FrameworkElement.MarginProperty, new Thickness(2));
        glyph.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler((s, e) =>
        {
            if (s is TextBlock { DataContext: CloudDriveManagerRow r } && r.IsNote)
            {
                r.IsExpanded = !r.IsExpanded;
                RebuildVisible();
                e.Handled = true;
            }
        }));
        return new DataGridTemplateColumn { Header = string.Empty, CellTemplate = new DataTemplate { VisualTree = glyph }, Width = 36, CanUserResize = false };
    }

    private DataGridTemplateColumn StatusColumn()
    {
        var g = new FrameworkElementFactory(typeof(Grid));
        var pb = new FrameworkElementFactory(typeof(ProgressBar));
        pb.SetValue(ProgressBar.MinimumProperty, 0d);
        pb.SetValue(ProgressBar.MaximumProperty, 100d);
        pb.SetValue(FrameworkElement.HeightProperty, 18d);
        pb.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 3, 4, 3));
        pb.SetValue(Control.BackgroundProperty, HeaderAlt);
        pb.SetBinding(RangeBase.ValueProperty, new Binding(nameof(CloudDriveManagerRow.ProgressPercent)));
        pb.SetBinding(Control.ForegroundProperty, new Binding(nameof(CloudDriveManagerRow.ProgressBrush)));
        pb.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(CloudDriveManagerRow.ProgressText)));
        pb.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(CloudDriveManagerRow.ErrorToolTip)));
        g.AppendChild(pb);
        var t = new FrameworkElementFactory(typeof(TextBlock));
        t.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
        t.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        t.SetValue(TextBlock.ForegroundProperty, Brushes.White);
        t.SetBinding(TextBlock.TextProperty, new Binding(nameof(CloudDriveManagerRow.ProgressText)));
        g.AppendChild(t);
        return new DataGridTemplateColumn { Header = UiText.T("状態", "Status"), CellTemplate = new DataTemplate { VisualTree = g }, Width = 195 };
    }

    private DataGridTemplateColumn CloudColumn()
    {
        var c = new FrameworkElementFactory(typeof(CheckBox));
        c.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        c.SetValue(CheckBox.IsThreeStateProperty, true);
        c.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(CloudDriveManagerRow.IsCloudChecked)) { Mode = BindingMode.TwoWay });
        c.SetBinding(UIElement.IsEnabledProperty, new Binding(nameof(CloudDriveManagerRow.CanChangeCloud)));
        c.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(async (s, _) =>
        {
            if (!_loadingChecks && !_busy && s is CheckBox { DataContext: CloudDriveManagerRow r }) await EnableCloudAsync(r);
        }));
        c.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(async (s, _) =>
        {
            if (!_loadingChecks && !_busy && s is CheckBox { DataContext: CloudDriveManagerRow r }) await DisableCloudAsync(r);
        }));
        return new DataGridTemplateColumn { Header = "Cloud", CellTemplate = new DataTemplate { VisualTree = c }, Width = 62 };
    }

    private ContextMenu CreateGridContextMenu()
    {
        var m = new ContextMenu
        {
            Background = new SolidColorBrush(Color.FromRgb(32, 33, 36)),
            Foreground = new SolidColorBrush(Color.FromRgb(245, 245, 245)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(80, 84, 94)),
            BorderThickness = new Thickness(1),
            FontFamily = new FontFamily("Yu Gothic UI"),
            FontSize = 16,
            HasDropShadow = true,
            ItemContainerStyle = CreateDarkMenuItemStyle()
        };
        var show = new MenuItem { Header = UiText.T("付箋を表示", "Show note") };
        show.Click += (_, _) => ShowSelectedNote();
        var sync = new MenuItem { Header = UiText.T("再同期", "Resync") };
        sync.Click += async (_, _) => { if (_grid.SelectedItem is CloudDriveManagerRow r) await EnableCloudAsync(r); };
        var force = new MenuItem { Header = UiText.T("選択を強制転送", "Force transfer selected") };
        force.Click += async (_, _) => { if (_grid.SelectedItem is CloudDriveManagerRow r) await ForceTransferAsync(r); };
        var restore = new MenuItem { Header = UiText.T("manifestへ復旧", "Restore to manifest") };
        restore.Click += async (_, _) => { if (_grid.SelectedItem is CloudDriveManagerRow r) await RestoreOrphanAsync(r); };
        var restoreAll = new MenuItem { Header = UiText.T("孤立JSONを一括復旧", "Restore all orphan JSON") };
        restoreAll.Click += async (_, _) => await RestoreAllOrphansAsync();
        var del = new MenuItem { Header = UiText.T("ゴミ箱へ移動", "Move to trash") };
        del.Click += async (_, _) => { if (_grid.SelectedItem is CloudDriveManagerRow r) await DisableCloudAsync(r); };
        m.Items.Add(new MenuItem { Header = UiText.T("MvSticky クラウド付箋管理", "MvSticky Cloud Note Manager"), IsEnabled = false, FontWeight = FontWeights.Bold });
        m.Items.Add(new Separator());
        m.Items.Add(show);
        m.Items.Add(sync);
        m.Items.Add(force);
        m.Items.Add(restore);
        m.Items.Add(restoreAll);
        m.Items.Add(del);
        return m;
    }


    private static Style CreateDarkMenuItemStyle()
    {
        var menuBackground = new SolidColorBrush(Color.FromRgb(32, 33, 36));
        var menuForeground = new SolidColorBrush(Color.FromRgb(245, 245, 245));
        var menuSelection = new SolidColorBrush(Color.FromRgb(60, 70, 88));
        var menuBorder = new SolidColorBrush(Color.FromRgb(80, 84, 94));
        var template = new ControlTemplate(typeof(MenuItem));
        var border = new FrameworkElementFactory(typeof(System.Windows.Controls.Border));
        border.Name = "MenuBorder";
        border.SetValue(System.Windows.Controls.Border.BackgroundProperty, menuBackground);
        border.SetValue(System.Windows.Controls.Border.BorderBrushProperty, Brushes.Transparent);
        border.SetValue(System.Windows.Controls.Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(System.Windows.Controls.Border.PaddingProperty, new Thickness(12, 7, 18, 7));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        template.VisualTree = border;

        var highlighted = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
        highlighted.Setters.Add(new Setter(System.Windows.Controls.Border.BackgroundProperty, menuSelection, "MenuBorder"));
        highlighted.Setters.Add(new Setter(System.Windows.Controls.Border.BorderBrushProperty, menuBorder, "MenuBorder"));
        template.Triggers.Add(highlighted);

        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55));
        template.Triggers.Add(disabled);

        var style = new Style(typeof(MenuItem));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        style.Setters.Add(new Setter(Control.BackgroundProperty, menuBackground));
        style.Setters.Add(new Setter(Control.ForegroundProperty, menuForeground));
        style.Setters.Add(new Setter(Control.FontFamilyProperty, new FontFamily("Yu Gothic UI")));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 16d));
        return style;
    }

    private Style CreateColumnHeaderStyle()
    {
        var style = new Style(typeof(DataGridColumnHeader));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Header));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Border));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0.5)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6, 4, 6, 4)));
        return style;
    }

    private Style CreateCellStyle()
    {
        var style = new Style(typeof(DataGridCell));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Panel));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Border));
        var trigger = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
        trigger.Setters.Add(new Setter(Control.BackgroundProperty, Selection));
        trigger.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        style.Triggers.Add(trigger);
        return style;
    }

    private Style CreateRowStyle()
    {
        var style = new Style(typeof(DataGridRow));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Panel));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        var trigger = new Trigger { Property = DataGridRow.IsSelectedProperty, Value = true };
        trigger.Setters.Add(new Setter(Control.BackgroundProperty, Selection));
        style.Triggers.Add(trigger);
        return style;
    }

    private static Style CreateScrollBarStyle()
    {
        var style = new Style(typeof(ScrollBar));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Header));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Border));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(FrameworkElement.WidthProperty, 10d));
        style.Setters.Add(new Setter(FrameworkElement.HeightProperty, 10d));
        return style;
    }

    private static Style CreateThumbStyle()
    {
        var style = new Style(typeof(Thumb));
        style.Setters.Add(new Setter(Control.BackgroundProperty, HeaderAlt));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Border));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        return style;
    }

    private static Style CreateRepeatButtonStyle()
    {
        var style = new Style(typeof(RepeatButton));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Header));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Border));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        return style;
    }

    private static DataGridTextColumn TextColumn(string h, string b, double w)
        => new() { Header = h, Binding = new Binding(b), Width = new DataGridLength(w), IsReadOnly = true };


private static Button CreateActionButton(string text)
{
    var style = new Style(typeof(Button));
    style.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(47, 53, 66))));
    style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
    style.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(108, 132, 168))));
    style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
    style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(14, 8, 14, 8)));
    style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 38d));
    style.Setters.Add(new Setter(UIElement.OpacityProperty, 1d));
    style.Setters.Add(new Setter(Control.TemplateProperty, CreateRoundedButtonTemplate()));
    var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
    disabled.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(75, 81, 92))));
    disabled.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(218, 224, 232))));
    disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 1d));
    style.Triggers.Add(disabled);
    return new Button { Content = text, Margin = new Thickness(0, 0, 8, 0), Style = style };
}

private static ControlTemplate CreateRoundedButtonTemplate()
{
    var borderFactory = new FrameworkElementFactory(typeof(System.Windows.Controls.Border));
    borderFactory.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(12));
    borderFactory.SetBinding(System.Windows.Controls.Border.BackgroundProperty, new Binding(nameof(Control.Background))
    {
        RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
    });
    borderFactory.SetBinding(System.Windows.Controls.Border.BorderBrushProperty, new Binding(nameof(Control.BorderBrush))
    {
        RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
    });
    borderFactory.SetBinding(System.Windows.Controls.Border.BorderThicknessProperty, new Binding(nameof(Control.BorderThickness))
    {
        RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
    });
    var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
    presenterFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
    presenterFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
    presenterFactory.SetBinding(ContentPresenter.MarginProperty, new Binding(nameof(Control.Padding))
    {
        RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
    });
    borderFactory.AppendChild(presenterFactory);
    return new ControlTemplate(typeof(Button)) { VisualTree = borderFactory };
}

    private void ConfigureTextBox(TextBox textBox, double width, string toolTip)
    {
        textBox.Width = width;
        textBox.Height = 36;
        textBox.Background = Input;
        textBox.Foreground = Brushes.White;
        textBox.BorderBrush = Border;
        textBox.CaretBrush = Brushes.White;
        textBox.ToolTip = toolTip;
        textBox.Padding = new Thickness(8, 4, 8, 4);
        var style = new Style(typeof(TextBox));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Input));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Border));
        style.Setters.Add(new Setter(UIElement.OpacityProperty, 1d));
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(96, 101, 109))));
        disabled.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Black));
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 1d));
        style.Triggers.Add(disabled);
        textBox.Style = style;
    }

    private void ConfigureComboBox(ComboBox comboBox, double width)
    {
        comboBox.Width = width;
        comboBox.Height = 36;
        comboBox.Background = Input;
        comboBox.Foreground = Brushes.White;
        comboBox.BorderBrush = Border;
        comboBox.Padding = new Thickness(8, 2, 8, 2);
        var comboStyle = new Style(typeof(ComboBox));
        comboStyle.Setters.Add(new Setter(Control.BackgroundProperty, Input));
        comboStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        comboStyle.Setters.Add(new Setter(Control.BorderBrushProperty, Border));
        comboStyle.Setters.Add(new Setter(UIElement.OpacityProperty, 1d));
        var comboDisabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        comboDisabled.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(96, 101, 109))));
        comboDisabled.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Black));
        comboDisabled.Setters.Add(new Setter(UIElement.OpacityProperty, 1d));
        comboStyle.Triggers.Add(comboDisabled);
        comboBox.Style = comboStyle;
        comboBox.Resources[SystemColors.WindowBrushKey] = Panel;
        comboBox.Resources[SystemColors.ControlBrushKey] = Input;
        comboBox.Resources[SystemColors.ControlTextBrushKey] = Brushes.White;
        comboBox.Resources[SystemColors.HighlightBrushKey] = new SolidColorBrush(Color.FromRgb(54, 91, 126));
        comboBox.Resources[SystemColors.HighlightTextBrushKey] = Brushes.White;
        comboBox.Resources[SystemColors.InactiveSelectionHighlightBrushKey] = new SolidColorBrush(Color.FromRgb(66, 76, 92));
        comboBox.Resources[SystemColors.InactiveSelectionHighlightTextBrushKey] = Brushes.White;
        var itemStyle = new Style(typeof(ComboBoxItem));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Panel));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
        var selected = new Trigger { Property = ComboBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(54, 91, 126))));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        itemStyle.Triggers.Add(selected);
        var highlighted = new Trigger { Property = ComboBoxItem.IsHighlightedProperty, Value = true };
        highlighted.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(82, 96, 116))));
        highlighted.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        itemStyle.Triggers.Add(highlighted);
        comboBox.ItemContainerStyle = itemStyle;
    }

    private static string CategoryLabel(string c) => c switch
    {
        "Audio" => UiText.T("音声", "Audio"),
        "Video" => UiText.T("動画", "Video"),
        "Image" => UiText.T("画像", "Image"),
        "Thumbnail" => UiText.T("プレビュー画像", "Preview"),
        "Preview" => UiText.T("プレビュー画像", "Preview"),
        "TagImage" => UiText.T("タグ画像", "Tag image"),
        _ => UiText.T("その他", "Other")
    };

    private static bool IsOptionalDerived(CloudManagedMediaInfo m)
        => m.Category is "Thumbnail" or "Preview" or "TagImage" || m.IsPreview;

    private static int GroupOrder(string kind, string path)
        => kind.Contains(UiText.T("付箋JSON", "Note JSON")) ? 0
            : kind.Contains(UiText.T("プレビュー", "Preview")) ? 1
            : kind.Contains(UiText.T("タグ画像", "Tag image")) || path.Contains("tag", StringComparison.OrdinalIgnoreCase) || path.Contains("frame", StringComparison.OrdinalIgnoreCase) ? 2
            : kind is "音声" or "動画" or "画像" or "Audio" or "Video" or "Image" ? 3
            : 4;

    private static string FormatQuota(CloudDriveQuotaInfo? q)
    {
        if (q is null) return UiText.T("容量取得不可", "Storage unavailable");
        if (q.LimitBytes is not long l || l <= 0) return UiText.T($"使用 {Human(q.UsageBytes)} / 上限なし", $"Used {Human(q.UsageBytes)} / Unlimited");
        var freePercent = q.FreePercent;
        return UiText.T($"使用 {Human(q.UsageBytes)} / {Human(l)}　空き {freePercent:0.0}%", $"Used {Human(q.UsageBytes)} / {Human(l)}  Free {freePercent:0.0}%");
    }

    private static string Human(long n)
        => n >= 1L << 30 ? $"{n / (double)(1L << 30):0.##} GB"
            : n >= 1L << 20 ? $"{n / (double)(1L << 20):0.##} MB"
            : n >= 1L << 10 ? $"{n / 1024d:0.##} KB"
            : $"{n} B";

    private static string HumanSpeed(double bytesPerSecond)
        => bytesPerSecond >= 1024d * 1024d ? $"{bytesPerSecond / (1024d * 1024d):0.00} MB/s"
            : bytesPerSecond >= 1024d ? $"{bytesPerSecond / 1024d:0.0} KB/s"
            : $"{bytesPerSecond:0} B/s";

    private static string FormatDate(DateTime? value)
        => value is null || value == default ? "-" : value.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    private static string FormatDate(DateTime value)
        => value == default ? "-" : value.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    private static string YesNo(bool value)
        => UiText.T(value ? "はい" : "いいえ", value ? "Yes" : "No");

    private static bool IsImagePreviewCandidate(CloudDriveManagerRow row)
    {
        var name = row.FileName ?? string.Empty;
        var kind = row.Kind ?? string.Empty;
        return kind.Contains(UiText.T("画像", "Image"), StringComparison.CurrentCultureIgnoreCase)
               || kind.Contains(UiText.T("プレビュー", "Preview"), StringComparison.CurrentCultureIgnoreCase)
               || kind.Contains(UiText.T("タグ画像", "Tag image"), StringComparison.CurrentCultureIgnoreCase)
               || name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(".webp", StringComparison.OrdinalIgnoreCase);
    }

    private static BitmapImage? CreateImage(byte[] bytes)
    {
        try
        {
            var bitmap = new BitmapImage();
            using var ms = new MemoryStream(bytes);
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = ms;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private UIElement CreateThumbnailTile(CloudDriveManagerRow row, ImageSource source)
    {
        var border = new Border
        {
            Background = Header,
            BorderBrush = Border,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6),
            Margin = new Thickness(0, 0, 8, 8),
            Width = 132
        };
        var stack = new StackPanel();
        var image = new Image { Width = 118, Height = 78, Stretch = Stretch.UniformToFill, Source = source };
        stack.Children.Add(image);
        stack.Children.Add(new TextBlock
        {
            Text = row.FileName,
            Foreground = Brushes.Gainsboro,
            TextWrapping = TextWrapping.Wrap,
            FontSize = Math.Max(10, FontSize - 2),
            Margin = new Thickness(0, 6, 0, 0)
        });
        border.Child = stack;
        return border;
    }

    private static T? FindDescendant<T>(DependencyObject? obj) where T : DependencyObject
    {
        if (obj is null) return null;
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(obj); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(obj, i);
            if (child is T typed) return typed;
            var descendant = FindDescendant<T>(child);
            if (descendant is not null) return descendant;
        }
        return null;
    }

    private void CaptureGridOffsets()
    {
        _gridScrollViewer ??= FindDescendant<ScrollViewer>(_grid);
        if (_gridScrollViewer is null) return;
        _lastVerticalOffset = _gridScrollViewer.VerticalOffset;
        _lastHorizontalOffset = _gridScrollViewer.HorizontalOffset;
    }

    private void RestoreGridOffsets()
    {
        if (_gridScrollViewer is null) return;
        Dispatcher.BeginInvoke(() =>
        {
            _gridScrollViewer.ScrollToVerticalOffset(_lastVerticalOffset);
            _gridScrollViewer.ScrollToHorizontalOffset(_lastHorizontalOffset);
        }, DispatcherPriority.Background);
    }

    private void ApplyFontScale()
    {
        FontSize = 14 * _fontScale;
        _detailTitle.FontSize = 18 * _fontScale;
        _summary.FontSize = 14 * _fontScale;
        _quota.FontSize = 14 * _fontScale;
        _transferSpeed.FontSize = 14 * _fontScale;
        _versionDriveInfo.FontSize = 12 * _fontScale;
        _status.FontSize = 14 * _fontScale;
        foreach (var button in new[] { _showButton, _syncButton, _forceTransferButton, _restoreOrphanButton, _deleteButton, _copyButton })
        {
            button.FontSize = 16 * _fontScale;
        }
        _search.FontSize = 16 * _fontScale;
        _filter.FontSize = 16 * _fontScale;
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        _fontScale = Math.Clamp(_fontScale + (e.Delta > 0 ? 0.05 : -0.05), 0.85, 1.8);
        ApplyFontScale();
        _status.Text = UiText.T($"表示倍率 {Math.Round(_fontScale * 100):0}%", $"Zoom {Math.Round(_fontScale * 100):0}%");
        e.Handled = true;
    }

    private void OnClosingSave(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            _settings.CloudDriveManagerWindowWidth = double.IsFinite(ActualWidth) && ActualWidth >= 640 ? ActualWidth : 1120;
            _settings.CloudDriveManagerWindowHeight = double.IsFinite(ActualHeight) && ActualHeight >= 440 ? ActualHeight : 760;
            _settings.CloudDriveManagerWindowLeft = double.IsFinite(Left) && Left >= 0 ? Left : -1;
            _settings.CloudDriveManagerWindowTop = double.IsFinite(Top) && Top >= 0 ? Top : -1;
            _settings.CloudDriveManagerDetailWidth = double.IsFinite(_detailColumn.ActualWidth) && _detailColumn.ActualWidth > 280 ? _detailColumn.ActualWidth : 420;
            _settings.CloudDriveManagerFontScale = _fontScale;
            _settingsStore.Save(_settings);
        }
        catch
        {
            // Geometry save failure must not block closing.
        }
    }
}
