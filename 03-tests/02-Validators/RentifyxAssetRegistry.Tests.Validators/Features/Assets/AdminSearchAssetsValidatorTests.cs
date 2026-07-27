using FluentAssertions;
using FluentValidation.Results;
using RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminSearch.Request;
using RentifyxAssetRegistry.Application.Features.Assets.Handlers.AdminSearch.Validator;
using RentifyxAssetRegistry.Domain.Enums;
using Xunit;

namespace RentifyxAssetRegistry.Tests.Validators.Features.Assets;

public sealed class AdminSearchAssetsValidatorTests
{
    private readonly AdminSearchAssetsValidator _validator = new();

    private static AdminSearchAssetsRequest ValidRequest() => new(PageSize: 10, Status: AssetStatus.PendingModeration);

    [Fact]
    public void Validate_ValidRequest_ShouldPass()
    {
        ValidationResult result = _validator.Validate(ValidRequest());

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(AssetStatus.Draft)]
    [InlineData(AssetStatus.PendingModeration)]
    [InlineData(AssetStatus.Active)]
    [InlineData(AssetStatus.Suspended)]
    [InlineData(AssetStatus.Archived)]
    public void Validate_AnyRealStatus_ShouldPass(AssetStatus status)
    {
        AdminSearchAssetsRequest request = ValidRequest() with { Status = status };

        ValidationResult result = _validator.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_UndefinedStatus_ShouldFail()
    {
        AdminSearchAssetsRequest request = ValidRequest() with { Status = (AssetStatus)999 };

        ValidationResult result = _validator.Validate(request);

        result.IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(31)]
    public void Validate_PageSizeOutOfBounds_ShouldFail(int pageSize)
    {
        AdminSearchAssetsRequest request = ValidRequest() with { PageSize = pageSize };

        ValidationResult result = _validator.Validate(request);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_MinPriceGreaterThanMaxPrice_ShouldFail()
    {
        AdminSearchAssetsRequest request = ValidRequest() with { MinPrice = 100m, MaxPrice = 50m };

        ValidationResult result = _validator.Validate(request);

        result.IsValid.Should().BeFalse();
    }
}
