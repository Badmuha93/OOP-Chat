using System.Threading.Channels;
using Shared;

namespace Server;

public class ConnectedUsers
{
    private readonly Dictionary<string, ChannelWriter<string>> users =
        new(StringComparer.OrdinalIgnoreCase);

    public bool TryAdd(string name, ChannelWriter<string> outgoing)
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

    public List<string> GetNames()
    {
        lock (users)
        {
            return users.Keys.ToList();
        }
    }

    public void Broadcast(ChatMessage message)
    {
        string line = ChatProtocol.EncodeMessage(message);

        lock (users)
        {
            foreach (var outgoing in users.Values)
            {
                if (!outgoing.TryWrite(line))
                    outgoing.TryComplete();
            }
        }
    }
}