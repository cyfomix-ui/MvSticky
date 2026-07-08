using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using MvSticky.Models;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class NoteSearchWindow : Window
{
    private readonly IReadOnlyList<StickyNote> _notes;
    private readonly Action<Guid> _activateNote;
    private readonly Action<Guid?>? _highlightNote;
    private readonly Action<Guid>? _flashNote;
    private readonly TextBox _queryBox;
    private readonly ListBox _resultList;
    private readonly TextBlock _countText;

    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(24, 24, 28));
    private static readonly Brush PanelBackground = new SolidColorBrush(Color.FromRgb(34, 35, 42));
    private static readonly Brush PanelBorder = new SolidColorBrush(Color.FromRgb(86, 88, 104));
    private static readonly Brush MainForeground = new SolidColorBrush(Color.FromRgb(238, 238, 242));
    private static readonly Brush SubForeground = new SolidColorBrush(Color.FromRgb(180, 184, 198));
    private static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(92, 132, 255));

    public NoteSearchWindow(IReadOnlyList<StickyNote> notes, Action<Guid> activateNote, Action<Guid?>? highlightNote = null, Action<Guid>? flashNote = null)
    {
        _notes = notes;
        _activateNote = activateNote;
        _highlightNote = highlightNote;
        _flashNote = flashNote;

        Title = "MvSticky 付箋検索";
        Width = 680;
        Height = 480;
        MinWidth = 460;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = WindowBackground;
        Foreground = MainForeground;

        var root = new Grid
        {
            Margin = new Thickness(14),
            Background = WindowBackground
        };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        root.Children.Add(new TextBlock
        {
            Text = "タイトル + 本文から検索",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = MainForeground,
            Margin = new Thickness(0, 0, 0, 8)
        });

        _queryBox = new TextBox
        {
            FontSize = 16,
            Height = 36,
            Margin = new Thickness(0, 0, 0, 10),
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            Foreground = MainForeground,
            BorderBrush = Accent,
            CaretBrush = MainForeground,
            Padding = new Thickness(8, 3, 8, 3)
        };
        _queryBox.TextChanged += (_, _) => RefreshResults();
        _queryBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                ActivateSelected();
                e.Handled = true;
            }
        };
        Grid.SetRow(_queryBox, 1);
        root.Children.Add(_queryBox);

        _resultList = new ListBox
        {
            FontSize = 14,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            Foreground = MainForeground,
            BorderBrush = PanelBorder,
            Padding = new Thickness(2)
        };
        _resultList.Resources[typeof(ScrollBar)] = CreateVerySlimScrollBarStyle();
        _resultList.ItemTemplate = CreateResultTemplate();
        _resultList.SelectionChanged += (_, _) =>
        {
            if (_resultList.SelectedItem is NoteSearchResult result)
            {
                _highlightNote?.Invoke(result.Id);
            }
        };
        _resultList.PreviewMouseMove += (_, e) =>
        {
            var result = GetSearchResultFromSource(e.OriginalSource as DependencyObject);
            if (result is not null)
            {
                _highlightNote?.Invoke(result.Id);
            }
        };
        _resultList.PreviewMouseLeftButtonUp += (_, e) =>
        {
            var result = GetSearchResultFromSource(e.OriginalSource as DependencyObject);
            if (result is not null)
            {
                _highlightNote?.Invoke(result.Id);
                _flashNote?.Invoke(result.Id);
            }
        };
        _resultList.MouseDoubleClick += (_, _) => ActivateSelected();
        _resultList.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                ActivateSelected();
                e.Handled = true;
            }
        };
        Grid.SetRow(_resultList, 2);
        root.Children.Add(_resultList);

        var footer = new DockPanel
        {
            Margin = new Thickness(0, 10, 0, 0)
        };

        _countText = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = SubForeground
        };
        footer.Children.Add(_countText);

        var close = new Button
        {
            Content = "閉じる",
            Width = 96,
            Height = 32,
            Background = PanelBackground,
            Foreground = MainForeground,
            BorderBrush = PanelBorder
        };
        close.Click += (_, _) => Close();
        DockPanel.SetDock(close, Dock.Right);
        footer.Children.Add(close);

        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = root;
        UiText.ApplyToWindow(this);

        Loaded += (_, _) =>
        {
            RefreshResults();
            _queryBox.Focus();
        };
        Closed += (_, _) => _highlightNote?.Invoke(null);
    }

    private static Style CreateVerySlimScrollBarStyle()
    {
        var style = new Style(typeof(ScrollBar));

        var vertical = new Trigger
        {
            Property = ScrollBar.OrientationProperty,
            Value = Orientation.Vertical
        };
        vertical.Setters.Add(new Setter(FrameworkElement.WidthProperty, 6.0));
        vertical.Setters.Add(new Setter(Control.WidthProperty, 6.0));
        vertical.Setters.Add(new Setter(Control.MinWidthProperty, 6.0));
        vertical.Setters.Add(new Setter(Control.MaxWidthProperty, 6.0));
        style.Triggers.Add(vertical);

        var horizontal = new Trigger
        {
            Property = ScrollBar.OrientationProperty,
            Value = Orientation.Horizontal
        };
        horizontal.Setters.Add(new Setter(FrameworkElement.HeightProperty, 6.0));
        horizontal.Setters.Add(new Setter(Control.HeightProperty, 6.0));
        horizontal.Setters.Add(new Setter(Control.MinHeightProperty, 6.0));
        horizontal.Setters.Add(new Setter(Control.MaxHeightProperty, 6.0));
        style.Triggers.Add(horizontal);

        return style;
    }

    private static DataTemplate CreateResultTemplate()
    {
        var template = new DataTemplate(typeof(NoteSearchResult));

        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.MarginProperty, new Thickness(2, 2, 2, 4));
        border.SetValue(Border.PaddingProperty, new Thickness(8, 6, 8, 6));
        border.SetValue(Border.BackgroundProperty, PanelBackground);
        border.SetValue(Border.BorderBrushProperty, PanelBorder);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));

        var stack = new FrameworkElementFactory(typeof(StackPanel));
        stack.SetValue(StackPanel.OrientationProperty, Orientation.Vertical);

        var title = new FrameworkElementFactory(typeof(TextBlock));
        title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(NoteSearchResult.Title)));
        title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        title.SetValue(TextBlock.FontSizeProperty, 15.0);
        title.SetValue(TextBlock.ForegroundProperty, MainForeground);
        title.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

        var preview = new FrameworkElementFactory(typeof(TextBlock));
        preview.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(NoteSearchResult.Preview)));
        preview.SetValue(TextBlock.FontSizeProperty, 12.0);
        preview.SetValue(TextBlock.ForegroundProperty, SubForeground);
        preview.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        preview.SetValue(TextBlock.MarginProperty, new Thickness(0, 2, 0, 0));

        stack.AppendChild(title);
        stack.AppendChild(preview);
        border.AppendChild(stack);

        template.VisualTree = border;
        return template;
    }

    private static NoteSearchResult? GetSearchResultFromSource(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ListBoxItem item)
            {
                return item.DataContext as NoteSearchResult;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private void RefreshResults()
    {
        var query = _queryBox.Text?.Trim() ?? string.Empty;
        IEnumerable<StickyNote> source = _notes;

        if (!string.IsNullOrWhiteSpace(query))
        {
            source = source.Where(note =>
                Contains(note.TitleText, query) ||
                Contains(note.Text, query));
        }

        var results = source
            .OrderByDescending(n => n.UpdatedAt)
            .Select(n => new NoteSearchResult(n, query))
            .ToList();

        _resultList.ItemsSource = results;
        if (results.Count > 0)
        {
            _resultList.SelectedIndex = 0;
        }

        _countText.Text = UiText.Count(results.Count);
    }

    private static bool Contains(string? source, string query)
    {
        return !string.IsNullOrEmpty(source) &&
               source.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
    }

    private void ActivateSelected()
    {
        if (_resultList.SelectedItem is not NoteSearchResult result)
        {
            return;
        }

        _activateNote(result.Id);
        Close();
    }

    private sealed class NoteSearchResult
    {
        public Guid Id { get; }
        public string Title { get; }
        public string Preview { get; }

        public NoteSearchResult(StickyNote note, string query)
        {
            Id = note.Id;
            Title = string.IsNullOrWhiteSpace(note.TitleText)
                ? UiText.T("(タイトルなし)", "(No title)")
                : note.TitleText.Trim();

            Preview = CreatePreview(note, query);
        }

        private static string CreatePreview(StickyNote note, string query)
        {
            var text = (note.Text ?? string.Empty).Replace("\r\n", " ").Replace("\n", " ").Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                return UiText.Updated(note.UpdatedAt);
            }

            if (!string.IsNullOrWhiteSpace(query))
            {
                var index = text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);
                if (index >= 0)
                {
                    var start = Math.Max(0, index - 28);
                    var len = Math.Min(text.Length - start, 90);
                    var prefix = start > 0 ? "..." : string.Empty;
                    var suffix = start + len < text.Length ? "..." : string.Empty;
                    return prefix + text.Substring(start, len) + suffix;
                }
            }

            return text.Length > 100 ? text.Substring(0, 100) + "..." : text;
        }
    }
}
