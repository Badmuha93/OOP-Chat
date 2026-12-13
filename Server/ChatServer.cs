using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Channels;
using Shared;

namespace Server;

public class ChatServer(IMessageStorage storage)
{
    private readonly ConnectedUsers users = new();
    private readonly SemaphoreSlim historyLock = new(1, 1);

    public async Task RunAsync(int port)
    {
        using var listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        var history = new ChatHistory(storage);

        Console.WriteLine($"Сервер слушает порт {port}");

        while (true)
        {
            TcpClient client = await listener.AcceptTcpClientAsync();
            _ = HandleClientAsync(client, history);
        }
    }

    private async Task HandleClientAsync(TcpClient client, ChatHistory history)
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

            IReadOnlyList<ChatMessage> previous;
            bool joined;
            await historyLock.WaitAsync();
            try
            {
                joined = users.TryAdd(name, outgoing.Writer);
                previous = history.Messages;
            }
            finally
            {
                historyLock.Release();
            }

            if (!joined)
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

                Guid sessionId = Guid.NewGuid();
                Task receive = ReceiveAsync(reader, history, name, sessionId, outgoing.Writer, stop.Token);
                Task send = SendAsync(writer, previous, outgoing.Reader, sessionId, stop.Token);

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
        ChatHistory history,
        string name,
        Guid sessionId,
        ChannelWriter<ChatMessage> outgoing,
        CancellationToken token)
    {
        while (await reader.ReadLineAsync(token) is string line)
        {
            await historyLock.WaitAsync(token);
            try
            {
                if (line.TrimStart().StartsWith('{'))
                {
                    var change = ChatProtocol.DecodeChange(line);
                    var updated = await history.ApplyAsync(sessionId, change);
                    if (updated != null)
                        users.Broadcast(updated);
                    else
                        outgoing.TryWrite(CreateNotification("Нельзя изменить это сообщение"));

                    continue;
                }

                string text = ChatProtocol.DecodeText(line).Trim();
                if (text.Length > 0)
                    users.Broadcast(await history.AddAsync(sessionId, name, text));
            }
            catch (JsonException)
            {
                outgoing.TryWrite(CreateNotification("Неверный формат сообщения"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"Ошибка записи истории. {ex.Message}");
                outgoing.TryWrite(CreateNotification("Не удалось сохранить изменения на сервере"));
            }
            finally
            {
                historyLock.Release();
            }
        }
    }

    private static async Task SendAsync(
        StreamWriter writer,
        IReadOnlyList<ChatMessage> previous,
        ChannelReader<ChatMessage> outgoing,
        Guid sessionId,
        CancellationToken token)
    {
        foreach (var message in previous)
        {
            await SendMessageAsync(writer, message with { IsHistory = true, IsOwn = false }, token);
        }

        await foreach (var message in outgoing.ReadAllAsync(token))
        {
            var item = message.SenderSessionId == sessionId
                ? message with { IsOwn = true }
                : message;
            await SendMessageAsync(writer, item, token);
        }
    }

    private static async Task SendMessageAsync(StreamWriter writer, ChatMessage message, CancellationToken token)
    {
        string line = ChatProtocol.EncodeMessage(message);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await writer.WriteLineAsync(line.AsMemory(), timeout.Token);
    }
}
