# MvSticky v0.1

Windows 11 向けのタスクトレイ常駐型メディア付箋アプリのファーストステップです。

## v0.1 機能

- タスクトレイ常駐
- トレイ右クリックから「新規付箋」
- デスクトップ上に小さい付箋ウィンドウを表示
- ダブルクリックで編集/閲覧モード切替
- その場で文字編集
- 位置・サイズ・色・本文・添付カードを `%AppData%\MvSticky\notes.json` に保存
- URL / 画像 / MP3 / MP4 / その他ファイルのDrag & Drop受付
- メディアはカード表示まで
- 画像はカード内にサムネイル表示
- MP3/MP4はv0.1ではカード表示のみ。インライン再生とスケジュールはv0.2以降
- デスクトップ/フォルダ背景の右クリックメニューへ「MvSticky 新規付箋」を登録/解除

## 右クリックメニューについて

トレイメニューの

- `デスクトップ右クリックに『新規付箋』を追加`

を押すと、HKCU配下に登録します。管理者権限は不要です。

登録先:

- `HKCU\Software\Classes\DesktopBackground\Shell\MvStickyNewNote`
- `HKCU\Software\Classes\Directory\Background\shell\MvStickyNewNote`

Windows 11 の新しい右クリックメニュー直下ではなく、環境によっては「その他のオプションを確認」側に表示されます。


## アイコン / スプラッシュ

`Assets` フォルダに以下を同梱しています。

- `MvSticky.ico` : アプリ本体 / タスクトレイ / 右クリックメニュー用アイコン
- `MvStickyIcon.png` : アイコン編集・確認用PNG
- `MvStickyLogo.png` : 文字入りロゴPNG
- `MvStickySplash.png` : 起動時スプラッシュ用PNG

`MvSticky.csproj` には `ApplicationIcon` として `Assets\MvSticky.ico` を設定済みです。
初回起動時には `SplashWindow` で `MvStickySplash.png` を約1.2秒表示します。
`--new-note` で右クリックメニューから起動された場合は、付箋作成を優先してスプラッシュは出しません。

## ビルド

Visual Studio 2022 で `MvSticky.sln` または `MvSticky.csproj` を開いてビルドしてください。

または PowerShell で:

```powershell
dotnet build -c Release
```

単体配布に近い形で出す場合:

```powershell
dotnet publish -c Release -r win-x64 -p:PublishSingleFile=true --self-contained false
```

完全自己完結にする場合:

```powershell
dotnet publish -c Release -r win-x64 -p:PublishSingleFile=true --self-contained true
```

## 操作

- トレイアイコンを右クリック: メニュー
- トレイアイコンをダブルクリック: 新規付箋
- 付箋をダブルクリック: 編集/閲覧切替
- 付箋の上部をドラッグ: 移動
- 右下グリップ: リサイズ
- 付箋へファイル/URLをDrop: カード追加
- カードの「開く」: 既定アプリ/ブラウザで開く
- カードの「×」: カード削除
- 付箋右クリック: 色変更、常に前面、削除など

## 次フェーズ案 v0.2

- MP3/MP4のインライン再生
- 付箋ごとの再生/停止/音量
- 再生中カードの強調表示
- 付箋内プレイリスト
- 指定時刻/曜日のスケジュール再生


## 2026-07-06 アイコン更新

- 採用アイコン: ライトグリーンの付箋が手前にあるデザイン
- 更新対象: `Assets/MvSticky.ico`, `Assets/MvStickyIcon.png`, `Assets/MvStickyLogo.png`, `Assets/MvStickySplash.png`
- 既存の `MvSticky.csproj` の `ApplicationIcon` 設定はそのままで利用できます。


## 2026-07-06 ビルド修正

WPF と WinForms を同時利用するため、`Application`, `TextBox`, `Button`, `Image`, `Brush` などの型名が衝突しないように、WPF/WinForms/System.Drawing の型を明示しました。

修正対象:

- `App.xaml.cs`
- `AppController.cs`
- `Windows/StickyNoteWindow.cs`
- `Windows/SplashWindow.cs`


## 2026-07-06 ビルド修正2

- WPF と WinForms / System.Drawing の型名衝突を避けるため、WPF側・WinForms側の型をalias指定しました。
- `Path`, `File`, `Directory`, `StreamReader`, `StreamWriter` 用に `System.IO` を明示追加しました。
- `HorizontalAlignment`, `Orientation`, `ColorConverter` などの曖昧参照をWPF側に固定しました。


## 2026-07-06 ビルド修正3

- `<ImplicitUsings>` を `disable` に変更し、WPF / WinForms / System.Drawing の暗黙using混在を止めました。
- 必要な `System`, `System.IO`, `System.Linq`, `System.Threading.Tasks` などは各ファイルに明示しました。
- これにより `Application`, `TextBox`, `Button`, `Image`, `Brush`, `Orientation`, `ColorConverter` などの衝突を避けます。


## 2026-07-06 UI/設定更新

今回の更新内容:

- 新規付箋の色をパステルカラーで順繰りに変更
- 閲覧モードではヘッダー、リサイズグリップ、外枠を非表示
- 閲覧モードでは付箋背景を薄くして、デスクトップに貼り付いた雰囲気へ調整
- 編集モードでは枠、ヘッダー、リサイズグリップを表示
- 編集中は Enter で編集終了、Shift+Enter で改行
- タスクトレイから新規作成した場合、カーソル位置より上側に付箋を表示
- タスクトレイ右クリックメニューに「設定」を追加
  - 既定の付箋サイズ
  - 既定フォント
  - 既定フォントサイズ
  - 既定フォント色
- 付箋右クリックメニューにフォント設定を追加
  - フォントタイプ
  - フォントサイズ
  - フォント色


## 2026-07-06 Exe単体配布修正

Exeだけでデスクトップへコピーして起動できるように、トレイアイコンを外部 `Assets\MvSticky.ico` ではなく、Exe内のWPF Resourceから読むように変更しました。

変更点:

- `Assets\MvSticky.ico` を `Content` ではなく `Resource` として埋め込み
- `AppController.LoadTrayIcon()` を `Application.GetResourceStream()` から読む方式に変更
- `Properties\PublishProfiles\SingleExeWinX64.pubxml` を追加
- `build.ps1 -Publish` で self-contained / single-file / win-x64 を出力するように変更

推奨公開コマンド:

```powershell
.\build.ps1 -Publish
```

または:

```powershell
dotnet publish .\MvSticky.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:PublishReadyToRun=false
```

出力された `publish` フォルダ内の `MvSticky.exe` だけをデスクトップへコピーして起動してください。

注意:
既に別の `MvSticky.exe` が起動中の場合、単一インスタンス制御により2個目はすぐ終了します。
動作確認時はタスクトレイの MvSticky を右クリックして「終了」してから、新しいExeを起動してください。


## 2026-07-06 フォーカス確定 / HoverPreview連携更新

- 編集中の付箋から別ウィンドウ、別付箋、デスクトップなどへフォーカスが移った場合、編集内容を確定して閲覧モードへ戻します。
- 添付カードのクリック、または `Preview` ボタンで外部プレビューアプリ連携を試みます。
- 連携対象として以下の実行ファイル名を探します。
  - `ExpHover.exe`
  - `HoverPreview.exe`
  - `MvHover.exe`
  - `MvHoverPreview.exe`
- 探す場所:
  - 起動中プロセスの実行ファイル
  - MvSticky.exe と同じフォルダ
  - 親フォルダ
  - `D:\tools`
  - `C:\tools`
  - PATH上
- 外部プレビューアプリが見つからない、または起動できない場合は、従来通り既定アプリ/既定ブラウザで開きます。

注意:
外部プレビューアプリ側が `ExpHover.exe "対象ファイルまたはURL"` のようなコマンドライン引数起動に対応している必要があります。
対応していない場合は、MvSticky側からは起動要求まではできますが、プレビュー対象を渡せません。


## 2026-07-06 buildfix

`FindExternalPreviewExecutables()` 内で `try/catch` と `yield return` を組み合わせていたため、C#コンパイルエラーになっていました。

修正内容:

- `yield return` を廃止
- 候補パスを `List<string>` に集める方式へ変更
- 最後に重複排除して `IEnumerable<string>` として返却


## 2026-07-06 更新日時 / 余白 / 小型プレビュー更新

- 付箋上部に最終編集日時を表示
  - 閲覧モード: 小さく表示
  - 編集モード: 少し大きめに表示
- 閲覧モードでは本文行を必要最小高さにして、カードとの余白を詰めるように変更
- 画像カードとの間隔を調整
- 動画カードにシネマ枠風の簡易サムネイル表示を追加
  - 現段階では動画の実フレーム抽出ではなく、動画ファイル用のプレースホルダー表示
- `Preview` ボタン/カードクリックで MvSticky 内の小型プレビューウィンドウを開くように変更
  - 画像: 小型ウィンドウで表示
  - 動画: 小型ウィンドウで MediaElement 再生
  - 音声: 小型ウィンドウで MediaElement 再生
  - URL/その他: 既定アプリ/既定ブラウザへフォールバック
- 外部 ExpHover/HoverPreview 連携処理は残してありますが、内部プレビューが使えるものは内部プレビューを優先します。

注意:
WPF `MediaElement` の再生対応は Windows 側のコーデックに依存します。再生できない形式は既定アプリ側へフォールバック検討が必要です。


## 2026-07-06 ドラッグ移動 / メニュー整理 / メディアカード操作更新

- 閲覧モードでも付箋本体をドラッグして移動できるようにしました。
  - クリックだけの場合は従来通り編集/プレビューなどの動作
  - 5px以上動かした場合に付箋移動として扱います。
- タスクトレイメニューを整理しました。
  - `全付箋を表示` の下に `メインモニタに移動` を追加
  - `設定` を `終了` の上へ移動し、区切り線を追加
- `メインモニタに移動` は、全付箋をプライマリモニターの作業領域内へカスケード配置します。
- 付箋ヘッダーの閉じる `×` ボタンを削除しました。
- 付箋右クリックメニューに `付箋を非表示` を追加しました。
  - `付箋を非表示`
  - 区切り線
  - `この付箋を削除`
- メディアカードの `Preview` ボタンと `×` ボタンを削除しました。
- メディアカードは左クリックでプレビュー/開く動作を行います。
- メディアカード右クリックメニューに `メディアを削除` を追加しました。


## 2026-07-06 ColorPicker / デスクトップ背面配置更新

- 付箋色メニューの一番下に `その他の色...` を追加しました。
  - Windows標準のColorDialogで自由に色を選べます。
- フォント色メニューにも `その他の色...` を追加しました。
- トレイメニューの `設定` 画面でも、既定フォント色に `選択...` ボタンを追加しました。
- 新規付箋や全付箋表示時に、付箋ウィンドウがExplorerなど通常アプリの前に出にくいように変更しました。
  - `ShowActivated=false`
  - 表示後に `SetWindowPos(HWND_BOTTOM)` で背面寄りへ配置
- 付箋は「デスクトップに貼り付いたもの」として扱いやすいように、通常アプリの操作を邪魔しにくい方向へ調整しています。

注意:
完全にデスクトップ背景そのものへ埋め込む方式ではありません。通常ウィンドウの背面寄りに置く方式です。


## 2026-07-06 クリップボード / メディアコピー / D&D更新

- 付箋右クリックメニューに `クリップボードから貼り付け` を追加しました。
- 付箋上で `Ctrl + V` でもクリップボード貼り付けできます。
- クリップボード内容の扱い:
  - Explorerでコピーした画像/動画/音楽/その他ファイル: `AppData\Roaming\MvSticky\MediaCopies` へコピーして付箋へ貼り付け
  - クリップボード画像/スクリーンショット: `AppData\Roaming\MvSticky\ClipboardMedia` へPNG保存して付箋へ貼り付け
  - URL: URLカードとして貼り付け
  - ローカルファイルパス文字列: `MediaCopies` へコピーして付箋へ貼り付け
  - 通常テキスト: 付箋本文へ追記
- D&DでDropされたファイルも `MediaCopies` へコピーして付箋へ貼り付けるように変更しました。
- メディアカード右クリックメニューに以下を追加しました。
  - `メディアをクリップボードへコピー`
  - `パス/URLをコピー`
  - `保存場所を開く`
  - `メディアを削除`
- メディアカードをドラッグすると、外部アプリ/ExplorerへファイルD&Dできるようにしました。

注意:
動画や音楽ファイルをコピー貼り付け/Dropした場合、実ファイルを `MediaCopies` にコピーします。大きな動画ではコピーに時間がかかる場合があります。


## 2026-07-06 About / GitHub Release Auto Update更新

- タスクトレイメニューに `MvStickyについて` を追加しました。
- `Windows/AboutWindow.cs` を追加しました。
  - アプリロゴ表示
  - 現在バージョン表示
  - GitHub URL表示
  - `最新版を確認`
  - `Download & Install`
- バージョンは `MvSticky.csproj` で管理します。

```xml
<Version>0.1.0</Version>
<AssemblyVersion>0.1.0.0</AssemblyVersion>
<FileVersion>0.1.0.0</FileVersion>
<InformationalVersion>0.1.0</InformationalVersion>
```

- `Services/UpdateService.cs` を追加しました。
  - GitHub Releases latest APIを確認
  - 既定リポジトリ: `https://github.com/cyfomix-ui/MvSticky`
  - 最新Releaseの `.exe` または `.zip` assetを検出
  - 現在バージョンより新しければAbout画面で通知
  - ボタン操作でダウンロード＆自己更新

Release作成時の注意:

- GitHub Releaseのタグは `v0.1.1` や `0.1.1` の形式にしてください。
- Release assetには `MvSticky.exe` 単体、または `MvSticky.exe` を含むZIPを添付してください。
- 自己更新は実行中Exeを直接上書きできないため、一時フォルダにPowerShell更新スクリプトを作り、MvSticky終了後にExeを置き換えて再起動します。

注意:
GitHubリポジトリ名を変更する場合は `Services/UpdateService.cs` の `RepositoryOwner` / `RepositoryName` / `RepositoryUrl` を変更してください。


## 2026-07-06 インラインメディア / 同一付箋D&D抑止更新

- メディアカードをクリックしたときに、別プレビューウィンドウを出さず、付箋内でインラインプレビューするように変更しました。
  - 画像: 付箋内画像をそのまま表示
  - 動画: 付箋内のシネマ枠内で再生
  - 音声: 付箋内の音声カードで再生
- 再生制御ボタンは出さない仕様です。
- メディアカードのドラッグが同じ付箋のDropに戻ってしまう場合は抑止するようにしました。
  - 外部アプリ/Explorerへ向けたD&Dは引き続き試行します。
  - 同一付箋内への再Dropは無視します。
- 静止画カード左側の画像アイコンを廃止し、画像右上に `🎨` バッジを表示するようにしました。
- 動画カードはシネマ枠を維持し、右上に音声付き想定の `♫` バッジを白文字で表示します。
  - 現段階ではffprobe等による実音声トラック判定ではなく、一般的な動画拡張子を音声付き想定として扱います。
- 音声カード表示を追加/調整しました。
  - MP3/WAV/FLAC/M4A/AAC/OGG等は音声メディアとして貼り付け可能です。
  - タグ画像抽出は未実装です。
  - 右上に黒文字の `♪` バッジを表示します。


## 2026-07-07 メディア高さ自動調整

- 閲覧モードでは、メディア数に応じて付箋の高さを自動で広げるように変更しました。
- 複数メディアがある場合、メディアカードが途中で切れにくくなります。
- 編集モードでは従来通り、付箋サイズ内でメディア一覧をスクロール表示します。
- インラインプレビューを開始した動画/音声は、必要高さを見積もって付箋を広げます。
- 画面からはみ出し過ぎないよう、作業領域の高さを上限にしています。


## 2026-07-07 メディア左側アイコン廃止

- 画像、動画、音声、URL、ファイルを含むメディアカード左側のアイコン列を廃止しました。
- メディア名、パス、サムネイル/インラインプレビューを左寄せで表示します。
- 画像は右上の `🎨` バッジ、動画はシネマ枠と `♫` バッジ、音声は `♪` バッジで種別を表現します。


## 2026-07-07 buildfix

- 左側メディアアイコン廃止時に、動画カードの左右フィルム枠用 `CreateFilmStrip()` まで消えていたためビルドエラーになっていました。
- `CreateFilmStrip()` を復旧しました。
- 左側アイコン列は廃止したまま、動画カード内の左右シネマ枠だけ維持します。


## 2026-07-07 メディアプレビュー修正

- メディアクリック時のインラインプレビュー処理を作り直しました。
- 動画/音声は `MediaElement` の `Loaded` / `MediaOpened` 両方で `Play()` を呼ぶようにして、再生開始失敗を減らしました。
- 画像プレビューは表示領域を広げ、右上 `🎨` バッジ付きで表示します。
- 動画カードのサイズを拡大しました。
  - 通常表示: 360 x 150
  - インライン再生: 360 x 205
- フィルム枠はカード高さから穴数を計算して描画するように変更しました。
- 音声カードのサイズも調整し、クリック時に付箋内で音声再生を開始します。
- クリックするたびにインラインプレビューのON/OFFを切り替えます。
- WPF標準プレイヤーで再生できない形式の場合は、カード内にエラーメッセージを表示します。

注意:
WPF `MediaElement` はWindows側のコーデック依存です。動画によっては黒画面や再生失敗になることがあります。その場合は次段階で LibVLCSharp または ffplay 連携方式を検討してください。


## 2026-07-07 音声タグ画像 / 再生停止更新

- MP3のID3v2 `APIC` フレームを読み、埋め込みジャケット画像を音声カード背景に表示する処理を追加しました。
- タグ画像が無い/読めない音声は従来の `AUDIO` 表示へフォールバックします。
- 音声カードの高さ見積もりを調整し、ジャケット画像表示時に切れにくくしました。
- インライン再生中のメディアカード外をクリックした場合、インラインプレビューを閉じて再生を停止します。
- MvSticky以外へフォーカスが移った場合もインラインプレビューを閉じて再生を停止します。

注意:
現時点のタグ画像読み取りはMP3 ID3v2/APICを対象にした簡易実装です。M4A/FLAC/OGG等の埋め込み画像は未対応です。


## 2026-07-07 動画停止時サムネイル復帰

- 動画のインライン再生が最後まで到達した場合、カード表示を再生前のサムネイル状態へ戻すようにしました。
- 再生失敗時も、エラーメッセージとともにサムネイル用のオーバーレイ表示へ戻します。
- 外クリックによる停止時は従来通りインライン再生を解除し、元のカード表示へ戻します。


## 2026-07-07 動画Shellサムネイル対応

- 動画カードのプレースホルダー表示を改善し、Windows Shell の `IShellItemImageFactory` から動画サムネイル取得を試みるようにしました。
- 貼り付け直後の動画カードでも、Explorerで出るような動画サムネイルを表示します。
- 再生終了後・再生失敗後も、同じShellサムネイル表示へ戻します。
- サムネイルが取得できない場合だけ、従来の黒背景＋再生三角アイコンへフォールバックします。
- 動画の拡張子表示と音声バッジはサムネイル上にオーバーレイ表示します。

注意:
ShellサムネイルはWindows/Explorer側のサムネイル生成機能に依存します。対象形式のサムネイルがExplorerで生成できない場合は、MvSticky側でも取得できないことがあります。


## 2026-07-07 コピー元パス / 保存コピー フォールバック更新

- `NoteBlock` に `OriginalSource` を追加しました。
- ファイルDrop / Explorerからのコピー貼り付け / ローカルパス貼り付け時に、
  - `Source`: MvSticky管理下の保存コピー
  - `OriginalSource`: コピー元の元ファイルパス
  を保持するようにしました。
- 付箋カード上のパス表示は、可能な限りコピー元 `OriginalSource` を表示します。
- コピー元が削除/移動されて見つからない場合は、表示上は「元ファイルなし / 保存コピー使用」と出し、実操作では保存コピー `Source` へフォールバックします。
- 右クリックメニューを調整しました。
  - `コピー元の場所を開く`: コピー元が存在すればコピー元フォルダ、無ければ保存コピー側を開く
  - `保存コピーの場所を開く`: `%APPDATA%\MvSticky\MediaCopies` 側の保存コピーの場所を開く
- `パス/URLをコピー` と外部D&Dも、コピー元が存在すればコピー元、存在しなければ保存コピーを使います。

既存の古い付箋データには `OriginalSource` が無いため、その場合は従来通り `Source` の保存コピーを表示/使用します。
