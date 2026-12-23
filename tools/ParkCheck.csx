using System.Linq;
using UnityEngine;
using CrcMove.Controller;
using HarmonyLib;

public static class ParkCheck
{
    public static string Result = "";
    private static bool dash, pressJump;

    public static void Hold(KeyCode __0, ref bool __result)
    {
        if (__0 == KeyCode.W || (__0 == KeyCode.LeftShift && GameMain.ConfigManager.game.DefaultMoveRun != dash))
            __result = true;
    }

    public static void Press(KeyCode __0, ref bool __result)
    {
        if (__0 == KeyCode.Space && pressJump)
        {
            __result = true;
            pressJump = false;
        }
    }

    public static System.Collections.IEnumerator Run()
    {
        var player = PlayerMoveController.Instance;
        var jump = player.GetComponent("Jump");
        if (jump == null || Traverse.Create(jump).Property("Ride").GetValue() != null ||
            !Traverse.Create(jump).Property<bool>("CanStartRace").Value)
        {
            Result = "三人称視点でキックボードを降り、停止してください。";
            yield break;
        }
        var entry = ((System.Collections.IEnumerable)AccessTools.Field(
            AccessTools.TypeByName("CRC3D3.FieldJump.RaceEntry"), "entries").GetValue(null)).Cast<object>()
            .FirstOrDefault(e => Traverse.Create(e).Field("course").Property<string>("Id").Value == "Fountain16");
        if (entry == null)
        {
            Result = "Fountain16 のコースがありません。";
            yield break;
        }
        var position = player.transform.position;
        var rotation = player.transform.rotation;
        var angle = player.Camera.aroundAngle;
        var course = AccessTools.Method(entry.GetType(), "Reload").Invoke(entry, null);
        AccessTools.Method(jump.GetType(), "StartRace").Invoke(jump, new object[] { player, course });
        var race = Traverse.Create(jump).Property("Race").GetValue();
        var place = AccessTools.Method(jump.GetType(), "PlaceRider");
        var h = new Harmony("FieldJump.ParkCheck");
        Result = "";
        try
        {
            var state = Traverse.Create(race);
            while (state.Property<bool>("Waiting").Value)
                yield return null;
            if (state.Field("phase").GetValue().ToString() != "Racing")
            {
                Result = "レースを開始できませんでした。";
                yield break;
            }
            var points = (System.Array)Traverse.Create(course).Property("Route").GetValue();
            var gate = AccessTools.Property(points.GetType().GetElementType(), "Gate");
            var gates = Enumerable.Range(0, points.Length).Where(i => (bool)gate.GetValue(points.GetValue(i))).ToArray();
            var entrance = new Vector3(36, 0, -64);
            const int entranceGate = 12;
            var exit = new Vector3(-39, 0, -198);
            System.Action<Vector3, Vector3> startAt = (point, direction) =>
            {
                state.Field("last").SetValue(gates[entranceGate - 1]);
                state.Field("target").SetValue(gates[entranceGate]);
                state.Field("passed").SetValue(entranceGate);
                state.Field("previous").SetValue(point);
                place.Invoke(jump, new object[] { player, point, direction });
            };

            var detour = new Vector3(-96, 0, -80);
            startAt(detour, Vector3.back);
            yield return new WaitForSeconds(1.2f);
            Result += (Vector3.Distance(player.transform.position, detour) < 1f ? "成功 " : "失敗 ") + "ラインから30 m離れても続行\n";

            startAt(new Vector3(70, 2, -100), Vector3.back);
            yield return new WaitForSeconds(1.2f);
            Result += (Vector3.Distance(player.transform.position, entrance) < 1f ? "成功 " : "失敗 ") +
                "公園内でもラインから36 m以上離れるとゲートに復帰\n";

            var type = typeof(Scourt.Utility.InputUtility);
            var arg = new System.Type[] { typeof(KeyCode) };
            h.Patch(type.GetMethod("GetKey", arg), null, new HarmonyMethod(typeof(ParkCheck).GetMethod("Hold")));
            h.Patch(type.GetMethod("GetKeyDown", arg), null, new HarmonyMethod(typeof(ParkCheck).GetMethod("Press")));
            foreach (var line in new[] { "中間ルート", "外回り", "大外回り" })
            {
                var approach = new Vector3(238, 12, -139);
                var path = new System.Collections.Generic.List<Vector3>
                {
                    new Vector3(216, 13, -98),
                    new Vector3(181, 12, -79),
                    new Vector3(143, 10, -68),
                    new Vector3(114, 7, -63.5f),
                    new Vector3(65, 0, -63),
                    entrance,
                    new Vector3(17, 0, line == "大外回り" ? -61.5f : line == "外回り" ? -65 : -69)
                };
                float jumpZ = float.NegativeInfinity;
                if (line == "外回り")
                {
                    jumpZ = -108f;
                    path.Add(new Vector3(-2, 0, -71));
                    path.Add(new Vector3(-18, 0, -80));
                    path.Add(new Vector3(-31, 0, -93));
                    path.Add(new Vector3(-39, -1, -109));
                    path.Add(new Vector3(-43, 0, -145));
                    path.Add(new Vector3(-41, 0, -171));
                }
                else if (line == "中間ルート")
                {
                    jumpZ = -146f;
                    path.Add(new Vector3(3, 0, -79));
                    path.Add(new Vector3(-7, 0, -93));
                    path.Add(new Vector3(-14, -1, -111));
                    path.Add(new Vector3(-18, -1, -129));
                    path.Add(new Vector3(-23, -1, -148));
                    path.Add(new Vector3(-31, 0, -174));
                }
                else
                {
                    path.Add(new Vector3(-8, 0, -63));
                    path.Add(new Vector3(-30, 0, -70.3f));
                    path.Add(new Vector3(-49.7f, 0, -82.9f));
                    path.Add(new Vector3(-69.4f, 0, -95.4f));
                    path.Add(new Vector3(-75.9f, 0, -102.1f));
                    path.Add(new Vector3(-79.7f, 0, -110.6f));
                    path.Add(new Vector3(-80.3f, 0, -119.8f));
                    path.Add(new Vector3(-77.7f, 0, -128.7f));
                    path.Add(new Vector3(-72.2f, 0, -136.2f));
                    path.Add(new Vector3(-65.1f, 0, -142.2f));
                    path.Add(new Vector3(-50.8f, 0, -154.3f));
                    path.Add(new Vector3(-45.1f, 0, -161.7f));
                    path.Add(new Vector3(-41.3f, 0, -170.2f));
                    path.Add(new Vector3(-39.6f, 0, -179.4f));
                }
                path.Add(line == "外回り" ? new Vector3(-43, 0, -198) : exit);
                path.Add(new Vector3(-38, 0, -205));
                path.Add(new Vector3(-30, 5, -225));
                state.Field("last").SetValue(gates[entranceGate - 3]);
                state.Field("target").SetValue(gates[entranceGate - 2]);
                state.Field("passed").SetValue(entranceGate - 2);
                state.Field("previous").SetValue(approach);
                place.Invoke(jump, new object[] { player, approach, path[0] - approach });
                int next = 0;
                int jumps = 0;
                for (float elapsed = 0; elapsed < 55f && player.transform.position.z > -215f; elapsed += Time.deltaTime)
                {
                    float z = player.transform.position.z;
                    dash = state.Field<int>("passed").Value == entranceGate && z < jumpZ + 18f && z > jumpZ - 20f;
                    if (dash && jumps < 2 && z < jumpZ - jumps * 8f)
                    {
                        pressJump = true;
                        jumps++;
                    }
                    var diff = path[next] - player.transform.position;
                    if (diff.magnitude < 3f && next + 1 < path.Count)
                        diff = path[++next] - player.transform.position;
                    player.Camera.aroundAngle = new Vector2(Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg, 12f);
                    yield return new WaitForEndOfFrame();
                }
                bool ok = state.Field<int>("passed").Value == entranceGate + 1 && player.transform.position.z <= -215f;
                Result += (ok ? "成功 " : "失敗 ") + line + "を走行 " + player.transform.position + "\n";
            }
        }
        finally
        {
            dash = pressJump = false;
            Harmony.UnpatchID("FieldJump.ParkCheck");
            AccessTools.Method(jump.GetType(), "Dismount").Invoke(jump, null);
            player.StopMovementImmediately();
            player.SetPos(position);
            player.SetRotation(rotation);
            player.Camera.aroundAngle = angle;
        }
    }
}
