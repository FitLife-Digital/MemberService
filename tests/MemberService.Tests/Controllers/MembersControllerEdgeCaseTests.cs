using MemberService.Controllers;
using MemberService.Domain;
using MemberService.Dtos;
using MemberService.Messaging;
using MemberService.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Security.Claims;

namespace MemberService.Tests.Controllers;

// Controller tests for the paths not covered in MembersControllerTests:
// updates, the member's own profile, membership access and delete side effects.
[TestClass]
public class MembersControllerEdgeCaseTests
{
    private const string MemberId = "507f1f77bcf86cd799439011";
    private Mock<IMemberRepository> _repository = null!;
    private Mock<IMemberEventPublisher> _publisher = null!;
    private MembersController _controller = null!;
    private Member _member = null!;

    [TestInitialize]
    public void Setup()
    {
        _repository = new Mock<IMemberRepository>();
        _publisher = new Mock<IMemberEventPublisher>();
        _controller = new MembersController(_repository.Object, _publisher.Object, NullLogger<MembersController>.Instance);
        _member = new Member(MemberId, "Anna", "Jensen", "anna@example.com");
        SetUser("Admin");
    }

    private void SetUser(string role, string? memberId = null, string traceId = "trace-1")
    {
        var claims = new List<Claim> { new(ClaimTypes.Role, role), new(ClaimTypes.NameIdentifier, "admin-user") };
        if (memberId != null) claims.Add(new Claim("memberId", memberId));

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")),
                TraceIdentifier = traceId
            }
        };
    }

    private static UpdateMemberRequest UpdateRequest(string email = "bo@example.com") =>
        new("Bo", "Hansen", email, "87654321", "Aalborg");

    // ----- GetMe -----

    [TestMethod]
    public async Task GetMe_ShouldReturnOwnProfile()
    {
        SetUser("Member", MemberId);
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);

        var result = await _controller.GetMe() as OkObjectResult;

        Assert.IsNotNull(result);
        Assert.AreSame(_member, result.Value);
    }

    [TestMethod]
    public async Task GetMe_WithoutMemberIdClaim_ShouldForbid()
    {
        SetUser("Member");

        var result = await _controller.GetMe();

        Assert.IsInstanceOfType<ForbidResult>(result);
        _repository.Verify(r => r.GetByIdAsync(It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public async Task GetMe_MemberRemoved_ShouldReturnNotFound()
    {
        SetUser("Member", MemberId);
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync((Member?)null);

        var result = await _controller.GetMe();

        Assert.IsInstanceOfType<NotFoundResult>(result);
    }

    // ----- GetById -----

    [TestMethod]
    public async Task GetById_MemberReadingOwnProfile_ShouldReturnOk()
    {
        SetUser("Member", MemberId);
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);

        var result = await _controller.GetById(MemberId);

        Assert.IsInstanceOfType<OkObjectResult>(result);
    }

    // ----- Create -----

    [TestMethod]
    public async Task Create_ShouldPersistMemberWithRequestValues()
    {
        Member? saved = null;
        _repository.Setup(r => r.GetByEmailAsync("bo@example.com")).ReturnsAsync((Member?)null);
        _repository.Setup(r => r.CreateAsync(It.IsAny<Member>())).Callback<Member>(m => saved = m).Returns(Task.CompletedTask);

        await _controller.Create(new CreateMemberRequest("Bo", "Hansen", "bo@example.com", "1", "Aalborg"));

        Assert.IsNotNull(saved);
        Assert.AreEqual("Bo", saved.FirstName);
        Assert.AreEqual("Aalborg", saved.HomeCenter);
        Assert.AreEqual(24, saved.Id.Length, "Id should be a generated MongoDB ObjectId");
        Assert.IsTrue(saved.Membership.IsActive);
    }

    [TestMethod]
    public async Task Create_ShouldPointLocationToGetById()
    {
        _repository.Setup(r => r.GetByEmailAsync(It.IsAny<string>())).ReturnsAsync((Member?)null);

        var result = await _controller.Create(new CreateMemberRequest("Bo", "Hansen", "bo@example.com", null, null)) as CreatedAtActionResult;

        Assert.IsNotNull(result);
        Assert.AreEqual(nameof(MembersController.GetById), result.ActionName);
        Assert.IsTrue(result.RouteValues!.ContainsKey("memberId"));
    }

    [TestMethod]
    public async Task Create_DuplicateEmail_ShouldNotPersist()
    {
        _repository.Setup(r => r.GetByEmailAsync("anna@example.com")).ReturnsAsync(_member);

        await _controller.Create(new CreateMemberRequest("A", "B", "anna@example.com", null, null));

        _repository.Verify(r => r.CreateAsync(It.IsAny<Member>()), Times.Never);
    }

    // ----- Update -----

    [TestMethod]
    public async Task Update_ShouldChangeDetailsAndSave()
    {
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);
        _repository.Setup(r => r.GetByEmailAsync("bo@example.com")).ReturnsAsync((Member?)null);

        var result = await _controller.Update(MemberId, UpdateRequest()) as OkObjectResult;

        Assert.IsNotNull(result);
        Assert.AreEqual("Bo", _member.FirstName);
        Assert.AreEqual("bo@example.com", _member.Email);
        _repository.Verify(r => r.UpdateAsync(_member), Times.Once);
    }

    [TestMethod]
    public async Task Update_KeepingOwnEmail_ShouldNotConflict()
    {
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);
        _repository.Setup(r => r.GetByEmailAsync("anna@example.com")).ReturnsAsync(_member);

        var result = await _controller.Update(MemberId, UpdateRequest("anna@example.com"));

        Assert.IsInstanceOfType<OkObjectResult>(result);
    }

    [TestMethod]
    public async Task Update_EmailUsedByAnotherMember_ShouldReturnConflict()
    {
        var other = new Member("507f1f77bcf86cd799439012", "Bo", "Hansen", "bo@example.com");
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);
        _repository.Setup(r => r.GetByEmailAsync("bo@example.com")).ReturnsAsync(other);

        var result = await _controller.Update(MemberId, UpdateRequest());

        Assert.IsInstanceOfType<ConflictObjectResult>(result);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Member>()), Times.Never);
    }

    [TestMethod]
    public async Task Update_UnknownMember_ShouldReturnNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync((Member?)null);

        var result = await _controller.Update(MemberId, UpdateRequest());

        Assert.IsInstanceOfType<NotFoundResult>(result);
    }

    // ----- Membership -----

    [TestMethod]
    public async Task GetMembership_OtherMember_ShouldForbid()
    {
        SetUser("Member", "507f1f77bcf86cd799439099");

        var result = await _controller.GetMembership(MemberId);

        Assert.IsInstanceOfType<ForbidResult>(result);
        _repository.Verify(r => r.GetByIdAsync(It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public async Task GetMembership_AdminUnknownMember_ShouldReturnNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync((Member?)null);

        var result = await _controller.GetMembership(MemberId);

        Assert.IsInstanceOfType<NotFoundResult>(result);
    }

    [TestMethod]
    public async Task UpdateMembershipStatus_UnknownMember_ShouldReturnNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync((Member?)null);

        var result = await _controller.UpdateMembershipStatus(MemberId, new UpdateMembershipStatusRequest(MembershipStatus.Paused));

        Assert.IsInstanceOfType<NotFoundResult>(result);
    }

    [TestMethod]
    public async Task UpdateMembershipStatus_Cancelled_ShouldSetEndDateAndSave()
    {
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);

        var result = await _controller.UpdateMembershipStatus(MemberId, new UpdateMembershipStatusRequest(MembershipStatus.Cancelled)) as OkObjectResult;

        Assert.IsNotNull(result);
        Assert.IsNotNull(_member.Membership.EndDate);
        _repository.Verify(r => r.UpdateAsync(_member), Times.Once);
    }

    [TestMethod]
    public async Task UpdateMembershipStatus_ReactivatingCancelled_ShouldReturnConflictAndNotSave()
    {
        _member.Membership.ChangeStatus(MembershipStatus.Cancelled);
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);

        var result = await _controller.UpdateMembershipStatus(MemberId, new UpdateMembershipStatusRequest(MembershipStatus.Active));

        Assert.IsInstanceOfType<ConflictObjectResult>(result);
        Assert.AreEqual(MembershipStatus.Cancelled, _member.Membership.Status);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Member>()), Times.Never);
    }

    // ----- Delete -----

    [TestMethod]
    public async Task Delete_ShouldRemoveFromRepositoryBeforePublishing()
    {
        var order = new List<string>();
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);
        _repository.Setup(r => r.DeleteAsync(MemberId)).Callback(() => order.Add("delete")).Returns(Task.CompletedTask);
        _publisher.Setup(p => p.PublishMemberDeletedAsync(It.IsAny<MemberDeletedEvent>())).Callback(() => order.Add("publish")).Returns(Task.CompletedTask);

        await _controller.Delete(MemberId);

        CollectionAssert.AreEqual(new[] { "delete", "publish" }, order);
    }

    [TestMethod]
    public async Task Delete_EventShouldCarryContractFields()
    {
        MemberDeletedEvent? published = null;
        SetUser("Admin", traceId: "trace-42");
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);
        _publisher.Setup(p => p.PublishMemberDeletedAsync(It.IsAny<MemberDeletedEvent>()))
            .Callback<MemberDeletedEvent>(e => published = e).Returns(Task.CompletedTask);

        await _controller.Delete(MemberId);

        Assert.IsNotNull(published);
        Assert.AreEqual("MemberDeleted", published.EventType);
        Assert.AreEqual("1.0.0", published.EventVersion);
        Assert.AreEqual("MemberService", published.Source);
        Assert.AreEqual("trace-42", published.CorrelationId);
        Assert.AreEqual(MemberId, published.Data.MemberId);
        Assert.AreEqual("admin-user", published.Data.DeletedBy);
        Assert.AreNotEqual(Guid.Empty, published.EventId);
    }

    [TestMethod]
    public async Task Delete_UnknownMember_ShouldNotDeleteOrPublish()
    {
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync((Member?)null);

        await _controller.Delete(MemberId);

        _repository.Verify(r => r.DeleteAsync(It.IsAny<string>()), Times.Never);
        _publisher.Verify(p => p.PublishMemberDeletedAsync(It.IsAny<MemberDeletedEvent>()), Times.Never);
    }

    [TestMethod]
    public async Task Delete_PublisherFails_ShouldSurfaceError()
    {
        _repository.Setup(r => r.GetByIdAsync(MemberId)).ReturnsAsync(_member);
        _publisher.Setup(p => p.PublishMemberDeletedAsync(It.IsAny<MemberDeletedEvent>())).ThrowsAsync(new InvalidOperationException("broker down"));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _controller.Delete(MemberId));
    }
}
