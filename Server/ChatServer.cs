using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Channels;
using Shared;

namespace Server;

public class ChatServer
{
    private readonly ConnectedUsers users = new();

    public async Task RunAsync(int port)
    {
        using var listener = new TcpListener(IPAddress.Any, port);
        listener.Start();

        Console.WriteLine($"Сервер слушает порт {port}");

        while (true)
        {
            TcpClient client = await listener.AcceptTcpClientAsync();
            _ = HandleClientAsync(client);
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        using var connection = client;

        try
        {
            using var stream = connection.GetStream();
            using var reader = new StreamReader(stream, leaveOpen: true);
            using var writer = new StreamWriter(stream, leaveOpen: true)
            {
                AutoFlush = true
            };

            string? name = (await reader.ReadLineAsync())?.Trim();

            if (string.IsNullOrEmpty(name))
            {
                await writer.WriteLineAsync("Введите имя пользователя");
                return;
            }

            var outgoing = Channel.CreateBounded<ChatMessage>(256);

            if (!users.TryAdd(name, outgoing.Writer))
            {
                await writer.WriteLineAsync("Это имя уже занято");
                return;
            }

            try
            {
                await writer.WriteLineAsync(ChatProtocol.Accepted);

                Console.WriteLine($"{name} подключился");

                BroadcastNotification($"{name} подключился к чату");
                BroadcastUserList();

                using var stop = new CancellationTokenSource();

                var messages = new SessionMessages(name);
                Task receive = ReceiveAsync(reader, messages, outgoing.Writer, stop.Token);
                Task send = SendAsync(writer, outgoing.Reader, messages.SessionId, stop.Token);

                await Task.WhenAny(receive, send);

                stop.Cancel();

                try
                {
                    await Task.WhenAll(receive, send);
                }
                catch (OperationCanceledException)
                {
                }
                catch (IOException)
                {
                }
                catch (SocketException)
                {
                }
            }
            finally
            {
                users.Remove(name);

                Console.WriteLine($"{name} отключился");

                BroadcastNotification($"{name} отключился от чата");
                BroadcastUserList();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (
            ex is IOException or
            SocketException or
            JsonException or
            InvalidOperationException)
        {
            Console.WriteLine($"Соединение прервано. {ex.Message}");
        }
    }

    private void BroadcastNotification(string text)
    {
        Console.WriteLine($"Отправка уведомления: {text}");

        users.Broadcast(CreateNotification(text));
    }

    private static ChatMessage CreateNotification(string text)
    {
        return new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderSessionId = Guid.Empty,
            SenderName = "Система",
            SentAt = DateTimeOffset.UtcNow,
            Text = text,
            IsSystemNotification = true
        };
    }

    private void BroadcastUserList()
    {
        Console.WriteLine("Вызван BroadcastUserList");

        List<string> names = users.GetNames();

        Console.WriteLine(
            $"Участники онлайн ({names.Count}): {string.Join(", ", names)}");

        var message = new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderSessionId = Guid.Empty,
            SenderName = "Система",
            SentAt = DateTimeOffset.UtcNow,
            Text = "",
            IsUserListUpdate = true,
            ConnectedUsers = names
        };

        users.Broadcast(message);

        Console.WriteLine("Список участников отправлен в каналы клиентов");
    }

    private async Task ReceiveAsync(
        StreamReader reader,
        SessionMessages messages,
        ChannelWriter<ChatMessage> outgoing,
        CancellationToken token)
    {
        while (await reader.ReadLineAsync(token) is string line)
        {
            try
            {
                if (line.TrimStart().StartsWith('{'))
                {
                    var change = ChatProtocol.DecodeChange(line);
                    var updated = messages.Apply(change);
                    if (updated != null)
                        users.Broadcast(updated);
                    else
                        outgoing.TryWrite(CreateNotification("Нельзя изменить это сообщение"));

                    continue;
                }

                string text = ChatProtocol.DecodeText(line).Trim();
                if (text.Length > 0)
                    users.Broadcast(messages.Add(text));
            }
            catch (JsonException)
            {
                outgoing.TryWrite(CreateNotification("Неверный формат сообщения"));
            }
        }
    }

    private static async Task SendAsync(
        StreamWriter writer,
        ChannelReader<ChatMessage> outgoing,
        Guid sessionId,
        CancellationToken token)
    {
        await foreach (var message in outgoing.ReadAllAsync(token))
        {
            var item = message.SenderSessionId == sessionId
                ? message with { IsOwn = true }
                : message;
            string line = ChatProtocol.EncodeMessage(item);

            using var timeout =
                CancellationTokenSource.CreateLinkedTokenSource(token);

            timeout.CancelAfter(TimeSpan.FromSeconds(10));

            await writer.WriteLineAsync(line.AsMemory(), timeout.Token);
        }
    }
}
