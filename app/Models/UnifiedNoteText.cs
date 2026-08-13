using System;

namespace MvSticky.Models;

public static class UnifiedNoteText
{
    public static string Combine(string? title, string? body)
    {
        title ??= string.Empty;
        body ??= string.Empty;
        if (body.Length == 0)
        {
            return title;
        }
        return title + "\n" + body;
    }

    public static (string Title, string Body) Split(string? unified)
    {
        unified ??= string.Empty;
        unified = unified.Replace("\r\n", "\n").Replace('\r', '\n');
        var newline = unified.IndexOf('\n');
        return newline < 0
            ? (unified, string.Empty)
            : (unified[..newline], unified[(newline + 1)..]);
    }
}
