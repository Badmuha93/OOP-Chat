using System.IO;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Input;
using Shared;

namespace Client;

public partial class ChatWindow : Window
{
    private readonly ChatClient client;
    private Guid? editingId;
    private Guid? deletingId;
    private string draft = "";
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

            if (message.IsDeleted || (message.IsEdited && !message.IsHistory))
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
            if (editingId == null && deletingId == null)
                Messages.ScrollIntoView(message);
        });
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ChatMessage { IsOwn: true } message })
            return;

        draft = MessageBox.Text;
        editingId = message.Id;
        EditPanel.Visibility = Visibility.Visible;
        SendButton.Content = "Сохранить";
        ErrorText.Text = "";
        MessageBox.Text = message.Text;
        MessageBox.Focus();
        MessageBox.CaretIndex = MessageBox.Text.Length;
    }

    private void FinishEdit()
    {
        editingId = null;
        EditPanel.Visibility = Visibility.Collapsed;
        SendButton.Content = "Отправить";
        ErrorText.Text = "";
        MessageBox.Text = draft;
        MessageBox.Focus();
        MessageBox.CaretIndex = draft.Length;
    }

    private void CancelEdit_Click(object sender, RoutedEventArgs e) => FinishEdit();

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ChatMessage { IsOwn: true } message })
            return;

        deletingId = message.Id;
        ErrorText.Text = "";
        DeletePreview.Text = message.Text;
        Composer.Visibility = Visibility.Collapsed;
        DeletePanel.Visibility = Visibility.Visible;
        CancelDeleteButton.Focus();
    }

    private void FinishDelete()
    {
        deletingId = null;
        DeletePreview.Text = "";
        DeletePanel.Visibility = Visibility.Collapsed;
        Composer.Visibility = Visibility.Visible;
        MessageBox.Focus();
    }

    private void CancelDelete_Click(object sender, RoutedEventArgs e) => FinishDelete();

    private async void ConfirmDelete_Click(object sender, RoutedEventArgs e)
    {
        if (deletingId is not Guid id)
            return;

        DeletePanel.IsEnabled = false;
        try
        {
            await client.ChangeAsync(new MessageChange(id, ChangeType.Delete));
        }
        catch (Exception ex) when (ex is IOException or SocketException or InvalidOperationException or OperationCanceledException)
        {
            ErrorText.Text = "Не удалось удалить сообщение";
        }
        finally
        {
            DeletePanel.IsEnabled = true;
            FinishDelete();
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        if (editingId != null && SendButton.IsEnabled)
            FinishEdit();
        else if (deletingId != null && DeletePanel.IsEnabled)
            FinishDelete();
        else
            return;

        e.Handled = true;
    }

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        if (deletingId != null)
            return;

        string text = MessageBox.Text.Trim();

        if (text.Length == 0)
        {
            if (editingId != null)
                ErrorText.Text = "Введите текст сообщения";
            return;
        }

        SendButton.IsEnabled = false;
        CancelEditButton.IsEnabled = false;
        MessageBox.IsReadOnly = true;
        ErrorText.Text = "";

        try
        {
            if (editingId is Guid id)
            {
                await client.ChangeAsync(new MessageChange(id, ChangeType.Edit, text));
                FinishEdit();
            }
            else
            {
                await client.SendAsync(text);
                MessageBox.Clear();
            }
        }
        catch (Exception ex) when (
            ex is IOException or
            SocketException or
            InvalidOperationException or
            OperationCanceledException)
        {
            ErrorText.Text = editingId == null
                ? "Не удалось отправить сообщение"
                : "Не удалось сохранить изменения";
        }
        finally
        {
            MessageBox.IsReadOnly = false;
            SendButton.IsEnabled = true;
            CancelEditButton.IsEnabled = true;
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
