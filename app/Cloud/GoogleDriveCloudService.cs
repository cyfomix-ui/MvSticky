using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace MvSticky.Cloud;

internal sealed class DriveUploadedFileMetadata
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public DateTime? ModifiedTimeUtc { get; init; }
    public string Md5Checksum { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
}

public sealed class GoogleDriveCloudService : ICloudTransferService, ICloudAccountSessionService
{
    private static readonly HttpClient SharedHttpClient = new() { Timeout = TimeSpan.FromMinutes(10) };
    private readonly HttpClient _http;
    private readonly GoogleOAuthService _oauth;
    private readonly Func<TimeSpan, CancellationToken, Task> _delayAsync;
    private static readonly DateTime NativeConnectedAtUtc = DateTime.UtcNow;
    private static readonly string NativeSessionId = Guid.NewGuid().ToString("N");
    private RootResolution? _lastRootResolution;

    public GoogleDriveCloudService()
        : this(SharedHttpClient, new GoogleOAuthService(), static (delay, token) => Task.Delay(delay, token)) { }

    internal GoogleDriveCloudService(
        HttpClient httpClient,
        GoogleOAuthService oauthService,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null)
    {
        _http = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _oauth = oauthService ?? throw new ArgumentNullException(nameof(oauthService));
        _delayAsync = delayAsync ?? ((delay, token) => Task.Delay(delay, token));
    }

    public string ProviderName => "Google Drive";
    public bool IsAuthenticated => GoogleOAuthConfiguration.IsOfficialCloudBuild && _oauth.IsAuthenticated;

    public async Task<CloudAccountInfo?> GetAccountAsync(CancellationToken cancellationToken)
    {
        if (!IsAuthenticated) return null;
        var token = await _oauth.GetValidTokenAsync(false, cancellationToken).ConfigureAwait(false);
        return new CloudAccountInfo { DisplayName = token.AccountEmail };
    }

    public async Task AuthenticateAsync(CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        await _oauth.AuthenticateAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task LogoutAsync(CancellationToken cancellationToken) => _oauth.LogoutAsync(cancellationToken);

    public async Task<CloudAccountProfile?> GetActiveAccountProfileAsync(CancellationToken cancellationToken)
    {
        if (!IsAuthenticated) return null;
        return await _oauth.GetAccountProfileAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<CloudAccountProfile?> SelectAccountAsync(CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.AuthenticateAsync(cancellationToken, true).ConfigureAwait(false);
        return new CloudAccountProfile
        {
            AccountId = token.AccountId,
            Email = token.AccountEmail,
            DisplayName = token.AccountName,
            PictureUrl = token.AccountPictureUrl,
            LastUsedAtUtc = DateTime.UtcNow
        };
    }

    public IReadOnlyList<CloudAccountProfile> GetKnownAccountProfiles() => new GoogleAccountProfileStore().Load();


    public async Task<IReadOnlyList<CloudConnectionInfo>> ListConnectionsAsync(CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
        var rootId = await ResolveCanonicalRootIdAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (rootId is null) return Array.Empty<CloudConnectionInfo>();
        var folderId = await EnsureFolderAsync("connections", rootId, token.AccessToken, cancellationToken).ConfigureAwait(false);
        try
        {
            var seed = Environment.MachineName + "|" + Environment.UserName;
            var deviceId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(seed))).ToLowerInvariant()[..12];
            var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty;
            var native = new CloudConnectionInfo
            {
                DeviceId = deviceId,
                DeviceName = Environment.MachineName,
                Platform = Environment.OSVersion.VersionString,
                Client = "Windows",
                ClientVersion = version,
                ConnectedAtUtc = NativeConnectedAtUtc,
                LastSeenAtUtc = DateTime.UtcNow,
                DisconnectedAtUtc = null
            };
            await UpsertBytesAsync($"native_{deviceId}_{NativeSessionId}.json", folderId, "application/json",
                JsonSerializer.SerializeToUtf8Bytes(native, new JsonSerializerOptions { WriteIndented = true }),
                token.AccessToken, cancellationToken).ConfigureAwait(false);
        }
        catch { /* Connection history must not block the manager list. */ }
        var result = new List<CloudConnectionInfo>();
        foreach (var file in await ListChildrenAsync(folderId, token.AccessToken, cancellationToken).ConfigureAwait(false))
        {
            if (!file.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                var json = await DownloadTextAsync(file.Id, token.AccessToken, cancellationToken).ConfigureAwait(false);
                var item = JsonSerializer.Deserialize<CloudConnectionInfo>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (item is not null && !string.IsNullOrWhiteSpace(item.DeviceId)) result.Add(item);
            }
            catch { /* One damaged session record must not hide other devices. */ }
        }
        return result.OrderByDescending(x => x.ConnectedAtUtc).ToList();
    }

    public async Task<CloudDriveQuotaInfo?> GetDriveQuotaAsync(CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
        const string url = "https://www.googleapis.com/drive/v3/about?fields=storageQuota(limit,usage)";
        using var response = await SendWithRetryAsync(
            () => Authorized(HttpMethod.Get, url, token.AccessToken),
            cancellationToken).ConfigureAwait(false);
        var json = await EnsureDriveSuccessAsync("Google Drive容量情報の取得", response, cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("storageQuota", out var quota))
        {
            return null;
        }

        var usage = ReadInt64String(quota, "usage");
        var limit = ReadNullableInt64String(quota, "limit");
        return new CloudDriveQuotaInfo
        {
            UsageBytes = Math.Max(0, usage),
            LimitBytes = limit is > 0 ? limit : null
        };
    }

    public async Task<string> GetDriveDiagnosticsAsync(CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
        var resolution = await ResolveCanonicalRootAsync(token.AccessToken, cancellationToken, force: true).ConfigureAwait(false);
        var accountKey = !string.IsNullOrWhiteSpace(token.AccountId) ? token.AccountId
            : !string.IsNullOrWhiteSpace(token.AccountEmail) ? token.AccountEmail
            : "unknown";
        var accountHash = StableHash(accountKey);
        var selected = resolution?.Selected;
        var lines = new List<string>
        {
            "MvSticky Drive Diagnostics",
            "==========================",
            $"AccountHash: {accountHash}",
            $"RootCandidates: {resolution?.Candidates.Count ?? 0}",
            $"SelectedRootHash: {(selected is null ? "none" : StableHash(selected.Root.Id))}",
            $"SelectedManifestHash: {(selected is null ? "none" : StableHash(selected.ManifestFile.Id))}",
            $"SelectionReason: {resolution?.Reason ?? "none"}"
        };

        if (selected is not null)
        {
            lines.Add(string.Empty);
            lines.Add("Selected Snapshot");
            lines.Add("-----------------");
            lines.Add($"SelectedManifestEntries: {selected.Manifest.Notes.Count}");
            lines.Add($"SelectedUniqueManifestNoteIds: {selected.UniqueManifestNoteIds}");
            lines.Add($"SelectedNotesJsonFiles: {selected.NoteFiles.Count}");
            lines.Add($"SelectedResolvedNotes: {selected.ResolvedNotes}");
            lines.Add($"SelectedMissingJson: {selected.MissingJson}");
            lines.Add($"SelectedOrphanJson: {selected.OrphanJson}");
            lines.Add($"SelectedGeneration: {selected.Manifest.Generation}");
            lines.Add($"SelectedRevisionId: {selected.Manifest.RevisionId}");
            lines.Add($"SelectedManifestUpdatedAtUtc: {selected.Manifest.UpdatedAtUtc:O}");
            lines.Add($"SelectedManifestModifiedTimeUtc: {selected.ManifestFile.ModifiedTimeUtc:O}");
            lines.Add($"SelectedRootModifiedTimeUtc: {selected.Root.ModifiedTimeUtc:O}");
            lines.Add($"SelectedNotesFolderHash: {StableHash(selected.NotesFolderId)}");

            if (selected.OrphanJson > 0)
            {
                lines.Add(string.Empty);
                lines.Add("Diagnosis");
                lines.Add("---------");
                lines.Add($"Manifest entries are {selected.Manifest.Notes.Count}, but the notes folder contains {selected.NoteFiles.Count} JSON files.");
                lines.Add($"{selected.OrphanJson} JSON files are not referenced by the selected manifest and are kept as orphan recovery candidates.");
                lines.Add("No files were deleted by this diagnostic operation.");
            }
        }

        lines.Add(string.Empty);
        lines.Add("Root Candidate Details");
        lines.Add("----------------------");
        var index = 0;
        foreach (var candidate in resolution?.Candidates ?? Array.Empty<RootCandidate>())
        {
            index++;
            lines.Add($"[{index}]");
            lines.Add($"  RootHash: {StableHash(candidate.Root.Id)}");
            lines.Add($"  ManifestHash: {StableHash(candidate.ManifestFile.Id)}");
            lines.Add($"  Complete: {candidate.Complete}");
            lines.Add($"  ManifestEntries: {candidate.Manifest.Notes.Count}");
            lines.Add($"  UniqueManifestNoteIds: {candidate.UniqueManifestNoteIds}");
            lines.Add($"  NotesJsonFiles: {candidate.NoteFiles.Count}");
            lines.Add($"  ResolvedNotes: {candidate.ResolvedNotes}");
            lines.Add($"  MissingJson: {candidate.MissingJson}");
            lines.Add($"  OrphanJson: {candidate.OrphanJson}");
            lines.Add($"  Generation: {candidate.Manifest.Generation}");
            lines.Add($"  RevisionId: {candidate.Manifest.RevisionId}");
            lines.Add($"  ManifestUpdatedAtUtc: {candidate.Manifest.UpdatedAtUtc:O}");
            lines.Add($"  ManifestModifiedTimeUtc: {candidate.ManifestFile.ModifiedTimeUtc:O}");
            lines.Add($"  RootModifiedTimeUtc: {candidate.Root.ModifiedTimeUtc:O}");
            lines.Add($"  NotesFolderHash: {StableHash(candidate.NotesFolderId)}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static string StableHash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value ?? string.Empty))).ToLowerInvariant()[..12];

    private static long ReadInt64String(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value)) return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)) return number;
        return long.TryParse(value.GetString(), out number) ? number : 0;
    }

    private static long? ReadNullableInt64String(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)) return number;
        return long.TryParse(value.GetString(), out number) ? number : null;
    }

    public async Task<CloudNoteDocument?> GetManagedNoteDocumentAsync(Guid noteId, CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
        var rootId = await ResolveCanonicalRootIdAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (rootId is null) return null;
        var notesId = await FindByNameAsync("notes", rootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (notesId is null) return null;
        var fileId = await FindByNameAsync(noteId.ToString("D") + ".json", notesId, null, token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (fileId is null) return null;
        var json = await DownloadTextAsync(fileId, token.AccessToken, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<CloudNoteDocument>(json);
    }

    public async Task<byte[]?> GetManagedPreviewAsync(Guid noteId, CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
        var rootId = await ResolveCanonicalRootIdAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (rootId is null) return null;
        var previewsId = await FindByNameAsync("previews", rootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (previewsId is null) return null;
        var noteFolderId = await FindByNameAsync(noteId.ToString("D"), previewsId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (noteFolderId is null) return null;
        var fileId = await FindByNameAsync("preview-small.png", noteFolderId, null, token.AccessToken, cancellationToken).ConfigureAwait(false)
            ?? await FindByNameAsync("preview-large.png", noteFolderId, null, token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (fileId is null) return null;
        using var response = await SendWithRetryAsync(() => Authorized(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{fileId}?alt=media", token.AccessToken), cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<byte[]?> GetManagedMediaAsync(Guid noteId, string relativePath, CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
        var rootId = await ResolveCanonicalRootIdAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (rootId is null) return null;
        var mediaId = await FindByNameAsync("media", rootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (mediaId is null) return null;
        var noteFolderId = await FindByNameAsync(noteId.ToString("D"), mediaId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (noteFolderId is null) return null;
        var fileName = Path.GetFileName(relativePath);
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        var fileId = await FindByNameAsync(fileName, noteFolderId, null, token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (fileId is null) return null;
        using var response = await SendWithRetryAsync(() => Authorized(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{fileId}?alt=media", token.AccessToken), cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CloudManagedNoteInfo>> ListManagedNotesAsync(CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
        var resolution = await ResolveCanonicalRootAsync(token.AccessToken, cancellationToken, force: true).ConfigureAwait(false);
        if (resolution?.Selected is null) return Array.Empty<CloudManagedNoteInfo>();
        var selected = resolution.Selected;
        var rootId = selected.Root.Id;
        try { await PurgeExpiredTrashInternalAsync(rootId, token.AccessToken, cancellationToken).ConfigureAwait(false); } catch { }
        var mediaRootId = selected.MediaFolderId;
        var previewsRootId = selected.PreviewsFolderId;
        var manifestFiles = selected.Manifest.Notes.Select(entry => selected.NoteFiles.FirstOrDefault(file =>
            (!string.IsNullOrWhiteSpace(entry.DriveFileId) && file.Id == entry.DriveFileId) ||
            string.Equals(file.Name, Path.GetFileName(entry.NotePath), StringComparison.OrdinalIgnoreCase)))
            .Where(file => file is not null).Cast<DriveChild>().DistinctBy(file => file.Id).ToList();
        var manifestFileIds = manifestFiles.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var manifestFileNames = selected.Manifest.Notes.Select(x => Path.GetFileName(x.NotePath)).Where(x => !string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var manifestNoteIds = selected.Manifest.Notes.Select(x => x.NoteId).ToHashSet();
        var result = new List<CloudManagedNoteInfo>();

        async Task<CloudManagedNoteInfo?> BuildInfoAsync(DriveChild file, bool inManifest, string syncStatus, string orphanReason)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var json = await DownloadTextAsync(file.Id, token.AccessToken, cancellationToken).ConfigureAwait(false);
                var note = JsonSerializer.Deserialize<CloudNoteDocument>(json);
                if (note is null || note.NoteId == Guid.Empty) return null;
                if (!inManifest && manifestNoteIds.Contains(note.NoteId))
                {
                    orphanReason = UiTextSafe("manifest登録済みNoteIdの重複JSONです", "Duplicate orphan JSON for a NoteId already in manifest");
                }

                var actualMedia = new List<CloudManagedMediaInfo>();
                var mediaByName = new Dictionary<string, DriveChild>(StringComparer.OrdinalIgnoreCase);
                if (mediaRootId is not null)
                {
                    var folderId = await FindByNameAsync(note.NoteId.ToString("D"), mediaRootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
                    if (folderId is not null)
                    {
                        foreach (var child in await ListChildrenAsync(folderId, token.AccessToken, cancellationToken).ConfigureAwait(false)) mediaByName[child.Name] = child;
                    }
                }

                foreach (var media in note.Media)
                {
                    var name = Path.GetFileName(media.RelativePath);
                    mediaByName.TryGetValue(name, out var child);
                    actualMedia.Add(new CloudManagedMediaInfo
                    {
                        BlockId = media.BlockId,
                        RelativePath = media.RelativePath,
                        Category = media.Category,
                        SizeBytes = child?.Size ?? media.SizeBytes,
                        MimeType = media.MimeType,
                        DriveFileId = child?.Id ?? string.Empty,
                        DriveFileName = name,
                        ModifiedTimeUtc = child?.ModifiedTimeUtc,
                        Md5Checksum = child?.Md5Checksum ?? string.Empty,
                        ExistsOnDrive = child is not null
                    });
                }

                foreach (var orphan in mediaByName.Values.Where(x => !note.Media.Any(m => string.Equals(Path.GetFileName(m.RelativePath), x.Name, StringComparison.OrdinalIgnoreCase))))
                {
                    actualMedia.Add(new CloudManagedMediaInfo
                    {
                        RelativePath = $"media/{note.NoteId:D}/{orphan.Name}",
                        Category = "DriveOnly",
                        SizeBytes = orphan.Size,
                        MimeType = orphan.MimeType,
                        DriveFileId = orphan.Id,
                        DriveFileName = orphan.Name,
                        ModifiedTimeUtc = orphan.ModifiedTimeUtc,
                        Md5Checksum = orphan.Md5Checksum,
                        ExistsOnDrive = true
                    });
                }

                if (previewsRootId is not null)
                {
                    var previewFolderId = await FindByNameAsync(note.NoteId.ToString("D"), previewsRootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
                    if (previewFolderId is not null)
                    {
                        foreach (var preview in await ListChildrenAsync(previewFolderId, token.AccessToken, cancellationToken).ConfigureAwait(false))
                        {
                            actualMedia.Add(new CloudManagedMediaInfo
                            {
                                RelativePath = $"previews/{note.NoteId:D}/{preview.Name}",
                                Category = "Preview",
                                SizeBytes = preview.Size,
                                MimeType = preview.MimeType,
                                DriveFileId = preview.Id,
                                DriveFileName = preview.Name,
                                ModifiedTimeUtc = preview.ModifiedTimeUtc,
                                Md5Checksum = preview.Md5Checksum,
                                ExistsOnDrive = true,
                                IsPreview = true
                            });
                        }
                    }
                }

                return new CloudManagedNoteInfo
                {
                    NoteId = note.NoteId,
                    Title = note.Title,
                    UpdatedAt = note.UpdatedAt,
                    TransferredAtUtc = note.TransferredAtUtc,
                    ApplicationVersion = note.ApplicationVersion,
                    NoteJsonFileId = file.Id,
                    NoteJsonExists = true,
                    ManifestContainsNote = inManifest,
                    IsOrphanJson = !inManifest,
                    OrphanReason = orphanReason,
                    Media = note.Media,
                    ManagedMedia = actualMedia,
                    Preview = note.Preview,
                    SyncStatus = syncStatus
                };
            }
            catch { return null; }
        }

        foreach (var file in manifestFiles.Where(x => x.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
        {
            var info = await BuildInfoAsync(file, true, "Synced", string.Empty).ConfigureAwait(false);
            if (info is not null) result.Add(info);
        }

        foreach (var orphan in selected.NoteFiles.Where(x => x.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            && !manifestFileIds.Contains(x.Id)
            && !manifestFileNames.Contains(x.Name)))
        {
            var info = await BuildInfoAsync(orphan, false, "OrphanJson", UiTextSafe("manifest.jsonから参照されていないDrive JSONです", "Drive JSON is not referenced by manifest.json")).ConfigureAwait(false);
            if (info is not null) result.Add(info);
        }

        // Keep manifest-only entries visible in the manager. Previously they vanished from the row list,
        // which made DRIVE_SNAPSHOT_INCOMPLETE impossible to repair from the Windows UI.
        var visibleIds = result.Select(x => x.NoteId).ToHashSet();
        foreach (var entry in selected.Manifest.Notes.Where(x => !visibleIds.Contains(x.NoteId)))
        {
            result.Add(new CloudManagedNoteInfo
            {
                NoteId = entry.NoteId,
                Title = string.Empty,
                UpdatedAt = entry.UpdatedAtUtc,
                ApplicationVersion = string.Empty,
                NoteJsonFileId = entry.DriveFileId,
                NoteJsonExists = false,
                ManifestContainsNote = true,
                IsOrphanJson = false,
                OrphanReason = UiTextSafe("manifestから参照されていますが付箋JSONが見つかりません", "Referenced by manifest but note JSON is missing"),
                SyncStatus = "MissingJson"
            });
        }

        return result
            .OrderBy(x => x.IsOrphanJson ? 1 : 0)
            .ThenByDescending(x => x.UpdatedAt)
            .ToList();
    }

    public async Task<CloudTransferResult> RestoreOrphanNoteToManifestAsync(Guid noteId, IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        try
        {
            var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
            progress?.Report(new CloudTransferProgress { Stage = "Drive正規rootを確認中", Percent = 10 });
            var resolution = await ResolveCanonicalRootAsync(token.AccessToken, cancellationToken, force: true).ConfigureAwait(false);
            if (resolution?.Selected is null) return new CloudTransferResult { Success = false, ErrorCode = "ROOT_NOT_FOUND", ErrorMessage = "正規Drive rootが見つかりません。" };
            var selected = resolution.Selected;
            if (selected.Manifest.Notes.Any(x => x.NoteId == noteId))
                return new CloudTransferResult { Success = true, ErrorMessage = "既にmanifestへ登録済みです。" };

            progress?.Report(new CloudTransferProgress { Stage = "孤立JSONを確認中", Percent = 30 });
            var expectedName = noteId.ToString("D") + ".json";
            DriveChild? file = selected.NoteFiles.FirstOrDefault(x => string.Equals(x.Name, expectedName, StringComparison.OrdinalIgnoreCase));
            CloudNoteDocument? note = null;
            if (file is not null)
            {
                note = JsonSerializer.Deserialize<CloudNoteDocument>(await DownloadTextAsync(file.Id, token.AccessToken, cancellationToken).ConfigureAwait(false));
                if (note?.NoteId != noteId) note = null;
            }
            if (note is null)
            {
                foreach (var candidate in selected.NoteFiles.Where(x => x.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
                {
                    try
                    {
                        var parsed = JsonSerializer.Deserialize<CloudNoteDocument>(await DownloadTextAsync(candidate.Id, token.AccessToken, cancellationToken).ConfigureAwait(false));
                        if (parsed?.NoteId == noteId) { note = parsed; file = candidate; break; }
                    }
                    catch { }
                }
            }
            if (note is null || file is null)
                return new CloudTransferResult { Success = false, ErrorCode = "ORPHAN_JSON_NOT_FOUND", ErrorMessage = "選択した孤立JSONをDrive上で確認できませんでした。" };

            progress?.Report(new CloudTransferProgress { Stage = "manifestへ復旧中", Percent = 65 });
            var entries = selected.Manifest.Notes.Where(x => x.NoteId != noteId).ToList();
            entries.Add(CreateManifestEntry(note, file));
            var updated = new CloudManifest
            {
                SchemaVersion = Math.Max(2, selected.Manifest.SchemaVersion),
                Generation = CloudManifestRevision.Next(),
                RevisionId = Guid.NewGuid().ToString("N"),
                UpdatedAtUtc = DateTime.UtcNow,
                Notes = entries.OrderByDescending(x => x.UpdatedAtUtc).ToList()
            };
            await UpsertBytesAsync("manifest.json", selected.Root.Id, "application/json", JsonSerializer.SerializeToUtf8Bytes(updated, new JsonSerializerOptions { WriteIndented = true }), token.AccessToken, cancellationToken).ConfigureAwait(false);
            _lastRootResolution = null;
            progress?.Report(new CloudTransferProgress { Stage = "manifest復旧完了", Percent = 100 });
            return new CloudTransferResult { Success = true };
        }
        catch (Exception ex)
        {
            return new CloudTransferResult { Success = false, ErrorCode = ex.GetType().Name, ErrorMessage = ex.Message };
        }
    }

    public async Task<CloudTransferResult> RestoreAllOrphanNotesToManifestAsync(IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        try
        {
            var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
            progress?.Report(new CloudTransferProgress { Stage = "Drive正規rootを確認中", Percent = 5 });
            var resolution = await ResolveCanonicalRootAsync(token.AccessToken, cancellationToken, force: true).ConfigureAwait(false);
            if (resolution?.Selected is null) return new CloudTransferResult { Success = false, ErrorCode = "ROOT_NOT_FOUND", ErrorMessage = "正規Drive rootが見つかりません。" };
            var selected = resolution.Selected;
            var manifestIds = selected.Manifest.Notes.Select(x => x.NoteId).ToHashSet();
            var manifestFileIds = selected.Manifest.Notes.Select(x => x.DriveFileId).Where(x => !string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.Ordinal);
            var manifestFileNames = selected.Manifest.Notes.Select(x => Path.GetFileName(x.NotePath)).Where(x => !string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var orphanFiles = selected.NoteFiles
                .Where(x => x.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .Where(x => !manifestFileIds.Contains(x.Id) && !manifestFileNames.Contains(x.Name))
                .OrderBy(x => x.ModifiedTimeUtc ?? DateTime.MinValue)
                .ThenBy(x => x.Id, StringComparer.Ordinal)
                .ToList();
            if (orphanFiles.Count == 0) return new CloudTransferResult { Success = true, ErrorMessage = "復旧対象の孤立JSONはありません。" };

            var entries = selected.Manifest.Notes.ToList();
            var restored = 0;
            var scanned = 0;
            foreach (var file in orphanFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();
                scanned++;
                progress?.Report(new CloudTransferProgress { Stage = $"孤立JSONを確認中 {scanned}/{orphanFiles.Count}", Percent = 10 + (int)(50.0 * scanned / Math.Max(1, orphanFiles.Count)), CurrentFileName = file.Name });
                CloudNoteDocument? note;
                try
                {
                    note = JsonSerializer.Deserialize<CloudNoteDocument>(await DownloadTextAsync(file.Id, token.AccessToken, cancellationToken).ConfigureAwait(false));
                }
                catch
                {
                    continue;
                }
                if (note is null || note.NoteId == Guid.Empty || manifestIds.Contains(note.NoteId)) continue;
                entries.Add(CreateManifestEntry(note, file));
                manifestIds.Add(note.NoteId);
                restored++;
            }

            if (restored == 0)
            {
                return new CloudTransferResult { Success = false, ErrorCode = "NO_VALID_ORPHAN_JSON", ErrorMessage = "manifestへ復旧できる有効な孤立JSONが見つかりませんでした。" };
            }

            progress?.Report(new CloudTransferProgress { Stage = $"manifestへ一括復旧中 {restored}件", Percent = 80, CurrentFileName = "manifest.json" });
            var updated = new CloudManifest
            {
                SchemaVersion = Math.Max(2, selected.Manifest.SchemaVersion),
                Generation = CloudManifestRevision.Next(),
                RevisionId = Guid.NewGuid().ToString("N"),
                UpdatedAtUtc = DateTime.UtcNow,
                Notes = entries.OrderByDescending(x => x.UpdatedAtUtc).ToList()
            };
            await UpsertBytesAsync("manifest.json", selected.Root.Id, "application/json", JsonSerializer.SerializeToUtf8Bytes(updated, new JsonSerializerOptions { WriteIndented = true }), token.AccessToken, cancellationToken).ConfigureAwait(false);
            _lastRootResolution = null;
            progress?.Report(new CloudTransferProgress { Stage = $"孤立JSON {restored}件をmanifestへ復旧しました", Percent = 100, CurrentFileName = "manifest.json" });
            return new CloudTransferResult { Success = true, ErrorMessage = $"{restored}件をmanifestへ復旧しました。" };
        }
        catch (OperationCanceledException)
        {
            return new CloudTransferResult { Cancelled = true, ErrorMessage = "キャンセルされました。" };
        }
        catch (Exception ex)
        {
            return new CloudTransferResult { Success = false, ErrorCode = ex.GetType().Name, ErrorMessage = ex.Message };
        }
    }

    public async Task<CloudTransferResult> RepairManifestConsistencyAsync(IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        try
        {
            var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
            progress?.Report(new CloudTransferProgress { Stage = "Drive整合性を診断中", Percent = 5 });
            var resolution = await ResolveCanonicalRootAsync(token.AccessToken, cancellationToken, force: true).ConfigureAwait(false);
            if (resolution?.Selected is null) return new CloudTransferResult { Success = false, ErrorCode = "ROOT_NOT_FOUND", ErrorMessage = "正規Drive rootが見つかりません。" };
            var selected = resolution.Selected;

            var valid = new Dictionary<Guid, (CloudNoteDocument Note, DriveChild File)>();
            var invalidJson = 0;
            var scanned = 0;
            foreach (var file in selected.NoteFiles.Where(x => x.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                scanned++;
                progress?.Report(new CloudTransferProgress { Stage = $"付箋JSONを確認中 {scanned}/{selected.NoteFiles.Count}", Percent = 10 + (int)(45.0 * scanned / Math.Max(1, selected.NoteFiles.Count)), CurrentFileName = file.Name });
                try
                {
                    var note = JsonSerializer.Deserialize<CloudNoteDocument>(await DownloadTextAsync(file.Id, token.AccessToken, cancellationToken).ConfigureAwait(false));
                    if (note is null || note.NoteId == Guid.Empty) { invalidJson++; continue; }
                    if (!valid.TryGetValue(note.NoteId, out var current)
                        || string.Equals(file.Name, note.NoteId.ToString("D") + ".json", StringComparison.OrdinalIgnoreCase)
                        || (file.ModifiedTimeUtc ?? DateTime.MinValue) > (current.File.ModifiedTimeUtc ?? DateTime.MinValue))
                    {
                        valid[note.NoteId] = (note, file);
                    }
                }
                catch { invalidJson++; }
            }

            var original = selected.Manifest;
            var missingIds = original.Notes.Select(x => x.NoteId).Where(id => !valid.ContainsKey(id)).Distinct().ToList();
            var addedIds = valid.Keys.Where(id => !original.Notes.Any(x => x.NoteId == id)).ToList();
            var remapped = original.Notes.Count(x => valid.TryGetValue(x.NoteId, out var v)
                && ((!string.IsNullOrWhiteSpace(x.DriveFileId) && !string.Equals(x.DriveFileId, v.File.Id, StringComparison.Ordinal))
                    || !string.Equals(Path.GetFileName(x.NotePath), v.File.Name, StringComparison.OrdinalIgnoreCase)));

            if (missingIds.Count == 0 && addedIds.Count == 0 && remapped == 0 && original.Notes.Select(x => x.NoteId).Distinct().Count() == original.Notes.Count)
                return new CloudTransferResult { Success = true, ErrorMessage = "Driveのmanifestと付箋JSONは既に整合しています。" };

            progress?.Report(new CloudTransferProgress { Stage = "修復前manifestをバックアップ中", Percent = 62, CurrentFileName = "manifest.json" });
            var backupName = $"manifest-repair-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json";
            await UpsertBytesAsync(backupName, selected.Root.Id, "application/json", JsonSerializer.SerializeToUtf8Bytes(original, new JsonSerializerOptions { WriteIndented = true }), token.AccessToken, cancellationToken).ConfigureAwait(false);

            // Rebuild only from valid JSON files in the canonical notes folder. No note/media/preview files are deleted.
            // This removes dead manifest pointers, restores valid orphan JSON, fixes stale DriveFileId/path mappings and deduplicates NoteId entries.
            progress?.Report(new CloudTransferProgress { Stage = "manifest整合性を修復中", Percent = 75, CurrentFileName = "manifest.json" });
            var next = new CloudManifest
            {
                SchemaVersion = Math.Max(2, original.SchemaVersion),
                Generation = CloudManifestRevision.Next(),
                RevisionId = Guid.NewGuid().ToString("N"),
                UpdatedAtUtc = DateTime.UtcNow,
                Notes = valid.Values.Select(x => CreateManifestEntry(x.Note, x.File)).OrderByDescending(x => x.UpdatedAtUtc).ToList()
            };
            await UpsertBytesAsync("manifest.json", selected.Root.Id, "application/json", JsonSerializer.SerializeToUtf8Bytes(next, new JsonSerializerOptions { WriteIndented = true }), token.AccessToken, cancellationToken).ConfigureAwait(false);
            _lastRootResolution = null;

            progress?.Report(new CloudTransferProgress { Stage = "修復結果を検証中", Percent = 92 });
            var after = await ResolveCanonicalRootAsync(token.AccessToken, cancellationToken, force: true).ConfigureAwait(false);
            if (after?.Selected is null || !after.Selected.Complete || after.Selected.MissingJson != 0 || after.Selected.ResolvedNotes != after.Selected.Manifest.Notes.Count)
                return new CloudTransferResult { Success = false, PartialSuccess = true, ErrorCode = "REPAIR_VERIFY_FAILED", ErrorMessage = "manifest修復後の検証に失敗しました。修復前バックアップはDriveに保存されています。" };

            progress?.Report(new CloudTransferProgress { Stage = "Drive整合性修復完了", Percent = 100, CurrentFileName = "manifest.json" });
            var detail = $"Drive整合性を修復しました。manifest {original.Notes.Count}→{next.Notes.Count}件 / 欠損参照 {missingIds.Count}件除去 / 孤立JSON {addedIds.Count}件復旧 / 参照修正 {remapped}件 / 無効JSON {invalidJson}件。修復前manifest: {backupName}";
            return new CloudTransferResult { Success = true, ErrorMessage = detail };
        }
        catch (OperationCanceledException)
        {
            return new CloudTransferResult { Cancelled = true, ErrorMessage = "キャンセルされました。" };
        }
        catch (Exception ex)
        {
            return new CloudTransferResult { Success = false, ErrorCode = ex.GetType().Name, ErrorMessage = ex.Message };
        }
    }

    private static CloudManifestNote CreateManifestEntry(CloudNoteDocument note, DriveChild file)
    {
        var updatedAt = note.UpdatedAt == default ? file.ModifiedTimeUtc ?? DateTime.UtcNow : note.UpdatedAt.ToUniversalTime();
        return new CloudManifestNote
        {
            NoteId = note.NoteId,
            NotePath = $"notes/{file.Name}",
            UpdatedAtUtc = updatedAt,
            DriveFileId = file.Id,
            ModifiedTime = file.ModifiedTimeUtc,
            PreviewSmallFileId = note.Preview?.SmallDriveFileId ?? string.Empty,
            PreviewSmallModifiedTime = note.Preview?.SmallModifiedTimeUtc,
            PreviewLargeFileId = note.Preview?.LargeDriveFileId ?? string.Empty,
            PreviewLargeModifiedTime = note.Preview?.LargeModifiedTimeUtc,
            PreviewRevision = note.Preview?.PreviewRevision ?? string.Empty
        };
    }

    private static string UiTextSafe(string ja, string en) => ja;

    public async Task<CloudTransferResult> DeleteManagedNoteAsync(Guid noteId, IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        try
        {
            var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
            progress?.Report(new CloudTransferProgress { Stage = "Google Drive接続を確認中", Percent = 5 });
            var rootId = await ResolveCanonicalRootIdAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
            if (rootId is null) return new CloudTransferResult { Success = true };
            var notesId = await FindByNameAsync("notes", rootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
            var mediaId = await FindByNameAsync("media", rootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
            var previewsId = await FindByNameAsync("previews", rootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
            var trashRootId = await EnsureFolderAsync("trash", rootId, token.AccessToken, cancellationToken).ConfigureAwait(false);
            var trashNoteId = await EnsureFolderAsync(noteId.ToString("D"), trashRootId, token.AccessToken, cancellationToken).ConfigureAwait(false);

            var title = string.Empty;
            if (notesId is not null)
            {
                var noteFileId = await FindByNameAsync(noteId.ToString("D") + ".json", notesId, null, token.AccessToken, cancellationToken).ConfigureAwait(false);
                if (noteFileId is not null)
                {
                    try { title = JsonSerializer.Deserialize<CloudNoteDocument>(await DownloadTextAsync(noteFileId, token.AccessToken, cancellationToken).ConfigureAwait(false))?.Title ?? string.Empty; }
                    catch { }
                }
            }

            var deletedAt = DateTime.UtcNow;
            var metadata = new CloudTrashMetadata
            {
                NoteId = noteId,
                Title = title,
                DeletedAtUtc = deletedAt,
                PurgeAfterUtc = deletedAt.AddDays(30),
                Source = "Windows"
            };
            await UpsertBytesAsync("_trash.json", trashNoteId, "application/json", JsonSerializer.SerializeToUtf8Bytes(metadata, new JsonSerializerOptions { WriteIndented = true }), token.AccessToken, cancellationToken).ConfigureAwait(false);

            // Commit deletion intent to manifest first. If a later file move is interrupted, the remaining JSON becomes
            // a recoverable orphan instead of leaving manifest pointing at a missing JSON (which blocks PWA refresh).
            progress?.Report(new CloudTransferProgress { Stage = "manifest更新中", Percent = 25 });
            await RemoveFromManifestAsync(noteId, rootId, token.AccessToken, cancellationToken).ConfigureAwait(false);
            _lastRootResolution = null;

            progress?.Report(new CloudTransferProgress { Stage = "ゴミ箱へ移動中", Percent = 40 });
            if (notesId is not null) await MoveByNameAsync(noteId.ToString("D") + ".json", notesId, trashNoteId, null, token.AccessToken, cancellationToken).ConfigureAwait(false);
            if (mediaId is not null) await MoveByNameAsync(noteId.ToString("D"), mediaId, trashNoteId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
            progress?.Report(new CloudTransferProgress { Stage = "ゴミ箱へ移動中", Percent = 70 });
            if (previewsId is not null) await MoveByNameAsync(noteId.ToString("D"), previewsId, trashNoteId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
            progress?.Report(new CloudTransferProgress { Stage = "ゴミ箱へ移動完了", Percent = 100 });
            return new CloudTransferResult { Success = true };
        }
        catch (OperationCanceledException)
        {
            return new CloudTransferResult { Cancelled = true, ErrorMessage = "ユーザーによってキャンセルされました。" };
        }
        catch (Exception ex)
        {
            return new CloudTransferResult { ErrorMessage = ex.Message };
        }
    }

    public async Task<IReadOnlyList<CloudTrashNoteInfo>> ListTrashAsync(CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
        var rootId = await ResolveCanonicalRootIdAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (rootId is null) return Array.Empty<CloudTrashNoteInfo>();
        return await ListTrashInternalAsync(rootId, token.AccessToken, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CloudTransferResult> PermanentlyDeleteTrashNoteAsync(Guid noteId, IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        try
        {
            var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
            var rootId = await ResolveCanonicalRootIdAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
            if (rootId is null) return new CloudTransferResult { Success = true };
            var trashRootId = await FindByNameAsync("trash", rootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
            if (trashRootId is null) return new CloudTransferResult { Success = true };
            progress?.Report(new CloudTransferProgress { Stage = "ゴミ箱データを消去中", Percent = 25 });
            await DeleteChildFolderAsync(noteId.ToString("D"), trashRootId, token.AccessToken, cancellationToken).ConfigureAwait(false);
            progress?.Report(new CloudTransferProgress { Stage = "消去完了", Percent = 100 });
            return new CloudTransferResult { Success = true };
        }
        catch (OperationCanceledException) { return new CloudTransferResult { Cancelled = true, ErrorMessage = "キャンセルされました。" }; }
        catch (Exception ex) { return new CloudTransferResult { ErrorMessage = ex.Message }; }
    }

    public async Task<int> PurgeExpiredTrashAsync(CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
        var rootId = await ResolveCanonicalRootIdAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
        if (rootId is null) return 0;
        return await PurgeExpiredTrashInternalAsync(rootId, token.AccessToken, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CloudTransferResult> DeleteManagedMediaAsync(Guid noteId, string relativePath, string expectedFileId, IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken)
    {
        EnsureCloudIncluded();
        try
        {
            var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
            progress?.Report(new CloudTransferProgress { Stage = "削除待ち", Percent = 5 });
            var rootId = await ResolveCanonicalRootIdAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
            if (rootId is null) return new CloudTransferResult { ErrorMessage = "MvSticky Cloud領域が見つかりません。" };
            var notesId = await FindByNameAsync("notes", rootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
            if (notesId is null) return new CloudTransferResult { ErrorMessage = "付箋JSONフォルダが見つかりません。" };
            var noteFileId = await FindByNameAsync(noteId.ToString("D") + ".json", notesId, null, token.AccessToken, cancellationToken).ConfigureAwait(false);
            if (noteFileId is null) return new CloudTransferResult { ErrorMessage = "付箋JSONが見つかりません。" };

            var json = await DownloadTextAsync(noteFileId, token.AccessToken, cancellationToken).ConfigureAwait(false);
            var root = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidOperationException("付箋JSONを解析できませんでした。");
            if (root["Media"] is not JsonArray mediaArray) return new CloudTransferResult { ErrorMessage = "Cloud JSONにMedia配列がありません。" };
            var target = mediaArray.FirstOrDefault(x => string.Equals(x?["RelativePath"]?.GetValue<string>(), relativePath, StringComparison.OrdinalIgnoreCase));
            if (target is null) return new CloudTransferResult { Success = true };

            progress?.Report(new CloudTransferProgress { Stage = "Cloud JSON更新中", Percent = 35 });
            mediaArray.Remove(target);
            if (root["Blocks"] is JsonArray blocks)
            {
                foreach (var block in blocks.OfType<JsonObject>())
                {
                    if (string.Equals(block["Source"]?.GetValue<string>(), relativePath, StringComparison.OrdinalIgnoreCase)) block["Source"] = string.Empty;
                }
            }
            var updatedJson = Encoding.UTF8.GetBytes(root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            await UpsertBytesAsync(noteId.ToString("D") + ".json", notesId, "application/json", updatedJson, token.AccessToken, cancellationToken).ConfigureAwait(false);

            progress?.Report(new CloudTransferProgress { Stage = "対象ファイル削除中", Percent = 70 });
            var parentRootName = relativePath.StartsWith("previews/", StringComparison.OrdinalIgnoreCase) ? "previews" : "media";
            var parentRootId = await FindByNameAsync(parentRootName, rootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
            if (parentRootId is not null)
            {
                var noteFolderId = await FindByNameAsync(noteId.ToString("D"), parentRootId, "application/vnd.google-apps.folder", token.AccessToken, cancellationToken).ConfigureAwait(false);
                if (noteFolderId is not null)
                {
                    var currentId = await FindByNameAsync(Path.GetFileName(relativePath), noteFolderId, null, token.AccessToken, cancellationToken).ConfigureAwait(false);
                    if (currentId is not null)
                    {
                        if (!string.IsNullOrWhiteSpace(expectedFileId) && !string.Equals(currentId, expectedFileId, StringComparison.Ordinal))
                            return new CloudTransferResult { ErrorMessage = "Drive file IDが更新されているため削除を中止しました。再読み込みしてください。" };
                        await DeleteByIdAsync(currentId, token.AccessToken, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            progress?.Report(new CloudTransferProgress { Stage = "削除完了", Percent = 100 });
            return new CloudTransferResult { Success = true };
        }
        catch (OperationCanceledException) { return new CloudTransferResult { Cancelled = true, ErrorMessage = "キャンセルされました。" }; }
        catch (Exception ex) { return new CloudTransferResult { ErrorMessage = ex.Message }; }
    }

    public async Task<CloudTransferResult> TransferNoteAsync(
        CloudTransferPackage package,
        IProgress<CloudTransferProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (!GoogleOAuthConfiguration.IsOfficialCloudBuild)
            return new CloudTransferResult { ErrorMessage = "CLOUD_GOOGLE_NOT_INCLUDED: このビルドではCloud転送を利用できません。Google Drive連携を含む公式Release版をご利用ください。" };

        try
        {
            var token = await _oauth.GetValidTokenAsync(true, cancellationToken).ConfigureAwait(false);
            try
            {
                return await TransferCoreAsync(package, progress, token.AccessToken, cancellationToken).ConfigureAwait(false);
            }
            catch (GoogleDriveApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
            {
                // 401だけは更新トークンで一度更新し、同じ転送を一度だけ再試行する。
                token = await _oauth.ForceRefreshAsync(cancellationToken).ConfigureAwait(false);
                return await TransferCoreAsync(package, progress, token.AccessToken, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            return new CloudTransferResult { Cancelled = true, ErrorMessage = "ユーザーによってキャンセルされました。" };
        }
        catch (Exception ex)
        {
            // Cloud失敗はローカル保存結果へ影響させない。
            return new CloudTransferResult { ErrorMessage = ex.Message };
        }
    }

    private static void EnsureCloudIncluded()
    {
        if (!GoogleOAuthConfiguration.IsOfficialCloudBuild)
            throw new InvalidOperationException("CLOUD_GOOGLE_NOT_INCLUDED: このビルドではCloud転送を利用できません。Google Drive連携を含む公式Release版をご利用ください。");
    }

    private async Task<CloudTransferResult> TransferCoreAsync(
        CloudTransferPackage package,
        IProgress<CloudTransferProgress>? progress,
        string accessToken,
        CancellationToken cancellationToken)
    {
        long transferredBytes = 0;
        var totalBytes = Math.Max(1, package.TotalBytes);
        progress?.Report(new CloudTransferProgress { Stage = "Google Drive接続を確認中", Percent = 3, TransferredBytes = 0, TotalBytes = totalBytes });
        await VerifyDriveAccessAsync(accessToken, cancellationToken).ConfigureAwait(false);

        progress?.Report(new CloudTransferProgress { Stage = "Cloudへ転送中", Percent = 5, TransferredBytes = 0, TotalBytes = totalBytes });
        var rootId = await ResolveOrCreateCanonicalRootIdAsync(accessToken, cancellationToken).ConfigureAwait(false);
        try { await PurgeExpiredTrashInternalAsync(rootId, accessToken, cancellationToken).ConfigureAwait(false); } catch { }
        var notesId = await EnsureFolderAsync("notes", rootId, accessToken, cancellationToken).ConfigureAwait(false);
        var mediaRootId = await EnsureFolderAsync("media", rootId, accessToken, cancellationToken).ConfigureAwait(false);
        var previewsRootId = await EnsureFolderAsync("previews", rootId, accessToken, cancellationToken).ConfigureAwait(false);
        var notePreviewsId = await EnsureFolderAsync(package.NoteId.ToString("D"), previewsRootId, accessToken, cancellationToken).ConfigureAwait(false);
        var noteMediaId = await EnsureFolderAsync(package.NoteId.ToString("D"), mediaRootId, accessToken, cancellationToken).ConfigureAwait(false);

        var index = 0;
        foreach (var item in package.Media)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tempName = item.CloudFileName + ".uploading";
            if (item.HasInlineBytes)
            {
                await UpsertBytesAsync(tempName, noteMediaId, item.ContentType, item.Bytes, accessToken, cancellationToken).ConfigureAwait(false);
                await UpsertBytesAsync(item.CloudFileName, noteMediaId, item.ContentType, item.Bytes, accessToken, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await UpsertFileFromPathAsync(tempName, noteMediaId, item.ContentType, item.LocalPath, accessToken, cancellationToken).ConfigureAwait(false);
                await UpsertFileFromPathAsync(item.CloudFileName, noteMediaId, item.ContentType, item.LocalPath, accessToken, cancellationToken).ConfigureAwait(false);
            }
            await DeleteByNameAsync(tempName, noteMediaId, accessToken, cancellationToken).ConfigureAwait(false);
            index++;
            transferredBytes += Math.Max(0, item.SizeBytes);
            progress?.Report(new CloudTransferProgress
            {
                Stage = "Cloudへ転送中",
                Percent = 10 + (int)(70.0 * index / Math.Max(1, package.Media.Count)),
                CurrentFileName = item.CloudFileName,
                TransferredBytes = Math.Min(transferredBytes, totalBytes),
                TotalBytes = totalBytes
            });
        }

        var previewMetadata = new Dictionary<string, DriveUploadedFileMetadata>(StringComparer.OrdinalIgnoreCase);
        foreach (var preview in package.Previews)
        {
            progress?.Report(new CloudTransferProgress { Stage = "プレビュー転送中", Percent = 84, CurrentFileName = preview.CloudFileName, TransferredBytes = Math.Min(transferredBytes, totalBytes), TotalBytes = totalBytes });
            var metadata = await UpsertBytesAsync(preview.CloudFileName, notePreviewsId, preview.ContentType, preview.Bytes, accessToken, cancellationToken).ConfigureAwait(false);
            previewMetadata[preview.CloudFileName] = metadata;
            transferredBytes += Math.Max(0, preview.SizeBytes);
            progress?.Report(new CloudTransferProgress { Stage = "プレビュー転送中", Percent = 88, CurrentFileName = preview.CloudFileName, TransferredBytes = Math.Min(transferredBytes, totalBytes), TotalBytes = totalBytes });
        }

        var committedNoteJson = BuildCommittedNoteJson(package.NoteJson, package.Previews, previewMetadata);
        progress?.Report(new CloudTransferProgress { Stage = "Cloud JSON更新中", Percent = 94, CurrentFileName = package.NoteId.ToString("D") + ".json", TransferredBytes = Math.Min(transferredBytes, totalBytes), TotalBytes = totalBytes });
        var noteMetadata = await UpsertBytesAsync(package.NoteId.ToString("D") + ".json", notesId, "application/json", committedNoteJson, accessToken, cancellationToken).ConfigureAwait(false);
        transferredBytes += committedNoteJson.LongLength;

        progress?.Report(new CloudTransferProgress { Stage = "manifest更新中", Percent = 97, CurrentFileName = "manifest.json", TransferredBytes = Math.Min(transferredBytes, totalBytes), TotalBytes = totalBytes });
        var currentManifestJson = await TryDownloadCurrentManifestJsonAsync(rootId, accessToken, cancellationToken).ConfigureAwait(false);
        var committedManifestJson = BuildCommittedManifestJson(currentManifestJson ?? package.ManifestJson, package.NoteId, noteMetadata, previewMetadata, committedNoteJson);
        var manifestMetadata = await UpsertBytesAsync("manifest.json", rootId, "application/json", committedManifestJson, accessToken, cancellationToken).ConfigureAwait(false);
        _lastRootResolution = null;
        transferredBytes += committedManifestJson.LongLength;

        progress?.Report(new CloudTransferProgress { Stage = "Drive内容を検証中", Percent = 99, CurrentFileName = "preview-small.png", TransferredBytes = Math.Min(transferredBytes, totalBytes), TotalBytes = totalBytes });
        var verification = await VerifyCommittedPreviewAsync(package.NoteId, committedNoteJson, package.Previews, previewMetadata, noteMetadata, manifestMetadata, accessToken, cancellationToken).ConfigureAwait(false);
        var activity = new MvSticky.Services.ActivityLogService();
        activity.Write(verification.Success ? "Info" : "Warning", "CloudPreview", "CommitVerification", package.NoteId, verification.Success ? "" : "PREVIEW_VERIFY_FAILED", verification.Detail);
        if (!verification.Success)
        {
            progress?.Report(new CloudTransferProgress { Stage = "プレビュー検証失敗", Percent = 99, ErrorCode = "PREVIEW_VERIFY_FAILED", ErrorMessage = verification.Detail, TransferredBytes = Math.Min(transferredBytes, totalBytes), TotalBytes = totalBytes });
            return new CloudTransferResult { Success = false, PartialSuccess = true, ErrorCode = "PREVIEW_VERIFY_FAILED", ErrorMessage = verification.Detail, TransferredBytes = transferredBytes, VerifiedPreview = verification.Preview };
        }

        progress?.Report(new CloudTransferProgress { Stage = "転送完了", Percent = 100, TransferredBytes = totalBytes, TotalBytes = totalBytes });
        return new CloudTransferResult { Success = true, TransferredBytes = package.TotalBytes, VerifiedPreview = verification.Preview };
    }

    private static byte[] BuildCommittedNoteJson(byte[] originalJson, IReadOnlyList<CloudPreviewFile> previews, IReadOnlyDictionary<string, DriveUploadedFileMetadata> metadata)
    {
        var root = JsonNode.Parse(originalJson)?.AsObject() ?? throw new InvalidDataException("付箋JSONを解析できませんでした。");
        var preview = root["Preview"] as JsonObject ?? new JsonObject();
        root["Preview"] = preview;
        var small = previews.FirstOrDefault(x => x.CloudFileName.Equals("preview-small.png", StringComparison.OrdinalIgnoreCase));
        var large = previews.FirstOrDefault(x => x.CloudFileName.Equals("preview-large.png", StringComparison.OrdinalIgnoreCase));
        metadata.TryGetValue("preview-small.png", out var smallMeta);
        metadata.TryGetValue("preview-large.png", out var largeMeta);
        if (small is not null)
        {
            preview["SmallPath"] = small.RelativePath;
            preview["SmallDriveFileId"] = smallMeta?.Id ?? string.Empty;
            preview["SmallModifiedTimeUtc"] = smallMeta?.ModifiedTimeUtc?.ToString("O");
            preview["SmallMd5Checksum"] = smallMeta?.Md5Checksum ?? string.Empty;
            preview["SmallSha256"] = small.Sha256;
        }
        if (large is not null)
        {
            preview["LargePath"] = large.RelativePath;
            preview["LargeDriveFileId"] = largeMeta?.Id ?? string.Empty;
            preview["LargeModifiedTimeUtc"] = largeMeta?.ModifiedTimeUtc?.ToString("O");
            preview["LargeMd5Checksum"] = largeMeta?.Md5Checksum ?? string.Empty;
            preview["LargeSha256"] = large.Sha256;
        }
        var revisionSource = (small?.Sha256 ?? string.Empty) + ":" + (large?.Sha256 ?? string.Empty);
        preview["PreviewRevision"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(revisionSource))).ToLowerInvariant();
        preview["GeneratedAtUtc"] = DateTime.UtcNow.ToString("O");
        preview["ValidationState"] = previews.Any(x => x.UsedFallbackImage) ? "Fallback" : previews.Count > 0 ? "Valid" : "Failed";
        preview["ValidationMessage"] = string.Join(" / ", previews.Select(x => x.ValidationMessage).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
        preview["AverageLuminance"] = previews.Count == 0 ? 0 : previews.Average(x => x.AverageLuminance);
        preview["BlackPixelRatio"] = previews.Count == 0 ? 0 : previews.Max(x => x.BlackPixelRatio);
        preview["LuminanceVariance"] = previews.Count == 0 ? 0 : previews.Min(x => x.LuminanceVariance);
        preview["UsedFallbackImage"] = previews.Any(x => x.UsedFallbackImage);
        return JsonSerializer.SerializeToUtf8Bytes(root, new JsonSerializerOptions { WriteIndented = true });
    }

    private async Task<byte[]?> TryDownloadCurrentManifestJsonAsync(string rootId, string accessToken, CancellationToken ct)
    {
        try
        {
            var manifestId = await FindByNameAsync("manifest.json", rootId, null, accessToken, ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(manifestId)) return null;
            var text = await DownloadTextAsync(manifestId, accessToken, ct).ConfigureAwait(false);
            return Encoding.UTF8.GetBytes(text);
        }
        catch
        {
            return null;
        }
    }

    private static byte[] BuildCommittedManifestJson(byte[] originalJson, Guid noteId, DriveUploadedFileMetadata noteMetadata, IReadOnlyDictionary<string, DriveUploadedFileMetadata> previewMetadata, byte[] committedNoteJson)
    {
        var root = JsonNode.Parse(originalJson)?.AsObject() ?? throw new InvalidDataException("manifest.jsonを解析できませんでした。");
        root["Generation"] = DateTime.UtcNow.Ticks;
        root["RevisionId"] = Guid.NewGuid().ToString("N");
        root["UpdatedAtUtc"] = DateTime.UtcNow.ToString("O");
        var notes = root["Notes"] as JsonArray ?? new JsonArray();
        root["Notes"] = notes;
        JsonObject? target = null;
        foreach (var node in notes)
        {
            if (node is JsonObject item && Guid.TryParse(item["NoteId"]?.ToString(), out var id) && id == noteId) { target = item; break; }
        }
        target ??= new JsonObject { ["NoteId"] = noteId.ToString("D"), ["NotePath"] = $"notes/{noteId:D}.json" };
        if (!notes.Contains(target)) notes.Add(target);
        target["UpdatedAtUtc"] = DateTime.UtcNow.ToString("O");
        target["DriveFileId"] = noteMetadata.Id;
        target["ModifiedTime"] = noteMetadata.ModifiedTimeUtc?.ToString("O");
        if (previewMetadata.TryGetValue("preview-small.png", out var small))
        {
            target["PreviewSmallFileId"] = small.Id;
            target["PreviewSmallModifiedTime"] = small.ModifiedTimeUtc?.ToString("O");
        }
        if (previewMetadata.TryGetValue("preview-large.png", out var large))
        {
            target["PreviewLargeFileId"] = large.Id;
            target["PreviewLargeModifiedTime"] = large.ModifiedTimeUtc?.ToString("O");
        }
        var note = JsonNode.Parse(committedNoteJson)?["Preview"] as JsonObject;
        target["PreviewRevision"] = note?["PreviewRevision"]?.ToString() ?? string.Empty;
        return JsonSerializer.SerializeToUtf8Bytes(root, new JsonSerializerOptions { WriteIndented = true });
    }

    private async Task<(bool Success, string Detail, CloudPreviewInfo? Preview)> VerifyCommittedPreviewAsync(
        Guid noteId,
        byte[] committedNoteJson,
        IReadOnlyList<CloudPreviewFile> previews,
        IReadOnlyDictionary<string, DriveUploadedFileMetadata> metadata,
        DriveUploadedFileMetadata noteMetadata,
        DriveUploadedFileMetadata manifestMetadata,
        string accessToken,
        CancellationToken ct)
    {
        var details = new List<string> { $"NoteId={noteId:D}", $"NoteJson={noteMetadata.Id}@{noteMetadata.ModifiedTimeUtc:O}", $"Manifest={manifestMetadata.Id}@{manifestMetadata.ModifiedTimeUtc:O}" };
        var ok = true;
        foreach (var preview in previews)
        {
            if (!metadata.TryGetValue(preview.CloudFileName, out var meta)) { ok = false; details.Add($"{preview.CloudFileName}: metadata missing"); continue; }
            var downloaded = await DownloadBytesAsync(meta.Id, accessToken, ct).ConfigureAwait(false);
            var actualSha = Convert.ToHexString(SHA256.HashData(downloaded)).ToLowerInvariant();
            var match = string.Equals(actualSha, preview.Sha256, StringComparison.OrdinalIgnoreCase);
            ok &= match;
            details.Add($"{preview.CloudFileName}: id={meta.Id}, modified={meta.ModifiedTimeUtc:O}, md5={meta.Md5Checksum}, sha256={preview.Sha256}, verified={match}");
        }
        var noteText = await DownloadTextAsync(noteMetadata.Id, accessToken, ct).ConfigureAwait(false);
        var noteMatch = SHA256.HashData(Encoding.UTF8.GetBytes(noteText)).SequenceEqual(SHA256.HashData(committedNoteJson));
        ok &= noteMatch;
        details.Add($"NoteJsonVerified={noteMatch}");
        var parsed = JsonSerializer.Deserialize<CloudNoteDocument>(committedNoteJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        details.Add($"PreviewRevision={parsed?.Preview?.PreviewRevision}");
        return (ok, string.Join("; ", details), parsed?.Preview);
    }

    private async Task<byte[]> DownloadBytesAsync(string fileId, string accessToken, CancellationToken ct)
    {
        using var response = await SendWithRetryAsync(() => Authorized(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{fileId}?alt=media", accessToken), ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            await EnsureDriveSuccessAsync("Driveファイル再取得", response, ct).ConfigureAwait(false);
        }
        return await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }

    internal async Task VerifyDriveAccessAsync(string accessToken, CancellationToken cancellationToken)
    {
        const string url = "https://www.googleapis.com/drive/v3/files?spaces=appDataFolder&pageSize=1&fields=files(id)";
        using var response = await SendWithRetryAsync(
            () => Authorized(HttpMethod.Get, url, accessToken),
            cancellationToken).ConfigureAwait(false);
        await EnsureDriveSuccessAsync("Google Drive接続の事前確認", response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> EnsureFolderAsync(string name, string parentId, string accessToken, CancellationToken ct)
    {
        var existing = await FindByNameAsync(name, parentId, "application/vnd.google-apps.folder", accessToken, ct).ConfigureAwait(false);
        if (existing is not null) return existing;

        var metadata = JsonSerializer.Serialize(new
        {
            name,
            mimeType = "application/vnd.google-apps.folder",
            parents = new[] { parentId }
        });
        using var response = await SendWithRetryAsync(() =>
        {
            var request = Authorized(HttpMethod.Post, "https://www.googleapis.com/drive/v3/files?fields=id", accessToken);
            request.Content = new StringContent(metadata, Encoding.UTF8, "application/json");
            return request;
        }, ct).ConfigureAwait(false);
        var json = await EnsureDriveSuccessAsync("appDataFolder内のフォルダ作成", response, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("id").GetString()
            ?? throw new InvalidOperationException("Google DriveのフォルダIDを取得できませんでした。");
    }

    private async Task UpsertFileFromPathAsync(string name, string parentId, string contentType, string path, string accessToken, CancellationToken ct)
    {
        var id = await EnsureRegularFileAsync(name, parentId, accessToken, ct).ConfigureAwait(false);
        using var response = await SendWithRetryAsync(() =>
        {
            var request = Authorized(HttpMethod.Patch, $"https://www.googleapis.com/upload/drive/v3/files/{id}?uploadType=media", accessToken);
            var content = new StreamContent(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan));
            content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            request.Content = content;
            return request;
        }, ct).ConfigureAwait(false);
        await EnsureDriveSuccessAsync("Google Driveメディアファイルの更新", response, ct).ConfigureAwait(false);
    }

    private async Task<DriveUploadedFileMetadata> UpsertBytesAsync(string name, string parentId, string contentType, byte[] bytes, string accessToken, CancellationToken ct)
    {
        var id = await EnsureRegularFileAsync(name, parentId, accessToken, ct).ConfigureAwait(false);
        using var response = await SendWithRetryAsync(() =>
        {
            var request = Authorized(HttpMethod.Patch, $"https://www.googleapis.com/upload/drive/v3/files/{id}?uploadType=media&fields=id,name,modifiedTime,md5Checksum,size", accessToken);
            request.Content = new ByteArrayContent(bytes);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            return request;
        }, ct).ConfigureAwait(false);
        var json = await EnsureDriveSuccessAsync("Google Driveファイルの更新", response, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json) || json.Trim() == "{}")
        {
            return await GetFileMetadataAsync(id, accessToken, ct).ConfigureAwait(false);
        }
        using var doc = JsonDocument.Parse(json);
        return ParseUploadedMetadata(doc.RootElement, id, name);
    }

    private async Task<DriveUploadedFileMetadata> GetFileMetadataAsync(string id, string accessToken, CancellationToken ct)
    {
        using var response = await SendWithRetryAsync(
            () => Authorized(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{id}?fields=id,name,modifiedTime,md5Checksum,size", accessToken),
            ct).ConfigureAwait(false);
        var json = await EnsureDriveSuccessAsync("Google Driveファイルメタデータ取得", response, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return ParseUploadedMetadata(doc.RootElement, id, string.Empty);
    }

    private static DriveUploadedFileMetadata ParseUploadedMetadata(JsonElement root, string fallbackId, string fallbackName)
    {
        var modified = root.TryGetProperty("modifiedTime", out var m) && DateTime.TryParse(m.GetString(), out var parsed) ? parsed.ToUniversalTime() : (DateTime?)null;
        var size = root.TryGetProperty("size", out var sz) && long.TryParse(sz.GetString(), out var n) ? n : 0;
        return new DriveUploadedFileMetadata
        {
            Id = root.TryGetProperty("id", out var id) ? id.GetString() ?? fallbackId : fallbackId,
            Name = root.TryGetProperty("name", out var name) ? name.GetString() ?? fallbackName : fallbackName,
            ModifiedTimeUtc = modified,
            Md5Checksum = root.TryGetProperty("md5Checksum", out var md5) ? md5.GetString() ?? string.Empty : string.Empty,
            SizeBytes = size
        };
    }

    private async Task<string> EnsureRegularFileAsync(string name, string parentId, string accessToken, CancellationToken ct)
    {
        var existing = await FindByNameAsync(name, parentId, null, accessToken, ct).ConfigureAwait(false);
        if (existing is not null) return existing;

        var metadata = JsonSerializer.Serialize(new { name, parents = new[] { parentId } });
        using var response = await SendWithRetryAsync(() =>
        {
            var request = Authorized(HttpMethod.Post, "https://www.googleapis.com/drive/v3/files?fields=id", accessToken);
            request.Content = new StringContent(metadata, Encoding.UTF8, "application/json");
            return request;
        }, ct).ConfigureAwait(false);
        var json = await EnsureDriveSuccessAsync("appDataFolder内のファイル作成", response, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("id").GetString()
            ?? throw new InvalidOperationException("Google DriveのファイルIDを取得できませんでした。");
    }

    private sealed record RootCandidate(DriveChild Root, DriveChild ManifestFile, CloudManifest Manifest, string NotesFolderId, string MediaFolderId, string PreviewsFolderId, IReadOnlyList<DriveChild> NoteFiles, bool Complete, int UniqueManifestNoteIds, int ResolvedNotes, int MissingJson, int OrphanJson);
    private sealed record RootResolution(RootCandidate? Selected, IReadOnlyList<RootCandidate> Candidates, string Reason);

    private static CloudRootSelectionScore Score(RootCandidate x) => new(x.Root.Id, x.ManifestFile.Id, x.Complete, x.Manifest.Notes.Count, x.ResolvedNotes, x.Manifest.Generation, x.Manifest.UpdatedAtUtc, x.ManifestFile.ModifiedTimeUtc);
    private static int CompareRootCandidate(RootCandidate x, RootCandidate y) => CloudRootSelectionPolicy.Compare(Score(x), Score(y));

    private async Task<RootResolution?> ResolveCanonicalRootAsync(string accessToken, CancellationToken ct, bool force = false)
    {
        if (!force && _lastRootResolution?.Selected is not null) return _lastRootResolution;
        var roots = (await ListChildrenAsync("appDataFolder", accessToken, ct).ConfigureAwait(false))
            .Where(x => x.Name == "MvSticky" && x.MimeType == "application/vnd.google-apps.folder")
            .OrderBy(x => x.Id, StringComparer.Ordinal).ToList();
        var candidates = new List<RootCandidate>();
        foreach (var root in roots)
        {
            var children = await ListChildrenAsync(root.Id, accessToken, ct).ConfigureAwait(false);
            var notesFolder = children.Where(x => x.Name == "notes" && x.MimeType == "application/vnd.google-apps.folder").OrderBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
            if (notesFolder is null) continue;
            var noteFiles = (await ListChildrenAsync(notesFolder.Id, accessToken, ct).ConfigureAwait(false)).Where(x => x.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var manifestFile in children.Where(x => x.Name == "manifest.json").OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                CloudManifest manifest;
                try { manifest = JsonSerializer.Deserialize<CloudManifest>(await DownloadTextAsync(manifestFile.Id, accessToken, ct).ConfigureAwait(false)) ?? new CloudManifest(); }
                catch { continue; }
                var unique = manifest.Notes.Select(x => x.NoteId).Distinct().Count();
                var byId = noteFiles.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
                var byName = noteFiles.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var resolved = manifest.Notes.Count(entry => (!string.IsNullOrWhiteSpace(entry.DriveFileId) && byId.Contains(entry.DriveFileId)) || byName.Contains(Path.GetFileName(entry.NotePath)));
                var manifestNames = manifest.Notes.Select(x => Path.GetFileName(x.NotePath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var orphan = noteFiles.Count(x => !manifestNames.Contains(x.Name));
                candidates.Add(new RootCandidate(root, manifestFile, manifest, notesFolder.Id,
                    children.FirstOrDefault(x => x.Name == "media" && x.MimeType == "application/vnd.google-apps.folder")?.Id ?? string.Empty,
                    children.FirstOrDefault(x => x.Name == "previews" && x.MimeType == "application/vnd.google-apps.folder")?.Id ?? string.Empty,
                    noteFiles, unique == manifest.Notes.Count && resolved == manifest.Notes.Count, unique, resolved, Math.Max(0, manifest.Notes.Count - resolved), orphan));
            }
        }
        var ordered = candidates.OrderBy(x => x, Comparer<RootCandidate>.Create(CompareRootCandidate)).ToList();
        var selected = ordered.FirstOrDefault();
        _lastRootResolution = new RootResolution(selected, ordered, selected?.Complete == true ? "authoritative-complete-generation" : "fallback-incomplete-diagnostic");
        return _lastRootResolution;
    }

    private async Task<string?> ResolveCanonicalRootIdAsync(string accessToken, CancellationToken ct) => (await ResolveCanonicalRootAsync(accessToken, ct).ConfigureAwait(false))?.Selected?.Root.Id;

    private async Task<string> ResolveOrCreateCanonicalRootIdAsync(string accessToken, CancellationToken ct)
    {
        var existing = await ResolveCanonicalRootIdAsync(accessToken, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(existing)) return existing;
        var existingFolders = (await ListChildrenAsync("appDataFolder", accessToken, ct).ConfigureAwait(false))
            .Where(x => x.Name == "MvSticky" && x.MimeType == "application/vnd.google-apps.folder")
            .OrderBy(x => x.Id, StringComparer.Ordinal).ToList();
        if (existingFolders.Count > 0) return existingFolders[0].Id;
        var created = await EnsureFolderAsync("MvSticky", "appDataFolder", accessToken, ct).ConfigureAwait(false);
        _lastRootResolution = null;
        return created;
    }

    private async Task<string?> FindByNameAsync(string name, string parentId, string? mimeType, string accessToken, CancellationToken ct)
    {
        var q = $"name = '{EscapeQ(name)}' and '{EscapeQ(parentId)}' in parents and trashed = false";
        if (!string.IsNullOrWhiteSpace(mimeType)) q += $" and mimeType = '{EscapeQ(mimeType)}'";
        var url = "https://www.googleapis.com/drive/v3/files?spaces=appDataFolder&pageSize=100&fields=files(id,name,modifiedTime)&q=" + Uri.EscapeDataString(q);
        using var response = await SendWithRetryAsync(() => Authorized(HttpMethod.Get, url, accessToken), ct).ConfigureAwait(false);
        var json = await EnsureDriveSuccessAsync("appDataFolder内のファイル検索", response, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("files").EnumerateArray()
            .Select(x => new
            {
                Id = x.GetProperty("id").GetString() ?? string.Empty,
                Modified = x.TryGetProperty("modifiedTime", out var m) && DateTime.TryParse(m.GetString(), out var dt) ? dt.ToUniversalTime() : DateTime.MinValue
            })
            .OrderByDescending(x => x.Modified)
            .ThenBy(x => x.Id, StringComparer.Ordinal)
            .Select(x => x.Id)
            .FirstOrDefault();
    }

    private async Task MoveByNameAsync(string name, string oldParentId, string newParentId, string? mimeType, string accessToken, CancellationToken ct)
    {
        var id = await FindByNameAsync(name, oldParentId, mimeType, accessToken, ct).ConfigureAwait(false);
        if (id is null) return;
        await MoveFileAsync(id, oldParentId, newParentId, accessToken, ct).ConfigureAwait(false);
    }

    private async Task MoveFileAsync(string id, string oldParentId, string newParentId, string accessToken, CancellationToken ct)
    {
        var url = $"https://www.googleapis.com/drive/v3/files/{id}?addParents={Uri.EscapeDataString(newParentId)}&removeParents={Uri.EscapeDataString(oldParentId)}&fields=id,parents";
        using var response = await SendWithRetryAsync(() =>
        {
            var request = Authorized(HttpMethod.Patch, url, accessToken);
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            return request;
        }, ct).ConfigureAwait(false);
        await EnsureDriveSuccessAsync("Google Driveゴミ箱フォルダへの移動", response, ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<CloudTrashNoteInfo>> ListTrashInternalAsync(string rootId, string accessToken, CancellationToken ct)
    {
        var trashRootId = await FindByNameAsync("trash", rootId, "application/vnd.google-apps.folder", accessToken, ct).ConfigureAwait(false);
        if (trashRootId is null) return Array.Empty<CloudTrashNoteInfo>();
        var result = new List<CloudTrashNoteInfo>();
        foreach (var folder in (await ListChildrenAsync(trashRootId, accessToken, ct).ConfigureAwait(false)).Where(x => x.MimeType == "application/vnd.google-apps.folder"))
        {
            ct.ThrowIfCancellationRequested();
            CloudTrashMetadata? metadata = null;
            try
            {
                var metadataId = await FindByNameAsync("_trash.json", folder.Id, null, accessToken, ct).ConfigureAwait(false);
                if (metadataId is not null) metadata = JsonSerializer.Deserialize<CloudTrashMetadata>(await DownloadTextAsync(metadataId, accessToken, ct).ConfigureAwait(false));
            }
            catch { }
            var noteId = metadata?.NoteId ?? (Guid.TryParse(folder.Name, out var parsed) ? parsed : Guid.Empty);
            if (noteId == Guid.Empty) continue;
            var deletedAt = metadata is not null && metadata.DeletedAtUtc > DateTime.MinValue
                ? metadata.DeletedAtUtc
                : folder.ModifiedTimeUtc ?? DateTime.UtcNow;
            var purgeAfter = metadata is not null && metadata.PurgeAfterUtc > deletedAt
                ? metadata.PurgeAfterUtc
                : deletedAt.AddDays(30);
            var stats = await GetTreeStatsAsync(folder.Id, accessToken, ct).ConfigureAwait(false);
            result.Add(new CloudTrashNoteInfo
            {
                NoteId = noteId,
                Title = string.IsNullOrWhiteSpace(metadata?.Title) ? "（無題）" : metadata!.Title,
                DeletedAtUtc = deletedAt,
                PurgeAfterUtc = purgeAfter,
                SizeBytes = stats.SizeBytes,
                FileCount = stats.FileCount,
                TrashFolderId = folder.Id
            });
        }
        return result.OrderByDescending(x => x.DeletedAtUtc).ToList();
    }

    private async Task<(long SizeBytes, int FileCount)> GetTreeStatsAsync(string folderId, string accessToken, CancellationToken ct)
    {
        long bytes = 0;
        var files = 0;
        var pending = new Queue<string>();
        pending.Enqueue(folderId);
        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var child in await ListChildrenAsync(pending.Dequeue(), accessToken, ct).ConfigureAwait(false))
            {
                if (child.MimeType == "application/vnd.google-apps.folder") pending.Enqueue(child.Id);
                else { bytes += Math.Max(0, child.Size); files++; }
            }
        }
        return (bytes, files);
    }

    private async Task<int> PurgeExpiredTrashInternalAsync(string rootId, string accessToken, CancellationToken ct)
    {
        var expired = (await ListTrashInternalAsync(rootId, accessToken, ct).ConfigureAwait(false)).Where(x => x.PurgeAfterUtc <= DateTime.UtcNow).ToList();
        foreach (var item in expired)
        {
            ct.ThrowIfCancellationRequested();
            await DeleteByIdAsync(item.TrashFolderId, accessToken, ct).ConfigureAwait(false);
        }
        return expired.Count;
    }

    private async Task DeleteByIdAsync(string id, string accessToken, CancellationToken ct)
    {
        using var response = await SendWithRetryAsync(() => Authorized(HttpMethod.Delete, "https://www.googleapis.com/drive/v3/files/" + id, accessToken), ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return;
        await EnsureDriveSuccessAsync("Google Driveファイル削除", response, ct).ConfigureAwait(false);
    }

    private async Task DeleteByNameAsync(string name, string parentId, string accessToken, CancellationToken ct)
    {
        var id = await FindByNameAsync(name, parentId, null, accessToken, ct).ConfigureAwait(false);
        if (id is null) return;

        using var response = await SendWithRetryAsync(
            () => Authorized(HttpMethod.Delete, "https://www.googleapis.com/drive/v3/files/" + id, accessToken),
            ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return;
        await EnsureDriveSuccessAsync("appDataFolder内の一時ファイル削除", response, ct).ConfigureAwait(false);
    }



    private sealed record DriveChild(string Id, string Name, string MimeType, long Size, DateTime? ModifiedTimeUtc, string Md5Checksum);

    private async Task<IReadOnlyList<DriveChild>> ListChildrenAsync(string parentId, string accessToken, CancellationToken ct)
    {
        var q = $"'{EscapeQ(parentId)}' in parents and trashed = false";
        var url = "https://www.googleapis.com/drive/v3/files?spaces=appDataFolder&pageSize=1000&fields=files(id,name,mimeType,size,modifiedTime,md5Checksum)&q=" + Uri.EscapeDataString(q);
        using var response = await SendWithRetryAsync(() => Authorized(HttpMethod.Get, url, accessToken), ct).ConfigureAwait(false);
        var json = await EnsureDriveSuccessAsync("appDataFolder内の一覧取得", response, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("files").EnumerateArray().Select(x => new DriveChild(
            x.GetProperty("id").GetString() ?? string.Empty,
            x.GetProperty("name").GetString() ?? string.Empty,
            x.TryGetProperty("mimeType", out var mt) ? mt.GetString() ?? string.Empty : string.Empty,
            x.TryGetProperty("size", out var sz) && long.TryParse(sz.GetString(), out var n) ? n : 0,
            x.TryGetProperty("modifiedTime", out var modified) && DateTime.TryParse(modified.GetString(), out var dt) ? dt.ToUniversalTime() : null,
            x.TryGetProperty("md5Checksum", out var md5) ? md5.GetString() ?? string.Empty : string.Empty)).ToList();
    }

    private async Task<string> DownloadTextAsync(string fileId, string accessToken, CancellationToken ct)
    {
        using var response = await SendWithRetryAsync(() => Authorized(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{fileId}?alt=media", accessToken), ct).ConfigureAwait(false);
        return await EnsureDriveSuccessAsync("Google Driveファイルの取得", response, ct).ConfigureAwait(false);
    }

    private async Task DeleteChildFolderAsync(string name, string parentId, string accessToken, CancellationToken ct)
    {
        var id = await FindByNameAsync(name, parentId, "application/vnd.google-apps.folder", accessToken, ct).ConfigureAwait(false);
        if (id is null) return;
        using var response = await SendWithRetryAsync(() => Authorized(HttpMethod.Delete, "https://www.googleapis.com/drive/v3/files/" + id, accessToken), ct).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.NotFound)
            await EnsureDriveSuccessAsync("Google Driveフォルダ削除", response, ct).ConfigureAwait(false);
    }

    private async Task RemoveFromManifestAsync(Guid noteId, string rootId, string accessToken, CancellationToken ct)
    {
        var manifestId = await FindByNameAsync("manifest.json", rootId, null, accessToken, ct).ConfigureAwait(false);
        if (manifestId is null) return;
        var json = await DownloadTextAsync(manifestId, accessToken, ct).ConfigureAwait(false);
        var manifest = JsonSerializer.Deserialize<CloudManifest>(json) ?? new CloudManifest();
        var updated = new CloudManifest
        {
            SchemaVersion = Math.Max(2, manifest.SchemaVersion),
            Generation = CloudManifestRevision.Next(),
            RevisionId = Guid.NewGuid().ToString("N"),
            UpdatedAtUtc = DateTime.UtcNow,
            Notes = manifest.Notes.Where(x => x.NoteId != noteId).ToList()
        };
        await UpsertBytesAsync("manifest.json", rootId, "application/json", JsonSerializer.SerializeToUtf8Bytes(updated, new JsonSerializerOptions { WriteIndented = true }), accessToken, ct).ConfigureAwait(false);
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private async Task<HttpResponseMessage> SendWithRetryAsync(Func<HttpRequestMessage> requestFactory, CancellationToken ct)
    {
        const int maxAttempts = 4;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            using var request = requestFactory();
            var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Unauthorized)
                return response;

            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var retryable = IsRetryable(response.StatusCode, body);
            if (!retryable || attempt == maxAttempts)
            {
                return CloneResponse(response, body);
            }

            var delay = GetRetryDelay(response, attempt);
            response.Dispose();
            await _delayAsync(delay, ct).ConfigureAwait(false);
        }

        throw new InvalidOperationException("Google Driveへの接続に失敗しました。");
    }

    internal static bool IsRetryable(HttpStatusCode statusCode, string? responseBody)
    {
        if (statusCode == HttpStatusCode.TooManyRequests) return true;
        if (statusCode is HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout) return true;
        return GoogleDriveDiagnostics.IsRateLimit(statusCode, responseBody);
    }

    private static TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
    {
        if (response.Headers.RetryAfter?.Delta is { } delta && delta > TimeSpan.Zero)
            return delta;
        if (response.Headers.RetryAfter?.Date is { } date)
        {
            var remaining = date - DateTimeOffset.UtcNow;
            if (remaining > TimeSpan.Zero) return remaining;
        }
        return TimeSpan.FromSeconds(Math.Pow(2, attempt));
    }

    private static HttpResponseMessage CloneResponse(HttpResponseMessage source, string body)
    {
        var clone = new HttpResponseMessage(source.StatusCode)
        {
            ReasonPhrase = source.ReasonPhrase,
            RequestMessage = source.RequestMessage,
            Content = new StringContent(body, Encoding.UTF8, source.Content?.Headers.ContentType?.MediaType ?? "application/json")
        };
        foreach (var header in source.Headers)
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        source.Dispose();
        return clone;
    }

    private static async Task<string> EnsureDriveSuccessAsync(
        string operation,
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var body = response.Content is null
            ? string.Empty
            : await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw GoogleDriveDiagnostics.CreateException(
                operation,
                response.StatusCode,
                response.ReasonPhrase,
                body);
        }
        return body;
    }

    private static string EscapeQ(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("'", "\\'", StringComparison.Ordinal);
}
