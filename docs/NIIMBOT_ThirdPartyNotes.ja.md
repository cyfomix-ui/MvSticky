# NIIMBOT連携 - 第三者ライブラリメモ

MvSticky Mobile PWA v0.6.82 のNIIMBOT直接印刷は次を利用する。

- `@mmote/niimbluelib` 0.0.1-alpha.42（exact pin）
  - License: MIT
  - Upstream: MultiMote/niimbluelib
  - Alpha APIのためexact version固定。
  - Upstream READMEには、NIIMBOT公式/ハードウェアベンダーとは無関係である旨、および教育・情報目的/商用利用に関する独自の注意書きがある。公開・商用配布時はupstreamの最新注意書きとベンダー条件を再確認すること。
- `qrcode-generator` 2.0.4（exact pin）
  - License: MIT

印刷画像は端末内Canvasで生成し、MvStickyから外部画像変換サーバーへ送信しない。
