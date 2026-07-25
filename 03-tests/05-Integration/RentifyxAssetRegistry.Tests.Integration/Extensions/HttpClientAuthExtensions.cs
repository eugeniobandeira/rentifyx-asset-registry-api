using RentifyxAssetRegistry.Tests.Integration.Auth;

namespace RentifyxAssetRegistry.Tests.Integration.Extensions;

internal static class HttpClientAuthExtensions
{
    /// <summary>
    /// Attaches the test-only auth headers <see cref="TestAuthHandler"/> reads, so the request
    /// authenticates as the given caller without a real signed JWT.
    /// </summary>
    internal static HttpClient WithTestAuth(this HttpClient client, Guid sub, string role = "Owner")
    {
        client.DefaultRequestHeaders.Remove(TestAuthHandler.SubHeader);
        client.DefaultRequestHeaders.Remove(TestAuthHandler.RoleHeader);
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubHeader, sub.ToString());
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        return client;
    }
}
