using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class JumpPose
    {
        private readonly struct Joint
        {
            public readonly Transform Bone;
            public readonly float Crouch;
            public readonly float? AirAngle;
            public readonly Transform End;
            public readonly Vector3 FallDirection;
            public readonly bool IsArm;

            public Joint(Transform bone, float crouch, float? airAngle = null,
                Transform end = null, Vector3 fallDirection = default, bool isArm = false)
            {
                Bone = bone;
                Crouch = crouch;
                AirAngle = airAngle;
                End = end;
                FallDirection = fallDirection;
                IsArm = isArm;
            }
        }

        internal Transform Root { get; }
        internal DashPose Dash { get; }
        private readonly Transform hips;
        private readonly Joint[] joints;
        private readonly Quaternion[] rotations;
        private Vector3 position;
        private bool applied;

        internal JumpPose(Transform root)
        {
            Root = root;
            var bones = root.GetComponentsInChildren<Transform>(true);
            Transform Find(string name) => System.Array.Find(bones, t => t.name == "Bip01" + name);
            Dash = new DashPose(bones);
            hips = Find("");
            joints = new[]
            {
                new Joint(Dash.Spine, -12f),
                new Joint(Find(" L Thigh"), -22f, -60f, Find(" L Calf"), new Vector3(-0.13f, -1f, 0.55f)),
                new Joint(Find(" R Thigh"), -22f, -10f, Find(" R Calf"), new Vector3(0.15f, -1f, 0.12f)),
                new Joint(Find(" L Calf"), 44f, 81f, Find(" L Foot"), new Vector3(0f, -1f, -0.22f)),
                new Joint(Find(" R Calf"), 44f, 51f, Find(" R Foot"), new Vector3(0f, -1f, -0.55f)),
                new Joint(Find(" L Foot"), -22f, 0f, Find(" L Toe0"), new Vector3(0f, -0.6f, 1f)),
                new Joint(Find(" R Foot"), -22f, -13f, Find(" R Toe0"), new Vector3(0f, -0.85f, 1f)),
                new Joint(Find(" L UpperArm"), -18f, -42f, Find(" L Forearm"), new Vector3(-1f, -0.45f, -0.2f), isArm: true),
                new Joint(Find(" R UpperArm"), -18f, 21f, Find(" R Forearm"), new Vector3(1f, -0.55f, 0.12f), isArm: true),
                new Joint(Find(" L Forearm"), 8f, 33f, Find(" L Hand"), new Vector3(-1f, 0.12f, 0.45f), isArm: true),
                new Joint(Find(" R Forearm"), 8f, 53f, Find(" R Hand"), new Vector3(1f, 0.05f, 0.65f), isArm: true)
            };
            rotations = new Quaternion[joints.Length];
        }

        internal void Apply(float crouch, float tuck, Transform actor, float fall, float armFall, bool keepTorso)
        {
            if (hips == null || applied || (crouch == 0f && tuck == 0f && fall == 0f && armFall == 0f))
                return;
            position = hips.localPosition;
            hips.position -= Vector3.up * (0.075f * crouch);
            for (int i = 0; i < joints.Length; i++)
            {
                var joint = joints[i];
                if (joint.Bone == null)
                    continue;
                rotations[i] = joint.Bone.localRotation;
                float offset = keepTorso && joint.Bone == Dash.Spine ? 0f : joint.Crouch * crouch;
                if (tuck > 0f && joint.AirAngle is float target)
                    offset = Mathf.Lerp(offset, Mathf.DeltaAngle(joint.Bone.localEulerAngles.z, target), tuck);
                joint.Bone.localRotation *= Quaternion.AngleAxis(offset, Vector3.forward);
                float weight = joint.IsArm ? armFall : fall;
                if (weight > 0f && joint.End != null)
                {
                    var direction = joint.End.position - joint.Bone.position;
                    var align = Quaternion.FromToRotation(direction, actor.rotation * joint.FallDirection);
                    joint.Bone.rotation = Quaternion.Slerp(Quaternion.identity, align, weight) * joint.Bone.rotation;
                }
            }
            applied = true;
        }

        // Animator が画面外で更新を省いたフレームでも姿勢を累積させない。
        internal void Restore()
        {
            if (!applied)
            {
                Dash.Restore();
                return;
            }
            applied = false;
            if (hips != null)
                hips.localPosition = position;
            for (int i = 0; i < joints.Length; i++)
                if (joints[i].Bone != null)
                    joints[i].Bone.localRotation = rotations[i];
            Dash.Restore();
        }
    }
}
