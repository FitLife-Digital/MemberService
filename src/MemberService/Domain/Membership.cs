namespace MemberService.Domain;

public class Membership
{
    public string MemberId { get; private set; }
    public MembershipStatus Status { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }

    public bool IsActive =>
        Status == MembershipStatus.Active &&
        (EndDate == null ||
         EndDate >= DateOnly.FromDateTime(DateTime.UtcNow));

    public Membership(string memberId)
    {
        if (string.IsNullOrWhiteSpace(memberId))
            throw new ArgumentException("Invalid member ID.");

        MemberId = memberId;
        Status = MembershipStatus.Active;
        StartDate = DateOnly.FromDateTime(DateTime.UtcNow);
    }

    public void ChangeStatus(MembershipStatus status)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentException("Invalid membership status.");

        if (Status == MembershipStatus.Cancelled &&
            status == MembershipStatus.Active)
        {
            throw new InvalidOperationException(
                "A cancelled membership cannot be reactivated.");
        }

        Status = status;

        EndDate = status == MembershipStatus.Cancelled
            ? DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(1)
            : null;
    }
}


