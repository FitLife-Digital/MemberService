using MemberService.Domain;

namespace MemberService.Tests.Unit.Domain;

// Unit tests for the Member aggregate: creation rules and detail updates.
[TestClass]
public class MemberTests
{
    private const string Id = "507f1f77bcf86cd799439011";

    [TestMethod]
    public void NewMember_ShouldStoreDetails()
    {
        var member = new Member(Id, "Anna", "Jensen", "anna@example.com", "12345678", "Aarhus C");

        Assert.AreEqual("Anna", member.FirstName);
        Assert.AreEqual("Jensen", member.LastName);
        Assert.AreEqual("anna@example.com", member.Email);
        Assert.AreEqual("12345678", member.Phone);
        Assert.AreEqual("Aarhus C", member.HomeCenter);
    }

    [TestMethod]
    public void NewMember_ShouldGetActiveMembershipWithSameId()
    {
        var member = new Member(Id, "Anna", "Jensen", "anna@example.com");

        Assert.AreEqual(Id, member.Membership.MemberId);
        Assert.AreEqual(MembershipStatus.Active, member.Membership.Status);
        Assert.IsTrue(member.Membership.IsActive);
    }

    [TestMethod]
    public void NewMember_ShouldSetCreatedAtToNow()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);
        var member = new Member(Id, "Anna", "Jensen", "anna@example.com");

        Assert.IsTrue(member.CreatedAt >= before && member.CreatedAt <= DateTime.UtcNow.AddSeconds(1));
    }

    [TestMethod]
    public void NewMember_OptionalFieldsCanBeNull()
    {
        var member = new Member(Id, "Anna", "Jensen", "anna@example.com");

        Assert.IsNull(member.Phone);
        Assert.IsNull(member.HomeCenter);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void NewMember_BlankFirstName_ShouldThrow(string firstName)
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Member(Id, firstName, "Jensen", "anna@example.com"));
    }

    [TestMethod]
    public void NewMember_BlankLastName_ShouldThrow()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Member(Id, "Anna", " ", "anna@example.com"));
    }

    [TestMethod]
    public void NewMember_NameLongerThan100_ShouldThrow()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Member(Id, new string('a', 101), "Jensen", "anna@example.com"));
    }

    [TestMethod]
    public void NewMember_NameOf100Characters_ShouldBeAccepted()
    {
        var member = new Member(Id, new string('a', 100), "Jensen", "anna@example.com");

        Assert.HasCount(100, member.FirstName);
    }

    [TestMethod]
    [DataRow("not-an-email")]
    [DataRow("")]
    [DataRow("anna@")]
    public void NewMember_InvalidEmail_ShouldThrow(string email)
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Member(Id, "Anna", "Jensen", email));
    }

    [TestMethod]
    public void NewMember_EmptyId_ShouldThrow()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Member("", "Anna", "Jensen", "anna@example.com"));
    }

    [TestMethod]
    public void UpdateDetails_ShouldReplaceAllFields()
    {
        var member = new Member(Id, "Anna", "Jensen", "anna@example.com", "1", "Aarhus C");

        member.UpdateDetails("Bo", "Hansen", "bo@example.com", null, "Aalborg");

        Assert.AreEqual("Bo", member.FirstName);
        Assert.AreEqual("Hansen", member.LastName);
        Assert.AreEqual("bo@example.com", member.Email);
        Assert.IsNull(member.Phone);
        Assert.AreEqual("Aalborg", member.HomeCenter);
    }

    [TestMethod]
    public void UpdateDetails_InvalidEmail_ShouldKeepOldValues()
    {
        var member = new Member(Id, "Anna", "Jensen", "anna@example.com");

        Assert.ThrowsExactly<ArgumentException>(() => member.UpdateDetails("Bo", "Hansen", "bad", null, null));

        Assert.AreEqual("Anna", member.FirstName);
        Assert.AreEqual("anna@example.com", member.Email);
    }

    [TestMethod]
    public void UpdateDetails_ShouldNotChangeMembership()
    {
        var member = new Member(Id, "Anna", "Jensen", "anna@example.com");
        member.Membership.ChangeStatus(MembershipStatus.Paused);

        member.UpdateDetails("Bo", "Hansen", "bo@example.com", null, null);

        Assert.AreEqual(MembershipStatus.Paused, member.Membership.Status);
    }
}
