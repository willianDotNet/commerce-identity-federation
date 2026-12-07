using CommerceIdentity.Api.Domain;
using CommerceIdentity.Api.Infrastructure;

namespace CommerceIdentity.Api.Security;

public sealed class AccessAuditService : IAccessAuditService
{
    private readonly AppDbContext _db;

    public AccessAuditService(AppDbContext db)
    {
        _db = db;
    }

    public async Task RecordAsync(
        NormalizedIdentity identity,
        string organizationId,
        IReadOnlyList<PlatformRole> requiredRoles,
        string action,
        string resourcePath,
        bool allowed,
        int statusCode,
        string reason,
        CancellationToken ct = default)
    {
        var userRolesInOrg = identity.GetRolesInOrg(organizationId);
        var entry = new AccessAuditLog
        {
            Timestamp = DateTimeOffset.UtcNow,
            Subject = identity.Subject,
            Email = identity.Email,
            Provider = identity.Provider.ToString(),
            OrganizationId = string.IsNullOrWhiteSpace(organizationId) ? "<none>" : organizationId,
            RequiredRoles = string.Join(",", requiredRoles),
            UserRolesInOrg = userRolesInOrg.Count == 0 ? "<none>" : string.Join(",", userRolesInOrg),
            Action = action,
            ResourcePath = resourcePath,
            Outcome = allowed ? "Allowed" : "Denied",
            StatusCode = statusCode,
            Reason = reason
        };

        _db.AccessAuditLogs.Add(entry);
        await _db.SaveChangesAsync(ct);
    }
}
