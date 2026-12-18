using MemberService.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MemberService.Tests.Unit.Domain;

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

    // Verify that an empty member ID is rejected
    [TestMethod]
    public void Membership_EmptyMemberId_ShouldThrowException()
    {
        // Arrange
        var memberId = "";

        // Act
        Action action = () => new Membership(memberId);

        // Assert
        Assert.ThrowsExactly<ArgumentException>(action);
    }

    // Verify that cancellation sets an end date
    [TestMethod]
    public void CancelledMembership_ShouldHaveEndDate()
    {
        // Arrange
        var membership = new Membership("member-1");

        // Act
        membership.ChangeStatus(MembershipStatus.Cancelled);

        // Assert
        Assert.IsNotNull(membership.EndDate);
        Assert.IsFalse(membership.IsActive);
    }

    // Verify that a cancelled membership cannot be reactivated
    [TestMethod]
    public void CancelledMembership_ShouldNotBeReactivated()
    {
        // Arrange
        var membership = new Membership("member-1");
        membership.ChangeStatus(MembershipStatus.Cancelled);

        // Act
        Action action = () =>
            membership.ChangeStatus(MembershipStatus.Active);

        // Assert
        Assert.ThrowsExactly<InvalidOperationException>(action);
        Assert.IsFalse(membership.IsActive);
    }
}

