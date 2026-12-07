using CommerceIdentity.Api.Domain;

namespace CommerceIdentity.Api.Security;

public sealed record OrgRoleAssignment(string OrganizationId, PlatformRole Role);

public sealed record NormalizedIdentity(
    string Subject,
    string Email,
    string DisplayName,
    IdentityProviderType Provider,
    IReadOnlyList<OrgRoleAssignment> Memberships,
    DateTimeOffset? ExpiresAt,
    IReadOnlyDictionary<string, string> RawClaims)
{
    public IReadOnlyList<PlatformRole> GetRolesInOrg(string organizationId) =>
        Memberships
            .Where(m => string.Equals(m.OrganizationId, organizationId, StringComparison.OrdinalIgnoreCase))
            .Select(m => m.Role)
            .Distinct()
            .ToArray();

    public bool HasRoleInOrg(string organizationId, params PlatformRole[] allowedRoles)
    {
        if (string.IsNullOrWhiteSpace(organizationId) || allowedRoles.Length == 0)
        {
            return false;
        }

        var rolesInOrg = GetRolesInOrg(organizationId);
        return rolesInOrg.Any(r => allowedRoles.Contains(r));
    }

    public IReadOnlyList<string> GetOrganizations() =>
        Memberships
            .Select(m => m.OrganizationId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
}
