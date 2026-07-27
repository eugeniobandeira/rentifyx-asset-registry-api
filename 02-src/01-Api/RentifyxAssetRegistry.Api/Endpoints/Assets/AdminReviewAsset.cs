using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using RentifyxAssetRegistry.Api.Abstract;
using RentifyxAssetRegistry.Api.Extensions;
using RentifyxAssetRegistry.Application.Common.Handler;
using RentifyxAssetRegistry.Application.Features.Assets;
using RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminReviewAsset.Request;

namespace RentifyxAssetRegistry.Api.Endpoints.Assets;

/// <summary>
/// Admin override for a <c>PendingModeration</c> asset: approve straight to <c>Active</c>, or
/// reject to <c>Archived</c> (terminal - matches the same reject-archives behavior as the
/// automated moderation verdict path, ADR-AR-008/G-003), bypassing the automated moderation
/// verdict from <c>rentifyx-ai-services</c>.
/// </summary>
internal sealed class AdminReviewAsset : IEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/assets/{id:guid}/admin-review", HandleAsync)
           .WithName("AdminReviewAsset")
           .WithSummary("Admin approve/reject a pending asset")
           .WithDescription(
               "Admin override for a PendingModeration asset: approve or reject. The asset must " +
               "currently be in PendingModeration status - calling this on a Draft, Active, " +
               "Suspended, or Archived asset fails. Requires the Admin role. " +
               "approve=true transitions the asset to Active; " +
               "approve=false transitions it to Archived (terminal) and reason should explain why.")
           .WithTags(Tags.ASSETS)
           .RequireAuthorization("AdminOnly")
           .AddOpenApiOperationTransformer(static (operation, _, _) =>
           {
               if (operation.RequestBody is OpenApiRequestBody { Content: not null } requestBody &&
                   requestBody.Content.TryGetValue("application/json", out var mediaType))
               {
                   mediaType.Example = new JsonObject
                   {
                       ["approve"] = true,
                       ["reason"] = "Meets listing guidelines; photos are clear and description accurate."
                   };
               }

               return Task.CompletedTask;
           });
    }

    /// <summary>Handles the admin-review request and maps the result to 200 or a problem response.</summary>
    private static async Task<IResult> HandleAsync(
        Guid id,
        AdminReviewAssetBody body,
        IHandler<AdminReviewAssetRequest, AssetModerationResponse> handler,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        // IsAdmin is always true here - the "AdminOnly" policy already rejected non-admins
        // before this delegate runs.
        AdminReviewAssetRequest request = new(id, body.Approve, IsAdmin: true, body.Reason);

        var result = await handler.HandleAsync(request, cancellationToken);

        return result.ToResult(httpContext);
    }

    /// <summary>
    /// Request body for <see cref="AdminReviewAsset"/>: the approve/reject verdict and an
    /// optional human-readable reason. Admin privilege is enforced by the route's policy, not
    /// asserted in the body.
    /// </summary>
    private sealed record AdminReviewAssetBody(
        bool Approve,
        string? Reason = null
    );
}
