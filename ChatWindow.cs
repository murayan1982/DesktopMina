using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

internal sealed class ChatWindow : Window
{
    private readonly FrameworkChat conversation = new FrameworkChat();
    private readonly TextBox input;
    private readonly Button send;
    private readonly TextBox reply;
    private readonly TextBlock status;
    private bool sending;
    private bool closed;

    public event EventHandler ReplyStateChanged;

    public bool IsWaitingForReply { get { return sending && !closed; } }

    public ChatWindow()
    {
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

        reply = new TextBox
        {
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(6)
        };
        AutomationProperties.SetName(reply, "ミナの返信");
        layout.Children.Add(reply);
        Content = layout;

        send.Click += SendMessage;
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
        Height = Math.Min(228, workArea.Height);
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

        var result = await conversation.SendAsync(message);
        if (closed)
            return;

        sending = false;
        input.IsReadOnly = false;
        status.Text = result.Error;
        if (result.Error == null)
        {
            reply.Text = result.Text;
            input.Clear();
        }
        send.IsEnabled = !String.IsNullOrWhiteSpace(input.Text);
        NotifyReplyStateChanged();
        input.Focus();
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
        conversation.Dispose();
        base.OnClosed(e);
    }
}
