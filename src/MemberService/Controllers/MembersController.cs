using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MemberService.Domain;
using MemberService.Repositories;
using MemberService.Dtos;
using MemberService.Messaging;
using System.Security.Claims;
using MongoDB.Bson;

namespace MemberService.Controllers;

[ApiController]
[Route("api/members")]
[Authorize]
public class MembersController : ControllerBase
{
    private readonly IMemberRepository _repository;
    private readonly IMemberEventPublisher _publisher;
    private readonly ILogger<MembersController> _logger;

    // Inject repository, event publisher and logger
    public MembersController(
        IMemberRepository repository,
        IMemberEventPublisher publisher,
        ILogger<MembersController> logger)
    {
        _repository = repository;
        _publisher = publisher;
        _logger = logger;
    }

    // Get all members as an admin or trainer
    [HttpGet]
    [Authorize(Roles = "Admin,Trainer")]
    public async Task<IActionResult> GetAll()
    {
        return Ok(await _repository.GetAllAsync());
    }

    // Get the authenticated member
    [HttpGet("me")]
    [Authorize(Roles = "Member")]
    public async Task<IActionResult> GetMe()
    {
        var memberId = User.FindFirst("memberId")?.Value;

        if (memberId == null)
        {
            _logger.LogWarning("Member ID claim is missing");
            return Forbid();
        }

        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
        {
            _logger.LogWarning("Member not found");
            return NotFound();
        }

        return Ok(member);
    }

    // Get a member by ID
    [HttpGet("{memberId}")]
    [Authorize(Roles = "Admin,Trainer,Member")]
    public async Task<IActionResult> GetById(string memberId)
    {
        var isStaff = User.IsInRole("Admin") || User.IsInRole("Trainer");

        if (!isStaff &&
            User.FindFirst("memberId")?.Value != memberId)
        {
            _logger.LogWarning("Unauthorized access to member details");
            return Forbid();
        }

        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
        {
            _logger.LogWarning("Member not found");
            return NotFound();
        }

        return Ok(member);
    }

    // Create a new member
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(
        CreateMemberRequest request)
    {
        var existingMember = await _repository
            .GetByEmailAsync(request.Email);

        if (existingMember != null)
        {
            _logger.LogWarning(
                "Member creation failed: email already exists");

            return Conflict("Email already exists.");
        }

        var member = new Member(
            ObjectId.GenerateNewId().ToString(),
            request.FirstName,
            request.LastName,
            request.Email,
            request.Phone,
            request.HomeCenter);

        await _repository.CreateAsync(member);

        _logger.LogInformation("Member created successfully");

        return CreatedAtAction(
            nameof(GetById),
            new { memberId = member.Id },
            member);
    }

    // Update member details
    [HttpPut("{memberId}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(
        string memberId, UpdateMemberRequest request)
    {
        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
        {
            _logger.LogWarning("Member update failed: member not found");
            return NotFound();
        }

        var existingMember = await _repository
            .GetByEmailAsync(request.Email);

        if (existingMember != null &&
            existingMember.Id != memberId)
        {
            _logger.LogWarning(
                "Member update failed: email already exists");

            return Conflict("Email already exists.");
        }

        member.UpdateDetails(
            request.FirstName,
            request.LastName,
            request.Email,
            request.Phone,
            request.HomeCenter);

        await _repository.UpdateAsync(member);

        _logger.LogInformation("Member updated successfully");

        return Ok(member);
    }

    // Get membership details
    [HttpGet("{memberId}/membership")]
    [Authorize(Roles = "Admin,Member")]
    public async Task<IActionResult> GetMembership(
        string memberId)
    {
        if (!User.IsInRole("Admin") &&
            User.FindFirst("memberId")?.Value != memberId)
        {
            _logger.LogWarning(
                "Unauthorized access to membership details");

            return Forbid();
        }

        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
        {
            _logger.LogWarning("Membership lookup failed: member not found");
            return NotFound();
        }

        return Ok(member.Membership);
    }

    // Update membership status
    [HttpPatch("{memberId}/membership")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateMembershipStatus(
        string memberId,
        UpdateMembershipStatusRequest request)
    {
        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
        {
            _logger.LogWarning(
                "Membership update failed: member not found");

            return NotFound();
        }

        if (request.Status == null)
        {
            _logger.LogWarning("Membership status is missing");
            return BadRequest("Membership status is required.");
        }

        if (!Enum.IsDefined(request.Status.Value))
        {
            _logger.LogWarning("Invalid membership status");
            return BadRequest("Invalid membership status.");
        }

        try
        {
            member.Membership.ChangeStatus(request.Status.Value);
        }
        catch (InvalidOperationException ex)
        {
            // Domain rule violated, e.g. reactivating a cancelled membership
            _logger.LogWarning("Membership status change rejected: {Reason}", ex.Message);
            return Conflict(ex.Message);
        }

        await _repository.UpdateAsync(member);

        _logger.LogInformation(
            "Membership status changed to {Status}",
            request.Status.Value);

        return Ok(member.Membership);
    }

    // Delete a member and publish a MemberDeleted event
    [HttpDelete("{memberId}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(string memberId)
    {
        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
        {
            _logger.LogWarning("Member deletion failed: member not found");
            return NotFound();
        }

        var deletedBy = User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        await _repository.DeleteAsync(memberId);

        _logger.LogInformation("Member deleted successfully");

        // Create the MemberDeleted event
        var memberDeleted = new MemberDeletedEvent(
            Guid.NewGuid(),
            "MemberDeleted",
            "1.0.0",
            DateTime.UtcNow,
            "MemberService",
            HttpContext.TraceIdentifier,
            new MemberDeletedData(memberId, deletedBy));

        // Publish the event to RabbitMQ
        await _publisher.PublishMemberDeletedAsync(memberDeleted);

        _logger.LogInformation(
            "MemberDeleted event published successfully");

        return NoContent();
    }
}
