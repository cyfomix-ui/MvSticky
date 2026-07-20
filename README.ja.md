# MvSticky

**MvSticky** は、Windows 11向けのタスクトレイ常駐型メディア付箋アプリです。テキストだけでなく、画像、動画、音声、PDF、Markdown、URLをデスクトップ上の付箋へまとめて置けます。

> Current version: **v0.3.22**

[English README](README.en.md)

## 主な機能

- タスクトレイから新規付箋、検索、付箋マップ、削除履歴、設定を操作
- タイトル／本文、付箋色、透明度、フォント、文字色、文字サイズを保存
- 画像／動画／音声／PDF／Markdown／通常ファイル／URLを添付
- ExplorerからのDrag & Dropとクリップボード貼り付け
- 複数メディアのカルーセル表示、右側サムネイル、並べ替え、連続再生
- 付箋内全表示、メディアサイズ、ズーム、表示位置の個別保存
- WebView2による付箋内ブラウザ、ホーム、更新、戻る／進む、お気に入り
- URLの定期更新、ワンショット更新、再生中メディアの更新抑止
- WebView2拡張機能のInstall／有効・無効／設定／削除
- WebView2のネイティブ配色を自動／ライト／ダークから選択
- Google、YouTube、Xなどホスト単位のサイト別配色設定
- PDF／Markdownのページ表示と、生成ページの右側サムネイル追加
- Tesseract OCRによる画像文字認識とクリップボードコピー
- 付箋キャプチャ、削除履歴、復元、アラーム、検索
- 日本語／英語UI（Windowsの表示言語に応じて切り替え）

## 最近の更新

### v0.3.22

- `notes.json`の原子的な保存、バックアップ、破損検出、世代復旧を追加
- 保存処理をデバウンス／直列化し、定期保存と終了時保存を強化
- 外部ドライブへの最新／履歴バックアップを追加
- 同一付箋内の重複メディア名／URLを防止し、安全なメディア削除確認を追加
- 英語UIの翻訳漏れを修正し、READMEを現行仕様へ更新

### v0.3.20

- WebView2ネイティブ配色のビルドエラーを修正

### v0.3.19

- URLメディアへWebView2ネイティブ配色を追加
- 自動／ライト／ダークを既定設定またはサイト別に保存
- URLヘッダーへ現在の配色状態を表示

詳細は [v0.3.22変更履歴](CHANGELOG_v0.3.22.md) と [従来の変更履歴](CHANGELOG_legacy.md) を参照してください。

## 必要環境

- Windows 11推奨
- .NET 8 Desktop Runtime、またはself-contained Publish
- Microsoft Edge WebView2 Runtime
- ビルド時：Visual Studio 2022または.NET SDK 8.x
- OCR利用時：Tesseract OCR 5.xと`jpn.traineddata`／`eng.traineddata`
- PDFページ画像化時：Popplerの`pdftoppm.exe`

## ビルド

```powershell
# Releaseビルド
.\build.ps1

# Publish
.\build.ps1 -Publish
```

Publish後は`publish`フォルダ内の`MvSticky.exe`を起動してください。既存フォルダへ上書き展開する場合も、`build.ps1`が古い`obj`／`bin`を削除します。

## 基本操作

| 操作 | 動作 |
|---|---|
| トレイ左クリック | 付箋マップを表示 |
| トレイ左ダブルクリック | 新規付箋を作成 |
| トレイ右クリック | 新規付箋、検索、履歴、設定、Help、終了 |
| 付箋ダブルクリック | 編集／表示モードを切り替え |
| ファイル／URL Drop | メディアを添付 |
| メディアクリック | 付箋内で表示／再生 |
| メディア右クリック | 種類別メニューを表示 |
| `Ctrl + V` | 文字、画像、ファイルを貼り付け |
| `F5` | URLメディアを更新 |

## WebView2と拡張機能

WebView2へ追加できるのは、`manifest.json`を含む**解凍済み拡張フォルダ**です。Chrome Web StoreからWebView2へ直接Installする方式ではありません。

URLヘッダーのパズルボタンでは、拡張機能管理とサイト別配色を操作できます。Chrome／Edge本体のプロフィールや設定はWebView2へ自動共有されません。

## OCR

画像メディアの右クリックメニューからTesseract OCRを実行できます。標準設定は`jpn+eng`です。

```powershell
tesseract --version
tesseract --list-langs
```

`--list-langs`に`jpn`と`eng`が表示されることを確認してください。

## データ保存場所

```text
%APPDATA%\MvSticky
```

主な保存内容：

- `notes.json`：付箋データ
- `deleted_notes.json`：削除履歴
- `browser_favorites.json`：ブラウザお気に入り
- `browser_color_schemes.json`：WebView2配色設定
- `browser_extensions.json`：拡張機能Install管理情報
- `ocr_settings.json`：OCR設定
- `MediaCopies`：添付メディアの保存コピー
- `DocumentPages`：PDF／Markdownページ画像キャッシュ
- `NoteCaptures`：付箋キャプチャ

## ソース構成

```text
app/
  App.xaml
  App.xaml.cs
  AppController.cs
  Models/
  Services/
  Windows/
Assets/
Help/
```

C#ソースは`app`配下に整理し、`App.xaml`と`App.xaml.cs`も同じフォルダに配置しています。

## 注意事項

- 動画／音声再生はWindows側のコーデックに依存します。
- WebView2拡張機能はChrome／Edge本体と完全互換ではありません。
- `PreferredColorScheme`はサイトがネイティブダーク対応している場合に反映されます。
- 大きなメディアを保存コピーするとディスク容量を使用します。
- 本アプリは開発中のため、仕様や保存形式が変更される場合があります。

## Repository

- GitHub: `https://github.com/cyfomix-ui/MvSticky`

## License

現在はライセンス未設定です。一般公開前に`LICENSE`を追加してください。

## v0.3.22 データ保護強化
- `notes.json.tmp` を完全書き込み・ディスクへFlush・JSON再検証後、`File.Replace` で原子的に置換します。
- 読み込み破損時は自動保存を停止し、`.bak` またはローカル世代バックアップから復元できます。
- 本文・位置変更は750msデバウンス、未保存変更は2分ごと、作成・削除等は即時保存します。
- 別ドライブの `latest` / `history` バックアップを設定できます。
- 同一付箋内の同名メディアと同一URLの重複追加を防止します。
- メディア削除時にプレビュー付き確認を表示し、実ファイルは削除しません。
