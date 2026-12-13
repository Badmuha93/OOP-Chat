using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Shared;

namespace Client;

public class ChatClient : IDisposable
{
    private readonly TcpClient socket = new();
    private readonly CancellationTokenSource stop = new();
    private StreamReader? reader;

    public event Action<ChatMessage>? MessageReceived;
    public bool DisconnectRequested => stop.IsCancellationRequested;

    public async Task<string?> ConnectAsync(IPAddress address, int port, string name)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        await socket.ConnectAsync(address, port, timeout.Token);
        reader = new StreamReader(socket.GetStream());
        await WriteLineAsync(name, timeout.Token);
        string response = await reader.ReadLineAsync(timeout.Token)
            ?? throw new IOException("Сервер закрыл соединение");

        return response == ChatProtocol.Accepted ? null : response;
    }

    public Task SendAsync(string text)
    {
        return WriteLineAsync(ChatProtocol.EncodeText(text), stop.Token);
    }

    public Task ChangeAsync(MessageChange change)
    {
        return WriteLineAsync(ChatProtocol.EncodeChange(change), stop.Token);
    }

    private async Task WriteLineAsync(string line, CancellationToken token)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
        await socket.GetStream().WriteAsync(bytes, token);
    }

    public async Task ReceiveMessagesAsync()
    {
        if (reader == null)
            throw new InvalidOperationException("Сначала подключитесь к серверу");

        try
        {
            while (await reader.ReadLineAsync(stop.Token) is string line)
            {
                MessageReceived?.Invoke(ChatProtocol.DecodeMessage(line));
            }
        }
        catch (JsonException ex)
        {
            throw new IOException("Некорректное сообщение от сервера", ex);
        }
    }

    public void Disconnect()
    {
        stop.Cancel();
    }

    public void Dispose()
    {
        reader?.Dispose();
        socket.Dispose();
        stop.Dispose();
    }
}
