using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace MvSticky.Services;

public sealed class TesseractOcrSettings
{
    public string TesseractPath { get; set; } = string.Empty;
    public string Languages { get; set; } = "jpn+eng";
}

public sealed class TesseractOcrStatus
{
    public bool IsAvailable { get; set; }
    public string TesseractPath { get; set; } = string.Empty;
    public string VersionText { get; set; } = string.Empty;
    public IReadOnlyList<string> Languages { get; set; } = Array.Empty<string>();
    public string ErrorMessage { get; set; } = string.Empty;
}

public static class TesseractOcrService
{
    private static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MvSticky");
    private static readonly string SettingsPath = Path.Combine(DataDir, "ocr_settings.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static TesseractOcrSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath, Encoding.UTF8);
                var settings = JsonSerializer.Deserialize<TesseractOcrSettings>(json, JsonOptions) ?? new TesseractOcrSettings();
                if (string.IsNullOrWhiteSpace(settings.Languages)) settings.Languages = "jpn+eng";
                return settings;
            }
        }
        catch
        {
        }

        var detected = FindTesseractExecutable();
        return new TesseractOcrSettings
        {
            TesseractPath = detected ?? string.Empty,
            Languages = "jpn+eng"
        };
    }

    public static void SaveSettings(TesseractOcrSettings settings)
    {
        Directory.CreateDirectory(DataDir);
        if (string.IsNullOrWhiteSpace(settings.Languages)) settings.Languages = "jpn+eng";
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        var tmp = SettingsPath + ".tmp";
        File.WriteAllText(tmp, json, Encoding.UTF8);
        File.Copy(tmp, SettingsPath, overwrite: true);
        File.Delete(tmp);
    }

    public static string? FindTesseractExecutable()
    {
        var settings = LoadSettingsWithoutAutoDetect();
        if (!string.IsNullOrWhiteSpace(settings?.TesseractPath) && File.Exists(settings.TesseractPath))
        {
            return settings.TesseractPath;
        }

        foreach (var candidate in EnumerateExecutableCandidates())
        {
            try
            {
                if (File.Exists(candidate)) return candidate;
            }
            catch
            {
            }
        }

        return null;
    }

    public static async Task<TesseractOcrStatus> GetStatusAsync()
    {
        var settings = LoadSettings();
        var path = !string.IsNullOrWhiteSpace(settings.TesseractPath) && File.Exists(settings.TesseractPath)
            ? settings.TesseractPath
            : FindTesseractExecutable() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new TesseractOcrStatus
            {
                IsAvailable = false,
                TesseractPath = path,
                ErrorMessage = UiText.T("tesseract.exe が見つかりません。", "tesseract.exe was not found.")
            };
        }

        var version = await RunProcessAsync(path, new[] { "--version" }, timeoutMilliseconds: 10000).ConfigureAwait(false);
        var langs = await RunProcessAsync(path, new[] { "--list-langs" }, timeoutMilliseconds: 10000).ConfigureAwait(false);
        var languages = ParseLanguages(langs.StdOut + Environment.NewLine + langs.StdErr);
        var ok = version.ExitCode == 0;
        return new TesseractOcrStatus
        {
            IsAvailable = ok,
            TesseractPath = path,
            VersionText = FirstLine(version.StdOut, version.StdErr),
            Languages = languages,
            ErrorMessage = ok ? string.Empty : version.StdErr.Trim()
        };
    }

    public static async Task<string> RecognizeAsync(string imagePath, string? languages = null)
    {
        var settings = LoadSettings();
        var path = !string.IsNullOrWhiteSpace(settings.TesseractPath) && File.Exists(settings.TesseractPath)
            ? settings.TesseractPath
            : FindTesseractExecutable() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new FileNotFoundException(UiText.T("tesseract.exe が見つかりません。OCR設定でInstall確認またはパス指定をしてください。", "tesseract.exe was not found. Use OCR settings to check installation or specify the path."));
        }

        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            throw new FileNotFoundException(UiText.T("OCR対象の画像ファイルが見つかりません。", "The image file for OCR was not found."), imagePath);
        }

        var lang = string.IsNullOrWhiteSpace(languages) ? settings.Languages : languages;
        if (string.IsNullOrWhiteSpace(lang)) lang = "jpn+eng";

        var args = new List<string> { imagePath, "stdout", "-l", lang };
        var result = await RunProcessAsync(path, args, timeoutMilliseconds: 90000).ConfigureAwait(false);
        if (result.ExitCode != 0 && string.IsNullOrWhiteSpace(result.StdOut))
        {
            var error = string.IsNullOrWhiteSpace(result.StdErr) ? UiText.T("OCRに失敗しました。", "OCR failed.") : result.StdErr.Trim();
            throw new InvalidOperationException(error);
        }

        return (result.StdOut ?? string.Empty).Trim();
    }

    public static string GetSettingsPath() => SettingsPath;

    private static TesseractOcrSettings? LoadSettingsWithoutAutoDetect()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return null;
            var json = File.ReadAllText(SettingsPath, Encoding.UTF8);
            return JsonSerializer.Deserialize<TesseractOcrSettings>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<string> EnumerateExecutableCandidates()
    {
        var names = new[] { "tesseract.exe", "tesseract" };
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(dir)) continue;
            foreach (var name in names)
            {
                yield return Path.Combine(dir.Trim().Trim('"'), name);
            }
        }

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrWhiteSpace(programFiles)) yield return Path.Combine(programFiles, "Tesseract-OCR", "tesseract.exe");
        if (!string.IsNullOrWhiteSpace(programFilesX86)) yield return Path.Combine(programFilesX86, "Tesseract-OCR", "tesseract.exe");
    }

    private static IReadOnlyList<string> ParseLanguages(string text)
    {
        var langs = new List<string>();
        foreach (var line in (text ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) continue;
            if (trimmed.Contains("List of available languages", StringComparison.OrdinalIgnoreCase)) continue;
            if (trimmed.Contains("Error", StringComparison.OrdinalIgnoreCase)) continue;
            if (trimmed.Contains("Warning", StringComparison.OrdinalIgnoreCase)) continue;
            if (trimmed.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-')) langs.Add(trimmed);
        }
        return langs.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string FirstLine(params string[] texts)
    {
        foreach (var text in texts)
        {
            var line = (text ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(line)) return line.Trim();
        }
        return string.Empty;
    }

    private static async Task<ProcessResult> RunProcessAsync(string fileName, IEnumerable<string> arguments, int timeoutMilliseconds)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        process.Start();
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        var exitTask = process.WaitForExitAsync();
        var completed = await Task.WhenAny(exitTask, Task.Delay(timeoutMilliseconds)).ConfigureAwait(false);
        if (!ReferenceEquals(completed, exitTask))
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            throw new TimeoutException(UiText.T("OCR処理がタイムアウトしました。", "OCR timed out."));
        }

        return new ProcessResult(process.ExitCode, await stdoutTask.ConfigureAwait(false), await stderrTask.ConfigureAwait(false));
    }

    private sealed record ProcessResult(int ExitCode, string StdOut, string StdErr);
}
