using System.ComponentModel.DataAnnotations;
using MemberService.Domain;

namespace MemberService.Dtos;

// DTO used when creating a new member.
public record CreateMemberRequest(
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [Required, EmailAddress] string Email,
    string? Phone,
    string? HomeCenter
);

// DTO used when updating an existing member.
public record UpdateMemberRequest(
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [Required, EmailAddress] string Email,
    string? Phone,
    string? HomeCenter
);

// DTO used when changing a member's membership status.
public record UpdateMembershipStatusRequest(
    [Required] MembershipStatus? Status
);

// DTO representing membership information returned by the API.
public record MembershipResponse(
    string MemberId,
    MembershipStatus Status,
    DateOnly StartDate,
    DateOnly? EndDate,
    bool IsActive
);

// DTO representing member information returned by the API.
public record MemberResponse(
    string Id,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string? HomeCenter,
    MembershipResponse Membership,
    DateTime CreatedAt
);