using System.Collections.Generic;
using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class Ride
    {
        private const float TopSpeed = 20f;
        private const float ViewDistance = 5.5f;
        private const float ViewPitch = 12f;
        private readonly Scooter scooter;
        private readonly PlayerMoveController player;
        private readonly CameraMain camera;
        private readonly float initialDistance, initialPitch;
        private readonly RideHair hair;
        private RideHair passengerHair;
        private RidePose pose;
        private RidePose passengerPose;
        internal ChaserMoveController Passenger { get; private set; }
        private float speed;
        private float steer;

        internal Ride(PlayerMoveController player)
        {
            this.player = player;
            speed = Mathf.Min(player.CurrentSpeed, TopSpeed);
            player.StopMovementImmediately();
            if (player.isChasePlayerCamera && player.IsFieldCameraMode)
            {
                camera = player.Camera;
                initialDistance = camera.distance;
                initialPitch = camera.aroundAngle.y;
                player.SetRotation(Quaternion.Euler(0f, camera.aroundAngle.x, 0f));
                camera.distance = Mathf.Max(initialDistance, ViewDistance);
                camera.aroundAngle = new Vector2(camera.aroundAngle.x, ViewPitch);
            }
            scooter = new Scooter(player.transform);
            hair = new RideHair(player.maid);
        }

        private bool CanBoard(ChaserMoveController chaser) =>
            chaser != null && chaser.isActiveAndEnabled && chaser.Target == player &&
            chaser.maid != null && !chaser.maid.boMAN && !chaser.maid.IsBusy &&
            chaser.maid.body0 != null && chaser.maid.body0.m_trBones != null &&
            Plugin.CanUseField(chaser, player) && !chaser.AnimationManager.IsPlayingClip;

        internal void BoardPassenger()
        {
            foreach (var chaser in player.ChaserList)
            {
                if (!CanBoard(chaser))
                    continue;
                if (chaser.TryGetComponent<Jump>(out var jump))
                {
                    jump.ResetMotion();
                    jump.UpdateSkirt(Plugin.ReduceSkirtSway, passenger: true);
                }
                chaser.StopMovementImmediately();
                chaser.SetMoveState(BaseMoveController.MoveState.Idle);
                Passenger = chaser;
                passengerHair = new RideHair(chaser.maid);
                scooter.SetTandem(true);
                return;
            }
        }

        internal void DropPassenger()
        {
            passengerPose?.Restore();
            passengerPose = null;
            passengerHair?.Restore();
            passengerHair = null;
            if (Passenger != null && Passenger.TryGetComponent<Jump>(out var jump))
                jump.UpdateSkirt(false);
            Passenger = null;
            scooter.SetTandem(false);
        }

        internal float Drive(bool airborne)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return Mathf.Abs(speed);

            var input = player.playerInput.MoveInput;
            if (!airborne)
            {
                float target = input.y < 0f ? -3f : input.y * (player.IsDush ? TopSpeed : 10f);
                float acceleration = target * speed < 0f ? 24f : target == 0f ? 6f : 10f;
                speed = Mathf.MoveTowards(speed, target, acceleration * dt);
                steer = Mathf.MoveTowards(steer, input.x, 5f * dt);
                float turn = steer * Mathf.Clamp(speed * 30f, -90f, 120f) * dt;
                if (turn != 0f)
                {
                    player.SetRotation(Quaternion.AngleAxis(turn, Vector3.up) * player.transform.rotation);
                    if (player.isChasePlayerCamera && player.IsFieldCameraMode)
                        player.Camera.aroundAngle += Vector2.right * turn;
                }
            }

            var origin = player.transform.position;
            var forward = player.transform.forward;
            player.MoveCharacterController(forward * (speed * dt));
            float distance = Vector3.Dot(player.transform.position - origin, forward);
            if ((player.CharacterController.collisionFlags & CollisionFlags.Sides) != 0 &&
                Mathf.Abs(distance) < Mathf.Abs(speed * dt) * 0.5f)
                speed = distance / dt;
            scooter.Animate(distance, steer);
            return Mathf.Abs(speed);
        }

        internal void Apply(Transform root, float bend, FieldFloor floor)
        {
            if (pose == null || pose.Root != root)
            {
                pose = new RidePose(root);
                passengerPose = null;
            }
            float ratio = Mathf.Clamp01(speed / TopSpeed);
            scooter.Align(floor, -steer * ratio * 12f);
            pose.Apply(scooter.Root, ratio, steer, bend);
            if (Passenger is null)
                return;
            if (!CanBoard(Passenger) || !player.ChaserList.Contains(Passenger))
            {
                DropPassenger();
                return;
            }
            var body = Passenger.maid.body0;
            var target = scooter.Root.TransformPoint(0f, 0f, -Scooter.Extension);
            var delta = target - Passenger.transform.position;
            Passenger.transform.SetPositionAndRotation(target, player.transform.rotation);
            body.AddMoveControllerDelta(delta);
            if (passengerPose == null || passengerPose.Root != body.m_trBones)
                passengerPose = new RidePose(body.m_trBones, pose, body.IsHiheel);
            passengerPose.Apply(scooter.Root, ratio, steer, bend);
        }

        internal void Restore()
        {
            pose?.Restore();
            passengerPose?.Restore();
        }

        internal void Destroy()
        {
            pose?.Restore();
            hair.Restore();
            if (!(Passenger is null))
                DropPassenger();
            scooter.Destroy();
            if (camera == null)
                return;
            if (Mathf.Approximately(camera.distance, ViewDistance))
                camera.distance = initialDistance;
            if (Mathf.Approximately(camera.aroundAngle.y, ViewPitch))
                camera.aroundAngle = new Vector2(camera.aroundAngle.x, initialPitch);
        }

        private sealed class RideHair
        {
            private const float Inertia = 0.35f;
            private const float Wind = 1.5f;
            private readonly Transform anchor;
            private readonly List<(MagicaCloth2DynamicBoneController bone, float wind)> originals =
                new List<(MagicaCloth2DynamicBoneController, float)>();

            internal RideHair(Maid maid)
            {
                if (maid == null || maid.body0 == null)
                    return;
                anchor = maid.transform;
                foreach (var hair in maid.body0.GetComponentsInChildren<DynamicYureBone>())
                {
                    if (!hair.isActiveAndEnabled || !hair.IsMagicaCloth2Mode ||
                        (hair.mpn != MPN.hairf && hair.mpn != MPN.hairr && hair.mpn != MPN.hairt && hair.mpn != MPN.hairs))
                        continue;
                    var bone = hair.MagicaCloth2Controller;
                    if (bone == null || !bone.IsInitialized || bone.Cloth == null ||
                        !bone.Cloth.isActiveAndEnabled || bone.IsAnchorInertiaChanged)
                        continue;
                    var wind = bone.Cloth.SerializeData.wind;
                    originals.Add((bone, wind.movingWind));
                    wind.movingWind = Mathf.Max(wind.movingWind, Wind);
                    // 乗員を基準にすると、高速移動が髪の瞬間移動と判定されなくなる。
                    bone.ChangeInertia(Inertia, anchor);
                }
            }

            internal void Restore()
            {
                foreach (var (bone, wind) in originals)
                {
                    if (!bone.IsInitialized || bone.Cloth == null)
                        continue;
                    var data = bone.Cloth.SerializeData;
                    if (wind < Wind && data.wind.movingWind == Wind)
                        data.wind.movingWind = wind;
                    if (bone.IsAnchorInertiaChanged && bone.TempAnchorInertiaValue == Inertia &&
                        data.inertiaConstraint.anchor == anchor)
                        bone.RevertInertia();
                    else
                        bone.Cloth.SetParameterChange();
                }
            }
        }
    }
}
