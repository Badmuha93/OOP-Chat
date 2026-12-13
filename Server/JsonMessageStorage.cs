using System.Text.Json;
using Shared;

namespace Server;

public class JsonMessageStorage(string path) : IMessageStorage
{
    public IReadOnlyList<ChatMessage> Load()
    {
        try
        {
            using var file = File.OpenRead(path);
            var messages = JsonSerializer.Deserialize<ChatMessage[]>(file);
            if (messages == null || messages.Any(m => m == null ||
                string.IsNullOrWhiteSpace(m.SenderName) || string.IsNullOrWhiteSpace(m.Text) ||
                m.IsDeleted || m.IsUserListUpdate || m.IsSystemNotification))
            {
                throw new JsonException("Файл истории содержит некорректные сообщения");
            }

            return messages;
        }
        catch (FileNotFoundException)
        {
            return [];
        }
    }

    public async Task SaveAsync(IReadOnlyList<ChatMessage> messages)
    {
        string temporary = path + ".tmp";
        try
        {
            await using (var file = File.Create(temporary))
            {
                await JsonSerializer.SerializeAsync(file, messages);
            }

            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    File.Move(temporary, path, overwrite: true);
                    return;
                }
                catch (Exception ex) when (attempt < 5 && ex is UnauthorizedAccessException or IOException)
                {
                    await Task.Delay(20 * (attempt + 1));
                }
            }
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
