using System.IO;
using System.Net;
using System.Net.Sockets;

namespace Client;

public class ChatClient : IDisposable
{
    private readonly TcpClient socket = new();
    private readonly CancellationTokenSource stop = new();

    public async Task<string?> ConnectAsync(IPAddress address, int port, string name)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        await socket.ConnectAsync(address, port, timeout.Token);
        var stream = socket.GetStream();
        using var writer = new StreamWriter(stream, leaveOpen: true);
        using var reader = new StreamReader(stream, leaveOpen: true);

        await writer.WriteLineAsync(name.AsMemory(), timeout.Token);
        await writer.FlushAsync(timeout.Token);
        string response = await reader.ReadLineAsync(timeout.Token)
            ?? throw new IOException("Сервер закрыл соединение");

        return response == "OK" ? null : response;
    }

    public Task WaitForDisconnectAsync()
    {
        return socket.GetStream().CopyToAsync(Stream.Null, stop.Token);
    }

    public bool DisconnectRequested => stop.IsCancellationRequested;

    public void Disconnect()
    {
        stop.Cancel();
    }

    public void Dispose()
    {
        socket.Dispose();
        stop.Dispose();
    }
}
