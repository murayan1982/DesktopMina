using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

internal sealed class ChatWindow : Window
{
    private const double NormalChatHeight = 370;
    private const double PressToTalkChatHeight = 520;
    private const double SentVoiceMaxHeight = 78;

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
    private readonly CheckBox voiceMode;
    private readonly StackPanel sentVoicePanel;
    private readonly TextBox sentVoice;
    private readonly StackPanel normalMessages;
    private readonly StackPanel pressToTalkMessages;
    private readonly TextBlock voiceModeStatus;
    private readonly TextBlock voiceInputStatus;
    private readonly ScrollViewer voiceFlowView;
    private readonly TextBlock voiceFlowStatus;
    private readonly DispatcherTimer recordingLimit;
    private WaveRecording recording;
    private VoiceTranscription transcription;
    private BacklogWindow backlog;
    private Guid latestReplyId;
    private string latestReply;
    private bool sending;
    private bool closed;
    private bool pressToTalk;
    private bool holding;
    private bool holdingWithKeyboard;
    private string voiceFlowError;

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
        if (!demo)
        {
            sentVoicePanel = new StackPanel { Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
            sentVoicePanel.Children.Add(new TextBlock
            {
                Text = "あなた", FontWeight = FontWeights.SemiBold, Foreground = ConversationStyle.Muted,
                Margin = new Thickness(0, 0, 0, 3)
            });
            sentVoice = new TextBox
            {
                IsReadOnly = true, Height = SentVoiceMaxHeight, TextWrapping = TextWrapping.Wrap,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(8, 4, 8, 4), Foreground = ConversationStyle.Ink,
                Background = ConversationStyle.Surface, BorderBrush = ConversationStyle.Line,
            };
            AutomationProperties.SetName(sentVoice, "あなたが送信した発言");
            sentVoicePanel.Children.Add(sentVoice);
            DockPanel.SetDock(sentVoicePanel, Dock.Top);
            layout.Children.Add(sentVoicePanel);
        }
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
        normalMessages = new StackPanel();
        messages.Children.Add(normalMessages);
        status = ConversationStyle.StatusBlock();
        audioStatus = ConversationStyle.StatusBlock();
        historyStatus = ConversationStyle.StatusBlock();
        normalMessages.Children.Add(status);
        normalMessages.Children.Add(audioStatus);
        normalMessages.Children.Add(historyStatus);
        if (!demo)
        {
            pressToTalkMessages = new StackPanel { Visibility = Visibility.Collapsed };
            messages.Children.Add(pressToTalkMessages);
            voiceModeStatus = ConversationStyle.StatusBlock();
            ConversationStyle.SetStatus(voiceModeStatus,
                "離すとOpenAIで文字起こしし、ミナに自動送信します。録音は最長30秒です。");
            pressToTalkMessages.Children.Add(new ScrollViewer
            {
                Content = voiceModeStatus, Height = 40, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            });
            voiceFlowStatus = ConversationStyle.StatusBlock();
            voiceFlowView = new ScrollViewer
            {
                Content = voiceFlowStatus, Height = 44, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            pressToTalkMessages.Children.Add(voiceFlowView);
            voiceInputStatus = ConversationStyle.StatusBlock();
            normalMessages.Children.Add(voiceInputStatus);

            var voiceControls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
            microphone = ConversationStyle.Button("マイク録音（OpenAI）");
            microphone.Click += UseMicrophone;
            microphone.PreviewMouseLeftButtonDown += BeginMouseHold;
            microphone.PreviewMouseLeftButtonUp += EndMouseHold;
            microphone.LostMouseCapture += delegate
            {
                if (holding && !holdingWithKeyboard)
                    CancelVoiceInput();
            };
            microphone.PreviewKeyDown += BeginKeyHold;
            microphone.PreviewKeyUp += EndKeyHold;
            microphone.LostKeyboardFocus += delegate
            {
                if (holding && holdingWithKeyboard)
                    CancelVoiceInput();
            };
            voiceControls.Children.Add(microphone);
            voiceMode = new CheckBox
            {
                Content = "押して話す", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0)
            };
            voiceMode.Checked += ChangeVoiceMode;
            voiceMode.Unchecked += ChangeVoiceMode;
            voiceControls.Children.Add(voiceMode);
            cancelVoice = ConversationStyle.Button("キャンセル");
            cancelVoice.Margin = new Thickness(7, 0, 0, 0);
            cancelVoice.Visibility = Visibility.Collapsed;
            cancelVoice.Click += delegate { CancelVoiceInput(); input.Focus(); };
            voiceControls.Children.Add(cancelVoice);
            messages.Children.Add(voiceControls);

            recordingLimit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(WaveRecording.LimitSeconds) };
            recordingLimit.Tick += async delegate { await FinishRecordingAsync(); };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape && (recording != null || transcription != null))
                {
                    CancelVoiceInput();
                    e.Handled = true;
                }
            };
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
                if (pressToTalk)
                    voiceFlowError = playback.IsActive ? null : playback.Status;
                UpdatePlayback();
                NotifyExpressionStateChanged();
            };
        }
        DockPanel.SetDock(options, Dock.Bottom);
        layout.Children.Add(options);

        reply = new TextBox
        {
            IsReadOnly = true,
            MinHeight = 90,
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
        var desiredHeight = pressToTalk ? PressToTalkChatHeight : conversation == null ? 260 : NormalChatHeight;
        Height = Math.Min(desiredHeight, workArea.Height);
        if (pressToTalk)
            sentVoice.Height = Math.Max(30, SentVoiceMaxHeight - (PressToTalkChatHeight - Height));
        var left = mascot.Left - Width - gap;
        if (left < workArea.Left)
            left = mascot.Left + mascot.ActualWidth + gap;

        Left = Math.Max(workArea.Left, Math.Min(left, workArea.Right - Width));
        Top = Math.Max(workArea.Top, Math.Min(mascot.Top, workArea.Bottom - Height));
    }

    private async void SendMessage(object sender, RoutedEventArgs e)
    {
        if (pressToTalk)
            return;
        await SendMessageAsync(input.Text.Trim(), false);
    }

    private async Task SendMessageAsync(string message, bool fromVoice)
    {
        if (closed || sending || recording != null || transcription != null || message.Length == 0)
            return;

        sending = true;
        if (fromVoice)
        {
            sentVoice.Text = message;
            sentVoice.ScrollToHome();
            sentVoicePanel.Visibility = Visibility.Visible;
        }
        UpdateInputControls();
        input.IsReadOnly = !fromVoice;
        ConversationStyle.SetStatus(status, "返事を考え中…");
        NotifyExpressionStateChanged();
        var turnId = Guid.NewGuid();
        SaveToHistory(turnId, false, message);

        var result = await (conversation == null ? OfflineDemo.ReplyAsync(message) : conversation.SendAsync(message));
        if (closed)
            return;

        input.IsReadOnly = false;
        ConversationStyle.SetStatus(status, result.Error, true);
        if (fromVoice)
            voiceFlowError = result.Error;
        Task voice = null;
        if (result.Error == null)
        {
            latestReplyId = turnId;
            latestReply = result.Text;
            replyAnimation.Start(latestReply);
            if (playback != null)
                UpdatePlayback();
            if (!fromVoice)
                input.Clear();
            SaveToHistory(turnId, true, result.Text);
            if (playback != null && autoPlay.IsChecked == true)
                voice = playback.PlayAsync(turnId, result.Text);
        }
        sending = false;
        UpdateInputControls();
        NotifyExpressionStateChanged();
        if (!fromVoice)
            input.Focus();
        if (voice != null)
            await voice;
    }

    private void UpdateInputControls()
    {
        send.IsEnabled = !pressToTalk && !closed && !sending && recording == null && transcription == null &&
                         !String.IsNullOrWhiteSpace(input.Text);
        if (microphone == null)
            return;

        microphone.IsEnabled = !closed && !sending && transcription == null &&
                               (!pressToTalk || recording != null || !playback.IsActive);
        microphone.Content = pressToTalk ? "押して録音（OpenAI）" :
            recording == null ? "マイク録音（OpenAI）" : "停止して文字起こし";
        voiceMode.IsEnabled = !closed && !sending;
        cancelVoice.Visibility = recording != null || transcription != null ? Visibility.Visible : Visibility.Collapsed;
        if (pressToTalk)
            UpdateVoiceFlowStatus();
    }

    private void UpdateVoiceFlowStatus()
    {
        string text;
        var error = false;
        if (recording != null || transcription != null)
            text = voiceInputStatus.Text;
        else if (sending)
            text = "返事を考え中…";
        else if (playback.IsActive)
            text = playback.Status;
        else
        {
            text = String.IsNullOrEmpty(voiceFlowError) ? historyStatus.Text : voiceFlowError;
            error = !String.IsNullOrEmpty(text);
            if (!error)
                text = "録音できます。";
        }
        if (voiceFlowStatus.Text != text)
            voiceFlowView.ScrollToHome();
        ConversationStyle.SetStatus(voiceFlowStatus, text, error);
    }

    private void ChangeVoiceMode(object sender, RoutedEventArgs e)
    {
        CancelVoiceInput();
        pressToTalk = voiceMode.IsChecked == true;
        voiceFlowError = null;
        normalMessages.Visibility = pressToTalk ? Visibility.Collapsed : Visibility.Visible;
        pressToTalkMessages.Visibility = pressToTalk ? Visibility.Visible : Visibility.Collapsed;
        sentVoicePanel.Visibility = !pressToTalk ? Visibility.Collapsed :
            sentVoice.Text.Length != 0 ? Visibility.Visible : Visibility.Hidden;
        if (Owner != null)
            PlaceBeside(Owner);
        UpdateInputControls();
    }

    private void BeginMouseHold(object sender, MouseButtonEventArgs e)
    {
        if (!pressToTalk)
            return;
        e.Handled = true;
        BeginHold(false);
    }

    private async void EndMouseHold(object sender, MouseButtonEventArgs e)
    {
        if (!pressToTalk)
            return;
        e.Handled = true;
        if (holding && !holdingWithKeyboard)
            await FinishRecordingAsync();
    }

    private void BeginKeyHold(object sender, KeyEventArgs e)
    {
        if (!pressToTalk || e.Key != Key.Space)
            return;
        e.Handled = true;
        if (!e.IsRepeat)
            BeginHold(true);
    }

    private async void EndKeyHold(object sender, KeyEventArgs e)
    {
        if (!pressToTalk || e.Key != Key.Space)
            return;
        e.Handled = true;
        if (holding && holdingWithKeyboard)
            await FinishRecordingAsync();
    }

    private void BeginHold(bool keyboard)
    {
        if (!pressToTalk || closed || sending || holding || recording != null ||
            transcription != null || playback.IsActive)
            return;
        microphone.Focus();
        if (!keyboard && !microphone.CaptureMouse())
            return;
        holding = true;
        holdingWithKeyboard = keyboard;
        if (!StartRecording())
            ReleaseHold();
    }

    private void ReleaseHold()
    {
        holding = false;
        if (microphone.IsMouseCaptured)
            microphone.ReleaseMouseCapture();
    }

    private async void UseMicrophone(object sender, RoutedEventArgs e)
    {
        if (pressToTalk || closed || sending || transcription != null)
            return;
        if (recording != null)
        {
            await FinishRecordingAsync();
            return;
        }

        StartRecording();
        input.Focus();
    }

    private bool StartRecording()
    {
        voiceFlowError = null;
        try
        {
            recording = new WaveRecording();
            recordingLimit.Start();
            ConversationStyle.SetStatus(voiceInputStatus, pressToTalk ?
                "録音中… 離すと文字起こしします。Esc でキャンセルできます。" :
                "録音中… 停止または30秒経過で OpenAI に送信します。");
        }
        catch (InvalidOperationException)
        {
            ShowMicrophoneError();
        }
        UpdateInputControls();
        return recording != null;
    }

    private async Task FinishRecordingAsync()
    {
        recordingLimit.Stop();
        var capture = recording;
        recording = null;
        ReleaseHold();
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
            SetVoiceInputError("音声を録音できませんでした。もう一度録音するか、手入力してください。");
            UpdateInputControls();
            return;
        }
        await TranscribeAsync(wave);
    }

    private async Task TranscribeAsync(byte[] wave)
    {
        var request = new VoiceTranscription();
        transcription = request;
        ConversationStyle.SetStatus(voiceInputStatus, "文字起こし中… 送信先は OpenAI です。");
        UpdateInputControls();

        var result = await request.RunAsync(wave);
        if (closed || !ReferenceEquals(transcription, request))
            return;
        transcription = null;

        ConversationStyle.SetStatus(voiceInputStatus, result.Error, result.Error != null);
        if (pressToTalk)
            voiceFlowError = result.Error;
        if (pressToTalk && result.Error == null)
        {
            await SendMessageAsync(result.Text, true);
            return;
        }
        if (result.Error == null)
        {
            input.Text = input.Text.Length == 0 ? result.Text : input.Text + Environment.NewLine + result.Text;
            input.CaretIndex = input.Text.Length;
            input.ScrollToEnd();
        }
        UpdateInputControls();
    }

    private void ShowMicrophoneError()
    {
        SetVoiceInputError("マイクを使えません。Windows のマイク設定を確認するか、手入力してください。");
    }

    private void SetVoiceInputError(string message)
    {
        ConversationStyle.SetStatus(voiceInputStatus, message, true);
        if (pressToTalk)
            voiceFlowError = message;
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
        ReleaseHold();
        if (capture != null)
            capture.Dispose();
        if (request != null)
            request.Dispose();
        if (capture != null || request != null)
            voiceFlowError = null;
        ConversationStyle.SetStatus(voiceInputStatus, null);
        UpdateInputControls();
    }

    private void UpdatePlayback()
    {
        playReply.Content = playback.IsActive ? "■ 停止" : "▶ 再生";
        playReply.IsEnabled = playback.IsActive || !String.IsNullOrWhiteSpace(latestReply);
        AutomationProperties.SetName(playReply, playback.IsActive ? "読み上げを停止する" : "最新の返信を読み上げる");
        ConversationStyle.SetStatus(audioStatus, playback.Status, !playback.IsActive);
        UpdateInputControls();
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
