using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CommerceIdentity.Api.Domain;
using Microsoft.IdentityModel.Tokens;

namespace CommerceIdentity.Api.Security;

public sealed record DevTokenRequest(
    string Subject,
    string Email,
    string DisplayName,
    IdentityProviderType Provider,
    IReadOnlyList<OrgRoleAssignment> Memberships,
    int ExpiresInSeconds = 3600);

public sealed record DevTokenResponse(
    string AccessToken,
    string TokenType,
    int ExpiresInSeconds,
    DateTimeOffset ExpiresAt,
    IdentityProviderType Provider,
    string Issuer);

public sealed class LocalDevTokenService
{
    public const string DefaultSigningKey = "FederaCom-LocalDev-SuperSecret-JWT-SigningKey-2026!";
    public const string DefaultAudience = "federacom-api";

    private readonly string _signingKey;
    private readonly string _audience;

    public LocalDevTokenService(IConfiguration configuration)
    {
        _signingKey = configuration["Auth:LocalDevSigningKey"] ?? DefaultSigningKey;
        _audience = configuration["Auth:Audience"] ?? DefaultAudience;
    }

    public SymmetricSecurityKey GetSecurityKey() =>
        new(Encoding.UTF8.GetBytes(_signingKey));

    public DevTokenResponse IssueToken(DevTokenRequest request)
    {
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddSeconds(request.ExpiresInSeconds);
        var notBefore = request.ExpiresInSeconds < 0
            ? expiresAt.AddMinutes(-5)
            : now.AddSeconds(-5);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, request.Subject),
            new("preferred_username", request.Subject),
            new(JwtRegisteredClaimNames.Email, request.Email),
            new("name", request.DisplayName),
            new("idp", request.Provider.ToString())
        };

        // Emit multi-org claim in JSON object format
        var orgMap = request.Memberships
            .GroupBy(m => m.OrganizationId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => x.Role.ToString()).Distinct().ToArray());

        var orgRolesJson = JsonSerializer.Serialize(orgMap);

        var issuer = request.Provider switch
        {
            IdentityProviderType.Keycloak => "http://localhost:8080/realms/federacom",
            IdentityProviderType.EntraId => "https://login.microsoftonline.com/11111111-2222-3333-4444-555555555555/v2.0",
            IdentityProviderType.Cognito => "https://cognito-idp.us-east-1.amazonaws.com/us-east-1_FederaCom",
            _ => "https://localdev.federacom.internal"
        };

        switch (request.Provider)
        {
            case IdentityProviderType.Keycloak:
                claims.Add(new Claim("org_roles", orgRolesJson));
                if (request.Memberships.Count > 0)
                {
                    var firstOrg = request.Memberships[0].OrganizationId;
                    claims.Add(new Claim("organization_id", firstOrg));
                    var roles = request.Memberships
                        .Where(m => m.OrganizationId == firstOrg)
                        .Select(m => m.Role.ToString())
                        .Distinct()
                        .ToArray();
                    claims.Add(new Claim("realm_access", JsonSerializer.Serialize(new { roles })));
                }
                break;

            case IdentityProviderType.EntraId:
                claims.Add(new Claim("oid", request.Subject));
                claims.Add(new Claim("tid", "11111111-2222-3333-4444-555555555555"));
                claims.Add(new Claim("org_roles", orgRolesJson));
                if (request.Memberships.Count > 0)
                {
                    var firstOrg = request.Memberships[0].OrganizationId;
                    claims.Add(new Claim("extension_org_id", firstOrg));
                    foreach (var m in request.Memberships.Where(m => m.OrganizationId == firstOrg))
                    {
                        claims.Add(new Claim("roles", m.Role.ToString()));
                    }
                }
                break;

            case IdentityProviderType.Cognito:
                claims.Add(new Claim("cognito:username", request.Subject));
                claims.Add(new Claim("custom:org_roles", orgRolesJson));
                if (request.Memberships.Count > 0)
                {
                    var firstOrg = request.Memberships[0].OrganizationId;
                    claims.Add(new Claim("custom:organization_id", firstOrg));
                    foreach (var m in request.Memberships.Where(m => m.OrganizationId == firstOrg))
                    {
                        claims.Add(new Claim("cognito:groups", m.Role.ToString()));
                    }
                }
                break;

            default:
                claims.Add(new Claim("org_roles", orgRolesJson));
                break;
        }

        var creds = new SigningCredentials(GetSecurityKey(), SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: _audience,
            claims: claims,
            notBefore: notBefore.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: creds);

        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        return new DevTokenResponse(
            jwt,
            "Bearer",
            request.ExpiresInSeconds,
            expiresAt,
            request.Provider,
            issuer);
    }
}
