using Shared;

namespace Server;

public interface IMessageStorage
{
    IReadOnlyList<ChatMessage> Load();
    Task SaveAsync(IReadOnlyList<ChatMessage> messages);
}
