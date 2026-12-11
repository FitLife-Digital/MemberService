using MemberService.Domain;
using Xunit;

namespace MemberService.Tests;

public class MembershipTests
{
    [Fact]
    public void NewMembership_ShouldBeActive()
    {
        var membership = new Membership("member-1");

        Assert.True(membership.IsActive);
        Assert.Equal(MembershipStatus.Active, membership.Status);
    }

    [Fact]
    public void PausedMembership_ShouldNotBeActive()
    {
        var membership = new Membership("member-1");

        membership.ChangeStatus(MembershipStatus.Paused);

        Assert.False(membership.IsActive);
    }

    [Fact]
    public void CancelledMembership_ShouldNotBeActive()
    {
        var membership = new Membership("member-1");

        membership.ChangeStatus(MembershipStatus.Cancelled);

        Assert.False(membership.IsActive);
    }
}