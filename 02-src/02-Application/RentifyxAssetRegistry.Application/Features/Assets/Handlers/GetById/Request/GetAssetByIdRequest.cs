namespace RentifyxAssetRegistry.Application.Features.Assets.Handlers.GetById.Request;

public sealed record GetAssetByIdRequest(Guid AssetId, Guid CallerId, bool IsCallerAdmin);
