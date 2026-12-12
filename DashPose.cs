using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class DashPose
    {
        private sealed class Bone
        {
            private readonly Transform joint;
            private readonly Transform end;
            private Quaternion takeoff;
            private Quaternion original;
            private float pitch;

            internal Bone(Transform joint, Transform end = null)
            {
                this.joint = joint;
                this.end = end;
            }

            internal void Capture(Transform player)
            {
                if (joint == null)
                    return;
                takeoff = Quaternion.Inverse(player.rotation) * joint.rotation;
                if (end != null)
                {
                    var axis = player.InverseTransformDirection(end.position - joint.position);
                    pitch = Mathf.Atan2(axis.z, -axis.y) * Mathf.Rad2Deg;
                }
            }

            internal void Apply(Transform player, float weight, float angle = 0f)
            {
                if (joint == null)
                    return;
                original = joint.localRotation;
                var target = end == null ? takeoff : Quaternion.AngleAxis(pitch - angle, Vector3.right) * takeoff;
                joint.rotation = Quaternion.Slerp(joint.rotation, player.rotation * target, weight);
            }

            internal void Restore()
            {
                if (joint != null)
                    joint.localRotation = original;
            }
        }

        private readonly Transform hips;
        private readonly Transform leftKnee;
        private readonly Transform rightKnee;
        private readonly Bone[] torso;
        private readonly Bone[] left;
        private readonly Bone[] right;
        private bool leftLeads;
        private Vector3 original;
        private Vector3 takeoff;
        private bool applied;

        internal DashPose(Transform[] bones)
        {
            Transform Find(string name) => System.Array.Find(bones, t => t.name == "Bip01" + name);
            Bone[] Side(string side) => new[]
            {
                new Bone(Find(side + "Thigh"), Find(side + "Calf")),
                new Bone(Find(side + "Calf"), Find(side + "Foot")),
                new Bone(Find(side + "Foot"), Find(side + "Toe0")),
                new Bone(Find(side + "UpperArm"), Find(side + "Forearm")),
                new Bone(Find(side + "Forearm"), Find(side + "Hand"))
            };
            hips = Find("");
            leftKnee = Find(" L Calf");
            rightKnee = Find(" R Calf");
            torso = new[]
            {
                new Bone(hips), new Bone(Find(" Pelvis")), new Bone(Find(" Spine")),
                new Bone(Find(" Spine0a")), new Bone(Find(" Spine1")), new Bone(Find(" Spine1a")),
                new Bone(Find(" L Clavicle")), new Bone(Find(" R Clavicle"))
            };
            left = Side(" L ");
            right = Side(" R ");
        }

        internal void Capture(Transform player)
        {
            if (hips == null || leftKnee == null || rightKnee == null)
                return;
            leftLeads = Vector3.Dot(leftKnee.position - rightKnee.position, player.forward) >= 0f;
            takeoff = hips.localPosition;
            foreach (var bone in torso) bone.Capture(player);
            foreach (var bone in left) bone.Capture(player);
            foreach (var bone in right) bone.Capture(player);
        }

        internal void Apply(Transform player, float weight, float lift, float reach)
        {
            if (hips == null || leftKnee == null || rightKnee == null || applied)
                return;
            original = hips.localPosition;
            hips.localPosition = Vector3.Lerp(original, takeoff, weight);
            foreach (var bone in torso) bone.Apply(player, weight);

            // 角度は鉛直下向きから進行方向を正とする。前脚と反対側の腕を振り上げる。
            var front = leftLeads ? left : right;
            var back = leftLeads ? right : left;
            front[0].Apply(player, weight, Mathf.Lerp(36f + 15f * lift, 18f, reach));
            front[1].Apply(player, weight, Mathf.Lerp(-33f + 10f * lift, 2f, reach));
            front[2].Apply(player, weight, Mathf.Lerp(47f, 83f, reach));
            back[0].Apply(player, weight, Mathf.Lerp(-17f + 22f * lift, -6f, reach));
            back[1].Apply(player, weight, Mathf.Lerp(-55f - 13f * lift, -28f, reach));
            back[2].Apply(player, weight, Mathf.Lerp(18f, 60f, reach));
            front[3].Apply(player, weight, Mathf.Lerp(-40f + 12f * lift, -14f, reach));
            front[4].Apply(player, weight, Mathf.Lerp(13f + 10f * lift, 31f, reach));
            back[3].Apply(player, weight, Mathf.Lerp(27f - 9f * lift, 8f, reach));
            back[4].Apply(player, weight, Mathf.Lerp(98f - 11f * lift, 55f, reach));
            applied = true;
        }

        internal void Restore()
        {
            if (!applied)
                return;
            applied = false;
            if (hips != null)
                hips.localPosition = original;
            foreach (var bone in torso) bone.Restore();
            foreach (var bone in left) bone.Restore();
            foreach (var bone in right) bone.Restore();
        }
    }
}
