using Microsoft.AspNetCore.Authorization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MemberService.Controllers;

namespace MemberService.Tests.Security;

[TestClass]
public class JwtValidationTests
{
    // Verify that the controller requires authorization
    [TestMethod]
    public void MemberServiceController_ShouldRequireAuthorization()
    {
        var attributes = typeof(MemberServiceController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true);

        Assert.IsNotEmpty(attributes);
    }
}