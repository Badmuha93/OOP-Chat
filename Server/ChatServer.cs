using System.Net;
using System.Net.Sockets;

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
        using (client)
        {
            try
            {
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, leaveOpen: true);
                using var writer = new StreamWriter(stream, leaveOpen: true) { AutoFlush = true };

                string? name = (await reader.ReadLineAsync())?.Trim();
                if (string.IsNullOrEmpty(name))
                {
                    await writer.WriteLineAsync("Введите имя пользователя");
                    return;
                }

                if (!users.TryAdd(name))
                {
                    await writer.WriteLineAsync("Это имя уже занято");
                    return;
                }

                try
                {
                    await writer.WriteLineAsync("OK");
                    Console.WriteLine($"{name} подключился");
                    await stream.CopyToAsync(Stream.Null);
                }
                finally
                {
                    users.Remove(name);
                    Console.WriteLine($"{name} отключился");
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException)
            {
                Console.WriteLine($"Соединение прервано. {ex.Message}");
            }
        }
    }
}
