using System;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MvSticky.Models;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class NoteMiniPreviewWindow : Window
{
    private readonly TextBlock _title;
    private readonly TextBlock _body;
    private Guid _noteId;

    public event Action<Guid>? NoteClicked;

    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(22, 23, 28));
    private static readonly Brush PanelBorder = new SolidColorBrush(Color.FromRgb(86, 88, 104));
    private static readonly Brush MainForeground = new SolidColorBrush(Color.FromRgb(238, 238, 242));
    private static readonly Brush SubForeground = new SolidColorBrush(Color.FromRgb(180, 184, 198));

    public NoteMiniPreviewWindow()
    {
        Title = "MvSticky Preview";
        Width = 400;
        Height = 240;
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Background = WindowBackground;
        Foreground = MainForeground;

        var root = new Border
        {
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(1),
            Background = WindowBackground,
            Padding = new Thickness(12)
        };

        var stack = new StackPanel();

        _title = new TextBlock
        {
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = MainForeground,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 0, 8)
        };
        stack.Children.Add(_title);

        _body = new TextBlock
        {
            FontSize = 13,
            Foreground = SubForeground,
            TextWrapping = TextWrapping.Wrap
        };
        stack.Children.Add(_body);

        root.Child = stack;
        Content = root;
        UiText.ApplyToWindow(this);

        MouseLeftButtonDown += (_, _) =>
        {
            if (_noteId != Guid.Empty)
            {
                NoteClicked?.Invoke(_noteId);
            }
        };
    }

    public void SetNote(StickyNote note)
    {
        _noteId = note.Id;
        _title.Text = string.IsNullOrWhiteSpace(note.TitleText) ? UiText.T("(タイトルなし)", "(No title)") : note.TitleText.Trim();

        var sb = new StringBuilder();
        var body = (note.Text ?? string.Empty).Replace("\r\n", " ").Replace("\n", " ").Trim();
        if (!string.IsNullOrWhiteSpace(body))
        {
            sb.AppendLine(body.Length > 180 ? body[..180] + "..." : body);
        }
        else
        {
            sb.AppendLine(UiText.T("本文なし", "No text"));
        }

        if (note.Blocks.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine(UiText.AttachmentCount(note.Blocks.Count));

            foreach (var block in note.Blocks.Take(5))
            {
                var label = block.Type.ToString();
                var source = string.IsNullOrWhiteSpace(block.OriginalSource) ? block.Source : block.OriginalSource;
                source = (source ?? string.Empty).Replace("\r\n", " ").Replace("\n", " ").Trim();

                if (source.Length > 96)
                {
                    source = source[..96] + "...";
                }

                sb.AppendLine($"・{label}: {source}");
            }

            if (note.Blocks.Count > 5)
            {
                sb.AppendLine(UiText.MoreCount(note.Blocks.Count - 5));
            }
        }

        _body.Text = sb.ToString().TrimEnd();
    }
}
