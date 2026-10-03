# MvSticky

**MvSticky** は、Windows 11向けのタスクトレイ常駐型メディア付箋アプリです。テキストだけでなく、画像、動画、音声、PDF、Markdown、URLをデスクトップ上の付箋へまとめて置けます。

> Current version: **v0.5.26**

[English README](README.en.md)
### v0.5.26
- Fixed the Windows Vitest path resolution in `v518.test.ts` by using `process.cwd()` and `node:path`.

### v0.5.19
- Driveから新規取得した付箋を、既存配置を動かさず現在の最後尾へ追加するよう修正。
- Android／iPhoneで撮影したローカル動画から端末内でJPEGサムネイルを生成し、クラウド送信前に付箋へ反映するよう修正。

### v0.5.14

- 旧 `v510.test.ts` を、現行のキャプチャフェーズ式Androidページスワイプ実装に合わせて更新。
- アプリ本体の動作変更はありません。

### v0.5.12
- Fixed Android board paging so horizontal swipes starting on a note can change pages.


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

### v0.5.12

- 起動時の自動OAuth再接続を廃止したv0.5.08仕様に合わせ、残っていた旧PWAテストを更新しました。
- アプリ本体のキャッシュ優先起動・明示更新時再接続の動作に変更はありません。


### v0.5.08

- Updated three legacy PWA tests for the v0.5.06 background Drive reconnect flow.
- No application runtime behavior was changed.

### v0.5.06

- クイック整列で保存データがない場合の案内ダイアログについて、WPF列挙型を完全修飾しWindowsビルドエラーを修正しました。

### v0.5.00

- 「付箋整列」の「並べて整列」は、付箋を別モニターへ移動せず、現在存在するモニター内で個別に整列するよう変更しました。
- デスクトップのトリプルクリックメニューを「新規付箋」「付箋検索」「クイック保存」「クイック整列」へ変更しました。
- 「クイック保存」は現在の全付箋位置を即時保存し、「クイック整列」はその保存位置を再現します。
- 通常の名前付きジオメトリ保存／呼出機能は引き続き利用できます。



### v0.4.97

- Local-first behavior is now the formal test contract.
- Locally captured media appears immediately; upload completion does not trigger a full Drive refresh or board rearrangement.
- Trash removal is immediate on screen, with Drive processing in the background.

### v0.4.91

- Updated the legacy search-title test to validate the current “付箋検索 / Note search” heading. Production behavior is unchanged.

### v0.4.72

- Fixed the unterminated string literal in the PWA `v469.test.ts` contract test.
- Production code, file selection, Drive sync, and PC-local notes are unchanged.

### v0.4.69

- PWAの音楽・動画・添付で、対応ブラウザでは端末ファイルピッカーを直接開くようにしました。
- 複数ファイルの追記、最新追加ファイルのプレビュー、選択済みファイル一覧に対応しました。
- 下部ホームボタンと追加ボタンを拡大し、追加メニューへ短い日本語ラベルを表示しました。

### v0.4.66

- Drive管理画面のダークコンテキストメニューテンプレートで、`Border`ブラシフィールドがWPFの`Border`型を隠していたため発生したビルドエラーを修正。
- Drive同期、PWA、PCローカル付箋の動作は変更していません。

### v0.4.59
- Fixed the v0.3.75 compatibility test to validate `CloudManagerSyncState` from the current Drive Manager model file.
- No production synchronization behavior or PC local data handling was changed.

### v0.4.40

- v0.4.34のPC原本保護・Drive正規ルート選択・アカウント別PWAキャッシュ設計に反する旧同期テストを、実際の関数動作を検証するテストへ更新しました。
- 重複MvStickyルートはmanifest.jsonのDrive modifiedTime、UpdatedAtUtc、root IDの順で正規ルートを決定し、他ルートを自動混合しないことを検証します。
- PWAでアップロード直後の付箋をDrive再取得確認まで保持するrecentUploads保護を追加しました。
- IndexedDB DB_VERSION固定値テストを廃止し、既存ストアを維持した上位バージョンへの移行を検証します。

### v0.4.02

- `v072.test.ts`のDrive管理テストを、旧文言「ドライブから削除」ではなく現行の「ゴミ箱へ移動」とゴミ箱管理ウィンドウ契約を検証するよう修正しました。
- Windows／PWA／ローカル付箋のVersionを0.4.02へ統一しました。

### v0.3.98
- PWAのメインパネル右下に、付箋をドラッグして移動できるDriveゴミ箱を追加しました。
- ゴミ箱へ重ねると蓋が開き、Drop時に付箋が吸い込まれるアニメーションを表示します。
- iPhoneのメインパネル下部余白を縮小し、音声認識本文枠を従来の約3/4へ短縮しました。
- Windowsの「ドライブを管理」にゴミ箱アイコンと別ウィンド一覧を追加しました。
- Driveゴミ箱データはPWA／WindowsがDriveへ接続した際に30日経過分を自動消去し、一覧から任意に完全消去できます。
- v0.3.97で表面化したPWA回帰テスト2件を、現在の翻訳属性とキャッシュ実装に合わせて修正しました。

### v0.3.97
- 設定画面とボード検索画面を、常設メインパネル上のフローティング枠として表示します。
- PWA端末キャッシュを音声・動画・静止画・付箋サムネイル・タグ画像・SRT字幕へ拡張しました。
- 再生パネルに再生中の付箋名、曲サムネイル、現在時刻のSRT字幕1行を表示します。
- WindowsからのCloud転送時、同一フォルダまたは`srt`フォルダの同名`.srt`を一緒に転送します。

### v0.3.96

- PWAのDrive同期回帰テストを、実装文字列の完全一致ではなく処理順を検証する方式へ修正
- v0.3.95で追加した同期完了アイコン処理を維持したまま、同期後にホームへ戻る仕様を確認可能に変更
- 将来のVersion更新でv0.3.95テストが失敗しないよう、Version整合テストを現行Version参照へ修正

### v0.3.95

- PWA音声認識の停止状態をグレー表示へ変更
- 追加メニューを10秒後に自動格納
- 追加画面の保存／破棄をDrive保存・ゴミ箱アイコンへ変更
- 設定画面の接続、同期、更新、コピー、キャッシュ操作を状態付きアイコンへ変更
- 設定画面を20秒無操作でホームへ戻すよう変更

### v0.3.27

- 英語UIの動的ツールチップとWebView2配色表示の翻訳漏れを修正
- GitHub公開用READMEを現行仕様へ更新

### v0.3.20

- WebView2ネイティブ配色のビルドエラーを修正

### v0.3.19

- URLメディアへWebView2ネイティブ配色を追加
- 自動／ライト／ダークを既定設定またはサイト別に保存
- URLヘッダーへ現在の配色状態を表示

詳細な変更履歴は [CHANGELOG_legacy.md](CHANGELOG_legacy.md) と作業ログを参照してください。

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

## Cloud Transfer v0.3.36

MvSticky can manually transfer one note at a time to Google Drive appDataFolder. Google sign-in starts only after an explicit transfer/login request. The default limit is 256 MB per note; packages above the limit are not uploaded. Media categories are configurable, passwords are never stored, OAuth tokens are DPAPI-encrypted, and this feature is separate from recovery backups. OneDrive is planned for a later release.


### OAuth diagnostics (v0.3.36)
OAuth token endpoint errors are parsed and safely redacted.


### Official OAuth build credentials (v0.3.36)
Official release builds inject both the Google Desktop OAuth client ID and client secret at build time. They are not stored in the public source or user settings. PKCE remains enabled.

### Google Drive API diagnostics (v0.3.39)

Cloud transfer now checks access to `appDataFolder` before uploading and reports sanitized Google Drive API reasons for disabled APIs, insufficient scopes, rate limits, storage quota errors, and other failures. The Drive API must be enabled in the same Google Cloud project as the official OAuth client. Local notes and backups remain saved when Cloud transfer fails.


## MvSticky Mobile PWA

`mobile-pwa/` に、Google Driveの`appDataFolder`へ転送済みの付箋をiPhone／Androidで閲覧する独立Vue 3 PWAを追加しています。Windows版Desktop OAuth Clientとは別のWeb Client IDを使用し、Firebase Hostingへ静的配置します。詳細は`mobile-pwa/README.ja.md`、`mobile-pwa/docs/FirebaseHostingSetup.ja.md`、`mobile-pwa/docs/MobileUsage.ja.md`を参照してください。将来は固定URLをWindows版からQRコード表示できます。

### v0.4.02

- ホーム画面のDriveゴミ箱を同じ高さの左下へ移動し、ホーム以外では非表示にしました。
- iPhoneで保存済みアカウントがある場合、起動時にGoogle Driveへ自動再接続するようにしました。


## Sample Release workflow

```powershell
.\SamplePack.ps1 -Clean
.\UploadSampleRelease.ps1
.\build.ps1 -Publish -OfficialRelease -DeployPwa
```

`UploadSampleRelease.ps1` runs `SamplePack.ps1 -Clean` automatically unless `-SkipGenerate` is specified. Firebase Hosting receives only the PWA and the small sample-pack.json; media assets are uploaded to the fixed GitHub Release tag.
