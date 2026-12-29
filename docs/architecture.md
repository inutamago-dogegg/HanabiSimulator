# 設計

## 考え方

1発の花火は、打ち上げの瞬間に**最後まで計算し終える**。`FireworkPlanner` が、星、光、煙、音、仕掛けの時刻を1つの `ShotPlan` にまとめる。画面は「今の時刻」だけから描けるので、止める、巻き戻す、早送り、好きな瞬間の撮影が同じ仕組みでできる。音は先の時刻が分かっているので、DSPの時計で正確に予約できる。

時刻は2種類ある。
- **実時間**: 打ち上げからの実際の秒。音と台本が使う。
- **絵の時間**: `TimeWarp` で実時間から変換した秒。止まる花火では進まず、巻き戻しでは減る。

## アセンブリ

| asmdef | 参照先 | 中身 |
|---|---|---|
| `Hanabi.Core` | なし(UnityEngineも参照しない) | 間隔と台本、花火の定義、計画、星の式、音の距離計算、設定と記録のデータ |
| `Hanabi.Rendering` | Core、URP | `IShowRenderer` の実装。シェーダー |
| `Hanabi.Audio` | Core | `IShowAudio` の実装。DSP時刻での予約、環境音 |
| `Hanabi.UI` | Core | UI Toolkit の画面 |
| `Hanabi.App` | 上の全部、VContainer、UniTask | 組み立て(LifetimeScope)、進行、保存、消音、撮影 |
| `Hanabi.Editor` | 上の全部 | シーンとデータの生成、ビルド、連続画像 |
| `Hanabi.Tests` | Core | 規則のテスト |

依存は表の下から上への一方向。静的な入口、`FindObjectOfType`、`Camera.main`、コルーチンは使わない。

## 使わないもの

- **R3**: 通知は「花火が終わった」「設定が変わった」など数個だけ。C#のイベントで足りる。
- **LitMotion**: UIの動きは濃さだけで、UI Toolkit の transition で足りる。花火の動きは式で決まる。
- **標準のParticle System、VFX Graph**: 花火はすべて自作のシェーダーで描く。
