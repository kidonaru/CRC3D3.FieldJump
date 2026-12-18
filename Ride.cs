using System.Collections.Generic;
using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class Ride
    {
        internal const float TopSpeed = 40f;
        private const float MinGripSpeed = 30f;
        private const float CruiseSpeed = 10f;
        private const float ReverseSpeed = 3f;
        private const float CoastDeceleration = 6f;
        private const float MaxGroundStep = 0.3f;
        private const float TurnRate = 180f;
        private const float ViewDistance = 5.5f;
        private const float ViewPitch = 12f;
        private readonly Scooter scooter;
        internal RideSound Sound { get; }
        private Vector3 travel;
        private float motorSpeed;
        private readonly PlayerMoveController player;
        private readonly CameraMain camera;
        private readonly float initialDistance, initialPitch;
        private readonly RideWind wind;
        private RideWind passengerWind;
        private RidePose pose;
        private RidePose passengerPose;
        internal ChaserMoveController Passenger { get; private set; }
        private float speed;
        private bool rebounding;
        private float travelYaw;
        private Vector3 moveDirection;
        private Vector3 groundNormal = Vector3.up;
        private Collider wall;
        private Vector3 wallNormal;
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
            travelYaw = player.transform.eulerAngles.y;
            scooter = new Scooter(player.transform);
            Sound = new RideSound(scooter.Root.gameObject);
            wind = new RideWind(player.maid);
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
                    jump.ResetMotion();
                chaser.StopMovementImmediately();
                chaser.SetMoveState(BaseMoveController.MoveState.Idle);
                Passenger = chaser;
                passengerWind = new RideWind(chaser.maid);
                scooter.SetTandem(true);
                return;
            }
        }

        internal void DropPassenger()
        {
            passengerPose?.Restore();
            passengerPose = null;
            passengerWind?.Restore();
            passengerWind = null;
            Passenger = null;
            scooter.SetTandem(false);
        }

        internal void Recover(Vector3 ground)
        {
            speed = 0f;
            rebounding = false;
            wall = null;
            travelYaw = player.transform.eulerAngles.y;
            player.transform.position = ground;
            Physics.SyncTransforms();
        }

        internal float Drive(bool airborne)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return Mathf.Abs(speed);

            var input = player.playerInput.MoveInput;
            var direction = Vector3.zero;
            if ((input.y > 0f || input.x != 0f) && player.Camera != null)
            {
                var view = player.Camera.transform.forward;
                view.y = 0f;
                direction = view * input.y + Vector3.Cross(Vector3.up, view) * input.x;
            }

            float yaw = player.transform.eulerAngles.y;
            float limit = TurnRate * dt;
            bool leaving = false;
            if (wall != null)
            {
                var controller = player.CharacterController;
                var ray = new Ray(controller.bounds.center, -wallNormal);
                leaving = (input.y < 0f ? speed < 0f : speed > 0f) && Vector3.Dot(direction, wallNormal) > 0.01f;
                if (leaving)
                {
                    var exit = direction * Mathf.Sign(speed);
                    travelYaw = Mathf.MoveTowardsAngle(travelYaw, Mathf.Atan2(exit.x, exit.z) * Mathf.Rad2Deg, limit);
                    if (Vector3.Dot(player.transform.forward, wallNormal) * Mathf.Sign(speed) >= 0f)
                        wall = null;
                }
                else if (speed == 0f || !wall.Raycast(ray, out _, controller.radius + 2f * controller.skinWidth))
                    wall = null;
            }
            float angle = 0f;
            if (wall != null && !leaving)
            {
                speed = Mathf.MoveTowards(speed, 0f, (input.y * speed < 0f ? 24f : 2.5f) * dt);
                angle = Mathf.DeltaAngle(yaw, travelYaw);
            }
            else if (direction != Vector3.zero)
            {
                angle = Vector3.SignedAngle(player.transform.forward, input.y < 0f ? -direction : direction, Vector3.up);
            }
            float turn = Mathf.Clamp(angle, -limit, limit);
            if (turn != 0f)
            {
                player.SetRotation(Quaternion.AngleAxis(turn, Vector3.up) * player.transform.rotation);
                yaw = player.transform.eulerAngles.y;
            }

            if (wall == null && !leaving && !airborne)
            {
                if (rebounding && input.y >= 0f)
                    speed = Mathf.MoveTowards(speed, 0f, CoastDeceleration * dt);
                else if (input == Vector2.zero)
                {
                    float gravity = player.gravity * scooter.Downhill;
                    if (speed * gravity <= 0f)
                        speed = Mathf.MoveTowards(speed, 0f, CoastDeceleration * dt);
                    speed = Mathf.Clamp(speed + gravity * dt, -ReverseSpeed, TopSpeed);
                }
                else
                {
                    float throttle = Mathf.Clamp01(input.magnitude);
                    float target = input.y < 0f ? -ReverseSpeed : throttle * (player.IsDush ? TopSpeed : CruiseSpeed);
                    speed = Mathf.MoveTowards(speed, target, (target * speed < 0f ? 24f : 10f) * dt);
                }

                rebounding &= speed < 0f && input.y >= 0f;
                float gripRate = Mathf.Lerp(240f, 100f, Mathf.InverseLerp(CruiseSpeed, MinGripSpeed, speed));
                travelYaw = Mathf.Abs(speed) < 1f ? yaw : Mathf.MoveTowardsAngle(travelYaw, yaw, gripRate * dt);
            }

            float slip = Mathf.DeltaAngle(travelYaw, yaw);
            float lean = Mathf.Clamp(turn / limit + slip / 45f, -1f, 1f);
            steer = Mathf.MoveTowards(steer, lean, 5f * dt);

            var origin = player.transform.position;
            moveDirection = Quaternion.Euler(0f, travelYaw, 0f) * Vector3.forward;
            // 一度の移動で階段の二段先にぶつからないようにする。
            int steps = airborne ? 1 : Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(speed) * dt / MaxGroundStep));
            float stepTime = dt / steps;
            for (int i = 0; i < steps; i++)
                player.MoveCharacterController(moveDirection * (speed * stepTime));
            moveDirection = Vector3.zero;
            var delta = player.transform.position - origin;
            var local = player.transform.InverseTransformDirection(delta);
            travel += local;
            motorSpeed = airborne || input != Vector2.zero ? Mathf.Abs(speed) : 0f;
            scooter.Animate(local.z, steer);
            return Mathf.Abs(speed);
        }

        internal float UpdateGround(Vector3 normal, Vector3? lastGround)
        {
            var previous = groundNormal;
            groundNormal = lastGround.HasValue ? normal : Vector3.up;
            if (speed < 8f || !lastGround.HasValue)
                return 0f;

            var direction = player.transform.position - lastGround.Value;
            direction.y = 0f;
            direction.Normalize();
            if (Vector3.Dot(direction, normal) < -0.001f)
                return 0f;

            float slope = -Vector3.Dot(direction, previous) / previous.y;
            float verticalSpeed = speed * slope / Mathf.Sqrt(1f + slope * slope);
            return verticalSpeed >= 3f ? verticalSpeed : 0f;
        }

        internal void HitWall(ControllerColliderHit hit)
        {
            var normal = hit.normal;
            if (moveDirection == Vector3.zero || hit.moveDirection.y < -0.5f ||
                normal.y < -0.3f || normal.y >= Mathf.Cos(player.CharacterController.slopeLimit * Mathf.Deg2Rad))
                return;
            normal.y = 0f;
            normal.Normalize();
            float impact = -Vector3.Dot(moveDirection, normal) * speed;
            if (impact <= 0f)
                return;

            var tangent = Vector3.Cross(Vector3.up, normal);
            float along = Vector3.Dot(moveDirection, tangent);
            float drift = Vector3.Dot(player.transform.forward, tangent) * 0.6f;
            if (Mathf.Abs(drift) > Mathf.Abs(along) && (Mathf.Abs(along) < 0.1f || drift * along > 0f))
                along = drift;
            if (Mathf.Abs(along) < 0.1f)
            {
                wall = null;
                speed = -Mathf.Sign(speed) * Mathf.Clamp((impact - 4f) * 0.4f, 0f, ReverseSpeed);
                rebounding = speed < 0f;
                return;
            }

            wall = hit.collider;
            rebounding = false;
            wallNormal = normal;
            speed *= Mathf.Abs(along);
            moveDirection = tangent * Mathf.Sign(along);
            travelYaw = Mathf.Atan2(moveDirection.x, moveDirection.z) * Mathf.Rad2Deg;
        }

        internal void Apply(Transform root, float bend, FieldFloor floor)
        {
            if (pose == null || pose.Root != root)
            {
                pose = new RidePose(root);
                passengerPose = null;
            }
            float ratio = Mathf.Clamp01(speed / TopSpeed);
            var velocity = Time.deltaTime > 0f ? travel / Time.deltaTime : Vector3.zero;
            Sound.Update(velocity, floor != null, motorSpeed, steer);
            travel = Vector3.zero;
            motorSpeed = 0f;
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
            wind.Restore();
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

        private sealed class RideWind
        {
            private readonly Transform anchor;
            private readonly List<(IAnchorInertiaSwitchable bone, MagicaCloth2.MagicaCloth cloth,
                float original, float wind, float? inertia)> originals =
                new List<(IAnchorInertiaSwitchable, MagicaCloth2.MagicaCloth, float, float, float?)>();

            internal RideWind(Maid maid)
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
                    // 乗員を基準にすると、高速移動が髪の瞬間移動と判定されなくなる。
                    if (bone != null && bone.IsInitialized)
                        Apply(bone, bone.Cloth, wind: 1.5f, inertia: 0.35f);
                }
                foreach (var skirt in maid.body0.GetComponentsInChildren<DynamicSkirtBone>())
                {
                    if (!skirt.isActiveAndEnabled || skirt.NowPhysicsType != DynamicSkirtBone.SkirtPhysicType.CRC)
                        continue;
                    var bone = skirt.DynamicCRCSkirtBone;
                    if (bone != null)
                        Apply(bone, bone.MagicaBoneCloth2, wind: 5f, inertia: Plugin.ReduceSkirtSway ? 0.08f : (float?)null);
                }
            }

            private void Apply(IAnchorInertiaSwitchable bone, MagicaCloth2.MagicaCloth cloth, float wind, float? inertia)
            {
                if (cloth == null || !cloth.isActiveAndEnabled || bone.IsAnchorInertiaChanged)
                    return;
                var settings = cloth.SerializeData.wind;
                if (!inertia.HasValue && settings.movingWind >= wind)
                    return;
                originals.Add((bone, cloth, settings.movingWind, wind, inertia));
                settings.movingWind = Mathf.Max(settings.movingWind, wind);
                if (inertia.HasValue)
                    bone.ChangeInertia(inertia.Value, anchor);
                else
                    cloth.SetParameterChange();
            }

            internal void Restore()
            {
                foreach (var (bone, cloth, original, wind, inertia) in originals)
                {
                    if (cloth == null || bone is MagicaCloth2DynamicBoneController hair && !hair.IsInitialized)
                        continue;
                    var data = cloth.SerializeData;
                    bool restoreWind = original < wind && data.wind.movingWind == wind;
                    if (restoreWind)
                        data.wind.movingWind = original;
                    if (inertia.HasValue && bone.IsAnchorInertiaChanged && bone.TempAnchorInertiaValue == inertia.Value &&
                        data.inertiaConstraint.anchor == anchor)
                        bone.RevertInertia();
                    else if (restoreWind)
                        cloth.SetParameterChange();
                }
            }
        }
    }
}
