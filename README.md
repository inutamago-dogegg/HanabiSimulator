# 花火シミュレーター

待つだけのゲームです。夏の夜、川の土手に座っていると、いつか花火が上がります。
しょぼいのも、変なのも、とんでもなく大きいのも来ます。いつ来るかは分かりません。

Unity 6000.3.19f1 / URP(2D)

## 遊び方

`Assets/Hanabi/Scenes/Night.unity` を開いて Play。あとは待ちます。Windows版は `Builds/Windows/HanabiSimulator.exe`。

操作は要りません。マウスを動かすと、画面の下に小さく3つの言葉が出ます。

| | |
|---|---|
| 花火帳 | 見た花火の名前と一言。選ぶと小さく上がる |
| 撮る(P) | 画像を「ピクチャ/花火シミュレーター」に保存 |
| 設定(Esc でも帯が出る) | 音量、**点滅を抑える**、**大きな音を抑える**、画面の揺れ、名前の表示、全画面 |

ホイールで全体の音量が変わります。大きな花火の前には、虫が黙り、灯りが消え、うちわが止まります。ただし、同じ前触れから何も起きないこともあります。

## 花火を増やす

コードは要りません。

1. `Assets/Hanabi/Data/` の近い花火(例 `kiku.asset`)を複製する。
2. `id`(重複不可)、`displayName`、`note`、`cls`(種別)、`weight`(同じ種別の中での出やすさ)を決める。
3. `layers` を編集する。1層が星のひとかたまり。`delay` をずらして重ねると二段、三段に開く。
4. `Assets/Hanabi/Data/Catalog.asset` の一覧に加える。
5. 連続画像で確かめる: メニュー Hanabi の連続画像。または起動引数 `-hanabiOnly id`。

長さの単位は**画面の高さの1/100**です。定番の菊は半径23、四尺玉は75以上。

| 項目 | 効き方 |
|---|---|
| `pattern` / `shape` | 開く形。球、半球、輪、滝、型物など |
| `radius` `drag` `gravity` `life` | 広がり、開きの鋭さ、垂れ方、長さ |
| `trail` `sparks` `sparkLife` | 尾の秒数、こぼれる火の粉 |
| `color0→1→2` と `changeAt` | 途中の色変わり |
| `strobeHz` `crackle` `flicker` | 点滅、終わり際のパチパチ、ゆらぎ |
| `motion` | 弾道以外の動き(蜂、くらげ、まぶた、迷子など) |
| `split…` | 星がさらに割れる |
| `effect` | 世界ごと止まる、巻き戻る、空が朝になる |

新しい動きは `Scripts/Core/Fireworks/StarInstance.cs` と `Shaders/HanabiStar.hlsl` の両方に、同じ式で足します。

## 調整する場所

| 変えたいもの | 場所 |
|---|---|
| 待ち時間、緊張、種別の割合、不発、空振り、超大玉の間隔と溜め、種 | `Data/Direction.asset` |
| 花火そのもの | `Data/<id>.asset`(標準の元は `Scripts/Core/Fireworks/BuiltinCatalog*.cs`) |
| 絵の色や層 | `tools/paint/`(描いて `Art/` に書き出す)、`Shaders/HanabiLandscape.shader` |
| 音 | `tools/sound/make_fireworks.py`。音量の差は音の中に作り込んである |
| 言葉 | `Scripts/UI/UiText.cs`、花火の名前は `BuiltinCatalog.Texts.cs` |

メニュー **Hanabi > 作り直す** は、足りないデータとシーンを作ります(シーンへの手編集は消え、花火の値は残る)。
**Hanabi > 花火と間隔を標準の値に戻す** は、標準の33種と間隔をコードの値に戻します。

## 開発用

エディタと開発用ビルドだけで使えます。F1 状態の表示、F2 8倍速、F3 次の打ち上げまで飛ばす、F5〜F9 しょぼい/定番/変な/大玉/超大玉をすぐ上げる。

| 起動引数 | |
|---|---|
| `-hanabiMute` | 音を出さない。効くと `[Hanabi] mute=on volume=0` がログに出る |
| `-hanabiSeed 数` | 並びを固定する |
| `-hanabiSpeed 倍` | 早送り |
| `-hanabiOnly id` | 1種類だけ上げ続ける |
| `-hanabiScript slice` | 約4分の見本(しょぼい→菊→空振り→半分→四尺玉→線香花火) |
| `-hanabiMeter` | 1枚あたりの時間(ms)を5秒ごとにログに書く |
| `-hanabiCapture フォルダ 秒,秒` / `-hanabiQuit 秒` | 決めた時刻に撮る / 終わる |

テストは Test Runner の EditMode(`Hanabi.Tests`)。ビルドはメニュー Hanabi > Windows版を作る。
エディタの音は初めから消してあります。戻すにはメニュー Hanabi の消音の項目を使います。

### Playをすぐ始める設定(Fast Reload)

Playのたびにコードを読み直す処理(Domain Reload)を省いています。シーンは毎回読み直します。シーンまで省いても速くならなかったためです。設定は Project Settings > Editor > Enter Play Mode Settings の「Reload Scene only」。

コードを書く時は、前のPlayの値が残ることに気を付けます。

- 書き換わる `static` 変数は作らない。要る時は `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` で初期値に戻す。
- `static` なイベントや `AudioSettings`、`Application` などのイベントに登録したら、`OnDisable` か `Dispose` で必ず外す。
- `QualitySettings` など全体の設定を変えたら、`Dispose` で元に戻す。
- ScriptableObject(花火や間隔の設定)に、遊んでいる間の値を書き込まない。
- 動きがおかしい時は、同じ欄を「Reload Domain and Scene」にして比べる。

## 文書

[仕様書](docs/spec.md)、[音の仕様](docs/sound-spec.md)、[画面の仕様](docs/ui/ui-spec.md)、[絵の方向](docs/art-direction.md)、[技術の選定](docs/tech-selection.md)、[構成](docs/architecture.md)、[進捗](docs/progress.md)

## 素材と権利

- 絵: このプロジェクトのために描いたもの(`tools/paint/` で生成)。花火はすべてシェーダー。
- 音: 合成した音に、[FSD50K](https://zenodo.org/records/4060432) の録音のうち **CC0** のものを重ねた。使った録音の番号(Freesoundの番号): 11567、112339、134772、149092、164471、180731、202927、220281、232285、253645、368586、392635、393581。
- 使っている部品: [UniTask](https://github.com/Cysharp/UniTask)、[VContainer](https://github.com/hadashiA/VContainer)、[uLoopMCP](https://github.com/hatayama/uLoopMCP)(`Packages/manifest.json` から取得。このリポジトリには含まない)。
- このリポジトリにライセンスは付けていません。できるのは、GitHub上で見ることとフォークだけです。それ以外の利用(複製、改変、再配布、販売など)は許可していません。上に挙げたCC0の録音と外部の部品は、それぞれの条件に従います。
