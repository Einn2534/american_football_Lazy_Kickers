# M4 パス: 合格

内容1.0.0 / M4.1 / Unity6000.6.9f1、ソース `048e5b2bf6aed4a656b1ff401865522d1a5aee64`。`Builds/M4.1-1.0.0`、全配布/ソース指紋 `M4.1-provenance.json`。最終製品の判定ではない。

| 条件 | 操作・期待 | 実測・結果 | 判定 |
|---|---|---|---|
| QA05 | QBだけ/全WR使用中でも球を占有せずRB供給継続 | QB20/WR0のL1で600シミュ秒57RB-TD、pass0。全WR予約中の長い飛行fixtureでも30秒でRB2TD以上、追加QBの球なし | 合格 |
| QA06 | 同レーンQB2人とWR1人 | 予約1・有効攻撃1・在庫消費1、共有FIFOの古い待ち候補が先 | 合格 |
| QA07 | 飛行中リーグ移動と古い球の通知 | 実保存のL3→L1移動で球/予約消去・報酬0。実Playerでも飛行中要求→移動直後activeAttacks0 | 合格 |
| QA08追加 | block/CD中のguardを飛び越し次の有効guard | 無効候補は抽選せず、次の有効候補で1回だけ抽選。先の有効guardが優先。M3のタックル抑止と合わせて検証 | 合格 |
| パスの体験 | RBとWRがともに得点 | 実Player72.185秒、追加RB16TD/WR15TD、catch21/pass23、飛行中L1移動後も再得点しexit0 | 合格 |

実Playerは `M4.1-M4-20261116163259` のfixture-save、player.log、run、save/bak、verification.jsonとPNG。初期履歴340TD/入金6400、人数[3,3,3,3]と供給Lv10を設定した**境界fixture**。通常値・実時間のPlayerで通常Button.onClickを使用し、物理クリックや新規からの実時間進行の証明とは区別する。ユーザー本番保存は変更せずVerification配下に別名作成。飛行、両役割得点、移動後の画像を直接確認した。

最終371TD、L3 25TD/750入金、総入金7210/購入済4150/残3060、revision7。財布差額810と新規入金810が一致。初期/最終保存を製品SaveCodecで範囲/チェックサム検証 (`M4.1-save-decode-console.json`)。検算は `Tools/verify_m4_run.py`。

コンパイル成功、EditMode73 + PlayMode2 =75/75、Consoleエラー/警告0 (`M4-compile.json`, `M4-alltests.json`, `M4-console-status.json`)。seed12345の600シミュ秒ではRB75TD/WR86TD/catch183/pass208 (`M4-simulation-observations.json`)。独立レビューは `M4-independent-review.md`。失敗したテストfixtureの履歴も保全。最終QAと全進行・時間・性能は未判定。
