using UnityEngine;
using static CRC3D3.FieldJump.Course;

namespace CRC3D3.FieldJump
{
    internal sealed partial class StreetRace
    {
        private const int MapWidth = 172, MapHeight = 236, Density = 3;
        private static readonly Color[] RivalColors =
        {
            new Color(1f, .39f, .23f), new Color(1f, .74f, .15f), new Color(.91f, .46f, 1f)
        };
        private Texture2D map, pointer, dot;
        private Color32[] mapPixels;
        private int mappedGate;
        private readonly Vector2[] pins = new Vector2[3];

        private static Vector2 MapPoint(Vector3 point) =>
            new Vector2(MapWidth * .5f - point.x * .238f, MapHeight * .5f + (point.z - 32f) * .238f);

        private static Vector2 MapHeading(Vector3 direction) => new Vector2(-direction.x, direction.z);

        private void DrawMap()
        {
            if (map == null)
            {
                map = CreateMap();
                mapPixels = new Color32[map.width * map.height];
                pointer = MapIcon(true);
                dot = MapIcon(false);
            }
            if (mappedGate != target)
            {
                TraceRoute(course, map, mapPixels, last, target);
                mappedGate = target;
            }

            float x = 22f - Screen.width * .5f / scale;
            float y = Screen.height / scale - MapHeight - 28f;
            GUI.DrawTexture(Box(x, y, MapWidth, MapHeight), map);
            Text(x + 6, y + MapHeight - 25, 24, 20, "N", 13, Ice);

            Rect At(Vector2 pos, float size) => Box(x + pos.x - size * .5f, y + pos.y - size * .5f, size, size);
            var here = MapPoint(transform.position);
            here.x = Mathf.Clamp(here.x, 10, MapWidth - 10);
            here.y = Mathf.Clamp(here.y, 10, MapHeight - 10);
            var tint = GUI.color;
            for (int i = 0; i < opponents.Count; i++)
            {
                if (opponents[i].Finish > 0f)
                    continue;
                var pin = MapPoint(opponents[i].Position);
                if ((pin - here).sqrMagnitude < 144f)
                    pin = here + new Vector2((i - 1) * 11f, -12f);
                float step = pin.x > MapWidth * .5f ? -9f : 9f;
                for (int j = 0; j < i; j++)
                    if (opponents[j].Finish == 0f && (pin - pins[j]).sqrMagnitude < 81f)
                        pin.x = pins[j].x + step;
                pins[i] = pin;
                GUI.color = Navy;
                GUI.DrawTexture(At(pin, 12f), dot);
                GUI.color = RivalColors[i];
                GUI.DrawTexture(At(pin, 8f), dot);
            }
            GUI.color = tint;
            var matrix = GUI.matrix;
            var bounds = At(here, 24f);
            GUIUtility.RotateAroundPivot(transform.eulerAngles.y + 180f, bounds.center);
            GUI.DrawTexture(bounds, pointer);
            GUI.matrix = matrix;
        }

        private static Texture2D MapIcon(bool arrow)
        {
            const int size = 72;
            var icon = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = Mathf.Abs(i % size - 35.5f);
                float y = i / size - 35.5f;
                if (arrow)
                {
                    float edge = Mathf.Max(x * 2.4f + y - 31f, -y - 14f - x * .48f);
                    pixels[i] = edge > 5f ? Color.clear : edge > -1f ? Navy : edge > -8f ? Color.white : Blue;
                }
                else if (x * x + y * y <= 35f * 35f)
                    pixels[i] = Color.white;
            }
            icon.SetPixels32(pixels);
            icon.Apply(true, true);
            return icon;
        }

        private static Texture2D CreateMap() =>
            new Texture2D(MapWidth * Density, MapHeight * Density, TextureFormat.RGBA32, true);

        private static void TraceRoute(Course course, Texture2D map, Color32[] pixels, int last, int target)
        {
            var route = course.Route;
            bool overview = target == 0;
            int width = map.width;
            int height = map.height;
            Color32 grid = new Color(.17f, .28f, .37f, .78f);
            Color32 background = new Color(.018f, .05f, .096f, .84f);
            for (int i = 0; i < pixels.Length; i++)
            {
                int x = i % width, y = i / width;
                float dx = Mathf.Max(0, 30 - Mathf.Min(x, width - x));
                float dy = Mathf.Max(0, 30 - Mathf.Min(y, height - y));
                if (dx * dx + dy * dy <= 900)
                    pixels[i] = (x - width / 2) % 72 == 0 || (y - height / 2) % 72 == 0 ? grid : background;
            }

            void Stroke(Vector2 a, Vector2 b, float radius, Color32 color)
            {
                a *= Density;
                b *= Density;
                radius *= Density;
                var d = b - a;
                float length = Mathf.Max(1f, d.sqrMagnitude);
                int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radius));
                int top = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radius));
                int right = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radius));
                int bottom = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radius));
                for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                {
                    var offset = new Vector2(x, y) - a;
                    float t = Mathf.Clamp01(Vector2.Dot(offset, d) / length);
                    if ((offset - d * t).sqrMagnitude <= radius * radius)
                        pixels[(height - 1 - y) * width + x] = color;
                }
            }

            for (int layer = 0; layer < 2; layer++)
            for (int pass = 0; pass < 2; pass++)
            for (int i = 1; i < route.Length; i++)
            {
                if ((route[i - 1].Road == Surface.Viaduct) != (layer == 1))
                    continue;
                var a = MapPoint(route[i - 1].At);
                var b = MapPoint(route[i].At);
                const float border = 4f;
                if (layer == 1 && pass == 0)
                {
                    if (i == 1 || route[i - 2].Road != Surface.Viaduct)
                        a = Vector2.MoveTowards(a, b, border);
                    if (route[i].Road != Surface.Viaduct)
                        b = Vector2.MoveTowards(b, a, border);
                }
                bool active = i > last && i <= target;
                Color road = overview ? Blue : active ? Lime : i <= last ? Mint : Ice;
                float radius = pass == 0 ? border : active ? 2.3f : 1.6f;
                Color color = pass == 0 ? Navy : road;
                Stroke(a, b, radius, color);
                foreach (var branch in course.Park.Branches)
                    if (route[i - 1].At == branch[0])
                        for (int j = 1; j < branch.Length; j++)
                            Stroke(MapPoint(branch[j - 1]), MapPoint(branch[j]), radius, color);
            }
            for (int i = 1; i < route.Length; i++)
            {
                if (!route[i].Gate)
                    continue;
                var p = MapPoint(route[i].At);
                bool active = overview ? i == route.Length - 1 : i == target;
                Stroke(p, p, active ? 8f : 4.2f, Navy);
                Stroke(p, p, active ? 6.5f : 2.8f, active ? Lime : i < target ? Mint : Color.white);
                if (active)
                    Stroke(p, p, 3.2f, Navy);
            }
            if (overview)
            {
                var start = MapPoint(course.StartPoint);
                var heading = MapHeading(course.StartDirection);
                var side = Vector2.Perpendicular(heading) * 4f;
                var tip = start + heading * 19f;
                Stroke(tip, tip - heading * 5f + side, 1.5f, Lime);
                Stroke(tip, tip - heading * 5f - side, 1.5f, Lime);
            }
            map.SetPixels32(pixels);
            map.Apply(true, overview);
        }

        internal sealed class CoursePreview
        {
            internal readonly Texture2D Map = CreateMap();
            private readonly Course course;
            private readonly Vector2 start;
            private readonly bool startsLeft;
            private readonly string length;
            private readonly GUIStyle label = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset()
            };
            private float topSpeed;
            private BepInEx.Configuration.ConfigEntry<int> best;

            internal CoursePreview(Course course)
            {
                this.course = course;
                start = MapPoint(course.StartPoint) * 2f;
                startsLeft = MapHeading(course.StartDirection).x < 0f;
                TraceRoute(course, Map, new Color32[Map.width * Map.height], 0, 0);
                float meters = 0f;
                var route = course.Route;
                for (int i = 1; i < route.Length; i++)
                    meters += Vector3.Distance(route[i - 1].At, route[i].At);
                length = $"{meters / 1000f:F2} km";
            }

            internal void Draw()
            {
                if (best == null || topSpeed != Plugin.RaceTopSpeed)
                {
                    topSpeed = Plugin.RaceTopSpeed;
                    best = Plugin.PersonalBestTimeMs(course);
                }

                const float width = MapWidth * 2f, height = MapHeight * 2f;
                float scale = Mathf.Min(Screen.height / 900f, Screen.width / 1000f);
                float left = Screen.width - (width + 30f) * scale;
                Rect Area(float x, float y, float w, float h) =>
                    new Rect(left + x * scale, (24f + y) * scale, w * scale, h * scale);
                void Caption(Rect rect, string text, int size, Color color, TextAnchor anchor)
                {
                    label.fontSize = Mathf.RoundToInt(size * scale);
                    label.normal.textColor = color;
                    label.alignment = anchor;
                    GUI.Label(rect, text, label);
                }

                var tint = GUI.color;
                void Fill(float x, float y, float w, float h, Color color)
                {
                    GUI.color = color;
                    GUI.DrawTexture(Area(x, y, w, h), Texture2D.whiteTexture);
                    GUI.color = tint;
                }

                Fill(0, 0, width, height + 200, Navy);
                Fill(0, 0, width, 4, Blue);
                Caption(Area(18, 4, 180, 48), "コース全体図", 21, Color.white, TextAnchor.MiddleLeft);
                Caption(Area(width - 140, 4, 122, 48), length, 20, Blue, TextAnchor.MiddleRight);
                GUI.DrawTexture(Area(0, 52, width, height), Map);
                Caption(Area(startsLeft ? start.x + 19 : start.x - 115, 52 + start.y - 13, 96, 26), "START", 16, Lime,
                    startsLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);

                float row = height + 52;
                var selected = Plugin.Difficulty;
                var levels = RaceDifficulties.Levels;
                Caption(Area(18, row + 6, 150, 24), "難易度", 16, Ice, TextAnchor.MiddleLeft);
                Caption(Area(width - 178, row + 6, 160, 24), $"最高速 {selected.Level().Kmh} km/h", 16, Blue,
                    TextAnchor.MiddleRight);
                const float segment = 86f;
                for (int i = 0; i < levels.Length; i++)
                {
                    bool on = i == (int)selected;
                    float x = 40 + i * (segment + 3);
                    Fill(x, row + 34, segment, 40, on ? Lime : Slate);
                    Caption(Area(x, row + 34, segment, 40), levels[i].Label, 18, on ? Navy : Ice, TextAnchor.MiddleCenter);
                }
                if (selected > 0)
                    Caption(Area(14, row + 34, 26, 40), "◀", 16, Lime, TextAnchor.MiddleCenter);
                if ((int)selected < levels.Length - 1)
                    Caption(Area(width - 40, row + 34, 26, 40), "▶", 16, Lime, TextAnchor.MiddleCenter);

                Caption(Area(18, row + 82, 126, 66), "自己ベスト", 19, Ice, TextAnchor.MiddleLeft);
                Caption(Area(144, row + 82, width - 162, 66), best.Value == 0 ? "記録なし" : Clock(best.Value),
                    best.Value == 0 ? 20 : 30, Lime, TextAnchor.MiddleRight);
            }
        }

        private void ReleaseMap()
        {
            mapPixels = null;
            if (map != null) Destroy(map);
            if (pointer != null) Destroy(pointer);
            if (dot != null) Destroy(dot);
        }
    }
}
