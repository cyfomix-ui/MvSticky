using System.Collections.ObjectModel;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Documents;
using MvSticky.Controls;
using MvSticky.Models;
using MvSticky.Services;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class PersistencePerformanceTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;
    public PersistencePerformanceTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    [Fact]
    public void RepeatedUnchangedFormattingBenchmark() => RunSta(() =>
    {
        var editor = new UnifiedNoteRichTextBox { Text = string.Join("\n", Enumerable.Repeat(new string('x', 100), 200)) };
        editor.ApplyTemplate();
        var package = editor.SaveFormatting();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 30; i++)
        {
            using var stream = new MemoryStream();
            new TextRange(editor.Document.ContentStart, editor.Document.ContentEnd).Save(stream, DataFormats.XamlPackage);
            _ = Convert.ToBase64String(stream.ToArray());
        }
        var uncachedMs = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        for (var i = 0; i < 30; i++) Assert.Same(package, editor.SaveFormatting());
        _output.WriteLine($"200 lines, 30 unchanged flushes: uncached={uncachedMs:F3} ms, cached={watch.Elapsed.TotalMilliseconds:F3} ms");
    });

    [Fact]
    public void FormattingCacheTracksTextFormattingUndoAndDocumentReplacement() => RunSta(() =>
    {
        var editor = new UnifiedNoteRichTextBox { Text = "Title\nBody" };
        editor.ApplyTemplate();
        var first = editor.SaveFormatting();
        Assert.Same(first, editor.SaveFormatting());
        Assert.Equal("Title\r\nBody", editor.Text);
        editor.SelectAll();
        editor.BeginChange();
        editor.Selection.ApplyPropertyValue(TextElement.FontWeightProperty, FontWeights.Bold);
        editor.EndChange();
        var bold = editor.SaveFormatting();
        Assert.NotSame(first, bold);
        var restored = new UnifiedNoteRichTextBox();
        Assert.True(restored.TryLoadFormatting(bold));
        restored.SelectAll();
        Assert.Equal(FontWeights.Bold, restored.Selection.GetPropertyValue(TextElement.FontWeightProperty));
        Assert.True(editor.CanUndo);
        editor.Undo();
        Assert.NotSame(bold, editor.SaveFormatting());
        editor.Text = "Changed\nBody\n";
        Assert.Equal("Changed\r\nBody\r\n", editor.Text);
        Assert.NotSame(first, editor.SaveFormatting());
        editor.Document = new FlowDocument(new Paragraph(new Run("Replacement")));
        Assert.Equal("Replacement", editor.Text);
        Assert.True(restored.TryLoadFormatting(editor.SaveFormatting()));
        Assert.Equal("Replacement", restored.Text);
    });

    [Fact]
    public async Task SnapshotIsIndependentAndPreservesCloudMediaAndRecovery()
    {
        var directory = Path.Combine(Path.GetTempPath(), "MvSticky-save-test-" + Guid.NewGuid());
        try
        {
            var store = new NoteStore(directory);
            var note = new StickyNote
            {
                Text = "Original", FormattedTextXamlPackage = "formatting", CloudRevision = 42,
                CloudSyncEnabled = true, CloudAccountKey = "test-account", SourceDeviceName = "PWA",
                Blocks = new ObservableCollection<NoteBlock> { new() { Type = NoteBlockType.Image, Source = "image.png", LinkUrl = "https://example.com" } },
                OverlayItems = new ObservableCollection<NoteOverlayItem> { new() { Text = "annotation" } }
            };
            var snapshot = store.CreateSnapshot(new[] { note });
            note.Text = "Later";
            note.Blocks.Clear();
            await Task.Run(() => store.SaveSnapshot(snapshot));
            var loaded = Assert.Single(store.Load().Notes);
            Assert.Equal("Original", loaded.Text);
            Assert.Equal(42, loaded.CloudRevision);
            Assert.Equal("PWA", loaded.SourceDeviceName);
            Assert.Equal("test-account", loaded.CloudAccountKey);
            Assert.True(loaded.CloudSyncEnabled);
            Assert.Equal("formatting", loaded.FormattedTextXamlPackage);
            Assert.Equal("https://example.com", Assert.Single(loaded.Blocks).LinkUrl);
            Assert.Equal("annotation", Assert.Single(loaded.OverlayItems).Text);
            store.Save(new[] { note });
            Assert.Equal("Later", Assert.Single(store.Load().Notes).Text);
            var backup = JsonSerializer.Deserialize<List<StickyNote>>(File.ReadAllText(store.NotesPath + ".bak"));
            Assert.Equal("Original", Assert.Single(backup!).Text);
            Assert.Throws<InvalidDataException>(() => store.SaveSnapshot("invalid JSON"));
            Assert.Equal("Later", Assert.Single(store.Load().Notes).Text);
            File.WriteAllText(store.NotesPath, "broken");
            Assert.False(store.Load().IsSuccess);
            Assert.Throws<InvalidOperationException>(() => store.SaveSnapshot(snapshot));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { failure = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
