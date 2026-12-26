# アートと音の制作元

画像は本プロジェクト用にコードで自作。原稿はTools/author_art.py。外部画像・オンライン配信に依存しない。音はFreesoundのCC0音源を加工したもので、出典は下の「音の出典」に記録する。日本語フォントとUnity/TMP等のライセンスはDocs/Licensesを参照。

画像は64pxのピクセル表現。味方は青、守備は赤。各役割に走行4・待機・専用動作2・転倒の8枚。共通フィールドの観客・旗・配色を8リーグで変更する。球4枚、UIアイコン14、主要VFX5。Unity側はArtImporter.Importを明示実行し、Sprite Editor Data Providerの編集能力を確認して分割する。既存のspriteIDは再生成しない。

RB・WRの運搬球とQBの投球準備中の球は、保持用シートの各ポーズに腕と一緒に描く。走者はフェイスガードより下の胸と前腕の間に球を抱え、QBは投球直前に手元を上げる。手を離れたパスは独立した球4コマで回転する。

M8.1の改修では、同じシート寸法とSprite IDを維持してキャラクターを独自32px座標から64pxへ拡大し、大きなヘルメットと役割別の肩/記号/背番号を描き直した。芝の粒・縞・観客・エンドゾーン8枚とTDコインも同じ原稿から自作。UIの銀色枠はUiFactory内の12pxの9-sliceをコードで制作する。公式Steam/itch/動画はEvidence/UIRefresh/reference内の比較資料のみで、Assets/Resourcesへ一切取り込まない。音の原稿/ファイル/再生仕様は変更しない。

音は44100Hz/monoのPCM。Tools/build_freesound_audio.pyで元音源から切り出し・音量合わせ・曲の組み立てを行う。通常BGM2曲、優勝ジングル、効果音12。BGMはUnityのVorbis/Streaming、優勝ジングルはADPCM、効果音はPCMでDecompressOnLoad。GameAudioは同種0.1秒の集約、固定12音源、TDの3音程交替を持つ。全12音源とBGMが同位相でも全体上限内となる音量係数を使う。

Tools/verify_art_audio.pyはフレーム数・別画像・PCMの非無音/非クリップを検査する。構造検査だけで完成扱いしない。ゲーム内の見た目、アニメーション、試聴、音量0・演出軽減はM7の実Playerで検証する。

配布候補r2ではUnity UIの提供LICENSE、Unity Pipelineの提供LICENSE/Third Party Noticesを同梱する。非QA候補内のPipeline関連DLLはUnity.Pipeline.Attributes.dllのみで、Runtime Pipeline本体/Editor DLLは同梱されていない。属性定義の配布物も通知対象として扱い、DLLを手で削除して依存関係を変えない。

## 音の出典

2026-12-27に自作の合成音（Tools/compose_audio.py）から差し替えた。compose_audio.pyは旧音源の記録で、実行すると現在の音を上書きする。

元音源はすべてFreesoundのCC0 1.0（商用可・表記不要）。Freesoundの運営元が公開するデータセットから1件ずつ取得し、ライセンスは各データセット付属のメタデータで1件ごとに確認した。効果音とジングルはFSD50K（取得元はHugging Faceの複製 Fhrozen/FSD50k）、BGMはFreesound Loop Dataset（Zenodo 3967852）。

| ファイル | 用途 | Freesound ID | 題名 | 作者 | 元ファイルSHA-256（先頭16桁） |
|---|---|---|---|---|---|
| Button | ボタン | [387216](https://freesound.org/s/387216/) | Pock 1 | SpiceProgram | 4217bcbc6b9dd0d3 |
| Denied | 不可 | [387537](https://freesound.org/s/387537/) | panorouge.wav | Soundwarf | e3f758d779f25c17 |
| Hire | 雇用 | [351304](https://freesound.org/s/351304/) | Cha Ching.wav | guest | 290ce7254cfc4407 |
| Upgrade | 強化 | [138491](https://freesound.org/s/138491/) | Powerup 3 | RandomationPictures | ed6ebe2de5bd6e9d |
| Supply | 供給 | [434143](https://freesound.org/s/434143/) | Cork pop.wav | mfearnley | db60b2e4a2608be4 |
| Throw | 投球 | [346373](https://freesound.org/s/346373/) | Throwing / Whip Effect | denao270 | eb25e8846654528b |
| Catch | 捕球 | [88499](https://freesound.org/s/88499/) | ball tap catch basketball.wav | shakaharu | dbbc5f4eb370cb7d |
| Fail | 失敗 | [330523](https://freesound.org/s/330523/) | Ball dropping on bench.wav | casemundy | 6e53b375468986d5 |
| Block | ブロック | [348243](https://freesound.org/s/348243/) | PUNCH-BOXING-02.wav | newagesoup | 102dc566fb3851c6 |
| Block | ブロック | [321810](https://freesound.org/s/321810/) | Blocking Arm With Hand | mmasonghi | e3e4d8d58d6b1f8c |
| TD | TD（歓声） | [182571](https://freesound.org/s/182571/) | Short Crowd Cheer.flac | qubodup | 91c1917581a4b78b |
| TD | TD（オルガン） | [380695](https://freesound.org/s/380695/) | Baseball cavalry sting short sustain.wav | vckhaze | 3ebe88c81270b0ce |
| Promote | 昇格 | [397353](https://freesound.org/s/397353/) | Tada Fanfare G | plasterbrain | 69fda031999cd38f |
| Champion | 優勝（歓声） | [139972](https://freesound.org/s/139972/) | Crowd.Yay.Applause.25ppl.Short.wav | jessepash | a139427e032a693c |
| ChampionJingle | 優勝ジングル | [380696](https://freesound.org/s/380696/) | Baseball calvary sting long sustain.wav | vckhaze | b513e0b215c0129b |
| Bgm1 | リーグ1〜4 ドラム | [270677](https://freesound.org/s/270677/) | Song2_DRUMS_Do_4:4_120bpms.wav | bcnlab | d6fb338717a10d5b |
| Bgm1 | リーグ1〜4 ベース | [270673](https://freesound.org/s/270673/) | Song2_BASS_Do_4:4_120bpms.wav | bcnlab | 56e659983b6c60e0 |
| Bgm1 | リーグ1〜4 オルガン | [270669](https://freesound.org/s/270669/) | Song2_HAMMOND_Do_4:4_120bpms.wav | bcnlab | 5f78acdae132ff95 |
| Bgm1 | リーグ1〜4 ピアノ | [270694](https://freesound.org/s/270694/) | Song2_PIANO_Do_4:4_120bpms.wav | bcnlab | 1ddbcd4efbcb75a0 |
| Bgm1 | リーグ1〜4 ドラム | [270675](https://freesound.org/s/270675/) | Song2_DRUMS_Fa_4:4_120bpms.wav | bcnlab | a35e5ed13e9d7dc8 |
| Bgm1 | リーグ1〜4 ベース | [270671](https://freesound.org/s/270671/) | Song2_BASS_Fa_4:4_120bpms.wav | bcnlab | 47f34a9ba620a81e |
| Bgm1 | リーグ1〜4 オルガン | [270692](https://freesound.org/s/270692/) | Song2_HAMMOND_Fa_4:4_120bpms.wav | bcnlab | ec11550dd3328be8 |
| Bgm1 | リーグ1〜4 ピアノ | [270696](https://freesound.org/s/270696/) | Song2_PIANO_Fa_4:4_120bpms.wav | bcnlab | 6f6e1c97811b31d9 |
| Bgm2 | リーグ5〜8 | [383975](https://freesound.org/s/383975/) | Electric Dreams Loop [Electro] (125 BPM_ G Sharp Minor) | SSS_Samples | daa0bac319c9ab9b |

Bgm1は同じ演奏者の120BPM・12小節の素材を、ハ長調→ヘ長調→ハ長調の3周（72秒）に組んだもの。Bgm2は61.44秒の元ループをそのまま使う。
