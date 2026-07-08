using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using MvSticky.Models;

namespace MvSticky.Services;

public sealed class BrowserFavoritesStore
{
    private const int MaxFavorites = 20;
    private readonly string _dataDir;
    private readonly string _path;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public BrowserFavoritesStore()
    {
        _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky");
        _path = Path.Combine(_dataDir, "browser_favorites.json");
        Directory.CreateDirectory(_dataDir);
    }

    public List<BrowserFavorite> Load()
    {
        try
        {
            if (!File.Exists(_path)) return new List<BrowserFavorite>();
            var json = File.ReadAllText(_path);
            return (JsonSerializer.Deserialize<List<BrowserFavorite>>(json, _jsonOptions) ?? new List<BrowserFavorite>())
                .Where(x => !string.IsNullOrWhiteSpace(x.Url))
                .OrderByDescending(x => x.LastUsedAt)
                .Take(MaxFavorites)
                .ToList();
        }
        catch
        {
            return new List<BrowserFavorite>();
        }
    }

    public void Save(IEnumerable<BrowserFavorite> favorites)
    {
        Directory.CreateDirectory(_dataDir);
        var list = favorites
            .Where(x => !string.IsNullOrWhiteSpace(x.Url))
            .OrderByDescending(x => x.LastUsedAt)
            .Take(MaxFavorites)
            .ToList();
        var json = JsonSerializer.Serialize(list, _jsonOptions);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, json);
        File.Copy(tmp, _path, overwrite: true);
        File.Delete(tmp);
    }

    public List<BrowserFavorite> AddOrUpdate(string url, string title)
    {
        var list = Load();
        var existing = list.FirstOrDefault(x => string.Equals(x.Url, url, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            existing = new BrowserFavorite
            {
                Url = url,
                Title = string.IsNullOrWhiteSpace(title) ? url : title.Trim(),
                CreatedAt = DateTime.Now,
                LastUsedAt = DateTime.Now
            };
            list.Insert(0, existing);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(title)) existing.Title = title.Trim();
            existing.LastUsedAt = DateTime.Now;
        }

        Save(list);
        return Load();
    }

    public void Touch(Guid id)
    {
        var list = Load();
        var favorite = list.FirstOrDefault(x => x.Id == id);
        if (favorite is not null)
        {
            favorite.LastUsedAt = DateTime.Now;
            Save(list);
        }
    }

    public void Remove(Guid id)
    {
        var list = Load();
        list.RemoveAll(x => x.Id == id);
        Save(list);
    }
}
