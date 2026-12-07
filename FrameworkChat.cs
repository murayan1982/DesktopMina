using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

internal sealed class FrameworkChat : IDisposable
{
    private static readonly string ProjectRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
    private static readonly string Bridge = Path.Combine(ProjectRoot, "framework_chat.py");
    private static readonly string FrameworkDirectory = Path.Combine(ProjectRoot, "vendor", "ai-character-framework-6.0.0");
    private Process worker;

    public async Task<ChatResult> SendAsync(string message)
    {
        if (!File.Exists(Path.Combine(FrameworkDirectory, "framework", "__init__.py")))
            return Error("framework_missing");
        if (!File.Exists(Bridge))
            return Error("bridge_missing");

        try
        {
            if (worker == null)
                worker = StartWorker();

            var exchange = ExchangeAsync(worker, message);
            using (var timer = new System.Threading.CancellationTokenSource())
            {
                var timeout = Task.Delay(TimeSpan.FromSeconds(45), timer.Token);
                if (await Task.WhenAny(exchange, timeout) == timeout)
                {
                    return Error("timeout");
                }
                timer.Cancel();
            }

            var line = await exchange;
            if (line != null && line.StartsWith("ok\t", StringComparison.Ordinal))
                return new ChatResult { Text = Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(3))) };

            return Error(line != null && line.StartsWith("error\t", StringComparison.Ordinal) ? line.Substring(6) : "bridge_failed");
        }
        catch (Win32Exception)
        {
            return Error("python_missing");
        }
        catch (IOException) { return Error("bridge_failed"); }
        catch (InvalidOperationException) { return Error("bridge_failed"); }
        catch (FormatException) { return Error("bridge_failed"); }
    }

    internal static async Task<string> ExchangeAsync(Process process, string message)
    {
        try
        {
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(message));
            await process.StandardInput.WriteLineAsync(encoded).ConfigureAwait(false);
            await process.StandardInput.FlushAsync().ConfigureAwait(false);
            return await process.StandardOutput.ReadLineAsync().ConfigureAwait(false);
        }
        catch (IOException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    internal static Process StartWorker(string voiceDirectory = null, bool transcribe = false)
    {
        var python = Environment.GetEnvironmentVariable("DESKTOPMINA_PYTHON");
        if (String.IsNullOrWhiteSpace(python))
        {
            var virtualPython = Path.Combine(ProjectRoot, ".venv", "Scripts", "python.exe");
            python = File.Exists(virtualPython) ? virtualPython : "python.exe";
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = python,
            Arguments = "-I -B -u \"" + Bridge + "\"" +
                        (transcribe ? " --transcribe" : voiceDirectory == null ? "" : " --voice"),
            WorkingDirectory = ProjectRoot,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (voiceDirectory != null)
            startInfo.EnvironmentVariables["DESKTOPMINA_VOICE_REQUEST_DIR"] = voiceDirectory;
        var process = Process.Start(startInfo);
        process.BeginErrorReadLine();
        return process;
    }

    private ChatResult Error(string code)
    {
        Dispose();
        string message;
        switch (code)
        {
            case "framework_missing": message = @"FW が見つかりません。vendor\ai-character-framework-6.0.0 を配置して再送してください。"; break;
            case "framework_version": message = "FW のバージョンが違います。v6.0.0 を配置して再送してください。"; break;
            case "bridge_missing": message = "会話用スクリプトが見つかりません。開発ルートの bin から起動してください。"; break;
            case "python_missing": message = "Python を起動できません。Python 3.10 以上の .venv を用意したら再送してください。起動元の DESKTOPMINA_PYTHON を変更した場合は、DesktopMina を再起動してから再送してください。"; break;
            case "python_version": message = "Python 3.10 以上を設定して再送してください。"; break;
            case "dependencies_missing": message = "Python の会話用ライブラリが不足しています。README のプロバイダー別手順で導入して再送してください。"; break;
            case "key_openai": message = "OPENAI_API_KEY が未設定です。DesktopMina ルートの .env に設定して再送してください。"; break;
            case "key_gemini": message = "GEMINI_API_KEY が未設定です。DesktopMina ルートの .env に設定して再送してください。"; break;
            case "key_grok": message = "XAI_API_KEY が未設定です。DesktopMina ルートの .env に設定して再送してください。"; break;
            case "bad_provider": message = "DESKTOPMINA_PROVIDER に openai、gemini、grok のいずれかを設定してください。"; break;
            case "authentication_required": message = "認証に失敗しました。DesktopMina ルートの .env の API キーと利用権限を確認して再送してください。"; break;
            case "rate_limited": message = "利用制限に達しました。プロバイダーの使用量を確認し、時間をおいて再送してください。"; break;
            case "configuration_missing": message = "会話の設定に不備があります。FW とミナの設定ファイルを確認して再送してください。"; break;
            case "timeout": message = "応答が時間内に届きませんでした。接続状況を確認して再送してください。"; break;
            case "empty_response": message = "返信が空でした。もう一度送信してください。"; break;
            case "bridge_failed": message = "会話を開始できませんでした。README の Python と FW の設定を確認して再送してください。"; break;
            default: message = "返信を取得できませんでした。接続状況と DESKTOPMINA_MODEL を確認して再送してください。"; break;
        }
        return new ChatResult { Error = message };
    }

    public void Dispose()
    {
        var process = worker;
        worker = null;
        StopWorker(process);
    }

    internal static void StopWorker(Process process)
    {
        if (process == null)
            return;

        try
        {
            if (!process.HasExited)
                process.Kill();
        }
        catch (InvalidOperationException) { }
        catch (Win32Exception) { }
        finally { process.Dispose(); }
    }
}

internal sealed class ChatResult
{
    public string Text { get; set; }
    public string Error { get; set; }
    public string ErrorCode { get; set; }
}
