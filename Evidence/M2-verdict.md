# M2 成長と保存: 合格

検証版: 内容1.0.0 / M2.1 / Unity6000.6.9f1。ソース `ff6ac65f87c949e97a28a98e32af30024a9893db`。配布物 `Builds/M2.1-1.0.0`、全ファイル指紋 `M2.1-provenance.json`。最終製品の判定ではない。

| 条件 | 操作・期待 | 実測 | 判定 |
|---|---|---|---|
| QA10 | 10品目を1/10/MAXで購入、同じ個別価格合計。連打でも残高非負 | Unity自動テストで全10品目一致、100コイン連打でRB2人分65だけ消費・残35、既存攻撃保持 | 合格 |
| QA11 | 全人数/Lv上限で再購入しても費用0、上限理由 | 全10品目でLimit、財布不変。通常値Player購入も成功 | 合格 |
| 保存再開 | 新規→30コインでRB増員→30コインで供給Lv1→保存終了→別Playerで続き | 新規75秒で11TD/総入金110/消費60/残50、再開初期値一致・在庫0、追加20秒後13TD/総入金130/残70。saveId/seasonId一致、revision5→8、正常終了各0 | 合格 |
| 成長の効果 | 同じ通常値でRB2人・供給Lv1が稼ぐ | 最初75秒11TD、再開20秒2TD。購入レシート30+30、画面で2人・供給Lv1確認 | 合格 |

実Player: `M2.1-M2-20261116155909/run.json`、各player.logとsave.json/bak、`verification.json`。実時間・通常経済で、QA専用の通常Button.onClickイベントを使用。物理マウス操作の証明ではない。ユーザー本番プロフィールと別のVerification配下を使用し、削除していない。撮影したgrowth/before-exit画像を直接確認。

保存コピー2件を製品と同じSaveCodec.Decodeでチェックサム・範囲検証。`M2.1-save-decode.json`と`M2.1-save-decode-console.json`（M2_ACTUAL_SAVE_VALIDの2件）。経済整合性は `Tools/verify_m2_run.py` で再現可能。

Unityコンパイル成功、EditMode46 + PlayMode2 =48/48、Consoleエラー/警告0 (`M2-ui-compile.json`, `M2-alltests.json`, `M2-console-status.json`)。実ファイルの失敗注入・未来形式保全・読取差替えの反例も含む。レビューは `M2-independent-review.md`。

M3以降の守備・パス・進行・不在精算・最終UI/素材/音、全体性能と通し確認は未確認。QA最終列を合格へ変更しない。
