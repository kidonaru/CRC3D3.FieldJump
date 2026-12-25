using System.Collections.Generic;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed partial class StreetRace
    {
        private const float BumpVelocityChange = 2f;
        private readonly RaycastHit[] obstacles = new RaycastHit[16];

        private bool Obstacle(Vector3 position, Vector3 offset, out Vector3 normal, out float travel)
        {
            normal = Vector3.zero;
            travel = offset.magnitude;
            if (travel < .00001f)
                return false;

            var controller = player.CharacterController;
            float radius = controller.radius;
            float skin = controller.skinWidth;
            var bottom = position + Vector3.up * (controller.stepOffset + radius);
            var top = position + Vector3.up * (controller.height - radius);
            var direction = offset / travel;
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, direction, obstacles,
                travel + skin, FieldFloor.GroundMask | 1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = obstacles[i];
                // 始点ですでに坂と重なる場合、キャストの法線は進行方向の真逆になる。
                if (hit.distance == 0f && hit.point == Vector3.zero)
                    continue;
                if (hit.distance >= travel + skin || hit.normal.y < -.3f ||
                    hit.normal.y >= Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad) ||
                    Vector3.Dot(hit.normal, direction) >= -.001f || hit.collider is CharacterController ||
                    hit.collider.GetComponentInParent<Maid>() != null)
                    continue;
                normal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                travel = Mathf.Max(0f, hit.distance - skin);
            }
            return normal != Vector3.zero;
        }

        private Vector3 ResolveContacts(List<Opponent> racers, Vector3 rider, bool withPlayer)
        {
            var push = Vector3.zero;
            for (int i = 0; i < racers.Count; i++)
            {
                var a = racers[i];
                if (a.Finish > 0f)
                    continue;
                for (int j = i + 1; j < racers.Count; j++)
                {
                    var b = racers[j];
                    if (b.Finish > 0f)
                        continue;
                    var shift = Contact(a.Position - b.Position, ref a.Motion, ref b.Motion);
                    if (shift == Vector3.zero)
                        continue;
                    a.Move(shift);
                    b.Move(-shift);
                }
                if (!withPlayer)
                    continue;

                var delta = rider + push - a.Position;
                if (jump.Ride.Passenger != null)
                {
                    var forward = transform.forward;
                    delta -= forward * Mathf.Clamp(Vector3.Dot(delta, forward), 0f, Scooter.Extension);
                }
                var before = jump.Ride.RaceMotion.Velocity;
                var separation = Contact(delta, ref jump.Ride.RaceMotion, ref a.Motion);
                if ((jump.Ride.RaceMotion.Velocity - before).magnitude > BumpVelocityChange)
                    Say(RaceScene.Bump);
                if (separation != Vector3.zero)
                {
                    push += separation;
                    a.Move(-separation);
                }
            }
            return push;
        }

        private static Vector3 Contact(Vector3 delta, ref RideMotion a, ref RideMotion b)
        {
            const float width = .86f;
            if (Mathf.Abs(delta.y) > 1.4f)
                return Vector3.zero;
            delta.y = 0f;
            if (delta.sqrMagnitude >= width * width)
                return Vector3.zero;

            var va = a.Velocity;
            var vb = b.Velocity;
            var relative = va - vb;
            var normal = delta.normalized;
            var before = delta - relative / TickRate;
            if (Vector3.Dot(before, delta) <= 0f)
                normal = before == Vector3.zero ? Vector3.right : before.normalized;
            float closing = -Vector3.Dot(relative, normal);
            if (closing > 0f)
            {
                var impulse = normal * (closing * .55f);
                a.Velocity = va + impulse;
                b.Velocity = vb - impulse;
            }
            return normal * ((width - Vector3.Dot(delta, normal)) * .5f);
        }
    }
}
