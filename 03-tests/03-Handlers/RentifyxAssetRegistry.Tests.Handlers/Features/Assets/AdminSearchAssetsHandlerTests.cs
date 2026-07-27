using ErrorOr;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RentifyxAssetRegistry.Application.Features.Assets;
using RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminSearch;
using RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminSearch.Request;
using RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminSearch.Validator;
using RentifyxAssetRegistry.Domain.Common;
using RentifyxAssetRegistry.Domain.Entities;
using RentifyxAssetRegistry.Domain.Enums;
using RentifyxAssetRegistry.Domain.Filters.Assets;
using RentifyxAssetRegistry.Domain.Interfaces.Asset;
using RentifyxAssetRegistry.Domain.ValueObjects;
using Xunit;

namespace RentifyxAssetRegistry.Tests.Handlers.Features.Assets;

public sealed class AdminSearchAssetsHandlerTests
{
    private static AssetEntity BuildAsset() => AssetEntity.Create(
        Guid.NewGuid(),
        AssetTitle.Create("Excavator CAT 320"),
        AssetDescription.Create("Heavy duty excavator available for rent."),
        Money.Create(1000m),
        Guid.NewGuid(),
        Guid.NewGuid().ToString());

    private static AdminSearchAssetsHandler BuildHandler(Mock<IAssetRepository> repository)
        => new(repository.Object, new AdminSearchAssetsValidator(), NullLogger<AdminSearchAssetsHandler>.Instance);

    [Fact]
    public async Task HandleAsync_ValidRequest_ReturnsMappedItemsIncludingOwnerId()
    {
        AssetEntity asset = BuildAsset();
        Mock<IAssetRepository> repository = new();
        repository.Setup(r => r.SearchAsync(It.IsAny<AssetSearchFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CursorPagedResult<AssetEntity>([asset], "next-token"));

        AdminSearchAssetsHandler handler = BuildHandler(repository);

        ErrorOr<AdminSearchAssetsResponse> result = await handler.HandleAsync(
            new AdminSearchAssetsRequest(PageSize: 10, Status: AssetStatus.PendingModeration));

        result.IsError.Should().BeFalse();
        result.Value.Items.Should().ContainSingle(i => i.Id == asset.Id && i.OwnerId == asset.OwnerId);
        result.Value.NextPageToken.Should().Be("next-token");
    }

    [Theory]
    [InlineData(AssetStatus.PendingModeration)]
    [InlineData(AssetStatus.Draft)]
    [InlineData(AssetStatus.Archived)]
    [InlineData(AssetStatus.Suspended)]
    public async Task HandleAsync_PassesCallerSuppliedStatusToRepository_NotHardcoded(AssetStatus status)
    {
        Mock<IAssetRepository> repository = new();
        repository.Setup(r => r.SearchAsync(It.IsAny<AssetSearchFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CursorPagedResult<AssetEntity>([], null));

        AdminSearchAssetsHandler handler = BuildHandler(repository);

        await handler.HandleAsync(new AdminSearchAssetsRequest(PageSize: 10, Status: status));

        repository.Verify(r => r.SearchAsync(
            It.Is<AssetSearchFilter>(f => f.Status == status),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_BlankKeyword_PassesNullKeywordToRepository()
    {
        Mock<IAssetRepository> repository = new();
        repository.Setup(r => r.SearchAsync(It.IsAny<AssetSearchFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CursorPagedResult<AssetEntity>([], null));

        AdminSearchAssetsHandler handler = BuildHandler(repository);

        await handler.HandleAsync(new AdminSearchAssetsRequest(PageSize: 10, Status: AssetStatus.PendingModeration, Keyword: "   "));

        repository.Verify(r => r.SearchAsync(
            It.Is<AssetSearchFilter>(f => f.Keyword == null),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_InvalidRequest_ReturnsValidationErrorsWithoutTouchingRepository()
    {
        Mock<IAssetRepository> repository = new();
        AdminSearchAssetsHandler handler = BuildHandler(repository);

        ErrorOr<AdminSearchAssetsResponse> result = await handler.HandleAsync(
            new AdminSearchAssetsRequest(PageSize: 0, Status: AssetStatus.PendingModeration, MinPrice: 100m, MaxPrice: 50m));

        result.IsError.Should().BeTrue();
        repository.Verify(r => r.SearchAsync(It.IsAny<AssetSearchFilter>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_NoMatches_ReturnsEmptyItemsWithNullToken()
    {
        Mock<IAssetRepository> repository = new();
        repository.Setup(r => r.SearchAsync(It.IsAny<AssetSearchFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CursorPagedResult<AssetEntity>([], null));

        AdminSearchAssetsHandler handler = BuildHandler(repository);

        ErrorOr<AdminSearchAssetsResponse> result = await handler.HandleAsync(
            new AdminSearchAssetsRequest(PageSize: 10, Status: AssetStatus.PendingModeration));

        result.IsError.Should().BeFalse();
        result.Value.Items.Should().BeEmpty();
        result.Value.NextPageToken.Should().BeNull();
    }
}
