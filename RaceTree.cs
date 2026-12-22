using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CRC3D3.FieldJump
{
    // 公園の出口をふさぐ木だけを、まとめメッシュから一時的に外す。
    internal sealed class RaceTree
    {
        private static readonly Vector3 center = new Vector3(-41.5f, 3f, -190.5f);
        private readonly FieldGeometry geometry;
        private readonly Mesh mesh;
        private readonly ushort[] original;
        private readonly List<Collider> trunks = new List<Collider>();

        internal RaceTree(FieldGeometry geometry)
        {
            this.geometry = geometry;
            var renderer = Array.Find(Object.FindObjectsOfType<MeshRenderer>(), r => r.name == "crc_AmusementArea_AtC_001");
            var source = renderer?.GetComponent<MeshFilter>().sharedMesh;
            if (source == null || source.indexFormat != IndexFormat.UInt16)
                return;
            var shape = FieldGeometry.ReadGeometry(source);
            if (shape == null)
                return;
            var vertices = shape.vertices;
            var triangles = shape.triangles;
            Object.Destroy(shape);

            mesh = source;
            original = new ushort[triangles.Length];
            using (var buffer = mesh.GetIndexBuffer())
                buffer.GetData(original);
            var cut = (ushort[])original.Clone();
            var area = new Bounds(center, new Vector3(4f, 9f, 4f));
            for (int i = 0; i < cut.Length; i += 3)
                if (area.Contains(renderer.transform.TransformPoint(vertices[triangles[i]])))
                    cut[i + 1] = cut[i + 2] = cut[i];
            Write(cut);

            foreach (var trunk in Physics.OverlapSphere(center, .5f, FieldFloor.GroundMask, QueryTriggerInteraction.Ignore))
            {
                trunk.enabled = false;
                trunks.Add(trunk);
            }
        }

        internal void Restore()
        {
            if (mesh != null)
                Write(original);
            foreach (var trunk in trunks)
                if (trunk != null)
                    trunk.enabled = true;
        }

        private void Write(ushort[] indices)
        {
            using (var buffer = mesh.GetIndexBuffer())
                buffer.SetData(indices);
            geometry.Refresh(mesh);
        }
    }
}
