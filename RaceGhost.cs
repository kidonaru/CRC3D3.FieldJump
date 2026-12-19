using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using CrcMove.Controller;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CRC3D3.FieldJump
{
    internal readonly struct GhostFrame
    {
        internal readonly float Time;
        internal readonly Vector3 Position;
        internal readonly Quaternion Rotation;
        internal readonly Quaternion Board;
        internal readonly float Lift, Speed, Steer, Crouch;

        internal GhostFrame(float time, Vector3 position, Quaternion rotation, Quaternion board, float lift,
            float speed, float steer, float crouch)
        {
            Time = time;
            Position = position;
            Rotation = rotation;
            Board = board;
            Lift = lift;
            Speed = speed;
            Steer = steer;
            Crouch = crouch;
        }

        internal static GhostFrame Lerp(in GhostFrame a, in GhostFrame b, float t) => new GhostFrame(
            Mathf.Lerp(a.Time, b.Time, t), Vector3.Lerp(a.Position, b.Position, t),
            Quaternion.Slerp(a.Rotation, b.Rotation, t), Quaternion.Slerp(a.Board, b.Board, t),
            Mathf.Lerp(a.Lift, b.Lift, t), Mathf.Lerp(a.Speed, b.Speed, t), Mathf.Lerp(a.Steer, b.Steer, t),
            Mathf.Lerp(a.Crouch, b.Crouch, t));
    }

    internal sealed class GhostRun
    {
        private const int Version = 1;
        internal const int Rate = 30;
        internal int FinishMs;
        internal int[] SplitsMs;
        internal readonly List<GhostFrame> Frames = new List<GhostFrame>();
        private int cursor;

        internal static GhostRun Load(string path)
        {
            if (!File.Exists(path))
                return null;
            try
            {
                using var file = File.OpenRead(path);
                using var gzip = new GZipStream(file, CompressionMode.Decompress);
                using var reader = new BinaryReader(gzip);
                if (reader.ReadInt32() != Version)
                    return null;
                var run = new GhostRun { FinishMs = reader.ReadInt32(), SplitsMs = new int[reader.ReadInt32()] };
                for (int i = 0; i < run.SplitsMs.Length; i++)
                    run.SplitsMs[i] = reader.ReadInt32();
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                    run.Frames.Add(new GhostFrame(reader.ReadSingle(), ReadVector(reader), ReadRotation(reader),
                        ReadRotation(reader), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
                        reader.ReadSingle()));
                return run.Frames.Count > 0 ? run : null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("ゴーストを読み込めませんでした。" + ex.Message);
                return null;
            }
        }

        private static Vector3 ReadVector(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        private static Quaternion ReadRotation(BinaryReader reader) =>
            new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        internal void Save(string path)
        {
            using var file = File.Create(path);
            using var gzip = new GZipStream(file, CompressionMode.Compress);
            using var writer = new BinaryWriter(gzip);
            writer.Write(Version);
            writer.Write(FinishMs);
            writer.Write(SplitsMs.Length);
            foreach (int split in SplitsMs)
                writer.Write(split);
            writer.Write(Frames.Count);
            foreach (var frame in Frames)
            {
                writer.Write(frame.Time);
                Write(writer, frame.Position);
                Write(writer, frame.Rotation);
                Write(writer, frame.Board);
                writer.Write(frame.Lift);
                writer.Write(frame.Speed);
                writer.Write(frame.Steer);
                writer.Write(frame.Crouch);
            }
        }

        private static void Write(BinaryWriter writer, Vector3 v)
        {
            writer.Write(v.x);
            writer.Write(v.y);
            writer.Write(v.z);
        }

        private static void Write(BinaryWriter writer, Quaternion q)
        {
            writer.Write(q.x);
            writer.Write(q.y);
            writer.Write(q.z);
            writer.Write(q.w);
        }

        // 再生時刻は減らない前提で、前回の位置から探す。
        internal bool TryPose(float time, out GhostFrame frame)
        {
            if (time > Frames[Frames.Count - 1].Time)
            {
                frame = default;
                return false;
            }
            while (cursor + 1 < Frames.Count && Frames[cursor + 1].Time <= time)
                cursor++;
            var a = Frames[cursor];
            if (cursor + 1 == Frames.Count || time <= a.Time)
            {
                frame = a;
                return true;
            }
            var b = Frames[cursor + 1];
            frame = GhostFrame.Lerp(a, b, (time - a.Time) / (b.Time - a.Time));
            return true;
        }
    }

    internal sealed class GhostRider
    {
        private static readonly Color Tint = new Color(.55f, .85f, 1f, .4f);
        private readonly GameObject root = new GameObject("FieldJump.Ghost");
        private readonly RidePose pose;
        private readonly Scooter scooter;
        private readonly Material body, paint;

        internal GhostRider(PlayerMoveController player)
        {
            var source = player.maid.body0.m_trBones;
            var bones = new Dictionary<Transform, Transform>();
            var skeleton = Copy(source, root.transform, bones);
            skeleton.SetLocalPositionAndRotation(player.transform.InverseTransformPoint(source.position),
                Quaternion.Inverse(player.transform.rotation) * source.rotation);
            skeleton.localScale = source.lossyScale;
            pose = new RidePose(skeleton);

            scooter = new Scooter(root.transform);
            var parts = scooter.Root.GetComponentsInChildren<MeshRenderer>();
            paint = new Material(parts[0].sharedMaterial);
            RaceModels.Translucent(paint, depthWrite: true);
            foreach (var part in parts)
            {
                part.sharedMaterial = paint;
                part.shadowCastingMode = ShadowCastingMode.Off;
            }

            body = new Material(paint.shader);
            RaceModels.Translucent(body, depthWrite: true);
            foreach (var skin in source.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || skin.sharedMesh == null || !bones.TryGetValue(skin.transform, out var target) ||
                    Array.Exists(skin.sharedMaterials, m => m != null && m.shader.name.Contains("Mosaic")))
                    continue;
                var copy = target.gameObject.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = skin.sharedMesh;
                copy.bones = Array.ConvertAll(skin.bones, b => b != null && bones.TryGetValue(b, out var t) ? t : null);
                copy.rootBone = skin.rootBone != null && bones.TryGetValue(skin.rootBone, out var top) ? top : null;
                copy.localBounds = skin.localBounds;
                for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                    copy.SetBlendShapeWeight(i, skin.GetBlendShapeWeight(i));
                copy.shadowCastingMode = ShadowCastingMode.Off;
                copy.receiveShadows = false;
                var materials = new Material[skin.sharedMesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = body;
                copy.sharedMaterials = materials;
            }
        }

        private static Transform Copy(Transform source, Transform parent, Dictionary<Transform, Transform> map)
        {
            var copy = new GameObject(source.name).transform;
            copy.SetParent(parent, false);
            copy.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            copy.localScale = source.localScale;
            map.Add(source, copy);
            for (int i = 0; i < source.childCount; i++)
                Copy(source.GetChild(i), copy, map);
            return copy;
        }

        internal void Show(in GhostFrame frame, Vector3 player)
        {
            var transform = root.transform;
            float travel = Vector3.Dot(frame.Position - transform.position, transform.forward);
            root.SetActive(true);
            pose.Restore();
            transform.SetPositionAndRotation(frame.Position, frame.Rotation);
            scooter.Root.SetLocalPositionAndRotation(Vector3.up * frame.Lift, frame.Board);
            scooter.Animate(travel, frame.Steer);
            pose.Apply(scooter.Root, frame.Speed, frame.Steer, frame.Crouch);
            // 重なった自分の姿を隠さないよう、近づくほど薄くする。
            var tint = Tint;
            tint.a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 5f, Vector3.Distance(frame.Position, player)));
            body.SetColor("_BaseColor", tint);
            paint.SetColor("_BaseColor", tint);
        }

        internal void Hide() => root.SetActive(false);

        internal void Dispose()
        {
            Object.Destroy(root);
            Object.Destroy(body);
            Object.Destroy(paint);
        }
    }
}
