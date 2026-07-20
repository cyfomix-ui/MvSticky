using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MvSticky.Models;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class BrowserRefreshSettingsWindow : Window
{
    private readonly NoteBlock _block;
    private readonly CheckBox _enabledBox;
    private readonly TextBox _minutesBox;

    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(24, 24, 28));
    private static readonly Brush MainForeground = new SolidColorBrush(Color.FromRgb(238, 238, 242));
    private static readonly Brush SubForeground = new SolidColorBrush(Color.FromRgb(180, 184, 198));
    private static readonly Brush InputBackground = new SolidColorBrush(Color.FromRgb(18, 19, 24));
    private static readonly Brush PanelBorder = new SolidColorBrush(Color.FromRgb(86, 88, 104));

    public BrowserRefreshSettingsWindow(NoteBlock block)
    {
        _block = block;

        Title = "ブラウザ内定期更新";
        Width = 360;
        Height = 190;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = WindowBackground;
        Foreground = MainForeground;

        var root = new StackPanel
        {
            Margin = new Thickness(16),
            Background = WindowBackground
        };

        _enabledBox = new CheckBox
        {
            Content = "定期更新を有効にする",
            Foreground = MainForeground,
            IsChecked = _block.BrowserRefreshMinutes > 0,
            Margin = new Thickness(0, 0, 0, 12)
        };
        root.Children.Add(_enabledBox);

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 12)
        };

        row.Children.Add(new TextBlock
        {
            Text = "更新間隔",
            Foreground = MainForeground,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 80
        });

        _minutesBox = new TextBox
        {
            Text = Math.Max(1, _block.BrowserRefreshMinutes <= 0 ? 10 : _block.BrowserRefreshMinutes).ToString(CultureInfo.InvariantCulture),
            Width = 80,
            Background = InputBackground,
            Foreground = MainForeground,
            BorderBrush = PanelBorder,
            CaretBrush = MainForeground
        };
        _minutesBox.PreviewMouseWheel += (_, e) =>
        {
            if (!int.TryParse(_minutesBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes))
            {
                minutes = 10;
            }

            minutes = Math.Clamp(minutes + (e.Delta > 0 ? 1 : -1), 1, 1440);
            _minutesBox.Text = minutes.ToString(CultureInfo.InvariantCulture);
            _minutesBox.CaretIndex = _minutesBox.Text.Length;
            e.Handled = true;
        };
        row.Children.Add(_minutesBox);

        row.Children.Add(new TextBlock
        {
            Text = " 分ごと",
            Foreground = SubForeground,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        });
        root.Children.Add(row);

        var hint = new TextBlock
        {
            Text = UiText.T("ニュース/ダッシュボード/YouTubeページなどのサムネイル更新に使います。", "Use this to refresh thumbnails for news, dashboards, YouTube pages, and similar pages."),
            TextWrapping = TextWrapping.Wrap,
            Foreground = SubForeground,
            Margin = new Thickness(0, 0, 0, 14)
        };
        root.Children.Add(hint);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var ok = CreateButton("OK", 80);
        ok.Margin = new Thickness(0, 0, 8, 0);
        ok.Click += (_, _) =>
        {
            Save();
            DialogResult = true;
            Close();
        };

        var cancel = CreateButton("キャンセル", 90);
        cancel.Click += (_, _) => Close();

        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        root.Children.Add(buttons);

        Content = root;
        UiText.ApplyToWindow(this);
    }

    private static Button CreateButton(string text, double width)
    {
        return new Button
        {
            Content = UiText.Translate(text),
            Width = width,
            Height = 30,
            Background = new SolidColorBrush(Color.FromRgb(38, 40, 48)),
            Foreground = MainForeground,
            BorderBrush = PanelBorder
        };
    }

    private void Save()
    {
        if (_enabledBox.IsChecked != true)
        {
            _block.BrowserRefreshMinutes = 0;
            return;
        }

        if (!int.TryParse(_minutesBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes))
        {
            minutes = 10;
        }

        _block.BrowserRefreshMinutes = Math.Clamp(minutes, 1, 1440);
    }
}
