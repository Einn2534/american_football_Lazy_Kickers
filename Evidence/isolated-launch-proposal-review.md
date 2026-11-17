# 未採用の起動案: 読み取り専用独立レビュー

2026-11-17、/root/m1_readonly_review。実行・編集・API呼出しなし。

- P1: 別Win32 desktopは音を隔離しない。旧buildに新silent boot flagを付けても無効となり、設定ミュート前の音が漏れる。
- P2: 起動後のログ/証拠書込み例外でhidden Playerが残りうる。所有handle/jobと確実なfinallyが必要。
- 画面/入力へ漏れる具体経路は読解範囲で未発見。ただし起動の安全性の実証ではない。

採否: PC使用中の制約と最小実装を優先し、未実行の案全体を取り下げた。IsolatedPlayer helperおよびQA silent boot変更を削除し、ゲーム/masterはM7.17へ戻す。既存の通常起動に時間合意の事前guardを追加。これにより指摘の対象経路は残さない。後日、合意した時間に既存の実Player検証を行う。

再確認: ゲーム3ファイル差分なし、IsolatedPlayer削除、13 guardを独立reviewerが確認。隠しdesktop P1/P2経路は除去。通常Run-PurchasePolicyの例外時cleanupは既存のままで、時間合意後の再起動前に修正する未完了事項としてexecution-notesへ記録。現時点でPlayer起動なし。
