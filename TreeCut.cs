using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CRC3D3.FieldJump
{
    internal sealed class TreeCut
    {
        private readonly FieldGeometry geometry;
        private readonly Mesh mesh;
        private readonly byte[] original;

        internal TreeCut(MeshRenderer renderer, Course.Tree[] trees, FieldGeometry geometry)
        {
            this.geometry = geometry;
            var source = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            var shape = source == null ? null : FieldGeometry.ReadGeometry(source);
            if (shape == null)
                return;
            var vertices = shape.vertices;
            var triangles = shape.triangles;
            Object.Destroy(shape);

            mesh = source;
            int stride;
            using (var buffer = mesh.GetIndexBuffer())
            {
                stride = buffer.stride;
                original = new byte[buffer.count * stride];
                buffer.GetData(original);
            }
            var cut = (byte[])original.Clone();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var point = renderer.transform.TransformPoint(vertices[triangles[i]]);
                if (!Array.Exists(trees, t => Covers(t, point)))
                    continue;
                Buffer.BlockCopy(cut, i * stride, cut, (i + 1) * stride, stride);
                Buffer.BlockCopy(cut, i * stride, cut, (i + 2) * stride, stride);
            }
            Write(cut);
        }

        private static bool Covers(Course.Tree tree, Vector3 point)
        {
            var offset = point - tree.At;
            return Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.z)) <= tree.Width * .5f &&
                offset.y >= -4.5f && offset.y <= 12f;
        }

        internal void Restore()
        {
            if (mesh != null)
                Write(original);
        }

        private void Write(byte[] indices)
        {
            using (var buffer = mesh.GetIndexBuffer())
                buffer.SetData(indices);
            geometry.Refresh(mesh);
        }
    }
}
