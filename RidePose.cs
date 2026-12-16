using System.Collections.Generic;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class RidePose
    {
        private sealed class Side
        {
            private readonly int sign;
            private readonly Transform thigh, calf, foot, arm, forearm, hand;

            internal Side(int sign, System.Func<string, Transform> find)
            {
                this.sign = sign;
                thigh = find("Thigh");
                calf = find("Calf");
                foot = find("Foot");
                arm = find("UpperArm");
                forearm = find("Forearm");
                hand = find("Hand");
            }

            internal float LegLength => Vector3.Distance(thigh.position, calf.position)
                + Vector3.Distance(calf.position, foot.position);

            internal void Apply(Transform board, Quaternion bar, RidePose rider)
            {
                var ankle = new Vector3(sign * 0.025f, rider.ankleHeight,
                    rider.offset + (sign < 0 ? 0.085f : -0.215f));
                Reach(thigh, calf, foot, board.TransformPoint(ankle),
                    board.TransformDirection(sign * 0.2f, 0f, 1f));
                foot.rotation = board.rotation * Quaternion.Euler(rider.footPitch, sign * 8f, 0f)
                    * Quaternion.Euler(0f, 90f, 90f);

                if (rider.driver != null)
                {
                    var back = rider.driver.spine.position + board.TransformDirection(sign * 0.1f, 0.05f, -0.105f);
                    Reach(arm, forearm, hand, back, board.TransformDirection(sign * 0.75f, -1f, -0.2f));
                    hand.rotation = board.rotation * Quaternion.AngleAxis(sign * 12f, Vector3.forward)
                        * Quaternion.LookRotation(Vector3.left, Vector3.forward);
                    return;
                }

                var wrist = new Vector3(0f, 1.23f, 0.42f) + bar * new Vector3(sign * 0.22f, 0.035f, -0.079f);
                Reach(arm, forearm, hand, board.TransformPoint(wrist),
                    board.TransformDirection(sign * 0.48f, -1f, -0.7f));
                hand.rotation = board.rotation * bar * Quaternion.LookRotation(Vector3.left, Vector3.down);
            }

            private static void Reach(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 bend)
            {
                var delta = target - upper.position;
                float a = Vector3.Distance(upper.position, lower.position);
                float b = Vector3.Distance(lower.position, end.position);
                float d = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + 0.001f, a + b);
                float along = (a * a - b * b + d * d) / (2f * d);
                float height = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                var axis = delta.normalized;
                var normal = Vector3.Cross(bend, axis);
                var joint = axis * along + Vector3.Cross(axis, normal).normalized * height;

                // Bip01 の四肢はローカル -X が末端方向、+Z が屈曲軸。
                upper.rotation = Quaternion.LookRotation(normal, Vector3.Cross(joint, normal));
                lower.rotation = Quaternion.LookRotation(normal, Vector3.Cross(delta - joint, normal));
            }
        }

        internal Transform Root { get; }
        private readonly RidePose driver;
        private readonly float offset, ankleHeight, footPitch;
        private readonly Transform hips, pelvis, spine, neck, head;
        private readonly Side left, right;
        private readonly List<Transform> joints = new List<Transform>();
        private readonly List<(Transform bone, Quaternion rotation)> fixedPose = new List<(Transform, Quaternion)>();
        private readonly Quaternion[] rotations;
        private Vector3 position;
        private bool applied;

        internal RidePose(Transform root, RidePose driver = null, bool highHeels = false)
        {
            Root = root;
            this.driver = driver;
            offset = driver == null ? 0f : -Scooter.Extension;
            ankleHeight = highHeels ? 0.264f : 0.24f;
            footPitch = highHeels ? 25f : 0f;
            var bones = root.GetComponentsInChildren<Transform>(true);
            Transform Find(string name)
            {
                var bone = System.Array.Find(bones, t => t.name == "Bip01" + name);
                joints.Add(bone);
                return bone;
            }

            Side CreateSide(int sign)
            {
                Transform FindSide(string name) => Find((sign < 0 ? " L " : " R ") + name);
                fixedPose.Add((FindSide("Clavicle"), Quaternion.Euler(0f, sign * 90f, 160f)));
                float grip = driver == null ? 1f : 0.18f;
                for (int i = 0; i <= 4; i++)
                {
                    string finger = "Finger" + i;
                    fixedPose.Add((FindSide(finger), i == 0
                        ? Quaternion.Euler(-sign * 67f, sign * 68f, -55f)
                        : Quaternion.Euler(0f, 0f, -72f * grip)));
                    fixedPose.Add((FindSide(finger + "1"), Quaternion.Euler(0f, 0f, i == 0 ? -24f : -78f * grip)));
                    fixedPose.Add((FindSide(finger + "2"), Quaternion.Euler(0f, 0f, i == 0 ? -32f : -50f * grip)));
                }
                return new Side(sign, FindSide);
            }

            hips = Find("");
            pelvis = Find(" Pelvis");
            spine = Find(" Spine");
            fixedPose.Add((Find(" Spine0a"), Quaternion.Euler(0f, 0f, 6f)));
            fixedPose.Add((Find(" Spine1"), Quaternion.Euler(0f, 0f, 4f)));
            fixedPose.Add((Find(" Spine1a"), Quaternion.Euler(0f, 0f, -3f)));
            neck = Find(" Neck");
            head = Find(" Head");
            left = CreateSide(-1);
            right = CreateSide(1);
            rotations = new Quaternion[joints.Count];
        }

        internal void Apply(Transform board, float speed, float steer, float crouch)
        {
            if (applied)
                return;
            for (int i = 0; i < joints.Count; i++)
            {
                if (joints[i] == null)
                    return;
                rotations[i] = joints[i].localRotation;
            }
            position = hips.localPosition;
            applied = true;

            float time = Time.time - (driver == null ? 0f : 0.32f);
            float weight = (0.6f + speed * 0.4f) * Mathf.Clamp01(1f - crouch * 2f);
            float breath = weight * Mathf.Sin(time * 2.1f);
            float sway = weight * Mathf.Sin(time * 1.7f);
            float height = ankleHeight + left.LegLength - 0.05f - speed * 0.035f - crouch * 0.135f;
            hips.position = board.TransformPoint(steer * 0.02f + sway * 0.008f, height + breath * 0.011f,
                offset - 0.055f - crouch * 0.055f);
            hips.rotation = board.rotation * Quaternion.Euler(-90f, 0f, 90f);
            var upright = board.rotation * Quaternion.Euler(0f, -90f, -90f);
            pelvis.rotation = board.rotation * Quaternion.Euler(0f, -72f, -90f);
            float lean = 10f + speed * 11f + crouch * 10f - breath * 1.2f;
            if (driver != null)
                lean += 12f;
            spine.rotation = board.rotation * Quaternion.Euler(lean, steer * 10f + sway, -steer * 4f)
                * Quaternion.Euler(0f, -90f, -94f);
            foreach (var pose in fixedPose)
                pose.bone.localRotation = pose.rotation;
            neck.rotation = Quaternion.AngleAxis(12f + lean * 0.35f, board.right) * upright;
            head.rotation = board.rotation * Quaternion.Euler(8f + lean * 0.15f - breath * 0.6f, steer * 18f - sway, 0f)
                * Quaternion.Euler(0f, -90f, -90f);
            var bar = Quaternion.Euler(0f, steer * 14f, 0f);
            left.Apply(board, bar, this);
            right.Apply(board, bar, this);
        }

        internal void Restore()
        {
            if (!applied)
                return;
            applied = false;
            if (hips != null)
                hips.localPosition = position;
            for (int i = 0; i < joints.Count; i++)
                if (joints[i] != null)
                    joints[i].localRotation = rotations[i];
        }
    }
}
