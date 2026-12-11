namespace MemberService.Messaging;

public record MemberDeletedEvent(
    Guid EventId,
    string EventType,
    string EventVersion,
    DateTime OccurredAt,
    string Source,
    string? CorrelationId,
    MemberDeletedData Data
);

public record MemberDeletedData(
    string MemberId,
    string? DeletedBy
);