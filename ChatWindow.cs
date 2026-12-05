using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

internal sealed class ChatWindow : Window
{
    private readonly FrameworkChat conversation = new FrameworkChat();
    private readonly ReplyPlayback playback = new ReplyPlayback();
    private readonly ChatHistory history;
    private readonly TextBox input;
    private readonly Button send;
    private readonly TextBox reply;
    private readonly TextBlock status;
    private readonly Button playReply;
    private readonly Button stopAudio;
    private readonly TextBlock audioStatus;
    private readonly TextBlock historyStatus;
    private readonly CheckBox autoPlay;
    private readonly Button openBacklog;
    private BacklogWindow backlog;
    private bool sending;
    private bool closed;

    public event EventHandler ReplyStateChanged;

    public bool IsWaitingForReply { get { return sending && !closed; } }

    public ChatWindow() : this(new ChatHistory(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopMina"))) { }

    internal ChatWindow(ChatHistory history)
    {
        this.history = history;
        Title = "ミナと話す";
        WindowStartupLocation = WindowStartupLocation.Manual;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;

        var layout = new DockPanel { Margin = new Thickness(12) };
        var controls = new DockPanel { LastChildFill = true };
        send = new Button { Content = "送信", Padding = new Thickness(12, 3, 12, 3), IsDefault = true };
        DockPanel.SetDock(send, Dock.Right);
        controls.Children.Add(send);

        input = new TextBox { MaxLength = 1000, Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(input, "ミナへのメッセージ");
        controls.Children.Add(input);
        DockPanel.SetDock(controls, Dock.Top);
        layout.Children.Add(controls);

        status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(status, Dock.Bottom);
        layout.Children.Add(status);

        audioStatus = new TextBlock { TextWrapping = TextWrapping.Wrap };
        DockPanel.SetDock(audioStatus, Dock.Bottom);
        layout.Children.Add(audioStatus);

        historyStatus = new TextBlock { TextWrapping = TextWrapping.Wrap };
        DockPanel.SetDock(historyStatus, Dock.Bottom);
        layout.Children.Add(historyStatus);

        var options = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        openBacklog = new Button { Content = "ログ", Padding = new Thickness(8, 1, 8, 1) };
        openBacklog.Click += OpenBacklog;
        DockPanel.SetDock(openBacklog, Dock.Right);
        options.Children.Add(openBacklog);
        autoPlay = new CheckBox { Content = "自動再生", IsChecked = false, VerticalAlignment = VerticalAlignment.Center };
        options.Children.Add(autoPlay);
        DockPanel.SetDock(options, Dock.Top);
        layout.Children.Add(options);

        var replyHeader = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        stopAudio = new Button { Content = "停止", IsEnabled = false, Padding = new Thickness(8, 1, 8, 1) };
        DockPanel.SetDock(stopAudio, Dock.Right);
        replyHeader.Children.Add(stopAudio);
        playReply = new Button { Content = "▶", IsEnabled = false, Padding = new Thickness(8, 1, 8, 1), Margin = new Thickness(0, 0, 5, 0) };
        AutomationProperties.SetName(playReply, "最新の返信を読み上げる");
        DockPanel.SetDock(playReply, Dock.Right);
        replyHeader.Children.Add(playReply);
        replyHeader.Children.Add(new TextBlock { Text = "ミナ", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        DockPanel.SetDock(replyHeader, Dock.Top);
        layout.Children.Add(replyHeader);

        reply = new TextBox
        {
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 4, 0, 6),
            Padding = new Thickness(6)
        };
        AutomationProperties.SetName(reply, "ミナの返信");
        layout.Children.Add(reply);
        Content = layout;

        send.Click += SendMessage;
        playReply.Click += async delegate { await playback.PlayAsync(reply.Text); };
        stopAudio.Click += delegate { playback.Stop(); };
        playback.Changed += delegate
        {
            stopAudio.IsEnabled = playback.IsActive;
            audioStatus.Text = playback.Status;
        };
        send.IsEnabled = false;
        input.TextChanged += delegate { send.IsEnabled = !sending && !String.IsNullOrWhiteSpace(input.Text); };
        Loaded += delegate { input.Focus(); };
    }

    public void PlaceBeside(Window mascot)
    {
        var screen = Screen.FromHandle(new WindowInteropHelper(mascot).Handle).WorkingArea;
        var toDip = PresentationSource.FromVisual(mascot).CompositionTarget.TransformFromDevice;
        var workArea = new Rect(toDip.Transform(new Point(screen.Left, screen.Top)),
                                toDip.Transform(new Point(screen.Right, screen.Bottom)));

        const double gap = 8;
        Width = Math.Min(360, workArea.Width);
        Height = Math.Min(295, workArea.Height);
        var left = mascot.Left - Width - gap;
        if (left < workArea.Left)
            left = mascot.Left + mascot.ActualWidth + gap;

        Left = Math.Max(workArea.Left, Math.Min(left, workArea.Right - Width));
        Top = Math.Max(workArea.Top, Math.Min(mascot.Top, workArea.Bottom - Height));
    }

    private async void SendMessage(object sender, RoutedEventArgs e)
    {
        var message = input.Text.Trim();
        if (closed || sending || message.Length == 0)
            return;

        sending = true;
        send.IsEnabled = false;
        input.IsReadOnly = true;
        status.Text = "返事を考え中…";
        NotifyReplyStateChanged();
        var turnId = Guid.NewGuid();
        SaveToHistory(turnId, false, message);

        var result = await conversation.SendAsync(message);
        if (closed)
            return;

        sending = false;
        input.IsReadOnly = false;
        status.Text = result.Error;
        if (result.Error == null)
        {
            reply.Text = result.Text;
            playReply.IsEnabled = true;
            input.Clear();
            SaveToHistory(turnId, true, result.Text);
        }
        send.IsEnabled = !String.IsNullOrWhiteSpace(input.Text);
        NotifyReplyStateChanged();
        input.Focus();
        if (result.Error == null && autoPlay.IsChecked == true)
            await playback.PlayAsync(result.Text);
    }

    private void SaveToHistory(Guid turnId, bool isReply, string text)
    {
        historyStatus.Text = history.TryAppend(turnId, isReply, text) ? "" : "会話ログを保存できませんでした。";
        if (backlog != null)
            backlog.Refresh(false);
    }

    private void OpenBacklog(object sender, RoutedEventArgs e)
    {
        if (backlog != null)
        {
            backlog.Refresh(true);
            backlog.Activate();
            return;
        }
        backlog = new BacklogWindow(history, playback) { Owner = this };
        backlog.Closed += delegate { backlog = null; };
        backlog.Show();
    }

    private void NotifyReplyStateChanged()
    {
        var handler = ReplyStateChanged;
        if (handler != null)
            handler(this, EventArgs.Empty);
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        playback.Dispose();
        conversation.Dispose();
        base.OnClosed(e);
    }
}
