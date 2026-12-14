using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace MemberService.Controllers;

[Authorize]
[ApiController]
[Route("api/auth-test")]
public class MemberServiceController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new
        {
            Message = "JWT validation successful",
            IsAuthenticated = User.Identity?.IsAuthenticated
        });
    }
}
