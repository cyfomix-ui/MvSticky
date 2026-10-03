using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace MvSticky.Controls;

/// <summary>Always-editable note surface with plain-text compatibility and optional XamlPackage formatting.</summary>
public sealed class UnifiedNoteRichTextBox : RichTextBox
{
    private string? _cachedFormatting;
    private string? _cachedPlainText;

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        // Invalidate before subscribers run, including formatting-only edits and Undo/Redo.
        _cachedFormatting = null;
        _cachedPlainText = null;
        base.OnTextChanged(e);
    }

    public string Text
    {
        get => GetPlainText();
        set => SetPlainText(value ?? string.Empty);
    }

    public string SelectedText => Selection?.Text ?? string.Empty;

    public int CaretIndex
    {
        get => new TextRange(Document.ContentStart, CaretPosition).Text.Length;
        set => CaretPosition = GetPositionAtOffset(Math.Max(0, value));
    }

    public string GetPlainText()
    {
        if (_cachedPlainText is not null) return _cachedPlainText;
        var text = new TextRange(Document.ContentStart, Document.ContentEnd).Text;
        // FlowDocument contributes one structural line break. Preserve all user-entered breaks.
        return _cachedPlainText = text.EndsWith("\r\n", StringComparison.Ordinal) ? text[..^2] : text;
    }

    public void SetPlainText(string text)
    {
        Document.Blocks.Clear();
        var normalized = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = normalized.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            Document.Blocks.Add(new Paragraph(new Run(lines[i])) { Margin = new Thickness(0) });
        }
        if (lines.Length == 0)
        {
            Document.Blocks.Add(new Paragraph { Margin = new Thickness(0) });
        }
    }

    public string SaveFormatting()
    {
        if (_cachedFormatting is not null) return _cachedFormatting;
        using var stream = new MemoryStream();
        new TextRange(Document.ContentStart, Document.ContentEnd).Save(stream, DataFormats.XamlPackage);
        return _cachedFormatting = Convert.ToBase64String(stream.ToArray());
    }

    public bool TryLoadFormatting(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64)) return false;
        try
        {
            using var stream = new MemoryStream(Convert.FromBase64String(base64));
            new TextRange(Document.ContentStart, Document.ContentEnd).Load(stream, DataFormats.XamlPackage);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool HasSelection => Selection is not null && !Selection.IsEmpty;

    public void ResetUndoHistory()
    {
        var limit = UndoLimit;
        UndoLimit = 0;
        UndoLimit = limit;
    }

    public double ChangeSelectionOrAllFontSize(double delta, double fallbackSize)
    {
        var target = HasSelection
            ? new TextRange(Selection.Start, Selection.End)
            : new TextRange(Document.ContentStart, Document.ContentEnd);

        var currentSize = GetRangeFontSize(target, fallbackSize);
        var nextSize = Math.Clamp(currentSize + delta, 8, 96);
        target.ApplyPropertyValue(TextElement.FontSizeProperty, nextSize);

        if (!HasSelection)
        {
            FontSize = nextSize;
        }

        return nextSize;
    }

    private static double GetRangeFontSize(TextRange range, double fallback)
    {
        try
        {
            var value = range.GetPropertyValue(TextElement.FontSizeProperty);
            if (value is double size && !double.IsNaN(size) && size is >= 8 and <= 96)
            {
                return size;
            }
        }
        catch
        {
            // During IME composition or a document update, use the model/editor fallback.
        }

        return fallback is >= 8 and <= 96 ? fallback : 15;
    }


    public void ApplySelectionOrAllFontFamily(FontFamily family)
    {
        var target = HasSelection
            ? new TextRange(Selection.Start, Selection.End)
            : new TextRange(Document.ContentStart, Document.ContentEnd);
        target.ApplyPropertyValue(TextElement.FontFamilyProperty, family);
        if (!HasSelection) FontFamily = family;
    }

    public void ApplySelectionOrBodyFontFamily(FontFamily family)
    {
        var target = HasSelection ? new TextRange(Selection.Start, Selection.End) : GetBodyRange();
        target?.ApplyPropertyValue(TextElement.FontFamilyProperty, family);
        if (!HasSelection) FontFamily = family;
    }

    public void ApplySelectionOrAllForeground(Brush foreground)
    {
        var target = HasSelection
            ? new TextRange(Selection.Start, Selection.End)
            : new TextRange(Document.ContentStart, Document.ContentEnd);
        target.ApplyPropertyValue(TextElement.ForegroundProperty, foreground);
        if (!HasSelection) Foreground = foreground;
    }

    public void ApplySelectionOrBodyForeground(Brush foreground)
    {
        var target = HasSelection ? new TextRange(Selection.Start, Selection.End) : GetBodyRange();
        target?.ApplyPropertyValue(TextElement.ForegroundProperty, foreground);
        if (!HasSelection) Foreground = foreground;
    }

    public void ApplySelectionOrAllFontSize(double size)
    {
        var next = Math.Clamp(size, 8, 96);
        var target = HasSelection
            ? new TextRange(Selection.Start, Selection.End)
            : new TextRange(Document.ContentStart, Document.ContentEnd);
        target.ApplyPropertyValue(TextElement.FontSizeProperty, next);
        if (!HasSelection) FontSize = next;
    }

    public void ApplySelectionOrBodyFontSize(double size)
    {
        var next = Math.Clamp(size, 8, 96);
        var target = HasSelection ? new TextRange(Selection.Start, Selection.End) : GetBodyRange();
        target?.ApplyPropertyValue(TextElement.FontSizeProperty, next);
        if (!HasSelection) FontSize = next;
    }

    public string GetSelectionOrCaretForeground(string fallback)
    {
        try
        {
            var range = HasSelection ? new TextRange(Selection.Start, Selection.End) : new TextRange(CaretPosition, CaretPosition);
            var value = range.GetPropertyValue(TextElement.ForegroundProperty);
            if (value is SolidColorBrush brush) return brush.Color.ToString();
        }
        catch { }
        return fallback;
    }

    public double GetSelectionOrBodyFontSize(double fallback)
    {
        try
        {
            var range = HasSelection ? new TextRange(Selection.Start, Selection.End) : GetBodyRange();
            if (range is not null)
            {
                var value = range.GetPropertyValue(TextElement.FontSizeProperty);
                if (value is double size && !double.IsNaN(size) && size is >= 8 and <= 96) return size;
            }
        }
        catch { }
        return fallback is >= 8 and <= 96 ? fallback : 15;
    }

    public void ToggleSelectionWeight() => ToggleProperty(TextElement.FontWeightProperty, FontWeights.Bold, FontWeights.Normal);
    public void ToggleSelectionStyle() => ToggleProperty(TextElement.FontStyleProperty, FontStyles.Italic, FontStyles.Normal);

    public void ResetSelectionStyle()
    {
        if (!HasSelection) return;
        Selection.ApplyPropertyValue(TextElement.FontWeightProperty, FontWeights.Normal);
        Selection.ApplyPropertyValue(TextElement.FontStyleProperty, FontStyles.Normal);
    }

    public void ApplyTitleDefaults(double size, Brush foreground)
    {
        if (Document.Blocks.FirstBlock is not Paragraph paragraph) return;
        paragraph.FontSize = size;
        paragraph.FontWeight = FontWeights.SemiBold;
        paragraph.Foreground = foreground;
    }

    private void ToggleProperty(DependencyProperty property, object enabled, object disabled)
    {
        if (!HasSelection) return;
        var current = Selection.GetPropertyValue(property);
        Selection.ApplyPropertyValue(property, Equals(current, enabled) ? disabled : enabled);
    }

    private TextRange? GetBodyRange()
    {
        var first = Document.Blocks.FirstBlock;
        var body = first?.NextBlock;
        if (body is null) return null;
        return new TextRange(body.ContentStart, Document.ContentEnd);
    }

    private TextPointer GetPositionAtOffset(int offset)
    {
        var navigator = Document.ContentStart;
        var remaining = offset;
        while (navigator is not null)
        {
            var context = navigator.GetPointerContext(LogicalDirection.Forward);
            if (context == TextPointerContext.Text)
            {
                var run = navigator.GetTextInRun(LogicalDirection.Forward);
                if (remaining <= run.Length) return navigator.GetPositionAtOffset(remaining) ?? navigator;
                remaining -= run.Length;
            }
            else if (context == TextPointerContext.ElementEnd && navigator.Parent is Paragraph)
            {
                if (remaining == 0) return navigator;
                remaining--;
            }
            navigator = navigator.GetNextContextPosition(LogicalDirection.Forward);
        }
        return Document.ContentEnd;
    }
}
