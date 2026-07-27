using ErrorOr;
using FluentValidation;
using Microsoft.Extensions.Logging;
using RentifyxAssetRegistry.Application.Common.Handler;
using RentifyxAssetRegistry.Application.Extensions;
using RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminSearch.Request;
using RentifyxAssetRegistry.Application.Features.Assets.Mapper;
using RentifyxAssetRegistry.Domain.Common;
using RentifyxAssetRegistry.Domain.Constants;
using RentifyxAssetRegistry.Domain.Entities;
using RentifyxAssetRegistry.Domain.Filters.Assets;
using RentifyxAssetRegistry.Domain.Interfaces.Asset;
using RentifyxAssetRegistry.Infrastructure.Persistence.Exceptions;

namespace RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminSearch;

/// <summary>
/// Admin-only counterpart to <see cref="Search.SearchAssetsHandler"/>: reuses the same
/// <see cref="IAssetRepository.SearchAsync"/>/<see cref="AssetSearchFilter"/> path, just with a
/// caller-supplied <c>Status</c> instead of a hardcoded <c>Active</c>. Closes the gap where no
/// endpoint could list PendingModeration assets for review (frontend could only look up an asset
/// it already had the id for).
/// </summary>
public sealed class AdminSearchAssetsHandler(
    IAssetRepository repository,
    IValidator<AdminSearchAssetsRequest> validator,
    ILogger<AdminSearchAssetsHandler> logger) : IHandler<AdminSearchAssetsRequest, AdminSearchAssetsResponse>
{
    public async Task<ErrorOr<AdminSearchAssetsResponse>> HandleAsync(
        AdminSearchAssetsRequest request,
        CancellationToken ct = default)
    {
        logger.LogDebug("Admin searching assets. Payload={@Payload}", request);

        List<Error>? errors = await validator.ValidateToErrorsAsync(request, ct);
        if (errors is not null)
            return errors;

        string? keyword = string.IsNullOrWhiteSpace(request.Keyword) ? null : request.Keyword;
        string? nextPageToken = string.IsNullOrWhiteSpace(request.NextPageToken) ? null : request.NextPageToken;

        AssetSearchFilter filter = new(
            request.PageSize,
            request.Status,
            nextPageToken,
            request.CategoryId,
            request.MinPrice,
            request.MaxPrice,
            keyword);

        CursorPagedResult<AssetEntity> result;

        try
        {
            result = await repository.SearchAsync(filter, ct);
        }
        catch (InvalidPageTokenException ex)
        {
            logger.LogDebug(ex, "Rejected admin search request with an invalid page token.");
            return Error.Validation(AssetErrorCodes.InvalidPageToken, ex.Message);
        }

        logger.LogDebug("Found {Count} assets with status {Status}.", result.Items.Count, request.Status);

        return AssetMapper.ToAdminSearchAssetsResponse(result);
    }
}
