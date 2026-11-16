# 最大構成の実測計画

登録PCはEvidence/reference-pc.json。通常マスターのL8、味方200/守備30、全Lv30、1920×1080、標準演出（揺れ・数値ON）、UI100%で測る。構成だけを検証プロフィールへ準備し、時刻・移動・供給・報酬・守備・論理更新を短縮しない。構成準備そのものを実時間や進行の証拠にはしない。

起動・初期精算を閉じ、通常UIで再開した後に60秒ウォームアップする。その後の最初の実600秒をフレーム時間の採取区間とする。フレーム間の単調時計差分を記録し、生CSVからnearest-rankのp95を計算する。600秒全体が1920×1080/200人/守備30/標準演出であることを確認し、p95≦20msを合格条件とする。Windowsの実前面判定とUnityのfocus値を併記し、実前面の採取が99%以上であることも必須にする。背景30fpsの区間を除外して都合よくp95を計算しない。採取数上限超過は測定不成立とする。

同じ構成を実1時間以上かつオンライン論理進行1時間以上継続し、1分ごとにprocess private/working set、Unity allocated/reserved、managed used/heap、GC used、Unityオブジェクト数、音源・atlas数、固定配列容量と実使用、保持attackId数、接触履歴bit数、球数・在庫、進行・画面条件を採取する。初回優勝が途中に発生した場合は通常UIの「続ける」で再開し、停止時間と操作を記録する。人数・リーグ・強化を変更しない。

メモリは起動時の増分と継続増加を分ける。5分区間の中央値と最後30分の6区間の傾きを図示する。保持ID・履歴・球・演出・音源・atlasなどの有界構造は上限を厳守する。private、Unity allocated/reserved、Mono used/heap、GC used、オブジェクト数について、最後30分の区間中央値の回帰傾きと95%信頼区間を記録し、推定傾きが正なら信頼区間が0を跨いでも未確認とし、合格にしない（6区間のt係数2.776を使用）。さらに6中央値の最大−最小を、private/Unity reserved/Mono heapはmax(8MiB,中央値の2%)、Unity allocated/Mono used/GC usedはmax(2MiB,中央値の10%)、オブジェクト数は4以内の安定帯に収める。小さくても正の推定傾向は未確認へ分ける。信頼区間は補助情報として報告し、有意差を検出できないだけで増加を否定したとは表現しない。OSのworking setだけの変動をリークと断定しない。最終数値と図、判定根拠を残し、判断不能は未確認とする。強制GCで通常の増加を隠さない。

フレーム採取区間は実時間とオンライン進行の両方が600秒以上になるまで採る。最初の採取区間の停止は不成立。予期しない入力・停止は測定を終了して不合格とし、最後に部分データも保存する。採取後の通常優勝結果だけは自動Continueを許し、停止を観測したフレーム数を記録する。メモリprobe・スクリーンショット・結果出力の負荷は後続フレームに含み、遅いフレームとして除外しない。フレームbuffer約9MBは起動時に固定確保する。

測定Player以外の3購入方針Playerが同時に動作する場合はそのPIDと条件を記録する。性能結果の解釈に必要な負荷条件として残し、他のユーザーアプリを停止しない。測定構成の不一致、保存エラー、不在精算、オンライン進行不足、採取欠落は不合格または測定不成立として保全する。短縮時計・加速実行・別環境の模擬は使わない。

前面への最初のクリックは準備段階の入力として扱い、60秒連続で前面・無入力になってから採取を開始する。5分以内に確保できなければ準備失敗として終了し、背景の速いフレームを前面性能の合格にはしない。

M7.9の初回試行ではMonoのProcess.PrivateMemorySize64/WorkingSet64が0だったため、そのカウンターは測定不能とした。M7.10以降はWindowsの[GetProcessMemoryInfo](https://learn.microsoft.com/en-us/windows/win32/api/psapi/nf-psapi-getprocessmemoryinfo)と[PROCESS_MEMORY_COUNTERS_EX](https://learn.microsoft.com/en-us/windows/win32/api/psapi/ns-psapi-process_memory_counters_ex)を使用する。PrivateUsageはそのプロセスのprivate commit、WorkingSetSizeはworking setとして別々に記録し、0/取得不能は不合格にする。Unity allocated/reserved/Mono/GCの各値も0を許さない。

M7.12のMemoryOnly実行は、OS最小化中も通常の描画・論理進行を継続して1時間のメモリ・有界構造だけを検証する。実描画フレーム数が平均25fps以上であることを追加条件とする。前面p95の合格には使わず、memoryPassとframePassを分け、QA26全体は前面測定が揃うまで未確認とする。

