# MvSticky Mobile PWA — Firebase Hosting設置手順

## 1. 必要な環境

- Node.js 20.19以上（推奨：現行LTS）
- npm
- Googleアカウント
- Google Cloud／Firebaseプロジェクトを編集できる権限
- PowerShell 7またはWindows PowerShell

確認：

```powershell
node --version
npm --version
```

## 2. Firebase CLI

```powershell
npm install -g firebase-tools
firebase --version
```

## 3. FirebaseプロジェクトとHosting

1. Firebase Consoleで「プロジェクトを追加」。Google Drive APIとWindows版OAuth Clientを持つGoogle Cloudプロジェクトを選ぶか、同じGoogle CloudプロジェクトへFirebaseを追加します。
2. 「Hosting」→「始める」を選択します。
3. Firestore、Storage、Functionsは作成不要です。
4. 無料のSparkプランから開始できます。Hostingの使用量はFirebase Consoleの「使用量と請求」で確認します。

## 4. Google Drive API

Google Cloud ConsoleでWindows版Desktop Clientと**同じプロジェクト**を選び、「APIとサービス」→「ライブラリ」→「Google Drive API」を有効化します。反映には数分かかる場合があります。

OAuth同意画面のData Accessへ次を登録します。

```text
openid
email
profile
https://www.googleapis.com/auth/drive.appdata
```

テスト公開中は「Audience」→「Test users」へ利用者のGoogleアカウントを追加します。

## 5. PWA専用Web OAuth Client

Google Auth Platform → Clients → Create client：

```text
Application type: Web application
Name: MvSticky Mobile PWA
```

Windows版のDesktop Client IDは使いません。Client SecretをPWAへ設定しません。

Authorized JavaScript origins：

```text
http://localhost:5173
https://PROJECT_ID.web.app
https://PROJECT_ID.firebaseapp.com
```

独自ドメインを使う場合は、その完全なHTTPSオリジンも追加します。パスや末尾スラッシュは入れません。

## 6. `.env.local`

```powershell
Set-Location D:\tools\MvSticky\mobile-pwa
Copy-Item .env.example .env.local
notepad .env.local
```

```dotenv
VITE_GOOGLE_WEB_CLIENT_ID=YOUR_WEB_CLIENT_ID.apps.googleusercontent.com
```

Web Client IDは公開JavaScriptへ最終的に含まれる識別子ですが、公開ソースへ実値をコミットしない運用にします。Client Secret、APIキー、メールアドレス、パスワードは書きません。

## 7. ローカル確認

```powershell
npm install
npm run dev
```

ブラウザで`http://localhost:5173`を開きます。

```powershell
npm run lint
npm run test
npm run build
npm run preview
```

`dist`だけがHosting対象です。production buildではソースマップを生成しません。

## 8. Firebaseプロジェクトを関連付ける

```powershell
firebase login
firebase use --add
```

一覧から対象プロジェクトを選び、aliasは`default`などにします。生成された`.firebaserc`にはプロジェクトIDが入るため、公開テンプレートには`.firebaserc.example`を使用しています。

## 9. デプロイ

```powershell
npm run build
firebase deploy --only hosting
```

出力された次のURLを確認します。

```text
https://PROJECT_ID.web.app/
https://PROJECT_ID.firebaseapp.com/
```

このオリジンがWeb OAuth Clientへ登録済みであることを確認します。

## 10. iPhone実機テスト

1. SafariでHosting URLを開く。
2. Googleへログインし、Windows版と同じアカウントを選ぶ。
3. 付箋一覧と詳細、画像、音声、動画を確認。
4. 共有→「ホーム画面に追加」。
5. ホーム画面アイコンからstandalone表示を確認。
6. ノッチ、ホームインジケータ、320px相当幅、横スクロールがないことを確認。
7. ログインPopupを開けない場合はSafariのポップアップ制限を確認し、画面内ボタンから再試行。

## 11. Android実機テスト

1. ChromeでHosting URLを開く。
2. Googleへログイン。
3. メニューの「アプリをインストール」または「ホーム画面に追加」。
4. PWAを起動し、一覧、詳細、メディア再生、更新通知を確認。

## 12. 本番公開

OAuth同意画面を本番公開する場合、Googleの審査やプライバシーポリシーが必要になることがあります。`drive.appdata`だけを要求し、実際の利用目的を正確に説明してください。Windows版Desktop ClientとPWA用Web Clientは別ですが、同じGoogle CloudプロジェクトとDrive APIを使用します。

## 13. 更新版の再デプロイ

```powershell
npm install
npm run lint
npm run test
npm run build
firebase deploy --only hosting
```

PWAは新Service Workerを検出すると「新しいバージョンがあります。更新」と表示します。Driveの付箋やOAuthトークンはService Workerへキャッシュしません。

## 14. ロールバック

Firebase Console → Hosting → Release historyから過去リリースを選び、「Rollback」を実行します。CLIのHostingリリース履歴機能が利用できる環境では、対象バージョンを確認してから戻してください。誤ったプロジェクトへデプロイしないよう、先に`firebase use`で現在のaliasを確認します。

## 15. 無料枠と利用量

Firebase Console → Usage and billingでHostingの保存容量・転送量を確認します。Google Drive APIはGoogle Cloud Console → APIs & Services → Google Drive API → Quotasで確認します。429が出る場合は時間を置き、利用量とクォータを確認してください。

## 16. CSPとキャッシュ

`firebase.json`は次を設定します。

- SPA rewrite
- `index.html`と`sw.js`はno-cache
- hash付き`assets`は1年immutable
- CSP、nosniff、Referrer-Policy、Permissions-Policy
- Drive APIレスポンスをFirebase／Service Workerへ永続保存しない


## v0.4.90 複数アカウント切替の設定確認

1. Google Drive APIを有効にします。
2. PWA専用の「ウェブ アプリケーション」OAuth Clientを作成します。Client SecretはPWAへ入れません。
3. `http://localhost:5173`等の開発URLとFirebase Hostingの実URLをAuthorized JavaScript originsへ登録します。
4. OAuth同意画面がテスト中の場合、利用するGoogleアカウントをテストユーザーへ登録します。
5. `mobile-pwa/.env.local`へ`VITE_GOOGLE_WEB_CLIENT_ID=...apps.googleusercontent.com`を設定します。
6. Windows版とPWA版は同じGoogle CloudプロジェクトのOAuth Clientを使用してください。異なるプロジェクトでは同一アカウントでもappDataFolderが一致しません。
7. 2つ以上のGoogleアカウントで、右上のアカウント画像から切替テストを行います。切替キャンセル時に元の付箋が維持されることも確認します。

appDataFolderは通常のGoogle Drive画面には表示されません。右上アカウント画像の直下にある更新アイコンでDriveを再取得できます。「この端末で接続を終了」はローカルのトークンだけを破棄し、「Google連携を完全に解除」はGoogle側の許可もrevokeします。
