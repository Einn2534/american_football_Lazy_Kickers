# 走力強化の数量と価格

Android 16（API 36）の専用エミュレーターで、縦1080 × 1920・UI倍率100%の実画面を比較した。前回価格を撮影したセーブ `../LeanUI/after/price-check-profile.json` を旧APKに復元し、新APKで上書きした。端末が報告したインストール結果は Success。更新前・更新後・タイトルを開いた時点の14,965バイトが一致した。同じセーブID、財布13,653コイン、走者5人、走力Lv0、63TDで続行した。完全なハッシュは `install-update.json`、生保存は `update-before.json`、`update-after.json`、`continued.json`。

## ボタンの下余白

| 原寸の表示 | 行数 | 価格の最下点 | 下枠線の内縁 | 内側の空白 |
| --- | --- | --- | --- | --- |
| 旧 ×10 | 3行 | y=1282 | y=1278 | 0 px。コンマが枠より4 px下まで出た |
| 新 ×10 | 2行 | y=1256 | y=1278 | 21 px |
| 新 MAX（×12） | 2行 | y=1256 | y=1278 | 21 px |

実スクリーンショットの左上を原点とした物理ピクセル。価格のコンマを含む緑字の最下行と、下側の横枠線の最上行の間にある空白行を数えた。新×10の空白はy=1257〜1277。座標差は22 px。色の基準と行ごとの上下端を `measurements.json` に記録した。`comparison.png` は旧 `../LeanUI/after/18-exact-quantity-prices.png` と新 `ten.png` の同じ座標を切り抜き、最近傍補間で2倍にした。

## 購入と再開

`ten.png` では「走力強化 ×10」「6,333コイン」の順に読めた。購入直後は「✓ Lv0 → Lv10」と次の購入可能数×2・5,962コインを表示した（`receipt.png`）。実際の引き落としは13,653 − 6,333 = 7,320コイン。購入ログ `unity.log` と保存 `purchased.json` で、同じセーブID・走者5人・走力Lv10を確認した。

## ローカル署名のAAB

検証用Android Debug署名のAABから端末仕様 `device-spec.json` に合うAPKをbundletool 1.17.2で生成した。baseとarm64-v8aの署名証明書をapksignerで確認し、分割インストール後は両方のSHA-256を端末上で照合した。購入後のセーブはバイト単位で一致した。タイトルから続行してチームを開くと、走者5人・Lv10、走力強化×1は2,505コインを表示した。続行後の保存で財布7,320コインを確認した（`bundle-install.json`、`bundle-title.png`、`bundle-team.png`、`bundle-continued.json`）。本人のアップロード鍵とGoogle Play経由の配信は今回のローカル検証の対象外。
