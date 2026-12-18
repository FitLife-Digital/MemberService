using MemberService.Controllers;
using MemberService.Domain;
using MemberService.Dtos;
using MemberService.Messaging;
using MemberService.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Security.Claims;

namespace MemberService.Tests.Controllers;

[TestClass]
public class MembersControllerTests
{
    private Mock<IMemberRepository> _repository = null!;
    private Mock<IMemberEventPublisher> _publisher = null!;
    private MembersController _controller = null!;
    private Member _member = null!;

    
    // Initialize mocked dependencies before each test
    [TestInitialize]
    public void Setup()
    {
        _repository = new Mock<IMemberRepository>();
        _publisher = new Mock<IMemberEventPublisher>();

        _controller = new MembersController(
            _repository.Object,
            _publisher.Object,
            NullLogger<MembersController>.Instance);

        _member = new Member(
            "507f1f77bcf86cd799439011",
            "Anna",
            "Jensen",
            "anna@example.com");

        SetUser("Admin");
    }

    // Create an authenticated test user
    private void SetUser(string role, string? memberId = null)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Role, role),
            new Claim(ClaimTypes.NameIdentifier, "test-user")
        };

        if (memberId != null)
        {
            claims.Add(new Claim("memberId", memberId));
        }

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity(claims, "Test"))
            }
        };
    }

    // Verify that all members are returned
    [TestMethod]
    public async Task GetAll_ShouldReturnMembers()
    {
        // Arrange
        _repository.Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<Member> { _member });

        // Act
        var result = await _controller.GetAll();

        // Assert
        Assert.IsInstanceOfType<OkObjectResult>(result);

        _repository.Verify(r => r.GetAllAsync(), Times.Once);
    }

    // Verify that an existing member is returned
    [TestMethod]
    public async Task GetById_ExistingMember_ShouldReturnOk()
    {
        _repository.Setup(r => r.GetByIdAsync(_member.Id))
            .ReturnsAsync(_member);

        var result = await _controller.GetById(_member.Id);

        Assert.IsInstanceOfType<OkObjectResult>(result);

        var response = (OkObjectResult)result;
        Assert.AreEqual(_member, response.Value);
    }

    // Verify that a missing member returns NotFound
    [TestMethod]
    public async Task GetById_MissingMember_ShouldReturnNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(_member.Id))
            .ReturnsAsync((Member?)null);

        var result = await _controller.GetById(_member.Id);

        Assert.IsInstanceOfType<NotFoundResult>(result);
    }

    // Prevent members from accessing other members
    [TestMethod]
    public async Task GetById_OtherMember_ShouldReturnForbid()
    {
        SetUser("Member", "another-member");

        var result = await _controller.GetById(_member.Id);

        Assert.IsInstanceOfType<ForbidResult>(result);

        _repository.Verify(
            r => r.GetByIdAsync(It.IsAny<string>()),
            Times.Never);
    }

    // Verify successful member creation
    [TestMethod]
    public async Task Create_NewMember_ShouldReturnCreated()
    {
        var request = new CreateMemberRequest(
            "Anna", "Jensen", "anna@example.com",
            null, null);

        _repository.Setup(r => r.GetByEmailAsync(request.Email))
            .ReturnsAsync((Member?)null);

        _repository.Setup(r => r.CreateAsync(It.IsAny<Member>()))
            .Returns(Task.CompletedTask);

        var result = await _controller.Create(request);

        Assert.IsInstanceOfType<CreatedAtActionResult>(result);

        _repository.Verify(
            r => r.CreateAsync(It.Is<Member>(
                m => m.Email == request.Email)),
            Times.Once);
    }

    // Prevent duplicate email addresses
    [TestMethod]
    public async Task Create_DuplicateEmail_ShouldReturnConflict()
    {
        var request = new CreateMemberRequest(
            "Anna", "Jensen", _member.Email,
            null, null);

        _repository.Setup(r => r.GetByEmailAsync(request.Email))
            .ReturnsAsync(_member);

        var result = await _controller.Create(request);

        Assert.IsInstanceOfType<ConflictObjectResult>(result);

        _repository.Verify(
            r => r.CreateAsync(It.IsAny<Member>()),
            Times.Never);
    }

    // Verify that a member can access their own membership
    [TestMethod]
    public async Task GetMembership_OwnMembership_ShouldReturnOk()
    {
        SetUser("Member", _member.Id);

        _repository.Setup(r => r.GetByIdAsync(_member.Id))
            .ReturnsAsync(_member);

        var result = await _controller.GetMembership(_member.Id);

        Assert.IsInstanceOfType<OkObjectResult>(result);

        var response = (OkObjectResult)result;
        Assert.AreEqual(_member.Membership, response.Value);
    }

    // Verify that membership status can be updated
    [TestMethod]
    public async Task UpdateMembershipStatus_Paused_ShouldReturnOk()
    {
        _repository.Setup(r => r.GetByIdAsync(_member.Id))
            .ReturnsAsync(_member);

        _repository.Setup(r => r.UpdateAsync(_member))
            .Returns(Task.CompletedTask);

        var request = new UpdateMembershipStatusRequest(
            MembershipStatus.Paused);

        var result = await _controller.UpdateMembershipStatus(
            _member.Id, request);

        Assert.IsInstanceOfType<OkObjectResult>(result);
        Assert.AreEqual(
            MembershipStatus.Paused,
            _member.Membership.Status);

        Assert.IsFalse(_member.Membership.IsActive);

        _repository.Verify(
            r => r.UpdateAsync(_member), Times.Once);
    }

    // Reject a missing membership status
    [TestMethod]
    public async Task UpdateMembershipStatus_MissingStatus_ShouldReturnBadRequest()
    {
        _repository.Setup(r => r.GetByIdAsync(_member.Id))
            .ReturnsAsync(_member);

        var request = new UpdateMembershipStatusRequest(null);

        var result = await _controller.UpdateMembershipStatus(
            _member.Id, request);

        Assert.IsInstanceOfType<BadRequestObjectResult>(result);

        _repository.Verify(
            r => r.UpdateAsync(It.IsAny<Member>()),
            Times.Never);
    }

    // Reject an invalid membership status
    [TestMethod]
    public async Task UpdateMembershipStatus_InvalidStatus_ShouldReturnBadRequest()
    {
        _repository.Setup(r => r.GetByIdAsync(_member.Id))
            .ReturnsAsync(_member);

        var request = new UpdateMembershipStatusRequest(
            (MembershipStatus)999);

        var result = await _controller.UpdateMembershipStatus(
            _member.Id, request);

        Assert.IsInstanceOfType<BadRequestObjectResult>(result);

        _repository.Verify(
            r => r.UpdateAsync(It.IsAny<Member>()),
            Times.Never);
    }

    // Verify member deletion and event publishing
    [TestMethod]
    public async Task Delete_ExistingMember_ShouldPublishEvent()
    {
        _repository.Setup(r => r.GetByIdAsync(_member.Id))
            .ReturnsAsync(_member);

        _repository.Setup(r => r.DeleteAsync(_member.Id))
            .Returns(Task.CompletedTask);

        _publisher.Setup(p => p.PublishMemberDeletedAsync(
            It.IsAny<MemberDeletedEvent>()))
            .Returns(Task.CompletedTask);

        var result = await _controller.Delete(_member.Id);

        Assert.IsInstanceOfType<NoContentResult>(result);

        _repository.Verify(
            r => r.DeleteAsync(_member.Id), Times.Once);

        _publisher.Verify(
            p => p.PublishMemberDeletedAsync(
                It.Is<MemberDeletedEvent>(e =>
                    e.EventType == "MemberDeleted" &&
                    e.Source == "MemberService" &&
                    e.Data.MemberId == _member.Id &&
                    e.Data.DeletedBy == "test-user")),
            Times.Once);
    }

    // Prevent event publishing when the member does not exist
    [TestMethod]
    public async Task Delete_MissingMember_ShouldReturnNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(_member.Id))
            .ReturnsAsync((Member?)null);

        var result = await _controller.Delete(_member.Id);

        Assert.IsInstanceOfType<NotFoundResult>(result);

        _repository.Verify(
            r => r.DeleteAsync(It.IsAny<string>()),
            Times.Never);

        _publisher.Verify(
            p => p.PublishMemberDeletedAsync(
                It.IsAny<MemberDeletedEvent>()),
            Times.Never);
    }
    // Verify that a trainer can retrieve all members for class rosters
    [TestMethod]
    public async Task GetAll_AsTrainer_ShouldReturnMembers()
    {
        SetUser("Trainer");
        _repository.Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<Member> { _member });

        var result = await _controller.GetAll();

        Assert.IsInstanceOfType<OkObjectResult>(result);
        _repository.Verify(r => r.GetAllAsync(), Times.Once);
    }

    // Verify that a trainer can retrieve a specific member by ID
    [TestMethod]
    public async Task GetById_AsTrainer_ShouldReturnOk()
    {
        SetUser("Trainer");
        _repository.Setup(r => r.GetByIdAsync(_member.Id))
            .ReturnsAsync(_member);

        var result = await _controller.GetById(_member.Id);

        Assert.IsInstanceOfType<OkObjectResult>(result);
        var response = (OkObjectResult)result;
        Assert.AreEqual(_member, response.Value);
    }

}