namespace MemberService.Messaging;

public interface IMemberEventPublisher
{
    Task PublishMemberDeletedAsync(
        MemberDeletedEvent memberDeletedEvent);
}

