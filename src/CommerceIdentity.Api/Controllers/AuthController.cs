using CommerceIdentity.Api.Domain;
using CommerceIdentity.Api.Infrastructure;
using CommerceIdentity.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CommerceIdentity.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IClaimsNormalizer _normalizer;
    private readonly LocalDevTokenService _tokenService;
    private readonly IConfiguration _config;

    public AuthController(
        AppDbContext db,
        IClaimsNormalizer normalizer,
        LocalDevTokenService tokenService,
        IConfiguration config)
    {
        _db = db;
        _normalizer = normalizer;
        _tokenService = tokenService;
        _config = config;
    }

    [HttpGet("personas")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPersonas(CancellationToken ct)
    {
        var memberships = await _db.UserMemberships
            .Where(m => m.IsActive)
            .OrderBy(m => m.Subject)
            .ThenBy(m => m.OrganizationId)
            .ToListAsync(ct);

        var personas = memberships
            .GroupBy(m => new { m.Subject, m.Email, m.DisplayName })
            .Select(g => new
            {
                g.Key.Subject,
                g.Key.Email,
                g.Key.DisplayName,
                Memberships = g.Select(m => new { m.OrganizationId, Role = m.Role.ToString() })
            });

        return Ok(personas);
    }

    public sealed record IssueDevTokenInput(
        string Subject,
        IdentityProviderType Provider = IdentityProviderType.Keycloak,
        int ExpiresInSeconds = 3600,
        List<OrgRoleAssignment>? OverrideMemberships = null);

    [HttpPost("dev-token")]
    [AllowAnonymous]
    public async Task<IActionResult> IssueDevToken([FromBody] IssueDevTokenInput input, CancellationToken ct)
    {
        var enabled = _config.GetValue("Auth:EnableDevTokenEndpoint", true);
        if (!enabled)
        {
            return NotFound(new { error = "Dev token endpoint is disabled in this environment." });
        }

        var dbMemberships = await _db.UserMemberships
            .Where(m => m.Subject == input.Subject && m.IsActive)
            .ToListAsync(ct);

        if (dbMemberships.Count == 0 && (input.OverrideMemberships is null || input.OverrideMemberships.Count == 0))
        {
            return NotFound(new { error = $"Persona '{input.Subject}' not found." });
        }

        var email = dbMemberships.FirstOrDefault()?.Email ?? $"{input.Subject}@federacom.example";
        var displayName = dbMemberships.FirstOrDefault()?.DisplayName ?? input.Subject;

        var memberships = input.OverrideMemberships is { Count: > 0 }
            ? input.OverrideMemberships
            : dbMemberships.Select(m => new OrgRoleAssignment(m.OrganizationId, m.Role)).ToList();

        var token = _tokenService.IssueToken(new DevTokenRequest(
            input.Subject,
            email,
            displayName,
            input.Provider,
            memberships,
            input.ExpiresInSeconds));

        return Ok(token);
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        var identity = _normalizer.Normalize(User);
        return Ok(new
        {
            identity.Subject,
            identity.Email,
            identity.DisplayName,
            Provider = identity.Provider.ToString(),
            identity.ExpiresAt,
            Memberships = identity.Memberships.Select(m => new
            {
                m.OrganizationId,
                Role = m.Role.ToString()
            }),
            identity.RawClaims
        });
    }
}
