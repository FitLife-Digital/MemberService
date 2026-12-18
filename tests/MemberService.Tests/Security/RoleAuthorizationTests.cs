using MemberService.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Reflection;

namespace MemberService.Tests.Security;

// Security tests: verify the role policy declared on every endpoint, so a
// changed or removed [Authorize] attribute is caught before deployment.
[TestClass]
public class RoleAuthorizationTests
{
    private static string? RolesOf(string action) =>
        typeof(MembersController).GetMethod(action)!.GetCustomAttribute<AuthorizeAttribute>()?.Roles;

    [TestMethod]
    [DataRow(nameof(MembersController.GetAll), "Admin,Trainer")]
    [DataRow(nameof(MembersController.GetMe), "Member")]
    [DataRow(nameof(MembersController.Create), "Admin")]
    [DataRow(nameof(MembersController.Update), "Admin")]
    [DataRow(nameof(MembersController.GetMembership), "Admin,Member")]
    [DataRow(nameof(MembersController.UpdateMembershipStatus), "Admin")]
    [DataRow(nameof(MembersController.Delete), "Admin")]
    public void Endpoint_ShouldRequireExpectedRoles(string action, string expectedRoles)
    {
        Assert.AreEqual(expectedRoles, RolesOf(action)?.Replace(" ", ""));
    }

    [TestMethod]
    public void GetById_ShouldAllowAdminTrainerAndMember()
    {
        var roles = RolesOf(nameof(MembersController.GetById))!.Replace(" ", "").Split(',');

        CollectionAssert.AreEquivalent(new[] { "Admin", "Trainer", "Member" }, roles);
    }

    [TestMethod]
    public void NoEndpoint_ShouldAllowAnonymousAccess()
    {
        var anonymous = typeof(MembersController).GetMethods()
            .Concat(typeof(MemberServiceController).GetMethods())
            .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() != null);

        Assert.IsFalse(anonymous.Any());
    }

    [TestMethod]
    public void EveryMembersEndpoint_ShouldDeclareAuthorize()
    {
        var actions = typeof(MembersController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        foreach (var action in actions)
            Assert.IsNotNull(action.GetCustomAttribute<AuthorizeAttribute>(), $"{action.Name} has no [Authorize]");
    }

    [TestMethod]
    public void MembersController_ShouldBeAnApiController()
    {
        Assert.IsNotNull(typeof(MembersController).GetCustomAttribute<ApiControllerAttribute>());
    }
}
