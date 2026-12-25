using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class Scooter
    {
        private const float Radius = .12f;
        private static readonly Material paint;
        private const float RearZ = -.49f;
        internal const float Extension = .494f;
        internal const float WheelspinSpeed = 20f;
        private static readonly Mesh body, fork, wheel, tandemBody;
        private readonly Transform steering, front, rear;
        private float crouch;
        internal Transform Root { get; }
        internal float Downhill { get; private set; }
        internal float Pitch { get; private set; }

        static Scooter()
        {
            using var stream = typeof(Scooter).Assembly.GetManifestResourceStream("Scooter.mesh.gz");
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            using var reader = new BinaryReader(new BufferedStream(gzip));
            var palette = new Texture2D(256, 64, TextureFormat.RGB24, false)
            {
                hideFlags = HideFlags.DontUnloadUnusedAsset,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            palette.LoadRawTextureData(reader.ReadBytes(palette.width * palette.height * 3));
            palette.Apply(false, true);

            var shader = System.Array.Find(Resources.FindObjectsOfTypeAll<Shader>(),
                s => s.name == "Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
            paint = new Material(shader) { hideFlags = HideFlags.DontUnloadUnusedAsset };
            paint.SetTexture("_BaseMap", palette);
            paint.SetColor("_BaseColor", Color.white);
            body = ReadMesh(reader);
            fork = ReadMesh(reader);
            wheel = ReadMesh(reader);
            tandemBody = ReadMesh(reader);
        }

        private static Mesh ReadMesh(BinaryReader reader)
        {
            var vertices = new Vector3[reader.ReadInt32()];
            var triangles = new int[reader.ReadInt32()];
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
            for (int i = 0; i < triangles.Length; i++)
                triangles[i] = reader.ReadUInt16();

            var mesh = new Mesh
            {
                hideFlags = HideFlags.DontUnloadUnusedAsset,
                vertices = vertices,
                uv = uv,
                triangles = triangles
            };
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal Scooter(Transform player)
        {
            Root = Part("Scooter", body, player, 0, 0);
            steering = Part("Steering", fork, Root, 0, .42f);
            front = Part("Wheel", wheel, steering, Radius, .055f);
            rear = Part("Wheel", wheel, Root, Radius, RearZ);
        }

        internal void SetTandem(bool tandem)
        {
            if (Root == null)
                return;
            Root.GetComponent<MeshFilter>().sharedMesh = tandem ? tandemBody : body;
            rear.localPosition = new Vector3(0, Radius, tandem ? RearZ - Extension : RearZ);
        }

        private static Transform Part(string name, Mesh mesh, Transform parent, float y, float z)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = new Vector3(0, y, z);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return part.transform;
        }

        internal void Align(FieldFloor floor, float roll)
        {
            var player = Root.parent;
            var feet = player.position;
            var forward = player.forward;
            float targetPitch = 0f;
            float lift = 0f;
            float frontZ = steering.localPosition.z + front.localPosition.z;
            float clearance = floor == null ? frontZ + .2f : 0f;
            if (floor != null)
            {
                (float z, float y) Support(float z, float above)
                {
                    float below = Mathf.Abs(z) + .2f;
                    if (floor.Find(feet + forward * z, above, below, out float y))
                        return (z, y);
                    z *= .5f;
                    return floor.Find(feet + forward * z, above, below, out y) ? (z, y) : (0f, feet.y);
                }

                var back = Support(rear.localPosition.z, -rear.localPosition.z + .2f);
                var nose = Support(frontZ, back.y < feet.y - .01f ? 1f : frontZ + .2f);
                if (nose.z > back.z)
                {
                    float slope = (nose.y - back.y) / (nose.z - back.z);
                    targetPitch = Mathf.Clamp(-Mathf.Atan(slope) * Mathf.Rad2Deg, -45f, 45f);
                    lift = Mathf.Clamp(back.y - back.z * slope - feet.y, 0f, .2f);
                    clearance = .25f + Mathf.Max(0f, Mathf.Max(nose.y, back.y) - feet.y);
                    if (nose.z < frontZ && slope > 0f)
                        clearance = Mathf.Max(clearance, 1f);
                }
            }
            Downhill = Mathf.Abs(targetPitch) < .5f ? 0f : Mathf.Sin(targetPitch * Mathf.Deg2Rad);
            Pitch = Mathf.Lerp(Pitch, targetPitch, 1f - Mathf.Exp(-24f * Time.deltaTime));
            Root.localRotation = Quaternion.Euler(Pitch, 0f, roll);
            // 階段の角をまたぐ間は、両輪を結ぶカプセルでデッキの食い込みも防ぐ。
            if (clearance > 0f && (targetPitch != 0f || Mathf.Abs(Pitch) > .01f || lift > 0f))
            {
                clearance += Root.position.y + Radius - Mathf.Min(front.position.y, rear.position.y);
                var offset = feet - Root.position + Vector3.up * clearance;
                if (Physics.CapsuleCast(front.position + offset, rear.position + offset, Radius,
                    Vector3.down, out var hit, clearance, FieldFloor.GroundMask, QueryTriggerInteraction.Ignore)
                    && hit.distance > 0f)
                    lift = Mathf.Max(lift, clearance - hit.distance);
            }
            Root.localPosition = Vector3.up * lift;
        }

        internal void Animate(float distance, float steer)
        {
            steering.localRotation = Quaternion.Euler(0, steer * 14f, 0);
            SpinRear(distance);
            front.localRotation = rear.localRotation;
        }

        internal float Rev(bool revving)
        {
            if (revving)
                SpinRear(WheelspinSpeed * Time.deltaTime);
            return crouch = Mathf.MoveTowards(crouch, revving ? .5f : 0f, 3f * Time.deltaTime);
        }

        private void SpinRear(float distance) =>
            rear.localRotation *= Quaternion.Euler(distance / Radius * Mathf.Rad2Deg, 0, 0);

        internal void Destroy()
        {
            if (Root != null)
                Object.Destroy(Root.gameObject);
        }
    }
}
