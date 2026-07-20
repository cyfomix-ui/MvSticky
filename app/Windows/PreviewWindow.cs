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
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class PreviewWindow : WpfWindow
{
    private readonly WpfMediaElement? _media;

    private PreviewWindow(NoteBlock block)
    {
        Title = "MvSticky Preview";
        Width = block.Type == NoteBlockType.Audio ? 360 : 420;
        Height = block.Type == NoteBlockType.Audio ? 160 : 320;
        MinWidth = 280;
        MinHeight = 140;
        WindowStartupLocation = WpfWindowStartupLocation.CenterScreen;
        ResizeMode = WpfResizeMode.CanResize;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(WpfColor.FromRgb(28, 28, 30));

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        if (block.Type == NoteBlockType.Image)
        {
            root.Children.Add(CreateImagePreview(block.Source));
        }
        else if (block.Type == NoteBlockType.Video || block.Type == NoteBlockType.Audio)
        {
            _media = CreateMediaPreview(block.Source, block.Type);
            root.Children.Add(_media);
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

        Content = root;
        UiText.ApplyToWindow(this);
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

    protected override void OnClosed(EventArgs e)
    {
        try
        {
            _media?.Stop();
        }
        catch
        {
            // 閉じる時のMediaElement例外は無視。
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

    private static WpfMediaElement CreateMediaPreview(string path, NoteBlockType type)
    {
        var media = new WpfMediaElement
        {
            Source = new Uri(path, UriKind.Absolute),
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Stop,
            Stretch = WpfStretch.Uniform,
            Volume = type == NoteBlockType.Audio ? 0.75 : 0.5,
            Margin = new WpfThickness(8),
            VerticalAlignment = WpfVerticalAlignment.Stretch,
            HorizontalAlignment = WpfHorizontalAlignment.Stretch
        };

        media.MediaOpened += (_, _) => media.Play();
        return media;
    }
}
