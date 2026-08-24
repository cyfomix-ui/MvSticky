using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed partial class StickyNoteWindow
{
    private static readonly (string Label, string Color)[] BodyFontPalette =
    {
        ("黒", "#FF000000"), ("濃灰", "#FF404040"), ("灰", "#FF808080"), ("白", "#FFFFFFFF"),
        ("赤", "#FFFF0000"), ("橙", "#FFFF6A00"), ("金", "#FFFFC000"), ("黄", "#FFFFFF00"),
        ("黄緑", "#FF70AD47"), ("緑", "#FF00B050"), ("水色", "#FF00B0F0"), ("青緑", "#FF0070C0"),
        ("青", "#FF0000FF"), ("紫", "#FF7030A0"), ("赤紫", "#FFC000C0"), ("桃", "#FFFF69B4")
    };

    private ContextMenu BuildUnifiedEditorFormattingMenu()
    {
        var menu = new ContextMenu();

        var cut = new MenuItem { Header = UiText.T("切り取り", "Cut"), Command = ApplicationCommands.Cut, CommandTarget = _editor };
        var copy = new MenuItem { Header = UiText.T("コピー", "Copy"), Command = ApplicationCommands.Copy, CommandTarget = _editor };
        var paste = new MenuItem { Header = UiText.T("貼り付け", "Paste"), Command = ApplicationCommands.Paste, CommandTarget = _editor };
        menu.Items.Add(cut);
        menu.Items.Add(copy);
        menu.Items.Add(paste);
        menu.Items.Add(new Separator());

        var colorMenu = new MenuItem { Header = UiText.T("文字色", "Text color") };
        foreach (var entry in BodyFontPalette)
        {
            var local = entry;
            var item = new MenuItem { Header = local.Label };
            item.Icon = new Border
            {
                Width = 14,
                Height = 14,
                Background = MakeBrush(local.Color, 255),
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1)
            };
            item.Click += (_, _) => ApplyEditorFontColor(local.Color);
            colorMenu.Items.Add(item);
        }
        colorMenu.Items.Add(new Separator());
        var otherColor = new MenuItem { Header = UiText.T("その他の色...", "Other color...") };
        otherColor.Click += (_, _) =>
        {
            var picked = PickColor(GetBodyFontColor());
            if (picked is not null)
            {
                AddOrPromoteCustomFontColor(picked);
                ApplyEditorFontColor(picked);
            }
        };
        colorMenu.Items.Add(otherColor);
        menu.Items.Add(colorMenu);

        var sizeMenu = new MenuItem { Header = UiText.T("文字サイズ", "Font size") };
        foreach (var size in new double[] { 8, 9, 10, 11, 12, 14, 15, 16, 18, 20, 24, 28, 32, 36, 48, 64 })
        {
            var local = size;
            var item = new MenuItem { Header = local.ToString(CultureInfo.InvariantCulture) };
            item.Click += (_, _) => ApplyEditorFontSize(local);
            sizeMenu.Items.Add(item);
        }
        menu.Items.Add(sizeMenu);

        var familyMenu = new MenuItem { Header = UiText.T("フォント", "Font") };
        foreach (var family in new[] { "Yu Gothic UI", "Meiryo", "BIZ UDPGothic", "MS Gothic", "Segoe UI", "Arial", "Consolas", "Impact" })
        {
            var local = family;
            var item = new MenuItem { Header = local, FontFamily = new FontFamily(local) };
            item.Click += (_, _) => ApplyEditorFontFamily(local);
            familyMenu.Items.Add(item);
        }
        menu.Items.Add(familyMenu);
        menu.Items.Add(new Separator());

        var bold = new MenuItem { Header = UiText.T("太字", "Bold") };
        bold.Click += (_, _) => { _editor.ToggleSelectionWeight(); MarkChanged(); };
        var italic = new MenuItem { Header = UiText.T("イタリック", "Italic") };
        italic.Click += (_, _) => { _editor.ToggleSelectionStyle(); MarkChanged(); };
        var reset = new MenuItem { Header = UiText.T("太字/イタリックを解除", "Reset bold/italic") };
        reset.Click += (_, _) => { _editor.ResetSelectionStyle(); MarkChanged(); };
        menu.Items.Add(bold);
        menu.Items.Add(italic);
        menu.Items.Add(reset);
        menu.Items.Add(new Separator());

        var shapeItem = new MenuItem { Header = UiText.T("図形追加", "Add shape layer") };
        shapeItem.Click += (_, _) => AddShapeLayer();
        menu.Items.Add(shapeItem);
        var imageItem = new MenuItem { Header = UiText.T("イメージ追加", "Add image") };
        imageItem.Click += (_, _) => AddOverlayImage();
        menu.Items.Add(imageItem);
        AddWpfMenuTitle(menu, UiText.T("MvSticky 付箋テキスト", "MvSticky Note Text"));
        TryApplyDarkContextMenuStyle(menu);
        return menu;
    }

    private void ApplyEditorFontColor(string color)
    {
        var hadSelection = _editor.HasSelection;
        try
        {
            _suppressChange = true;
            _editor.ApplySelectionOrBodyForeground(MakeBrush(color, 255));
            if (!hadSelection)
            {
                _note.FontColor = color;
                _viewer.Foreground = MakeBrush(color, 255);
            }
            _note.FormattedTextXamlPackage = _editor.SaveFormatting();
        }
        finally
        {
            _suppressChange = false;
        }
        MarkChanged();
    }

    private void ApplyEditorFontSize(double size)
    {
        var hadSelection = _editor.HasSelection;
        try
        {
            _suppressChange = true;
            _editor.ApplySelectionOrBodyFontSize(size);
            if (!hadSelection)
            {
                _note.FontSize = Math.Clamp(size, 8, 72);
                _viewer.FontSize = _note.FontSize;
            }
            _note.FormattedTextXamlPackage = _editor.SaveFormatting();
        }
        finally
        {
            _suppressChange = false;
        }
        MarkChanged();
    }

    private void ApplyEditorFontFamily(string familyName)
    {
        var hadSelection = _editor.HasSelection;
        try
        {
            var family = new FontFamily(familyName);
            _suppressChange = true;
            _editor.ApplySelectionOrBodyFontFamily(family);
            if (!hadSelection)
            {
                _note.FontFamily = familyName;
                _viewer.FontFamily = family;
            }
            _note.FormattedTextXamlPackage = _editor.SaveFormatting();
        }
        catch
        {
            return;
        }
        finally
        {
            _suppressChange = false;
        }
        MarkChanged();
    }

    private void CycleEditorFontColor(int wheelDelta)
    {
        var current = _editor.GetSelectionOrCaretForeground(GetBodyFontColor());
        var currentIndex = Array.FindIndex(FontColorCycle, x => string.Equals(x, current, StringComparison.OrdinalIgnoreCase));
        var nextIndex = currentIndex < 0
            ? 0
            : (currentIndex + (wheelDelta > 0 ? 1 : FontColorCycle.Length - 1)) % FontColorCycle.Length;
        ApplyEditorFontColor(FontColorCycle[nextIndex]);
    }
}
