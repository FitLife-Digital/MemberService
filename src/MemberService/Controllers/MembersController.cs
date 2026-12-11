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

    public MembersController(
        IMemberRepository repository,
        IMemberEventPublisher publisher)
    {
        _repository = repository;
        _publisher = publisher;
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAll()
    {
        return Ok(await _repository.GetAllAsync());
    }

    [HttpGet("me")]
    [Authorize(Roles = "Member")]
    public async Task<IActionResult> GetMe()
    {
        var memberId = User.FindFirst("memberId")?.Value;

        if (memberId == null)
            return Forbid();

        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
            return NotFound();

        return Ok(member);
    }

    [HttpGet("{memberId}")]
    [Authorize(Roles = "Admin,Member")]
    public async Task<IActionResult> GetById(string memberId)
    {
        if (!User.IsInRole("Admin") &&
            User.FindFirst("memberId")?.Value != memberId)
        {
            return Forbid();
        }

        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
            return NotFound();

        return Ok(member);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(
        CreateMemberRequest request)
    {
        var existingMember = await _repository
            .GetByEmailAsync(request.Email);

        if (existingMember != null)
            return Conflict("Email already exists.");

        var member = new Member(
            ObjectId.GenerateNewId().ToString(),
            request.FirstName,
            request.LastName,
            request.Email,
            request.Phone,
            request.HomeCenter);

        await _repository.CreateAsync(member);

        return CreatedAtAction(
            nameof(GetById),
            new { memberId = member.Id },
            member);
    }

    [HttpPut("{memberId}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(
        string memberId, UpdateMemberRequest request)
    {
        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
            return NotFound();

        var existingMember = await _repository
            .GetByEmailAsync(request.Email);

        if (existingMember != null &&
            existingMember.Id != memberId)
        {
            return Conflict("Email already exists.");
        }

        member.UpdateDetails(
            request.FirstName,
            request.LastName,
            request.Email,
            request.Phone,
            request.HomeCenter);

        await _repository.UpdateAsync(member);

        return Ok(member);
    }

    [HttpGet("{memberId}/membership")]
    [Authorize(Roles = "Admin,Member")]
    public async Task<IActionResult> GetMembership(
        string memberId)
    {
        if (!User.IsInRole("Admin") &&
            User.FindFirst("memberId")?.Value != memberId)
        {
            return Forbid();
        }

        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
            return NotFound();

        return Ok(member.Membership);
    }

    [HttpPatch("{memberId}/membership")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateMembershipStatus(
        string memberId,
        UpdateMembershipStatusRequest request)
    {
        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
            return NotFound();

        if (request.Status == null)
            return BadRequest("Membership status is required.");

        if (!Enum.IsDefined(request.Status.Value))
            return BadRequest("Invalid membership status.");

        member.Membership.ChangeStatus(request.Status.Value);

        await _repository.UpdateAsync(member);

        return Ok(member.Membership);
    }

    [HttpDelete("{memberId}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(string memberId)
    {
        var member = await _repository.GetByIdAsync(memberId);

        if (member == null)
            return NotFound();

        var deletedBy = User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        await _repository.DeleteAsync(memberId);

        var memberDeleted = new MemberDeletedEvent(
            Guid.NewGuid(),
            "MemberDeleted",
            "1.0.0",
            DateTime.UtcNow,
            "MemberService",
            HttpContext.TraceIdentifier,
            new MemberDeletedData(memberId, deletedBy));

        await _publisher.PublishMemberDeletedAsync(memberDeleted);

        return NoContent();
    }
}