using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MvSticky.Models;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfImage = System.Windows.Controls.Image;
using WpfMediaElement = System.Windows.Controls.MediaElement;
using WpfOrientation = System.Windows.Controls.Orientation;
using WpfResizeMode = System.Windows.ResizeMode;
using WpfStackPanel = System.Windows.Controls.StackPanel;
using WpfStretch = System.Windows.Media.Stretch;
using WpfTextBlock = System.Windows.Controls.TextBlock;
using WpfThickness = System.Windows.Thickness;
using WpfVerticalAlignment = System.Windows.VerticalAlignment;
using WpfWindow = System.Windows.Window;
using WpfWindowStartupLocation = System.Windows.WindowStartupLocation;
using WpfWindowStyle = System.Windows.WindowStyle;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class PreviewWindow : WpfWindow
{
    private readonly WpfMediaElement? _media;
    private readonly bool _closeOnDeactivate;
    private readonly Guid? _thumbnailVideoBlockId;
    private static PreviewWindow? _activeThumbnailVideoWindow;
    private static Guid? _recentlyDeactivatedThumbnailVideoBlockId;
    private static DateTime _recentlyDeactivatedThumbnailVideoAtUtc = DateTime.MinValue;

    private PreviewWindow(NoteBlock block, string? sourceOverride = null, bool thumbnailVideoMode = false)
    {
        var source = string.IsNullOrWhiteSpace(sourceOverride) ? block.Source : sourceOverride;
        _closeOnDeactivate = thumbnailVideoMode;
        _thumbnailVideoBlockId = thumbnailVideoMode ? block.Id : null;

        Title = thumbnailVideoMode ? "MvSticky Video Preview" : "MvSticky Preview";
        Width = thumbnailVideoMode ? 640 : block.Type == NoteBlockType.Audio ? 360 : 420;
        Height = thumbnailVideoMode ? 360 : block.Type == NoteBlockType.Audio ? 160 : 320;
        MinWidth = thumbnailVideoMode ? 320 : 280;
        MinHeight = thumbnailVideoMode ? 180 : 140;
        WindowStartupLocation = thumbnailVideoMode ? WpfWindowStartupLocation.Manual : WpfWindowStartupLocation.CenterScreen;
        ResizeMode = thumbnailVideoMode ? WpfResizeMode.NoResize : WpfResizeMode.CanResize;
        ShowInTaskbar = false;
        Background = thumbnailVideoMode ? WpfBrushes.Black : new SolidColorBrush(WpfColor.FromRgb(28, 28, 30));

        if (thumbnailVideoMode)
        {
            WindowStyle = WpfWindowStyle.None;
            Topmost = true;
        }

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        if (!thumbnailVideoMode)
        {
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        if (block.Type == NoteBlockType.Image)
        {
            root.Children.Add(CreateImagePreview(source));
        }
        else if (block.Type == NoteBlockType.Video || block.Type == NoteBlockType.Audio)
        {
            _media = CreateMediaPreview(source, block.Type, thumbnailVideoMode);
            if (thumbnailVideoMode)
            {
                root.Children.Add(new Border
                {
                    BorderBrush = new SolidColorBrush(WpfColor.FromArgb(220, 72, 72, 82)),
                    BorderThickness = new WpfThickness(2),
                    Background = WpfBrushes.Black,
                    Child = _media
                });
            }
            else
            {
                root.Children.Add(_media);
            }
        }
        else
        {
            root.Children.Add(new WpfTextBlock
            {
                Text = block.Source,
                Foreground = WpfBrushes.White,
                TextWrapping = TextWrapping.Wrap,
                Margin = new WpfThickness(12)
            });
        }

        if (!thumbnailVideoMode)
        {
            var buttons = new WpfStackPanel
            {
                Orientation = WpfOrientation.Horizontal,
                HorizontalAlignment = WpfHorizontalAlignment.Right,
                Margin = new WpfThickness(8)
            };

            if (_media is not null)
            {
                var play = new WpfButton { Content = "再生", Width = 72, Margin = new WpfThickness(0, 0, 6, 0) };
                play.Click += (_, _) => _media.Play();

                var pause = new WpfButton { Content = "一時停止", Width = 78, Margin = new WpfThickness(0, 0, 6, 0) };
                pause.Click += (_, _) => _media.Pause();

                var stop = new WpfButton { Content = "停止", Width = 72, Margin = new WpfThickness(0, 0, 6, 0) };
                stop.Click += (_, _) => _media.Stop();

                buttons.Children.Add(play);
                buttons.Children.Add(pause);
                buttons.Children.Add(stop);
            }

            var close = new WpfButton { Content = "閉じる", Width = 72 };
            close.Click += (_, _) => Close();
            buttons.Children.Add(close);

            Grid.SetRow(buttons, 1);
            root.Children.Add(buttons);
        }

        Content = root;
        UiText.ApplyToWindow(this);

        if (thumbnailVideoMode)
        {
            Loaded += (_, _) => PositionNearCursor();
        }

        if (_closeOnDeactivate)
        {
            Deactivated += OnThumbnailVideoDeactivated;
        }
    }

    public static bool ToggleThumbnailVideo(NoteBlock block, string resolvedPath)
    {
        if (block.Type != NoteBlockType.Video || !File.Exists(resolvedPath))
        {
            return false;
        }

        // Clicking the thumbnail that owns the active preview deactivates the preview before
        // WPF routes the click to the sticky window. Remember that deactivation briefly so
        // the same click closes the preview instead of immediately opening a replacement.
        if (_activeThumbnailVideoWindow is not null)
        {
            if (_activeThumbnailVideoWindow._thumbnailVideoBlockId == block.Id)
            {
                _activeThumbnailVideoWindow.Close();
                return true;
            }

            _activeThumbnailVideoWindow.Close();
        }

        if (_recentlyDeactivatedThumbnailVideoBlockId == block.Id &&
            DateTime.UtcNow - _recentlyDeactivatedThumbnailVideoAtUtc < TimeSpan.FromMilliseconds(650))
        {
            _recentlyDeactivatedThumbnailVideoBlockId = null;
            return true;
        }

        try
        {
            var window = new PreviewWindow(block, resolvedPath, thumbnailVideoMode: true);
            _activeThumbnailVideoWindow = window;
            window.Show();
            return true;
        }
        catch
        {
            _activeThumbnailVideoWindow = null;
            return false;
        }
    }

    public static bool TryShow(NoteBlock block)
    {
        if (block.Type != NoteBlockType.Image &&
            block.Type != NoteBlockType.Video &&
            block.Type != NoteBlockType.Audio)
        {
            return false;
        }

        if (!File.Exists(block.Source))
        {
            return false;
        }

        try
        {
            var window = new PreviewWindow(block);
            window.Show();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void PositionNearCursor()
    {
        try
        {
            var cursor = System.Windows.Forms.Cursor.Position;
            var screen = System.Windows.Forms.Screen.FromPoint(cursor);
            var work = screen.WorkingArea;
            var source = PresentationSource.FromVisual(this);
            var fromDevice = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            var cursorDip = fromDevice.Transform(new Point(cursor.X, cursor.Y));
            var workTopLeft = fromDevice.Transform(new Point(work.Left, work.Top));
            var workBottomRight = fromDevice.Transform(new Point(work.Right, work.Bottom));
            const double offset = 18.0;

            var left = cursorDip.X + offset;
            var top = cursorDip.Y + offset;
            if (left + Width > workBottomRight.X) left = cursorDip.X - Width - offset;
            if (top + Height > workBottomRight.Y) top = cursorDip.Y - Height - offset;

            Left = Math.Max(workTopLeft.X, Math.Min(left, workBottomRight.X - Width));
            Top = Math.Max(workTopLeft.Y, Math.Min(top, workBottomRight.Y - Height));
        }
        catch
        {
            WindowStartupLocation = WpfWindowStartupLocation.CenterScreen;
        }
    }

    private void OnThumbnailVideoDeactivated(object? sender, EventArgs e)
    {
        if (!_closeOnDeactivate || !IsVisible) return;

        _recentlyDeactivatedThumbnailVideoBlockId = _thumbnailVideoBlockId;
        _recentlyDeactivatedThumbnailVideoAtUtc = DateTime.UtcNow;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        try
        {
            _media?.Stop();
            if (_media is not null) _media.Source = null;
        }
        catch
        {
            // 閉じる時のMediaElement例外は無視。
        }

        if (ReferenceEquals(_activeThumbnailVideoWindow, this))
        {
            _activeThumbnailVideoWindow = null;
        }

        base.OnClosed(e);
    }

    private static UIElement CreateImagePreview(string path)
    {
        var bi = new BitmapImage();
        bi.BeginInit();
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.UriSource = new Uri(path, UriKind.Absolute);
        bi.EndInit();
        bi.Freeze();

        return new Border
        {
            Margin = new WpfThickness(8),
            Background = WpfBrushes.Black,
            Child = new WpfImage
            {
                Source = bi,
                Stretch = WpfStretch.Uniform
            }
        };
    }

    private static WpfMediaElement CreateMediaPreview(string path, NoteBlockType type, bool compactVideoMode = false)
    {
        var media = new WpfMediaElement
        {
            Source = new Uri(path, UriKind.Absolute),
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Stop,
            Stretch = WpfStretch.Uniform,
            Volume = type == NoteBlockType.Audio ? 0.75 : 0.5,
            Margin = compactVideoMode ? new WpfThickness(0) : new WpfThickness(8),
            VerticalAlignment = WpfVerticalAlignment.Stretch,
            HorizontalAlignment = WpfHorizontalAlignment.Stretch
        };

        media.MediaOpened += (_, _) => media.Play();
        return media;
    }
}
