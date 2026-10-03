using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Markup;
using System.Windows.Threading;
using MvSticky.Models;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed partial class StickyNoteWindow
{
    private static WeakReference<StickyNoteWindow>? _activePlaybackWindow;
    private readonly MediaElement _stickyMediaElement = new()
    {
        LoadedBehavior = MediaState.Manual,
        UnloadedBehavior = MediaState.Manual,
        Stretch = Stretch.Uniform,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch
    };
    private readonly DispatcherTimer _stickyPlaybackTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromMilliseconds(500)
    };
    private readonly DispatcherTimer _playbackSettingsSaveTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromMilliseconds(600)
    };

    private Guid? _playbackBlockId;
    private string _playbackPath = string.Empty;
    private bool _playbackPlaying;
    private bool _playbackSeeking;
    private bool _playbackContinuous;
    private bool _playbackMuted;
    private bool _playbackPendingAutoPlay;
    private bool _playbackInitialized;
    private double _playbackVolume = 0.48;
    private long _lastPlaybackUiSecond = -1;
    private long _lastPlaybackDurationSecond = -1;
    private bool? _lastRenderedPlaying;
    private bool? _lastRenderedContinuous;
    private bool? _lastRenderedMuted;
    private int _lastRenderedVolumePercent = -1;

    private Slider? _playbackSeekSlider;
    private TextBlock? _playbackCurrentTimeText;
    private TextBlock? _playbackDurationText;
    private TextBlock? _playbackVolumeText;
    private TextBlock? _playbackTitleText;
    private Button? _playPauseButton;
    private Button? _continuousButton;
    private Border? _playbackVolumeBadge;
    private DateTime _suppressAccidentalMediaImportUntilUtc = DateTime.MinValue;

    private void SuppressAccidentalMediaImport()
    {
        _suppressAccidentalMediaImportUntilUtc = DateTime.UtcNow.AddMilliseconds(1200);
    }

    private bool IsAccidentalMediaImportSuppressed() => DateTime.UtcNow < _suppressAccidentalMediaImportUntilUtc;

    private void EnsureStickyPlaybackInitialized()
    {
        if (_playbackInitialized) return;
        _playbackInitialized = true;

        try
        {
            var settings = new SettingsStore().Load();
            _playbackVolume = Math.Clamp(settings.InlineMediaVolume, 0, 1);
            _playbackContinuous = settings.InlineMediaContinuousPlay;
        }
        catch (Exception ex)
        {
            WriteMediaDiagnostic("LoadPlaybackSettings", string.Empty, ex);
        }

        _stickyMediaElement.Volume = _playbackVolume;
        _stickyMediaElement.MediaOpened += OnStickyMediaOpened;
        _stickyMediaElement.MediaEnded += (_, _) => OnStickyMediaEnded();
        _stickyMediaElement.MediaFailed += (_, e) => HandleStickyMediaFailure(e.ErrorException);
        _stickyPlaybackTimer.Tick += (_, _) => UpdateStickyPlaybackUi(fromTimer: true);
        _playbackSettingsSaveTimer.Tick += (_, _) =>
        {
            _playbackSettingsSaveTimer.Stop();
            SavePlaybackSettingsNow();
        };
    }

    private NoteBlock? GetSelectedPlayableMediaBlock()
    {
        var list = GetCarouselMediaList();
        return list.FirstOrDefault(x => x.Id == _inlinePreviewBlockId && IsPlayableBlock(x))
            ?? list.FirstOrDefault(IsPlayableBlock);
    }

    private static bool IsPlayableBlock(NoteBlock block) => block.Type is NoteBlockType.Audio or NoteBlockType.Video;

    private void StartStickyMediaPlaylist(NoteBlock block)
    {
        _playbackContinuous = true;
        SchedulePlaybackSettingsSave();
        StartOrToggleStickyMediaPlayback(block, continuous: true, forcePlay: true);
    }

    private void StartOrToggleStickyMediaPlayback(NoteBlock block, bool continuous, bool forcePlay = false, bool preserveThumbnailDisplay = false)
    {
        if (!preserveThumbnailDisplay)
        {
            RestoreNormalDisplayForInlineMediaPlayback();
        }
        EnsureStickyPlaybackInitialized();
        if (!IsPlayableBlock(block)) return;
        StopMediaCarouselTimers();

        if (_activePlaybackWindow is not null && _activePlaybackWindow.TryGetTarget(out var other) && !ReferenceEquals(other, this))
            other.StopStickyMediaPlayback(release: false);
        _activePlaybackWindow = new WeakReference<StickyNoteWindow>(this);

        if (_playbackBlockId == block.Id && !forcePlay)
        {
            if (_playbackPlaying) PauseStickyMediaPlayback();
            else ResumeStickyMediaPlayback();
            return;
        }

        if (!TryResolveReadableMediaSource(block, out var path, out var diagnostic))
        {
            ShowMediaAccessError(new[] { $"{GetCarouselDisplayTitle(block)}: {diagnostic}" });
            return;
        }

        try
        {
            _stickyPlaybackTimer.Stop();
            _playbackPendingAutoPlay = true;
            _playbackPlaying = false;
            _playbackBlockId = block.Id;
            _playbackPath = path;
            _playbackContinuous = continuous || _playbackContinuous;
            _inlinePreviewBlockId = block.Id;
            _lastPlaybackUiSecond = -1;
            _lastPlaybackDurationSecond = -1;

            // First rebuild/select the target card so the persistent MediaElement is attached
            // to the video surface. Source and Play are set only after attachment.
            RenderCards();
            if (block.Type == NoteBlockType.Audio)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => OpenStickyPlaybackSource(block.Id, path)));
            }
            else
            {
                Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
                {
                    if (_playbackBlockId == block.Id && string.Equals(_playbackPath, path, StringComparison.OrdinalIgnoreCase) && _stickyMediaElement.Source is null)
                    {
                        OpenStickyPlaybackSource(block.Id, path);
                    }
                }));
            }
        }
        catch (Exception ex)
        {
            HandleStickyMediaFailure(ex);
        }
    }

    private void OpenStickyPlaybackSource(Guid expectedBlockId, string path)
    {
        if (_playbackBlockId != expectedBlockId || !string.Equals(_playbackPath, path, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            _stickyMediaElement.Stop();
            _stickyMediaElement.Source = null;
            _stickyMediaElement.Position = TimeSpan.Zero;
            _stickyMediaElement.Volume = _playbackMuted ? 0 : _playbackVolume;
            _stickyMediaElement.Source = new Uri(path, UriKind.Absolute);
            UpdateStickyPlaybackUi(force: true);
        }
        catch (Exception ex)
        {
            HandleStickyMediaFailure(ex);
        }
    }

    private void OnStickyMediaOpened(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (_playbackPendingAutoPlay)
            {
                _playbackPendingAutoPlay = false;
                _stickyMediaElement.Play();
                _playbackPlaying = true;
                    StartPlaybackUiTimer();
            }
            UpdateStickyPlaybackUi(force: true);
        }
        catch (Exception ex)
        {
            HandleStickyMediaFailure(ex);
        }
    }

    private UIElement CreateStickyMediaPlaybackSurface(NoteBlock block, bool isVideo)
    {
        EnsureStickyPlaybackInitialized();
        DetachElementFromParent(_stickyMediaElement);

        var root = new Grid { Tag = "MvStickyPlaybackSurface", Background = Brushes.Transparent };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        if (isVideo)
        {
            Grid.SetRow(_stickyMediaElement, 0);
            root.Children.Add(_stickyMediaElement);
            root.Loaded += (_, _) =>
            {
                if (_playbackBlockId == block.Id && !string.IsNullOrWhiteSpace(_playbackPath) && _stickyMediaElement.Source is null)
                {
                    OpenStickyPlaybackSource(block.Id, _playbackPath);
                }
            };
        }
        else
        {
            root.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(28, 0, 0, 0)) });
        }

        var controls = CreateStickyPlaybackControls(block);
        Grid.SetRow(controls, 1);
        root.Children.Add(controls);
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => UpdateStickyPlaybackUi(force: true)));
        return root;
    }

    private UIElement CreateStickyPlaybackControls(NoteBlock block)
    {
        var compact = ActualWidth < 420;
        var shell = new Border
        {
            Tag = "MvStickyPlaybackControl",
            CornerRadius = new CornerRadius(compact ? 16 : 20),
            Background = new SolidColorBrush(Color.FromArgb(236, 18, 18, 22)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(180, 88, 92, 100)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(compact ? 10 : 14, compact ? 8 : 10, compact ? 10 : 14, compact ? 10 : 12),
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 2, Opacity = 0.42 },
            Margin = new Thickness(4, 4, 4, 6)
        };

        shell.PreviewMouseDown += (_, _) => SuppressAccidentalMediaImport();
        shell.PreviewMouseUp += (_, _) => SuppressAccidentalMediaImport();
        shell.PreviewMouseWheel += (_, _) => SuppressAccidentalMediaImport();

        shell.AllowDrop = true;
        shell.PreviewDragEnter += BlockPlaybackControlDrop;
        shell.PreviewDragOver += BlockPlaybackControlDrop;
        shell.PreviewDrop += BlockPlaybackControlDrop;
        shell.DragEnter += BlockPlaybackControlDrop;
        shell.DragOver += BlockPlaybackControlDrop;
        shell.Drop += BlockPlaybackControlDrop;

        var root = new Grid { Tag = "MvStickyPlaybackControl", AllowDrop = true };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        shell.Child = root;

        _playbackTitleText = new TextBlock
        {
            Text = GetCarouselDisplayTitle(block),
            ToolTip = GetCarouselDisplayTitle(block),
            Foreground = Brushes.White,
            FontWeight = FontWeights.SemiBold,
            FontSize = compact ? 13 : 14.5,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(4, 0, 4, 8)
        };
        root.Children.Add(_playbackTitleText);

        var rowButtons = new Grid { Tag = "MvStickyPlaybackControl", Margin = new Thickness(0, 0, 0, 8) };
        rowButtons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        rowButtons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rowButtons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetRow(rowButtons, 1);
        root.Children.Add(rowButtons);

        _playbackVolumeText = new TextBlock
        {
            Foreground = Brushes.White,
            FontSize = compact ? 12 : 13,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _playbackVolumeBadge = new Border
        {
            Tag = "MvStickyPlaybackControl",
            CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(Color.FromArgb(215, 42, 44, 50)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(82, 86, 92)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(compact ? 10 : 14, 8, compact ? 10 : 14, 8),
            Margin = new Thickness(0, 0, 12, 0),
            MinWidth = compact ? 92 : 112,
            Cursor = Cursors.Hand,
            ToolTip = UiText.T("クリック: ミュート／解除、ホイール: 音量変更", "Click: mute/unmute, wheel: volume"),
            Child = _playbackVolumeText,
            VerticalAlignment = VerticalAlignment.Center
        };
        _playbackVolumeBadge.MouseLeftButtonUp += (_, e) => { ToggleMute(); e.Handled = true; };
        _playbackVolumeBadge.PreviewMouseWheel += OnPlaybackPanelMouseWheel;
        Grid.SetColumn(_playbackVolumeBadge, 0);
        rowButtons.Children.Add(_playbackVolumeBadge);

        var controls = new StackPanel
        {
            Tag = "MvStickyPlaybackControl",
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var controlsScaler = new Viewbox
        {
            Tag = "MvStickyPlaybackControl",
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Child = controls
        };
        Grid.SetColumn(controlsScaler, 1);
        rowButtons.Children.Add(controlsScaler);

        controls.Children.Add(PlayerButton("⏮", () => PlayAdjacentStickyMedia(-1), UiText.T("前の曲", "Previous"), compact ? 44 : 50));
        controls.Children.Add(PlayerButton("10↺", () => SeekStickyMedia(-10), UiText.T("10秒戻る", "Back 10 seconds"), compact ? 38 : 44, accent: true, fontSize: compact ? 12 : 13));
        _playPauseButton = PlayerButton(_playbackPlaying ? "❚❚" : "▶", ToggleStickyMediaPlayback, UiText.T("再生／一時停止", "Play / Pause"), compact ? 62 : 72, primary: true, fontSize: compact ? 24 : 28);
        controls.Children.Add(_playPauseButton);
        controls.Children.Add(PlayerButton("■", () => StopStickyMediaPlayback(false), UiText.T("停止", "Stop"), compact ? 40 : 46));
        controls.Children.Add(PlayerButton("↻10", () => SeekStickyMedia(10), UiText.T("10秒進む", "Forward 10 seconds"), compact ? 38 : 44, accent: true, fontSize: compact ? 12 : 13));
        controls.Children.Add(PlayerButton("⏭", () => PlayAdjacentStickyMedia(1), UiText.T("次の曲", "Next"), compact ? 44 : 50));

        _continuousButton = PlayerButton("A", ToggleContinuousPlayback, UiText.T("連続再生 ON/OFF", "Continuous play ON/OFF"), compact ? 40 : 46, active: _playbackContinuous, fontSize: compact ? 20 : 22);
        Grid.SetColumn(_continuousButton, 2);
        rowButtons.Children.Add(_continuousButton);

        var timeline = new Grid { Tag = "MvStickyPlaybackControl" };
        timeline.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
        timeline.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        timeline.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
        Grid.SetRow(timeline, 2);
        root.Children.Add(timeline);

        _playbackCurrentTimeText = CreateFixedTimeText("00:00", HorizontalAlignment.Left);
        timeline.Children.Add(_playbackCurrentTimeText);

        _playbackSeekSlider = CreateOrangeSeekSlider();
        _playbackSeekSlider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => _playbackSeeking = true));
        _playbackSeekSlider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) => { _playbackSeeking = false; ApplySeekFromSlider(); }));
        _playbackSeekSlider.PreviewMouseLeftButtonUp += (_, _) => ApplySeekFromSlider();
        Grid.SetColumn(_playbackSeekSlider, 1);
        timeline.Children.Add(_playbackSeekSlider);

        _playbackDurationText = CreateFixedTimeText("--:--", HorizontalAlignment.Right);
        Grid.SetColumn(_playbackDurationText, 2);
        timeline.Children.Add(_playbackDurationText);

        return shell;
    }

    private static TextBlock CreateFixedTimeText(string text, HorizontalAlignment alignment) => new()
    {
        Text = text,
        Width = 46,
        Foreground = new SolidColorBrush(Color.FromRgb(225, 225, 228)),
        FontFamily = new FontFamily("Consolas"),
        FontSize = 11.5,
        TextAlignment = alignment == HorizontalAlignment.Right ? TextAlignment.Right : TextAlignment.Left,
        HorizontalAlignment = alignment,
        VerticalAlignment = VerticalAlignment.Center
    };

    private Button PlayerButton(string text, Action action, string tip, double diameter, bool primary = false, bool accent = false, bool active = false, double? fontSize = null)
    {
        var button = new Button
        {
            Content = text,
            Width = diameter,
            Height = diameter,
            Margin = new Thickness(primary ? 10 : 6, 0, primary ? 10 : 6, 0),
            ToolTip = tip,
            Tag = "MvStickyPlaybackControl",
            FontSize = fontSize ?? (primary ? 28 : (accent ? 13 : 18)),
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            Cursor = Cursors.Hand,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Template = CreateRoundButtonTemplate(primary, accent, active)
        };
        button.Click += (_, e) => { SuppressAccidentalMediaImport(); action(); e.Handled = true; };
        return button;
    }

    private static ControlTemplate CreateRoundButtonTemplate(bool primary, bool accent, bool active)
    {
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.Name = "RoundBorder";
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(999));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(primary ? 1.4 : 1.2));
        border.SetValue(Border.BorderBrushProperty, new SolidColorBrush(active || accent ? Color.FromRgb(255, 136, 64) : Color.FromArgb(180, 110, 114, 122)));
        border.SetValue(Border.BackgroundProperty, new SolidColorBrush(primary
            ? Color.FromArgb(235, 48, 50, 56)
            : active
                ? Color.FromArgb(220, 72, 54, 46)
                : Color.FromArgb(220, 56, 58, 64)));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, false);
        border.AppendChild(presenter);
        template.VisualTree = border;

        var hover = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(primary ? Color.FromArgb(245, 60, 63, 70) : Color.FromArgb(235, 72, 75, 82)), "RoundBorder"));
        hover.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(255, 150, 86)), "RoundBorder"));
        template.Triggers.Add(hover);

        var pressed = new Trigger { Property = Button.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(primary ? Color.FromArgb(255, 36, 38, 44) : Color.FromArgb(245, 42, 44, 50)), "RoundBorder"));
        pressed.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(255, 122, 47)), "RoundBorder"));
        template.Triggers.Add(pressed);
        return template;
    }

    private static Slider CreateOrangeSeekSlider()
    {
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            IsMoveToPointEnabled = true,
            Tag = "MvStickyPlaybackControl",
            Height = 30,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 8, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0)
        };
        slider.Template = (ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Slider}'>
  <Grid Margin='0,0,0,0'>
    <Track x:Name='PART_Track' VerticalAlignment='Center'>
      <Track.DecreaseRepeatButton>
        <RepeatButton Command='Slider.DecreaseLarge' Focusable='False' IsTabStop='False'>
          <RepeatButton.Template>
            <ControlTemplate TargetType='{x:Type RepeatButton}'>
              <Border Height='6' CornerRadius='3' Background='#FF7A2F' VerticalAlignment='Center'/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.DecreaseRepeatButton>
      <Track.Thumb>
        <Thumb Focusable='False' IsTabStop='False' Width='20' Height='20'>
          <Thumb.Template>
            <ControlTemplate TargetType='{x:Type Thumb}'>
              <Grid>
                <Ellipse Width='20' Height='20' Fill='White' Stroke='#FF7A2F' StrokeThickness='2'/>
              </Grid>
            </ControlTemplate>
          </Thumb.Template>
        </Thumb>
      </Track.Thumb>
      <Track.IncreaseRepeatButton>
        <RepeatButton Command='Slider.IncreaseLarge' Focusable='False' IsTabStop='False'>
          <RepeatButton.Template>
            <ControlTemplate TargetType='{x:Type RepeatButton}'>
              <Border Height='6' CornerRadius='3' Background='#4A4A50' VerticalAlignment='Center'/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.IncreaseRepeatButton>
    </Track>
  </Grid>
</ControlTemplate>");
        return slider;
    }

    private static void BlockPlaybackControlDrop(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void OnPlaybackPanelMouseWheel(object sender, MouseWheelEventArgs e)
    {
        SuppressAccidentalMediaImport();
        var step = e.Delta > 0 ? 0.05 : -0.05;
        _playbackMuted = false;
        SetStickyPlaybackVolume(_playbackVolume + step);
        e.Handled = true;
    }

    private void ToggleStickyMediaPlayback() { if (_playbackPlaying) PauseStickyMediaPlayback(); else ResumeStickyMediaPlayback(); }

    private void PauseStickyMediaPlayback()
    {
        try
        {
            _stickyMediaElement.Pause();
            _playbackPlaying = false;
            _stickyPlaybackTimer.Stop();
            UpdateStickyPlaybackUi(force: true);
        }
        catch (Exception ex) { WriteMediaDiagnostic("PauseInlinePlayback", _playbackPath, ex); }
    }

    private void ResumeStickyMediaPlayback()
    {
        try
        {
            if (_playbackBlockId is null)
            {
                var block = GetSelectedPlayableMediaBlock();
                if (block is not null) StartOrToggleStickyMediaPlayback(block, _playbackContinuous, true);
                return;
            }
            _stickyMediaElement.Play();
            _playbackPlaying = true;
            StartPlaybackUiTimer();
            UpdateStickyPlaybackUi(force: true);
        }
        catch (Exception ex) { HandleStickyMediaFailure(ex); }
    }

    private void StartPlaybackUiTimer()
    {
        if (!_stickyPlaybackTimer.IsEnabled) _stickyPlaybackTimer.Start();
    }

    private void StopStickyMediaPlayback(bool release)
    {
        _stickyPlaybackTimer.Stop();
        _playbackPendingAutoPlay = false;
        try { _stickyMediaElement.Stop(); _stickyMediaElement.Position = TimeSpan.Zero; } catch (Exception ex) { WriteMediaDiagnostic("StopInlinePlayback", _playbackPath, ex); }
        _playbackPlaying = false;
        _lastPlaybackUiSecond = -1;
        if (release)
        {
            _playbackSettingsSaveTimer.Stop();
            SavePlaybackSettingsNow();
            DetachElementFromParent(_stickyMediaElement);
            _stickyMediaElement.Source = null;
            _playbackBlockId = null;
            _playbackPath = string.Empty;
            if (_activePlaybackWindow is not null && _activePlaybackWindow.TryGetTarget(out var active) && ReferenceEquals(active, this))
                _activePlaybackWindow = null;
        }
        UpdateStickyPlaybackUi(force: true);
    }

    private void SeekStickyMedia(double seconds)
    {
        try
        {
            var next = _stickyMediaElement.Position + TimeSpan.FromSeconds(seconds);
            var max = _stickyMediaElement.NaturalDuration.HasTimeSpan ? _stickyMediaElement.NaturalDuration.TimeSpan : TimeSpan.MaxValue;
            if (next < TimeSpan.Zero) next = TimeSpan.Zero;
            if (next > max) next = max;
            _stickyMediaElement.Position = next;
            _lastPlaybackUiSecond = -1;
            UpdateStickyPlaybackUi(force: true);
        }
        catch (Exception ex) { WriteMediaDiagnostic("SeekInlinePlayback", _playbackPath, ex); }
    }

    private void ApplySeekFromSlider()
    {
        if (_playbackSeekSlider?.IsEnabled == true)
        {
            try
            {
                _stickyMediaElement.Position = TimeSpan.FromSeconds(_playbackSeekSlider.Value);
                _lastPlaybackUiSecond = -1;
                UpdateStickyPlaybackUi(force: true);
            }
            catch (Exception ex) { WriteMediaDiagnostic("SeekSliderInlinePlayback", _playbackPath, ex); }
        }
    }

    private void PlayAdjacentStickyMedia(int delta)
    {
        var list = GetCarouselMediaList().Where(IsPlayableBlock).ToList();
        if (list.Count == 0) return;
        var index = list.FindIndex(x => x.Id == _playbackBlockId);
        if (index < 0) index = delta > 0 ? -1 : list.Count;
        var next = index + delta;
        if (next < 0 || next >= list.Count) return;
        StartOrToggleStickyMediaPlayback(list[next], _playbackContinuous, forcePlay: true);
    }

    private void OnStickyMediaEnded()
    {
        _stickyPlaybackTimer.Stop();
        _playbackPlaying = false;
        if (_playbackContinuous)
        {
            var before = _playbackBlockId;
            PlayAdjacentStickyMedia(1);
            if (_playbackBlockId != before) return;
        }
        try { _stickyMediaElement.Stop(); _stickyMediaElement.Position = TimeSpan.Zero; } catch (Exception ex) { WriteMediaDiagnostic("MediaEndedStop", _playbackPath, ex); }
        _lastPlaybackUiSecond = -1;
        UpdateStickyPlaybackUi(force: true);
    }

    private void ToggleContinuousPlayback()
    {
        _playbackContinuous = !_playbackContinuous;
        SchedulePlaybackSettingsSave();
        UpdateStickyPlaybackUi(force: true);
    }

    private void ToggleMute()
    {
        _playbackMuted = !_playbackMuted;
        _stickyMediaElement.Volume = _playbackMuted ? 0 : _playbackVolume;
        UpdateStickyPlaybackUi(force: true);
    }

    private void SetStickyPlaybackVolume(double value)
    {
        _playbackVolume = Math.Clamp(Math.Round(value * 20) / 20.0, 0, 1);
        if (!_playbackMuted) _stickyMediaElement.Volume = _playbackVolume;
        SchedulePlaybackSettingsSave();
        UpdateStickyPlaybackUi(force: true);
    }

    private void SchedulePlaybackSettingsSave()
    {
        _playbackSettingsSaveTimer.Stop();
        _playbackSettingsSaveTimer.Start();
    }

    private void SavePlaybackSettingsNow()
    {
        try
        {
            var store = new SettingsStore();
            var settings = store.Load();
            settings.InlineMediaVolume = _playbackVolume;
            settings.InlineMediaContinuousPlay = _playbackContinuous;
            store.Save(settings);
        }
        catch (Exception ex) { WriteMediaDiagnostic("SavePlaybackSettings", string.Empty, ex); }
    }

    private void UpdateStickyPlaybackUi(bool fromTimer = false, bool force = false)
    {
        var sw = fromTimer ? Stopwatch.StartNew() : null;
        try
        {
            var duration = _stickyMediaElement.NaturalDuration.HasTimeSpan ? _stickyMediaElement.NaturalDuration.TimeSpan : TimeSpan.Zero;
            var position = _stickyMediaElement.Position;
            var positionSecond = Math.Max(0, (long)position.TotalSeconds);
            var durationSecond = duration > TimeSpan.Zero ? Math.Max(0, (long)duration.TotalSeconds) : -1;

            if (force || positionSecond != _lastPlaybackUiSecond || durationSecond != _lastPlaybackDurationSecond)
            {
                if (_playbackCurrentTimeText is not null) _playbackCurrentTimeText.Text = FormatMediaTime(position);
                if (_playbackDurationText is not null) _playbackDurationText.Text = duration > TimeSpan.Zero ? FormatMediaTime(duration) : "--:--";
                if (_playbackSeekSlider is not null && !_playbackSeeking)
                {
                    var enabled = duration > TimeSpan.Zero;
                    if (_playbackSeekSlider.IsEnabled != enabled) _playbackSeekSlider.IsEnabled = enabled;
                    var maximum = Math.Max(1, duration.TotalSeconds);
                    if (Math.Abs(_playbackSeekSlider.Maximum - maximum) > 0.5) _playbackSeekSlider.Maximum = maximum;
                    var value = Math.Clamp(position.TotalSeconds, 0, maximum);
                    if (Math.Abs(_playbackSeekSlider.Value - value) > 0.45) _playbackSeekSlider.Value = value;
                }
                _lastPlaybackUiSecond = positionSecond;
                _lastPlaybackDurationSecond = durationSecond;
            }

            if (force || _lastRenderedPlaying != _playbackPlaying)
            {
                if (_playPauseButton is not null) _playPauseButton.Content = _playbackPlaying ? "❚❚" : "▶";
                _lastRenderedPlaying = _playbackPlaying;
            }
            if (force || _lastRenderedContinuous != _playbackContinuous)
            {
                if (_continuousButton is not null)
                {
                    _continuousButton.Foreground = _playbackContinuous ? new SolidColorBrush(Color.FromRgb(255, 147, 80)) : Brushes.White;
                    _continuousButton.ToolTip = _playbackContinuous ? UiText.T("連続再生 ON", "Continuous play ON") : UiText.T("連続再生 OFF", "Continuous play OFF");
                }
                _lastRenderedContinuous = _playbackContinuous;
            }
            var volumePercent = (int)Math.Round(_playbackVolume * 100);
            if (force || _lastRenderedVolumePercent != volumePercent || _lastRenderedMuted != _playbackMuted)
            {
                if (_playbackVolumeText is not null)
                    _playbackVolumeText.Text = _playbackMuted ? UiText.T("🔇 ミュート", "🔇 Muted") : UiText.T($"音量 {volumePercent}%", $"Volume {volumePercent}%");
                if (_playbackVolumeBadge is not null)
                    _playbackVolumeBadge.BorderBrush = new SolidColorBrush(_playbackMuted ? Color.FromRgb(150, 82, 82) : Color.FromRgb(255, 122, 47));
                _lastRenderedVolumePercent = volumePercent;
                _lastRenderedMuted = _playbackMuted;
            }
        }
        catch (Exception ex)
        {
            WriteMediaDiagnostic("UpdatePlaybackUi", _playbackPath, ex);
        }
        finally
        {
            if (sw is not null)
            {
                sw.Stop();
                if (sw.ElapsedMilliseconds > 80)
                    WriteMediaDiagnostic("SlowPlaybackUiTick", _playbackPath, new TimeoutException($"UI tick took {sw.ElapsedMilliseconds} ms"));
            }
        }
    }

    private void HandleStickyMediaFailure(Exception? ex)
    {
        _stickyPlaybackTimer.Stop();
        _playbackPendingAutoPlay = false;
        _playbackPlaying = false;
        var hresult = ex?.HResult ?? 0;
        var kind = hresult == unchecked((int)0x80070005)
            ? UiText.T("アクセス拒否", "Access denied")
            : UiText.T("この形式またはコーデックは付箋内再生に対応していないか、ファイルが破損・消失しています", "This format or codec may not be supported for in-note playback, or the file is damaged/missing");
        WriteMediaDiagnostic("InlinePlayback", _playbackPath, ex ?? new InvalidOperationException(kind));
        MessageBox.Show(UiText.T($"付箋内で再生できません。\n原因候補: {kind}\n右クリックの『外部プレイヤーで開く』または『メディアを再リンク』をお試しください。", $"Cannot play this media in the note.\nPossible cause: {kind}\nTry 'Open in external player' or 'Relink media' from the context menu."), "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
        UpdateStickyPlaybackUi(force: true);
    }
}
