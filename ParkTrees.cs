using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CRC3D3.FieldJump
{
    internal sealed class ParkTrees
    {
        internal static readonly Vector3[] Centers =
        {
            new Vector3(-85, 3, -127), new Vector3(-53.5f, 3, -146.3f),
            new Vector3(-48.5f, 3, -190.5f), new Vector3(-41.5f, 3, -190.5f)
        };
        private readonly FieldGeometry geometry;
        private readonly Mesh mesh;
        private readonly ushort[] original;

        internal ParkTrees(FieldGeometry geometry)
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
            var areas = Array.ConvertAll(Centers, center => new Bounds(center, new Vector3(4f, 9f, 4f)));
            for (int i = 0; i < cut.Length; i += 3)
            {
                var point = renderer.transform.TransformPoint(vertices[triangles[i]]);
                if (Array.Exists(areas, area => area.Contains(point)))
                    cut[i + 1] = cut[i + 2] = cut[i];
            }
            Write(cut);
        }

        internal void Restore()
        {
            if (mesh != null)
                Write(original);
        }

        private void Write(ushort[] indices)
        {
            using (var buffer = mesh.GetIndexBuffer())
                buffer.SetData(indices);
            geometry.Refresh(mesh);
        }
    }
}
