using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MvSticky.Services;

public sealed class UpdateInfo
{
    public string LatestVersion { get; init; } = string.Empty;
    public string ReleaseName { get; init; } = string.Empty;
    public string ReleaseUrl { get; init; } = string.Empty;
    public string AssetName { get; init; } = string.Empty;
    public string AssetUrl { get; init; } = string.Empty;
    public bool IsNewer { get; init; }
}

public sealed class UpdateService
{
    public const string RepositoryOwner = "cyfomix-ui";
    public const string RepositoryName = "MvSticky";
    public const string RepositoryUrl = "https://github.com/cyfomix-ui/MvSticky";

    private static readonly HttpClient Http = CreateHttpClient();

    public string CurrentVersion => GetCurrentVersion();

    public async Task<UpdateInfo?> CheckLatestAsync(CancellationToken cancellationToken = default)
    {
        var apiUrl = $"https://api.github.com/repos/{RepositoryOwner}/{RepositoryName}/releases/latest";

        using var response = await Http.GetAsync(apiUrl, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = json.RootElement;

        var tagName = root.TryGetProperty("tag_name", out var tag) ? tag.GetString() ?? string.Empty : string.Empty;
        var releaseName = root.TryGetProperty("name", out var name) ? name.GetString() ?? string.Empty : string.Empty;
        var releaseUrl = root.TryGetProperty("html_url", out var htmlUrl) ? htmlUrl.GetString() ?? RepositoryUrl : RepositoryUrl;
        var isDraft = root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True;
        var isPrerelease = root.TryGetProperty("prerelease", out var prerelease) && prerelease.ValueKind == JsonValueKind.True;

        if (isDraft || isPrerelease)
        {
            return null;
        }

        var assetName = string.Empty;
        var assetUrl = string.Empty;

        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var candidateName = asset.TryGetProperty("name", out var an) ? an.GetString() ?? string.Empty : string.Empty;
                var candidateUrl = asset.TryGetProperty("browser_download_url", out var du) ? du.GetString() ?? string.Empty : string.Empty;

                if (string.IsNullOrWhiteSpace(candidateName) || string.IsNullOrWhiteSpace(candidateUrl))
                {
                    continue;
                }

                if (candidateName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                    candidateName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    assetName = candidateName;
                    assetUrl = candidateUrl;
                    break;
                }
            }
        }

        return new UpdateInfo
        {
            LatestVersion = NormalizeVersion(tagName),
            ReleaseName = releaseName,
            ReleaseUrl = releaseUrl,
            AssetName = assetName,
            AssetUrl = assetUrl,
            IsNewer = IsNewerVersion(CurrentVersion, tagName)
        };
    }

    public async Task DownloadAndInstallAsync(UpdateInfo info, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(info.AssetUrl))
        {
            throw new InvalidOperationException(UiText.T("Release assetが見つかりません。GitHub Releaseに .exe または .zip を添付してください。", "Release asset was not found. Attach a .exe or .zip to the GitHub Release."));
        }

        var currentExe = Environment.ProcessPath
                         ?? Process.GetCurrentProcess().MainModule?.FileName
                         ?? throw new InvalidOperationException(UiText.T("現在の実行ファイルを取得できません。", "Could not get the current executable path."));

        var updateDir = Path.Combine(Path.GetTempPath(), "MvStickyUpdate", DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(updateDir);

        var downloadPath = Path.Combine(updateDir, string.IsNullOrWhiteSpace(info.AssetName) ? "MvStickyUpdate.bin" : info.AssetName);

        progress?.Report(UiText.T("ダウンロード中...", "Downloading..."));
        using (var response = await Http.GetAsync(info.AssetUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var output = File.Create(downloadPath);
            await input.CopyToAsync(output, cancellationToken);
        }

        string newExePath;
        if (downloadPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            progress?.Report(UiText.T("ZIPを展開中...", "Extracting ZIP..."));
            var extractDir = Path.Combine(updateDir, "extract");
            ZipFile.ExtractToDirectory(downloadPath, extractDir);

            newExePath = Directory
                .EnumerateFiles(extractDir, "MvSticky.exe", SearchOption.AllDirectories)
                .FirstOrDefault()
                ?? throw new InvalidOperationException(UiText.T("ZIP内に MvSticky.exe が見つかりません。", "MvSticky.exe was not found inside the ZIP."));
        }
        else if (downloadPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            newExePath = downloadPath;
        }
        else
        {
            throw new InvalidOperationException(UiText.T("対応していないRelease assetです。", "Unsupported Release asset."));
        }

        progress?.Report(UiText.T("更新スクリプトを作成中...", "Creating update script..."));
        var scriptPath = Path.Combine(updateDir, "install_update.ps1");
        var script = BuildInstallScript(currentExe, newExePath);
        await File.WriteAllTextAsync(scriptPath, script, cancellationToken);

        progress?.Report(UiText.T("更新を開始します...", "Starting update..."));
        Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        });

        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            System.Windows.Application.Current.Shutdown();
        });
    }

    private static string BuildInstallScript(string currentExe, string newExe)
    {
        var current = currentExe.Replace("'", "''");
        var replacement = newExe.Replace("'", "''");

        return $$"""
$ErrorActionPreference = 'Stop'
$target = '{{current}}'
$replacement = '{{replacement}}'
$backup = $target + '.bak'

Start-Sleep -Seconds 2

for ($i = 0; $i -lt 30; $i++) {
    try {
        if (Test-Path $backup) { Remove-Item $backup -Force -ErrorAction SilentlyContinue }
        if (Test-Path $target) { Move-Item $target $backup -Force }
        Copy-Item $replacement $target -Force
        Start-Process $target
        break
    } catch {
        Start-Sleep -Milliseconds 500
    }
}
""";
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MvSticky-Updater");
        client.Timeout = TimeSpan.FromSeconds(10);
        return client;
    }

    private static string GetCurrentVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            return NormalizeVersion(info);
        }

        return assembly.GetName().Version?.ToString() ?? "0.0.0";
    }

    private static string NormalizeVersion(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "0.0.0";
        value = value.Trim();
        if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase))
        {
            value = value[1..];
        }

        var plus = value.IndexOf('+');
        if (plus >= 0) value = value[..plus];

        var dash = value.IndexOf('-');
        if (dash >= 0) value = value[..dash];

        return string.IsNullOrWhiteSpace(value) ? "0.0.0" : value;
    }

    private static bool IsNewerVersion(string current, string latest)
    {
        if (!Version.TryParse(NormalizeVersion(current), out var currentVersion))
        {
            currentVersion = new Version(0, 0, 0);
        }

        if (!Version.TryParse(NormalizeVersion(latest), out var latestVersion))
        {
            return false;
        }

        return latestVersion > currentVersion;
    }
}
