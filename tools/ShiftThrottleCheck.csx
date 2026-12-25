using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrcMove.Controller;
using HarmonyLib;

public static class ShiftThrottleCheck
{
    private const string Id = "FieldJump.ShiftThrottleCheck";
    private const int RunFrames = 75;
    private static readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
    private static KeyCode press;
    private static float speed, heading;
    public static string Result = "";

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

    private static Traverse Ride(PlayerMoveController p) => Traverse.Create(p.GetComponent("Jump")).Property("Ride");

    private static System.Collections.IEnumerator Run(PlayerMoveController p, Vector3 start, bool riding,
        List<Vector3> path, KeyCode[] first, KeyCode[] then = null)
    {
        held.Clear();
        if (Ride(p).GetValue() != null)
            AccessTools.Method(p.GetComponent("Jump").GetType(), "Dismount").Invoke(p.GetComponent("Jump"), null);
        p.StopMovementImmediately();
        p.SetPos(start);
        p.SetRotation(Quaternion.Euler(0f, 0f, 0f));
        p.Camera.aroundAngle = new Vector2(0f, 5f);
        for (int i = 0; i < 5; i++) yield return null;
        if (riding)
        {
            press = KeyCode.B;
            for (int i = 0; i < 5; i++) yield return null;
            if (Ride(p).GetValue() == null)
                Check(false, "キックボードに乗れない");
        }
        path.Clear();
        for (int i = 0; i < RunFrames; i++)
        {
            held.Clear();
            held.UnionWith(then != null && i >= RunFrames / 2 ? then : first);
            yield return null;
            path.Add(p.transform.position - start);
        }
        speed = riding && Ride(p).GetValue() != null ? Ride(p).Property<float>("SignedSpeed").Value : 0f;
        heading = Mathf.DeltaAngle(0f, p.transform.eulerAngles.y);
        held.Clear();
    }

    private static float Gap(List<Vector3> a, List<Vector3> b) => a.Zip(b, Vector3.Distance).Max();

    public static System.Collections.IEnumerator Run()
    {
        var p = PlayerMoveController.Instance;
        if (p == null || p.GetComponent("Jump") == null || !p.inputEnabled || p.IsHoldingNow || !p.IsFieldCameraMode ||
            Ride(p).GetValue() != null)
        {
            Result = "フィールドの三人称視点で、キックボードを降りて手を離してください。";
            yield break;
        }
        var origin = p.transform.position;
        var rotation = p.transform.rotation;
        var angle = p.Camera.aroundAngle;
        var dt = UnityEngine.Time.captureDeltaTime;
        var game = GameMain.ConfigManager.game;
        bool defaultRun = game.DefaultMoveRun;
        var start = new Vector3(-276f, 0f, -60f);
        const KeyCode W = KeyCode.W, S = KeyCode.S, A = KeyCode.A, D = KeyCode.D, Shift = KeyCode.LeftShift;
        Result = "";
        try
        {
            var h = new Harmony(Id);
            var type = typeof(Scourt.Utility.InputUtility);
            var arg = new[] { typeof(KeyCode) };
            h.Patch(type.GetMethod("GetKeyDown", arg), null, new HarmonyMethod(typeof(ShiftThrottleCheck).GetMethod("Down")));
            h.Patch(type.GetMethod("GetKey", arg), null, new HarmonyMethod(typeof(ShiftThrottleCheck).GetMethod("Hold")));
            UnityEngine.Time.captureDeltaTime = 1f / 60f;
            List<Vector3> with = new List<Vector3>(), without = new List<Vector3>();
            foreach (bool run in new[] { false, true })
            {
                game.DefaultMoveRun = run;
                string mode = run ? "Shift が低速の設定" : "Shift が高速の設定";
                yield return Run(p, start, true, with, new[] { W, Shift });
                float expected = speed;
                yield return Run(p, start, true, without, new[] { Shift });
                Check(with.Last().magnitude > 3f && Gap(with, without) < .1f && Mathf.Abs(speed - expected) < .1f,
                    $"{mode}: Shift だけで W+Shift と同じ走り（{expected:F1} と {speed:F1} m/s、最大のずれ {Gap(with, without):F3} m）");
            }
            game.DefaultMoveRun = false;
            foreach (var side in new[] { A, D })
            {
                float sign = side == A ? -1f : 1f;
                yield return Run(p, start, true, with, new[] { W, Shift, side });
                Check(Mathf.Abs(heading - sign * 45f) < 3f, $"W+Shift+{side} で斜め前を向く（{heading:F0} 度）");
                yield return Run(p, start, true, without, new[] { Shift }, new[] { Shift, side });
                Check(Mathf.Abs(heading - sign * 90f) < 3f && speed > 5f,
                    $"Shift で加速中に {side} を押すと真横を向く（{heading:F0} 度、{speed:F1} m/s）");
            }
            yield return Run(p, start, true, with, new[] { W, Shift }, new[] { S });
            float braked = speed;
            yield return Run(p, start, true, without, new[] { Shift }, new[] { Shift, S });
            Check(braked < 1f && Mathf.Abs(speed - braked) < .1f && Gap(with, without) < .1f,
                $"Shift を押したままでも S で止まる（{speed:F1} m/s）");
            yield return Run(p, start, true, with, new[] { W, Shift }, new KeyCode[0]);
            float coasted = speed;
            yield return Run(p, start, true, without, new[] { Shift }, new KeyCode[0]);
            Check(coasted > .5f && Mathf.Abs(speed - coasted) < .1f, $"Shift を離すと惰性で減速（{speed:F1} m/s）");
            yield return Run(p, start, false, without, new[] { Shift });
            Check(without.Last().magnitude < .05f, $"徒歩では Shift だけで動かない（{without.Last().magnitude:F2} m）");
            Result += "完了";
        }
        finally
        {
            Harmony.UnpatchID(Id);
            held.Clear();
            press = KeyCode.None;
            game.DefaultMoveRun = defaultRun;
            UnityEngine.Time.captureDeltaTime = dt;
            if (Ride(p).GetValue() != null)
                AccessTools.Method(p.GetComponent("Jump").GetType(), "Dismount").Invoke(p.GetComponent("Jump"), null);
            p.StopMovementImmediately();
            p.SetPos(origin);
            p.SetRotation(rotation);
            p.Camera.aroundAngle = angle;
        }
    }
}
