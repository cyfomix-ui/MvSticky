using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Wpf;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class DocumentPageGalleryWindow : Window
{
    private readonly string _sourcePath;
    private readonly Grid _root;
    private readonly TextBlock _status;
    private readonly ScrollViewer _scroll;
    private readonly WrapPanel _pages;

    public DocumentPageGalleryWindow(string sourcePath)
    {
        _sourcePath = sourcePath;
        Title = $"MvSticky - {Path.GetFileName(sourcePath)}";
        Width = 1100;
        Height = 760;
        MinWidth = 720;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(28, 30, 34));
        Foreground = Brushes.White;

        _root = new Grid();
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new DockPanel { Margin = new Thickness(12, 10, 12, 8) };
        _status = new TextBlock
        {
            Text = UiText.T("ページを準備しています…", "Preparing pages…"),
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = FontWeights.SemiBold
        };
        header.Children.Add(_status);
        Grid.SetRow(header, 0);
        _root.Children.Add(header);

        _pages = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(10)
        };
        _scroll = new ScrollViewer
        {
            Content = _pages,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Background = new SolidColorBrush(Color.FromRgb(20, 22, 25))
        };
        Grid.SetRow(_scroll, 1);
        _root.Children.Add(_scroll);

        Content = _root;
        UiText.ApplyToWindow(this);
        Loaded += async (_, _) => await LoadDocumentAsync();
    }

    private async Task LoadDocumentAsync()
    {
        var ext = Path.GetExtension(_sourcePath).ToLowerInvariant();
        if (ext is ".md" or ".markdown")
        {
            await LoadMarkdownPagesAsync();
            return;
        }

        if (ext == ".pdf")
        {
            await LoadPdfAsync();
            return;
        }

        _status.Text = UiText.T("この形式はページ表示に対応していません。", "This format is not supported in page view.");
    }

    private async Task LoadMarkdownPagesAsync()
    {
        string text;
        try
        {
            text = await File.ReadAllTextAsync(_sourcePath);
        }
        catch (Exception ex)
        {
            _status.Text = UiText.T("Markdownを読み込めませんでした: ", "Could not read Markdown: ") + ex.Message;
            return;
        }

        var pages = PaginateMarkdown(text, 48, 84);
        for (var i = 0; i < pages.Count; i++)
        {
            _pages.Children.Add(CreatePageImage(pages[i], i + 1));
        }

        _status.Text = UiText.T($"Markdownを {pages.Count} ページの画像として表示", $"Markdown rendered as {pages.Count} page image(s)");
    }

    private async Task LoadPdfAsync()
    {
        _status.Text = UiText.T("PDFを表示しています。WebView2のPDFビューアーを使用します。", "Displaying PDF with the WebView2 PDF viewer.");
        _pages.Visibility = Visibility.Collapsed;

        var browser = new WebView2
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(0)
        };
        _scroll.Content = browser;
        _scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;

        try
        {
            await browser.EnsureCoreWebView2Async(await WebView2EnvironmentService.GetEnvironmentAsync());
            browser.Source = new Uri(_sourcePath);
        }
        catch (Exception ex)
        {
            _status.Text = UiText.T("PDF表示を開始できませんでした: ", "Could not display PDF: ") + ex.Message;
        }
    }

    private static List<string> PaginateMarkdown(string text, int maxLines, int maxColumns)
    {
        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var visualLines = new List<string>();

        foreach (var raw in normalized.Split('\n'))
        {
            var line = raw.Replace("\t", "    ");
            if (line.Length == 0)
            {
                visualLines.Add(string.Empty);
                continue;
            }

            for (var offset = 0; offset < line.Length; offset += maxColumns)
            {
                visualLines.Add(line.Substring(offset, Math.Min(maxColumns, line.Length - offset)));
            }
        }

        if (visualLines.Count == 0)
        {
            visualLines.Add(string.Empty);
        }

        var pages = new List<string>();
        for (var i = 0; i < visualLines.Count; i += maxLines)
        {
            pages.Add(string.Join(Environment.NewLine, visualLines.Skip(i).Take(maxLines)));
        }
        return pages;
    }

    private static Border CreatePageImage(string text, int pageNumber)
    {
        const int width = 700;
        const int height = 990;

        var page = new Grid
        {
            Width = width,
            Height = height,
            Background = Brushes.White
        };
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var body = new TextBlock
        {
            Text = text,
            Foreground = Brushes.Black,
            FontFamily = new FontFamily("Yu Gothic UI"),
            FontSize = 16,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(52, 48, 52, 30)
        };
        Grid.SetRow(body, 0);
        page.Children.Add(body);

        var footer = new TextBlock
        {
            Text = pageNumber.ToString(),
            Foreground = Brushes.DimGray,
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 20)
        };
        Grid.SetRow(footer, 1);
        page.Children.Add(footer);

        page.Measure(new Size(width, height));
        page.Arrange(new Rect(0, 0, width, height));
        page.UpdateLayout();

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(page);
        bitmap.Freeze();

        var image = new Image
        {
            Source = bitmap,
            Width = 350,
            Height = 495,
            Stretch = Stretch.Uniform
        };

        return new Border
        {
            Child = image,
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(90, 94, 102)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(8),
            Padding = new Thickness(4),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 8,
                ShadowDepth = 2,
                Opacity = 0.35
            }
        };
    }
}
