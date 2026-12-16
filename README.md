# CRC3D3.FieldJump

CRC 3D 3 のフィールドで、ジャンプや電動キックボードでの移動を楽しめる BepInEx プラグインです。

- `Space` でジャンプする。ダッシュ中はより遠くまで跳べる
- 主人公が歩き出したときや再びダッシュしたときに、同行メイドがすぐに反応する。遅れると加速し、近づくと減速する（`[Follow]` の `AdjustFollow` で切り替え可能）
- 同行メイドは段差を自動で跳び越える。距離が開きすぎると主人公の近くにワープする
- ダッシュ中、ジャンプ中、乗車中はスカートの揺れを抑える
- フィールドの三人称視点で壁が主人公を遮るとカメラが近づき、壁を抜けると元のズーム距離に戻る（`[Camera]` の `AvoidWalls` で切り替え可能。既定は `true`）

## 電動キックボード

フィールドで進みたい方向にカメラを向け、地上で `B` を押すと主人公が乗ります。乗降キーは設定ファイルの `[Input]` の `Ride` で変更できます。

| キー | 操作 |
| --- | --- |
| `B` | 乗る、降りる |
| `Q` | 乗車中に同行メイドを後ろに乗せる。もう一度押すとメイドだけが降りる |
| `W` | 加速。離すと惰性で進みながら減速 |
| `S` | ブレーキ。押し続けると後退 |
| `A`、`D` | 走行中に左、右へ曲がる |
| 左 `Shift` | ゲームのダッシュ設定に従って通常走行と高速走行を切り替える |
| `Space` | キックボードごとジャンプ。空中でもう一度押すと二段ジャンプ |

二人乗りの間はデッキが後ろに延びます。走行中も地面に接していれば乗り降りでき、二段ジャンプもできます。徒歩のときは従来どおり `Q` で手つなぎを切り替えます。同行メイドの乗降キーは `[Input]` の `Passenger` で変更できます。

坂や階段では、前後輪の下の高低差に合わせて車体と乗員が傾きます。平地に戻ったときやジャンプ中は、車体が滑らかに水平に戻ります。

乗車中は主人公と同乗者の髪に走行風が当たり、坂を一定の速さで走っている間もなびきます。降りると元の揺れ方に戻ります。

手をつないでいる間は乗れません。主人公が降りるとメイドも降り、通常の追従に戻ります。ワープやイベントなどで操作が中断されると自動で降ります。

## 導入と使い方

導入方法・使い方・設定は、ドキュメントサイトにまとめています。

- [FieldJump のページ](https://kidonaru.github.io/CRC3D3.Docs/plugins/field-jump)
- [BepInEx の導入](https://kidonaru.github.io/CRC3D3.Docs/guide/bepinex)（はじめて MOD を入れるときはここから）

## 規約

### MOD規約

※MODはKISSサポート対象外です。
※MODを利用するに当たり、問題が発生してもKISSは一切の責任を負いかねます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」を購入されている方のみが利用できます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」上で表示する目的以外の利用は禁止します。
※これらの事項は https://kisskiss.tv/kiss/diary.php?no=558 を優先します。

## 開発

- `dotnet build -p:GameDir="D:\CRC 3D 3"` でビルドする。ゲーム本体の DLL を参照するため、`GameDir` または環境変数 `GAME_DIR` でゲームフォルダを指定する
- ゲームを終了してから `dotnet build -p:GameDir="D:\CRC 3D 3" -p:Deploy=true` を実行すると、DLL が `BepInEx\plugins\CRC3D3.FieldJump\` にコピーされる

### キックボードのモデルを変更する

通常のビルドでは `Scooter.mesh.gz` を DLL に埋め込むため、Blender は不要です。

形状や配色を変更するときは [tools/scooter.py](tools/scooter.py) を編集します。リポジトリ直下で Blender 5.1 を使って次のコマンドを実行し、DLL を再ビルドしてください。

```powershell
blender --background --factory-startup --python-exit-code 1 --python tools/scooter.py
```

ゲーム用の `Scooter.mesh.gz` と、形状を確認するための `obj/Scooter.blend` が生成されます。

### 走行の実機テスト

既定のキー設定で三人称視点にし、手を離して徒歩で停止します。同行者は1人までにしてください。テスト中は広場と、その上空に一時的に作る坂と階段に移動します。

1. DevBridge の `eval_csharp` に [RideCheck.csx](tools/RideCheck.csx) の内容を渡します。
2. `CrcMove.Controller.PlayerMoveController.Instance.StartCoroutine(RideCheck.Run());` を実行します。
3. 移動操作をせずに数秒待ち、`RideCheck.Result` で各項目の結果と「完了」を確認します。

## リリース

`gh auth login` で GitHub CLI にログインする。ゲームフォルダは環境変数 `GAME_DIR` またはリポジトリ直下の `.env` で指定する。両方に設定した場合は環境変数が優先される。

1. `bump-version.bat patch` でバージョンを上げ、README の変更履歴に追加された `TODO` を書き換えてコミット・push する
2. `release.bat` で `output\` に配布用 zip を作り、中身を確かめる
3. `deploy.bat -DryRun` で公開前のチェック結果とリリースノートを確認し、`deploy.bat` で GitHub Releases に公開する

## 変更履歴

### 2026/12/13 v0.8.0
- フィールドの三人称視点で、主人公とカメラの間に壁があるとカメラが主人公に近づきます。壁を離れると元のズーム距離に戻ります。
- 壁の回避は初期設定で有効です。無効にするには、設定ファイルの `[Camera]` で `AvoidWalls = false` にします。

### v0.7.0
- 初回リリース
