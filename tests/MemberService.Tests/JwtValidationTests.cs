

using Microsoft.AspNetCore.Authorization;
using MemberService.Controllers;

namespace MemberService.Tests;

public class JwtValidationTests
{
    [Fact]
    public void MemberServiceController_ShouldRequireAuthorization()
    {
        var attributes = typeof(MemberServiceController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true);

        Assert.NotEmpty(attributes);
    }
}

