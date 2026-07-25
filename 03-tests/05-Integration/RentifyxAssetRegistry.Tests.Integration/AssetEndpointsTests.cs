using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using RentifyxAssetRegistry.Application.Features.Assets;
using RentifyxAssetRegistry.Domain.Enums;
using RentifyxAssetRegistry.Tests.Integration.Extensions;
using Xunit;

namespace RentifyxAssetRegistry.Tests.Integration;

public sealed class AssetEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AssetEndpointsTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static object BuildCreateBody() => new
    {
        Title = "Excavator CAT 320",
        Description = "Heavy duty excavator available for rent.",
        Price = 1000m,
        CategoryId = Guid.NewGuid(),
        IdempotencyKey = Guid.NewGuid().ToString()
    };

    private async Task<CreateAssetResponse> CreateAssetAsync(Guid ownerId)
    {
        HttpResponseMessage response = await _client.WithTestAuth(ownerId)
            .PostAsJsonAsync("/api/v1/assets", BuildCreateBody());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreateAssetResponse>())!;
    }

    [Fact]
    public async Task CreateAsset_ValidRequest_Returns201WithLocation()
    {
        HttpResponseMessage response = await _client.WithTestAuth(Guid.NewGuid())
            .PostAsJsonAsync("/api/v1/assets", BuildCreateBody());

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        CreateAssetResponse? body = await response.Content.ReadFromJsonAsync<CreateAssetResponse>();
        body!.Status.Should().Be(AssetStatus.Draft);
    }

    [Fact]
    public async Task CreateAsset_NoToken_Returns401()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/v1/assets", BuildCreateBody());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateAsset_SuspendedOwner_Returns403()
    {
        Guid ownerId = Guid.NewGuid();
        _factory.OwnerStatusValidator.MarkSuspended(ownerId);

        HttpResponseMessage response = await _client.WithTestAuth(ownerId)
            .PostAsJsonAsync("/api/v1/assets", BuildCreateBody());

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateAsset_BlankTitle_Returns422()
    {
        var invalidRequest = new
        {
            Title = "",
            Description = "Heavy duty excavator available for rent.",
            Price = 1000m,
            CategoryId = Guid.NewGuid(),
            IdempotencyKey = Guid.NewGuid().ToString()
        };

        HttpResponseMessage response = await _client.WithTestAuth(Guid.NewGuid())
            .PostAsJsonAsync("/api/v1/assets", invalidRequest);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task GetAssetById_ExistingAsset_Returns200()
    {
        Guid ownerId = Guid.NewGuid();
        CreateAssetResponse created = await CreateAssetAsync(ownerId);

        HttpResponseMessage response = await _client.WithTestAuth(ownerId)
            .GetAsync($"/api/v1/assets/{created.AssetId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        GetAssetByIdResponse? body = await response.Content.ReadFromJsonAsync<GetAssetByIdResponse>();
        body!.Id.Should().Be(created.AssetId);
    }

    [Fact]
    public async Task GetAssetById_DraftAsset_OtherCaller_Returns403()
    {
        CreateAssetResponse created = await CreateAssetAsync(Guid.NewGuid());

        HttpResponseMessage response = await _client.WithTestAuth(Guid.NewGuid())
            .GetAsync($"/api/v1/assets/{created.AssetId}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetAssetById_DraftAsset_Admin_Returns200()
    {
        CreateAssetResponse created = await CreateAssetAsync(Guid.NewGuid());

        HttpResponseMessage response = await _client.WithTestAuth(Guid.NewGuid(), "Admin")
            .GetAsync($"/api/v1/assets/{created.AssetId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetAssetById_MissingAsset_Returns404()
    {
        HttpResponseMessage response = await _client.WithTestAuth(Guid.NewGuid())
            .GetAsync($"/api/v1/assets/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RequestMediaUpload_ValidRequest_ReturnsPresignedUrl()
    {
        Guid ownerId = Guid.NewGuid();
        CreateAssetResponse created = await CreateAssetAsync(ownerId);

        var body = new { MimeType = "image/png", SizeBytes = 1024L };

        HttpResponseMessage response = await _client.WithTestAuth(ownerId)
            .PostAsJsonAsync($"/api/v1/assets/{created.AssetId}/media/upload-request", body);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        RequestMediaUploadResponse? result = await response.Content.ReadFromJsonAsync<RequestMediaUploadResponse>();
        result!.S3Key.Should().Contain(created.AssetId.ToString());
    }

    [Fact]
    public async Task ConfirmMediaUpload_ValidRequest_ReturnsConfirmation()
    {
        Guid ownerId = Guid.NewGuid();
        CreateAssetResponse created = await CreateAssetAsync(ownerId);

        var uploadBody = new { MimeType = "image/png", SizeBytes = 1024L };
        HttpResponseMessage uploadResponse = await _client.WithTestAuth(ownerId)
            .PostAsJsonAsync($"/api/v1/assets/{created.AssetId}/media/upload-request", uploadBody);
        RequestMediaUploadResponse uploadResult = (await uploadResponse.Content.ReadFromJsonAsync<RequestMediaUploadResponse>())!;

        var confirmBody = new { S3Key = uploadResult.S3Key, MimeType = "image/png", SizeBytes = 1024L };
        HttpResponseMessage response = await _client.WithTestAuth(ownerId)
            .PostAsJsonAsync($"/api/v1/assets/{created.AssetId}/media/confirm", confirmBody);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SubmitForModerationThenAdminReview_ApprovedFlow_TransitionsAssetToActiveAndAppearsInSearch()
    {
        Guid ownerId = Guid.NewGuid();
        CreateAssetResponse created = await CreateAssetAsync(ownerId);

        HttpResponseMessage submitResponse = await _client.WithTestAuth(ownerId)
            .PostAsJsonAsync($"/api/v1/assets/{created.AssetId}/submit-for-moderation", (object?)null);
        submitResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage reviewResponse = await _client.WithTestAuth(Guid.NewGuid(), "Admin")
            .PostAsJsonAsync($"/api/v1/assets/{created.AssetId}/admin-review", new { Approve = true, Reason = (string?)null });
        reviewResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        AssetModerationResponse? reviewBody = await reviewResponse.Content.ReadFromJsonAsync<AssetModerationResponse>();
        reviewBody!.Status.Should().Be(AssetStatus.Active);

        HttpResponseMessage searchResponse = await _client.GetAsync("/api/v1/assets?pageSize=10");
        searchResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        SearchAssetsResponse? searchBody = await searchResponse.Content.ReadFromJsonAsync<SearchAssetsResponse>();
        searchBody!.Items.Should().Contain(i => i.Id == created.AssetId);
    }

    [Fact]
    public async Task AdminReviewAsset_NonAdminToken_Returns403()
    {
        Guid ownerId = Guid.NewGuid();
        CreateAssetResponse created = await CreateAssetAsync(ownerId);

        HttpResponseMessage response = await _client.WithTestAuth(ownerId)
            .PostAsJsonAsync($"/api/v1/assets/{created.AssetId}/admin-review", new { Approve = true, Reason = (string?)null });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
