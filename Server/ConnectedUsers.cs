using System.Threading.Channels;
using Shared;

namespace Server;

public class ConnectedUsers
{
    private readonly Dictionary<string, ChannelWriter<ChatMessage>> users =
        new(StringComparer.OrdinalIgnoreCase);

    public bool TryAdd(string name, ChannelWriter<ChatMessage> outgoing)
    {
        lock (users)
        {
            return !string.IsNullOrWhiteSpace(name) &&
                   users.TryAdd(name, outgoing);
        }
    }

    public void Remove(string name)
    {
        lock (users)
        {
            users.Remove(name);
        }
    }

    public void BroadcastUserList()
    {
        lock (users)
        {
            BroadcastCore(new ChatMessage
            {
                Id = Guid.NewGuid(),
                SenderSessionId = Guid.Empty,
                SenderName = "Система",
                SentAt = DateTimeOffset.UtcNow,
                Text = "",
                IsUserListUpdate = true,
                ConnectedUsers = users.Keys.ToList()
            });
        }
    }

    public void Broadcast(ChatMessage message)
    {
        lock (users)
        {
            BroadcastCore(message);
        }
    }

    private void BroadcastCore(ChatMessage message)
    {
        foreach (var outgoing in users.Values)
        {
            if (!outgoing.TryWrite(message))
                outgoing.TryComplete();
        }
    }
}
