using CrcMove.Controller;
using HarmonyLib;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    [HarmonyPatch(typeof(UltimateOrbitCamera), "Update")]
    internal static class FieldCamera
    {
        private static float distanceLimit = float.PositiveInfinity;

        [HarmonyPrefix]
        private static void FollowUphill(UltimateOrbitCamera __instance, ref Quaternion ___prevRotation,
            ref float ___y, ref float ___yNowRotate)
        {
            var player = PlayerMoveController.Instance;
            if (player == null || !player.isChasePlayerCamera || !player.IsFieldCameraMode || player.Camera == null ||
                player.Camera.transform != __instance.transform ||
                ___prevRotation != __instance.transform.rotation ||
                !player.TryGetComponent<Jump>(out var jump) || jump.Ride == null)
                return;

            float turn = jump.Ride.TiltView();
            __instance.transform.Rotate(turn, 0f, 0f, Space.Self);
            // 前回の向きも揃え、外部からの視点変更と判定されるのを防ぐ。
            ___prevRotation = __instance.transform.rotation;
            ___y += turn;
            ___yNowRotate += turn;
        }

        [HarmonyPostfix]
        private static void AvoidWalls(UltimateOrbitCamera __instance, ref Vector3 ___prevPosition)
        {
            var player = PlayerMoveController.Instance;
            if (!Plugin.AvoidWalls || player == null || !player.isActiveAndEnabled || !player.isChasePlayerCamera ||
                !player.IsFieldCameraMode || player.Camera == null ||
                player.Camera.cameraType != CameraMain.CameraType.Target || __instance.target == null ||
                !player.TryGetComponent<Jump>(out var jump) || jump.Geometry == null)
            {
                distanceLimit = float.PositiveInfinity;
                return;
            }
            if (player.Camera.transform != __instance.transform)
                return;

            var origin = player.transform.position;
            origin.y = __instance.target.position.y;
            var offset = ___prevPosition - origin;
            float distance = offset.magnitude;
            float limit = Mathf.Min(distance, distanceLimit + 10f * Time.deltaTime);
            if (distance > 0f)
                limit = Mathf.Min(limit, jump.Geometry.CameraDistance(origin, offset / distance, distance));

            if (limit >= distance)
            {
                distanceLimit = float.PositiveInfinity;
                return;
            }

            distanceLimit = limit;
            // 前回位置も揃え、次フレームに外部からの視点変更と判定されるのを防ぐ。
            ___prevPosition = __instance.transform.position = origin + offset * (limit / distance);
        }
    }
}
