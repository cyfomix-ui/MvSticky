# Google Drive連携を含む公式Releaseビルド

MvStickyの本番用Google OAuth Desktop Client IDは公開ソースへ記載せず、GitHub Actions Secretからビルド時に注入します。Client IDはPublic Clientの識別子であり、完成したバイナリから読み取られる可能性はありますが、公開リポジトリへの誤コミットとフォークによる公式連携の無断利用を防ぐ構成です。

## GitHub Secretの登録

1. GitHubのMvStickyリポジトリを開く
2. **Settings** → **Secrets and variables** → **Actions**
3. **New repository secret**を押す
4. Nameに`MVSTICKY_GOOGLE_DESKTOP_CLIENT_ID`を指定
5. SecretにGoogle Cloudで作成した**Desktop app用OAuth Client ID**を指定
6. 保存後、`Publish MvSticky Official Release`ワークフローを実行する

登録する値はGoogleアカウントID、Client Secret、APIキー、メールアドレス、パスワードではありません。PWA用Web Client IDとも別物です。値をActionsログへ表示しないでください。

## ローカルで公式Releaseを確認

```powershell
$env:MVSTICKY_GOOGLE_DESKTOP_CLIENT_ID = '開発用Desktop Client ID'
.\build.ps1 -Publish -OfficialRelease
Remove-Item Env:MVSTICKY_GOOGLE_DESKTOP_CLIENT_ID
```

通常の`.\build.ps1 -Publish`はClient IDなしで成功し、Cloudなしビルドになります。公式Releaseモードでは有効なClient IDがないとMSBuildエラーで停止します。Client Secretは使用しません。


## Desktop Client Secretの登録
GitHub ActionsのRepository Secretへ `MVSTICKY_GOOGLE_DESKTOP_CLIENT_SECRET` を追加してください。値はGoogle Auth Platformで作成したDesktop app用OAuthクライアントのClient Secretです。ログ、README、ソースへ値を出力しないでください。Desktopアプリ内へ組み込まれるため完全な秘匿はできませんが、公開ソースへの誤コミットと通常Forkビルドへの混入を防ぎます。
