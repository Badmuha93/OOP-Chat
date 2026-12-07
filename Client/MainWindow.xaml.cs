using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Windows;

namespace Client;

public partial class MainWindow : Window
{
    private ChatClient? client;

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (client != null)
        {
            ConnectButton.IsEnabled = false;
            client.Disconnect();
            return;
        }

        string ip = AddressBox.Text.Trim();
        if (!IPAddress.TryParse(ip, out var address) || address.ToString() != ip ||
            address.AddressFamily != AddressFamily.InterNetwork)
        {
            StatusText.Text = "Введите IPv4-адрес сервера";
            return;
        }

        if (!int.TryParse(PortBox.Text, out int port) || port < 1 || port > 65535)
        {
            StatusText.Text = "Введите порт от 1 до 65535";
            return;
        }

        string name = NameBox.Text.Trim();
        if (string.IsNullOrEmpty(name) || name.Contains('\r') || name.Contains('\n'))
        {
            StatusText.Text = "Введите имя пользователя";
            return;
        }

        client = new ChatClient();
        AddressBox.IsEnabled = PortBox.IsEnabled = NameBox.IsEnabled = false;
        ConnectButton.Content = "Отключиться";
        StatusText.Text = "Подключаемся…";

        ChatWindow? chat = null;
        void ChatClosed(object? sender, EventArgs e) => client?.Disconnect();
        try
        {
            string? error = await client.ConnectAsync(address, port, name);
            if (error != null)
            {
                StatusText.Text = error;
                return;
            }

            chat = new ChatWindow(client, name);
            chat.Closed += ChatClosed;
            chat.Show();
            Hide();
            await client.ReceiveMessagesAsync();
            StatusText.Text = "Сервер закрыл соединение";
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Время подключения истекло";
        }
        catch (Exception ex) when (ex is IOException or SocketException or InvalidOperationException)
        {
            StatusText.Text = chat != null
                ? "Соединение с сервером потеряно"
                : "Ошибка соединения. Проверьте адрес, порт и доступность сервера";
        }
        finally
        {
            if (client.DisconnectRequested)
                StatusText.Text = "Вы отключились";

            if (chat != null)
            {
                chat.Closed -= ChatClosed;
                Show();
                if (chat.IsVisible)
                    chat.Close();
                Activate();
            }

            client.Dispose();
            client = null;
            AddressBox.IsEnabled = PortBox.IsEnabled = NameBox.IsEnabled = true;
            ConnectButton.Content = "Подключиться";
            ConnectButton.IsEnabled = true;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        client?.Disconnect();
        base.OnClosed(e);
    }
}
