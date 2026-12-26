using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal struct RideMotion
    {
        internal const float TurnRate = 180f;
        internal const float Brake = 24f;
        internal const float Acceleration = 10f;
        internal const float DriftStartSpeed = 6f;
        internal const float ReverseSpeed = 3f;
        internal const float FieldTopSpeed = 40f;
        internal const float RaceTurnLimit = 100f / 3.6f;
        internal const float MinGripRate = 100f;
        internal const float MinLaunchSpeed = 3f;
        private const float CruiseSpeed = 10f;
        private const float MinGripSpeed = 30f;
        private const float TopSpeedTurnRate = 30f;
        private const float CoastDeceleration = 6f;

        internal float Speed, TravelYaw, Steer;
        internal bool Rebounding;
        internal Vector3 Velocity
        {
            get => Quaternion.Euler(0f, TravelYaw, 0f) * Vector3.forward * Speed;
            set
            {
                float magnitude = value.magnitude;
                if (magnitude > .01f)
                    TravelYaw = Mathf.Atan2(value.x, value.z) * Mathf.Rad2Deg;
                Speed = Mathf.Min(magnitude, Plugin.RaceTopSpeed);
                Rebounding = false;
            }
        }

        internal void Accelerate(Vector2 input, float dt, float top, bool dash)
        {
            float throttle = Mathf.Clamp01(input.magnitude);
            float target = input.y < 0f ? -ReverseSpeed : throttle * (dash ? top : CruiseSpeed);
            Speed = Mathf.MoveTowards(Speed, target, (target * Speed < 0f ? Brake : Acceleration) * dt);
        }

        internal float Step(float yaw, float angle, Vector2 input, float dt, bool racing, bool onRoad,
            bool dash = true, float downhill = 0f)
        {
            float top = racing ? Plugin.RaceTopSpeed : FieldTopSpeed;
            float initialSlip = Mathf.DeltaAngle(TravelYaw, yaw);
            bool sliding = Mathf.Abs(Speed * Mathf.Sin(initialSlip * Mathf.Deg2Rad)) >= DriftStartSpeed;
            float limit = TurnRate * dt;
            if (racing && onRoad && Speed > RaceTurnLimit && !sliding)
            {
                float speedRatio = Mathf.InverseLerp(RaceTurnLimit, top, Speed);
                limit = Mathf.Lerp(TurnRate, TopSpeedTurnRate, speedRatio) * dt;
            }
            float turn = Mathf.Clamp(angle, -limit, limit);
            yaw += turn;
            if (onRoad)
            {
                if (Rebounding && input.y >= 0f)
                    Speed = Mathf.MoveTowards(Speed, 0f, CoastDeceleration * dt);
                else if (input == Vector2.zero)
                {
                    if (Speed * downhill <= 0f)
                        Speed = Mathf.MoveTowards(Speed, 0f, CoastDeceleration * dt);
                    Speed = Mathf.Clamp(Speed + downhill * dt, -ReverseSpeed, top);
                }
                else
                    Accelerate(input, dt, top, dash);

                Rebounding &= Speed < 0f && input.y >= 0f;
                float gripRate = Mathf.Lerp(240f, MinGripRate, Mathf.InverseLerp(CruiseSpeed, MinGripSpeed, Speed));
                TravelYaw = Mathf.Abs(Speed) < 1f ? yaw : Mathf.MoveTowardsAngle(TravelYaw, yaw, gripRate * dt);
            }
            float slip = Mathf.DeltaAngle(TravelYaw, yaw);
            float lean = Mathf.Clamp(turn / limit + slip / 45f, -1f, 1f);
            Steer = Mathf.MoveTowards(Steer, lean, 5f * dt);
            return turn;
        }

        internal static float DriftEntrySpeed => Mathf.Lerp(RaceTurnLimit, Plugin.RaceTopSpeed,
            Mathf.InverseLerp(TurnRate, TopSpeedTurnRate, MinGripRate));

        internal static float CornerSpeed(Vector3 before, Vector3 point, Vector3 after)
        {
            var incoming = Vector3.ProjectOnPlane(point - before, Vector3.up);
            var outgoing = Vector3.ProjectOnPlane(after - point, Vector3.up);
            float radius = (incoming + outgoing).magnitude /
                (2f * Mathf.Sin(Vector3.Angle(incoming, outgoing) * Mathf.Deg2Rad));
            return MinGripRate * Mathf.Deg2Rad * radius;
        }

        internal static float BrakingSpeed(float limit, float room) =>
            Mathf.Sqrt(limit * limit + 2f * Brake * room);

        internal float LaunchSpeed(float slope)
        {
            float vertical = Speed * slope / Mathf.Sqrt(1f + slope * slope);
            return Speed >= 8f && vertical >= MinLaunchSpeed ? vertical : 0f;
        }
    }
}
