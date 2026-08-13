using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MvSticky.Cloud;

public sealed class CloudAccountProfile
{
    public string AccountId { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string PictureUrl { get; init; } = string.Empty;
    public DateTime LastUsedAtUtc { get; init; }
}

public interface ICloudAccountSessionService
{
    Task<CloudAccountProfile?> GetActiveAccountProfileAsync(CancellationToken cancellationToken);
    Task<CloudAccountProfile?> SelectAccountAsync(CancellationToken cancellationToken);
    IReadOnlyList<CloudAccountProfile> GetKnownAccountProfiles();
}
