using Shared;

namespace Server;

public class ChatHistory(IMessageStorage storage)
{
    public IReadOnlyList<ChatMessage> Messages { get; private set; } = storage.Load();

    public async Task<ChatMessage> AddAsync(Guid sessionId, string name, string text)
    {
        var message = new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderSessionId = sessionId,
            SenderName = name,
            SentAt = DateTimeOffset.UtcNow,
            Text = text
        };

        await SaveAsync([.. Messages, message]);
        return message;
    }

    public async Task<ChatMessage?> ApplyAsync(Guid sessionId, MessageChange change)
    {
        var updated = Messages.ToList();
        int index = updated.FindIndex(m => m.Id == change.MessageId && m.SenderSessionId == sessionId);
        if (index < 0)
            return null;

        var original = updated[index];
        if (change.Action == ChangeType.Delete)
        {
            updated.RemoveAt(index);
            await SaveAsync(updated);
            return original with { Text = "", IsDeleted = true };
        }

        if (change.Action != ChangeType.Edit || string.IsNullOrWhiteSpace(change.Text))
            return null;

        updated[index] = original with { Text = change.Text.Trim(), IsEdited = true };
        await SaveAsync(updated);
        return updated[index];
    }

    private async Task SaveAsync(IReadOnlyList<ChatMessage> updated)
    {
        await storage.SaveAsync(updated);
        Messages = updated;
    }
}
