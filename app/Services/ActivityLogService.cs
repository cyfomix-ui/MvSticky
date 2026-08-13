using System;
using System.IO;
using System.Text.Json;

namespace MvSticky.Services;

public sealed class ActivityLogService
{
    private readonly string _path = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MvSticky",
        "Logs",
        "activity.jsonl");

    private readonly object _gate = new();

    public string LogFilePath => _path;

    public void Write(
        string level,
        string category,
        string action,
        Guid? noteId = null,
        string errorCode = "",
        string detail = "")
    {
        var safe = Redact(detail);
        var row = new
        {
            Timestamp = DateTimeOffset.Now,
            Level = level,
            Category = category,
            NoteId = noteId,
            Action = action,
            ErrorCode = errorCode,
            Detail = safe
        };

        lock (_gate)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
            File.AppendAllText(_path, JsonSerializer.Serialize(row) + Environment.NewLine);
        }
    }

    private static string Redact(string value)
    {
        foreach (var key in new[]
                 {
                     "access_token",
                     "refresh_token",
                     "client_secret",
                     "authorization_code",
                     "password"
                 })
        {
            if (value.Contains(key, StringComparison.OrdinalIgnoreCase))
            {
                return "[REDACTED]";
            }
        }

        return value;
    }
}
