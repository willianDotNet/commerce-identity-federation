using CommerceIdentity.Api.Infrastructure;
using CommerceIdentity.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CommerceIdentity.Api.Controllers;

[ApiController]
[Route("api/organizations")]
[Authorize]
public sealed class OrganizationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IClaimsNormalizer _normalizer;

    public OrganizationsController(AppDbContext db, IClaimsNormalizer normalizer)
    {
        _db = db;
        _normalizer = normalizer;
    }

    [HttpGet]
    public async Task<IActionResult> GetMyOrganizations(CancellationToken ct)
    {
        var identity = _normalizer.Normalize(User);
        var allowedOrgIds = identity.GetOrganizations();

        var orgs = await _db.Organizations
            .Where(o => allowedOrgIds.Contains(o.Id))
            .OrderBy(o => o.Id)
            .ToListAsync(ct);

        var result = orgs.Select(o => new
        {
            o.Id,
            o.Name,
            o.Slug,
            o.Segment,
            Roles = identity.GetRolesInOrg(o.Id).Select(r => r.ToString())
        });

        return Ok(result);
    }

    [HttpGet("all")]
    [AllowAnonymous]
    public async Task<IActionResult> GetCatalogDirectory(CancellationToken ct)
    {
        var orgs = await _db.Organizations
            .OrderBy(o => o.Id)
            .Select(o => new { o.Id, o.Name, o.Slug, o.Segment })
            .ToListAsync(ct);

        return Ok(orgs);
    }
}
