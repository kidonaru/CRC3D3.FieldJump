using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrcMove.Controller;
using HarmonyLib;
using BepInEx.Configuration;

public static class DifficultyCheck
{
    private const string Id = "FieldJump.DifficultyCheck";
    private const float Step = 1f / 60f;
    private static readonly string[] Names = { "Easy", "Normal", "Hard" };
    private static readonly int[] Kmh = { 144, 200, 244 };
    private const float RecoveryJump = 2f;
    private static readonly int[] UnbeatableBestMs = { 11111, 22222, 33333 };
    private static KeyCode press;
    private static readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
    public static string Result = "";
    private static ConfigEntryBase difficulty;
    private static System.Type plugin;
    private static Component jump;
    private static Traverse race;
    private static Traverse entry;
    private static Vector3[] path;
    private static float[] along;
    private static RectTransform follow;

    public static void Down(KeyCode __0, ref bool __result)
    {
        if (__0 == press && press != KeyCode.None)
        {
            __result = true;
            press = KeyCode.None;
        }
    }

    public static void Hold(KeyCode __0, ref bool __result)
    {
        if (held.Contains(__0))
            __result = true;
    }

    private static void Check(bool ok, string action)
    {
        Result += (ok ? "成功 " : "失敗 ") + action + "\n";
    }

    private static string Selected => difficulty.BoxedValue.ToString();
    private static float RaceTopKmh => Traverse.Create(plugin).Property<float>("RaceTopSpeed").Value * 3.6f;
    private static Traverse Ride => Traverse.Create(jump).Property("Ride");
    private static float RideTopKmh => Ride.Property<float>("TopSpeed").Value * 3.6f;
    private static float RideKmh => Ride.Property<float>("SignedSpeed").Value * 3.6f;
    private static string Phase => race.Field("phase").GetValue().ToString();
    private static float Elapsed => race.Field<float>("elapsed").Value;
    private static RectTransform Guide => entry.Field("keyGuide").Field<RectTransform>("guide").Value;
    private static bool GuideShown => Guide != null && Guide.gameObject.activeInHierarchy;

    private static Rect ScreenRect(RectTransform t)
    {
        var corners = new Vector3[4];
        t.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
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

    private static System.Collections.IEnumerator Press(KeyCode key, bool consumed)
    {
        press = key;
        for (int i = 0; i < 3; i++) yield return null;
        bool used = press == KeyCode.None;
        press = KeyCode.None;
        if (used != consumed)
            Check(false, key + (consumed ? " がコース全体図で読まれない" : " がレース中に読まれた"));
    }

    private static System.Collections.IEnumerator StandAtStart(PlayerMoveController p, Vector3 start)
    {
        if (Ride.GetValue() != null)
            AccessTools.Method(jump.GetType(), "Dismount").Invoke(jump, null);
        p.StopMovementImmediately();
        p.SetPos(start + Vector3.back * 1.5f);
        p.SetRotation(Quaternion.identity);
        p.Camera.aroundAngle = new Vector2(0f, 12f);
        for (int i = 0; i < 120 && !entry.Field<bool>("promptVisible").Value; i++) yield return null;
        yield return null;
    }

    private static System.Collections.IEnumerator CheckGuide(bool followShown)
    {
        var romance = GameMain.GameManager.gameUI.showRomancePoints;
        romance.IconShow(true);
        yield return null;
        var guide = Guide;
        Check(GuideShown, "コース全体図の表示中は右下に難易度のキーガイドが出る");
        if (guide == null)
            yield break;
        string shown = string.Join(" ", guide.GetComponentsInChildren<TMPro.TMP_Text>()
            .OrderBy(t => t.transform.position.x).Select(t => t.text));
        Check(shown == "← → 難易度変更", $"キーガイドの表示は {shown}");
        var g = ScreenRect(guide);
        var f = ScreenRect(follow);
        float gap = f.xMin - g.xMax;
        Check(gap > 0f && gap < 20f && Mathf.Abs(g.center.y - f.center.y) < .5f,
            $"追従終了の左に {gap:F1} px 空けて並ぶ（縦の中心の差 {g.center.y - f.center.y:F1} px）");
        romance.IconShow(false);
        yield return null;
        g = ScreenRect(guide);
        Check(GuideShown && Mathf.Abs(g.xMax - f.xMax) < .5f && Mathf.Abs(g.center.y - f.center.y) < .5f,
            $"追従終了が消えると右端を追従終了の位置に揃える（右端の差 {g.xMax - f.xMax:F1} px）");
        romance.IconShow(followShown);
    }

    private static System.Collections.IEnumerator StartRace(PlayerMoveController p, int level)
    {
        race = null;
        press = KeyCode.E;
        for (int i = 0; i < 10 && Traverse.Create(jump).Property("Race").GetValue() == null; i++) yield return null;
        press = KeyCode.None;
        var current = Traverse.Create(jump).Property("Race").GetValue();
        Check(current != null, Names[level] + " で E を押すとレースが始まる");
        if (current == null)
            yield break;
        race = Traverse.Create(current);
        if (Phase == "Briefing")
            race.Method("StartCountdown").GetValue();
        yield return null;
        Check(!GuideShown, $"{Names[level]} でレースが始まるとキーガイドが消える");
        Check(Mathf.Abs(RaceTopKmh - Kmh[level]) < .01f && Mathf.Abs(RideTopKmh - Kmh[level]) < .01f,
            $"{Names[level]} のレースの最高速 {RaceTopKmh:F1} km/h、キックボード {RideTopKmh:F1} km/h");
        var key = level == 0 ? KeyCode.RightArrow : KeyCode.LeftArrow;
        yield return Press(key, false);
        for (int i = 0; i < 240 && Phase == "Countdown"; i++) yield return null;
        yield return Press(key, false);
        Check(Selected == Names[level] && Mathf.Abs(RideTopKmh - Kmh[level]) < .01f,
            $"{Names[level]} のカウントダウン中と走行中は {key} で難易度が変わらない（{Selected}）");
    }

    private static void StopRace()
    {
        if (race != null && race.GetValue() is Component current && current != null)
            AccessTools.Method(current.GetType(), "StopRace").Invoke(current, null);
    }

    private static System.Collections.IEnumerator DriveHard(PlayerMoveController p)
    {
        held.Add(KeyCode.W);
        if (!GameMain.ConfigManager.game.DefaultMoveRun)
            held.Add(KeyCode.LeftShift);
        int next = 1;
        float top = 0f, measured = 0f;
        var previous = p.transform.position;
        for (int frame = 0; frame < 60 * 40 && race.Field<int>("passed").Value < 2 && Phase == "Racing"; frame++)
        {
            var here = p.transform.position;
            while (next < path.Length - 1)
            {
                var edge = path[next] - path[next - 1];
                var offset = here - path[next];
                edge.y = offset.y = 0f;
                if (offset.magnitude > 8f && Vector3.Dot(offset, edge) < 0f)
                    break;
                next++;
            }
            var aim = path[next] - here;
            p.Camera.aroundAngle = new Vector2(Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, 12f);
            yield return new WaitForEndOfFrame();
            top = Mathf.Max(top, RideKmh);
            var moved = p.transform.position - previous;
            moved.y = 0f;
            if (moved.magnitude < RecoveryJump)
                measured = Mathf.Max(measured, moved.magnitude / Step * 3.6f);
            previous = p.transform.position;
        }
        held.Clear();
        Check(race.Field<int>("passed").Value >= 2, $"難しいで W と左 Shift で走り、ゲートを {race.Field<int>("passed").Value} 個通過");
        Check(top > 240f && top < 244.5f && measured > 235f && measured < 250f,
            $"難しいの走行で最高 {top:F1} km/h（移動量から {measured:F1} km/h）");
    }

    private static System.Collections.IEnumerator Finish(PlayerMoveController p)
    {
        const float speed = 60f;
        float distance = along[race.Field<int>("last").Value];
        float startTime = Elapsed;
        for (int frame = 0; frame < 60 * 120; frame++)
        {
            yield return null;
            if (Phase == "Result")
                break;
            Vector3 forward;
            var position = At(distance + speed * (Elapsed + Step - startTime), out forward);
            var rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, Vector3.up));
            p.transform.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();
            p.Camera.aroundAngle = new Vector2(rotation.eulerAngles.y, 12f);
            yield return new WaitForEndOfFrame();
            if (Phase == "Result")
                break;
        }
    }

    public static System.Collections.IEnumerator Run()
    {
        var p = PlayerMoveController.Instance;
        jump = p == null ? null : p.GetComponent("Jump");
        plugin = AccessTools.TypeByName("CRC3D3.FieldJump.Plugin");
        if (p == null || jump == null || !p.inputEnabled || p.IsHoldingNow || !p.IsFieldCameraMode ||
            Ride.GetValue() != null || !Traverse.Create(jump).Property<bool>("CanStartRace").Value)
        {
            Result = "フィールドの三人称視点で、キックボードを降りて手を離してください。";
            yield break;
        }
        entry = ((System.Collections.IEnumerable)AccessTools.Field(
            AccessTools.TypeByName("CRC3D3.FieldJump.RaceEntry"), "entries").GetValue(null)).Cast<object>()
            .Select(e => Traverse.Create(e))
            .FirstOrDefault(e => e.Field("course").Property<string>("Id").Value == "Fountain16");
        if (entry == null)
        {
            Result = "Fountain16 のコースがありません。";
            yield break;
        }
        difficulty = Traverse.Create(plugin).Field("raceDifficulty").GetValue<ConfigEntryBase>();
        var records = Traverse.Create(plugin).Field("records").GetValue<ConfigFile>();
        var course = entry.Field("course");
        var start = course.Property<Vector3>("StartPoint").Value;
        var points = (System.Array)course.Property("Route").GetValue();
        path = new Vector3[points.Length];
        along = new float[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            path[i] = Traverse.Create(points.GetValue(i)).Property<Vector3>("At").Value;
            if (i > 0)
                along[i] = along[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        }
        var follower = p.ChaserList.Count == 0 ? null : p.ChaserList[0];
        var origin = p.transform.position;
        var rotation = p.transform.rotation;
        var angle = p.Camera.aroundAngle;
        follow = (RectTransform)Traverse.Create(GameMain.GameManager.gameUI.showRomancePoints)
            .Field<GameObject>("m_rIcon").Value.transform;
        bool followShown = follow.gameObject.activeSelf;
        var companion = follower == null ? Vector3.zero : follower.transform.position;
        var facing = follower == null ? Quaternion.identity : follower.transform.rotation;
        var originalDifficulty = difficulty.BoxedValue;
        var dt = UnityEngine.Time.captureDeltaTime;
        var bests = new ConfigEntry<int>[Names.Length];
        var savedBests = new int[Names.Length];
        var listed = new bool[Names.Length];
        var ghostFiles = new string[Names.Length];
        var savedGhosts = new byte[Names.Length][];
        race = null;
        Result = "";
        try
        {
            string recordsText = System.IO.File.ReadAllText(records.ConfigFilePath);
            for (int i = 0; i < Names.Length; i++)
            {
                difficulty.BoxedValue = System.Enum.Parse(difficulty.SettingType, Names[i]);
                bests[i] = (ConfigEntry<int>)AccessTools.Method(plugin, "PersonalBestTimeMs").Invoke(null, new[] { course.GetValue() });
                ghostFiles[i] = (string)AccessTools.Method(plugin, "GhostPath").Invoke(null, new[] { course.GetValue() });
                listed[i] = recordsText.Contains("\n" + bests[i].Definition.Key + " = ");
                savedBests[i] = bests[i].Value;
                if (System.IO.File.Exists(ghostFiles[i]))
                    savedGhosts[i] = System.IO.File.ReadAllBytes(ghostFiles[i]);
            }
            difficulty.BoxedValue = System.Enum.Parse(difficulty.SettingType, "Normal");

            var h = new Harmony(Id);
            var type = typeof(Scourt.Utility.InputUtility);
            var arg = new System.Type[] { typeof(KeyCode) };
            h.Patch(type.GetMethod("GetKeyDown", arg), null, new HarmonyMethod(typeof(DifficultyCheck).GetMethod("Down")));
            h.Patch(type.GetMethod("GetKey", arg), null, new HarmonyMethod(typeof(DifficultyCheck).GetMethod("Hold")));
            UnityEngine.Time.captureDeltaTime = Step;

            yield return StandAtStart(p, start);
            Check(entry.Field<bool>("promptVisible").Value, "スタート地点でコース全体図が出る");
            yield return CheckGuide(followShown);
            p.SetPos(start + Vector3.back * 5f);
            for (int i = 0; i < 60 && GuideShown; i++) yield return null;
            Check(!entry.Field<bool>("promptVisible").Value && !GuideShown, "スタート地点から離れるとキーガイドが消える");
            yield return StandAtStart(p, start);
            var steps = new[] { (KeyCode.RightArrow, "Hard"), (KeyCode.RightArrow, "Hard"), (KeyCode.LeftArrow, "Normal"), (KeyCode.LeftArrow, "Easy") };
            foreach (var step in steps)
            {
                string before = Selected;
                yield return Press(step.Item1, true);
                Check(Selected == step.Item2, $"{before} で {step.Item1} を押すと {Selected}");
            }
            string cfg = System.IO.File.ReadAllText(difficulty.ConfigFile.ConfigFilePath);
            Check(cfg.Contains("\nDifficulty = Easy"), "選んだ難易度を cfg に保存");
            yield return Press(KeyCode.LeftArrow, true);
            Check(Selected == "Easy", "Easy で LeftArrow を押しても Easy のまま");

            for (int i = 0; i < Names.Length; i++)
                bests[i].Value = UnbeatableBestMs[i];
            for (int i = 0; i < Names.Length; i++)
            {
                if (i > 0)
                    yield return Press(KeyCode.RightArrow, true);
                yield return null;
                var shown = entry.Field("preview").Field("best").GetValue<ConfigEntry<int>>();
                Check(Selected == Names[i] && shown != null && shown.Value == UnbeatableBestMs[i],
                    $"{Names[i]} のコース全体図に {Names[i]} の自己ベスト {(shown == null ? 0 : shown.Value)} ms");
            }
            yield return Press(KeyCode.LeftArrow, true);
            yield return Press(KeyCode.LeftArrow, true);

            for (int level = 0; level < Names.Length; level++)
            {
                if (level > 0)
                {
                    yield return StandAtStart(p, start);
                    yield return Press(KeyCode.RightArrow, true);
                }
                Check(Selected == Names[level], $"{Names[level]} を選んでスタート");
                yield return StartRace(p, level);
                if (race == null)
                    yield break;
                if (level < Names.Length - 1)
                {
                    StopRace();
                    yield return null;
                    Check(Mathf.Abs(RideTopKmh - 144f) < .01f, $"{Names[level]} のレースを中止するとフィールドの最高速 {RideTopKmh:F1} km/h");
                }
            }

            int opponents = race.Field("opponents").Property<int>("Count").Value;
            if (opponents == 0)
            {
                Result += "失敗 レースを開始できない（非同行のメインメイドが必要）\n";
                yield break;
            }
            yield return DriveHard(p);
            yield return Finish(p);
            Check(Phase == "Result" && race.Field<int>("finishMs").Value > 0, $"難しいで完走 {race.Field<int>("finishMs").Value} ms");
            var standings = race.Field("standings").GetValue<System.Collections.IList>();
            int finished = 0;
            if (standings != null)
                foreach (var rival in standings)
                {
                    float time = Traverse.Create(rival).Field<float>("Finish").Value;
                    if (time > 0f && !float.IsInfinity(time))
                        finished++;
                }
            Check(standings != null && standings.Count == opponents && finished == opponents,
                $"難しいで対戦メイド {finished}/{opponents} 人が完走");
            yield return null;
            Check(Mathf.Abs(RideTopKmh - 144f) < .01f && RideKmh <= 144.01f,
                $"ゴール後はフィールドの最高速 {RideTopKmh:F1} km/h（現在 {RideKmh:F1} km/h）");
            Check(bests[2].Value == UnbeatableBestMs[2], "記録に届かない完走では自己ベストを変えない");
            Result += "完了";
        }
        finally
        {
            Harmony.UnpatchID(Id);
            press = KeyCode.None;
            held.Clear();
            UnityEngine.Time.captureDeltaTime = dt;
            GameMain.GameManager.gameUI.showRomancePoints.IconShow(followShown);
            StopRace();
            if (jump != null && Ride.GetValue() != null)
                AccessTools.Method(jump.GetType(), "Dismount").Invoke(jump, null);
            for (int i = 0; i < Names.Length; i++)
            {
                if (bests[i] == null)
                    continue;
                if (listed[i])
                    bests[i].Value = savedBests[i];
                else
                    records.Remove(bests[i].Definition);
                if (savedGhosts[i] != null)
                    System.IO.File.WriteAllBytes(ghostFiles[i], savedGhosts[i]);
                else if (System.IO.File.Exists(ghostFiles[i]))
                    System.IO.File.Delete(ghostFiles[i]);
            }
            records.Save();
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
