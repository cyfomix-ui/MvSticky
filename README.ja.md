# MvSticky

**日本語** | [English](README.en.md)

**MvSticky** は、Windows 11 向けのタスクトレイ常駐型メディア付箋アプリです。通常のテキスト付箋に加えて、画像・動画・音声・PDF・Markdown・URLブラウザをデスクトップ上の付箋へまとめて貼り付けられます。

> Current version: **v0.2.82**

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
