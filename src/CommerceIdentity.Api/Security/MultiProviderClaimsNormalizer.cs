using System.Security.Claims;
using System.Text.Json;
using CommerceIdentity.Api.Domain;

namespace CommerceIdentity.Api.Security;

/// <summary>
/// Normalizes JWT/OIDC claims from Keycloak, Microsoft Entra ID, AWS Cognito,
/// and LocalDev tokens into a single provider-agnostic NormalizedIdentity.
/// </summary>
public sealed class MultiProviderClaimsNormalizer : IClaimsNormalizer
{
    public NormalizedIdentity Normalize(ClaimsPrincipal principal)
    {
        var claims = principal.Claims.ToList();
        var raw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in claims)
        {
            raw[c.Type] = raw.TryGetValue(c.Type, out var existing)
                ? $"{existing},{c.Value}"
                : c.Value;
        }

        var provider = DetectProvider(claims);
        var subject = FirstValue(claims, "preferred_username", "cognito:username", "sub", ClaimTypes.NameIdentifier, "oid")
                      ?? "anonymous";
        var email = FirstValue(claims, "email", ClaimTypes.Email, "upn", "preferred_username")
                    ?? string.Empty;
        var displayName = FirstValue(claims, "name", ClaimTypes.Name, "preferred_username")
                          ?? subject;

        DateTimeOffset? expiresAt = null;
        var expRaw = FirstValue(claims, "exp");
        if (long.TryParse(expRaw, out var expUnix))
        {
            expiresAt = DateTimeOffset.FromUnixTimeSeconds(expUnix);
        }

        var memberships = new HashSet<OrgRoleAssignment>();

        // 1. Multi-org explicit mappings: "org_roles" or "custom:org_roles"
        // Supports:
        //   - repeated claims: "org-alpha:CatalogAdmin"
        //   - JSON object: {"org-alpha":["CatalogAdmin"],"org-beta":["Buyer"]}
        //   - JSON array: ["org-alpha:CatalogAdmin","org-beta:Buyer"]
        foreach (var claim in claims.Where(c =>
                     c.Type.Equals("org_roles", StringComparison.OrdinalIgnoreCase) ||
                     c.Type.Equals("custom:org_roles", StringComparison.OrdinalIgnoreCase)))
        {
            ParseOrgRolesValue(claim.Value, memberships);
        }

        // 2. Provider-specific single-org + roles fallback
        var singleOrgId = FirstValue(claims,
            "organization_id",
            "org_id",
            "extension_org_id",
            "custom:organization_id",
            "organization");

        if (!string.IsNullOrWhiteSpace(singleOrgId))
        {
            var roles = ExtractProviderRoles(claims, provider);
            foreach (var role in roles)
            {
                memberships.Add(new OrgRoleAssignment(singleOrgId, role));
            }
        }

        return new NormalizedIdentity(
            subject,
            email,
            displayName,
            provider,
            memberships.ToArray(),
            expiresAt,
            raw);
    }

    private static IdentityProviderType DetectProvider(IReadOnlyList<Claim> claims)
    {
        var explicitIdp = FirstValue(claims, "idp", "provider");
        if (!string.IsNullOrWhiteSpace(explicitIdp) &&
            Enum.TryParse<IdentityProviderType>(explicitIdp, ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        var issuer = FirstValue(claims, "iss") ?? string.Empty;
        if (issuer.Contains("login.microsoftonline.com", StringComparison.OrdinalIgnoreCase) ||
            issuer.Contains("sts.windows.net", StringComparison.OrdinalIgnoreCase) ||
            claims.Any(c => c.Type.Equals("tid", StringComparison.OrdinalIgnoreCase) ||
                            c.Type.Equals("oid", StringComparison.OrdinalIgnoreCase)))
        {
            return IdentityProviderType.EntraId;
        }

        if (issuer.Contains("cognito-idp.", StringComparison.OrdinalIgnoreCase) ||
            claims.Any(c => c.Type.StartsWith("cognito:", StringComparison.OrdinalIgnoreCase) ||
                            c.Type.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)))
        {
            return IdentityProviderType.Cognito;
        }

        if (claims.Any(c => c.Type.Equals("realm_access", StringComparison.OrdinalIgnoreCase) ||
                            c.Type.Equals("resource_access", StringComparison.OrdinalIgnoreCase)))
        {
            return IdentityProviderType.Keycloak;
        }

        return IdentityProviderType.LocalDev;
    }

    private static IEnumerable<PlatformRole> ExtractProviderRoles(
        IReadOnlyList<Claim> claims,
        IdentityProviderType provider)
    {
        var candidates = new List<string>();

        // Standard / Entra ID / ASP.NET mapped roles
        foreach (var c in claims.Where(c =>
                     c.Type.Equals("roles", StringComparison.OrdinalIgnoreCase) ||
                     c.Type.Equals("role", StringComparison.OrdinalIgnoreCase) ||
                     c.Type.Equals(ClaimTypes.Role, StringComparison.OrdinalIgnoreCase) ||
                     c.Type.Equals("custom:role", StringComparison.OrdinalIgnoreCase) ||
                     c.Type.Equals("cognito:groups", StringComparison.OrdinalIgnoreCase)))
        {
            AddMaybeJsonArrayOrCsv(c.Value, candidates);
        }

        // Keycloak realm_access JSON: {"roles":["Buyer","CatalogAdmin"]}
        if (provider is IdentityProviderType.Keycloak or IdentityProviderType.LocalDev)
        {
            foreach (var c in claims.Where(c => c.Type.Equals("realm_access", StringComparison.OrdinalIgnoreCase)))
            {
                TryExtractKeycloakRealmRoles(c.Value, candidates);
            }
        }

        foreach (var candidate in candidates)
        {
            if (Enum.TryParse<PlatformRole>(candidate.Trim(), ignoreCase: true, out var role))
            {
                yield return role;
            }
        }
    }

    private static void ParseOrgRolesValue(string value, ISet<OrgRoleAssignment> target)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var trimmed = value.Trim();
        if (trimmed.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in prop.Value.EnumerateArray())
                        {
                            if (item.ValueKind == JsonValueKind.String &&
                                Enum.TryParse<PlatformRole>(item.GetString(), true, out var role))
                            {
                                target.Add(new OrgRoleAssignment(prop.Name, role));
                            }
                        }
                    }
                    else if (prop.Value.ValueKind == JsonValueKind.String &&
                             Enum.TryParse<PlatformRole>(prop.Value.GetString(), true, out var singleRole))
                    {
                        target.Add(new OrgRoleAssignment(prop.Name, singleRole));
                    }
                }
                return;
            }
            catch (JsonException)
            {
                // Fall through to colon-separated parsing
            }
        }

        if (trimmed.StartsWith('['))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        ParseColonPair(item.GetString(), target);
                    }
                }
                return;
            }
            catch (JsonException)
            {
                // Fall through
            }
        }

        foreach (var part in trimmed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            ParseColonPair(part, target);
        }
    }

    private static void ParseColonPair(string? pair, ISet<OrgRoleAssignment> target)
    {
        if (string.IsNullOrWhiteSpace(pair))
        {
            return;
        }

        var idx = pair.IndexOf(':');
        if (idx <= 0 || idx >= pair.Length - 1)
        {
            return;
        }

        var orgId = pair[..idx].Trim();
        var roleStr = pair[(idx + 1)..].Trim();
        if (Enum.TryParse<PlatformRole>(roleStr, ignoreCase: true, out var role))
        {
            target.Add(new OrgRoleAssignment(orgId, role));
        }
    }

    private static void TryExtractKeycloakRealmRoles(string json, List<string> target)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("roles", out var rolesEl) &&
                rolesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var r in rolesEl.EnumerateArray())
                {
                    if (r.ValueKind == JsonValueKind.String && r.GetString() is { } s)
                    {
                        target.Add(s);
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed JSON claim
        }
    }

    private static void AddMaybeJsonArrayOrCsv(string value, List<string> target)
    {
        var trimmed = value.Trim();
        if (trimmed.StartsWith('['))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                foreach (var el in doc.RootElement.EnumerateArray())
                {
                    if (el.ValueKind == JsonValueKind.String && el.GetString() is { } s)
                    {
                        target.Add(s);
                    }
                }
                return;
            }
            catch (JsonException)
            {
                // Fall back to CSV
            }
        }

        target.AddRange(trimmed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static string? FirstValue(IReadOnlyList<Claim> claims, params string[] types)
    {
        foreach (var t in types)
        {
            var match = claims.FirstOrDefault(c => c.Type.Equals(t, StringComparison.OrdinalIgnoreCase));
            if (match is not null && !string.IsNullOrWhiteSpace(match.Value))
            {
                return match.Value;
            }
        }

        return null;
    }
}
