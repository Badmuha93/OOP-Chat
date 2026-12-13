using System.IO;
using System.Net.Sockets;
using System.Windows;
using Shared;

namespace Client;

public partial class ChatWindow : Window
{
    private readonly ChatClient client;
    private CancellationTokenSource? notificationCts;
    private bool isClosed;

    public ChatWindow(ChatClient client, string name)
    {
        InitializeComponent();

        this.client = client;

        UserName.Text = name;
        Title = $"Общий чат — {name}";

        client.MessageReceived += ShowMessage;
    }

    private async void ShowMessage(ChatMessage message)
    {
        if (message.IsUserListUpdate)
        {
            await Dispatcher.InvokeAsync(() =>
            {
                if (isClosed)
                    return;

                UsersList.Items.Clear();

                if (message.ConnectedUsers == null)
                    return;

                foreach (string user in message.ConnectedUsers)
                {
                    UsersList.Items.Add(user);
                }
            });

            return;
        }

        if (message.IsSystemNotification)
        {
            var currentCts = new CancellationTokenSource();

            await Dispatcher.InvokeAsync(() =>
            {
                if (isClosed)
                {
                    currentCts.Cancel();
                    return;
                }

                notificationCts?.Cancel();
                notificationCts = currentCts;

                NotificationText.Text = message.Text;
                NotificationPanel.Visibility = Visibility.Visible;
            });

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), currentCts.Token);
            }
            catch (OperationCanceledException)
            {
                currentCts.Dispose();
                return;
            }

            await Dispatcher.InvokeAsync(() =>
            {
                if (!isClosed && ReferenceEquals(notificationCts, currentCts))
                {
                    NotificationPanel.Visibility = Visibility.Collapsed;
                    notificationCts = null;
                }
            });

            currentCts.Dispose();
            return;
        }

        await Dispatcher.InvokeAsync(() =>
        {
            if (isClosed)
                return;

            if (message.IsDeleted || message.IsEdited)
            {
                for (int i = 0; i < Messages.Items.Count; i++)
                {
                    if (Messages.Items[i] is not ChatMessage current || current.Id != message.Id)
                        continue;

                    if (message.IsDeleted)
                        Messages.Items.RemoveAt(i);
                    else
                        Messages.Items[i] = message;

                    break;
                }

                return;
            }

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
        catch (Exception ex) when (
            ex is IOException or
            SocketException or
            InvalidOperationException or
            OperationCanceledException)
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
        isClosed = true;

        notificationCts?.Cancel();
        notificationCts = null;

        client.MessageReceived -= ShowMessage;

        base.OnClosed(e);
    }
}
