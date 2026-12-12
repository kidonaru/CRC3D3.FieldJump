using System.Collections.Generic;
using CrcMove;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class ParkBoundary
    {
        private readonly Collider[] nearby = new Collider[16];
        private readonly List<BoxCollider> crossed = new List<BoxCollider>();
        private CharacterController player;

        internal void AllowCrossing(CharacterController controller, FieldFloor floor)
        {
            var feet = controller.transform.position;
            int count = Physics.OverlapSphereNonAlloc(feet, controller.radius + 0.65f, nearby,
                FieldFloor.GroundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!(nearby[i] is BoxCollider wall) || crossed.Contains(wall) ||
                    !CanCross(wall, controller, floor, feet))
                    continue;

                player = controller;
                Physics.IgnoreCollision(player, wall);
                crossed.Add(wall);
            }
        }

        // 公園の段差に沿う薄い境界壁だけ、両側の床を越えた高さで通す。
        internal static bool CanCross(BoxCollider wall, CharacterController controller, FieldFloor floor, Vector3 feet)
        {
            if (wall.bounds.size.y < 10f || wall.transform.parent == null || wall.transform.parent.name != "kabe" ||
                wall.GetComponentInParent<MoveBG>()?.BGData?.uniqueName != "SquarePark" ||
                Physics.GetIgnoreCollision(controller, wall))
                return false;

            float thickness = Mathf.Abs(wall.size.z * wall.transform.lossyScale.z);
            if (thickness > 1f)
                return false;
            var normal = wall.transform.forward;
            var center = feet + normal * Vector3.Dot(wall.bounds.center - feet, normal);
            var offset = normal * (thickness * 0.5f + controller.radius);
            return floor.Find(center - offset, 0.1f, 4f, out float a) &&
                   floor.Find(center + offset, 0.1f, 4f, out float b) &&
                   Mathf.Abs(a - b) >= 0.5f && feet.y >= Mathf.Max(a, b) + controller.skinWidth;
        }

        internal void Restore()
        {
            if (player != null)
                foreach (var wall in crossed)
                    if (wall != null)
                        Physics.IgnoreCollision(player, wall, false);
            crossed.Clear();
        }
    }
}
