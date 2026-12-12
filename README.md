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

### 2026/12/12 v0.7.0
- 初回リリースです。
- フィールドで `Space` を押すと、段差や障害物を跳び越えられます。ダッシュ中はより遠くまで跳べます。
- 空中でも進行方向を変えられます。移動キーを離すと徐々に減速し、着地後も少しだけ勢いが残ります。
- 高い場所から落ちると、主人公と同行メイドが腕を広げ、着地時に膝を曲げます。
- 同行メイドは主人公の近くを追従し、段差を自動で跳び越えます。初期設定では 20 m 以上離れると主人公の近くにワープします。
- ダッシュ中とジャンプ中はスカートの揺れを抑えます。無効にするには `[Motion]` の `ReduceSkirtSway` を `false` にしてください。
