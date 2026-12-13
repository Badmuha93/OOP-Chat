using System.Text.Json;

namespace Shared;

public static class ChatProtocol
{
    public const string Accepted = "OK";

    public static string EncodeText(string text) => JsonSerializer.Serialize(text);

    public static string DecodeText(string line) =>
        JsonSerializer.Deserialize<string>(line) ?? throw new JsonException();

    public static string EncodeChange(MessageChange change) => JsonSerializer.Serialize(change);

    public static MessageChange DecodeChange(string line) =>
        JsonSerializer.Deserialize<MessageChange>(line) ?? throw new JsonException();

    public static string EncodeMessage(ChatMessage message) => JsonSerializer.Serialize(message);

    public static ChatMessage DecodeMessage(string line) =>
        JsonSerializer.Deserialize<ChatMessage>(line) ?? throw new JsonException();
}
