using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CRC3D3.FieldJump
{
    internal sealed class ParkTrees
    {
        private readonly FieldGeometry geometry;
        private readonly Mesh mesh;
        private readonly ushort[] original;

        internal ParkTrees(Vector3[] centers, FieldGeometry geometry)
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
            var areas = Array.ConvertAll(centers, center => new Bounds(center, new Vector3(4f, 9f, 4f)));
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
