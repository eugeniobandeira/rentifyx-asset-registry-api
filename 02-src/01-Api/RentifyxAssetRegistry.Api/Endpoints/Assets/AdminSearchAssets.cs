using RentifyxAssetRegistry.Api.Abstract;
using RentifyxAssetRegistry.Api.Extensions;
using RentifyxAssetRegistry.Application.Common.Handler;
using RentifyxAssetRegistry.Application.Features.Assets;
using RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminSearch.Request;
using RentifyxAssetRegistry.Domain.Enums;

namespace RentifyxAssetRegistry.Api.Endpoints.Assets;

/// <summary>
/// Admin-only counterpart to <see cref="SearchAssets"/>: lists assets in any status (not just
/// Active), e.g. PendingModeration for a review queue or Archived for audit. Closes the gap where
/// an admin had no way to discover assets awaiting review other than already knowing their id.
/// </summary>
internal sealed class AdminSearchAssets : IEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/assets/admin-search", HandleAsync)
           .WithName("AdminSearchAssets")
           .WithSummary("Admin search assets by status")
           .WithDescription(
               "Searches assets by status (any AssetStatus, not just Active), optionally filtered " +
               "by category, price range and keyword, cursor-paginated. Requires the Admin role. " +
               "pageSize must be between 1 and 30.")
           .WithTags(Tags.ASSETS)
           .RequireAuthorization("AdminOnly")
           .Produces<AdminSearchAssetsResponse>(StatusCodes.Status200OK);
    }

    /// <summary>Handles the admin-search-assets request and maps the result to 200 or a problem response.</summary>
    private static async Task<IResult> HandleAsync(
        int pageSize,
        AssetStatus status,
        string? nextPageToken,
        Guid? categoryId,
        decimal? minPrice,
        decimal? maxPrice,
        string? keyword,
        IHandler<AdminSearchAssetsRequest, AdminSearchAssetsResponse> handler,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        AdminSearchAssetsRequest request = new(pageSize, status, nextPageToken, categoryId, minPrice, maxPrice, keyword);

        var result = await handler.HandleAsync(request, cancellationToken);

        return result.ToResult(httpContext);
    }
}
