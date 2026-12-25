using System.Collections.Generic;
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
    private static bool forward, shift;
    private static float forwardFrom;
    private static Component jump;
    private static object course;
    private static float startSpeed, distance, wheelTurn, crouch;
    private static readonly List<float[]> rivals = new List<float[]>();
    private static int slipFrames, quietFrames;

    public static void Hold(KeyCode __0, ref bool __result)
    {
        if ((__0 == KeyCode.W && forward) || (__0 == KeyCode.LeftShift && shift))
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

    private static System.Collections.IEnumerator Launch(PlayerMoveController p, params float[] shiftToggleSeconds)
    {
        AccessTools.Method(jump.GetType(), "StartRace").Invoke(jump, new object[] { p, course });
        if (Race.Field("phase").GetValue().ToString() == "Briefing")
            Race.Method("StartCountdown").GetValue();
        var origin = p.transform.position;
        startSpeed = -1f;
        wheelTurn = crouch = 0f;
        slipFrames = quietFrames = 0;
        int startFrame = 0;
        var scooter = p.transform.Find("Scooter");
        var rear = scooter.Cast<Transform>().First(t => t.name == "Wheel");
        var front = scooter.Find("Steering/Wheel");
        var sounds = scooter.GetComponents<AudioSource>();
        var wheel = rear.localRotation;
        var still = front.localRotation;
        var hips = p.maid.body0.m_trBones.GetComponentsInChildren<Transform>(true).First(t => t.name == "Bip01");
        float standing = 0f;
        var opponents = ((System.Collections.IEnumerable)Race.Field("opponents").GetValue()).Cast<object>()
            .Select(o => Traverse.Create(o)).ToArray();
        var grid = opponents.Select(o => o.Field<Vector3>("Position").Value).ToArray();
        for (int frame = 1; frame < 60 * 8; frame++)
        {
            float time = frame * Step;
            forward = time >= forwardFrom;
            shift = startFrame == 0 ? shiftToggleSeconds.Count(t => t <= time) % 2 == 1 : !GameMain.ConfigManager.game.DefaultMoveRun;
            yield return null;
            yield return new WaitForEndOfFrame();
            string phase = Race.Field("phase").GetValue()?.ToString();
            if (phase == "Countdown" && Vector3.Distance(p.transform.position, origin) > .05f)
                Check(false, "カウントダウン中に動いた");
            if (phase == "Countdown")
            {
                wheelTurn += Quaternion.Angle(wheel, rear.localRotation);
                wheel = rear.localRotation;
                if (Quaternion.Angle(still, front.localRotation) > .1f)
                    Check(false, "前輪まで回った");
                float height = hips.position.y - scooter.position.y;
                if (frame == 20)
                    standing = height;
                if (frame == 170)
                    crouch = standing - height;
                if (scooter.localEulerAngles.z > .1f && scooter.localEulerAngles.z < 359.9f)
                    Check(false, "車体が揺れた");
                if (opponents.Where((o, i) => Vector3.Distance(o.Field<Vector3>("Position").Value, grid[i]) > .01f).Any())
                    Check(false, "カウントダウン中に対戦メイドが動いた");
                bool slipping = sounds.Any(a => a.isPlaying && a.clip.name == "Scrape" && a.volume > .1f);
                if (slipping)
                    slipFrames++;
                else
                    quietFrames++;
                if (ShotPath != "" && frame == 120)
                    ScreenCapture.CaptureScreenshot(ShotPath.Replace(".png", "-spin.png"));
            }
            if (phase != "Racing")
                continue;
            if (startFrame == 0)
            {
                startFrame = frame;
                startSpeed = Traverse.Create(jump).Property("Ride").Property<float>("SignedSpeed").Value;
                if (Mathf.Abs(time - StartAt) > .05f)
                    Check(false, $"カウントダウンの長さが {time:F2} 秒");
            }
            if (frame == startFrame + 30)
                rivals.Add(opponents.Select((o, i) => Vector3.Distance(o.Field<Vector3>("Position").Value, grid[i])).ToArray());
            if (ShotPath != "" && frame == startFrame + 20)
                ScreenCapture.CaptureScreenshot(ShotPath);
            if (frame >= startFrame + Mathf.RoundToInt(RunSeconds / Step))
                break;
        }
        var moved = p.transform.position - origin;
        moved.y = 0f;
        distance = moved.magnitude;
        forward = shift = false;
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
        rivals.Clear();
        try
        {
            var h = new Harmony(Id);
            h.Patch(typeof(Scourt.Utility.InputUtility).GetMethod("GetKey", new[] { typeof(KeyCode) }), null,
                new HarmonyMethod(typeof(StartDashCheck).GetMethod("Hold")));
            UnityEngine.Time.captureDeltaTime = Step;
            yield return null;

            yield return Launch(p);
            float normal = distance;
            Check(startSpeed == 0f && normal > 5f, $"Shift を押さなければ通常の発進（{startSpeed:F2} m/s、2 秒で {normal:F1} m）");
            Check(wheelTurn < 1f && Mathf.Abs(crouch) < .03f && slipFrames == 0,
                $"Shift を押さなければ空回りしない（後輪 {wheelTurn:F0} 度、腰の沈み {crouch * 100f:F1} cm、滑り音 {slipFrames} フレーム）");
            yield return Launch(p, .5f);
            Check(startSpeed == 0f && Mathf.Abs(distance - normal) < 1f, $"「3」から押しっぱなしは通常の発進（{startSpeed:F2} m/s、{distance:F1} m）");
            Check(wheelTurn > 1000f && crouch > .04f && crouch < .1f && slipFrames > 100 && quietFrames > 20,
                $"押している間だけ空回り（後輪 {wheelTurn:F0} 度、腰の沈み {crouch * 100f:F1} cm、滑り音 {slipFrames}・無音 {quietFrames} フレーム）");
            yield return Launch(p, 1.5f, 2.5f);
            Check(startSpeed == 0f && Mathf.Abs(distance - normal) < 1f, $"発進前に離すと発動しない（{startSpeed:F2} m/s、{distance:F1} m）");
            Check(slipFrames > 40 && slipFrames < 80, $"離すと滑り音が止まる（{slipFrames} フレーム）");

            var cases = new[] { (Press: 2.9f, Speed: 5.75f), (Press: 2f, Speed: 12.5f), (Press: 1.1f, Speed: 19.25f) };
            float before = normal;
            foreach (var c in cases)
            {
                ShotPath = c.Press == 1.1f ? shot : "";
                yield return Launch(p, c.Press);
                Check(Mathf.Abs(startSpeed - c.Speed) < .3f && distance > before + 5f,
                    $"{c.Press:F1} 秒で押すと初速 {startSpeed:F2} m/s（期待 {c.Speed}）、2 秒で {distance:F1} m");
                before = distance;
            }
            ShotPath = "";
            forwardFrom = 2f;
            yield return Launch(p, .5f);
            Check(Mathf.Abs(startSpeed - 12.5f) < .3f, $"Shift を先に押し、2.0 秒で W を足すと発動（{startSpeed:F2} m/s）");
            forwardFrom = float.PositiveInfinity;
            yield return Launch(p, 1.1f);
            Check(startSpeed == 0f && distance < .1f && wheelTurn < 1f && slipFrames == 0,
                $"Shift だけでは空回りも発動もしない（{startSpeed:F2} m/s、{distance:F2} m、滑り音 {slipFrames} フレーム）");
            forwardFrom = 0f;
            yield return Launch(p, .5f, .8f, 2f);
            Check(Mathf.Abs(startSpeed - 12.5f) < .3f, $"早押しを離して押し直すと発動（{startSpeed:F2} m/s）");
            yield return Launch(p, .5f);
            Check(startSpeed == 0f && Mathf.Abs(distance - normal) < 1f, $"前のレースの発動を持ち越さない（{startSpeed:F2} m/s）");
            var launches = rivals.SelectMany(r => r).ToArray();
            Check(launches.Length > 0 && launches.All(d => d > 7.1f && d < 11.7f),
                $"対戦メイドが初速 45～72 km/h で飛び出す（0.5 秒で {launches.Min():F1}～{launches.Max():F1} m、期待 7.5～11.3）");
            Check(Enumerable.Range(0, rivals[0].Length).All(i => rivals.Max(r => r[i]) - rivals.Min(r => r[i]) > .5f),
                "対戦メイドの飛び出しがレースごとに変わる " + string.Join(" / ", rivals.Select(r => string.Join("、", r.Select(d => d.ToString("F1"))))));
            Result += "完了";
        }
        finally
        {
            Harmony.UnpatchID(Id);
            forward = shift = false;
            forwardFrom = 0f;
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
