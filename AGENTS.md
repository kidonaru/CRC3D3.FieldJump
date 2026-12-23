# CRC3D3.FieldJump

親ディレクトリの `D:\CRC 3D 3\work\AGENTS.md` も適用される。

## 実機テスト

- `tools/ParkCheck.csx`（低速で公園の 4 ルートを走る。約 3 分）は、公園のルート・段差・境界壁・出口の木など、公園の通行に影響する変更をしたときだけ実行する。省いたときは報告に書く。
- それ以外の変更は、一周の自動走行と `tools/RivalBench.csx` で確認する。
