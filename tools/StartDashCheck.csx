using System.Linq;
using UnityEngine;
using CrcMove.Controller;
using HarmonyLib;

public static class StartDashCheck
{
    private const string Id = "FieldJump.StartDashCheck";
    private const float Step = 1f / 60f;
    private const float StartAt = 3f;
    private const float RunSeconds = 2f;
    public static string Result = "";
    public static string ShotPath = "";
    private static bool forward, dash;
    private static Component jump;
    private static object course;
    private static float startSpeed, distance;

    public static void Hold(KeyCode __0, ref bool __result)
    {
        if ((__0 == KeyCode.W && forward) || (__0 == KeyCode.LeftShift && dash))
            __result = true;
    }

    private static void Check(bool ok, string action)
    {
        Result += (ok ? "成功 " : "失敗 ") + action + "\n";
    }

    private static Traverse Race => Traverse.Create(Traverse.Create(jump).Property("Race").GetValue());

    private static void StopRace()
    {
        if (Race.GetValue() is Component current && current != null)
            AccessTools.Method(current.GetType(), "StopRace").Invoke(current, null);
        if (Traverse.Create(jump).Property("Ride").GetValue() != null)
            AccessTools.Method(jump.GetType(), "Dismount").Invoke(jump, null);
    }

    private static System.Collections.IEnumerator Launch(PlayerMoveController p, params float[] wToggleSeconds)
    {
        AccessTools.Method(jump.GetType(), "StartRace").Invoke(jump, new object[] { p, course });
        if (Race.Field("phase").GetValue().ToString() == "Briefing")
            Race.Method("StartCountdown").GetValue();
        var origin = p.transform.position;
        startSpeed = -1f;
        int startFrame = 0;
        for (int frame = 1; frame < 60 * 8; frame++)
        {
            float time = frame * Step;
            forward = wToggleSeconds.Count(t => t <= time) % 2 == 1;
            yield return null;
            yield return new WaitForEndOfFrame();
            string phase = Race.Field("phase").GetValue()?.ToString();
            if (phase == "Countdown" && Vector3.Distance(p.transform.position, origin) > .05f)
                Check(false, "カウントダウン中に動いた");
            if (phase != "Racing")
                continue;
            if (startFrame == 0)
            {
                startFrame = frame;
                startSpeed = Traverse.Create(jump).Property("Ride").Property<float>("SignedSpeed").Value;
                if (Mathf.Abs(time - StartAt) > .05f)
                    Check(false, $"カウントダウンの長さが {time:F2} 秒");
            }
            if (ShotPath != "" && frame == startFrame + 20)
                ScreenCapture.CaptureScreenshot(ShotPath);
            if (frame >= startFrame + Mathf.RoundToInt(RunSeconds / Step))
                break;
        }
        var moved = p.transform.position - origin;
        moved.y = 0f;
        distance = moved.magnitude;
        forward = false;
        StopRace();
        yield return null;
    }

    public static System.Collections.IEnumerator Run()
    {
        var p = PlayerMoveController.Instance;
        jump = p == null ? null : p.GetComponent("Jump");
        if (p == null || jump == null || !p.inputEnabled || p.IsHoldingNow || !p.IsFieldCameraMode ||
            Traverse.Create(jump).Property("Ride").GetValue() != null ||
            !Traverse.Create(jump).Property<bool>("CanStartRace").Value)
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
        var origin = p.transform.position;
        var rotation = p.transform.rotation;
        var angle = p.Camera.aroundAngle;
        var dt = UnityEngine.Time.captureDeltaTime;
        string shot = ShotPath;
        ShotPath = "";
        Result = "";
        try
        {
            var h = new Harmony(Id);
            h.Patch(typeof(Scourt.Utility.InputUtility).GetMethod("GetKey", new[] { typeof(KeyCode) }), null,
                new HarmonyMethod(typeof(StartDashCheck).GetMethod("Hold")));
            dash = !GameMain.ConfigManager.game.DefaultMoveRun;
            UnityEngine.Time.captureDeltaTime = Step;

            yield return Launch(p);
            Check(startSpeed == 0f && distance < .1f, $"W を押さないと発進しない（{startSpeed:F2} m/s、{distance:F2} m）");
            yield return Launch(p, .5f);
            float normal = distance;
            Check(startSpeed == 0f && normal > 10f, $"「3」から押しっぱなしは通常の発進（{startSpeed:F2} m/s、2 秒で {normal:F1} m）");
            yield return Launch(p, 1.9f);
            Check(startSpeed == 0f && Mathf.Abs(distance - normal) < 1f, $"「2」で押すと通常の発進（{startSpeed:F2} m/s、{distance:F1} m）");
            yield return Launch(p, 2.5f, 2.8f);
            Check(startSpeed == 0f && distance < .1f, $"発進前に離すと発動しない（{startSpeed:F2} m/s、{distance:F2} m）");
            yield return Launch(p, 3.2f);
            Check(startSpeed == 0f && distance < normal, $"スタートの後に押すと発動しない（{startSpeed:F2} m/s、{distance:F1} m）");

            var cases = new[] { (Press: 2.1f, Speed: 6.5f), (Press: 2.5f, Speed: 12.5f), (Press: 2.9f, Speed: 18.5f) };
            float before = normal;
            foreach (var c in cases)
            {
                ShotPath = c.Press == 2.9f ? shot : "";
                yield return Launch(p, c.Press);
                Check(Mathf.Abs(startSpeed - c.Speed) < .6f && distance > before + 5f,
                    $"「1」の {c.Press:F1} 秒で押すと初速 {startSpeed:F2} m/s（期待 {c.Speed}）、2 秒で {distance:F1} m");
                before = distance;
            }
            ShotPath = "";
            yield return Launch(p, .5f, 1.5f, 2.5f);
            Check(Mathf.Abs(startSpeed - 12.5f) < .6f, $"早押しを離して「1」で押し直すと発動（{startSpeed:F2} m/s）");
            yield return Launch(p, .5f);
            Check(startSpeed == 0f && Mathf.Abs(distance - normal) < 1f, $"前のレースの発動を持ち越さない（{startSpeed:F2} m/s）");
            Result += "完了";
        }
        finally
        {
            Harmony.UnpatchID(Id);
            forward = dash = false;
            ShotPath = "";
            UnityEngine.Time.captureDeltaTime = dt;
            StopRace();
            p.StopMovementImmediately();
            p.SetPos(origin);
            p.SetRotation(rotation);
            p.Camera.aroundAngle = angle;
        }
    }
}
