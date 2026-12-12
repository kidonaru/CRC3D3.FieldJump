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

            public Joint(Transform bone, float crouch, float? airAngle = null)
            {
                Bone = bone;
                Crouch = crouch;
                AirAngle = airAngle;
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
                new Joint(Find(" Spine"), -12f),
                new Joint(Find(" L Thigh"), -22f, -60f),
                new Joint(Find(" R Thigh"), -22f, -10f),
                new Joint(Find(" L Calf"), 44f, 81f),
                new Joint(Find(" R Calf"), 44f, 51f),
                new Joint(Find(" L Foot"), -22f, 0f),
                new Joint(Find(" R Foot"), -22f, -13f),
                new Joint(Find(" L UpperArm"), -18f, -42f),
                new Joint(Find(" R UpperArm"), -18f, 21f),
                new Joint(Find(" L Forearm"), 8f, 33f),
                new Joint(Find(" R Forearm"), 8f, 53f)
            };
            rotations = new Quaternion[joints.Length];
        }

        internal void Apply(float crouch, float tuck)
        {
            if (hips == null || applied)
                return;
            position = hips.localPosition;
            hips.position -= Vector3.up * (0.075f * crouch);
            for (int i = 0; i < joints.Length; i++)
            {
                var joint = joints[i];
                if (joint.Bone == null)
                    continue;
                rotations[i] = joint.Bone.localRotation;
                float offset = joint.Crouch * crouch;
                if (tuck > 0f && joint.AirAngle is float target)
                    offset = Mathf.Lerp(offset, Mathf.DeltaAngle(joint.Bone.localEulerAngles.z, target), tuck);
                joint.Bone.localRotation *= Quaternion.AngleAxis(offset, Vector3.forward);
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
