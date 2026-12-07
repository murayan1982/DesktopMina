using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal sealed class VoiceTranscription : IDisposable
{
    private const int DeleteAttempts = 8;
    private const int DeleteRetryDelayMilliseconds = 100;
    private const int SharingViolation = 32;
    private const int LockViolation = 33;

    private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
    private Process worker;
    private string path;
    private int disposed;

    public async Task<ChatResult> RunAsync(byte[] audio)
    {
        try
        {
            path = Path.Combine(Path.GetTempPath(), "DesktopMina-input-" + Guid.NewGuid().ToString("N") + ".wav");
            File.WriteAllBytes(path, audio);
            worker = FrameworkChat.StartWorker(transcribe: true);
            var exchange = FrameworkChat.ExchangeAsync(worker, path);
            var timeout = Task.Delay(TimeSpan.FromSeconds(45), cancellation.Token);
            if (await Task.WhenAny(exchange, timeout) != exchange)
                return Error("timeout");

            var line = await exchange;
            if (line != null && line.StartsWith("ok\t", StringComparison.Ordinal))
            {
                var draft = Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(3))).Trim();
                return draft.Length == 0 ? Error("empty_transcription") : new ChatResult { Text = draft };
            }
            return Error(line != null && line.StartsWith("error\t", StringComparison.Ordinal) ? line.Substring(6) : "bridge_failed");
        }
        catch (Win32Exception) { return Error("python_missing"); }
        catch (IOException) { return Error("bridge_failed"); }
        catch (UnauthorizedAccessException) { return Error("bridge_failed"); }
        catch (InvalidOperationException) { return Error("bridge_failed"); }
        catch (FormatException) { return Error("bridge_failed"); }
        finally { Dispose(); }
    }

    private static ChatResult Error(string code)
    {
        string message;
        switch (code)
        {
            case "framework_missing":
            case "framework_version": message = "README に沿って AI Character Framework v6.0.0 を配置してください。"; break;
            case "python_missing":
            case "python_version":
            case "dependencies_missing": message = "README の Python と OpenAI SDK の設定を確認してください。"; break;
            case "key_openai": message = "DesktopMina ルートの .env に OPENAI_API_KEY を設定してください。"; break;
            case "invalid_audio": message = "録音を読み取れませんでした。もう一度録音してください。"; break;
            case "empty_transcription": message = "文字起こしの結果が空でした。もう一度録音するか、手入力してください。"; break;
            case "timeout": message = "文字起こしが時間内に終わりませんでした。接続を確認してください。"; break;
            default: message = "文字起こしに失敗しました。OpenAI の設定と接続を確認するか、手入力してください。"; break;
        }
        return new ChatResult { Error = message, ErrorCode = code };
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        cancellation.Cancel();
        cancellation.Dispose();

        var process = worker;
        var audioPath = path;
        if (process == null && audioPath == null)
            return;

        // Finish the bounded cleanup even if the app window has just closed.
        var cleanup = new Thread(() => CleanUp(process, audioPath));
        cleanup.Start();
    }

    private static void CleanUp(Process worker, string path)
    {
        if (worker != null)
        {
            try
            {
                if (!worker.HasExited)
                    worker.Kill();
                // On Windows the WAV can be locked until Python has released it.
                worker.WaitForExit(1000);
            }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
            finally { worker.Dispose(); }
        }
        if (path == null)
            return;

        for (var attempt = 1; attempt <= DeleteAttempts; attempt++)
        {
            try
            {
                File.Delete(path);
                return;
            }
            catch (IOException error)
            {
                var code = error.HResult & 0xffff;
                if (attempt == DeleteAttempts || (code != SharingViolation && code != LockViolation))
                    return;
            }
            catch (UnauthorizedAccessException) { return; }

            Thread.Sleep(DeleteRetryDelayMilliseconds);
        }
    }
}
