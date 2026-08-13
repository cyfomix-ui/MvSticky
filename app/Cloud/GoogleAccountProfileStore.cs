using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MvSticky.Cloud;

internal sealed class GoogleAccountProfileStore
{
    private readonly string _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky", "CloudAuth", "google-accounts.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public IReadOnlyList<CloudAccountProfile> Load()
    {
        try
        {
            if (!File.Exists(_path)) return Array.Empty<CloudAccountProfile>();
            return JsonSerializer.Deserialize<List<CloudAccountProfile>>(File.ReadAllText(_path), Options)
                ?.Where(x => !string.IsNullOrWhiteSpace(x.AccountId) || !string.IsNullOrWhiteSpace(x.Email))
                .OrderByDescending(x => x.LastUsedAtUtc)
                .ToList() ?? new List<CloudAccountProfile>();
        }
        catch { return Array.Empty<CloudAccountProfile>(); }
    }

    public void Remember(CloudAccountProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.AccountId) && string.IsNullOrWhiteSpace(profile.Email)) return;
        var items = Load().ToList();
        items.RemoveAll(x => (!string.IsNullOrWhiteSpace(profile.AccountId) && x.AccountId == profile.AccountId)
            || (!string.IsNullOrWhiteSpace(profile.Email) && string.Equals(x.Email, profile.Email, StringComparison.OrdinalIgnoreCase)));
        items.Insert(0, profile);
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(items.Take(12), Options));
    }
}
