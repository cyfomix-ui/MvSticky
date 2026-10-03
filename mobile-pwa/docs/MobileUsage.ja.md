# MvSticky Mobile 利用手順

## Windowsで転送

1. 公式ReleaseのMvStickyを起動。
2. 設定→CloudでGoogleへログイン。
3. スマートフォンで使うものと同じGoogleアカウントを選択。
4. 転送する付箋を右クリック。
5. 「Cloudへ転送」を選択。
6. 転送完了表示を確認。appDataFolderは通常のGoogle Drive画面には表示されません。

## iPhone

1. Safariで`https://PROJECT_ID.web.app/`を開く。
2. 「Googleへログイン」。
3. Windows版と同じGoogleアカウントを選択。
4. MvStickyアプリ専用領域へのアクセスを許可。
5. 付箋一覧を確認。
6. Safariの共有ボタンを押す。
7. 「ホーム画面に追加」。
8. 名前を確認して追加。
9. ホーム画面のMvStickyアイコンから起動。

アクセストークンはメモリ内だけなので、PWAを完全終了した後は再ログインが必要になる場合があります。

## Android

1. Chromeで`https://PROJECT_ID.web.app/`を開く。
2. Googleへログイン。
3. Windows版と同じアカウントを選択。
4. Chromeメニューの「アプリをインストール」または「ホーム画面に追加」。
5. インストールしたMvStickyを起動。

## トラブルシューティング

### 付箋が表示されない
Windows版で対象付箋を右クリックし、「Cloudへ転送」を再実行します。PWAの「更新」も押します。

### 別アカウント
PWAからログアウトし、Windows版で転送したGoogleアカウントを選び直します。

### Drive権限不足／403
一度ログアウトして再ログインします。管理者は同一Google CloudプロジェクトでDrive APIが有効か、Web OAuth Clientへ`drive.appdata`が許可されているか確認します。

### manifest.json／MvStickyフォルダがない
Windows版のCloud転送を最低1回完了させます。appDataFolderはGoogle Drive通常画面では確認できません。

### 古いPWA
画面下の更新通知で「更新」を押します。出ない場合はSafari／Chromeを完全終了して再度開きます。必要ならホーム画面PWAを削除して再追加します。

### iPhoneでログイン画面が開かない
Safariのポップアップ制限、コンテンツブロッカー、プライベートブラウズを確認し、必ず画面内の「Googleへログイン」をタップして再試行します。

### オフライン
Driveデータは永続キャッシュしません。インターネットへ接続して「更新」を押します。

### 再転送したが更新されない
Windows版の転送完了後、PWA一覧の「更新」を押します。別アカウントや転送失敗表示も確認します。

### Google OAuthがテスト中／access_denied
Google CloudのTest usersへ対象アカウントを追加します。ユーザーが同意画面でキャンセルした場合もaccess_deniedになります。

### 429
API利用上限です。時間を置いてから再試行します。

### 5xx
Google側の一時障害の可能性があります。時間を置いて再試行します。

## 固定URLと将来のQRコード

将来Windows版は次のURLだけをQRコード表示できます。

```text
https://PROJECT_ID.web.app/
https://PROJECT_ID.web.app/?source=mvsticky
```

URLへ認証トークン、Googleアカウント、付箋ID、付箋本文を含めないでください。
