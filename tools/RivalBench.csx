using System.Collections.Generic;
using HarmonyLib;

public static class RivalBench
{
    private const string Id = "FieldJump.RivalBench";
    private const int TickRate = 120;
    private static readonly Dictionary<int, int> recovers = new Dictionary<int, int>();
    private static readonly Dictionary<int, int> wallHits = new Dictionary<int, int>();
    private static readonly Dictionary<int, float> avoid = new Dictionary<int, float>();
    private static readonly Dictionary<int, List<float>> speeds = new Dictionary<int, List<float>>();

    public static void RecoverPrefix(object __instance)
    {
        int c = Traverse.Create(__instance).Field<int>("ColorIndex").Value;
        recovers[c] = (recovers.TryGetValue(c, out var n) ? n : 0) + 1;
    }

    public static void StepPostfix(object __instance)
    {
        var t = Traverse.Create(__instance);
        int c = t.Field<int>("ColorIndex").Value;
        if (!speeds.TryGetValue(c, out var list))
            speeds[c] = list = new List<float>();
        list.Add(t.Field("Motion").Field<float>("Speed").Value);
        float time = t.Field<float>("avoidTime").Value;
        if (time > (avoid.TryGetValue(c, out var before) ? before : 0f))
            wallHits[c] = (wallHits.TryGetValue(c, out var n) ? n : 0) + 1;
        avoid[c] = time;
    }

    private static object LoadCourse(string id)
    {
        foreach (var entry in (System.Collections.IEnumerable)AccessTools.Field(
            AccessTools.TypeByName("CRC3D3.FieldJump.RaceEntry"), "entries").GetValue(null))
            if (Traverse.Create(entry).Field("course").Property<string>("Id").Value == id)
            {
                var course = AccessTools.Method(entry.GetType(), "Reload").Invoke(entry, null);
                if (course != null)
                    return course;
            }
        throw new System.InvalidOperationException(id + " のコースを読み込めませんでした。");
    }

    public static string Measure(string level, string courseId = "Fountain16")
    {
        var course = LoadCourse(courseId);
        recovers.Clear();
        wallHits.Clear();
        avoid.Clear();
        speeds.Clear();
        var plugin = AccessTools.TypeByName("CRC3D3.FieldJump.Plugin");
        var difficulty = Traverse.Create(plugin).Field("raceDifficulty").GetValue<BepInEx.Configuration.ConfigEntryBase>();
        difficulty.BoxedValue = System.Enum.Parse(difficulty.SettingType, level);
        var p = CrcMove.Controller.PlayerMoveController.Instance;
        var jump = p.GetComponent("Jump");
        AccessTools.Method(jump.GetType(), "StartRace").Invoke(jump, new object[] { p, course });
        var race = Traverse.Create(jump).Property("Race").GetValue();
        var raceType = race.GetType();
        var opponents = (System.Collections.IList)Traverse.Create(race).Field("opponents").GetValue();
        var type = opponents.GetType().GetGenericArguments()[0];
        var copies = (System.Collections.IList)System.Activator.CreateInstance(typeof(List<>).MakeGenericType(type));
        foreach (var o in opponents)
        {
            var copy = AccessTools.Method(type, "CopyForPrediction").Invoke(o, null);
            AccessTools.Method(type, "Launch").Invoke(copy, null);
            copies.Add(copy);
        }
        var h = new Harmony(Id);
        h.Patch(AccessTools.Method(type, "Recover"), new HarmonyMethod(typeof(RivalBench).GetMethod("RecoverPrefix")));
        h.Patch(AccessTools.Method(type, "Step"), null, new HarmonyMethod(typeof(RivalBench).GetMethod("StepPostfix")));
        try
        {
            AccessTools.Method(raceType, "Simulate").Invoke(race, new object[] { TickRate * 600, copies });
        }
        finally
        {
            Harmony.UnpatchID(Id);
            AccessTools.Method(raceType, "StopRace").Invoke(race, null);
        }

        float top = Traverse.Create(plugin).Property<float>("RaceTopSpeed").Value;
        var sb = new System.Text.StringBuilder($"{courseId} {level} {top * 3.6f:F0} km/h\n");
        foreach (var o in copies)
        {
            var t = Traverse.Create(o);
            int c = t.Field<int>("ColorIndex").Value;
            float finish = t.Field<float>("Finish").Value;
            var list = speeds.TryGetValue(c, out var l) ? l : new List<float>();
            int end = finish > 0f ? System.Math.Min(list.Count, (int)(finish * TickRate)) : list.Count;
            float sum = 0f, slow = 0f;
            for (int i = 0; i < end; i++)
            {
                sum += list[i];
                if (list[i] < top * .6f)
                    slow++;
            }
            sb.AppendLine($"  rival{c} finish={(finish > 0f ? finish.ToString("F3") + "s" : "未完走")} " +
                $"recover={(recovers.TryGetValue(c, out var r) ? r : 0)} wall={(wallHits.TryGetValue(c, out var w) ? w : 0)} " +
                $"mean={(end > 0 ? sum / end * 3.6f : 0f):F0}km/h slow<60%={(end > 0 ? slow / end * 100f : 0f):F0}%");
        }
        return sb.ToString();
    }

    public static string Run(string courseId = "Fountain16")
    {
        var plugin = AccessTools.TypeByName("CRC3D3.FieldJump.Plugin");
        var difficulty = Traverse.Create(plugin).Field("raceDifficulty").GetValue<BepInEx.Configuration.ConfigEntryBase>();
        var original = difficulty.BoxedValue;
        try
        {
            return Measure("Easy", courseId) + Measure("Normal", courseId) + Measure("Hard", courseId);
        }
        finally
        {
            difficulty.BoxedValue = original;
        }
    }
}
