using System;
using System.Globalization;
using MvSticky.Models;
using WpfBrush = System.Windows.Media.Brush;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfComboBox = System.Windows.Controls.ComboBox;
using WpfGrid = System.Windows.Controls.Grid;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfLabel = System.Windows.Controls.Label;
using WpfMessageBox = System.Windows.MessageBox;
using WpfResizeMode = System.Windows.ResizeMode;
using WpfSolidColorBrush = System.Windows.Media.SolidColorBrush;
using WpfStackPanel = System.Windows.Controls.StackPanel;
using WpfTextBox = System.Windows.Controls.TextBox;
using WpfTextBlock = System.Windows.Controls.TextBlock;
using WpfThickness = System.Windows.Thickness;
using WpfVerticalAlignment = System.Windows.VerticalAlignment;
using WpfWindow = System.Windows.Window;
using WpfWindowStartupLocation = System.Windows.WindowStartupLocation;
using WpfWindowStyle = System.Windows.WindowStyle;
using WpfColumnDefinition = System.Windows.Controls.ColumnDefinition;
using WpfRowDefinition = System.Windows.Controls.RowDefinition;
using WpfGridLength = System.Windows.GridLength;
using WpfGridUnitType = System.Windows.GridUnitType;
using WpfOrientation = System.Windows.Controls.Orientation;
using WinFormsColorDialog = System.Windows.Forms.ColorDialog;
using WinFormsDialogResult = System.Windows.Forms.DialogResult;
using DrawingColor = System.Drawing.Color;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class SettingsWindow : WpfWindow
{
    private readonly AppSettings _settings;
    private readonly WpfTextBox _widthBox;
    private readonly WpfTextBox _heightBox;
    private readonly WpfComboBox _fontFamilyBox;
    private readonly WpfTextBox _fontSizeBox;
    private readonly WpfTextBox _fontColorBox;

    private static readonly WpfBrush WindowBackground = new WpfSolidColorBrush(WpfColor.FromRgb(24, 24, 28));
    private static readonly WpfBrush MainForeground = new WpfSolidColorBrush(WpfColor.FromRgb(238, 238, 242));
    private static readonly WpfBrush SubForeground = new WpfSolidColorBrush(WpfColor.FromRgb(180, 184, 198));
    private static readonly WpfBrush InputBackground = new WpfSolidColorBrush(WpfColor.FromRgb(18, 19, 24));
    private static readonly WpfBrush PanelBorder = new WpfSolidColorBrush(WpfColor.FromRgb(86, 88, 104));
    private static readonly WpfBrush ButtonBackground = new WpfSolidColorBrush(WpfColor.FromRgb(38, 40, 48));
    private static readonly WpfBrush InputComboForeground = new WpfSolidColorBrush(WpfColor.FromRgb(20, 20, 24));

    public SettingsWindow(AppSettings settings)
    {
        _settings = settings;

        Title = "MvSticky 設定";
        Width = 430;
        Height = 330;
        WindowStartupLocation = WpfWindowStartupLocation.CenterScreen;
        WindowStyle = WpfWindowStyle.SingleBorderWindow;
        ResizeMode = WpfResizeMode.NoResize;
        Background = WindowBackground;
        Foreground = MainForeground;

        var root = new WpfStackPanel
        {
            Margin = new WpfThickness(16),
            Background = WindowBackground
        };

        _widthBox = CreateTextBox(_settings.DefaultNoteWidth.ToString(CultureInfo.InvariantCulture));
        _heightBox = CreateTextBox(_settings.DefaultNoteHeight.ToString(CultureInfo.InvariantCulture));
        _fontFamilyBox = CreateFontComboBox(_settings.DefaultFontFamily);
        _fontSizeBox = CreateTextBox(_settings.DefaultFontSize.ToString(CultureInfo.InvariantCulture));
        _fontColorBox = CreateTextBox(_settings.DefaultFontColor);

        root.Children.Add(CreateRow("既定の付箋幅", _widthBox));
        root.Children.Add(CreateRow("既定の付箋高さ", _heightBox));
        root.Children.Add(CreateRow("既定フォント", _fontFamilyBox));
        root.Children.Add(CreateRow("既定フォントサイズ", _fontSizeBox));
        root.Children.Add(CreateRow("既定フォント色", CreateColorPickerEditor(_fontColorBox)));

        var hint = new WpfTextBlock
        {
            Text = "フォント色は #FF262219 のようなARGB形式で指定します。",
            Margin = new WpfThickness(0, 8, 0, 14),
            Foreground = SubForeground,
            Opacity = 0.95
        };
        root.Children.Add(hint);

        var buttons = new WpfStackPanel
        {
            Orientation = WpfOrientation.Horizontal,
            HorizontalAlignment = WpfHorizontalAlignment.Right
        };

        var save = CreateButton("保存", 86);
        save.Margin = new WpfThickness(0, 0, 8, 0);
        save.Click += (_, _) => SaveAndClose();

        var cancel = CreateButton("キャンセル", 96);
        cancel.Click += (_, _) => Close();

        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        root.Children.Add(buttons);

        Content = root;
        UiText.ApplyToWindow(this);
    }

    private static WpfButton CreateButton(string text, double width)
    {
        return new WpfButton
        {
            Content = UiText.Translate(text),
            Width = width,
            Height = 30,
            Background = ButtonBackground,
            Foreground = MainForeground,
            BorderBrush = PanelBorder
        };
    }

    private static WpfTextBox CreateTextBox(string text)
    {
        return new WpfTextBox
        {
            Text = text,
            VerticalContentAlignment = WpfVerticalAlignment.Center,
            Height = 28,
            Background = InputBackground,
            Foreground = MainForeground,
            BorderBrush = PanelBorder,
            CaretBrush = MainForeground
        };
    }

    private WpfStackPanel CreateColorPickerEditor(WpfTextBox textBox)
    {
        var panel = new WpfStackPanel
        {
            Orientation = WpfOrientation.Horizontal
        };

        textBox.Width = 170;
        panel.Children.Add(textBox);

        var button = CreateButton("選択...", 72);
        button.Height = 28;
        button.Margin = new WpfThickness(8, 0, 0, 0);
        button.Click += (_, _) =>
        {
            var picked = PickColor(textBox.Text);
            if (picked is not null)
            {
                textBox.Text = picked;
            }
        };
        panel.Children.Add(button);

        return panel;
    }

    private static string? PickColor(string initialColor)
    {
        try
        {
            using var dialog = new WinFormsColorDialog
            {
                FullOpen = true,
                AnyColor = true,
                Color = ToDrawingColor(initialColor)
            };

            if (dialog.ShowDialog() == WinFormsDialogResult.OK)
            {
                var c = dialog.Color;
                return $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
            }
        }
        catch
        {
        }

        return null;
    }

    private static DrawingColor ToDrawingColor(string color)
    {
        try
        {
            var converted = System.Windows.Media.ColorConverter.ConvertFromString(color);
            if (converted is System.Windows.Media.Color c)
            {
                return DrawingColor.FromArgb(c.A, c.R, c.G, c.B);
            }
        }
        catch
        {
        }

        return DrawingColor.FromArgb(255, 38, 34, 25);
    }

    private static WpfComboBox CreateFontComboBox(string selected)
    {
        var combo = new WpfComboBox
        {
            IsEditable = true,
            Height = 28,
            Background = InputBackground,
            Foreground = InputComboForeground,
            BorderBrush = PanelBorder
        };

        foreach (var font in new[] { "Yu Gothic UI", "Meiryo", "Segoe UI", "Consolas", "Impact", "MS Gothic", "BIZ UDPGothic" })
        {
            combo.Items.Add(font);
        }

        combo.Text = selected;
        return combo;
    }

    private static WpfGrid CreateRow(string label, System.Windows.UIElement editor)
    {
        var grid = new WpfGrid
        {
            Margin = new WpfThickness(0, 0, 0, 8)
        };
        grid.ColumnDefinitions.Add(new WpfColumnDefinition { Width = new WpfGridLength(145) });
        grid.ColumnDefinitions.Add(new WpfColumnDefinition { Width = new WpfGridLength(1, WpfGridUnitType.Star) });

        var lab = new WpfLabel
        {
            Content = UiText.Translate(label),
            Padding = new WpfThickness(0),
            Foreground = MainForeground,
            VerticalContentAlignment = WpfVerticalAlignment.Center
        };
        WpfGrid.SetColumn(lab, 0);
        grid.Children.Add(lab);

        WpfGrid.SetColumn(editor, 1);
        grid.Children.Add(editor);
        return grid;
    }

    private void SaveAndClose()
    {
        if (!TryReadDouble(_widthBox.Text, 180, 1200, out var width))
        {
            WpfMessageBox.Show(UiText.T("付箋幅は 180〜1200 の数値で指定してください。", "Enter a note width from 180 to 1200."), "MvSticky");
            return;
        }

        if (!TryReadDouble(_heightBox.Text, 120, 900, out var height))
        {
            WpfMessageBox.Show(UiText.T("付箋高さは 120〜900 の数値で指定してください。", "Enter a note height from 120 to 900."), "MvSticky");
            return;
        }

        if (!TryReadDouble(_fontSizeBox.Text, 8, 72, out var fontSize))
        {
            WpfMessageBox.Show(UiText.T("フォントサイズは 8〜72 の数値で指定してください。", "Enter a font size from 8 to 72."), "MvSticky");
            return;
        }

        var fontColor = string.IsNullOrWhiteSpace(_fontColorBox.Text) ? "#FF262219" : _fontColorBox.Text.Trim();
        try
        {
            _ = System.Windows.Media.ColorConverter.ConvertFromString(fontColor);
        }
        catch
        {
            WpfMessageBox.Show(UiText.T("フォント色は #FF262219 のような形式で指定してください。", "Enter the font color in a format such as #FF262219."), "MvSticky");
            return;
        }

        _settings.DefaultNoteWidth = width;
        _settings.DefaultNoteHeight = height;
        _settings.DefaultFontFamily = string.IsNullOrWhiteSpace(_fontFamilyBox.Text) ? "Yu Gothic UI" : _fontFamilyBox.Text.Trim();
        _settings.DefaultFontSize = fontSize;
        _settings.DefaultFontColor = fontColor;

        DialogResult = true;
        Close();
    }

    private static bool TryReadDouble(string text, double min, double max, out double value)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            !double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
        {
            return false;
        }

        return value >= min && value <= max;
    }
}
