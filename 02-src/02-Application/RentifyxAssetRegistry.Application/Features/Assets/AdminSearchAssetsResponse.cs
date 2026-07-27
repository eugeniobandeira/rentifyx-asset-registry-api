using RentifyxAssetRegistry.Domain.Enums;

namespace RentifyxAssetRegistry.Application.Features.Assets;

public sealed record AdminSearchAssetsResponse(
    IReadOnlyCollection<AdminAssetSummaryResponse> Items,
    string? NextPageToken
);

/// <summary>
/// Same fields as <see cref="AssetSummaryResponse"/> plus <see cref="OwnerId"/> and
/// <see cref="CreatedAt"/> - an admin reviewing a non-Active asset needs to know who owns it and
/// when it was created, unlike the public search summary.
/// </summary>
public sealed record AdminAssetSummaryResponse(
    Guid Id,
    string Title,
    decimal Price,
    Guid CategoryId,
    Guid OwnerId,
    AssetStatus Status,
    DateTime CreatedAt
);
