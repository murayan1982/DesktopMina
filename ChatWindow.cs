using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

internal sealed class ChatWindow : Window
{
    private readonly FrameworkChat conversation;
    private readonly ReplyPlayback playback;
    private readonly ChatHistory history;
    private readonly TextBox input;
    private readonly Button send;
    private readonly TextBox reply;
    private readonly ReplyTextAnimation replyAnimation;
    private readonly TextBlock status;
    private readonly Button playReply;
    private readonly TextBlock audioStatus;
    private readonly TextBlock historyStatus;
    private readonly CheckBox autoPlay;
    private readonly Button openBacklog;
    private readonly Button microphone;
    private readonly Button cancelVoice;
    private readonly TextBlock voiceInputStatus;
    private readonly DispatcherTimer recordingLimit;
    private WaveRecording recording;
    private VoiceTranscription transcription;
    private BacklogWindow backlog;
    private Guid latestReplyId;
    private string latestReply;
    private bool sending;
    private bool closed;

    public event EventHandler ExpressionStateChanged;

    public bool IsWaitingForReply { get { return sending && !closed; } }
    public bool IsPlayingReply { get { return playback != null && playback.IsPlaying && !closed; } }
    public int PlaybackVolume { set { if (playback != null) playback.VolumePercent = value; } }

    public ChatWindow() : this(new ChatHistory(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopMina"))) { }

    internal ChatWindow(ChatHistory history, bool demo = false)
    {
        this.history = history;
        if (!demo)
        {
            conversation = new FrameworkChat();
            playback = new ReplyPlayback();
        }
        Title = demo ? "ミナと話す（デモ）" : "ミナと話す";
        WindowStartupLocation = WindowStartupLocation.Manual;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        Background = ConversationStyle.Paper;
        Foreground = ConversationStyle.Ink;
        FontSize = 13;

        var layout = new DockPanel { Margin = new Thickness(16, 12, 16, 14) };
        var name = new TextBlock
        {
            Text = "ミナ", FontSize = 18, FontWeight = FontWeights.SemiBold,
            Foreground = ConversationStyle.Accent, Margin = new Thickness(0, 0, 0, 7),
        };
        DockPanel.SetDock(name, Dock.Top);
        layout.Children.Add(name);

        var controls = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        send = ConversationStyle.Button("送信", true);
        send.IsDefault = true;
        send.TabIndex = 5;
        DockPanel.SetDock(send, Dock.Right);
        controls.Children.Add(send);

        input = new TextBox
        {
            MaxLength = 1000, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(7, 4, 7, 4),
            VerticalContentAlignment = VerticalAlignment.Center, BorderBrush = ConversationStyle.Line, TabIndex = 4,
            TextWrapping = TextWrapping.Wrap, MaxHeight = 54, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        AutomationProperties.SetName(input, "ミナへのメッセージ");
        controls.Children.Add(input);
        DockPanel.SetDock(controls, Dock.Bottom);
        layout.Children.Add(controls);

        var messages = new StackPanel();
        status = ConversationStyle.StatusBlock();
        audioStatus = ConversationStyle.StatusBlock();
        historyStatus = ConversationStyle.StatusBlock();
        messages.Children.Add(status);
        messages.Children.Add(audioStatus);
        messages.Children.Add(historyStatus);
        if (!demo)
        {
            voiceInputStatus = ConversationStyle.StatusBlock();
            messages.Children.Add(voiceInputStatus);

            var voiceControls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
            microphone = ConversationStyle.Button("マイク録音（OpenAI）");
            microphone.Click += UseMicrophone;
            voiceControls.Children.Add(microphone);
            cancelVoice = ConversationStyle.Button("キャンセル");
            cancelVoice.Margin = new Thickness(7, 0, 0, 0);
            cancelVoice.Visibility = Visibility.Collapsed;
            cancelVoice.Click += delegate { CancelVoiceInput(); input.Focus(); };
            voiceControls.Children.Add(cancelVoice);
            messages.Children.Add(voiceControls);

            recordingLimit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(WaveRecording.LimitSeconds) };
            recordingLimit.Tick += async delegate { await FinishRecordingAsync(); };
        }
        DockPanel.SetDock(messages, Dock.Bottom);
        layout.Children.Add(messages);

        var options = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = playback != null };
        openBacklog = ConversationStyle.Button("ログ");
        openBacklog.TabIndex = 3;
        openBacklog.Click += OpenBacklog;
        DockPanel.SetDock(openBacklog, Dock.Right);
        options.Children.Add(openBacklog);
        if (playback != null)
        {
            playReply = ConversationStyle.Button("▶ 再生");
            playReply.IsEnabled = false;
            playReply.TabIndex = 2;
            playReply.MinWidth = 80;
            playReply.Margin = new Thickness(0, 0, 7, 0);
            AutomationProperties.SetName(playReply, "最新の返信を読み上げる");
            DockPanel.SetDock(playReply, Dock.Right);
            options.Children.Add(playReply);
            autoPlay = new CheckBox { Content = "自動再生", IsChecked = false, VerticalAlignment = VerticalAlignment.Center, TabIndex = 1 };
            options.Children.Add(autoPlay);
            playReply.Click += async delegate
            {
                if (playback.IsActive)
                    playback.Stop();
                else
                    await playback.PlayAsync(latestReplyId, latestReply);
            };
            playback.Changed += delegate
            {
                UpdatePlayback();
                NotifyExpressionStateChanged();
            };
        }
        DockPanel.SetDock(options, Dock.Bottom);
        layout.Children.Add(options);

        reply = new TextBox
        {
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(12, 11, 12, 11),
            FontSize = 16,
            TabIndex = 0,
            Foreground = ConversationStyle.Ink,
            Background = ConversationStyle.Surface,
            BorderBrush = ConversationStyle.Line,
        };
        AutomationProperties.SetName(reply, "ミナの返信");
        replyAnimation = new ReplyTextAnimation(reply);
        reply.PreviewMouseLeftButtonDown += delegate { replyAnimation.RevealAll(); };
        layout.Children.Add(reply);
        Content = new Border { Background = ConversationStyle.Paper, Child = layout };

        send.Click += SendMessage;
        send.IsEnabled = false;
        input.TextChanged += delegate { UpdateInputControls(); };
        Loaded += delegate { input.Focus(); };
    }

    public void PlaceBeside(Window mascot)
    {
        var screen = Screen.FromHandle(new WindowInteropHelper(mascot).Handle).WorkingArea;
        var toDip = PresentationSource.FromVisual(mascot).CompositionTarget.TransformFromDevice;
        var workArea = new Rect(toDip.Transform(new Point(screen.Left, screen.Top)),
                                toDip.Transform(new Point(screen.Right, screen.Bottom)));

        const double gap = 8;
        Width = Math.Min(420, workArea.Width);
        Height = Math.Min(260, workArea.Height);
        var left = mascot.Left - Width - gap;
        if (left < workArea.Left)
            left = mascot.Left + mascot.ActualWidth + gap;

        Left = Math.Max(workArea.Left, Math.Min(left, workArea.Right - Width));
        Top = Math.Max(workArea.Top, Math.Min(mascot.Top, workArea.Bottom - Height));
    }

    private async void SendMessage(object sender, RoutedEventArgs e)
    {
        var message = input.Text.Trim();
        if (closed || sending || recording != null || transcription != null || message.Length == 0)
            return;

        sending = true;
        UpdateInputControls();
        input.IsReadOnly = true;
        ConversationStyle.SetStatus(status, "返事を考え中…");
        NotifyExpressionStateChanged();
        var turnId = Guid.NewGuid();
        SaveToHistory(turnId, false, message);

        var result = await (conversation == null ? OfflineDemo.ReplyAsync(message) : conversation.SendAsync(message));
        if (closed)
            return;

        sending = false;
        input.IsReadOnly = false;
        ConversationStyle.SetStatus(status, result.Error, true);
        if (result.Error == null)
        {
            latestReplyId = turnId;
            latestReply = result.Text;
            replyAnimation.Start(latestReply);
            if (playback != null)
                UpdatePlayback();
            input.Clear();
            SaveToHistory(turnId, true, result.Text);
        }
        UpdateInputControls();
        NotifyExpressionStateChanged();
        input.Focus();
        if (result.Error == null && playback != null && autoPlay.IsChecked == true)
            await playback.PlayAsync(turnId, result.Text);
    }

    private void UpdateInputControls()
    {
        send.IsEnabled = !closed && !sending && recording == null && transcription == null &&
                         !String.IsNullOrWhiteSpace(input.Text);
        if (microphone == null)
            return;

        microphone.IsEnabled = !closed && !sending && transcription == null;
        microphone.Content = recording == null ? "マイク録音（OpenAI）" : "停止して文字起こし";
        cancelVoice.Visibility = recording != null || transcription != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void UseMicrophone(object sender, RoutedEventArgs e)
    {
        if (closed || sending || transcription != null)
            return;
        if (recording != null)
        {
            await FinishRecordingAsync();
            return;
        }

        try
        {
            recording = new WaveRecording();
            recordingLimit.Start();
            ConversationStyle.SetStatus(voiceInputStatus, "録音中… 停止または30秒経過で OpenAI に送信します。");
        }
        catch (InvalidOperationException)
        {
            ShowMicrophoneError();
        }
        UpdateInputControls();
        input.Focus();
    }

    private async Task FinishRecordingAsync()
    {
        recordingLimit.Stop();
        var capture = recording;
        recording = null;
        if (capture == null)
            return;

        byte[] wave;
        try { using (capture) wave = capture.Stop(); }
        catch (InvalidOperationException)
        {
            ShowMicrophoneError();
            UpdateInputControls();
            return;
        }
        if (wave == null)
        {
            ConversationStyle.SetStatus(voiceInputStatus, "音声を録音できませんでした。もう一度録音するか、手入力してください。", true);
            UpdateInputControls();
            return;
        }
        await TranscribeDraftAsync(wave);
    }

    private async Task TranscribeDraftAsync(byte[] wave)
    {
        var request = new VoiceTranscription();
        transcription = request;
        ConversationStyle.SetStatus(voiceInputStatus, "文字起こし中… 送信先は OpenAI です。");
        UpdateInputControls();

        var result = await request.RunAsync(wave);
        if (closed || !ReferenceEquals(transcription, request))
            return;
        transcription = null;

        if (result.Error == null)
        {
            input.Text = input.Text.Length == 0 ? result.Text : input.Text + Environment.NewLine + result.Text;
            input.CaretIndex = input.Text.Length;
            input.ScrollToEnd();
        }
        ConversationStyle.SetStatus(voiceInputStatus, result.Error, result.Error != null);
        UpdateInputControls();
    }

    private void ShowMicrophoneError()
    {
        ConversationStyle.SetStatus(voiceInputStatus, "マイクを使えません。Windows のマイク設定を確認するか、手入力してください。", true);
    }

    private void CancelVoiceInput()
    {
        if (recordingLimit == null)
            return;
        recordingLimit.Stop();
        var capture = recording;
        var request = transcription;
        recording = null;
        transcription = null;
        if (capture != null)
            capture.Dispose();
        if (request != null)
            request.Dispose();
        ConversationStyle.SetStatus(voiceInputStatus, null);
        UpdateInputControls();
    }

    private void UpdatePlayback()
    {
        playReply.Content = playback.IsActive ? "■ 停止" : "▶ 再生";
        playReply.IsEnabled = playback.IsActive || !String.IsNullOrWhiteSpace(latestReply);
        AutomationProperties.SetName(playReply, playback.IsActive ? "読み上げを停止する" : "最新の返信を読み上げる");
        ConversationStyle.SetStatus(audioStatus, playback.Status, !playback.IsActive);
    }

    private void SaveToHistory(Guid turnId, bool isReply, string text)
    {
        var saved = history.TryAppend(turnId, isReply, text);
        ConversationStyle.SetStatus(historyStatus, saved ? "" : "会話ログを保存できませんでした。", !saved);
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

    private void NotifyExpressionStateChanged()
    {
        var handler = ExpressionStateChanged;
        if (handler != null)
            handler(this, EventArgs.Empty);
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        CancelVoiceInput();
        replyAnimation.Stop();
        if (playback != null)
            playback.Dispose();
        if (conversation != null)
            conversation.Dispose();
        base.OnClosed(e);
    }
}
