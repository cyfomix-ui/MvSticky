# MvSticky

**MvSticky** は、Windows 11 向けのタスクトレイ常駐型メディア付箋アプリです。通常のテキスト付箋に加えて、画像・動画・音声・PDF・Markdown・URLブラウザをデスクトップ上の付箋へまとめて貼り付けられます。

> Current version: **v0.2.97**

[English README](README.en.md)

## 主な機能

- タスクトレイ常駐とデスクトップ付箋作成
- タイトル / 本文付きのテキスト付箋
- 付箋ごとの色、透明度、フォント、文字色、文字サイズ変更
- 画像 / 動画 / 音声 / PDF / Markdown / 通常ファイルの添付
- ExplorerからのDrag & Drop、クリップボード貼り付け
- WebView2による付箋内ブラウザ表示
- ブラウザのお気に入り、ホーム、更新、戻る/進む、現在表示URLの保存
- URLサムネイルの取得、現在枠サイズでの再キャプチャ
- ブラウザ内定期更新、タイマー表示、ループ表示
- メディアごとの横幅 / 縦幅 / 内部ズーム / 表示位置保存
- 編集時の本文欄とメディア欄の分割調整
- 時刻指定アラーム、毎日定刻、毎時指定分、タイマー
- 付箋検索、付箋パレット、削除付箋履歴と復元
- WebView2拡張機能管理とInstall Help
- OS表示言語が日本語でない場合の英語UIフォールバック

## スクリーンショット

起動時スプラッシュやアイコンは `Assets` フォルダに同梱されています。

- `Assets/MvSticky.ico`
- `Assets/MvStickyIcon.png`
- `Assets/MvStickyLogo.png`
- `Assets/MvStickySplash.png`

## 必要環境

- Windows 11 推奨
- .NET 8 Desktop Runtime、または self-contained publish
- Microsoft Edge WebView2 Runtime
- Visual Studio 2022 または .NET SDK 8.x

WebView2 Runtime は通常のWindows 11では入っていることが多いですが、環境によっては別途インストールが必要です。

## ビルド

Visual Studio 2022 で `MvSticky.sln` を開いてビルドできます。

PowerShellでは以下です。

```powershell
# 通常ビルド
dotnet build -c Release

# 単体配布向けPublish
.\build.ps1 -Publish
```

Publish後は `publish` フォルダ内の `MvSticky.exe` を起動してください。既にMvStickyが起動中の場合は、トレイメニューから終了してから差し替えてください。

## 基本操作

| 操作 | 内容 |
|---|---|
| トレイアイコン右クリック | 付箋検索、新規付箋、全付箋表示、設定、Help、終了など |
| トレイアイコン左クリック | 付箋パレットを表示 |
| トレイアイコンダブルクリック | 新規付箋を作成 |
| 付箋ダブルクリック | 編集 / 表示モード切替 |
| 付箋ドラッグ | 付箋移動 |
| 付箋右クリック | コピー、貼り付け、色、フォント、透明度、削除など |
| ファイル / URL Drop | 付箋へメディア添付 |
| メディアカードクリック | 付箋内プレビュー / 再生 / ブラウザ表示 |
| メディアカードダブルクリック | 既定アプリまたは既定ブラウザで開く |
| `Ctrl + ホイール` | マウス位置に応じた文字サイズ変更 |
| `Ctrl + Shift + ホイール` | マウス位置に応じた文字色変更 |
| `Alt + ホイール` | 付箋色変更 |
| `F5` | 付箋内ブラウザ / URLサムネイル更新 |

詳細はアプリ内の `Help` → `MvStickyの使い方` を参照してください。

## WebView2拡張機能について

WebView2の標準APIでInstallできるのは、`manifest.json` を含む**解凍済み拡張フォルダ**です。Chrome Web Storeから直接ワンクリックInstallする方式ではありません。

MvStickyの `拡張機能を管理` → `InstallHelp` から、Chrome / EdgeのProfile候補や拡張ID、Install対象フォルダを確認できます。

## データ保存場所

主なデータは以下に保存されます。

```text
%APPDATA%\MvSticky
```

含まれるデータ例:

- `notes.json` : 付箋データ
- `deleted_notes.json` : 削除付箋履歴
- `browser_favorites.json` : ブラウザお気に入り
- `MediaCopies` : 添付メディアの保存コピー
- `DeletedNoteCaptures` : 削除付箋履歴用キャプチャ

## 注意事項

- WPF `MediaElement` の再生可否はWindows側のコーデックに依存します。
- WebView2拡張機能はWebView2 Runtime / SDK の制約を受けます。
- 大きな動画や音声を貼り付けると、保存コピーに容量を使います。
- 本アプリは開発中のため、仕様や保存形式は今後変更される可能性があります。

## License

現時点ではライセンス未設定です。公開前に `LICENSE` ファイルを追加してください。


## v0.2.86 media carousel

- 画像・動画・音楽が複数貼り付けられている場合、ブラウザURLを除外して1つの「メディア束」カードにまとめるようにしました。
- メディア束カード上部に `◀` / `n/N` / `▶` / `☰` を表示し、前後のメディアへ移動できます。
- 静止画像は再生中扱いの場合に約3秒で次のメディアへ進みます。
- 動画・音楽は再生終了時に次のメディアへ進みます。
- 動画・音楽の下部に `00:00/xx:xx` 形式の再生位置/再生時間を表示します。
- 複数メディア表示中も、現在表示中メディアの `付箋内全表示` / `枠内表示` / サイズ調整メニューを利用できます。

## v0.2.86 note capture / media carousel list

- 付箋右クリックメニューに `この付箋をキャプチャ` を追加しました。
  - `%APPDATA%\MvSticky\NoteCaptures` にPNG保存します。
  - WebView2表示中の付箋も拾いやすいよう、画面上の付箋ウィンドウをキャプチャします。
- 複数メディア束カードに `☷` リストボタンを追加しました。
  - 格納メディア一覧をポップアップ表示します。
  - 一覧から任意の画像・動画・音楽へ移動できます。

## v0.2.86 media frame stretch / carousel thumbnails / delete current media

- Multiple image/video/audio media in a note now stretch with the note frame more naturally.
- The media carousel frame shows a vertical thumbnail list inside the media frame when multiple media items are stored.
- Clicking a thumbnail moves to that media and starts display/playback.
- Right-clicking the media frame or a thumbnail opens the selected media menu, including `このメディアを削除`.
- Deleting the current media removes it from the note's stored media list and reclamps the carousel index.


## v0.2.88 media carousel stability fix

- 複数メディア束カードで外側ScrollViewerが勝手にスクロールし、上部操作バーが隠れる問題を修正しました。
- 複数メディア束では外側スクロールを止め、右側サムネール一覧だけを内部スクロールさせるようにしました。
- 付箋リサイズ時のメディア枠高さ計算を、付箋全体ではなく実際のメディア表示行に合わせるようにしました。
- インラインメディア停止時に `_inlinePreviewBlockId` を確実に解除し、再クリックで止まらない/再描画後も再生状態扱いになる問題を修正しました。
- 終了時は再描画を伴うプレビュー停止を避け、タイマーとWebView2だけを静かに止めて終了しやすくしました。
- バージョンXMLを `0.2.88` / `0.2.88.0` に更新しました。


## 2026-07-08 v0.2.88 media carousel play-all

- 複数メディア束の右側サムネール一覧を右クリックした時のメニューに `全メディアを再生` を追加しました。
- `全メディアを再生` は、付箋内の画像/動画/音楽メディアを `.m3u8` プレイリストとして `%APPDATA%\MvSticky\Playlists` に作成し、Windowsの既定プレイヤーへ渡します。
- `.m3u8` に関連付けがない場合は、各メディアを既定アプリで開くフォールバックを行います。

## 2026-07-08 v0.2.89 empty body text area minimize

- 本文が空でメディアがある付箋では、保存済みの本文/メディア分割比率に引きずられず、本文欄を最小化してメディアを上詰め表示するようにしました。
- 編集モードでも本文が空の場合は本文入力欄を1行ぶんに抑え、メディア束カードを上側へ寄せます。
- 空本文状態で大きな本文欄比率が保存されないよう、分割比率保存処理も調整しました。
- バージョンXMLを `0.2.89` / `0.2.89.0` に更新しました。


## 2026-07-08 v0.2.90 film strip density adjustment

- 動画カード左右のシネマ枠の穴数を調整しました。
- 高さがある動画/音声アートワーク表示でも、上下端までフィルム穴が自然に並ぶようにしました。
- `CreateFilmStrip()` を固定Marginの `StackPanel` から `UniformGrid` へ変更し、概ね2コマ前後多く表示される密度に調整しました。
- バージョンXMLを `0.2.90` / `0.2.90.0` に更新しました。


## 2026-07-08 v0.2.92 media carousel thumbnail reorder

- 複数メディア束の右側サムネール一覧で、サムネールをドラッグ＆ドロップして再生順を並べ替えられるようにしました。
- サムネールを上半分へDropするとその項目の前、下半分へDropするとその項目の後ろへ移動します。
- 並べ替え後は付箋データへ保存され、次回起動後も順番を維持します。
- ブラウザURLは対象外で、画像・動画・音楽メディアのみを対象にしています。
- バージョンXMLを `0.2.92` / `0.2.92.0` に更新しました。

## 2026-07-08 v0.2.92 media carousel internal D&D fix

- 複数メディアの右側サムネール一覧でD&D並べ替えしたとき、外部ファイルDropとして誤判定され、同じメディアがコピー追加される問題を修正しました。
- カルーセル内部D&D専用のデータ形式をWindow側のPreviewDragOver/Dropでも先に判定し、外部Drop処理へ流さないようにしました。
- サムネールD&D開始時は通常メディアカードの外部D&D候補を解除し、並べ替え操作と外部コピー操作を明確に分離しました。
- 右側サムネールのD&Dは従来通り、上半分Dropで前、下半分Dropで後ろへ移動します。

### v0.2.93

- 付箋パレット右側リストに項番を表示。
- 付箋マップ上の付箋枠をD&Dで移動できるように変更。
- Drop確定時に実付箋位置を更新・保存。


### v0.2.94

- 付箋マップ上の付箋枠D&D移動を安定化しました。
- ドラッグ中はマップ上の仮表示だけを動かし、Drop確定時だけ実付箋位置と保存データへ反映します。
- `LostMouseCapture` による二重確定/二重保存を抑止し、2回目以降のD&Dで重くなったり終了する問題を抑制しました。


### v0.2.95

- `NotePaletteWindow.cs` のビルドエラーを修正しました。
- `Action<Guid, double, double, bool>` delegate 呼び出しに名前付き引数 `commit:` を使っていたため、C#で `CS1746` が発生していました。
- delegate呼び出しを位置引数へ変更し、付箋マップD&D安定化処理は維持しています。
- バージョンXMLを `0.2.95` / `0.2.95.0` に更新しました。


## v0.2.96 note palette title / click-only highlight

- 付箋パレットのウィンドウタイトルに `MvSticky Ver 0.2.96` を表示するようにしました。
- 付箋パレットのリスト移動・マップ上ホバーでは実付箋側を強調しないように変更しました。
- リストクリック、またはマップ上の付箋枠クリック時だけ、実付箋側をオレンジ枠で強調します。
- マウス移動中の実付箋側再描画を減らし、付箋マップ操作の安定性を上げました。

## v0.2.97 tray menu stick all notes behind

- トレイ右クリックメニューの `全付箋を表示` の下に `全付箋を貼付け` を追加しました。
- `全付箋を貼付け` は、現在表示中の付箋をまとめて通常ウィンドウの背面側へ戻します。
- 後面化時は `常に前面` 状態も解除し、デスクトップに貼り付いた付箋として扱いやすくしました。
