# DesktopMina

Windows デスクトップに DRC（DailyRhythmCompanion）のミナを表示し、AI Character Framework v6.0.0 でテキスト会話する試作です。

## 起動

64 ビット版 Windows の PowerShell で、開発ルートから実行します。Windows の .NET Framework 4.x に含まれる C# コンパイラと WPF を使います。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\bin\DesktopMina.exe
```

ビルド後は `bin\DesktopMina.exe` をダブルクリックして起動できます。実行ファイルは開発ルートの `bin` に置いてください。画像は `bin\assets\mina.png`、会話用 Framework は開発ルートの `vendor\ai-character-framework-6.0.0` から読み込みます。会話の設定前でもミナは表示されます。

## 会話の設定

### Framework の入手と配置

1. [AI Character Framework v6.0.0 の GitHub Releases](https://github.com/murayan1982/ai-character-framework/releases/tag/v6.0.0) から公式 ZIP を取得します。
2. ZIP を展開し、`framework` ディレクトリを含む展開先を、開発ルート直下の `vendor\ai-character-framework-6.0.0` に配置します。配置後は `vendor\ai-character-framework-6.0.0\framework\__init__.py` が存在することを確認してください。Framework 本体は DesktopMina の Git 管理対象外です。

### Python と API キー

Python 3.10 以上を用意し、開発ルートで利用するプロバイダーの依存関係を入れます。次の例は既定の OpenAI 用です。

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install python-dotenv==1.2.2 openai==2.31.0
```

| `DESKTOPMINA_PROVIDER` | API キー名 | `python-dotenv` に加えて入れるライブラリ |
| --- | --- | --- |
| `openai`（既定） | `OPENAI_API_KEY` | `openai==2.31.0` |
| `gemini` | `GEMINI_API_KEY` | `google-genai==1.70.0` |
| `grok` | `XAI_API_KEY` | `openai==2.31.0` |

`build.ps1` がある DesktopMina ルートに `.env` ファイルを作り、使用するプロバイダーの API キーを設定します。OpenAI の場合は `OPENAI_API_KEY` を設定してください。`.env` は Git 管理対象外です。

設定は、起動元の環境変数、DesktopMina ルートの `.env`、`vendor\ai-character-framework-6.0.0\.env` の順に優先されます。ルートの `.env` には `DESKTOPMINA_PROVIDER` と、必要に応じて `DESKTOPMINA_MODEL` も設定できます。モデル未指定時は FW が選んだ既定モデルを使用します。

別の Python を使用する場合は、起動元の環境変数 `DESKTOPMINA_PYTHON` に `python.exe` のフルパスを設定してください。未指定時は `.venv\Scripts\python.exe`、続いて `PATH` 上の `python.exe` を使います。起動元の環境変数を変更した場合は DesktopMina を起動し直してください。

## 操作

- 起動すると、ミナがプライマリ画面の作業領域の右下に表示されます。
- ミナの絵を短く左クリックすると表情が変わり、最後のクリックから約2秒で元に戻ります。
- ミナの絵を左ドラッグすると移動します。完全に透明な部分をクリックすると、背後のウィンドウに届きます。
- ミナの絵を右クリックし、「話しかける」を選ぶと会話の小窓が開きます。入力欄に「おつかれ」などと入力し、「送信」を押してください。
- 送信後は小窓に「返事を考え中…」が表示され、考え顔の素材があればミナの表情も切り替わります。左クリックの笑顔が終わると、その時点の応答状況に合った表情に戻ります。
- 応答待ちでもミナを移動したり、小窓を閉じたりできます。閉じるとその会話は終了し、次に開いた小窓から新しく会話を始められます。
- エラーが表示された場合は、小窓の案内に従って設定を確認し、再送できます。
- ミナの絵を右クリックし、「終了」を選ぶとアプリが閉じます。

## 立ち絵

ローカル試作で使った立ち絵の出典は DRC の `app/assets/images/characters/gentle_mina_demo.png` です。DesktopMina への同梱条件が未確認のため、この画像は Git 管理対象外です。新しい作業コピーでは、利用条件を確認済みのアルファチャンネル付き PNG を `assets\mina.png` に配置してからビルドしてください。

表情差分の差し替え先は `assets\mina_reaction.png` です。通常の立ち絵と同じ縦横比、描画位置、余白の透過 PNG を配置して再ビルドしてください。手元の動作確認には通常の立ち絵から生成した仮の差分を使用しています。差分もローカル素材として Git 管理対象外です。差分がない場合は通常の立ち絵で起動します。

考え顔の差し替え先は `assets\mina_thinking.png` です。通常の立ち絵に合わせた透過 PNG を配置して再ビルドしてください。考え顔もローカル素材として Git 管理対象外です。考え顔の素材がない場合は、通常の立ち絵と小窓の待機表示で動作します。
