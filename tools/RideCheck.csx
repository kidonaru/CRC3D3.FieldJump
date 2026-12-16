using UnityEngine;
using CrcMove.Controller;
using HarmonyLib;

public static class RideCheck
{
    private const string Id = "FieldJump.RideCheck";
    private static KeyCode press, throttle, turn;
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
        if (__0 != KeyCode.None && (__0 == throttle || __0 == turn))
            __result = true;
    }

    private static void Check(bool ok, string action)
    {
        Result += (ok ? "成功 " : "失敗 ") + action + "\n";
    }

    public static System.Collections.IEnumerator Run()
    {
        var p = PlayerMoveController.Instance;
        if (p == null || !p.inputEnabled || p.IsHoldingNow || p.ChaserList.Count > 1 || !p.IsFieldCameraMode)
        {
            Result = "フィールドの三人称視点で手を離し、同行者を1人以下にしてください。";
            yield break;
        }
        var follower = p.ChaserList.Count == 0 ? null : p.ChaserList[0];
        var origin = p.transform.position;
        var rotation = p.transform.rotation;
        var angle = p.Camera.aroundAngle;
        var distance = p.Camera.distance;
        var companion = follower == null ? Vector3.zero : follower.transform.position;
        var facing = follower == null ? Quaternion.identity : follower.transform.rotation;
        var dt = UnityEngine.Time.captureDeltaTime;
        Result = "";
        try
        {
            var h = new Harmony(Id);
            var type = typeof(Scourt.Utility.InputUtility);
            var arg = new System.Type[] { typeof(KeyCode) };
            h.Patch(type.GetMethod("GetKeyDown", arg), null, new HarmonyMethod(typeof(RideCheck).GetMethod("Down")));
            h.Patch(type.GetMethod("GetKey", arg), null, new HarmonyMethod(typeof(RideCheck).GetMethod("Hold")));
            UnityEngine.Time.captureDeltaTime = 1f / 60f;
            var start = new Vector3(-34.937f, -1f, -121.265f);
            p.SetPos(start);
            if (follower != null)
                follower.SetPos(start + Vector3.left * 2f);
            p.Camera.aroundAngle = new Vector2(29, 5);
            p.Camera.distance = 2f;
            yield return null;
            press = KeyCode.B;
            yield return null;
            yield return null;
            Check(p.Camera.distance > 3f, "乗車時に視点が引く");
            var forward = p.transform.forward;
            throttle = KeyCode.W;
            for (int i = 0; i < 24; i++) yield return null;
            float moved = Vector3.Dot(p.transform.position - start, forward);
            Check(moved > 0.3f, "前進 " + moved);
            turn = KeyCode.D;
            for (int i = 0; i < 18; i++) yield return null;
            float yaw = Vector3.SignedAngle(forward, p.transform.forward, Vector3.up);
            Check(yaw > 5f && yaw < 60f, "右旋回 " + yaw);
            turn = KeyCode.None;
            throttle = KeyCode.S;
            var before = p.transform.position;
            for (int i = 0; i < 20; i++) yield return null;
            Check(Vector3.Dot(p.transform.position - before, forward) > 0f, "制動時に即座に逆走しない");
            before = p.transform.position;
            for (int i = 0; i < 20; i++) yield return null;
            Check(Vector3.Dot(p.transform.position - before, forward) < -0.2f, "後退");
            throttle = KeyCode.None;
            for (int i = 0; i < 40; i++) yield return null;
            before = p.transform.position;
            press = KeyCode.Space;
            float peak = 0f;
            for (int i = 0; i < 120; i++)
            {
                yield return null;
                peak = Mathf.Max(peak, p.transform.position.y - before.y);
            }
            Check(peak > 0.5f && Vector3.Distance(p.transform.position, before) < 0.1f, "乗車ジャンプと着地 " + peak);
            press = KeyCode.B;
            yield return null;
            yield return null;
            Check(Mathf.Abs(p.Camera.distance - 2f) < 0.01f, "降車時にズームが戻る");
            before = p.transform.position;
            turn = KeyCode.A;
            for (int i = 0; i < 25; i++) yield return null;
            turn = KeyCode.None;
            Check(Vector3.Distance(p.transform.position, before) > 0.1f, "降車後は徒歩で左に移動");
            press = KeyCode.B;
            yield return null;
            yield return null;
            Check(p.Camera.distance > 3f, "再乗車");
            p.SetPos(start);
            yield return null;
            Check(Mathf.Abs(p.Camera.distance - 2f) < 0.01f, "ワープで降車");
            Result += "完了";
        }
        finally
        {
            Harmony.UnpatchID(Id);
            throttle = turn = press = KeyCode.None;
            UnityEngine.Time.captureDeltaTime = dt;
            p.StopMovementImmediately();
            p.SetPos(origin);
            p.SetRotation(rotation);
            p.Camera.distance = distance;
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
