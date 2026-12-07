using CommerceIdentity.Api.Infrastructure;
using CommerceIdentity.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CommerceIdentity.Api.Controllers;

[ApiController]
[Route("api/orgs/{orgId}/audit-logs")]
public sealed class AuditLogsController : ControllerBase
{
    private readonly AppDbContext _db;

    public AuditLogsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [Authorize(Policy = OrgPolicies.AuditRead)]
    public async Task<IActionResult> GetAuditLogs(
        string orgId,
        [FromQuery] int limit = 50,
        CancellationToken ct = default)
    {
        var clamped = Math.Clamp(limit, 1, 200);
        var logs = await _db.AccessAuditLogs
            .Where(l => l.OrganizationId == orgId)
            .OrderByDescending(l => l.Timestamp)
            .Take(clamped)
            .ToListAsync(ct);

        return Ok(logs);
    }
}
