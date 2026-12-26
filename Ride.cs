using System.Collections.Generic;
using CrcMove.Controller;
using HarmonyLib;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class Ride
    {
        private bool Racing => jump.Race != null;
        internal float TopSpeed => Racing ? Plugin.RaceTopSpeed : RideMotion.FieldTopSpeed;
        internal float TurnLimitSpeed => Racing ? RideMotion.RaceTurnLimit : RideMotion.FieldTopSpeed;
        private const float MaxGroundStep = 0.3f;
        private const float BumpVoiceImpact = 8f;
        private const float DriftVoiceSeconds = .2f;
        private const float ViewDistance = 5.5f;
        internal const float ViewPitch = 12f;
        internal float ViewTilt { get; private set; }
        private readonly Scooter scooter;
        internal RideSound Sound { get; }
        private Vector3 travel;
        private float motorSpeed;
        private float driftTime;
        private readonly PlayerMoveController player;
        private readonly Jump jump;
        private readonly CameraMain camera;
        private readonly float initialDistance, initialPitch;
        private readonly RideWind wind;
        private RideWind passengerWind;
        private RidePose pose;
        private RidePose passengerPose;
        internal ChaserMoveController Passenger { get; private set; }
        private RideMotion motion;
        internal ref RideMotion RaceMotion => ref motion;
        internal float SignedSpeed => motion.Speed;
        internal (Quaternion Board, float Lift, float Speed, float Steer, float Crouch) Posture { get; private set; }
        private Vector3 moveDirection;
        private Vector3 groundNormal = Vector3.up;
        private Collider wall;
        private Vector3 wallNormal;

        internal Ride(PlayerMoveController player, Jump jump)
        {
            this.player = player;
            this.jump = jump;
            motion.Speed = Mathf.Min(player.CurrentSpeed, TopSpeed);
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
            motion.TravelYaw = player.transform.eulerAngles.y;
            scooter = new Scooter(player.transform);
            Sound = new RideSound(scooter.Root.gameObject);
            wind = new RideWind(player.maid.body0, player.maid.transform);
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
                // 同乗中は追従処理が止まるため、ダッシュ用の制御をここで解除する。
                AccessTools.Method(typeof(BaseMoveController), "ReleaseRunSkirtPhysics")?.Invoke(chaser, null);
                Passenger = chaser;
                passengerWind = new RideWind(chaser.maid.body0, chaser.maid.transform);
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

        internal float TiltView()
        {
            float before = ViewTilt;
            float uphill = Racing ? Mathf.Min(0f, scooter.Pitch) : 0f;
            ViewTilt = Mathf.Lerp(before, uphill, 1f - Mathf.Exp(-5f * Time.deltaTime));
            return ViewTilt - before;
        }

        internal void FinishRace() => motion.Speed = Mathf.Min(motion.Speed, RideMotion.FieldTopSpeed);

        internal void Recover(Vector3 ground)
        {
            motion.Speed = 0f;
            motion.Rebounding = false;
            driftTime = 0f;
            wall = null;
            motion.TravelYaw = player.transform.eulerAngles.y;
            player.transform.position = ground;
            Physics.SyncTransforms();
        }

        internal float Drive(bool airborne)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return Mathf.Abs(motion.Speed);

            var input = player.playerInput.MoveInput;
            var direction = Vector3.zero;
            if ((input.y > 0f || input.x != 0f) && player.Camera != null)
            {
                var view = player.Camera.transform.forward;
                view.y = 0f;
                direction = view * input.y + Vector3.Cross(Vector3.up, view) * input.x;
            }

            float yaw = player.transform.eulerAngles.y;
            bool leaving = false;
            if (wall != null)
            {
                var controller = player.CharacterController;
                var ray = new Ray(controller.bounds.center, -wallNormal);
                leaving = (input.y < 0f ? motion.Speed < 0f : motion.Speed > 0f) && Vector3.Dot(direction, wallNormal) > 0.01f;
                if (leaving)
                {
                    var exit = direction * Mathf.Sign(motion.Speed);
                    motion.TravelYaw = Mathf.MoveTowardsAngle(motion.TravelYaw, Mathf.Atan2(exit.x, exit.z) * Mathf.Rad2Deg, RideMotion.TurnRate * dt);
                    if (Vector3.Dot(player.transform.forward, wallNormal) * Mathf.Sign(motion.Speed) >= 0f)
                        wall = null;
                }
                else if (motion.Speed == 0f || !wall.Raycast(ray, out _, controller.radius + 2f * controller.skinWidth))
                    wall = null;
            }
            float angle = 0f;
            if (wall != null && !leaving)
            {
                float along = input.y < 0f && input.x == 0f ? 1f : Vector3.Dot(direction.normalized, motion.Velocity.normalized);
                bool braking = input != Vector2.zero && ((input.y < 0f) != (motion.Speed < 0f) || along < -0.01f);
                if (!airborne && !braking && along > 0.01f)
                    motion.Accelerate(input * along, dt, TopSpeed, player.IsDush);
                else
                    motion.Speed = Mathf.MoveTowards(motion.Speed, 0f, (braking ? RideMotion.Brake : 2.5f) * dt);
                angle = Mathf.DeltaAngle(yaw, motion.TravelYaw);
            }
            else if (direction != Vector3.zero)
            {
                angle = Vector3.SignedAngle(player.transform.forward, input.y < 0f ? -direction : direction, Vector3.up);
            }

            float turn = motion.Step(yaw, angle, input, dt, Racing, wall == null && !leaving && !airborne,
                player.IsDush, player.gravity * scooter.Downhill);
            if (turn != 0f)
                player.SetRotation(Quaternion.AngleAxis(turn, Vector3.up) * player.transform.rotation);

            var origin = player.transform.position;
            moveDirection = Quaternion.Euler(0f, motion.TravelYaw, 0f) * Vector3.forward;
            // 一度の移動で階段の二段先にぶつからないようにする。
            int steps = airborne ? 1 : Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(motion.Speed) * dt / MaxGroundStep));
            float stepTime = dt / steps;
            for (int i = 0; i < steps; i++)
                player.MoveCharacterController(moveDirection * (motion.Speed * stepTime));
            moveDirection = Vector3.zero;
            var delta = player.transform.position - origin;
            var local = player.transform.InverseTransformDirection(delta);
            travel += local;
            if (airborne || wall != null)
                driftTime = 0f;
            else if (Mathf.Abs(local.x) >= RideMotion.DriftStartSpeed * dt)
                driftTime += dt;
            else
            {
                if (driftTime >= DriftVoiceSeconds)
                    jump.Race?.Say(RaceScene.Drift);
                driftTime = 0f;
            }
            motorSpeed = airborne || input != Vector2.zero ? Mathf.Abs(motion.Speed) : 0f;
            scooter.Animate(local.z, motion.Steer);
            return Mathf.Abs(motion.Speed);
        }

        internal float UpdateGround(Vector3 normal, Vector3? lastGround)
        {
            var previous = groundNormal;
            groundNormal = lastGround.HasValue ? normal : Vector3.up;
            if (!lastGround.HasValue)
                return 0f;

            var direction = player.transform.position - lastGround.Value;
            direction.y = 0f;
            direction.Normalize();
            if (Vector3.Dot(direction, normal) < -0.001f)
                return 0f;

            float slope = -Vector3.Dot(direction, previous) / previous.y;
            return motion.LaunchSpeed(slope);
        }

        internal void HitWall(ControllerColliderHit hit)
        {
            var normal = hit.normal;
            if (moveDirection == Vector3.zero || hit.moveDirection.y < -0.5f ||
                normal.y < -0.3f || normal.y >= Mathf.Cos(player.CharacterController.slopeLimit * Mathf.Deg2Rad))
                return;
            normal.y = 0f;
            normal.Normalize();
            float impact = -Vector3.Dot(moveDirection, normal) * motion.Speed;
            if (impact <= 0f)
                return;
            driftTime = 0f;
            if (impact >= BumpVoiceImpact)
                jump.Race?.Say(RaceScene.Bump);

            var tangent = Vector3.Cross(Vector3.up, normal);
            float along = Vector3.Dot(moveDirection, tangent);
            float drift = Vector3.Dot(player.transform.forward, tangent) * 0.6f;
            if (Mathf.Abs(drift) > Mathf.Abs(along) && (Mathf.Abs(along) < 0.1f || drift * along > 0f))
                along = drift;
            if (Mathf.Abs(along) < 0.1f)
            {
                wall = null;
                motion.Speed = -Mathf.Sign(motion.Speed) * Mathf.Clamp((impact - 4f) * 0.4f, 0f, RideMotion.ReverseSpeed);
                motion.Rebounding = motion.Speed < 0f;
                return;
            }

            wall = hit.collider;
            motion.Rebounding = false;
            wallNormal = normal;
            motion.Speed *= Mathf.Abs(along);
            moveDirection = tangent * Mathf.Sign(along);
            motion.TravelYaw = Mathf.Atan2(moveDirection.x, moveDirection.z) * Mathf.Rad2Deg;
        }

        internal void Apply(Transform root, float bend, FieldFloor floor)
        {
            if (pose == null || pose.Root != root)
            {
                pose = new RidePose(root);
                passengerPose = null;
            }
            float ratio = Mathf.Clamp01(motion.Speed / TopSpeed);
            var velocity = Time.deltaTime > 0f ? travel / Time.deltaTime : Vector3.zero;
            bool revving = Racing && jump.Race.Revving && Time.deltaTime > 0f;
            if (revving)
                velocity.x = motorSpeed = Scooter.WheelspinSpeed;
            bend = Mathf.Max(bend, scooter.Rev(revving));
            Sound.Update(velocity, floor != null, motorSpeed, motion.Steer, TopSpeed);
            travel = Vector3.zero;
            motorSpeed = 0f;
            scooter.Align(floor, -motion.Steer * ratio * 12f);
            Posture = (scooter.Root.localRotation, scooter.Root.localPosition.y, ratio, motion.Steer, bend);
            pose.Apply(scooter.Root, ratio, motion.Steer, bend);
            wind.UpdateSkirts();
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
            passengerPose.Apply(scooter.Root, ratio, motion.Steer, bend);
            passengerWind.UpdateSkirts();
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
            float viewPitch = camera.aroundAngle.y - ViewTilt;
            if (Mathf.Abs(viewPitch - ViewPitch) < .01f)
                viewPitch = initialPitch;
            camera.aroundAngle = new Vector2(camera.aroundAngle.x, viewPitch);
        }

        internal sealed class RideWind
        {
            private readonly Transform anchor;
            private readonly DynamicSkirtBone[] skirts;
            private readonly float? skirtInertia = Plugin.ReduceSkirtSway ? 0.08f : (float?)null;
            private readonly Dictionary<MagicaCloth2.MagicaCloth, (IAnchorInertiaSwitchable bone,
                float original, float wind, float? inertia)> originals =
                new Dictionary<MagicaCloth2.MagicaCloth, (IAnchorInertiaSwitchable, float, float, float?)>();

            internal RideWind(TBody body, Transform anchor)
            {
                this.anchor = anchor;
                skirts = body.GetComponentsInChildren<DynamicSkirtBone>(true);
                ApplyHair(body);
            }

            internal void UpdateSkirts()
            {
                foreach (var skirt in skirts)
                {
                    if (skirt == null || !skirt.isActiveAndEnabled || skirt.NowPhysicsType != DynamicSkirtBone.SkirtPhysicType.CRC)
                        continue;
                    var bone = skirt.DynamicCRCSkirtBone;
                    if (bone != null)
                        Apply(bone, bone.MagicaBoneCloth2, wind: 5f, inertia: skirtInertia);
                }
            }

            private void ApplyHair(TBody body)
            {
                foreach (var hair in body.GetComponentsInChildren<DynamicYureBone>())
                {
                    if (!hair.isActiveAndEnabled || !hair.IsMagicaCloth2Mode ||
                        (hair.mpn != MPN.hairf && hair.mpn != MPN.hairr && hair.mpn != MPN.hairt && hair.mpn != MPN.hairs))
                        continue;
                    var bone = hair.MagicaCloth2Controller;
                    // 乗員を基準にすると、高速移動が髪の瞬間移動と判定されなくなる。
                    if (bone != null && bone.IsInitialized)
                        Apply(bone, bone.Cloth, wind: 1.5f, inertia: 0.35f);
                }
            }

            private void Apply(IAnchorInertiaSwitchable bone, MagicaCloth2.MagicaCloth cloth, float wind, float? inertia)
            {
                if (cloth == null || !cloth.isActiveAndEnabled || bone.IsAnchorInertiaChanged)
                    return;
                var settings = cloth.SerializeData.wind;
                if (!inertia.HasValue && settings.movingWind >= wind)
                    return;
                if (!originals.ContainsKey(cloth))
                    originals.Add(cloth, (bone, settings.movingWind, wind, inertia));
                settings.movingWind = Mathf.Max(settings.movingWind, wind);
                if (inertia.HasValue)
                    bone.ChangeInertia(inertia.Value, anchor);
                else
                    cloth.SetParameterChange();
            }

            internal void Restore()
            {
                foreach (var entry in originals)
                {
                    var cloth = entry.Key;
                    var (bone, original, wind, inertia) = entry.Value;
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
