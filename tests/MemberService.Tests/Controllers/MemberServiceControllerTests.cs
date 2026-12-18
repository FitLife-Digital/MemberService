using MemberService.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MemberService.Tests.Controllers;

// Controller tests for the auth-test endpoint used to confirm JWT validation.
[TestClass]
public class MemberServiceControllerTests
{
    private static MemberServiceController Create(bool authenticated)
    {
        var identity = authenticated ? new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "Bearer") : new ClaimsIdentity();
        return new MemberServiceController
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } }
        };
    }

    private static object? Read(object value, string name) => value.GetType().GetProperty(name)!.GetValue(value);

    [TestMethod]
    public void Get_AuthenticatedUser_ShouldReturnSuccessMessage()
    {
        var result = Create(true).Get() as OkObjectResult;

        Assert.IsNotNull(result);
        Assert.AreEqual("JWT validation successful", Read(result.Value!, "Message"));
        Assert.IsTrue((bool?)Read(result.Value!, "IsAuthenticated"));
    }

    [TestMethod]
    public void Get_AnonymousIdentity_ShouldReportNotAuthenticated()
    {
        var result = Create(false).Get() as OkObjectResult;

        Assert.IsNotNull(result);
        Assert.IsFalse((bool?)Read(result.Value!, "IsAuthenticated"));
    }
}
