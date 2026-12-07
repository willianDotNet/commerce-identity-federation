using System.Security.Claims;

namespace CommerceIdentity.Api.Security;

public interface IClaimsNormalizer
{
    NormalizedIdentity Normalize(ClaimsPrincipal principal);
}
