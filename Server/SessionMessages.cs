using Shared;

namespace Server;

public class SessionMessages(string name)
{
    private readonly Dictionary<Guid, ChatMessage> messages = new();

    public Guid SessionId { get; } = Guid.NewGuid();

    public ChatMessage Add(string text)
    {
        var message = new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderSessionId = SessionId,
            SenderName = name,
            SentAt = DateTimeOffset.UtcNow,
            Text = text
        };

        messages.Add(message.Id, message);
        return message;
    }

    public ChatMessage? Apply(MessageChange change)
    {
        if (!messages.TryGetValue(change.MessageId, out var original))
            return null;

        if (change.Action == ChangeType.Delete)
        {
            messages.Remove(original.Id);
            return original with { Text = "", IsDeleted = true };
        }

        if (change.Action != ChangeType.Edit || string.IsNullOrWhiteSpace(change.Text))
            return null;

        var edited = original with { Text = change.Text.Trim(), IsEdited = true };
        messages[original.Id] = edited;
        return edited;
    }
}
