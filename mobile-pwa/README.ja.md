# MvSticky Mobile PWA

Windows版MvStickyがGoogle Driveの`appDataFolder`へ転送した付箋を、iPhone／Android／PCブラウザから読み取り専用で閲覧するVue 3 PWAです。

## 特徴

- Google Identity Servicesでユーザー操作時だけログイン
- Drive全体ではなく`drive.appdata`スコープだけを要求
- アクセストークンはメモリ内のみ。localStorage、IndexedDB、Service Workerへ保存しない
- C# v0.3.38のPascalCase JSONと互換
- 添付画像・音声・動画・PDFを詳細画面で遅延取得
- Firebase Hosting向けCSP、短期／長期キャッシュ設定
- iOS safe area、ホーム画面追加、PWA更新通知、ダークモード対応

## 開発開始

```powershell
Copy-Item .env.example .env.local
# .env.local の VITE_GOOGLE_WEB_CLIENT_ID をPWA専用Web Client IDへ変更
npm install
npm run dev
npm run lint
npm run test
npm run build
```

Desktop Client IDやClient Secretは使用しません。実Web Client IDをGitへコミットしないでください。

詳しい設置は[FirebaseHostingSetup.ja.md](docs/FirebaseHostingSetup.ja.md)、利用方法は[MobileUsage.ja.md](docs/MobileUsage.ja.md)を参照してください。

将来、Windows版MvStickyから固定URL `https://PROJECT_ID.web.app/` または `https://PROJECT_ID.web.app/?source=mvsticky` をQRコード表示できます。URLへ認証トークン、Googleアカウント、付箋データを含めてはいけません。
