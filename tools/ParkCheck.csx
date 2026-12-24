using System.Linq;
using UnityEngine;
using CrcMove.Controller;
using HarmonyLib;

public static class ParkCheck
{
    public static string Result = "";
    private static bool dash;

    public static void Hold(KeyCode __0, ref bool __result)
    {
        if (__0 == KeyCode.W || (__0 == KeyCode.LeftShift && GameMain.ConfigManager.game.DefaultMoveRun != dash))
            __result = true;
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
            if (state.Field("phase").GetValue().ToString() == "Briefing")
                state.Method("StartCountdown").GetValue();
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
            foreach (var line in new[] { "中間ルート", "外回り", "高架から大外回り", "出口の看板沿い" })
            {
                bool wall = line == "出口の看板沿い";
                bool fromBridge = line == "高架から大外回り";
                var approach = fromBridge ? new Vector3(238, 12, -139) : wall ? new Vector3(-61, 0, -171.5f) : entrance;
                var path = new System.Collections.Generic.List<Vector3>();
                if (fromBridge)
                    path.AddRange(new[]
                    {
                        new Vector3(216, 13, -98), new Vector3(181, 12, -79), new Vector3(143, 10, -68),
                        new Vector3(114, 7, -63.5f), new Vector3(65, 0, -63), entrance
                    });
                path.AddRange(
                    line == "中間ルート" ? new[]
                    {
                        new Vector3(17, 0, -69), new Vector3(3, 0, -79), new Vector3(-7, 0, -93), new Vector3(-10, -1, -99),
                        new Vector3(-14, -1, -111), new Vector3(-18, -1, -129), new Vector3(-30.5f, -1, -163.5f), exit
                    } : line == "外回り" ? new[]
                    {
                        new Vector3(17, 0, -65.5f), new Vector3(-2, 0, -70), new Vector3(-12, 0, -76.5f), new Vector3(-21, 0, -86),
                        new Vector3(-28.9f, -1, -98.2f), new Vector3(-41, -1, -131), new Vector3(-45.5f, 0, -145),
                        new Vector3(-46.5f, 0, -155), new Vector3(-45, 0, -168), new Vector3(-42.5f, 0, -183), exit
                    } : wall ? new[]
                    {
                        new Vector3(-57.6f, 0, -177.8f), new Vector3(-54.4f, 0, -184.4f), new Vector3(-51.4f, 0, -191),
                        new Vector3(-48.2f, 0, -197.4f), new Vector3(-44, 0, -203)
                    } : new[]
                    {
                        new Vector3(17, 0, -61.5f), new Vector3(-8, 0, -63), new Vector3(-30, 0, -70.3f), new Vector3(-49.7f, 0, -82.9f),
                        new Vector3(-69.4f, 0, -95.4f), new Vector3(-75.9f, 0, -102.1f), new Vector3(-79.7f, 0, -110.6f),
                        new Vector3(-80.3f, 0, -119.8f), new Vector3(-78, 0, -129.5f), new Vector3(-73, 0, -139),
                        new Vector3(-65, 0, -148.5f), new Vector3(-57, 0, -156.3f), new Vector3(-49.3f, 0, -164.8f),
                        new Vector3(-44.8f, 0, -174.5f), new Vector3(-42, 0, -185), exit
                    });
                path.Add(new Vector3(-38, 0, -205));
                path.Add(new Vector3(-30, 5, -225));
                state.Field("last").SetValue(gates[fromBridge ? entranceGate - 3 : entranceGate - 1]);
                state.Field("target").SetValue(gates[fromBridge ? entranceGate - 2 : entranceGate]);
                state.Field("passed").SetValue(fromBridge ? entranceGate - 2 : entranceGate);
                state.Field("previous").SetValue(approach);
                place.Invoke(jump, new object[] { player, approach, path[0] - approach });
                int next = 0;
                for (float elapsed = 0; elapsed < 55f && player.transform.position.z > -215f; elapsed += Time.deltaTime)
                {
                    float z = player.transform.position.z;
                    dash = (line == "中間ルート" || line == "外回り") && state.Field<int>("passed").Value == entranceGate &&
                        z > -160f;
                    var diff = Vector3.ProjectOnPlane(path[next] - player.transform.position, Vector3.up);
                    if (next + 1 < path.Count && (diff.magnitude < 3f || Vector3.Dot(diff, path[next + 1] - path[next]) < 0f))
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
            dash = false;
            Harmony.UnpatchID("FieldJump.ParkCheck");
            AccessTools.Method(jump.GetType(), "Dismount").Invoke(jump, null);
            player.StopMovementImmediately();
            player.SetPos(position);
            player.SetRotation(rotation);
            player.Camera.aroundAngle = angle;
        }
    }
}
