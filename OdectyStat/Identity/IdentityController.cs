using Microsoft.AspNetCore.Mvc;

namespace OdectyStat1.Identity;

[ApiController]
[LoopbackOnly]
[Route("internal/identity")]
public class IdentityController : ControllerBase
{
    private readonly IIdentityService service;

    public IdentityController(IIdentityService service)
    {
        this.service = service;
    }

    [HttpPost("verify")]
    public async Task<IActionResult> Verify(VerifyRequest request, CancellationToken cancellationToken)
    {
        var verification = await service.Verify(request.Name, request.Password, cancellationToken);
        return verification.Status switch
        {
            VerificationStatus.Accepted => Ok(new VerifiedIdentityDto(request.Name, verification.Roles)),
            VerificationStatus.Unknown => NotFound(),
            _ => Unauthorized()
        };
    }
}

public record VerifyRequest(string Name, string Password);

public record VerifiedIdentityDto(string Name, IReadOnlyList<string> Roles);
