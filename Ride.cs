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
        private readonly CameraMain camera;
        private readonly float initialDistance, initialPitch;
        private RidePose pose;
        private float speed;
        private float steer;

        internal Ride(PlayerMoveController player)
        {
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
        }

        internal float Drive(PlayerMoveController player, bool airborne)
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

        internal void Apply(Transform root, float bend)
        {
            if (pose == null || pose.Root != root)
                pose = new RidePose(root);
            float ratio = Mathf.Clamp01(speed / TopSpeed);
            scooter.Root.localRotation = Quaternion.Euler(0f, 0f, -steer * ratio * 12f);
            pose.Apply(scooter.Root, ratio, steer, bend);
        }

        internal void Restore() => pose?.Restore();

        internal void Destroy()
        {
            Restore();
            scooter.Destroy();
            if (camera == null)
                return;
            if (Mathf.Approximately(camera.distance, ViewDistance))
                camera.distance = initialDistance;
            if (Mathf.Approximately(camera.aroundAngle.y, ViewPitch))
                camera.aroundAngle = new Vector2(camera.aroundAngle.x, initialPitch);
        }
    }
}
