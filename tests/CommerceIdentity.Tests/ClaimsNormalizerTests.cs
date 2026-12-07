using System.Security.Claims;
using CommerceIdentity.Api.Domain;
using CommerceIdentity.Api.Security;
using Xunit;

namespace CommerceIdentity.Tests;

public sealed class ClaimsNormalizerTests
{
    private readonly MultiProviderClaimsNormalizer _normalizer = new();

    [Fact]
    public void Normalizes_Keycloak_RealmAccess_And_OrganizationId()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("sub", "kc-user-1"),
            new Claim("preferred_username", "ana.silva"),
            new Claim("email", "ana.silva@federacom.example"),
            new Claim("organization_id", "org-alpha"),
            new Claim("realm_access", """{"roles":["CatalogAdmin","Buyer"]}""")
        }, "Bearer"));

        var normalized = _normalizer.Normalize(principal);

        Assert.Equal("ana.silva", normalized.Subject);
        Assert.Equal(IdentityProviderType.Keycloak, normalized.Provider);
        Assert.True(normalized.HasRoleInOrg("org-alpha", PlatformRole.CatalogAdmin));
        Assert.True(normalized.HasRoleInOrg("org-alpha", PlatformRole.Buyer));
        Assert.False(normalized.HasRoleInOrg("org-beta", PlatformRole.Buyer));
    }

    [Fact]
    public void Normalizes_EntraId_Roles_And_ExtensionOrgId()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("oid", "entra-oid-99"),
            new Claim("tid", "11111111-2222-3333-4444-555555555555"),
            new Claim("upn", "carla.mendes@federacom.example"),
            new Claim("name", "Carla Mendes"),
            new Claim("extension_org_id", "org-alpha"),
            new Claim("roles", "StoreOperator")
        }, "Bearer"));

        var normalized = _normalizer.Normalize(principal);

        Assert.Equal(IdentityProviderType.EntraId, normalized.Provider);
        Assert.Equal("carla.mendes@federacom.example", normalized.Email);
        Assert.True(normalized.HasRoleInOrg("org-alpha", PlatformRole.StoreOperator));
        Assert.False(normalized.HasRoleInOrg("org-alpha", PlatformRole.CatalogAdmin));
    }

    [Fact]
    public void Normalizes_AwsCognito_Groups_And_CustomOrgRoles()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("sub", "cognito-sub-42"),
            new Claim("cognito:username", "diego.rocha"),
            new Claim("email", "diego.rocha@federacom.example"),
            new Claim("custom:org_roles", """{"org-alpha":["Seller"],"org-beta":["CatalogAdmin"]}""")
        }, "Bearer"));

        var normalized = _normalizer.Normalize(principal);

        Assert.Equal(IdentityProviderType.Cognito, normalized.Provider);
        Assert.Equal("diego.rocha", normalized.Subject);
        Assert.True(normalized.HasRoleInOrg("org-alpha", PlatformRole.Seller));
        Assert.False(normalized.HasRoleInOrg("org-alpha", PlatformRole.CatalogAdmin));
        Assert.True(normalized.HasRoleInOrg("org-beta", PlatformRole.CatalogAdmin));
    }

    [Fact]
    public void Handles_Malformed_Claims_Without_Granting_Roles()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("sub", "untrusted-user"),
            new Claim("org_roles", "{not-valid-json"),
            new Claim("realm_access", "corrupted")
        }, "Bearer"));

        var normalized = _normalizer.Normalize(principal);

        Assert.Empty(normalized.Memberships);
        Assert.False(normalized.HasRoleInOrg("org-alpha", PlatformRole.Buyer));
    }
}
