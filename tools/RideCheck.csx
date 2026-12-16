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

    private static bool RidingBehind(PlayerMoveController player, ChaserMoveController follower)
    {
        var local = player.transform.InverseTransformPoint(follower.transform.position);
        return Mathf.Abs(local.x) < 0.05f && Mathf.Abs(local.y) < 0.05f &&
            local.z < -0.35f && local.z > -0.8f && Vector3.Angle(player.transform.forward, follower.transform.forward) < 2f;
    }

    private static System.Collections.IEnumerator CheckJump(PlayerMoveController player, int presses,
        int expected, string action, ChaserMoveController follower = null)
    {
        var start = player.transform.position;
        int peaks = 0;
        float previous = 0f;
        bool rising = false;
        press = KeyCode.Space;
        for (int i = 0; i < 240; i++)
        {
            yield return null;
            float height = player.transform.position.y - start.y;
            if (height > 0.5f && height > previous)
                rising = true;
            if (rising && height < previous)
            {
                peaks++;
                if (follower != null)
                    Check(RidingBehind(player, follower), peaks + "段目の頂点で二人乗りを維持");
                rising = false;
                if (peaks < presses)
                    press = KeyCode.Space;
            }
            previous = height;
            if (peaks > 0 && height < 0.02f)
                break;
        }
        for (int i = 0; i < 20; i++) yield return null;
        Check(peaks == expected && Vector3.Distance(player.transform.position, start) < 0.1f,
            action + "（" + peaks + "段）");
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
            if (follower != null)
            {
                press = KeyCode.Q;
                yield return null;
                yield return null;
                Check(RidingBehind(p, follower), "同行メイドが後ろに乗る");
            }
            var forward = p.transform.forward;
            throttle = KeyCode.W;
            for (int i = 0; i < 24; i++) yield return null;
            float moved = Vector3.Dot(p.transform.position - start, forward);
            Check(moved > 0.3f, "前進 " + moved);
            turn = KeyCode.D;
            for (int i = 0; i < 18; i++) yield return null;
            float yaw = Vector3.SignedAngle(forward, p.transform.forward, Vector3.up);
            Check(yaw > 5f && yaw < 60f, "右旋回 " + yaw);
            if (follower != null)
            {
                yield return new WaitForEndOfFrame();
                Check(RidingBehind(p, follower), "旋回中に後ろの位置を保つ");
            }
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
            yield return CheckJump(p, 1, 1, "乗車ジャンプと着地");
            yield return CheckJump(p, 3, 2, "乗車中は二段まで", follower);
            yield return CheckJump(p, 2, 2, "着地後に再び二段ジャンプ");
            if (follower != null)
            {
                press = KeyCode.Q;
                yield return null;
                yield return null;
                Check(!RidingBehind(p, follower) && p.Camera.distance > 3f, "メイドだけ降車");
                press = KeyCode.Q;
                yield return null;
                yield return null;
                Check(RidingBehind(p, follower), "再び二人乗り");
            }
            press = KeyCode.B;
            yield return null;
            yield return null;
            Check(Mathf.Abs(p.Camera.distance - 2f) < 0.01f, "降車時にズームが戻る");
            yield return CheckJump(p, 2, 1, "徒歩では一段まで");
            before = p.transform.position;
            turn = KeyCode.A;
            for (int i = 0; i < 25; i++) yield return null;
            turn = KeyCode.None;
            Check(Vector3.Distance(p.transform.position, before) > 0.1f, "降車後は徒歩で左に移動");
            if (follower != null)
                Check(follower.Target == p && !RidingBehind(p, follower), "主人公の降車で二人乗りを解除");
            press = KeyCode.B;
            yield return null;
            yield return null;
            Check(p.Camera.distance > 3f, "再乗車");
            if (follower != null)
            {
                press = KeyCode.Q;
                yield return null;
                yield return null;
                Check(RidingBehind(p, follower), "ワープ前に二人乗り");
            }
            p.SetPos(start);
            yield return null;
            Check(Mathf.Abs(p.Camera.distance - 2f) < 0.01f, "ワープで降車");
            if (follower != null)
            {
                var from = follower.transform.position;
                throttle = KeyCode.W;
                for (int i = 0; i < 60; i++) yield return null;
                throttle = KeyCode.None;
                Check(follower.Target == p && !RidingBehind(p, follower) &&
                    Vector3.Distance(from, follower.transform.position) > 0.1f, "ワープ後に徒歩で追従を再開");
            }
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
