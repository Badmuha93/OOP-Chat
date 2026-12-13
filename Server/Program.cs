using System.Net.Sockets;
using System.Text.Json;
using Server;

int port = 5000;
if (args.Length > 0 && (!int.TryParse(args[0], out port) || port < 1 || port > 65535))
{
    Console.WriteLine("Укажите порт от 1 до 65535");
    return;
}

try
{
    string directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OOP-Chat");
    Directory.CreateDirectory(directory);
    string path = Path.Combine(directory, $"history-{port}.json");
    Console.WriteLine($"История чата: {path}");
    var server = new ChatServer(new JsonMessageStorage(path));
    await server.RunAsync(port);
}
catch (SocketException ex)
{
    Console.WriteLine($"Ошибка сервера. {ex.Message}");
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
{
    Console.WriteLine($"Не удалось открыть историю чата. {ex.Message}");
    Environment.ExitCode = 1;
}
