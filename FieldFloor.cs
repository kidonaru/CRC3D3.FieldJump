using System.Collections.Generic;
using CrcMove;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace CRC3D3.FieldJump
{
    // 背景の描画メッシュはゲームの物理環境に干渉しない別シーンで調べる。
    internal sealed class FieldGeometry
    {
        private const int CameraLayer = 1;
        private readonly List<MeshRenderer> surfaces = new List<MeshRenderer>();
        private readonly List<(MeshRenderer renderer, Bounds bounds)> background = new List<(MeshRenderer, Bounds)>();
        private readonly List<MeshRenderer> cameraNearby = new List<MeshRenderer>();
        private readonly List<GameObject> cameraProbes = new List<GameObject>();
        private Vector3 cameraCenter;
        private float cameraRange;
        private readonly Dictionary<MeshRenderer, MeshCollider> probes = new Dictionary<MeshRenderer, MeshCollider>();
        private readonly Dictionary<Mesh, Mesh> copies = new Dictionary<Mesh, Mesh>();
        private Scene scene;
        private BoxCollider parkWall;
        internal float LowerLimit { get; private set; } = float.NegativeInfinity;

        public void Clear()
        {
            if (parkWall != null)
                parkWall.enabled = true;
            parkWall = null;
            if (scene.IsValid() && scene.isLoaded)
                SceneManager.UnloadSceneAsync(scene);
            surfaces.Clear();
            background.Clear();
            cameraNearby.Clear();
            cameraProbes.Clear();
            cameraRange = 0f;
            probes.Clear();
            foreach (var mesh in copies.Values)
                if (mesh != null)
                    Object.Destroy(mesh);
            copies.Clear();
            LowerLimit = float.NegativeInfinity;
        }

        private void Collect()
        {
            scene = SceneManager.CreateScene("FieldJump.Floor", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var renderers = new List<MeshRenderer>();
            foreach (var bg in Object.FindObjectsOfType<MoveBG>())
            {
                // 噴水横の平坦な通路を塞ぐ境界だけを開ける。
                if (bg.BGData?.uniqueName == "SquarePark" &&
                    bg.transform.Find("kabe/WallCube (286)")?.GetComponent<BoxCollider>() is BoxCollider wall && wall.enabled)
                {
                    parkWall = wall;
                    wall.enabled = false;
                }
                bg.GetComponentsInChildren(true, renderers);
                foreach (var renderer in renderers)
                {
                    var name = renderer.name;
                    if (name == "Occ_Island")
                        LowerLimit = renderer.bounds.center.y;
                    if (name.StartsWith("Occ_", System.StringComparison.Ordinal) || name == "crc_Island_Sea")
                        continue;
                    var bounds = renderer.bounds;
                    background.Add((renderer, bounds));
                    var size = bounds.size;
                    if (size.x >= 1f && size.z >= 1f && !renderer.TryGetComponent<MeshCollider>(out _))
                        surfaces.Add(renderer);
                }
            }
        }

        internal MeshCollider Probe(MeshRenderer renderer)
        {
            if (probes.TryGetValue(renderer, out var collider))
                return collider;
            if (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
                return null;

            var obj = new GameObject(renderer.name);
            SceneManager.MoveGameObjectToScene(obj, scene);
            var source = renderer.transform;
            obj.transform.SetPositionAndRotation(source.position, source.rotation);
            obj.transform.localScale = source.lossyScale;
            collider = obj.AddComponent<MeshCollider>();
            var mesh = filter.sharedMesh;
            if (!copies.TryGetValue(mesh, out var copy))
            {
                collider.sharedMesh = mesh;
                if (collider.bounds.size != Vector3.zero)
                {
                    probes.Add(renderer, collider);
                    return collider;
                }

                try { copy = ReadGeometry(mesh); }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"背景の形状を取得できませんでした（{mesh.name}） {ex.Message}");
                }
                copies.Add(mesh, copy);
            }
            collider.sharedMesh = copy;
            probes.Add(renderer, collider);
            return collider;
        }

        // 描画専用メッシュから衝突判定に必要な座標と三角形だけを取得する。
        internal static Mesh ReadGeometry(Mesh source)
        {
            const VertexAttribute position = VertexAttribute.Position;
            if (source.GetVertexAttributeFormat(position) != VertexAttributeFormat.Float32 ||
                source.GetVertexAttributeDimension(position) != 3)
                return null;

            var vertices = new Vector3[source.vertexCount];
            using (var buffer = source.GetVertexBuffer(source.GetVertexAttributeStream(position)))
            {
                int stride = buffer.stride / sizeof(float);
                int offset = source.GetVertexAttributeOffset(position) / sizeof(float);
                var data = new float[vertices.Length * stride];
                buffer.GetData(data);
                for (int i = 0; i < vertices.Length; i++, offset += stride)
                    vertices[i] = new Vector3(data[offset], data[offset + 1], data[offset + 2]);
            }

            int[] triangles;
            using (var buffer = source.GetIndexBuffer())
            {
                triangles = new int[buffer.count];
                if (source.indexFormat == IndexFormat.UInt16)
                {
                    var indices = new ushort[buffer.count];
                    buffer.GetData(indices);
                    for (int i = 0; i < indices.Length; i++)
                        triangles[i] = indices[i];
                }
                else
                    buffer.GetData(triangles);
            }

            for (int i = 0; i < source.subMeshCount; i++)
            {
                var part = source.GetSubMesh(i);
                if (part.topology != MeshTopology.Triangles)
                    return null;
                if (part.baseVertex != 0)
                    for (int j = part.indexStart; j < part.indexStart + part.indexCount; j++)
                        triangles[j] += part.baseVertex;
            }

            return new Mesh
            {
                name = source.name,
                indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = vertices,
                triangles = triangles
            };
        }

        internal void Refresh(Mesh source)
        {
            if (!copies.TryGetValue(source, out var old) || old == null)
                return;
            var copy = copies[source] = ReadGeometry(source);
            foreach (var probe in probes.Values)
                if (probe.sharedMesh == old)
                    probe.sharedMesh = copy;
            Object.Destroy(old);
        }

        internal GameObject AddCameraBox(BoxCollider source)
        {
            if (!scene.IsValid())
                Collect();
            var obj = new GameObject(source.name) { layer = CameraLayer };
            SceneManager.MoveGameObjectToScene(obj, scene);
            var t = source.transform;
            obj.transform.SetPositionAndRotation(t.position, t.rotation);
            obj.transform.localScale = t.lossyScale;
            var box = obj.AddComponent<BoxCollider>();
            box.center = source.center;
            box.size = source.size;
            return obj;
        }

        internal float CameraDistance(Vector3 origin, Vector3 direction, float distance)
        {
            const float radius = 0.15f;
            if (!scene.IsValid())
                Collect();
            if (Vector3.Distance(origin, cameraCenter) + distance + radius > cameraRange)
            {
                cameraCenter = origin;
                cameraRange = distance + radius + 4f;
                cameraNearby.Clear();
                foreach (var (renderer, bounds) in background)
                    if (bounds.SqrDistance(origin) <= cameraRange * cameraRange)
                        cameraNearby.Add(renderer);
            }

            // 床専用の判定と前回の経路だけにあった判定を除く。
            foreach (var obj in cameraProbes)
                obj.layer = 0;
            cameraProbes.Clear();
            var ray = new Ray(origin, direction);
            bool moved = false;
            foreach (var renderer in cameraNearby)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer.forceRenderingOff || renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                    continue;
                var bounds = renderer.bounds;
                bounds.Expand(radius * 2f);
                if (!bounds.IntersectRay(ray, out float entry) || entry > distance)
                    continue;
                var collider = Probe(renderer);
                if (collider == null)
                    continue;
                var source = renderer.transform;
                var target = collider.transform;
                if (target.position != source.position || target.rotation != source.rotation || target.localScale != source.lossyScale)
                {
                    target.SetPositionAndRotation(source.position, source.rotation);
                    target.localScale = source.lossyScale;
                    moved = true;
                }
                var obj = collider.gameObject;
                obj.layer = CameraLayer;
                cameraProbes.Add(obj);
            }
            if (moved)
                Physics.SyncTransforms();
            return scene.GetPhysicsScene().SphereCast(origin, radius, direction, out var hit, distance, 1 << CameraLayer)
                ? hit.distance : distance;
        }

        internal void Nearby(Vector3 center, List<MeshRenderer> nearby)
        {
            if (!scene.IsValid())
                Collect();
            nearby.Clear();
            foreach (var surface in surfaces)
                if (surface != null && surface.bounds.SqrDistance(center) <= 100f)
                    nearby.Add(surface);
        }
    }

    internal sealed class FieldFloor
    {
        internal static readonly int GroundMask = LayerMask.GetMask("BackGround");
        private readonly List<MeshRenderer> nearby = new List<MeshRenderer>();
        private Vector3 center = Vector3.positiveInfinity;
        internal FieldGeometry Geometry { get; }
        internal float LowerLimit => Geometry.LowerLimit;

        internal FieldFloor(FieldGeometry geometry)
        {
            Geometry = geometry;
        }

        public bool Find(Vector3 feet, float above, float below, out float height) =>
            Find(feet, above, below, out height, out _);

        public bool Find(Vector3 feet, float above, float below, out float height, out Vector3 normal)
        {
            var ray = new Ray(feet + Vector3.up * above, Vector3.down);
            float distance = above + below;
            if (Physics.Raycast(ray, out var hit, distance, GroundMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.3f)
            {
                height = hit.point.y;
                normal = hit.normal;
                return true;
            }

            if ((feet - center).sqrMagnitude >= 16f)
            {
                center = feet;
                Geometry.Nearby(center, nearby);
            }

            height = float.NegativeInfinity;
            normal = Vector3.up;
            foreach (var surface in nearby)
            {
                if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy ||
                    !surface.bounds.IntersectRay(ray, out float entry) || entry > distance)
                    continue;
                var collider = Geometry.Probe(surface);
                if (collider != null && collider.Raycast(ray, out hit, distance) && hit.normal.y > 0.5f)
                {
                    distance = hit.distance;
                    height = hit.point.y;
                    normal = hit.normal;
                }
            }
            return height > float.NegativeInfinity;
        }
    }
}
