# CRC3D3.FieldJump

CRC 3D 3 のフィールドで、ジャンプや電動キックボードでの移動、メインメイドとのレースを楽しめる BepInEx プラグインです。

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

初回ビルドの前に `git submodule update --init` で MTEUtils を取得してください。

- `dotnet build -p:GameDir="D:\CRC 3D 3"` でビルドする。ゲーム本体の DLL を参照するため、`GameDir` または環境変数 `GAME_DIR` でゲームフォルダを指定する
- ゲームを終了してから `dotnet build -p:GameDir="D:\CRC 3D 3" -p:Deploy=true` を実行すると、DLL が `BepInEx\plugins\CRC3D3.FieldJump\` にコピーされる
- レースのコース（`KickboardRace.yaml`）を配備先で調整したときは、決まった内容をリポジトリへ書き戻してからビルドする。配備先のファイルの方が新しいと、調整した内容を消さないように配備が止まる

### キックボードの効果音

Freesound の次の録音を [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) で利用しています。必要な部分を切り出し、音量と音質を調整しました。

| 用途 | 録音 | 録音者 |
| --- | --- | --- |
| モーター | [Electric Scooter](https://freesound.org/people/IENBA/sounds/697379/) | IENBA |
| 車輪の転がり、旋回音、滑り始め、ドリフト中の摩擦音 | [SkateRolling.wav](https://freesound.org/people/Lanterr/sounds/688733/) | Lanterr |
| ゴムのきしみ | [tire_skid_01](https://freesound.org/people/loganzsound/sounds/774264/)、[tire_skid_02](https://freesound.org/people/loganzsound/sounds/774265/) | loganzsound |
| 踏み切り、着地、グリップ回復 | [Skateboard Jump.wav](https://freesound.org/people/tjandrasounds/sounds/196705/) | tjandrasounds |

空中ジャンプ音は、車輪と板の録音に合成した反響音と空気音を重ねて作ります。

レースでは「3・2・1」に合わせて短い電子音が鳴り、スタートで高く長い音が鳴ります。チェックポイントを通ると音階が上がる2音、ゴールではファンファーレが鳴ります。これらの合成音は Python と NumPy で `python tools/race_sound.py` を実行すると再生成できます。

通常のビルドでは `Sounds/*.pcm` を DLL に埋め込みます。音源を作り直す場合は、各録音の高音質 MP3 プレビューを録音 ID で保存します。たとえばモーター音は `697379.mp3` です。Python、NumPy、FFmpeg を用意し、リポジトリ直下で `python tools/ride_sound.py <MP3の保存先>` を実行してください。出力形式は 24 kHz、モノラル、符号付き 16 ビットのリトルエンディアン PCM です。

### キックボードのモデルを変更する

通常のビルドでは `Scooter.mesh.gz` を DLL に埋め込むため、Blender は不要です。

形状や配色を変更するときは [tools/scooter.py](tools/scooter.py) を編集します。リポジトリ直下で Blender 5.1 を使って次のコマンドを実行し、DLL を再ビルドしてください。

```powershell
blender --background --factory-startup --python-exit-code 1 --python tools/scooter.py
```

ゲーム用の `Scooter.mesh.gz` と、形状を確認するための `obj/Scooter.blend` が生成されます。

### 走行の実機テスト

キー設定とジャンプの高さを既定値にして三人称視点にし、手を離して徒歩で停止します。同行者は1人までにしてください。テスト中は広場、その上空に一時的に作る走行路と坂、階段、スケートパークの急坂に移動します。

1. DevBridge の `eval_csharp` に [RideCheck.csx](tools/RideCheck.csx) の内容を渡します。
2. `CrcMove.Controller.PlayerMoveController.Instance.StartCoroutine(RideCheck.Run());` を実行します。
3. 移動操作をせずに数秒待ち、`RideCheck.Result` で各項目の結果と「完了」を確認します。

### 公園の分岐の実機テスト

三人称視点でキックボードを降りて停止します。レースに参加できるメイドが必要です。

1. DevBridge の `eval_csharp` に [ParkCheck.csx](tools/ParkCheck.csx) の内容を渡します。
2. `CrcMove.Controller.PlayerMoveController.Instance.StartCoroutine(ParkCheck.Run());` を実行し、操作せずに待ちます。
3. 元の位置に戻ったら `ParkCheck.Result` を確認します。公園内で寄り道でき、公園外でコースを外れると復帰し、11番ゲート手前から3本のラインを通過できれば成功です。テスト中は外回りと中間ルートでジャンプ操作を再現します。

### ゴーストの実機テスト

フィールドの三人称視点でキックボードを降りて手を離します。非同行のメインメイドがフィールドにいる状態で実行します。後席の確認には同行メイドが1人必要です。テストは難易度を一時的に簡単に変え、簡単の自己ベストとゴーストのファイルを退避して空にします。コースの中心線を一定速度で3回走ってゴーストの保存、再生、差し替えを確かめます。終了後は難易度を戻し、簡単の自己ベストとゴーストのファイルを元に戻します。

1. DevBridge の `eval_csharp` に [GhostCheck.csx](tools/GhostCheck.csx) の内容を渡します。
2. `CrcMove.Controller.PlayerMoveController.Instance.StartCoroutine(GhostCheck.Run());` を実行します。
3. 操作をせずに4分ほど待ち、`GhostCheck.Result` で各項目の結果と「完了」を確認します。

### 難易度の実機テスト

フィールドの三人称視点でキックボードを降りて手を離します。非同行のメインメイドがフィールドにいる状態で実行します。テストはスタート地点へ移動し、右下のキーガイドの表示と位置、`←`、`→` での難易度の切り替えと保存、コース全体図の自己ベスト、難易度ごとの最高速を確かめます。難しいでは最初の2つのゲートを `W` と左 `Shift` で実際に走り、残りはコースの中心線を一定速度で進んで、対戦メイドの完走とフィールドの最高速への復帰を確かめます。確認用に各難易度へ一時的な自己ベストを書き込み、終了後に難易度、自己ベスト、元の位置を戻します。

1. DevBridge の `eval_csharp` に [DifficultyCheck.csx](tools/DifficultyCheck.csx) の内容を渡します。
2. `CrcMove.Controller.PlayerMoveController.Instance.StartCoroutine(DifficultyCheck.Run());` を実行します。
3. 操作をせずに2分ほど待ち、`DifficultyCheck.Result` で各項目の結果と「完了」を確認します。

### ボイスの実機テスト

同行メイドを1人連れ、フィールドの三人称視点でキックボードを降りて手を離します。非同行のメインメイドがフィールドにいる状態で実行します。難易度「簡単」で走り、途中でゲートへの復帰と壁への衝突をわざと起こし、終盤のゲートへ移してゴールします。終了後に難易度、自己ベスト、元の位置を戻します。

1. DevBridge の `eval_csharp` に [VoiceCheck.csx](tools/VoiceCheck.csx) の内容を渡します。
2. `CrcMove.Controller.PlayerMoveController.Instance.StartCoroutine(VoiceCheck.Run());` を実行します。
3. 操作をせずに1分ほど待ち、`VoiceCheck.Result` で各項目の結果と声の記録を確認します。

## リリース

`gh auth login` で GitHub CLI にログインする。ゲームフォルダは環境変数 `GAME_DIR` またはリポジトリ直下の `.env` で指定する。両方に設定した場合は環境変数が優先される。

1. `bump-version.bat patch` でバージョンを上げ、README の変更履歴に追加された `TODO` を書き換えてコミット・push する
2. `release.bat` で `output\` に配布用 zip を作り、中身を確かめる
3. `deploy.bat -DryRun` で公開前のチェック結果とリリースノートを確認し、`deploy.bat` で GitHub Releases に公開する

## 変更履歴

### 2026/12/26 v0.10.0
- キックボード・レースを追加
  - 島の外周と街中の屋上を巡る約4kmのコースで、最大3人のメインメイドと順位とタイムを競えます
  - 島の西側の外周道路にあるバルーンの近くで`E`を押すと始まります。マップの「キックボード・レース」からスタート地点へ移動できます
  - 難易度を簡単/普通/難しい(最高速144/200/244km/h)から選べます
  - カウントダウンの「2」が出た直後から左`Shift`と`W`を押し続けると、スタートダッシュできます
  - 自己ベストを難易度ごとに保存し、次のレースから自分のゴーストと一緒に走れます
  - レース中は、モブとメインメイド以外のNPCを非表示にします。設定で表示したままにもできます
- レース中、後ろに乗せた同行メイドが声を出す機能を追加
  - スタート/ジャンプ/衝突/追い抜き/ドリフト/ゴールなどの場面で話します
  - 設定ウィンドウの「ボイス」タブで、場面ごとの声を試聴しながら変えられます
- 設定ウィンドウを追加
  - `Alt+J`で開閉し、ジャンプの高さやワープ距離、操作キーなどを変えられます
  - 「ボイス」タブの「同行メイドにする」で、同行メイドを切り替えられます
- レースのコースをファイルで変更/追加できる機能を追加
  - プラグインのフォルダにある`KickboardRace.yaml`を書き換えると、次のレースから反映されます
  - 別の名前のYAMLファイルを置くと、コースを増やせます
- キックボードの乗車中に、画面右下へ速度メーターを表示
- キックボードで高速走行中に、髪が後ろへ流れたまま固まる問題を修正
- キックボードが壁に接していると、壁沿いに発進や加速ができない問題を修正

### 2026/12/18 v0.9.0
- フィールドで電動キックボードに乗れるようになりました。`B` で乗り降りし、乗車中に `Q` を押すと同行メイドを後ろに乗せられます。
- カメラを向けた方向に `W` で加速し、`S` でブレーキをかけます。高速で急旋回するとドリフトします。`Space` でジャンプし、空中でもう一度押すと二段ジャンプできます。
- 乗車中は同行メイドが離れても自動でワープしません。フィールド外に落ちたときは、乗ったまま最後に接地した場所へ戻ります。
- 三人称視点でカメラが壁を突き抜ける問題を修正しました。見えない境界や柵の上の空間ではカメラが主人公に近づかなくなりました。

### 2026/12/13 v0.8.0
- フィールドの三人称視点で、主人公とカメラの間に壁があるとカメラが主人公に近づきます。壁を離れると元のズーム距離に戻ります。
- 壁の回避は初期設定で有効です。無効にするには、設定ファイルの `[Camera]` で `AvoidWalls = false` にします。

### v0.7.0
- 初回リリース
