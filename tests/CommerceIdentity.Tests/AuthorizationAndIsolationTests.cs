using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CommerceIdentity.Api.Domain;
using CommerceIdentity.Api.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CommerceIdentity.Tests;

public sealed class AuthorizationAndIsolationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public AuthorizationAndIsolationTests(WebApplicationFactory<Program> factory)
    {
        var dbName = $"FederaComTestDb_{Guid.NewGuid()}";
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["UseInMemoryDatabase"] = "true",
                    ["InMemoryDatabaseName"] = dbName,
                    ["Auth:EnableDevTokenEndpoint"] = "true"
                });
            });
        });
    }

    private async Task<string> GetTokenAsync(
        HttpClient client,
        string subject,
        IdentityProviderType provider = IdentityProviderType.Keycloak,
        int expiresInSeconds = 3600)
    {
        var res = await client.PostAsJsonAsync("/api/auth/dev-token", new
        {
            Subject = subject,
            Provider = provider,
            ExpiresInSeconds = expiresInSeconds
        });
        res.EnsureSuccessStatusCode();
        var payload = await res.Content.ReadFromJsonAsync<DevTokenResponse>();
        return payload!.AccessToken;
    }

    [Fact]
    public async Task CrossOrganization_Access_Is_Blocked_With_403_And_Audited()
    {
        var client = _factory.CreateClient();
        // carla.mendes is StoreOperator ONLY in org-alpha (no membership in org-beta)
        var token = await GetTokenAsync(client, "carla.mendes", IdentityProviderType.EntraId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var betaProducts = await client.GetAsync("/api/orgs/org-beta/products");
        Assert.Equal(HttpStatusCode.Forbidden, betaProducts.StatusCode);

        var betaOrders = await client.GetAsync("/api/orgs/org-beta/orders");
        Assert.Equal(HttpStatusCode.Forbidden, betaOrders.StatusCode);

        // Allowed in her own org
        var alphaProducts = await client.GetAsync("/api/orgs/org-alpha/products");
        Assert.Equal(HttpStatusCode.OK, alphaProducts.StatusCode);

        // Verify audit log in org-beta recorded the denied cross-org attempt
        var diegoToken = await GetTokenAsync(client, "diego.rocha", IdentityProviderType.Cognito);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", diegoToken);
        var auditRes = await client.GetAsync("/api/orgs/org-beta/audit-logs");
        auditRes.EnsureSuccessStatusCode();
        var logs = await auditRes.Content.ReadFromJsonAsync<List<AccessAuditLog>>();

        Assert.NotNull(logs);
        Assert.Contains(logs!, l =>
            l.Subject == "carla.mendes" &&
            l.OrganizationId == "org-beta" &&
            l.Outcome == "Denied" &&
            l.Reason.Contains("Cross-organization isolation"));
    }

    [Fact]
    public async Task PrivilegeEscalation_Buyer_Cannot_Create_Product_Or_Update_Order_Status()
    {
        var client = _factory.CreateClient();
        // bruno.costa is Buyer in org-alpha
        var token = await GetTokenAsync(client, "bruno.costa", IdentityProviderType.Keycloak);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Buyer attempts CatalogAdmin action
        var createProductRes = await client.PostAsJsonAsync("/api/orgs/org-alpha/products", new
        {
            Sku = "HACK-001",
            Name = "Unauthorized Product",
            Description = "Should be blocked",
            Price = 1.00m,
            StockQuantity = 10,
            Category = "Test"
        });
        Assert.Equal(HttpStatusCode.Forbidden, createProductRes.StatusCode);

        // Buyer attempts StoreOperator action
        var orderId = Guid.Parse("aaaa1111-1111-1111-1111-111111111101");
        var updateOrderRes = await client.PatchAsJsonAsync(
            $"/api/orgs/org-alpha/orders/{orderId}/status",
            new { Status = OrderStatus.Shipped });
        Assert.Equal(HttpStatusCode.Forbidden, updateOrderRes.StatusCode);
    }

    [Fact]
    public async Task MultiOrgUser_Has_Scoped_Roles_Per_Organization()
    {
        var client = _factory.CreateClient();
        // ana.silva is CatalogAdmin in org-alpha, but ONLY Buyer in org-beta
        var token = await GetTokenAsync(client, "ana.silva", IdentityProviderType.Cognito);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Allowed to create product in org-alpha
        var createAlpha = await client.PostAsJsonAsync("/api/orgs/org-alpha/products", new
        {
            Sku = "TV-KEY-999",
            Name = "Teclado Mecânico Pro",
            Description = "Switch tátil ABNT2",
            Price = 599.00m,
            StockQuantity = 25,
            Category = "Periféricos"
        });
        Assert.Equal(HttpStatusCode.Created, createAlpha.StatusCode);

        // Forbidden to create product in org-beta (where she is only Buyer)
        var createBeta = await client.PostAsJsonAsync("/api/orgs/org-beta/products", new
        {
            Sku = "MS-HACK-999",
            Name = "Produto Indevido",
            Description = "Buyer não pode criar catálogo",
            Price = 100.00m,
            StockQuantity = 5,
            Category = "Teste"
        });
        Assert.Equal(HttpStatusCode.Forbidden, createBeta.StatusCode);

        // Allowed to read products in org-beta as Buyer
        var readBeta = await client.GetAsync("/api/orgs/org-beta/products");
        Assert.Equal(HttpStatusCode.OK, readBeta.StatusCode);
    }

    [Fact]
    public async Task Expired_And_Tampered_Tokens_Are_Rejected_With_401()
    {
        var client = _factory.CreateClient();

        var expiredToken = await GetTokenAsync(client, "ana.silva", IdentityProviderType.Keycloak, expiresInSeconds: -60);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expiredToken);

        var expiredRes = await client.GetAsync("/api/orgs/org-alpha/products");
        Assert.Equal(HttpStatusCode.Unauthorized, expiredRes.StatusCode);

        // Tampered token
        var validToken = await GetTokenAsync(client, "ana.silva", IdentityProviderType.Keycloak);
        var parts = validToken.Split('.');
        var tamperedToken = $"{parts[0]}.{parts[1]}.invalid_signature_bytes";
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tamperedToken);

        var tamperedRes = await client.GetAsync("/api/orgs/org-alpha/products");
        Assert.Equal(HttpStatusCode.Unauthorized, tamperedRes.StatusCode);
    }

    [Fact]
    public async Task AuthMe_Returns_Normalized_Provider_And_Memberships()
    {
        var client = _factory.CreateClient();
        var token = await GetTokenAsync(client, "diego.rocha", IdentityProviderType.EntraId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await client.GetAsync("/api/auth/me");
        res.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        Assert.Equal("diego.rocha", doc.RootElement.GetProperty("subject").GetString());
        Assert.Equal("EntraId", doc.RootElement.GetProperty("provider").GetString());
        Assert.Equal(2, doc.RootElement.GetProperty("memberships").GetArrayLength());
    }
}
