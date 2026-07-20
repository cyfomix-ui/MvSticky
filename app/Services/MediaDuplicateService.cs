using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MvSticky.Models;

namespace MvSticky.Services;

public static class MediaDuplicateService
{
    public static string GetMediaComparisonName(NoteBlock block)
    {
        var value = !string.IsNullOrWhiteSpace(block.Title) ? block.Title :
            !string.IsNullOrWhiteSpace(block.Source) ? Path.GetFileName(block.Source) : Path.GetFileName(block.OriginalSource);
        return Normalize(value);
    }

    public static bool ContainsDuplicateMedia(StickyNote note, NoteBlock candidate)
    {
        if (candidate.Type == NoteBlockType.Url)
        {
            var url = NormalizeUrl(candidate.Source);
            return note.Blocks.Any(x => x.Type == NoteBlockType.Url && NormalizeUrl(x.Source) == url);
        }
        var name = GetMediaComparisonName(candidate);
        return name.Length > 0 && note.Blocks.Any(x => x.Type != NoteBlockType.Url && string.Equals(GetMediaComparisonName(x), name, StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyList<NoteBlock> FilterDuplicateMedia(StickyNote note, IEnumerable<NoteBlock> candidates, out int duplicateCount)
    {
        var result = new List<NoteBlock>();
        var names = new HashSet<string>(note.Blocks.Where(x => x.Type != NoteBlockType.Url).Select(GetMediaComparisonName), StringComparer.OrdinalIgnoreCase);
        var urls = new HashSet<string>(note.Blocks.Where(x => x.Type == NoteBlockType.Url).Select(x => NormalizeUrl(x.Source)), StringComparer.OrdinalIgnoreCase);
        duplicateCount = 0;
        foreach (var candidate in candidates)
        {
            var added = candidate.Type == NoteBlockType.Url ? urls.Add(NormalizeUrl(candidate.Source)) : names.Add(GetMediaComparisonName(candidate));
            if (added) result.Add(candidate); else duplicateCount++;
        }
        return result;
    }

    private static string Normalize(string? value) => (value ?? string.Empty).Trim().Trim('"').Trim();
    private static string NormalizeUrl(string? value)
    {
        var text = Normalize(value);
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) ? uri.GetComponents(UriComponents.HttpRequestUrl, UriFormat.Unescaped).TrimEnd('/') : text.TrimEnd('/');
    }
}
