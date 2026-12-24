using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrcMove.Controller;
using HarmonyLib;
using BepInEx;
using BepInEx.Configuration;

public static class GhostCheck
{
    private const float Step = 1f / 60f;
    public static string Result = "";
    private static Vector3[] path;
    private static float[] along;
    private static Traverse race;
    private static object course;

    private static void Check(bool ok, string action)
    {
        Result += (ok ? "成功 " : "失敗 ") + action + "\n";
    }

    private static Vector3 At(float distance, out Vector3 forward)
    {
        int i = 1;
        while (i < path.Length - 1 && along[i] < distance)
            i++;
        forward = path[i] - path[i - 1];
        float t = Mathf.Clamp01((distance - along[i - 1]) / (along[i] - along[i - 1]));
        return Vector3.Lerp(path[i - 1], path[i], t);
    }

    private static string Phase => race.Field("phase").GetValue().ToString();
    private static float Elapsed => race.Field<float>("elapsed").Value;

    private static int FileFinishMs(string file)
    {
        using (var reader = new System.IO.BinaryReader(new System.IO.Compression.GZipStream(
            System.IO.File.OpenRead(file), System.IO.Compression.CompressionMode.Decompress)))
        {
            reader.ReadInt32();
            return reader.ReadInt32();
        }
    }

    private static System.Collections.IEnumerator Drive(PlayerMoveController p, Component jump, float speed,
        List<(float Time, Vector3 Position)> trace, System.Action<GameObject> watch)
    {
        AccessTools.Method(jump.GetType(), "StartRace").Invoke(jump, new object[] { p, course });
        race = Traverse.Create(Traverse.Create(jump).Property("Race").GetValue());
        if (Phase == "Briefing")
            race.Method("StartCountdown").GetValue();
        while (true)
        {
            yield return null;
            if (Phase == "Result")
                yield break;
            bool racing = Phase == "Racing";
            if (racing)
            {
                var position = At(speed * (Elapsed + Step), out var forward);
                var rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, Vector3.up));
                p.transform.SetPositionAndRotation(position, rotation);
                Physics.SyncTransforms();
                p.Camera.aroundAngle = new Vector2(rotation.eulerAngles.y, 12f);
            }
            yield return new WaitForEndOfFrame();
            if (Phase == "Result")
                yield break;
            if (racing)
            {
                trace.Add((Elapsed, p.transform.position));
                watch?.Invoke(GameObject.Find("FieldJump.Ghost"));
            }
        }
    }

    public static System.Collections.IEnumerator Run()
    {
        var p = PlayerMoveController.Instance;
        var jump = p == null ? null : p.GetComponent("Jump");
        var plugin = AccessTools.TypeByName("CRC3D3.FieldJump.Plugin");
        if (p == null || jump == null || !p.inputEnabled || p.IsHoldingNow || !p.IsFieldCameraMode ||
            Traverse.Create(jump).Property("Ride").GetValue() != null || !Traverse.Create(jump).Property<bool>("CanStartRace").Value)
        {
            Result = "フィールドの三人称視点で、キックボードを降りて手を離してください。";
            yield break;
        }
        var entry = ((System.Collections.IEnumerable)AccessTools.Field(
            AccessTools.TypeByName("CRC3D3.FieldJump.RaceEntry"), "entries").GetValue(null)).Cast<object>()
            .FirstOrDefault(e => Traverse.Create(e).Field("course").Property<string>("Id").Value == "Fountain16");
        course = entry == null ? null : AccessTools.Method(entry.GetType(), "Reload").Invoke(entry, null);
        if (course == null)
        {
            Result = "Fountain16 のコースを読み込めませんでした。";
            yield break;
        }
        var difficulty = Traverse.Create(plugin).Field("raceDifficulty").GetValue<ConfigEntryBase>();
        var records = Traverse.Create(plugin).Field("records").GetValue<ConfigFile>();
        var follower = p.ChaserList.Count == 0 ? null : p.ChaserList[0];
        var origin = p.transform.position;
        var rotation = p.transform.rotation;
        var angle = p.Camera.aroundAngle;
        var companion = follower == null ? Vector3.zero : follower.transform.position;
        var facing = follower == null ? Quaternion.identity : follower.transform.rotation;
        var originalDifficulty = difficulty.BoxedValue;
        var dt = UnityEngine.Time.captureDeltaTime;
        var raceType = AccessTools.TypeByName("CRC3D3.FieldJump.StreetRace");
        var points = (System.Array)Traverse.Create(course).Property("Route").GetValue();
        path = new Vector3[points.Length];
        along = new float[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            path[i] = Traverse.Create(points.GetValue(i)).Property<Vector3>("At").Value;
            if (i > 0)
                along[i] = along[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        }
        Result = "";
        ConfigEntry<int> best = null;
        string ghostFile = null;
        bool listed = false, cleared = false;
        int savedBest = 0;
        byte[] savedGhost = null;
        try
        {
            // 利用者の記録を登録済みにして、保存し直しても説明が消えないようにする。
            AccessTools.Method(plugin, "PersonalBestTimeMs").Invoke(null, new[] { course });
            string recordsText = System.IO.File.ReadAllText(records.ConfigFilePath);
            difficulty.BoxedValue = System.Enum.Parse(difficulty.SettingType, "Easy");
            best = (ConfigEntry<int>)AccessTools.Method(plugin, "PersonalBestTimeMs").Invoke(null, new[] { course });
            ghostFile = (string)AccessTools.Method(plugin, "GhostPath").Invoke(null, new[] { course });
            listed = recordsText.Contains("\n" + best.Definition.Key + " = ");
            savedBest = best.Value;
            if (System.IO.File.Exists(ghostFile))
                savedGhost = System.IO.File.ReadAllBytes(ghostFile);
            cleared = true;
            best.Value = 0;
            if (savedGhost != null)
                System.IO.File.Delete(ghostFile);
            UnityEngine.Time.captureDeltaTime = Step;

            var first = new List<(float Time, Vector3 Position)>();
            yield return Drive(p, (Component)jump, 64f, first, null);
            int opponents = race.Field("opponents").Property<int>("Count").Value;
            if (opponents == 0)
            {
                Result += "失敗 レースを開始できない（非同行のメインメイドが必要）\n";
                yield break;
            }
            int firstMs = race.Field<int>("finishMs").Value;
            Check(System.IO.File.Exists(ghostFile) && best.Value == firstMs && FileFinishMs(ghostFile) == firstMs,
                $"初完走でゴーストを保存 {firstMs} ms");
            var saved = System.IO.File.ReadAllBytes(ghostFile);

            var second = new List<(float Time, Vector3 Position)>();
            GameObject ghost = null;
            var ghostMaterials = new List<Material>();
            float worst = 0f;
            int samples = 0, visible = 0, delta = int.MinValue;
            bool passenger = false, single = true;
            yield return Drive(p, (Component)jump, 58f, second, g =>
            {
                int i = second.Count - 1;
                bool sample = i < first.Count - 1 && i % 600 == 300;
                if (g != null && ghost == null)
                {
                    ghost = g;
                    foreach (var renderer in g.GetComponentsInChildren<Renderer>())
                        foreach (var mat in renderer.sharedMaterials)
                            if (!ghostMaterials.Contains(mat))
                                ghostMaterials.Add(mat);
                }
                if (sample)
                {
                    samples++;
                    var renderers = g == null ? new Renderer[0] : g.GetComponentsInChildren<Renderer>();
                    if (renderers.Length > 0 && System.Array.TrueForAll(renderers, r => r.enabled))
                        visible++;
                    if (g != null && Mathf.Abs(first[i].Time - second[i].Time) < 1e-4f)
                        worst = Mathf.Max(worst, Vector3.Distance(g.transform.position, first[i].Position));
                    else
                        worst = float.PositiveInfinity;
                    var ride = Traverse.Create(jump).Property("Ride");
                    if (ride.Property("Passenger").GetValue() != null && g != null)
                    {
                        passenger = true;
                        int hips = System.Array.FindAll(g.GetComponentsInChildren<Transform>(true), t => t.name == "Bip01").Length;
                        var mine = p.transform.Find("Scooter").GetComponent<MeshFilter>().sharedMesh;
                        single &= hips == 1 && g.transform.Find("Scooter").GetComponent<MeshFilter>().sharedMesh != mine;
                    }
                }
                if (delta == int.MinValue && race.Field<int>("passed").Value > 0)
                    delta = race.Field("run").Field<int[]>("SplitsMs").Value[0] -
                        race.Field("ghost").Field<int[]>("SplitsMs").Value[0];
            });
            Check(samples >= 5 && visible == samples, $"レース中にゴーストを表示 {visible}/{samples}");
            Check(worst < .5f, $"ゴーストが前回の同じ時刻の位置を走る 最大誤差 {worst:F3} m");
            Check(race.Field("opponents").Property<int>("Count").Value == opponents &&
                race.Field("standings").Property<int>("Count").Value == opponents, $"順位の対象は対戦メイド {opponents} 人と自分だけ");
            if (follower == null)
                Result += "未確認 同行メイドがいないため後席の非表示を確認できない\n";
            else
                Check(passenger && single, "後席に同行メイドが乗っていてもゴーストは一人乗り");
            Check(delta > 0, $"遅い走りでは CP の差がプラス {delta} ms");
            Check(best.Value == firstMs && System.Linq.Enumerable.SequenceEqual(saved, System.IO.File.ReadAllBytes(ghostFile)),
                "自己ベストに届かない走りではゴーストを残す");
            yield return null;
            yield return null;
            Check(ghostMaterials.Count > 0 && ghost == null && ghostMaterials.TrueForAll(m => m == null),
                $"ゴール後にゴーストと素材 {ghostMaterials.Count} 個を破棄");

            yield return Drive(p, (Component)jump, 70f, new List<(float Time, Vector3 Position)>(), null);
            int thirdMs = race.Field<int>("finishMs").Value;
            Check(thirdMs < firstMs && best.Value == thirdMs && FileFinishMs(ghostFile) == thirdMs,
                $"自己ベスト更新でゴーストを差し替え {firstMs} → {thirdMs} ms");
            yield return null;
            yield return null;
            Check(GameObject.Find("FieldJump.Ghost") == null, "ゴール後にゴーストが残らない");
            Result += "完了";
        }
        finally
        {
            UnityEngine.Time.captureDeltaTime = dt;
            if (race != null && race.GetValue() is Component current && current != null)
                AccessTools.Method(raceType, "StopRace").Invoke(current, null);
            if (jump != null && Traverse.Create(jump).Property("Ride").GetValue() != null)
                AccessTools.Method(jump.GetType(), "Dismount").Invoke(jump, null);
            if (cleared)
            {
                if (listed)
                    best.Value = savedBest;
                else
                    records.Remove(best.Definition);
                records.Save();
                if (savedGhost != null)
                    System.IO.File.WriteAllBytes(ghostFile, savedGhost);
                else if (System.IO.File.Exists(ghostFile))
                    System.IO.File.Delete(ghostFile);
            }
            difficulty.BoxedValue = originalDifficulty;
            p.StopMovementImmediately();
            p.SetPos(origin);
            p.SetRotation(rotation);
            p.Camera.aroundAngle = angle;
            if (follower != null)
            {
                follower.StopMovementImmediately();
                follower.SetPos(companion);
                follower.SetRotation(facing);
            }
        }
    }
}
