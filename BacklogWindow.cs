using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

internal sealed class BacklogWindow : Window
{
    private sealed class ReplyRow
    {
        public Guid Id;
        public Border Card;
        public TextBlock Status;
        public Button Play;
    }

    private readonly ChatHistory history;
    private readonly ReplyPlayback playback;
    private readonly StackPanel entries = new StackPanel();
    private readonly List<ReplyRow> replyRows = new List<ReplyRow>();
    private readonly Button clear;
    private readonly Button stop;
    private readonly TextBlock historyStatus = ConversationStyle.StatusBlock();
    private readonly TextBlock audioStatus = ConversationStyle.StatusBlock();
    private readonly ScrollViewer scroll;

    public BacklogWindow(ChatHistory history, ReplyPlayback playback)
    {
        this.history = history;
        this.playback = playback;
        Title = playback == null ? "ミナとの会話ログ（デモ）" : "ミナとの会話ログ";
        Width = 460;
        Height = 520;
        MinWidth = 320;
        MinHeight = 340;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ConversationStyle.Paper;
        Foreground = ConversationStyle.Ink;
        FontSize = 13;

        var layout = new DockPanel { Margin = new Thickness(16, 12, 16, 14) };
        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        clear = ConversationStyle.Button("全履歴を消去");
        clear.Foreground = ConversationStyle.Error;
        clear.HorizontalAlignment = HorizontalAlignment.Left;
        clear.Click += ClearHistory;
        footer.Children.Add(clear);
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);

        if (playback != null)
        {
            var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            stop = ConversationStyle.Button("停止");
            stop.Click += delegate { playback.Stop(); };
            DockPanel.SetDock(stop, Dock.Right);
            toolbar.Children.Add(stop);
            audioStatus.VerticalAlignment = VerticalAlignment.Center;
            audioStatus.Margin = new Thickness(0, 0, 8, 0);
            toolbar.Children.Add(audioStatus);
            DockPanel.SetDock(toolbar, Dock.Top);
            layout.Children.Add(toolbar);
        }

        DockPanel.SetDock(historyStatus, Dock.Bottom);
        layout.Children.Add(historyStatus);
        scroll = new ScrollViewer
        {
            Content = entries,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        layout.Children.Add(scroll);
        Content = new Border { Background = ConversationStyle.Paper, Child = layout };

        if (playback != null)
        {
            playback.Changed += UpdatePlayback;
            UpdatePlayback(this, EventArgs.Empty);
        }
        Loaded += delegate { Refresh(true); };
    }

    public void Refresh(bool showLatest)
    {
        List<ChatHistoryEntry> messages;
        if (!history.TryRead(out messages))
        {
            ConversationStyle.SetStatus(historyStatus, "会話ログを読み込めませんでした。", true);
            clear.IsEnabled = true;
            return;
        }

        ConversationStyle.SetStatus(historyStatus, messages.Count == 0 ? "会話ログはありません。" : "");
        clear.IsEnabled = messages.Count != 0;
        var offset = scroll.VerticalOffset;
        entries.Children.Clear();
        replyRows.Clear();
        foreach (var message in messages)
            AddEntry(message);
        if (playback != null)
            UpdatePlayback(this, EventArgs.Empty);

        scroll.UpdateLayout();
        if (showLatest)
            scroll.ScrollToEnd();
        else
            scroll.ScrollToVerticalOffset(offset);
    }

    private void AddEntry(ChatHistoryEntry message)
    {
        var card = new Border
        {
            Margin = message.IsReply ? new Thickness(0, 0, 26, 11) : new Thickness(28, 0, 4, 11),
            Padding = new Thickness(11, 9, 11, 10),
            BorderThickness = new Thickness(1), BorderBrush = ConversationStyle.Line,
            CornerRadius = new CornerRadius(6),
            Background = message.IsReply ? ConversationStyle.ReplyTint : ConversationStyle.Surface,
        };
        var row = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(header, Dock.Top);
        if (message.IsReply && playback != null)
        {
            var play = ConversationStyle.Button("▶ 再生");
            play.MinWidth = 80;
            AutomationProperties.SetName(play, "このミナの返信を読み上げる");
            play.Click += async delegate
            {
                if (playback.ActiveReplyId == message.TurnId)
                    playback.Stop();
                else
                    await playback.PlayAsync(message.TurnId, message.Text);
            };
            DockPanel.SetDock(play, Dock.Right);
            header.Children.Add(play);
            var rowStatus = ConversationStyle.StatusBlock();
            rowStatus.Margin = new Thickness(6, 0, 8, 0);
            rowStatus.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(rowStatus, Dock.Right);
            header.Children.Add(rowStatus);
            replyRows.Add(new ReplyRow { Id = message.TurnId, Card = card, Status = rowStatus, Play = play });
        }
        header.Children.Add(new TextBlock
        {
            Text = message.IsReply ? "ミナ" : "あなた", FontWeight = FontWeights.SemiBold,
            Foreground = message.IsReply ? ConversationStyle.Accent : ConversationStyle.Muted,
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(header);
        row.Children.Add(new TextBlock { Text = message.Text, TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 21 });
        card.Child = row;
        entries.Children.Add(card);
    }

    private void ClearHistory(object sender, RoutedEventArgs e)
    {
        var prompt = playback == null ? "今回のデモの会話ログをすべて消去しますか？" : "保存した会話ログをすべて消去しますか？";
        if (MessageBox.Show(this, prompt, "ログの消去",
                            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        if (!history.TryClear())
        {
            ConversationStyle.SetStatus(historyStatus, "会話ログを消去できませんでした。", true);
            return;
        }
        Refresh(true);
    }

    private void UpdatePlayback(object sender, EventArgs e)
    {
        stop.IsEnabled = playback.IsActive;
        var activeInLog = false;
        foreach (var row in replyRows)
        {
            var active = playback.ActiveReplyId == row.Id;
            activeInLog |= active;
            row.Card.Background = active ? ConversationStyle.ActiveTint : ConversationStyle.ReplyTint;
            row.Card.BorderBrush = active ? ConversationStyle.Accent : ConversationStyle.Line;
            row.Play.Content = active ? "■ 停止" : "▶ 再生";
            AutomationProperties.SetName(row.Play, active ? "この返信の読み上げを停止する" : "このミナの返信を読み上げる");
            ConversationStyle.SetStatus(row.Status, active ? playback.Status : "");
        }
        ConversationStyle.SetStatus(audioStatus, activeInLog ? "" : playback.Status, !playback.IsActive);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (playback != null)
            playback.Changed -= UpdatePlayback;
        base.OnClosed(e);
    }
}
