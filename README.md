# DesktopMina

DesktopMinaは、Windowsのデスクトップにキャラクターの「ミナ」を表示するマスコットアプリです。ミナを右クリックして「話しかける」を選ぶと、会話の小窓が開きます。返事はテキストで読んだり、音声で聞いたりできます。会話ログからは、過去の返事を1件ずつ聞き直せます。

会話と音声読み上げには、AI Character Framework v6.0.0を使っています。

## オフラインデモ

1. [公開 Release v0.1.0-demo](https://github.com/murayan1982/DesktopMina/releases/tag/v0.1.0-demo) から `DesktopMina-Windows-demo-7ab231e.zip` をダウンロードします。
2. ZIP を右クリックして「すべて展開」を選びます。
3. 展開したフォルダーで `Start-Demo.cmd` をダブルクリックします。

ソースから試す場合は、64 ビット版 Windows の PowerShell で開発ルートからビルドし、`--demo` を付けて起動します。ビルドには Windows の .NET Framework 4.x に含まれる C# コンパイラと WPF を使います。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\bin\DesktopMina.exe --demo
```

デモは立ち絵、`.env`、Python、AI Character Framework の準備なしで試せます。立ち絵がなければ、同梱の仮アイコンが表示されます。ミナを右クリックして「話しかける」を選び、メッセージを送るとサンプル返信が表示されます。「ログ」には今回のデモでの会話だけが表示され、終了すると消えます。デモでは音声読み上げを無効にしています。

テキスト会話を始めるには、[通常モードの初回導入](#通常モードの初回導入)を参照してください。

## 通常モードの初回導入

以降の手順は、`build.ps1` がある開発ルートで行います。

### 立ち絵の準備

ビルド前に開発ルートに `assets` フォルダーを作り、利用条件を確認済みの透過 PNG を `assets\mina.png` として配置してください。出典と同梱条件は [立ち絵](#立ち絵) を参照してください。

### Framework の入手と配置

1. [AI Character Framework v6.0.0 の GitHub Releases](https://github.com/murayan1982/ai-character-framework/releases/tag/v6.0.0) から、添付ファイル `ai-character-framework_v6.0.0.zip` をダウンロードします。
2. ZIP を展開し、`framework` フォルダーが開発ルートの `vendor\ai-character-framework-6.0.0` の直下に来るように配置します。
3. 開発ルートから見て `vendor\ai-character-framework-6.0.0\framework\__init__.py` が存在することを確認します。Framework 本体は DesktopMina の Git 管理対象外です。

```text
DesktopMina/
├── build.ps1
└── vendor/
    └── ai-character-framework-6.0.0/
        └── framework/
            └── __init__.py
```

### Python と API キー

開発ルートで `python --version` を実行し、Python 3.10 以上であることを確認してください。Python が見つからない場合はインストールしてから再度確認します。次の例は既定の OpenAI 用です。

```powershell
python --version
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install python-dotenv==1.2.2 openai==2.31.0
```

| `DESKTOPMINA_PROVIDER` | API キー名 | `python-dotenv` に加えて入れるライブラリ |
| --- | --- | --- |
| `openai`（既定） | `OPENAI_API_KEY` | `openai==2.31.0` |
| `gemini` | `GEMINI_API_KEY` | `google-genai==1.70.0` |
| `grok` | `XAI_API_KEY` | `openai==2.31.0` |

VS Code で開発ルートを開き、エクスプローラーの「新しいファイル」で `build.ps1` と同じ階層に `.env` という名前で保存します。ファイル名が `.env` になっていることを確認してください。OpenAI を使う場合は次の例を記入し、`your_openai_api_key_here` を自分の API キーに差し替えます。`.env` は Git 管理対象外です。

```dotenv
OPENAI_API_KEY=your_openai_api_key_here
```

設定は、起動元の環境変数、DesktopMina ルートの `.env`、`vendor\ai-character-framework-6.0.0\.env` の順に優先されます。ルートの `.env` には `DESKTOPMINA_PROVIDER` と、必要に応じて `DESKTOPMINA_MODEL` も設定できます。モデル未指定時は FW が選んだ既定モデルを使用します。

別の Python を使用する場合は、起動元の環境変数 `DESKTOPMINA_PYTHON` に `python.exe` のフルパスを設定してください。未指定時は `.venv\Scripts\python.exe`、続いて `PATH` 上の `python.exe` を使います。起動元の環境変数を変更した場合は DesktopMina を起動し直してください。

### 起動と最初の送信

64 ビット版 Windows の PowerShell で、開発ルートからビルドして起動します。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\bin\DesktopMina.exe
```

ビルド後は `bin\DesktopMina.exe` をダブルクリックして起動できます。実行ファイルは開発ルートの `bin` に置いてください。画像は `bin\assets\mina.png`、会話用 Framework は開発ルートの `vendor\ai-character-framework-6.0.0` から読み込みます。立ち絵を配置していれば、会話の設定前でもミナは表示されます。

ミナを右クリックして「話しかける」を選び、小窓の入力欄に「おつかれ」と入力して「送信」を押します。返信は小窓に表示されます。音声を使う場合は [読み上げの設定](#読み上げの設定) に進んでください。

## 読み上げの設定

ElevenLabs の読み上げを使う場合は、同じ Python 環境に `elevenlabs==2.41.0` を導入し、DesktopMina ルートの `.env` に以下を設定します。`VOICE_MASTER` の `id` は使用する ElevenLabs の音声 ID に差し替えてください。

```dotenv
FRAMEWORK_VOICE_OUTPUT_REAL_TTS=1
FRAMEWORK_VOICE_OUTPUT_PROVIDER=elevenlabs
FRAMEWORK_VOICE_OUTPUT_ALLOW_PROVIDER_EXECUTION=1
ELEVENLABS_API_KEY=your_elevenlabs_api_key_here
VOICE_MASTER=[{"id":"your_voice_id_here","name":"Mina"}]
```

読み上げると、選んだミナの返信本文がクラウド TTS の ElevenLabs に送信されます。自動再生がオンの場合は、新しく届いたミナの返信本文が送信されます。ログを開くだけで音声生成は始まりません。

## 操作

ミナをドラッグして離した位置は `%LOCALAPPDATA%\DesktopMina\position.txt` に保存されます。右クリックメニューの「位置をリセット」でプライマリ画面の作業領域の右下に戻り、その位置が次回起動にも使われます。設定が読めない場合や保存先のモニターが外れている場合も、プライマリ画面の右下に表示されます。

右クリックメニューの「ミナを隠す」で一時的に非表示にできます。会話小窓とバックログが閉じ、読み上げも停止します。Windows の通知領域にある DesktopMina アイコンを右クリックして「ミナを表示」を選ぶと、保存位置に戻ります。同じメニューの「終了」で、ミナを隠したままアプリを終了できます。

通知領域の DesktopMina アイコンを右クリックし、「Windowsサインイン時に起動」を選ぶと自動起動をオン・オフできます。オンにすると、現在の Windows ユーザーのスタートアップフォルダーに `DesktopMina.lnk` が登録されます。次のサインイン時は、ミナが保存済みの位置に表示されます。オフにすると、そのショートカットが削除されます。

EXE の場所を変更するときは、DesktopMina を終了してから移動してください。移動先で起動し、「Windowsサインイン時に起動」を一度オフにしてからオンに戻すと、移動先へのショートカットが登録されます。

通知領域のメニューから「読み上げ音量…」を選ぶと、最新の返信・バックログ・自動再生に共通の音量を 0〜100% で調整できます。再生中にも反映され、0% から上げるとその時点の再生位置から聞こえます。音量は設定画面を閉じると保存され、次回起動時に復元されます。既定値は従来どおり 50% です。

- 起動すると、ミナがプライマリ画面の作業領域の右下に表示されます。
- ミナの絵を短く左クリックすると表情が変わり、最後のクリックから約2秒で元に戻ります。
- ミナの絵を左ドラッグすると移動します。完全に透明な部分をクリックすると、背後のウィンドウに届きます。
- ミナの絵を右クリックし、「話しかける」を選ぶと会話の小窓が開きます。入力欄に「おつかれ」などと入力し、「送信」を押してください。
- 送信後は小窓に「返事を考え中…」が表示され、考え顔の素材があればミナの表情も切り替わります。左クリックの笑顔が終わると、その時点の応答状況に合った表情に戻ります。
- 応答待ちでもミナを移動したり、小窓を閉じたりできます。閉じるとその会話は終了し、次に開いた小窓から新しく会話を始められます。
- エラーが表示された場合は、小窓の案内に従って設定を確認し、再送できます。
- 最新の返信は「ミナ」欄の ▶ で再生し、「停止」で生成や再生を止められます。別の返信の ▶ を押すと、その返信に切り替わります。「自動再生」は小窓を開いたときはオフです。
- 「ログ」を開くと最新のやり取りが表示され、過去のミナの返信も個別に読み上げられます。履歴は `%LOCALAPPDATA%\DesktopMina\history.json` に保存され、「全履歴を消去」から確認付きで削除できます。
- ミナの絵を右クリックし、「終了」を選ぶとアプリが閉じます。

## 立ち絵

ミナは『Daily Rhythm Companion（DRC）』に登場するキャラクターです。ローカル試作で使った立ち絵の出典は、DRCの `app/assets/images/characters/gentle_mina_demo.png` です。DesktopMina への同梱条件が未確認のため、この画像は Git 管理対象外です。新しい作業コピーでは、利用条件を確認済みのアルファチャンネル付き PNG を `assets\mina.png` に配置してからビルドしてください。

表情差分の差し替え先は `assets\mina_reaction.png` です。通常の立ち絵と同じ縦横比、描画位置、余白の透過 PNG を配置して再ビルドしてください。手元の動作確認には通常の立ち絵から生成した仮の差分を使用しています。差分もローカル素材として Git 管理対象外です。差分がない場合は通常の立ち絵で起動します。

考え顔の差し替え先は `assets\mina_thinking.png` です。通常の立ち絵に合わせた透過 PNG を配置して再ビルドしてください。考え顔もローカル素材として Git 管理対象外です。考え顔の素材がない場合は、通常の立ち絵と小窓の待機表示で動作します。

話し顔の差し替え先は `assets\mina_speaking.png` です。通常の立ち絵と同じ縦横比、描画位置、余白の透過 PNG を配置して再ビルドしてください。話し顔はローカル素材として Git 管理対象外です。音声が再生されると口を開き、話し顔と通常顔が約180msごとに切り替わります。試作用の間隔は `DesktopMina.cs` の `MouthFrameInterval` で調整できます。左クリックの笑顔が最優先で、次に口パク、返信待ちの考え顔、通常顔が続きます。話し顔の素材がなくても読み上げは使えます。

目を閉じた差分の配置先は `assets\mina_blink.png` です。通常顔と同じ描画位置・色味・透過の PNG を配置して再ビルドしてください。通常顔で待機中に4〜8秒のランダムな間隔で約120msだけ表示します。笑顔、返信待ち、音声再生、ドラッグ中はまばたきが止まります。素材はローカル管理で、素材がない場合は通常顔で動作します。
