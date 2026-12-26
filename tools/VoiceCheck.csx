using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using CrcMove.Controller;
using HarmonyLib;
using UnityEngine;

public static class VoiceCheck
{
    private const string Id = "FieldJump.VoiceCheck";
    private const float Brake = 24f;
    private const float CornerMargin = .8f;
    private const float IntoWallYaw = 70f;
    private const int UnbeatableBestMs = 1;
    private const float Audible = .01f;
    public static string Result = "";
    public static readonly List<string> Log = new List<string>();
    private static readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
    private static readonly HashSet<string> spoken = new HashSet<string>();
    private static readonly List<float> starts = new List<float>();
    private static Traverse race;
    private static string scene;
    private static Maid speaker;
    private static readonly HashSet<string> called = new HashSet<string>();
    private static readonly float[] output = new float[1024];
    private static bool foreign, speaking, interrupted;

    public static void Hold(KeyCode __0, ref bool __result)
    {
        if (held.Contains(__0))
            __result = true;
    }

    public static void Say(object[] __args)
    {
        scene = __args[1].ToString();
        called.Add(scene);
        var source = GameMain.SoundManager.voicePlayer.GetPlayer((Maid)__args[0]).source;
        if (source.isPlaying)
            source.GetOutputData(output, 0);
        speaking = source.isPlaying && output.Max(Mathf.Abs) > Audible;
    }

    public static void Said() => scene = null;

    public static void Play(Maid maid, string fileName, bool __result)
    {
        if (scene == null)
            return;
        foreign |= speaker != null && maid != speaker;
        spoken.Add(scene);
        interrupted |= speaking && scene != "Recover" && scene != "Win" && scene != "Lose";
        starts.Add(Time.time);
        float length = GameMain.SoundManager.voicePlayer.GetSourceLength(maid);
        string when = race == null ? "Countdown" : $"{Phase} {race.Field<float>("elapsed").Value:F1} s";
        Log.Add($"{when}  {scene} {fileName} {length:F1} s 再生={__result}");
    }

    private static string Phase => race.Field("phase").GetValue().ToString();

    private static void Check(bool ok, string action) => Result += (ok ? "成功 " : "失敗 ") + action + "\n";

    private static System.Collections.IEnumerator Lap(PlayerMoveController p, Vector3[] path, bool faulty, int[] gates)
    {
        bool skipped = gates == null;
        var ride = Traverse.Create(Traverse.Create(p.GetComponent("Jump")).Property("Ride").GetValue());
        var corner = AccessTools.Method(AccessTools.TypeByName("CRC3D3.FieldJump.RideMotion"), "CornerSpeed");
        var limits = new float[path.Length];
        for (int i = 1; i < path.Length - 1; i++)
            limits[i] = CornerMargin * (float)corner.Invoke(null, new object[] { path[i - 1], path[i], path[i + 1] });
        limits[path.Length - 1] = float.PositiveInfinity;
        int next = 1;
        bool recovered = false, crashed = false;
        float stuck = 0f;
        for (float time = 0f; time < 240f && Phase == "Racing"; time += Time.deltaTime)
        {
            var here = p.transform.position;
            int last = race.Field<int>("last").Value;
            if (next > race.Field<int>("target").Value || next <= last)
                next = last + 1;
            float speed = Mathf.Abs(ride.Property<float>("SignedSpeed").Value);
            while (next < race.Field<int>("target").Value &&
                Vector3.ProjectOnPlane(path[next] - here, Vector3.up).magnitude < Mathf.Max(3f, speed * .3f))
                next++;
            if (faulty && !recovered && time > 20f)
            {
                recovered = true;
                race.Method("Recover").GetValue();
                yield return null;
                continue;
            }
            stuck = speed < 2f ? stuck + Time.deltaTime : 0f;
            if (stuck > 2f)
            {
                stuck = 0f;
                race.Method("Recover").GetValue();
                yield return null;
                continue;
            }
            if (!skipped && time > 40f)
            {
                skipped = true;
                int from = gates.Length - 3;
                race.Field("last").SetValue(gates[from]);
                race.Field("target").SetValue(gates[from + 1]);
                race.Field("passed").SetValue(from + 1);
                race.Method("Place").GetValue();
                yield return null;
                continue;
            }
            bool brake = false;
            float room = Vector3.ProjectOnPlane(path[next] - here, Vector3.up).magnitude;
            for (int i = next; i < path.Length - 1 && room < 60f; room += Vector3.Distance(path[i], path[++i]))
                brake |= speed * speed > limits[i] * limits[i] + 2f * Brake * Mathf.Max(0f, room - speed * .3f);
            held.Clear();
            held.Add(brake ? KeyCode.S : KeyCode.W);
            if (!GameMain.ConfigManager.game.DefaultMoveRun)
                held.Add(KeyCode.LeftShift);
            var aim = path[next] - here;
            float yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            if (faulty && recovered && !crashed && time > 32f)
            {
                yaw += IntoWallYaw;
                crashed = time > 35f;
            }
            p.Camera.aroundAngle = new Vector2(yaw, 12f);
            yield return new WaitForEndOfFrame();
        }
        held.Clear();
    }

    public static System.Collections.IEnumerator Run(bool withPassenger = true, bool faulty = true, bool wholeLap = false)
    {
        Result = "";
        Log.Clear();
        spoken.Clear();
        starts.Clear();
        called.Clear();
        foreign = interrupted = false;
        race = null;
        var p = PlayerMoveController.Instance;
        var jump = p == null ? null : p.GetComponent("Jump");
        if (jump == null || !p.inputEnabled || p.IsHoldingNow || !p.IsFieldCameraMode ||
            Traverse.Create(jump).Property("Ride").GetValue() != null || !Traverse.Create(jump).Property<bool>("CanStartRace").Value)
        {
            Result = "フィールドの三人称視点で、キックボードを降りて手を離してください。";
            yield break;
        }
        var plugin = AccessTools.TypeByName("CRC3D3.FieldJump.Plugin");
        var entry = ((System.Collections.IEnumerable)AccessTools.Field(
            AccessTools.TypeByName("CRC3D3.FieldJump.RaceEntry"), "entries").GetValue(null)).Cast<object>()
            .First(e => Traverse.Create(e).Field("course").Property<string>("Id").Value == "Fountain16");
        var course = AccessTools.Method(entry.GetType(), "Reload").Invoke(entry, null);
        var path = ((System.Array)Traverse.Create(course).Property("Route").GetValue()).Cast<object>()
            .Select(r => Traverse.Create(r).Property<Vector3>("At").Value).ToArray();
        var points = (System.Array)Traverse.Create(course).Property("Route").GetValue();
        var gates = Enumerable.Range(0, points.Length)
            .Where(i => Traverse.Create(points.GetValue(i)).Property<bool>("Gate").Value).ToArray();
        var records = Traverse.Create(plugin).Field("records").GetValue<ConfigFile>();
        var difficulty = Traverse.Create(plugin).Field("raceDifficulty").GetValue<ConfigEntryBase>();
        var original = difficulty.BoxedValue;
        var origin = p.transform.position;
        var rotation = p.transform.rotation;
        var angle = p.Camera.aroundAngle;
        difficulty.BoxedValue = System.Enum.Parse(difficulty.SettingType, "Easy");
        string recordsText = System.IO.File.Exists(records.ConfigFilePath) ? System.IO.File.ReadAllText(records.ConfigFilePath) : "";
        var best = (ConfigEntry<int>)AccessTools.Method(plugin, "PersonalBestTimeMs").Invoke(null, new[] { course });
        bool listed = recordsText.Contains("\n" + best.Definition.Key + " = ");
        int savedBest = best.Value;
        var h = new Harmony(Id);
        try
        {
            best.Value = UnbeatableBestMs;
            h.Patch(AccessTools.Method(typeof(Scourt.Utility.InputUtility), "GetKey", new[] { typeof(KeyCode) }), null,
                new HarmonyMethod(typeof(VoiceCheck).GetMethod("Hold")));
            h.Patch(AccessTools.Method(AccessTools.TypeByName("CRC3D3.FieldJump.RaceVoice"), "Say"),
                new HarmonyMethod(typeof(VoiceCheck).GetMethod("Say")), new HarmonyMethod(typeof(VoiceCheck).GetMethod("Said")));
            h.Patch(AccessTools.Method(typeof(WfSystem.Sound.SoundPlayerCharacterVoice), "Play",
                new[] { typeof(Maid), typeof(string) }), null, new HarmonyMethod(typeof(VoiceCheck).GetMethod("Play")));
            AccessTools.Method(jump.GetType(), "StartRace").Invoke(jump, new object[] { p, course });
            race = Traverse.Create(Traverse.Create(jump).Property("Race").GetValue());
            var ride = Traverse.Create(Traverse.Create(jump).Property("Ride").GetValue());
            if (Phase == "Briefing")
                race.Method("StartCountdown").GetValue();
            var passenger = ride.Property("Passenger").GetValue<ChaserMoveController>();
            speaker = passenger == null ? null : passenger.maid;
            if (!withPassenger && passenger != null)
                ride.Method("DropPassenger").GetValue();
            while (Phase == "Countdown")
                yield return null;
            yield return Lap(p, path, faulty, wholeLap ? null : gates);
            Check(Phase == "Result" && race.Field<int>("finishMs").Value > 0,
                $"完走 {race.Field<int>("finishMs").Value / 1000f:F1} 秒、{race.Field<int>("place").Value} 位");
            yield return new WaitForSeconds(1f);
            var gaps = starts.Zip(starts.Skip(1), (a, b) => b - a).ToArray();
            if (withPassenger)
            {
                Check(speaker != null, "同行メイドが後席に乗る");
                Check(Log.Count > 0 && Log[0].StartsWith("Racing 0.0 s  Start"), "カウントダウンが終わった瞬間にしゃべる");
                Check(called.Contains("Jump"), "ジャンプで声を出そうとする");
                Check(spoken.Contains(race.Field<int>("place").Value == 1 ? "Win" : "Lose"), "順位に合う声がゴールで出る");
                Check(!foreign, "声の主は後席の同行メイドだけ");
                Check(!interrupted, "復帰とゴール以外は、しゃべっている途中の声を切らない");
                if (faulty)
                {
                    Check(spoken.Contains("Recover"), "ゲートへの復帰でしゃべる");
                    Check(called.Contains("Bump"), "衝突で声を出そうとする");
                }
                Result += $"発話 {starts.Count} 回、間隔 最短 {gaps.DefaultIfEmpty().Min():F1} 秒 平均 {gaps.DefaultIfEmpty().Average():F1} 秒\n";
            }
            else
                Check(starts.Count == 0, "同行メイドが乗っていなければ無言");
            Result += string.Join("\n", Log);
        }
        finally
        {
            held.Clear();
            Harmony.UnpatchID(Id);
            AccessTools.Method(jump.GetType(), "Dismount").Invoke(jump, null);
            if (listed)
                best.Value = savedBest;
            else
                records.Remove(best.Definition);
            records.Save();
            difficulty.BoxedValue = original;
            p.StopMovementImmediately();
            p.SetPos(origin);
            p.SetRotation(rotation);
            p.Camera.aroundAngle = angle;
        }
    }
}
