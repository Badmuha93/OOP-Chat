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
        Console.WriteLine("Вызван BroadcastUserList");

        lock (users)
        {
            List<string> names = users.Keys.ToList();

            Console.WriteLine(
                $"Участники онлайн ({names.Count}): {string.Join(", ", names)}");

            BroadcastCore(new ChatMessage
            {
                Id = Guid.NewGuid(),
                SenderSessionId = Guid.Empty,
                SenderName = "Система",
                SentAt = DateTimeOffset.UtcNow,
                Text = "",
                IsUserListUpdate = true,
                ConnectedUsers = names
            });
        }

        Console.WriteLine("Список участников отправлен в каналы клиентов");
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
