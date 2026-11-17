# 最大構成メモリの未確認事項

M7.14の実1時間記録を再集計した。正本は `Evidence/M7.14-Performance-M7Menu-20261116235728/screens/memory.csv` と `Evidence/M7.14-memory-investigation.json`。供給成長率1.12の旧測定であり、最終1.10の証拠にはしない。

最後30分のprivate commitは約32.7KB/分、Unity allocatedは約4.87KB/分の正傾向で、どちらも95%区間が正である。Unity objectsは2274で一定、音源13・atlas1・球160枠・有界ID/履歴を維持している。それだけでnativeメモリ増加を否定することはできず、原因は未特定。傾きの基準を緩めたり、強制GCや測定点の除外で合格にしない。

描画と音源のソースでは固定プールを確認したが、これを全native割当の証明としない。次の合意済み実機枠では、同じ標準演出・音・通常値のまま、Audio/Profiler/Total/GC/OSのカテゴリ値を追加採取して増加箇所を絞る。計測自体の負荷を含め、使用したcounter・有効性・単位を記録する。原因を特定した修正後には、新しい実1時間を採る。既存の失敗を再判定しない。

Unityの[Profiler counter一覧](https://docs.unity.com/en-us/engine/6000.6/manual/analysis/profiler/counters-reference)では、非Development PlayerでAudio/Profiler/Total/GC/Appのメモリcounterを利用できる一方、Mesh/Texture/Object Count等には利用制限がある。取得不能を0や安定として扱わない。`GetRuntimeMemorySizeLong`による追加検査は負荷があり、Releaseのgraphicsメモリを表すとは限らない。

[GetAvailable API](https://docs.unity.com/en-us/engine/6000.6/script-reference/unity/profiling/lowlevel/unsafe/profilerrecorderhandle/getavailable)で現在のheadless Editorの名前・カテゴリ・単位を列挙し、`Evidence/editor-memory-counter-capability.json`へ保存した。12個の対象名を確認できたが、Editorの列挙はRelease Playerの取得可否・値・性能の証拠ではない。現在、追加counterを使ったPlayer測定は未実施。画面・音・電源状態を変える作業は時間合意まで再開しない。

M7.19で検証専用のQaMemoryCountersを追加した。Run-Performance.ps1のCategoryCountersを指定した場合だけ12種・各容量1で採取し、通常の主計測はこの追加処理をOFFにできる。同じbinaryでON/OFFを記録し、観測者自身の影響を比較する。memory.csvの判定対象・閾値は変えず、カテゴリ値から安定合格を推定しない。新しい採取fileと主CSVの件数/時刻/実モードはverify_memory_counters.pyとverify_performance_run.pyが照合する。欠測は空欄、0の埋め合わせ・無効値・無限時刻・範囲違い・容量違いを拒否する境界を確認した。

headless Editorで0.6秒・3採取のAPI動作を確認し、Disposeした。12counterの値を取得できたが、Editor能力確認だけである。実Playerは未起動で、Release Playerの対応・実1時間・性能は依然未確認。M7.19-final-tests.jsonは28/28、Console現行0/0。
