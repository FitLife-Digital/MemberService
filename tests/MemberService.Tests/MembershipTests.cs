using MemberService.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MemberService.Tests;

[TestClass]
public class MembershipTests
{
    // Verify that a new membership is active
    [TestMethod]
    public void NewMembership_ShouldBeActive()
    {
        var membership = new Membership("member-1");

        Assert.IsTrue(membership.IsActive);
        Assert.AreEqual(MembershipStatus.Active, membership.Status);
    }

    // Verify that a paused membership is inactive
    [TestMethod]
    public void PausedMembership_ShouldNotBeActive()
    {
        var membership = new Membership("member-1");

        membership.ChangeStatus(MembershipStatus.Paused);

        Assert.IsFalse(membership.IsActive);
    }

    // Verify that a cancelled membership is inactive
    [TestMethod]
    public void CancelledMembership_ShouldNotBeActive()
    {
        var membership = new Membership("member-1");

        membership.ChangeStatus(MembershipStatus.Cancelled);

        Assert.IsFalse(membership.IsActive);
    }
}