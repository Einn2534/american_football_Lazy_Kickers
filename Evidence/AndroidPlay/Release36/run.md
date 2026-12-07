# 最終候補のAndroid 16引き継ぎ・不在報酬

2026年12月2日（日本時間）、専用のAndroid 16エミュレーターでversionCode 5から6への更新を検証した。本候補のAABは `13feb7cb9c88684d2acf197d397c8c569045eb65f076afe7e5cf2ea84d13d521`、端末用APKSは `deaf80457a8761937d37f920b38ce7920ceb57a5e492f9d995f052b2e6341331`。bundletoolで端末用の基本APK・arm64 splitをインストールした。両版のローカル検証署名が一致する構成。端末はx86_64上のarm64変換、ページサイズ4096バイト。[インストール証跡](install-provenance.json)・[端末構成](device-runtime.txt)

| 操作 | 実画面・保存 |
| --- | --- |
| v5で開始 | バックアップした実際のv5保存をクリーンインストールしたv5へ戻し、旧タイトルの「つづきから」が使えることを確認。ID `7fe66ef83d3c4fd6b6e6d2b2f689b9d9`、20コイン・RB2人・5TD・revision 3。[旧タイトル](v5-original-title.png)・[旧保存](v5-before-upgrade.json) |
| 同じアプリを更新・続行 | 旧保存、APKS上書き直後、新タイトル表示時の各保存SHA-256は `f7fa47e2752bbdf5d3adafa73397c3b8e81818eb46b9a5ef77269e97b0a82824` でバイト一致。「つづきから」の後も同じID・残高・人数・TD・リーグを維持。旧保存の不在基準0のため最初の精算は0。[新タイトル](v6-migrated-title.png)・[引き継いだ試合](v6-restored-match.png)・[保存](v6-restored-match.json) |
| Home・終了・再開 | 引き継いだ試合を通常進行し、7TD・L1累計70・財布40に到達。Homeに移り保存完了後に強制停止。再起動したタイトルまで保存バイトが一致した。[移行直前の試合](01-active-match.png)・[出発保存](01-departure.json)・[再起動時保存](02-title-before-claim.json) |
| 不在報酬 | 続行時の実時間32.498954秒。基準は1/3コイン/秒、効率50%なので切り捨てで5コイン。結果表示の時点で40→45、履歴の請求連番1→2。閉じた後も財布45・連番2。TD、人数、リーグ累計は不変。[受け取り画面](03-modal.png)・[確定済み保存](03-modal.json)・[閉じた後](04-closed.json) |
| 保存してタイトル・再起動 | 試合メニューの「保存してタイトルへ」で一時停止状態を保存。プロセスを停止して再起動するとタイトルまで保存バイトが一致。続行で停止中の精算は0、45コインのまま前の一時停止メニューへ戻った。[終了時](05-saved-title.json)・[再起動時](06-cold-title.json)・[0コインの画面](07-paused-modal.png)・[戻った状態](08-restored-pause.json) |

実機の時計は進めず、正味の時間をUnityログの精算起点・終点から独立に計算した。上表の原寸画像はすべて1080×1920。保存ごとのSHA、同一ID、報酬・重複検査の値を記録した。[検算結果](flows-verified.json)・[Unityログ](unity-log.txt)

## 新しいチームの初得点と増員

引き継ぎ検証の記録を保全してから、同じ端末・同じ最終候補でアプリのストレージを消去した。タイトルで新規開始すると、財布0・0TD・走者1人で始まった。開始操作から11.199秒（試合開始から9.901秒）でボールが初めてゴールに届き、財布が10に増えた。直後に試合を一時停止し、Unityの保存成功ログを待ってから端末の保存を取得した。revision 2で財布10・1TD・有料増員0（最初の走者1人）だった。[開始画面](fresh/02-zero.png)・[開始時の保存](fresh/02-zero.json)・[初TDの画面](fresh/03-score.png)・[初TDの保存](fresh/03-score.json)

続行して3TDで30コインを貯め、「運ぶ選手を増員」を1回押した。30コインを支払い、財布0・走者2人になった。保存成功後のrevision 5でも3TD・有料増員1を確認した。各保存のチームIDは一致する。[購入直前](fresh/04-before-recruit.png)・[購入結果](fresh/05-recruited.png)・[増員後の保存](fresh/05-recruited.json)・[検算結果](fresh/fresh-verification.json)・[Unityログ](fresh/unity-log.txt)
