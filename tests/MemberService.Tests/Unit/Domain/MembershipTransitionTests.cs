using MemberService.Domain;

namespace MemberService.Tests.Unit.Domain;

// Unit tests for every allowed and forbidden membership status transition.
[TestClass]
public class MembershipTransitionTests
{
    private static Membership Create() => new("507f1f77bcf86cd799439011");

    [TestMethod]
    public void NewMembership_ShouldStartToday_WithoutEndDate()
    {
        var membership = Create();

        Assert.AreEqual(DateOnly.FromDateTime(DateTime.UtcNow), membership.StartDate);
        Assert.IsNull(membership.EndDate);
    }

    [TestMethod]
    public void Paused_ToActive_ShouldReactivate()
    {
        var membership = Create();
        membership.ChangeStatus(MembershipStatus.Paused);

        membership.ChangeStatus(MembershipStatus.Active);

        Assert.IsTrue(membership.IsActive);
        Assert.IsNull(membership.EndDate);
    }

    [TestMethod]
    public void Paused_ShouldNotHaveEndDate()
    {
        var membership = Create();

        membership.ChangeStatus(MembershipStatus.Paused);

        Assert.IsNull(membership.EndDate);
    }

    [TestMethod]
    public void Cancelled_EndDate_ShouldBeOneMonthAhead()
    {
        var membership = Create();

        membership.ChangeStatus(MembershipStatus.Cancelled);

        Assert.AreEqual(DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(1), membership.EndDate);
    }

    [TestMethod]
    public void Paused_ToCancelled_ShouldBeAllowed()
    {
        var membership = Create();
        membership.ChangeStatus(MembershipStatus.Paused);

        membership.ChangeStatus(MembershipStatus.Cancelled);

        Assert.AreEqual(MembershipStatus.Cancelled, membership.Status);
    }

    [TestMethod]
    public void Cancelled_ToPaused_ShouldBeAllowed_AndClearEndDate()
    {
        var membership = Create();
        membership.ChangeStatus(MembershipStatus.Cancelled);

        membership.ChangeStatus(MembershipStatus.Paused);

        Assert.AreEqual(MembershipStatus.Paused, membership.Status);
        Assert.IsNull(membership.EndDate);
    }

    [TestMethod]
    public void Cancelled_ToActive_ShouldKeepCancelledState()
    {
        var membership = Create();
        membership.ChangeStatus(MembershipStatus.Cancelled);

        Assert.ThrowsExactly<InvalidOperationException>(() => membership.ChangeStatus(MembershipStatus.Active));

        Assert.AreEqual(MembershipStatus.Cancelled, membership.Status);
    }

    [TestMethod]
    public void UndefinedStatus_ShouldThrow()
    {
        var membership = Create();

        Assert.ThrowsExactly<ArgumentException>(() => membership.ChangeStatus((MembershipStatus)99));
    }

    [TestMethod]
    [DataRow(MembershipStatus.Active, true)]
    [DataRow(MembershipStatus.Paused, false)]
    [DataRow(MembershipStatus.Cancelled, false)]
    public void IsActive_DependsOnStatus(MembershipStatus status, bool expected)
    {
        var membership = Create();

        membership.ChangeStatus(status);

        Assert.AreEqual(expected, membership.IsActive);
    }
}
