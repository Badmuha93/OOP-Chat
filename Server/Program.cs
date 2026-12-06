using System.Net.Sockets;
using Server;

int port = 5000;
if (args.Length > 0 && (!int.TryParse(args[0], out port) || port < 1 || port > 65535))
{
    Console.WriteLine("Укажите порт от 1 до 65535");
    return;
}

try
{
    var server = new ChatServer();
    await server.RunAsync(port);
}
catch (SocketException ex)
{
    Console.WriteLine($"Ошибка сервера. {ex.Message}");
}
