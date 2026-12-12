```csharp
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

            var outgoing = Channel.CreateBounded<string>(256);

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

                Task receive = ReceiveAsync(reader, name, stop.Token);
                Task send = SendAsync(writer, outgoing.Reader, stop.Token);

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

        users.Broadcast(new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderSessionId = Guid.Empty,
            SenderName = "Система",
            SentAt = DateTimeOffset.UtcNow,
            Text = text,
            IsSystemNotification = true
        });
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
        string name,
        CancellationToken token)
    {
        Guid sessionId = Guid.NewGuid();

        while (await reader.ReadLineAsync(token) is string line)
        {
            string text = ChatProtocol.DecodeText(line).Trim();

            if (text.Length == 0)
                continue;

            users.Broadcast(new ChatMessage
            {
                Id = Guid.NewGuid(),
                SenderSessionId = sessionId,
                SenderName = name,
                SentAt = DateTimeOffset.UtcNow,
                Text = text
            });
        }
    }

    private static async Task SendAsync(
        StreamWriter writer,
        ChannelReader<string> outgoing,
        CancellationToken token)
    {
        await foreach (string line in outgoing.ReadAllAsync(token))
        {
            Console.WriteLine("Получено сообщение из канала для отправки");

            using var timeout =
                CancellationTokenSource.CreateLinkedTokenSource(token);

            timeout.CancelAfter(TimeSpan.FromSeconds(10));

            await writer.WriteLineAsync(line.AsMemory(), timeout.Token);

            Console.WriteLine("Сообщение отправлено клиенту");
        }
    }
}
```