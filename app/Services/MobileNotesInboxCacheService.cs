using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using MvSticky.Cloud;

namespace MvSticky.Services;

public sealed class MobileNotesInboxCacheEntry
{
    public Guid NoteId { get; init; }
    public DateTime RemoteUpdatedAtUtc { get; init; }
    public CloudNoteDocument Document { get; init; } = new();
    public byte[] PreviewBytes { get; init; } = Array.Empty<byte>();
}

public static class MobileNotesInboxCacheService
{
    private static readonly object Gate = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly string CacheDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MvSticky",
        "MobileNotesInbox");

    private static readonly string CachePath = Path.Combine(CacheDirectory, "inbox-cache.json");

    public static IReadOnlyList<MobileNotesInboxCacheEntry> Load()
    {
        lock (Gate)
        {
            try
            {
                if (!File.Exists(CachePath)) return Array.Empty<MobileNotesInboxCacheEntry>();
                var entries = JsonSerializer.Deserialize<List<MobileNotesInboxCacheEntry>>(File.ReadAllText(CachePath), JsonOptions);
                return entries?
                    .Where(x => x.NoteId != Guid.Empty && x.Document.NoteId != Guid.Empty)
                    .OrderByDescending(x => x.RemoteUpdatedAtUtc)
                    .ToList()
                    ?? new List<MobileNotesInboxCacheEntry>();
            }
            catch
            {
                return Array.Empty<MobileNotesInboxCacheEntry>();
            }
        }
    }

    public static void Save(IEnumerable<MobileNotesInboxCacheEntry> entries)
    {
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(CacheDirectory);
                var normalized = entries
                    .Where(x => x.NoteId != Guid.Empty && x.Document.NoteId != Guid.Empty)
                    .GroupBy(x => x.NoteId)
                    .Select(x => x.OrderByDescending(y => y.RemoteUpdatedAtUtc).First())
                    .OrderByDescending(x => x.RemoteUpdatedAtUtc)
                    .ToList();
                var temp = CachePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(normalized, JsonOptions), new System.Text.UTF8Encoding(false));
                if (File.Exists(CachePath)) File.Replace(temp, CachePath, CachePath + ".bak", true);
                else File.Move(temp, CachePath);
            }
            catch
            {
                // Inbox cache failure must never block Drive access or note placement.
            }
        }
    }

    public static DateTime GetRemoteStamp(CloudManagedNoteInfo info)
    {
        var stamp = info.UpdatedAt;
        if (info.TransferredAtUtc > stamp) stamp = info.TransferredAtUtc;
        return stamp.Kind == DateTimeKind.Utc ? stamp : stamp.ToUniversalTime();
    }
}
