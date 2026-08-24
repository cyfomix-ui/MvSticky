# MvSticky for Windows

[English README](README_EN.md)

<p align="center">
  <img src="docs/Title01.png" alt="MvSticky desktop notes overview" width="100%">
</p>

**MvSticky** は、テキストだけでなく画像・動画・音声・URLをデスクトップへ貼り付けて扱える、Windows向けメディア付箋アプリです。複数モニター向けの付箋マップ、サムネイル表示、複数選択・矩形選択、Google Drive / PWA連携にも対応しています。

> Current source version: **v0.7.44**

### v0.7.44

- 高速化した段階展開を維持しつつ、保存済みURL付箋のWebView2を付箋本体の展開後に順次自動表示

### v0.7.43

- 起動時の付箋ウィンドウ生成を分割し、入力・描画を妨げない優先度で段階展開
- リッチテキスト、添付カード、右クリックメニューの初期化を遅延し、添付カードの重複構築を解消
- WebView2は起動時に一括生成せず、URLカードをクリックした時だけ読み込み

### v0.7.42

- 起動時のバックアップ先確認を廃止し、通常の付箋保存から外部／ネットワークドライブへのバックアップを分離
- 外部バックアップをトレイメニューからの明示実行へ変更し、バックグラウンド処理化してUI停止を防止

## 主な機能

- テキスト付箋：色、透明度、フォント、文字サイズ、文字色
- 画像 / 動画 / 音声 / 文書 / URLの貼り付け
- WebView2を使った付箋内ブラウザ枠
- 通常 → 2倍 → サムネイル表示と拡大プレビュー
- 複数モニター対応の **付箋マップ**
- `Ctrl + クリック`、またはデスクトップの **矩形選択** による複数選択
- 選択付箋の同時移動、端揃え、幅/高さ合わせ、均等割
- 付箋検索、削除付箋履歴、位置プリセット
- Google Drive appDataFolderを使ったPC / PWA間のデータ交換
- PWAから届いた **スマホ付箋** をPCへDrag & Drop配置
- 日本語UI / 非日本語OSでの英語フォールバック
- 黒系ダークUI

## 対応環境

- Windows 11 / Windows 10（64-bit）
- .NET 8
- Publishターゲット: `win-x64`
- Web表示機能: Microsoft Edge WebView2 Runtime

ソースからビルドする場合は **.NET 8 SDK** が必要です。

## ビルド

PC版のみを通常ビルド:

```powershell
.\build.ps1 -PCOnly
```

PC版をPublish:

```powershell
.\build.ps1 -PCOnly -Publish
```

公式Cloud設定を使ったPC Release Publish:

```powershell
.\build.ps1 -PCOnly -Publish -OfficialRelease
```

`-OfficialRelease` では `%APPDATA%\MvSticky\BuildConfiguration.json` が必要です。秘密情報はリポジトリへコミットしないでください。形式は `BuildConfiguration.example.json` を参照してください。

### 出力

Publish時は `bin\x64\Release\net8.0-windows\win-x64\publish\` 以下に生成されます。

## 基本操作

| 操作 | 内容 |
| --- | --- |
| トレイアイコン 左クリック | 付箋マップを開く |
| トレイアイコン ダブルクリック | 新規付箋 |
| 付箋タイトル部をドラッグ | 移動 |
| 付箋タイトル部をダブルクリック | 通常 → 2倍 → サムネイル → 通常 |
| `Ctrl + 付箋クリック` | 複数選択 / 解除 |
| 選択されていない付箋を通常クリック | 複数選択を解除 |
| デスクトップをトリプルクリック → 矩形選択 | 範囲内付箋をまとめて選択 |
| 付箋マップで `F5` | 実配置を再取得して更新 |

選択された付箋はオレンジ枠になり、まとめて移動したり、上/左/右/下端合わせ、幅/高さ合わせ、均等割を利用できます。

## サムネイル表示

付箋をサムネイル化すると、デスクトップ上の占有面積を小さくできます。設定で「プレビューを表示する」をONにすると、クリック/ホバーで拡大プレビューを表示できます。ホーバー倍率も変更できます。

付箋マップ上の付箋をダブルクリックすると、実配置側と同期して通常表示 ⇄ サムネイル表示を切り替えます。

## スマホ付箋 / PWA

トレイメニューの **「スマホ付箋」** から、PWA側で作成された新規付箋を確認できます。

- 「全体」と端末種別タブで表示
- 付箋カード全体をデスクトップ/付箋マップへDrag & DropしてPCへ展開
- PCへ展開後はスマホ付箋一覧から除外
- 未展開付箋は右クリックから「ドライブ上から削除」可能
- 展開付箋は端末カテゴリの色を引き継ぎます

## Google Driveとの関係

MvStickyでは **PCローカル付箋を基本データ** として扱います。Google Drive `appDataFolder` は、PCとPWA間でデータを受け渡す公開スナップショット/交換層です。

- PCローカルの付箋をDrive/PWAから自動上書きしない
- PCへのスマホ付箋取り込みは明示操作
- OAuth秘密情報はソースへ含めない
- 認証情報やキュー、ログ等はユーザーデータ領域へ保存

## ユーザーデータ

主な保存先:

```text
%APPDATA%\MvSticky
```

代表的な内容:

```text
notes.json
settings.json
CloudAuth\
Cloud\
Logs\
Playlists\
WebView2UserData\
ClipboardMedia\
MediaCopies\
BrowserThumbnails\
NoteCaptures\
```

実行ファイルの横へユーザーデータを作らず、原則 `%APPDATA%\MvSticky` へ集約します。

## Help

アプリのトレイメニュー → **Help** から、同梱HTML Helpを開けます。

- `Help/MvStickyFeatures.ja.html` — 機能紹介
- `Help/MvStickyUsage.ja.html` — 詳細操作
- `Help/MvStickyFeatures.en.html` — English feature overview
- `Help/MvStickyUsage.en.html` — English user guide

OS表示言語に応じて日本語/英語を自動選択し、Helpページ上から手動切替もできます。

## リポジトリ構成

```text
app/                 Windowsアプリ本体
Assets/              アイコン / ロゴ / Splash
Help/                日英HTML Help
mobile-pwa/          Vue/Vite PWA
Tools / tools/       補助ツール
BuildPC.ps1          PCビルド
BuildPWA.ps1         PWAビルド
build.ps1            互換ラッパー
```

PC版とPWA版のビルドは分離されています。PC/PWA間の交換データ仕様は両者で共有するため、Cloudモデルを変更する場合は互換性に注意してください。

## GitHubへ公開する際の注意

リポジトリへ以下をコミットしないでください。

- `%APPDATA%\MvSticky\BuildConfiguration.json`
- Google OAuth Client Secret / Token
- `bin/`, `obj/`, `node_modules/`
- ユーザーの `notes.json`, `settings.json`, CloudAuth, ログ
- 大容量のサンプル動画/音声本体

サンプルメディアはソースZIPに含めず、必要ならGitHub Releases等の別配布を推奨します。

## License

現時点でリポジトリ内にLicenseファイルが存在しない場合、公開前に利用条件を決めて `LICENSE` を追加してください。

---

MvSticky v0.7.44

Repository: https://github.com/cyfomix-ui/MvSticky
