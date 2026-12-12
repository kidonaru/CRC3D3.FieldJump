# CRC3D3.FieldJump

CRC 3D 3 のフィールドで、主人公がジャンプして段差や障害物を越えられるようになる BepInEx プラグインです。

- `Space` でジャンプします。ダッシュ中に踏み切ると、より遠くまで跳べます。
- 空中で方向を変えられます。移動キーを離しても勢いが残り、着地後に少し進んで止まります。
- 同行中のメイドも段差を自動で跳び越えます。主人公から一定の距離まで離れると、近くにワープします。

## 導入と使い方

- [配布用 zip をダウンロード](https://github.com/kidonaru/CRC3D3.FieldJump/releases/latest)
- [BepInEx の導入](https://kidonaru.github.io/CRC3D3.Docs/guide/bepinex)

配布用 zip を展開し、`BepInEx` フォルダをゲームフォルダにコピーします。初回起動後に設定を変える場合は、ゲームを終了してから `BepInEx\config\CRC3D3.FieldJump.cfg` を編集してください。

## 規約

### MOD規約

※MODはKISSサポート対象外です。
※MODを利用するに当たり、問題が発生してもKISSは一切の責任を負いかねます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」を購入されている方のみが利用できます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」上で表示する目的以外の利用は禁止します。
※これらの事項は https://kisskiss.tv/kiss/diary.php?no=558 を優先します。

## 開発

ゲーム本体と BepInEx の DLL を参照します。PowerShell で `GAME_DIR` に `CRC 3D 3.exe` のあるフォルダを指定し、.NET SDK でビルドします。

```powershell
$env:GAME_DIR = 'D:\CRC 3D 3'
dotnet build -c Release
```

ゲームに反映するには、ゲームを終了してから `dotnet build -c Release -p:Deploy=true` を実行します。

## リリース

GitHub CLI で `gh auth login` を済ませます。ゲームフォルダは環境変数 `GAME_DIR` か、リポジトリ直下の `.env` に `GAME_DIR=D:\CRC 3D 3` と指定します。環境変数が優先されます。

1. `.\bump-version.bat patch` でバージョンを上げます。更新内容に応じて `minor` または `major` も指定できます。
2. このファイルの変更履歴に追加された `TODO` を書き換え、変更をコミットして push します。
3. `.\release.bat` で `output\` に配布用 zip を作成し、README と DLL の配置を確認します。
4. `.\deploy.bat -DryRun` で公開先とリリースノートを確認します。
5. `.\deploy.bat` で zip を再作成し、GitHub Releases に公開します。

## 変更履歴

### 2026/12/12 v0.6.3
- **設定ファイル名を `CRC3D3.FieldJump.cfg` に変更しました。** 旧ファイル `jp.kidonaru.crc3d3.fieldjump.cfg` の設定は自動で引き継がれません。
- 同行メイドが歩き出しや再ダッシュに素早く反応し、遅れたときも速度を調整しながら追いつくようにしました。
- 同行メイドがワープする距離（`WarpDistance`）の初期値を 10 m から 20 m に変更しました。
- ダッシュジャンプ中の姿勢と方向転換を調整し、移動キーを離すと減速するようにしました。
- 高い場所から落ちると、主人公と同行メイドが徐々に腕を広げ、着地時に膝を曲げるようにしました。
- ダッシュ中とジャンプ中にスカートの揺れを抑える設定を追加しました。初期設定はオンです。無効にするには `[Motion]` の `ReduceSkirtSway` を `false` にします。
- 公園の噴水横にある見えない壁を通れるようにしました。

### 2026/12/12 v0.6.2
- 初回リリースです。フィールドでジャンプして段差や障害物を越えられます。
- 空中での方向転換と着地時の慣性に対応しました。
- 同行メイドが段差を自動で跳び越え、離れすぎたときは主人公の近くにワープします。
