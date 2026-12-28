using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SwiftShare;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace SwiftShare.WinUI;

public sealed partial class MainWindow
{
    private sealed record ChatConversationMessage(
        string SenderName,
        string Timestamp,
        bool Outgoing,
        string? Text = null,
        string? FileName = null,
        string? FileKind = null,
        long FileSizeBytes = 0,
        string? FilePath = null);

    private WifiPeer? GetChatTarget() =>
        GroupDevicesList.SelectedItem as WifiPeer ??
        (_wifiDevices.Count == 1 ? _wifiDevices[0] : null);

    private async void OpenChat_Click(object sender, RoutedEventArgs e)
    {
        ChatPage.Visibility = Visibility.Visible;
        SetChatUnreadState(false);
        UpdateChatConnectionHeader();
        RenderChatMessages();
        ChatInputText.Focus(FocusState.Programmatic);

        if (GetChatTarget() is null)
        {
            ChatStatusText.Text = AppLocalization.T(
                "در حال جست‌وجوی گوشی جفت‌شده…",
                "Searching for the paired phone…");
            var ready = await EnsureWifiConnectionForUserActionAsync();
            if (!ready || GetChatTarget() is null)
            {
                ChatStatusText.Text = AppLocalization.T(
                    "گوشی جفت‌شده پیدا نشد؛ اتصال هات‌اسپات و جفت‌سازی را بررسی کن.",
                    "No paired phone was found. Check the hotspot connection and pairing.");
            }
        }
    }

    private void CloseChat_Click(object sender, RoutedEventArgs e) =>
        ChatPage.Visibility = Visibility.Collapsed;

    private async void ChatSend_Click(object sender, RoutedEventArgs e) =>
        await SendChatMessageAsync();

    private async void ChatAttach_Click(object sender, RoutedEventArgs e) =>
        await SendWifiAsync();

    private void UpdateChatConnectionHeader()
    {
        var target = GetChatTarget();
        ChatPageStatus.Text = target is null
            ? AppLocalization.T("ابتدا گوشی را جفت کن.", "Pair a phone to start chatting.")
            : target.IsReachableForSending
                ? AppLocalization.T("متصل با ", "Connected to ") + target.Name
                : AppLocalization.T("گوشی دیده شده؛ اتصال خروجی تأیید نشده است: ", "Phone seen; outbound connection not confirmed: ") +
                    target.Name;
        ChatSendButton.IsEnabled = target is not null && !_chatSending;
        ChatAttachButton.IsEnabled = target is not null && _sendCancellation is null;
    }

    private async Task SendChatMessageAsync()
    {
        if (_chatSending) return;
        var message = ChatInputText.Text.Trim();
        if (string.IsNullOrWhiteSpace(message)) return;
        var target = GetChatTarget();
        if (target is null)
        {
            ChatStatusText.Text = AppLocalization.T(
                "در حال جست‌وجوی گوشی جفت‌شده…",
                "Searching for the paired phone…");
            var ready = await EnsureWifiConnectionForUserActionAsync();
            target = GetChatTarget();
            if (target?.IsReachableForSending != true &&
                _wifiDevices.Any(peer => peer.IsReachableForSending))
                target = _wifiDevices.First(peer => peer.IsReachableForSending);
            if (!ready || target is null)
            {
                ChatStatusText.Text = AppLocalization.T(
                    "گوشی جفت‌شده پیدا نشد؛ اتصال هات‌اسپات و جفت‌سازی را بررسی کن.",
                    "No paired phone was found. Check the hotspot connection and pairing.");
                UpdateChatConnectionHeader();
                return;
            }
        }
        if (WifiPairingStore.GetSecret(target.DeviceId) is null)
        {
            ChatStatusText.Text = AppLocalization.T(
                "این دستگاه دیگر جفت‌شده نیست؛ دوباره آن را جفت کن.",
                "This device is no longer paired. Pair it again.");
            return;
        }

        if (!target.IsReachableForSending)
        {
            ChatStatusText.Text = target.ProbeStatus is { } currentReason
                ? GetProbeStatusMessage(currentReason)
                : AppLocalization.T(
                    "گوشی دیده شده، اما اتصال خروجی برای گفت‌وگو تأیید نشده است.",
                    "The phone was seen, but outbound connectivity for chat is not confirmed.");
            var ready = await EnsureWifiConnectionForUserActionAsync();
            target = GetChatTarget();
            if (target?.IsReachableForSending != true &&
                _wifiDevices.Any(peer => peer.IsReachableForSending))
                target = _wifiDevices.First(peer => peer.IsReachableForSending);
            if (!ready || target?.IsReachableForSending != true)
            {
                if (target?.ProbeStatus is { } probeStatus)
                    ChatStatusText.Text = GetProbeStatusMessage(probeStatus);
                UpdateChatConnectionHeader();
                return;
            }
        }

        _chatSending = true;
        ChatSendButton.IsEnabled = false;
        ChatStatusText.Text = AppLocalization.T("در حال ارسال پیام…", "Sending message…");
        try
        {
            using var client = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
            client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            client.Client.Bind(new IPEndPoint(GetPreferredLocalIpv4Address(), 0));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            try
            {
                await client.ConnectAsync(target.Address, target.Port, timeout.Token);
            }
            catch (SocketException error) when (!timeout.IsCancellationRequested)
            {
                var probeStatus = WifiPeerProbePolicy.ClassifyConnectionFailure(error.SocketErrorCode);
                MarkWifiPeerUnreachable(target, probeStatus);
                throw new InvalidOperationException(GetProbeStatusMessage(probeStatus), error);
            }
            catch (OperationCanceledException error) when (!timeout.IsCancellationRequested)
            {
                MarkWifiPeerUnreachable(target, WifiPeerProbeStatus.ConnectTimeout);
                throw new InvalidOperationException(
                    GetProbeStatusMessage(WifiPeerProbeStatus.ConnectTimeout), error);
            }
            client.ReceiveTimeout = 120_000;
            client.SendTimeout = 120_000;
            using var networkStream = client.GetStream();
            WifiTransport.WritePeerIdentity(
                networkStream, _preferences.WifiDeviceId, Environment.MachineName);
            using var plainSession = await Task.Run(
                () => WifiPlainSession.Open(networkStream), timeout.Token);
            WifiTransport.WriteChatMessage(plainSession.Stream, message);
            if (!WifiTransport.ReadChatMessageAcknowledgement(plainSession.Stream))
                throw new IOException(AppLocalization.T(
                    "دستگاه مقصد دریافت پیام را تأیید نکرد.",
                    "The destination did not acknowledge the message."));

            AddChatTextMessage(message, Environment.MachineName, outgoing: true);
            ChatInputText.Text = "";
            ChatStatusText.Text = AppLocalization.T(
                "پیام ارسال و دریافت آن تأیید شد.",
                "Message sent and acknowledged by the paired device.");
            AppDiagnostics.Info("Chat", "Outgoing text message was acknowledged by the paired device.");
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Chat", "Outgoing text message failed.", error);
            ChatStatusText.Text = AppLocalization.T("ارسال پیام ناموفق بود: ", "Message send failed: ") + error.Message;
        }
        finally
        {
            _chatSending = false;
            UpdateChatConnectionHeader();
        }
    }

    private void AddChatTextMessage(string text, string senderName, bool outgoing)
    {
        _chatMessages.Add(new ChatConversationMessage(
            senderName, DateTime.Now.ToString("HH:mm"), outgoing, Text: text));
        if (!outgoing && ChatPage.Visibility != Visibility.Visible)
            SetChatUnreadState(true);
        TrimChatHistory();
        if (ChatPage.Visibility == Visibility.Visible) RenderChatMessages();
    }

    private void AddChatFileMessage(string path, string senderName, bool outgoing)
    {
        if (!File.Exists(path)) return;
        var file = new FileInfo(path);
        var (kind, _) = GetSharePresentation(path);
        _chatMessages.Add(new ChatConversationMessage(
            senderName,
            DateTime.Now.ToString("HH:mm"),
            outgoing,
            FileName: file.Name,
            FileKind: kind,
            FileSizeBytes: file.Length,
            FilePath: path));
        if (!outgoing && ChatPage.Visibility != Visibility.Visible)
            SetChatUnreadState(true);
        TrimChatHistory();
        if (ChatPage.Visibility == Visibility.Visible) RenderChatMessages();
    }

    private void SetChatUnreadState(bool hasUnread)
    {
        _hasUnreadChatMessages = hasUnread;
        if (hasUnread)
        {
            _chatBlinkPhase = false;
            ChatUnreadHalo.Opacity = 0.48;
            _chatBlinkTimer.Start();
            return;
        }

        _chatBlinkTimer.Stop();
        _chatBlinkPhase = false;
        ChatUnreadHalo.Opacity = 0;
    }

    private void TrimChatHistory()
    {
        while (_chatMessages.Count > 100)
            _chatMessages.RemoveAt(0);
    }

    private void RenderChatMessages()
    {
        ChatMessagesPanel.Children.Clear();
        if (_chatMessages.Count == 0)
        {
            ChatMessagesPanel.Children.Add(new TextBlock
            {
                Text = AppLocalization.T(
                    "پیام‌ها و فایل‌های اشتراکی اینجا نمایش داده می‌شوند.",
                    "Messages and shared files will appear here."),
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 145, 167, 192)),
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12, 32, 12, 32),
                FontSize = 14
            });
        }
        else
        {
            foreach (var message in _chatMessages)
            {
                var content = new StackPanel { Spacing = 6 };
                content.Children.Add(new TextBlock
                {
                    Text = message.Outgoing ? AppLocalization.T("شما", "You") : message.SenderName,
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(
                        255, message.Outgoing ? (byte)116 : (byte)136,
                        message.Outgoing ? (byte)229 : (byte)216,
                        message.Outgoing ? (byte)194 : (byte)255)),
                    FontSize = 11,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
                });

                if (message.Text is not null)
                {
                    content.Children.Add(new TextBlock
                    {
                        Text = message.Text,
                        Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 243, 247, 252)),
                        FontSize = 14,
                        TextWrapping = TextWrapping.Wrap
                    });
                }

                if (message.FileName is not null)
                {
                    var fileContent = new StackPanel { Spacing = 4, Orientation = Orientation.Horizontal };
                    fileContent.Children.Add(new TextBlock
                    {
                        Text = "📎",
                        FontSize = 23,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    var labels = new StackPanel { Spacing = 2 };
                    labels.Children.Add(new TextBlock
                    {
                        Text = message.FileName,
                        Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 243, 247, 252)),
                        FontSize = 13,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        TextWrapping = TextWrapping.Wrap
                    });
                    labels.Children.Add(new TextBlock
                    {
                        Text = message.FileKind + " • " + FormatTransferBytes(message.FileSizeBytes),
                        Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 184, 204)),
                        FontSize = 11
                    });
                    fileContent.Children.Add(labels);
                    var open = new Button
                    {
                        Content = fileContent,
                        Tag = message,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0)),
                        BorderThickness = new Thickness(0),
                        Padding = new Thickness(0),
                        IsEnabled = !string.IsNullOrWhiteSpace(message.FilePath)
                    };
                    open.Click += ChatFileMessage_Click;
                    content.Children.Add(open);
                }

                content.Children.Add(new TextBlock
                {
                    Text = message.Timestamp,
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 145, 167, 192)),
                    FontSize = 10,
                    HorizontalAlignment = HorizontalAlignment.Right
                });

                var bubble = new Border
                {
                    Child = content,
                    MaxWidth = 540,
                    HorizontalAlignment = message.Outgoing ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    Background = new SolidColorBrush(message.Outgoing
                        ? Windows.UI.Color.FromArgb(255, 23, 70, 63)
                        : Windows.UI.Color.FromArgb(255, 27, 45, 66)),
                    BorderBrush = new SolidColorBrush(message.Outgoing
                        ? Windows.UI.Color.FromArgb(255, 46, 119, 106)
                        : Windows.UI.Color.FromArgb(255, 43, 69, 97)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = message.Outgoing
                        ? new CornerRadius(18, 18, 5, 18)
                        : new CornerRadius(18, 18, 18, 5),
                    Padding = new Thickness(14, 11, 14, 11)
                };
                ChatMessagesPanel.Children.Add(bubble);
            }
        }

        ChatMessagesScroll.UpdateLayout();
        ChatMessagesScroll.ChangeView(null, ChatMessagesScroll.ScrollableHeight, null, true);
    }

    private async void ChatFileMessage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ChatConversationMessage message } ||
            string.IsNullOrWhiteSpace(message.FilePath) ||
            !File.Exists(message.FilePath))
            return;
        try
        {
            Process.Start(new ProcessStartInfo { FileName = message.FilePath, UseShellExecute = true });
        }
        catch (Exception error)
        {
            ChatStatusText.Text = AppLocalization.T("بازکردن فایل ناموفق بود: ", "Could not open file: ") + error.Message;
        }
    }
}
