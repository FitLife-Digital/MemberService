namespace MemberService.Domain;

public class Member
{
    public string Id { get; private set; }
    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public string Email { get; private set; }
    public string? Phone { get; private set; }
    public string? HomeCenter { get; private set; }
    public Membership Membership { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public Member(
        string id,
        string firstName,
        string lastName,
        string email,
        string? phone = null,
        string? homeCenter = null)
    {
        Id = id;
        UpdateDetails(firstName, lastName, email, phone, homeCenter);
        Membership = new Membership(id);
        CreatedAt = DateTime.UtcNow;
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(
    nameof(FirstName),
    nameof(LastName),
    nameof(Email))]
    public void UpdateDetails(
        string firstName,
        string lastName,
        string email,
        string? phone,
        string? homeCenter)
    {
        if (string.IsNullOrWhiteSpace(firstName) ||
            firstName.Length > 100)
            throw new ArgumentException("Invalid first name.");

        if (string.IsNullOrWhiteSpace(lastName) ||
            lastName.Length > 100)
            throw new ArgumentException("Invalid last name.");

        if (!System.Net.Mail.MailAddress.TryCreate(email, out _))
            throw new ArgumentException("Invalid email.");

        FirstName = firstName;
        LastName = lastName;
        Email = email;
        Phone = phone;
        HomeCenter = homeCenter;
    }
}