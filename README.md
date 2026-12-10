# DesktopMina

DesktopMinaは、Windowsのデスクトップにキャラクターの「ミナ」を表示するマスコットアプリです。ミナを右クリックして「話しかける」を選ぶと、会話の小窓が開きます。返事はテキストで読んだり、音声で聞いたりできます。会話ログからは、過去の返事を1件ずつ聞き直せます。

会話と音声読み上げには、AI Character Framework v6.0.0を使っています。

## オフラインデモ

1. [DesktopMina-Windows-v5.0.0-demo.zip](https://github.com/murayan1982/DesktopMina/releases/download/v5.0.0/DesktopMina-Windows-v5.0.0-demo.zip) をダウンロードします。API キーは不要です。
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

以降の手順は DesktopMina のルートで行います。ソースから使う場合は `build.ps1` があるフォルダー、通常モードの配布 ZIP を使う場合は ZIP を展開して `README.md` と `framework_chat.py` があるフォルダーです。

### 立ち絵の準備

リポジトリには通常顔の `assets\mina.png`、話し顔の `assets\mina_speaking.png`、まばたきの `assets\mina_blink.png` が含まれています。ビルドすると3枚が `bin\assets` にコピーされます。通常モードの配布 ZIP でも3枚は `bin\assets` に入っています。出典と加工内容は [立ち絵](#立ち絵) を参照してください。

### Framework の入手と配置

1. [AI Character Framework v6.0.0 の GitHub Releases](https://github.com/murayan1982/ai-character-framework/releases/tag/v6.0.0) から、添付ファイル `ai-character-framework_v6.0.0.zip` をダウンロードします。
2. ZIP を展開し、`framework` フォルダーが DesktopMina のルートの `vendor\ai-character-framework-6.0.0` の直下に来るように配置します。
3. ルートから見て `vendor\ai-character-framework-6.0.0\framework\__init__.py` が存在することを確認します。Framework 本体は Git 管理対象外で、DesktopMina の配布 ZIP にも含まれていません。

```text
DesktopMina/
├── framework_chat.py
└── vendor/
    └── ai-character-framework-6.0.0/
        └── framework/
            └── __init__.py
```

### Python と API キー

DesktopMina のルートで `python --version` を実行し、Python 3.10 以上であることを確認してください。Python が見つからない場合はインストールしてから再度確認します。次の例は既定の OpenAI 用です。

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

VS Code で DesktopMina のルートを開き、エクスプローラーの「新しいファイル」で `framework_chat.py` と同じ階層に `.env` という名前で保存します。ファイル名が `.env` になっていることを確認してください。OpenAI を使う場合は次の例を記入し、`your_openai_api_key_here` を自分の API キーに差し替えます。`.env` は Git 管理対象外です。

```dotenv
OPENAI_API_KEY=your_openai_api_key_here
```

設定は、起動元の環境変数、DesktopMina ルートの `.env`、`vendor\ai-character-framework-6.0.0\.env` の順に優先されます。ルートの `.env` には `DESKTOPMINA_PROVIDER` と、必要に応じて `DESKTOPMINA_MODEL` も設定できます。モデル未指定時は FW が選んだ既定モデルを使用します。

別の Python を使用する場合は、起動元の環境変数 `DESKTOPMINA_PYTHON` に `python.exe` のフルパスを設定してください。未指定時は `.venv\Scripts\python.exe`、続いて `PATH` 上の `python.exe` を使います。起動元の環境変数を変更した場合は DesktopMina を起動し直してください。

### 起動と最初の送信

通常モードの配布 ZIP を使う場合は、展開したフォルダー内にある `bin\DesktopMina.exe` をダブルクリックします。ソースから使う場合は、64 ビット版 Windows の PowerShell で開発ルートからビルドして起動します。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\bin\DesktopMina.exe
```

会話の設定前でもミナは表示されます。実行ファイルを `bin` に置き、画像を `bin\assets` に置いたまま起動してください。実行ファイルは `bin` の親フォルダーをルートとして、`framework_chat.py`、`characters\mina`、会話用 Framework と Python の設定を参照します。

ミナを右クリックして「話しかける」を選び、小窓の入力欄に「おつかれ」と入力して「送信」を押します。返信は小窓に表示されます。音声を使う場合は [読み上げの設定](#読み上げの設定) に進んでください。

### ミナの応答を調整する

通常モードでミナの口調や返答の長さを調整するには、起動した
`bin\DesktopMina.exe` の `bin` の親フォルダーにある
`characters/mina/system.txt` を編集します。配布 ZIP を使っている場合は、
展開先のファイルを編集してください。

保存後、会話の小窓を閉じ、ミナを右クリックして「話しかける」から
開き直すと、新しい会話で変更を確認できます。このファイルの編集に
EXE の再ビルドは不要です。オフラインデモではサンプル返信が表示されます。

## マイクで入力する（試作）

通常モードの会話小窓で「マイク録音（OpenAI）」を押すと録音が始まります。「停止して文字起こし」を押すか30秒に達すると、録音した音声を OpenAI に送り、日本語で文字起こしします。「キャンセル」または小窓を閉じると録音を止め、処理中の結果も破棄します。すでに OpenAI に送った音声は取り消せません。

文字起こしには AI Character Framework v6.0.0 の音声入力 API と OpenAI SDK を使います。「Python と API キー」の OpenAI 用の手順に従い、ルートの `.env` に `OPENAI_API_KEY` を設定してください。既定のモデルは `gpt-4o-mini-transcribe` です。テキスト会話に別のプロバイダーを選んでいても、文字起こしの送信先は OpenAI です。

結果は入力欄の下書きになり、すでに入力済みの文があれば改行して追記します。編集してから「送信」してください。録音は会話ログに保存しません。デモではマイク入力を利用できません。

### 押して話す（試作）

通常モードの会話小窓で「押して話す」をオンにします。ボタンと案内を確認し、「押して録音（OpenAI）」を押したまま話します。ボタンにフォーカスを置いた状態で Space を押し続けても録音できます。離すか30秒に達すると OpenAI へ録音を送り、認識できた文章をミナに自動送信します。返信は表示してログに保存します。「自動再生」がオンなら読み上げ、オフなら「▶ 再生」で聞けます。「押して話す」を切り替えても自動再生の設定は保持されます。

送信した直近の発言は、返信を待たずにミナの上の「あなた」欄に表示されます。長い発言は欄内をスクロールして読めます。「押して話す」がオンの間は入力欄と送信ボタンが畳まれ、オフに戻すと書きかけの文が表示されます。小窓の高さはモードと幅に応じて決まり、手動で広げた分はモードや幅を切り替えても保持されます。

録音、文字起こし、返信待ち、音声の生成・再生の状態は、ボタンの上の同じ欄に表示されます。会話や音声生成に失敗した場合は、同じ欄に理由が表示され、次の発言を録音できます。失敗した発言は自動で再送されません。

返信待ちと音声の生成・再生中は、次の録音を開始できません。自動再生がオフなら返信が届いた時点で、音声を再生した場合は「停止」を押すか再生が終わった時点で、続けて話せます。自動送信前は「キャンセル」または Esc で中止でき、文字起こしが失敗した場合や結果が空だった場合は録音し直せます。入力欄の下書きは残ります。「押して話す」をオフにすると、下書きを編集してから送信する操作に戻ります。

### ハンズフリー会話（試作）

通常の会話小窓で、発話を OpenAI に送信して文字起こしし、変換結果をミナに自動送信する案内を確認してから「会話を開始」を押します。発話の有無は端末内で判定します。語頭を拾うために直前の約200 msだけを一時的に保持し、発話がない間は送信しません。しきい値を超える音が約100 ms続くと発話と判定します。発話後に約1.2秒の無音が続くか、録音が30秒に達すると、その発話を文字起こしに送ります。

読み上げを自動で聞くには、小窓の「自動再生」をオンにします。次の発話は、ミナの読み上げが終わってから受け付けます。「停止」で読み上げを止めても発話待ちに戻ります。オフなら返信が表示された後に次の発話を待ちます。文字起こし、返信待ち、音声生成、読み上げ中はマイクを止めます。手動で読み上げた場合も、再生の終了または停止まで次の発話を待ちます。

発話待ち・録音中に「会話を終了」を押すか、小窓を閉じるとマイクを止め、送信前の発話を破棄します。Esc やモード切り替えでも終了できます。会話を再開するときは「会話を開始」を押してください。通信やマイクのエラーが出た場合も、小窓の案内に従って準備してから開始してください。

ヘッドホンを使用する場合は、会話開始後に「声で割り込む（ヘッドホン使用時）」をオンにできます。初期状態はオフです。オンにすると、読み上げ中もマイクで発話を検出します。話し始めると読み上げが止まり、そのまま話した内容が発話終了後に文字起こしされ、ミナに送信されます。会話を終了すると設定はオフに戻ります。

スピーカー使用時はオフにしてください。読み上げを途中で止めるには「停止」を押してください。

判定の試作用設定は `SpeechDetector.cs` の `SpeechRmsThreshold`（音量）、`StartSpeechMilliseconds`（発話開始）、`EndSilenceMilliseconds`（発話終了）にあります。

## 読み上げの設定

ElevenLabs の読み上げを使う場合は、会話の設定で作成した Python 仮想環境に ElevenLabs SDK を追加します。開発ルート、または配布 ZIP を展開したルートで実行してください。

```powershell
.\.venv\Scripts\python.exe -m pip install elevenlabs==2.41.0
```

ElevenLabs の **My Voices** で使う音声を探し、その音声の **More actions**（三点メニュー）から **Copy voice ID** を選びます。[ElevenLabs 公式の Voice ID 確認手順](https://elevenlabs.io/docs/help-center/technical/how-do-i-find-the-voice-id-of-my-voices-via-the-website-and-api)

DesktopMina ルートの `.env` に以下を追加します。例の `VOICE_MASTER` にある `your_voice_id_here` をコピーした Voice ID に、`your_elevenlabs_api_key_here` を自分の ElevenLabs API キーに置き換えて保存してください。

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
- 笑顔の差分を配置している場合は、ミナの絵を短く左クリックすると表情が変わり、最後のクリックから約2秒で元に戻ります。
- ミナの絵を左ドラッグすると移動します。完全に透明な部分をクリックすると、背後のウィンドウに届きます。
- ミナの絵を右クリックし、「話しかける」を選ぶと会話の小窓が開きます。入力欄に「おつかれ」などと入力し、「送信」を押してください。
- 送信後は小窓に「返事を考え中…」が表示され、考え顔の素材があればミナの表情も切り替わります。左クリックの笑顔が終わると、その時点の応答状況に合った表情に戻ります。
- 応答待ちでもミナを移動したり、小窓を閉じたりできます。閉じるとその会話は終了し、次に開いた小窓から新しく会話を始められます。
- エラーが表示された場合は、小窓の案内に従って設定を確認し、再送できます。
- 最新の返信は「ミナ」欄の ▶ で再生し、「停止」で生成や再生を止められます。別の返信の ▶ を押すと、その返信に切り替わります。「自動再生」は小窓を開いたときはオフです。
- 「ログ」を開くと最新のやり取りが表示され、過去のミナの返信も個別に読み上げられます。履歴は `%LOCALAPPDATA%\DesktopMina\history.json` に保存され、「全履歴を消去」から確認付きで削除できます。
- ミナの絵を右クリックし、「終了」を選ぶとアプリが閉じます。

## 立ち絵

ミナは『Daily Rhythm Companion（DRC）』に登場するキャラクターです。通常顔 `assets\mina.png` の出典は、DRC の `app/assets/images/characters/gentle_mina_demo.png` です。通常顔、話し顔、まばたきの3枚をリポジトリと通常モードの配布 ZIP に同梱します。

笑顔の差し替え先は `assets\mina_reaction.png` です。通常の立ち絵と同じ縦横比、描画位置、余白の透過 PNG を配置して再ビルドしてください。手元の動作確認には通常の立ち絵から生成した仮の差分を使用しています。笑顔はローカル素材として保持し、Git と配布 ZIP の対象外です。差分がない場合は通常の立ち絵で起動します。

考え顔の差し替え先は `assets\mina_thinking.png` です。通常の立ち絵に合わせた透過 PNG を配置して再ビルドしてください。考え顔もローカル素材として保持し、Git と配布 ZIP の対象外です。考え顔の素材がない場合は、通常の立ち絵と小窓の待機表示で動作します。

話し顔 `assets\mina_speaking.png` は、少し開いた口元を通常顔に合成した差分です。音声が再生されると口を開き、話し顔と通常顔が約180msごとに切り替わります。試作用の間隔は `DesktopMina.cs` の `MouthFrameInterval` で調整できます。笑顔の差分がある場合は左クリックの笑顔が最優先で、次に口パク、返信待ちの考え顔、通常顔が続きます。話し顔の素材がなくても読み上げは使えます。

まばたき `assets\mina_blink.png` は、閉じたまぶたを通常顔に合成した差分です。通常顔で待機中に4〜8秒のランダムな間隔で約120msだけ表示します。笑顔、返信待ち、音声再生、ドラッグ中はまばたきが止まります。素材がない場合は通常顔で動作します。

## ライセンス

[MIT ライセンス](LICENSE)の適用範囲は DesktopMina の自作コード（C#、Python ブリッジ、ビルドスクリプト）です。ミナの立ち絵とその表情差分、キャラクター設定（`characters/mina/`）は DesktopMina の MIT ライセンスの適用対象外です。

DRC 由来の立ち絵の出典は上記の「立ち絵」を参照してください。利用条件は [DRC の公開リポジトリにある既存の表記](https://github.com/murayan1982/daily-rhythm-companion-public/blob/main/LICENSE)を確認してください。DesktopMina の配布によって、これらの素材やキャラクター設定に新たな利用許諾は付与されません。

AI Character Framework は公式配布元から別途入手し、FW に付属する `LICENSE.txt` の条件に従ってください。

### 配布 ZIP への同梱

通常モード用とオフラインデモ用の ZIP を作る際は、配布用フォルダーにルートの `LICENSE` を `README.md`（デモ版は `README.txt`）と並べてコピーします。通常モード用の EXE、Python ブリッジ、公開済みの立ち絵3点とキャラクター設定は従来の配置を維持します。ZIP を別フォルダーに展開して、ルートの `LICENSE` がリポジトリの原本と一致することを確認します。
