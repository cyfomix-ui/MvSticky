using System.Text.Json;
using MvSticky.Services;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class ExternalBackupServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "MvSticky.ExternalBackup.Tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void BackupCopiesThePersistedLocalSnapshotAndCreatesHistory()
    {
        var dataDirectory = Path.Combine(_root, "data");
        var backupDirectory = Path.Combine(_root, "backup");
        Directory.CreateDirectory(dataDirectory);
        File.WriteAllText(Path.Combine(dataDirectory, "notes.json"), "[{\"Text\":\"saved snapshot\"}]");
        File.WriteAllText(Path.Combine(dataDirectory, "settings.json"), "{\"BackupEnabled\":true}");

        new ExternalBackupService().Backup(backupDirectory, 20, dataDirectory, createHistory: true);

        var latest = Path.Combine(backupDirectory, "latest", "notes.json");
        Assert.Equal("saved snapshot", JsonDocument.Parse(File.ReadAllText(latest)).RootElement[0].GetProperty("Text").GetString());
        Assert.True(File.Exists(Path.Combine(backupDirectory, "latest", "settings.json")));
        Assert.Single(Directory.GetFiles(Path.Combine(backupDirectory, "history"), "notes_*.json"));
    }

    [Fact]
    public void BackupRejectsMissingLocalNotesWithoutTouchingTheDestination()
    {
        var dataDirectory = Path.Combine(_root, "empty-data");
        var backupDirectory = Path.Combine(_root, "backup");
        Directory.CreateDirectory(dataDirectory);

        Assert.Throws<FileNotFoundException>(() =>
            new ExternalBackupService().Backup(backupDirectory, 20, dataDirectory, createHistory: true));
        Assert.False(Directory.Exists(backupDirectory));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
