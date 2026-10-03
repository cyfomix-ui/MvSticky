# PC版 常駐負荷の追加改善（v0.7.57 / 2026-09-06）

対象: v0.7.56。UI、保存JSON、Cloud/PWA連携形式を変更せず、常駐時に不要なUI Dispatcher処理を減らした。

## 修正内容

- 各付箋のリマインダータイマー（15秒）は、リマインダー有効時だけ起動する。OneTime/Timer発火後に無効化された場合はその場で停止する。
- 各付箋のブラウザ更新タイマー（30秒）は、自動更新対象URLが存在する場合だけ起動する。設定変更時に必要性を再判定する。
- 上記付箋タイマーを `DispatcherPriority.Background` に変更し、入力・通常描画を優先する。
- AppControllerの自動保存、定期保存、Sticky Saver監視/フェード用DispatcherTimerもBackground優先度へ変更する。
- Sticky Saverの1秒監視は機能が無効なら起動しない。有効化時に開始し、無効化時に停止する。

## 狙い

大量の付箋を常駐させた場合、機能を使っていない付箋まで15秒/30秒周期でUI DispatcherへTickを投入していた。CPU平均使用率が低くても、ウィンドウ生成やDWM描画、WebView2、音楽再生などと重なると短い引っ掛かりの一因になり得るため、不要なTickを止めて通常UI処理の優先度を上げる。

## 互換性

- 付箋データ形式は変更なし。
- Reminder / Browser Refresh の設定UI・動作仕様は変更なし。
- PWA/Google Drive連携形式は変更なし。
- 見た目の変更なし。
