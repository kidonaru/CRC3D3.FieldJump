using System;
using System.Collections.Generic;
using System.Linq;
using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class RaceRival : IDisposable
    {
        private readonly Maid rider;
        private readonly RidePose pose;
        private readonly Vector3 originalPosition;
        private readonly Quaternion originalRotation;
        private readonly bool autoFloor;
        private readonly float originalFloor;
        private readonly Scooter scooter;
        private readonly List<MagicaCloth2.MagicaCloth> distanceCulled = new List<MagicaCloth2.MagicaCloth>();
        private bool resumeAnimation;
        private Ride.RideWind wind;

        internal Maid Maid => rider;

        internal static Maid[] Candidates(PlayerMoveController player)
        {
            return GameMain.GameManager.castManager.GetMainMaidList()
                .Where(maid => maid != null && maid != player.maid && maid.Visible && !maid.IsBusy &&
                    maid.MoveController == null && maid.body0 != null && maid.body0.m_trBones != null &&
                    !(maid.offsetTransform.TryGetComponent<CRC.SmoothPathMover>(out var mover) && mover.IsMoving) &&
                    !player.ChaserList.Any(chaser => chaser != null && chaser.maid == maid))
                .Distinct().OrderBy(_ => UnityEngine.Random.value).Take(3)
                .OrderBy(StrengthOrder).ToArray();
        }

        private static int StrengthOrder(Maid maid) => maid.status.castId switch
        {
            30 => 1,
            50 => 2,
            20 => 3,
            40 => 4,
            _ => 5
        };

        internal RaceRival(Maid rider)
        {
            this.rider = rider;
            pose = new RidePose(rider.body0.m_trBones, highHeels: rider.body0.IsHiheel);
            originalPosition = pose.Root.localPosition;
            originalRotation = pose.Root.localRotation;
            autoFloor = rider.body0.IsAutoSetFloorHeight;
            originalFloor = rider.body0.BoneHitHeightY;
            scooter = new Scooter(pose.Root);
            foreach (var cloth in rider.body0.GetComponentsInChildren<MagicaCloth2.MagicaCloth>())
            {
                var length = cloth.SerializeData.cullingSettings.distanceCullingLength;
                if (!length.use)
                    continue;
                length.use = false;
                cloth.SetParameterChange();
                distanceCulled.Add(cloth);
            }
        }

        internal void Move(Vector3 position, Quaternion rotation, RideMotion motion, float tuck, bool revving)
        {
            var root = pose.Root;
            if (rider == null || root == null || rider.body0 == null || rider.body0.m_trBones != root)
                return;
            var delta = position - root.position;
            root.SetPositionAndRotation(position, rotation);

            var body = rider.body0;
            // 髪と衣装の床判定は通常、フィールドの配置座標より 10 cm 下にある。
            body.BoneHitHeightY = position.y - .1f;
            if (wind == null)
            {
                body.IsAutoSetFloorHeight = false;
                resumeAnimation = rider.animationController.IsPlaying && !rider.animationController.IsPaused;
                if (resumeAnimation)
                    rider.animationController.Pause();
                wind = new Ride.RideWind(body, root);
                body.PhysicsReset();
                delta = Vector3.zero;
            }
            pose.Restore();
            body.AddMoveControllerDelta(delta);
            float speed = Mathf.Clamp01(motion.Speed / Plugin.RaceTopSpeed);
            scooter.Animate(Vector3.Dot(delta, root.forward), motion.Steer);
            scooter.Align(null, -motion.Steer * speed * 12f);
            pose.Apply(scooter.Root, speed, motion.Steer, Mathf.Max(tuck, scooter.Rev(revving)));
            wind.UpdateSkirts();
        }

        public void Dispose()
        {
            scooter.Destroy();
            wind?.Restore();
            foreach (var cloth in distanceCulled.Where(cloth => cloth != null))
            {
                cloth.SerializeData.cullingSettings.distanceCullingLength.use = true;
                cloth.SetParameterChange();
            }
            pose.Restore();
            if (pose.Root != null)
                pose.Root.SetLocalPositionAndRotation(originalPosition, originalRotation);
            if (rider == null || rider.body0 == null)
                return;
            rider.body0.BoneHitHeightY = originalFloor;
            rider.body0.IsAutoSetFloorHeight = autoFloor;
            if (resumeAnimation)
                rider.animationController.Resume();
            rider.body0.PhysicsReset();
        }
    }
}
