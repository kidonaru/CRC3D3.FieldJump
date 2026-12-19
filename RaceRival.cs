using System;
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
        private bool resumeAnimation;
        private Ride.RideWind skirtWind;

        internal static Maid[] Candidates(PlayerMoveController player)
        {
            return GameMain.GameManager.castManager.GetMainMaidList()
                .Where(maid => maid != null && maid != player.maid && maid.Visible && !maid.IsBusy &&
                    maid.MoveController == null && maid.body0 != null && maid.body0.m_trBones != null &&
                    !(maid.offsetTransform.TryGetComponent<CRC.SmoothPathMover>(out var mover) && mover.IsMoving) &&
                    !player.ChaserList.Any(chaser => chaser != null && chaser.maid == maid))
                .Distinct().OrderBy(_ => UnityEngine.Random.value).Take(3).ToArray();
        }

        internal RaceRival(Maid rider)
        {
            this.rider = rider;
            // セーブ対象の配置を保ったまま、描画と距離判定の基準になるモデルだけを動かす。
            pose = new RidePose(rider.body0.m_trBones, highHeels: rider.body0.IsHiheel);
            originalPosition = pose.Root.localPosition;
            originalRotation = pose.Root.localRotation;
            autoFloor = rider.body0.IsAutoSetFloorHeight;
            originalFloor = rider.body0.BoneHitHeightY;
            scooter = new Scooter(pose.Root);
        }

        internal void Move(Vector3 position, Quaternion rotation, RideMotion motion, float tuck)
        {
            var root = pose.Root;
            if (rider == null || root == null || rider.body0 == null || rider.body0.m_trBones != root)
                return;
            var delta = position - root.position;
            root.SetPositionAndRotation(position, rotation);

            var body = rider.body0;
            // 髪と衣装の床判定は通常、フィールドの配置座標より 10 cm 下にある。
            body.BoneHitHeightY = position.y - .1f;
            if (skirtWind == null)
            {
                body.IsAutoSetFloorHeight = false;
                resumeAnimation = rider.animationController.IsPlaying && !rider.animationController.IsPaused;
                if (resumeAnimation)
                    rider.animationController.Pause();
                skirtWind = new Ride.RideWind(body, root);
                body.PhysicsReset();
                delta = Vector3.zero;
            }
            pose.Restore();
            body.AddMoveControllerDelta(delta);
            float speed = Mathf.Clamp01(motion.Speed / Plugin.RaceTopSpeed);
            scooter.Animate(Vector3.Dot(delta, root.forward), motion.Steer);
            scooter.Align(null, -motion.Steer * speed * 12f);
            pose.Apply(scooter.Root, speed, motion.Steer, tuck);
            skirtWind.UpdateSkirts();
        }

        public void Dispose()
        {
            scooter.Destroy();
            skirtWind?.Restore();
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
