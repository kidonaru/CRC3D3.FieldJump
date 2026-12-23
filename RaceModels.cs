using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CRC3D3.FieldJump
{
    internal sealed class RaceModels : IDisposable
    {
        private readonly GameObject root = new GameObject("FieldJump.Race");
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Material> paints = new List<Material>();
        private readonly List<MeshRenderer> hiddenParts = new List<MeshRenderer>();
        private readonly List<Collider> hiddenTrunks = new List<Collider>();
        private readonly List<TreeCut> treeCuts = new List<TreeCut>();
        private readonly List<GameObject> suspendedCollisions = new List<GameObject>();
        private readonly List<GameObject> cameraBoxes = new List<GameObject>();
        private readonly List<(Vector3 Center, float HalfWidth)> roadSections = new List<(Vector3, float)>();
        private const float AsphaltHalfWidth = 7.5f;
        private const float MaxSingleTreeWidth = 10f;
        private static readonly MethodInfo addColliders;
        private static readonly MethodInfo getParent;
        private static RaceModels racing;
        private readonly Shader shader;
        private readonly Material road, steel, white, yellow, orange, cyan, lime, pending, cleared;
        private readonly Material glass, edge, seam;
        private readonly List<Transform> streetGates = new List<Transform>();
        private GameObject streetArrow;
        private const int PulseSteps = 10;
        private readonly Texture2D[] projections = new Texture2D[3];
        private readonly Material[,] beams = new Material[3, PulseSteps];

        static RaceModels()
        {
            var type = Type.GetType("CRC3D3.ModItemExplorer.Plugin.SelfModelPlacer, CRC3D3.ModItemExplorer.Plugin");
            getParent = type?.GetMethod("GetOrCreateParent", BindingFlags.NonPublic | BindingFlags.Instance);
            var add = type?.GetMethod("AddColliders", BindingFlags.NonPublic | BindingFlags.Static);
            if (getParent == null || add?.GetParameters().Length != 3)
                return;

            addColliders = add;
            new Harmony("CRC3D3.FieldJump.PlacedModels").Patch(addColliders,
                postfix: new HarmonyMethod(typeof(RaceModels), nameof(OnCollidersAdded)));
        }

        internal RaceModels()
        {
            if (addColliders != null)
            {
                var placer = getParent.DeclaringType.GetProperty("instance").GetValue(null);
                root.transform.SetParent(((GameObject)getParent.Invoke(placer, null)).transform, false);
            }

            shader = Array.Find(Resources.FindObjectsOfTypeAll<Shader>(),
                s => s.name == "Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");

            road = Paint(new Color(.23f, .27f, .33f));
            glass = Glass();
            edge = Paint(new Color(.04f, .64f, .66f));
            seam = Paint(new Color(.72f, .96f, 1f, .47f));
            steel = Paint(new Color(.055f, .08f, .13f));
            white = Paint(Color.white);
            yellow = Paint(new Color(1f, .7f, .03f));
            orange = Paint(new Color(1f, .35f, .025f));
            cyan = Paint(new Color(.04f, .92f, 1f));
            lime = Paint(new Color(.72f, 1f, .02f));
            pending = Paint(new Color(.51f, .65f, .78f));
            cleared = Paint(new Color(.04f, .86f, .52f));
            Project(0, new Color(.01f, .85f, 1f));
            Project(1, new Color(1f, .77f, .01f));
            Project(2, new Color(1f, .19f, .02f));
        }

        internal void SuspendPlacedCollisions()
        {
            if (root.transform.parent == null)
                return;
            racing = this;
            SuspendCollisions(root.transform.parent.gameObject);
        }

        private static void OnCollidersAdded(GameObject __0)
        {
            if (racing != null && !__0.transform.IsChildOf(racing.root.transform))
                racing.SuspendCollisions(__0);
        }

        private void SuspendCollisions(GameObject content)
        {
            foreach (var collider in content.GetComponentsInChildren<MeshCollider>(true))
            {
                var obj = collider.gameObject;
                if (obj.name != "MIE:Collision" || !obj.activeSelf)
                    continue;
                suspendedCollisions.Add(obj);
                obj.SetActive(false);
            }
        }

        internal void RestorePlacedCollisions()
        {
            if (racing != this)
                return;
            racing = null;
            foreach (var obj in suspendedCollisions)
                if (obj != null)
                    obj.SetActive(true);
            suspendedCollisions.Clear();
        }

        private Material Paint(Color color)
        {
            var mat = new Material(shader);
            paints.Add(mat);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            if (color.a < 1f)
                Translucent(mat);
            return mat;
        }

        internal static void Translucent(Material mat)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private Material Glass()
        {
            var panel = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? shader);
            paints.Add(panel);
            panel.SetColor("_BaseColor", new Color(.19f, .71f, .88f, .32f));
            panel.SetFloat("_Smoothness", .94f);
            panel.SetFloat("_Metallic", .12f);
            Translucent(panel);
            panel.renderQueue = (int)RenderQueue.Transparent - 10;
            return panel;
        }

        internal void Road(ArraySegment<Vector3> path, bool elevated, bool fromRoof, bool toRoof)
        {
            var deck = new Model();
            var joints = elevated ? new Model() : null;
            var colors = elevated
                ? new[] { road, edge, white, edge, glass, edge, white, edge, road, glass }
                : new[] { yellow, white, road, white, yellow };
            int last = path.Count - 1;
            Vector3 Span(int i) => Vector3.ProjectOnPlane(path[i + 1] - path[i], Vector3.up);
            Vector3 Tangent(int i) => (Span(Mathf.Max(0, i - 1)).normalized +
                Span(Mathf.Min(i, last - 1)).normalized).normalized;

            Vector3[] Section(Vector3 center, Vector3 forward, float height, float left, float right)
            {
                var side = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 Point(float x, float y) => center + side * x + Vector3.up * y;
                roadSections.Add((path[0] + center, elevated ? Mathf.Max(left, right) + .3f : AsphaltHalfWidth));
                if (!elevated)
                {
                    return new[]
                    {
                        Point(-AsphaltHalfWidth, .025f), Point(-7f, .025f), Point(-6.8f, .025f),
                        Point(6.8f, .025f), Point(7f, .025f), Point(AsphaltHalfWidth, .025f)
                    };
                }
                return new[]
                {
                    Point(-left - .3f, -.36f), Point(-left - .3f, height), Point(-left, height),
                    Point(-left, 0), Point(-left + .3f, 0), Point(right - .3f, 0), Point(right, 0),
                    Point(right, height), Point(right + .3f, height), Point(right + .3f, -.36f)
                };
            }

            float Width(int span, float t, bool left)
            {
                if (fromRoof && span == 0)
                    return Mathf.SmoothStep(!toRoof ? 8f : left ? 10f : 5.4f, 10f, t);
                return toRoof && span == last - 1 ? Mathf.SmoothStep(5.4f, 10f, 1f - t) : 10f;
            }

            var previous = Section(Vector3.zero, Tangent(0), 0, Width(0, 0f, true), Width(0, 0f, false));
            if (elevated)
                deck.Quad(steel, previous[0], previous[1], previous[8], previous[9]);
            int step = 0;
            for (int i = 0; i < last; i++)
            {
                var span = Span(i);
                float length = span.magnitude;
                Vector3 Slope(Vector3 direction) =>
                    direction * (2f * length / (1f + Vector3.Dot(direction, span.normalized)));
                var start = Slope(Tangent(i));
                var end = Slope(Tangent(i + 1));
                int count = Mathf.CeilToInt(length / 2f);
                for (int j = 1; j <= count; j++)
                {
                    float t = (float)j / count;
                    float u = 1f - t;
                    var center = path[i] - path[0] + span * (t * t * (3f - 2f * t))
                        + (start * u - end * t) * (t * u);
                    center.y = Mathf.Lerp(path[i].y, path[i + 1].y, t) - path[0].y;
                    var forward = span * (6f * t * u) + start * (u * (1f - 3f * t))
                        + end * (t * (3f * t - 2f));
                    float fade = Mathf.Min(i == 0 ? t : 1f, i + 1 == last ? u : 1f);
                    var current = Section(center, forward, Mathf.SmoothStep(0, .8f, fade * 2f),
                        Width(i, t, true), Width(i, t, false));
                    int phase = ++step % 8;
                    if (elevated)
                        colors[2] = colors[6] = phase == 0 ? cyan : phase == 7 ? edge : white;
                    else
                        colors[0] = colors[4] = phase < 4 ? yellow : steel;
                    for (int k = 0; k < colors.Length; k++)
                    {
                        int next = (k + 1) % current.Length;
                        deck.Quad(colors[k], previous[k], current[k], current[next], previous[next]);
                    }
                    if (elevated && step % 4 == 0)
                        joints.Quad(seam, current[4], current[5], Vector3.Lerp(current[5], previous[5], .05f),
                            Vector3.Lerp(current[4], previous[4], .05f));
                    previous = current;
                }
            }
            if (elevated)
            {
                deck.Quad(steel, previous[9], previous[8], previous[1], previous[0]);
                PlaceRoad("Viaduct", deck, path[0]);
                Place("GlassJoints", joints).transform.position = path[0];
            }
            else
                Place("Asphalt", deck).transform.position = path[0];
        }

        internal void HideLightsOnRoad()
        {
            foreach (var part in Object.FindObjectsOfType<MeshRenderer>())
            {
                if (!part.enabled || !part.name.StartsWith("crc_Odogu_StreetLight_", StringComparison.Ordinal))
                    continue;
                var bounds = part.bounds;
                if (!roadSections.Exists(s => s.Center.y >= bounds.min.y - .1f && s.Center.y <= bounds.max.y + .36f &&
                    bounds.SqrDistance(s.Center) <= s.HalfWidth * s.HalfWidth))
                    continue;
                var lamp = part.transform.parent;
                if (lamp == null || !lamp.name.StartsWith("crc_Odogu_StreetLight", StringComparison.Ordinal))
                    continue;
                foreach (var piece in lamp.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!piece.enabled)
                        continue;
                    hiddenParts.Add(piece);
                    piece.enabled = false;
                }
            }
        }

        internal void HideTrees(Course.Tree[] trees, FieldGeometry geometry)
        {
            foreach (var part in Object.FindObjectsOfType<MeshRenderer>())
            {
                if (!part.enabled || !(part.name.Contains("Tree") || part.name.Contains("_AtC")))
                    continue;
                var bounds = part.bounds;
                var inside = Array.FindAll(trees, t => bounds.Contains(t.At));
                if (inside.Length == 0)
                    continue;
                if (Mathf.Max(bounds.size.x, bounds.size.z) > MaxSingleTreeWidth)
                {
                    treeCuts.Add(new TreeCut(part, inside, geometry));
                    continue;
                }
                hiddenParts.Add(part);
                part.enabled = false;
            }
            foreach (var tree in trees)
            foreach (var trunk in Physics.OverlapSphere(tree.At, .5f, FieldFloor.GroundMask, QueryTriggerInteraction.Ignore))
            {
                trunk.enabled = false;
                hiddenTrunks.Add(trunk);
            }
        }

        private void PlaceRoad(string name, Model deck, Vector3 position)
        {
            var obj = Place(name, deck);
            obj.transform.position = position;
            if (addColliders != null)
                addColliders.Invoke(null, new object[] { obj, null, true });
            else
            {
                obj.layer = LayerMask.NameToLayer("BackGround");
                obj.AddComponent<MeshCollider>().sharedMesh = obj.GetComponent<MeshFilter>().sharedMesh;
            }
        }

        internal void JumpRamp(Vector3 lip, Vector3 forward, float run, float height)
        {
            const float half = 4f;
            var right = Vector3.Cross(Vector3.up, forward);
            Vector3 Vertex(float x, float z) =>
                right * x + forward * z + Vector3.up * (height * (1f - Mathf.Abs(z) / run));

            var ramp = new Model();
            foreach (int sign in new[] { -1, 1 })
            {
                float a = sign < 0 ? -run : 0f;
                float b = sign < 0 ? 0f : run;
                ramp.Quad(road, Vertex(-half, a), Vertex(-half, b), Vertex(half, b), Vertex(half, a));
                float edge = sign * half;
                var bottom = right * edge;
                var front = Vertex(edge, -run);
                var back = Vertex(edge, run);
                var peak = Vertex(edge, 0);
                ramp.Quad(steel, front, peak, back, bottom);
            }
            PlaceRoad("JumpRamp", ramp, lip);

            var paint = new Model();
            Vector3 Stripe(float x, float z) => Vertex(x, z) + Vector3.up * .035f;
            foreach (int sign in new[] { -1, 1 })
            {
                float outer = sign * half, inner = sign * (half - .35f);
                paint.Quad(orange, Stripe(outer, -run), Stripe(inner, -run), Stripe(inner, 0), Stripe(outer, 0));
                paint.Quad(white, Stripe(outer, 0), Stripe(inner, 0), Stripe(inner, run), Stripe(outer, run));
                for (int i = 0; i < 3; i++)
                {
                    float tip = -1f - i * 3.4f;
                    float wing = sign * 2.9f;
                    paint.Quad(i == 0 ? white : yellow, Stripe(0, tip), Stripe(wing, tip - 1.7f),
                        Stripe(wing, tip - 2.5f), Stripe(0, tip - .8f));
                }
            }
            Place("RampArrows", paint).transform.position = lip;
        }

        internal void Chevrons(Vector3 before, Vector3 point, Vector3 after, float offset, FieldGeometry geometry)
        {
            var incoming = (point - before) / Vector3.ProjectOnPlane(point - before, Vector3.up).magnitude;
            var outgoing = (after - point) / Vector3.ProjectOnPlane(after - point, Vector3.up).magnitude;
            var outside = Vector3.ProjectOnPlane(incoming - outgoing, Vector3.up).normalized;
            var center = point + outside * offset + Vector3.up;
            var half = (incoming + outgoing).normalized * 6f;
            EdgeChevrons(center - half, center + half, geometry, left: Vector3.Cross(incoming, outgoing).y < 0f);
        }

        internal void RoofWall(Vector3[] points)
        {
            const float height = 4.5f;
            for (int i = 1; i < points.Length; i++)
            {
                var center = (points[i - 1] + points[i]) * .5f;
                var edge = points[i] - points[i - 1];
                var wall = new GameObject("RoofWall") { layer = LayerMask.NameToLayer("BackGround") };
                wall.transform.SetParent(root.transform, false);
                wall.transform.position = center + Vector3.up * (height * .5f);
                wall.transform.rotation = Quaternion.LookRotation(edge);
                wall.AddComponent<BoxCollider>().size = new Vector3(.3f, height, edge.magnitude + .06f);
            }
        }

        internal void EdgeChevrons(Vector3 start, Vector3 end, FieldGeometry geometry, bool left)
        {
            var edge = end - start;
            float sign = left ? -1f : 1f;
            float halfWidth = edge.magnitude * .5f;
            var board = new Model();
            board.Quad(steel, new Vector3(-halfWidth, 0), new Vector3(-halfWidth, 3),
                new Vector3(halfWidth, 3), new Vector3(halfWidth, 0));
            int side = Mathf.FloorToInt((halfWidth - 1f) / 2.3f);
            for (int i = -side; i <= side; i++)
            {
                float x = i * 2.3f;
                var tip = new Vector3(x + sign, 1.5f, -.04f);
                var inset = Vector3.left * sign * .9f;
                foreach (float y in new[] { .25f, 2.75f })
                {
                    var tail = new Vector3(x, y, -.04f);
                    board.Quad(i % 2 == 0 ? yellow : white, tail, tip, tip + inset, tail + inset);
                }
            }
            var signboard = Place("Chevrons", board);
            var outside = Vector3.Cross(edge, Vector3.up) * sign;
            signboard.transform.SetPositionAndRotation((start + end) * .5f,
                Quaternion.LookRotation(outside, Vector3.Cross(outside, edge) * sign));
            signboard.layer = LayerMask.NameToLayer("BackGround");
            var bounds = signboard.GetComponent<MeshFilter>().sharedMesh.bounds;
            var collider = signboard.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = new Vector3(bounds.size.x, bounds.size.y, .16f);
            cameraBoxes.Add(geometry.AddCameraBox(collider));
        }

        private void Project(int index, Color hue)
        {
            const int size = 128;
            var image = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = Mathf.Abs((x + .5f) * 2f / size - 1f);
                float v = (y + .5f) / size;
                float d = .815f - .57f * u - v;
                float weight = .155f - .105f * u;
                float face = Mathf.Max(Mathf.Abs(d - weight * .5f) - weight * .5f, u - .78f);
                float tail = Mathf.Max(Mathf.Abs(d - weight - .087f) - .016f, u - .67f);
                float edge = Mathf.Min(face, tail);
                float halo = Mathf.Exp(-Mathf.Max(0f, edge) * 22f);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(edge) * 64f);
                var ink = Color.Lerp(hue, Color.white, rim * .88f);
                ink.a = edge > 0f ? halo * .56f : tail < 0f ? .75f : y % 4 == 0 ? .5f : .92f;
                pixels[y * size + x] = ink;
            }
            image.SetPixels32(pixels);
            image.Apply(true, true);
            projections[index] = image;
            for (int step = 0; step < PulseSteps; step++)
            {
                var beam = Paint(new Color(1f, 1f, 1f, .8f));
                beam.SetTexture("_BaseMap", image);
                beams[index, step] = beam;
            }
        }

        internal void Pulse(float time)
        {
            for (int step = 0; step < PulseSteps; step++)
            {
                float phase = Mathf.Repeat(time * .78f - (float)step / PulseSteps, 1f);
                float light = Mathf.Pow(.5f + .5f * Mathf.Cos(phase * 2f * Mathf.PI), 5f);
                float glow = 1.05f + light * .55f;
                var color = new Color(glow, glow, glow, .76f + light * .24f);
                for (int i = 0; i < projections.Length; i++)
                    beams[i, step].SetColor("_BaseColor", color);
            }
        }

        internal void RacingLine(Vector3[] points, bool skipFirst = false)
        {
            var line = new Model();
            const float warningDistance = 48f;
            const float curveAngle = 15f;
            var arrows = new List<(Vector3 Position, Vector3 Forward, float SpeedLimit)>();

            Vector3 start = points[0];
            float startLimit = float.PositiveInfinity;
            for (int i = 1; i < points.Length; i++)
            {
                var point = points[i];
                var heading = (point - start).normalized;
                var exit = i + 1 < points.Length ? (points[i + 1] - point).normalized : heading;
                bool curve = Vector3.Angle(Vector3.ProjectOnPlane(heading, Vector3.up),
                    Vector3.ProjectOnPlane(exit, Vector3.up)) > curveAngle;
                float limit = i + 1 < points.Length
                    ? RideMotion.CornerSpeed(points[i - 1], point, points[i + 1]) : float.PositiveInfinity;
                float approach = 0f;
                if (curve)
                {
                    float shorter = Mathf.Min(Vector3.Distance(points[i - 1], point), Vector3.Distance(points[i + 1], point));
                    approach = Mathf.Min(14f, shorter * .4f);
                }
                var entry = point - heading * approach;
                float length = Vector3.Distance(start, entry);
                int marks = Mathf.Max(1, Mathf.RoundToInt(length / 7f));
                for (int j = 0; j < marks; j++)
                    arrows.Add((start + heading * (length * j / marks), heading,
                        j == 0 ? startLimit : float.PositiveInfinity));
                start = point;
                startLimit = curve ? float.PositiveInfinity : limit;
                if (!curve)
                    continue;
                start = point + exit * approach;
                int bends = Mathf.Max(1, Mathf.RoundToInt(approach / 3f));
                for (int j = 0; j < bends; j++)
                {
                    float t = (float)j / bends;
                    var a = Vector3.Lerp(entry, point, t);
                    var b = Vector3.Lerp(point, start, t);
                    arrows.Add((Vector3.Lerp(a, b, t), (b - a).normalized, limit));
                }
            }

            var colors = new int[arrows.Count];
            float speed = float.PositiveInfinity, clear = float.PositiveInfinity;
            for (int i = arrows.Count - 1; i >= 0; i--)
            {
                float gap = i + 1 < arrows.Count ? Vector3.Distance(arrows[i].Position, arrows[i + 1].Position) : 0f;
                speed = Mathf.Min(arrows[i].SpeedLimit, RideMotion.BrakingSpeed(speed, gap));
                clear = speed < Plugin.RaceTopSpeed ? 0f : clear + gap;
                colors[i] = clear == 0f ? 2 : clear < warningDistance ? 1 : 0;
            }
            for (int i = skipFirst ? 1 : 0; i < arrows.Count; i++)
            {
                var (position, forward, _) = arrows[i];
                var right = Vector3.Cross(Vector3.up, forward).normalized * 1.1f;
                var center = position + Vector3.up * .14f;
                var half = forward * 1.52f + Vector3.up * .08f;
                line.Quad(beams[colors[i], i % PulseSteps], center - right - half,
                    center - right + half, center + right + half, center + right - half);
            }
            var mesh = Place("RacingLine", line).GetComponent<MeshFilter>().sharedMesh;
            var uv = new Vector2[line.vertices.Count];
            for (int i = 0; i < uv.Length; i += 4)
            {
                uv[i + 1] = Vector2.up;
                uv[i + 2] = Vector2.one;
                uv[i + 3] = Vector2.right;
            }
            mesh.uv = uv;
        }

        internal void StreetGate(Vector3 position, Vector3 direction, float halfWidth, bool finish)
        {
            var gate = new Model();
            void Panel(Material paint, float left, float bottom, float width, float height)
            {
                var a = new Vector3(left, bottom);
                var b = a + Vector3.right * width;
                var up = Vector3.up * height;
                gate.Quad(paint, a, a + up, b + up, b);
            }
            void Checks(float left, float bottom, int columns, float size)
            {
                for (int i = 0; i < columns; i++)
                    for (int j = 0; j < 3; j++)
                        Panel((i + j) % 2 == 0 ? steel : white,
                            left + i * size, bottom + j * size, size, size);
            }
            void Arrow(Model model, Material paint, float x, float y, float span, float thickness)
            {
                var tip = new Vector3(x, y, -.05f);
                var down = Vector3.down * thickness;
                foreach (int side in new[] { -1, 1 })
                {
                    var wing = tip + new Vector3(side * Mathf.Abs(span), -.65f * span);
                    model.Quad(paint, tip, wing, wing + down, tip + down);
                }
            }

            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (halfWidth + .5f);
                Panel(steel, x - .09f, -.6f, .18f, 1.4f);
                Panel(pending, x - .5f, .8f, 1f, 2.2f);
                Checks(x - .5f, 3f, 4, .25f);
                Panel(steel, x - .5f, 3.75f, 1f, 1.55f);
                Panel(pending, x - .5f, 5.3f, 1f, .2f);
                Arrow(gate, pending, x, 5.1f, .42f, .26f);
                Arrow(gate, pending, x, 4.48f, .42f, .26f);
            }
            if (finish)
            {
                float width = 2f * (halfWidth + 1f);
                int columns = Mathf.RoundToInt(width / .45f);
                Checks(-width * .5f, 5.5f, columns, width / columns);
            }
            direction.y = 0f;
            var marker = Place(finish ? "StreetFinish" : "StreetGate", gate).transform;
            marker.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            streetGates.Add(marker);
            if (streetArrow == null)
            {
                var arrow = new Model();
                Arrow(arrow, lime, 0, 4.7f, -1.65f, .45f);
                Arrow(arrow, white, 0, 4f, -1.65f, .45f);
                streetArrow = Place("StreetArrow", arrow);
                streetArrow.SetActive(false);
            }
        }

        internal void HighlightStreetGate(int index)
        {
            void Repaint(Transform gate, Material from, Material to)
            {
                var renderer = gate.GetComponent<MeshRenderer>();
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] == from)
                        materials[i] = to;
                renderer.sharedMaterials = materials;
            }

            if (index > 0)
            {
                var previous = streetGates[index - 1];
                Repaint(previous, lime, cleared);
                previous.localScale = new Vector3(1f, .55f, 1f);
            }
            if (index == streetGates.Count)
            {
                streetArrow.SetActive(false);
                return;
            }
            var marker = streetGates[index];
            Repaint(marker, pending, lime);
            streetArrow.transform.SetPositionAndRotation(marker.position, marker.rotation);
            streetArrow.SetActive(true);
        }

        private sealed class Model
        {
            internal readonly List<Vector3> vertices = new List<Vector3>();
            internal readonly Dictionary<Material, List<int>> faces = new Dictionary<Material, List<int>>();

            internal void Quad(Material paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                if (!faces.TryGetValue(paint, out var indices))
                    faces.Add(paint, indices = new List<int>());
                int n = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                indices.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
        }

        private GameObject Place(string name, Model model)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root.transform, false);
            var mesh = new Mesh { name = name, subMeshCount = model.faces.Count };
            meshes.Add(mesh);
            mesh.SetVertices(model.vertices);
            var materials = new Material[model.faces.Count];
            int index = 0;
            foreach (var part in model.faces)
            {
                materials[index] = part.Key;
                mesh.SetTriangles(part.Value, index++);
            }
            mesh.RecalculateNormals();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return obj;
        }

        public void Dispose()
        {
            foreach (var box in cameraBoxes)
                if (box != null)
                {
                    box.SetActive(false);
                    Object.Destroy(box);
                }
            foreach (var part in hiddenParts)
                if (part != null)
                    part.enabled = true;
            foreach (var trunk in hiddenTrunks)
                if (trunk != null)
                    trunk.enabled = true;
            foreach (var cut in treeCuts)
                cut.Restore();
            if (root != null)
            {
                root.SetActive(false);
                Object.Destroy(root);
            }
            foreach (var projection in projections)
                if (projection != null)
                    Object.Destroy(projection);
            foreach (var mesh in meshes)
                Object.Destroy(mesh);
            foreach (var mat in paints)
                Object.Destroy(mat);
        }
    }
}
