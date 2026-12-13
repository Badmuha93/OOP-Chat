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
    string path = GetHistoryPath(port);
    Console.WriteLine($"История чата: {path}");
    var server = new ChatServer(new JsonMessageStorage(path));
    await server.RunAsync(port);
}
catch (SocketException ex)
{
    Console.WriteLine($"Ошибка сервера. {ex.Message}");
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
{
    Console.WriteLine($"Не удалось открыть историю чата. {ex.Message}");
    Environment.ExitCode = 1;
}

static string GetHistoryPath(int port)
{
    string fileName = $"history-{port}.json";
    string settings = Path.Combine(AppContext.BaseDirectory, "history-folder.txt");
    string folder = File.Exists(settings) ? File.ReadAllText(settings).Trim() : "history";
    string directory = Path.GetFullPath(folder, AppContext.BaseDirectory);
    Directory.CreateDirectory(directory);
    string path = Path.Combine(directory, fileName);
    string previous = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OOP-Chat", fileName);
    if (!File.Exists(path) && File.Exists(previous))
        File.Copy(previous, path);

    return path;
}
