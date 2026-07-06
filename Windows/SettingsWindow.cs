using System;
using System.Globalization;
using MvSticky.Models;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;
using WpfComboBox = System.Windows.Controls.ComboBox;
using WpfGrid = System.Windows.Controls.Grid;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfLabel = System.Windows.Controls.Label;
using WpfMessageBox = System.Windows.MessageBox;
using WpfResizeMode = System.Windows.ResizeMode;
using WpfStackPanel = System.Windows.Controls.StackPanel;
using WpfTextBox = System.Windows.Controls.TextBox;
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

namespace MvSticky.Windows;

public sealed class SettingsWindow : WpfWindow
{
    private readonly AppSettings _settings;
    private readonly WpfTextBox _widthBox;
    private readonly WpfTextBox _heightBox;
    private readonly WpfComboBox _fontFamilyBox;
    private readonly WpfTextBox _fontSizeBox;
    private readonly WpfTextBox _fontColorBox;

    public SettingsWindow(AppSettings settings)
    {
        _settings = settings;

        Title = "MvSticky 設定";
        Width = 430;
        Height = 330;
        WindowStartupLocation = WpfWindowStartupLocation.CenterScreen;
        WindowStyle = WpfWindowStyle.SingleBorderWindow;
        ResizeMode = WpfResizeMode.NoResize;
        Background = WpfBrushes.White;

        var root = new WpfStackPanel
        {
            Margin = new WpfThickness(16)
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

        var hint = new System.Windows.Controls.TextBlock
        {
            Text = "フォント色は #FF262219 のようなARGB形式で指定します。",
            Margin = new WpfThickness(0, 8, 0, 14),
            Opacity = 0.7
        };
        root.Children.Add(hint);

        var buttons = new WpfStackPanel
        {
            Orientation = WpfOrientation.Horizontal,
            HorizontalAlignment = WpfHorizontalAlignment.Right
        };

        var save = new WpfButton
        {
            Content = "保存",
            Width = 86,
            Height = 30,
            Margin = new WpfThickness(0, 0, 8, 0)
        };
        save.Click += (_, _) => SaveAndClose();

        var cancel = new WpfButton
        {
            Content = "キャンセル",
            Width = 96,
            Height = 30
        };
        cancel.Click += (_, _) => Close();

        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        root.Children.Add(buttons);

        Content = root;
    }

    private static WpfTextBox CreateTextBox(string text)
    {
        return new WpfTextBox
        {
            Text = text,
            VerticalContentAlignment = WpfVerticalAlignment.Center,
            Height = 28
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

        var button = new WpfButton
        {
            Content = "選択...",
            Width = 72,
            Height = 28,
            Margin = new WpfThickness(8, 0, 0, 0)
        };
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
            // ColorDialogを開けない場合は変更しない。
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
            Height = 28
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
            Content = label,
            Padding = new WpfThickness(0),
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
            WpfMessageBox.Show("付箋幅は 180〜1200 の数値で指定してください。", "MvSticky");
            return;
        }

        if (!TryReadDouble(_heightBox.Text, 120, 900, out var height))
        {
            WpfMessageBox.Show("付箋高さは 120〜900 の数値で指定してください。", "MvSticky");
            return;
        }

        if (!TryReadDouble(_fontSizeBox.Text, 8, 72, out var fontSize))
        {
            WpfMessageBox.Show("フォントサイズは 8〜72 の数値で指定してください。", "MvSticky");
            return;
        }

        var fontColor = string.IsNullOrWhiteSpace(_fontColorBox.Text) ? "#FF262219" : _fontColorBox.Text.Trim();
        try
        {
            _ = System.Windows.Media.ColorConverter.ConvertFromString(fontColor);
        }
        catch
        {
            WpfMessageBox.Show("フォント色は #FF262219 のような形式で指定してください。", "MvSticky");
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
