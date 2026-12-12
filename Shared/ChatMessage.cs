namespace Shared;

public class ChatMessage
{
    public required Guid Id { get; init; }
    public required Guid SenderSessionId { get; init; }
    public required string SenderName { get; init; }
    public required string Text { get; init; }
    public required DateTimeOffset SentAt { get; init; }

    public bool IsSystemNotification { get; init; }
    public bool IsUserListUpdate { get; init; }
    public List<string>? ConnectedUsers { get; init; }
}