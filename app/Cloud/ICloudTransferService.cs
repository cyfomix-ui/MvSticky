using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MvSticky.Cloud;

public interface ICloudTransferService
{
    string ProviderName { get; }
    bool IsAuthenticated { get; }
    Task<CloudAccountInfo?> GetAccountAsync(CancellationToken cancellationToken);
    Task AuthenticateAsync(CancellationToken cancellationToken);
    Task<CloudTransferResult> TransferNoteAsync(CloudTransferPackage package, IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken);
    Task<IReadOnlyList<CloudManagedNoteInfo>> ListManagedNotesAsync(CancellationToken cancellationToken);
    Task<CloudNoteDocument?> GetManagedNoteDocumentAsync(Guid noteId, CancellationToken cancellationToken);
    Task<byte[]?> GetManagedPreviewAsync(Guid noteId, CancellationToken cancellationToken);
    Task<byte[]?> GetManagedMediaAsync(Guid noteId, string relativePath, CancellationToken cancellationToken);
    Task<IReadOnlyList<CloudConnectionInfo>> ListConnectionsAsync(CancellationToken cancellationToken);
    Task<CloudDriveQuotaInfo?> GetDriveQuotaAsync(CancellationToken cancellationToken);
    Task<string> GetDriveDiagnosticsAsync(CancellationToken cancellationToken);
    Task<CloudTransferResult> RestoreOrphanNoteToManifestAsync(Guid noteId, IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken);
    Task<CloudTransferResult> RestoreAllOrphanNotesToManifestAsync(IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken);
    Task<CloudTransferResult> RepairManifestConsistencyAsync(IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken);
    Task<CloudTransferResult> DeleteManagedNoteAsync(Guid noteId, IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken);
    Task<IReadOnlyList<CloudTrashNoteInfo>> ListTrashAsync(CancellationToken cancellationToken);
    Task<CloudTransferResult> PermanentlyDeleteTrashNoteAsync(Guid noteId, IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken);
    Task<int> PurgeExpiredTrashAsync(CancellationToken cancellationToken);
    Task<CloudTransferResult> DeleteManagedMediaAsync(Guid noteId, string relativePath, string expectedFileId, IProgress<CloudTransferProgress>? progress, CancellationToken cancellationToken);
    Task LogoutAsync(CancellationToken cancellationToken);
}
