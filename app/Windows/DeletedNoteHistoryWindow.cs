using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MvSticky.Models;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class DeletedNoteHistoryWindow : Window
{
    private readonly Func<Guid, bool> _restoreNote;
    private readonly Action<Guid> _deleteForever;
    private readonly TextBox _queryBox;
    private readonly ListBox _resultList;
    private readonly TextBlock _countText;
    private readonly Image _previewImage;
    private readonly TextBlock _previewTitle;
    private readonly TextBlock _previewMeta;
    private readonly TextBlock _previewBody;
    private List<DeletedNoteEntry> _entries;

    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(24, 24, 28));
    private static readonly Brush PanelBackground = new SolidColorBrush(Color.FromRgb(34, 35, 42));
    private static readonly Brush PanelBorder = new SolidColorBrush(Color.FromRgb(86, 88, 104));
    private static readonly Brush MainForeground = new SolidColorBrush(Color.FromRgb(238, 238, 242));
    private static readonly Brush SubForeground = new SolidColorBrush(Color.FromRgb(180, 184, 198));
    private static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(92, 132, 255));

    public DeletedNoteHistoryWindow(IReadOnlyList<DeletedNoteEntry> entries, Func<Guid, bool> restoreNote, Action<Guid> deleteForever)
    {
        _entries = entries.ToList();
        _restoreNote = restoreNote;
        _deleteForever = deleteForever;

        Title = "MvSticky 削除付箋履歴";
        Width = 820;
        Height = 560;
        MinWidth = 620;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = WindowBackground;
        Foreground = MainForeground;

        var root = new Grid { Margin = new Thickness(14), Background = WindowBackground };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        root.Children.Add(new TextBlock
        {
            Text = "削除した付箋の履歴",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = MainForeground,
            Margin = new Thickness(0, 0, 0, 8)
        });

        _queryBox = new TextBox
        {
            FontSize = 15,
            Height = 34,
            Margin = new Thickness(0, 0, 0, 10),
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            Foreground = MainForeground,
            BorderBrush = Accent,
            CaretBrush = MainForeground,
            Padding = new Thickness(8, 3, 8, 3)
        };
        _queryBox.TextChanged += (_, _) => RefreshResults();
        Grid.SetRow(_queryBox, 1);
        root.Children.Add(_queryBox);

        var bodyGrid = new Grid();
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });
        Grid.SetRow(bodyGrid, 2);
        root.Children.Add(bodyGrid);

        _resultList = new ListBox
        {
            FontSize = 14,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Color.FromRgb(18, 19, 24)),
            Foreground = MainForeground,
            BorderBrush = PanelBorder,
            Padding = new Thickness(2)
        };
        _resultList.Resources[typeof(ScrollBar)] = CreateSlimScrollBarStyle();
        _resultList.ItemTemplate = CreateResultTemplate();
        _resultList.SelectionChanged += (_, _) => UpdatePreview();
        _resultList.MouseDoubleClick += (_, _) => RestoreSelected();
        _resultList.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                RestoreSelected();
                e.Handled = true;
            }
            else if (e.Key == Key.Delete)
            {
                DeleteForeverSelected();
                e.Handled = true;
            }
        };
        Grid.SetColumn(_resultList, 0);
        bodyGrid.Children.Add(_resultList);

        var preview = new Border
        {
            Background = PanelBackground,
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12)
        };
        Grid.SetColumn(preview, 2);
        bodyGrid.Children.Add(preview);

        var previewStack = new StackPanel { Orientation = Orientation.Vertical };
        preview.Child = previewStack;

        _previewImage = new Image
        {
            MaxHeight = 320,
            MinHeight = 180,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 10),
            Stretch = Stretch.Uniform
        };
        previewStack.Children.Add(_previewImage);

        _previewTitle = new TextBlock
        {
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Foreground = MainForeground,
            TextWrapping = TextWrapping.Wrap
        };
        previewStack.Children.Add(_previewTitle);

        _previewMeta = new TextBlock
        {
            FontSize = 12,
            Foreground = SubForeground,
            Margin = new Thickness(0, 4, 0, 8),
            TextWrapping = TextWrapping.Wrap
        };
        previewStack.Children.Add(_previewMeta);

        _previewBody = new TextBlock
        {
            FontSize = 13,
            Foreground = MainForeground,
            TextWrapping = TextWrapping.Wrap
        };
        previewStack.Children.Add(_previewBody);

        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        _countText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = SubForeground };
        footer.Children.Add(_countText);

        var close = CreateFooterButton("閉じる");
        close.Click += (_, _) => Close();
        DockPanel.SetDock(close, Dock.Right);
        footer.Children.Add(close);

        var delete = CreateFooterButton("完全削除");
        delete.Click += (_, _) => DeleteForeverSelected();
        DockPanel.SetDock(delete, Dock.Right);
        footer.Children.Add(delete);

        var restore = CreateFooterButton("復元");
        restore.Click += (_, _) => RestoreSelected();
        DockPanel.SetDock(restore, Dock.Right);
        footer.Children.Add(restore);

        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = root;
        UiText.ApplyToWindow(this);
        Loaded += (_, _) =>
        {
            RefreshResults();
            _queryBox.Focus();
        };
    }

    private static Button CreateFooterButton(string text)
    {
        return new Button
        {
            Content = text,
            Width = 94,
            Height = 32,
            Margin = new Thickness(6, 0, 0, 0),
            Background = PanelBackground,
            Foreground = MainForeground,
            BorderBrush = PanelBorder
        };
    }

    private static Style CreateSlimScrollBarStyle()
    {
        var style = new Style(typeof(ScrollBar));
        var vertical = new Trigger { Property = ScrollBar.OrientationProperty, Value = Orientation.Vertical };
        vertical.Setters.Add(new Setter(FrameworkElement.WidthProperty, 8.0));
        vertical.Setters.Add(new Setter(Control.WidthProperty, 8.0));
        vertical.Setters.Add(new Setter(Control.MinWidthProperty, 8.0));
        vertical.Setters.Add(new Setter(Control.MaxWidthProperty, 8.0));
        style.Triggers.Add(vertical);
        var horizontal = new Trigger { Property = ScrollBar.OrientationProperty, Value = Orientation.Horizontal };
        horizontal.Setters.Add(new Setter(FrameworkElement.HeightProperty, 8.0));
        horizontal.Setters.Add(new Setter(Control.HeightProperty, 8.0));
        horizontal.Setters.Add(new Setter(Control.MinHeightProperty, 8.0));
        horizontal.Setters.Add(new Setter(Control.MaxHeightProperty, 8.0));
        style.Triggers.Add(horizontal);
        return style;
    }

    private static DataTemplate CreateResultTemplate()
    {
        var template = new DataTemplate(typeof(DeletedNoteView));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.MarginProperty, new Thickness(2, 2, 2, 4));
        border.SetValue(Border.PaddingProperty, new Thickness(8, 6, 8, 6));
        border.SetValue(Border.BackgroundProperty, PanelBackground);
        border.SetValue(Border.BorderBrushProperty, PanelBorder);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));

        var dock = new FrameworkElementFactory(typeof(DockPanel));
        dock.SetValue(DockPanel.LastChildFillProperty, true);

        var image = new FrameworkElementFactory(typeof(Image));
        image.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding(nameof(DeletedNoteView.ListThumbnail)));
        image.SetValue(Image.WidthProperty, 96.0);
        image.SetValue(Image.HeightProperty, 96.0);
        image.SetValue(Image.MarginProperty, new Thickness(0, 0, 10, 0));
        image.SetValue(Image.StretchProperty, Stretch.UniformToFill);
        image.SetValue(DockPanel.DockProperty, Dock.Left);
        dock.AppendChild(image);

        var stack = new FrameworkElementFactory(typeof(StackPanel));
        stack.SetValue(StackPanel.OrientationProperty, Orientation.Vertical);

        var title = new FrameworkElementFactory(typeof(TextBlock));
        title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(DeletedNoteView.Title)));
        title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        title.SetValue(TextBlock.FontSizeProperty, 15.0);
        title.SetValue(TextBlock.ForegroundProperty, MainForeground);
        title.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

        var meta = new FrameworkElementFactory(typeof(TextBlock));
        meta.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(DeletedNoteView.Meta)));
        meta.SetValue(TextBlock.FontSizeProperty, 12.0);
        meta.SetValue(TextBlock.ForegroundProperty, SubForeground);
        meta.SetValue(TextBlock.MarginProperty, new Thickness(0, 3, 0, 3));
        meta.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

        var preview = new FrameworkElementFactory(typeof(TextBlock));
        preview.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(DeletedNoteView.Preview)));
        preview.SetValue(TextBlock.FontSizeProperty, 12.0);
        preview.SetValue(TextBlock.ForegroundProperty, SubForeground);
        preview.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        preview.SetValue(TextBlock.MaxHeightProperty, 42.0);

        stack.AppendChild(title);
        stack.AppendChild(meta);
        stack.AppendChild(preview);
        dock.AppendChild(stack);
        border.AppendChild(dock);
        template.VisualTree = border;
        return template;
    }

    private void RefreshResults()
    {
        var query = _queryBox.Text?.Trim() ?? string.Empty;
        IEnumerable<DeletedNoteEntry> source = _entries;
        if (!string.IsNullOrWhiteSpace(query))
        {
            source = source.Where(x => Contains(x.Note.TitleText, query) || Contains(x.Note.Text, query));
        }

        var items = source
            .OrderByDescending(x => x.DeletedAt)
            .Select(x => new DeletedNoteView(x))
            .ToList();
        _resultList.ItemsSource = items;
        if (items.Count > 0) _resultList.SelectedIndex = 0;
        _countText.Text = UiText.T($"{items.Count} 件 / Deleteで完全削除 / Enterで復元", $"{items.Count} items / Delete: delete forever / Enter: restore");
        UpdatePreview();
    }

    private static bool Contains(string? source, string query)
    {
        return !string.IsNullOrEmpty(source) && source.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
    }

    private void UpdatePreview()
    {
        if (_resultList.SelectedItem is not DeletedNoteView item)
        {
            _previewImage.Source = null;
            _previewTitle.Text = "";
            _previewMeta.Text = "";
            _previewBody.Text = "";
            return;
        }

        _previewImage.Source = item.DetailImage;
        _previewTitle.Text = item.Title;
        _previewMeta.Text = item.Meta;
        _previewBody.Text = string.IsNullOrWhiteSpace(item.FullText) ? UiText.T("本文なし", "No text") : item.FullText;
    }

    private void RestoreSelected()
    {
        if (_resultList.SelectedItem is not DeletedNoteView item) return;
        if (_restoreNote(item.Id))
        {
            _entries.RemoveAll(x => x.Id == item.Id);
            RefreshResults();
        }
    }

    private void DeleteForeverSelected()
    {
        if (_resultList.SelectedItem is not DeletedNoteView item) return;
        var result = MessageBox.Show(UiText.T("この履歴を完全削除しますか？", "Delete this history item forever?"), "MvSticky", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;
        _deleteForever(item.Id);
        _entries.RemoveAll(x => x.Id == item.Id);
        RefreshResults();
    }

    private sealed class DeletedNoteView
    {
        public Guid Id { get; }
        public string Title { get; }
        public string Meta { get; }
        public string Preview { get; }
        public string FullText { get; }
        public ImageSource? ListThumbnail { get; }
        public ImageSource? DetailImage { get; }

        public DeletedNoteView(DeletedNoteEntry entry)
        {
            Id = entry.Id;
            Title = string.IsNullOrWhiteSpace(entry.Note.TitleText) ? UiText.T("(タイトルなし)", "(No title)") : entry.Note.TitleText.Trim();
            var created = entry.Note.CreatedAt <= DateTime.MinValue.AddYears(1) ? entry.Note.UpdatedAt : entry.Note.CreatedAt;
            Meta = UiText.CreatedDeleted(created, entry.DeletedAt);
            FullText = (entry.Note.Text ?? string.Empty).Trim();
            var preview = FullText.Replace("\r\n", " ").Replace("\n", " ").Trim();
            Preview = string.IsNullOrWhiteSpace(preview) ? UiText.T("本文なし", "No text") : preview.Length > 110 ? preview[..110] + "..." : preview;
            ListThumbnail = LoadImage(entry.CapturePath, 96);
            DetailImage = LoadImage(entry.CapturePath, 720);
        }

        private static ImageSource? LoadImage(string path, int decodeWidth)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(path, UriKind.Absolute);
                image.DecodePixelWidth = decodeWidth;
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }
    }
}
