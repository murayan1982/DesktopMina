using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

internal sealed class BacklogWindow : Window
{
    private readonly ChatHistory history;
    private readonly ReplyPlayback playback;
    private readonly StackPanel entries = new StackPanel();
    private readonly Button clear;
    private readonly Button stop;
    private readonly TextBlock historyStatus = new TextBlock { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock audioStatus = new TextBlock { TextWrapping = TextWrapping.Wrap };
    private readonly ScrollViewer scroll;

    public BacklogWindow(ChatHistory history, ReplyPlayback playback)
    {
        this.history = history;
        this.playback = playback;
        Title = "ミナとの会話ログ";
        Width = 410;
        Height = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var layout = new DockPanel { Margin = new Thickness(12) };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        clear = new Button { Content = "全履歴を消去", Padding = new Thickness(8, 2, 8, 2) };
        clear.Click += ClearHistory;
        stop = new Button { Content = "停止", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(8, 0, 0, 0) };
        stop.Click += delegate { playback.Stop(); };
        toolbar.Children.Add(clear);
        toolbar.Children.Add(stop);
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);

        DockPanel.SetDock(historyStatus, Dock.Bottom);
        DockPanel.SetDock(audioStatus, Dock.Bottom);
        layout.Children.Add(historyStatus);
        layout.Children.Add(audioStatus);
        scroll = new ScrollViewer { Content = entries, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        layout.Children.Add(scroll);
        Content = layout;

        playback.Changed += UpdatePlayback;
        UpdatePlayback(this, EventArgs.Empty);
        Loaded += delegate { Refresh(true); };
    }

    public void Refresh(bool showLatest)
    {
        List<ChatHistoryEntry> messages;
        if (!history.TryRead(out messages))
        {
            historyStatus.Text = "会話ログを読み込めませんでした。";
            clear.IsEnabled = true;
            return;
        }

        historyStatus.Text = messages.Count == 0 ? "会話ログはありません。" : "";
        clear.IsEnabled = messages.Count != 0;
        var offset = scroll.VerticalOffset;
        entries.Children.Clear();
        foreach (var message in messages)
            AddEntry(message);

        scroll.UpdateLayout();
        if (showLatest)
            scroll.ScrollToEnd();
        else
            scroll.ScrollToVerticalOffset(offset);
    }

    private void AddEntry(ChatHistoryEntry message)
    {
        var row = new DockPanel { Margin = new Thickness(0, 4, 4, 10) };
        var header = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        if (message.IsReply)
        {
            var play = new Button { Content = "▶", Padding = new Thickness(8, 1, 8, 1) };
            AutomationProperties.SetName(play, "このミナの返信を読み上げる");
            play.Click += async delegate { await playback.PlayAsync(message.Text); };
            DockPanel.SetDock(play, Dock.Right);
            header.Children.Add(play);
        }
        header.Children.Add(new TextBlock { Text = message.IsReply ? "ミナ" : "あなた", FontWeight = FontWeights.SemiBold });
        row.Children.Add(header);
        row.Children.Add(new TextBlock { Text = message.Text, TextWrapping = TextWrapping.Wrap });
        entries.Children.Add(row);
    }

    private void ClearHistory(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "保存した会話ログをすべて消去しますか？", "ログの消去",
                            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        if (!history.TryClear())
        {
            historyStatus.Text = "会話ログを消去できませんでした。";
            return;
        }
        Refresh(true);
    }

    private void UpdatePlayback(object sender, EventArgs e)
    {
        stop.IsEnabled = playback.IsActive;
        audioStatus.Text = playback.Status;
    }

    protected override void OnClosed(EventArgs e)
    {
        playback.Changed -= UpdatePlayback;
        base.OnClosed(e);
    }
}
