using CommerceIdentity.Api.Domain;

namespace CommerceIdentity.Api.Security;

public interface IAccessAuditService
{
    Task RecordAsync(
        NormalizedIdentity identity,
        string organizationId,
        IReadOnlyList<PlatformRole> requiredRoles,
        string action,
        string resourcePath,
        bool allowed,
        int statusCode,
        string reason,
        CancellationToken ct = default);
}
