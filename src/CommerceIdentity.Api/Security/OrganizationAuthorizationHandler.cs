using Microsoft.AspNetCore.Authorization;

namespace CommerceIdentity.Api.Security;

/// <summary>
/// Enforces server-side organization isolation and role authorization.
/// Never trusts client-side UI state; always validates normalized claims against
/// the target route organization_id and records every decision in the audit log.
/// </summary>
public sealed class OrganizationAuthorizationHandler : AuthorizationHandler<OrganizationRoleRequirement>
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IClaimsNormalizer _claimsNormalizer;
    private readonly IAccessAuditService _auditService;

    public OrganizationAuthorizationHandler(
        IHttpContextAccessor httpContextAccessor,
        IClaimsNormalizer claimsNormalizer,
        IAccessAuditService auditService)
    {
        _httpContextAccessor = httpContextAccessor;
        _claimsNormalizer = claimsNormalizer;
        _auditService = auditService;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OrganizationRoleRequirement requirement)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext is null)
        {
            context.Fail();
            return;
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            context.Fail();
            return;
        }

        var orgId = httpContext.Request.RouteValues["orgId"]?.ToString()
                    ?? httpContext.Request.Query["orgId"].FirstOrDefault()
                    ?? httpContext.Request.Headers["X-Organization-Id"].FirstOrDefault()
                    ?? string.Empty;

        var identity = _claimsNormalizer.Normalize(context.User);
        var path = httpContext.Request.Path.Value ?? "/";

        if (string.IsNullOrWhiteSpace(orgId))
        {
            await _auditService.RecordAsync(
                identity,
                orgId,
                requirement.AllowedRoles,
                requirement.ActionName,
                path,
                allowed: false,
                statusCode: StatusCodes.Status403Forbidden,
                reason: "Missing organization_id scope in request.");
            context.Fail();
            return;
        }

        var rolesInOrg = identity.GetRolesInOrg(orgId);
        if (rolesInOrg.Count == 0)
        {
            await _auditService.RecordAsync(
                identity,
                orgId,
                requirement.AllowedRoles,
                requirement.ActionName,
                path,
                allowed: false,
                statusCode: StatusCodes.Status403Forbidden,
                reason: $"Cross-organization isolation: user '{identity.Subject}' has no membership in '{orgId}'.");
            context.Fail();
            return;
        }

        if (!identity.HasRoleInOrg(orgId, requirement.AllowedRoles))
        {
            var required = string.Join(", ", requirement.AllowedRoles);
            var actual = string.Join(", ", rolesInOrg);
            await _auditService.RecordAsync(
                identity,
                orgId,
                requirement.AllowedRoles,
                requirement.ActionName,
                path,
                allowed: false,
                statusCode: StatusCodes.Status403Forbidden,
                reason: $"Privilege escalation blocked: role(s) [{actual}] in '{orgId}' cannot perform '{requirement.ActionName}' (requires [{required}]).");
            context.Fail();
            return;
        }

        await _auditService.RecordAsync(
            identity,
            orgId,
            requirement.AllowedRoles,
            requirement.ActionName,
            path,
            allowed: true,
            statusCode: StatusCodes.Status200OK,
            reason: $"Authorized via {identity.Provider} with role(s) [{string.Join(", ", rolesInOrg)}] in '{orgId}'.");

        context.Succeed(requirement);
    }
}
