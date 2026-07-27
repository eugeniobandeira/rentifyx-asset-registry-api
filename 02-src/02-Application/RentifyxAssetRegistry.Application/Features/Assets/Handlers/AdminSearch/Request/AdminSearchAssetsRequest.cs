using RentifyxAssetRegistry.Domain.Enums;

namespace RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminSearch.Request;

/// <summary>
/// Admin-only counterpart to <see cref="Search.Request.SearchAssetsRequest"/>: <see cref="Status"/>
/// is caller-supplied instead of hardcoded to <see cref="AssetStatus.Active"/>, so an admin can list
/// assets in any status (e.g. PendingModeration for a review queue, Archived for audit).
/// </summary>
public sealed record AdminSearchAssetsRequest(
    int PageSize,
    AssetStatus Status,
    string? NextPageToken = null,
    Guid? CategoryId = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    string? Keyword = null
);
