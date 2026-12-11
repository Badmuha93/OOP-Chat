using System.IO;
using System.Net.Sockets;
using System.Windows;
using Shared;

namespace Client;

public partial class ChatWindow : Window
{
    private readonly ChatClient client;

    public ChatWindow(ChatClient client, string name)
    {
        InitializeComponent();
        this.client = client;
        UserName.Text = name;
        Title = $"Общий чат — {name}";
        client.MessageReceived += ShowMessage;
    }

    private void ShowMessage(ChatMessage message)
    {
        Dispatcher.Invoke(() =>
        {
            Messages.Items.Add(message);
            Messages.ScrollIntoView(message);
        });
    }

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        string text = MessageBox.Text.Trim();
        if (text.Length == 0)
            return;

        SendButton.IsEnabled = false;
        MessageBox.IsReadOnly = true;
        ErrorText.Text = "";

        try
        {
            await client.SendAsync(text);
            MessageBox.Clear();
        }
        catch (Exception ex) when (ex is IOException or SocketException or InvalidOperationException or OperationCanceledException)
        {
            ErrorText.Text = "Не удалось отправить сообщение";
        }
        finally
        {
            MessageBox.IsReadOnly = false;
            SendButton.IsEnabled = true;
            MessageBox.Focus();
        }
    }

    private void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        client.MessageReceived -= ShowMessage;
        base.OnClosed(e);
    }
}
