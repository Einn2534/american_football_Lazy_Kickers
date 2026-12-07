# アートと音の制作元

本プロジェクト用にコードで自作。画像の原稿はTools/author_art.py、楽曲・効果音の音符と合成定義はTools/compose_audio.py。外部画像・音源サンプル・オンライン配信に依存しない。日本語フォントとUnity/TMP等のライセンスはDocs/Licensesを参照。

画像は64pxのピクセル表現。味方は青、守備は赤。各役割に走行4・待機・専用動作2・転倒の8枚。共通フィールドの観客・旗・配色を8リーグで変更する。球4枚、UIアイコン14、主要VFX5。Unity側はArtImporter.Importを明示実行し、Sprite Editor Data Providerの編集能力を確認して分割する。既存のspriteIDは再生成しない。

RB・WRの運搬球とQBの投球準備中の球は、保持用シートの各ポーズに腕と一緒に描く。走者はフェイスガードより下の胸と前腕の間に球を抱え、QBは投球直前に手元を上げる。手を離れたパスは独立した球4コマで回転する。

M8.1の改修では、同じシート寸法とSprite IDを維持してキャラクターを独自32px座標から64pxへ拡大し、大きなヘルメットと役割別の肩/記号/背番号を描き直した。芝の粒・縞・観客・エンドゾーン8枚とTDコインも同じ原稿から自作。UIの銀色枠はUiFactory内の12pxの9-sliceをコードで制作する。公式Steam/itch/動画はEvidence/UIRefresh/reference内の比較資料のみで、Assets/Resourcesへ一切取り込まない。音の原稿/ファイル/再生仕様は変更しない。

音は22050Hz/monoのオリジナルPCMを生成。通常BGM2曲、優勝ジングル、効果音12。BGMはUnityのVorbis/Streaming、それ以外はPCM/DecompressOnLoad。GameAudioは同種0.1秒の集約、固定12音源、TDの3音程交替を持つ。全12音源とBGMが同位相でも全体上限内となる音量係数を使う。

Tools/verify_art_audio.pyはフレーム数・別画像・PCMの非無音/非クリップを検査する。構造検査だけで完成扱いしない。ゲーム内の見た目、アニメーション、試聴、音量0・演出軽減はM7の実Playerで検証する。

配布候補r2ではUnity UIの提供LICENSE、Unity Pipelineの提供LICENSE/Third Party Noticesを同梱する。非QA候補内のPipeline関連DLLはUnity.Pipeline.Attributes.dllのみで、Runtime Pipeline本体/Editor DLLは同梱されていない。属性定義の配布物も通知対象として扱い、DLLを手で削除して依存関係を変えない。
