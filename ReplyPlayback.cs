using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;

internal sealed class ReplyPlayback : IDisposable
{
    private sealed class Request
    {
        public readonly Guid ReplyId;
        public readonly string Directory = Path.Combine(Path.GetTempPath(), "DesktopMina-voice-" + Guid.NewGuid().ToString("N"));
        public Process Worker;
        public MediaPlayer Player;
        public bool IsPlaying;

        public Request(Guid replyId) { ReplyId = replyId; }
    }

    private Request current;
    private int volumePercent = PlaybackVolumeSettings.DefaultPercent;

    public int VolumePercent
    {
        get { return volumePercent; }
        set
        {
            volumePercent = value;
            if (current != null && current.Player != null)
                current.Player.Volume = volumePercent / 100.0;
        }
    }

    public event EventHandler Changed;
    public bool IsActive { get { return current != null; } }
    public bool IsPlaying { get { return current != null && current.IsPlaying; } }
    public Guid? ActiveReplyId { get { return current == null ? (Guid?)null : current.ReplyId; } }
    public string Status { get; private set; }

    public async Task PlayAsync(Guid replyId, string text)
    {
        if (String.IsNullOrWhiteSpace(text))
            return;

        Stop();
        var request = new Request(replyId);
        current = request;
        UpdateStatus("音声を生成中…");
        try
        {
            Directory.CreateDirectory(request.Directory);
            request.Worker = FrameworkChat.StartWorker(request.Directory);
            var exchange = FrameworkChat.ExchangeAsync(request.Worker, text);
            using (var timer = new CancellationTokenSource())
            {
                var timeout = Task.Delay(TimeSpan.FromSeconds(45), timer.Token);
                var finished = await Task.WhenAny(exchange, timeout);
                timer.Cancel();
                if (finished == timeout)
                {
                    Finish(request, "音声の生成が時間内に終わりませんでした。");
                    return;
                }
            }
            if (!ReferenceEquals(current, request))
                return;

            var line = await exchange;
            FrameworkChat.StopWorker(request.Worker);
            request.Worker = null;
            if (line != "ok\tmp3")
            {
                Finish(request, ErrorMessage(line));
                return;
            }

            // The FW chooses the filename. Its artifact reference is opaque to the app.
            var files = Directory.GetFiles(request.Directory, "*.mp3");
            if (files.Length != 1)
            {
                Finish(request, "再生できる音声ファイルが見つかりません。");
                return;
            }
            OpenAudio(request, files[0]);
        }
        catch (Win32Exception) { Finish(request, "音声生成用の Python を起動できませんでした。"); }
        catch (IOException) { Finish(request, "音声ファイルを読み書きできませんでした。"); }
        catch (UnauthorizedAccessException) { Finish(request, "音声ファイルへのアクセスが拒否されました。"); }
        catch (InvalidOperationException) { Finish(request, "音声を再生できませんでした。"); }
    }

    private void OpenAudio(Request request, string filename)
    {
        var player = new MediaPlayer { Volume = volumePercent / 100.0 };
        request.Player = player;
        player.MediaOpened += delegate
        {
            if (ReferenceEquals(current, request))
            {
                player.Play();
                request.IsPlaying = true;
                UpdateStatus("再生中…");
            }
        };
        player.MediaEnded += delegate { Finish(request, ""); };
        player.MediaFailed += delegate { Finish(request, "音声を再生できませんでした。"); };
        player.Open(new Uri(filename));
    }

    private static string ErrorMessage(string line)
    {
        switch (line)
        {
            case "error\tvoice_settings": return "音声設定が不足しています。ルートの .env を確認してください。";
            case "error\tvoice_sdk_missing": return "音声用の ElevenLabs SDK をインストールしてください。";
            case "error\tvoice_failed": return "音声を生成できませんでした。音声設定と接続を確認してください。";
            default: return "音声生成を開始できませんでした。Python と FW の配置を確認してください。";
        }
    }

    private void Finish(Request request, string status)
    {
        if (!ReferenceEquals(current, request))
            return;

        current = null;
        if (request != null)
        {
            if (request.Player != null)
                request.Player.Close();
            FrameworkChat.StopWorker(request.Worker);
            try { Directory.Delete(request.Directory, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        UpdateStatus(status);
    }

    private void UpdateStatus(string status)
    {
        Status = status;
        var handler = Changed;
        if (handler != null)
            handler(this, EventArgs.Empty);
    }

    public void Stop() { Finish(current, ""); }
    public void Dispose() { Stop(); }
}
