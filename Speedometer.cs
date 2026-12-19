using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class Speedometer
    {
        private const float Sweep = 250f;
        private static readonly Color Cyan = new Color(.13f, .93f, 1f);
        private static readonly Color Amber = new Color(1f, .52f, .12f);
        private readonly GUIStyle label = new GUIStyle
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
        private readonly string[] marks = new string[5];
        private Texture2D dial;
        private float maximum, turnLimit;
        private int reading = -1;
        private string digits;

        internal void Draw(Ride ride)
        {
            if (dial == null || maximum != ride.TopSpeed || turnLimit != ride.TurnLimitSpeed)
                BuildDial(ride);

            float radius = Mathf.Min(Screen.height * .1f, Screen.width * .095f);
            var center = new Vector2(Screen.width - radius * 1.32f, Screen.height - radius * 1.92f);
            var bounds = new Rect(0, 0, radius * 2f, radius * 2f) { center = center };
            GUI.DrawTexture(bounds, dial);

            void Text(string text, Vector2 at, float size, Color color)
            {
                label.fontSize = Mathf.RoundToInt(radius * size);
                label.normal.textColor = color;
                bounds.center = at;
                GUI.Label(bounds, text, label);
            }

            for (int i = 0; i < marks.Length; i++)
            {
                float angle = Sweep * (i * .25f - .5f) * Mathf.Deg2Rad;
                var offset = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
                Text(marks[i], center + offset * (radius * .67f), .126f, Color.white);
            }

            float speed = ride.SignedSpeed;
            float magnitude = Mathf.Abs(speed);
            int kmh = Mathf.RoundToInt(magnitude * 3.6f);
            if (kmh != reading)
            {
                reading = kmh;
                digits = kmh.ToString();
            }
            Text(digits, center, .55f, Color.white);
            bool reverse = speed < 0f && kmh > 0;
            Text(reverse ? "R  km/h" : "km/h", center + Vector2.up * (radius * .38f), .17f,
                reverse || magnitude > turnLimit ? Amber : Cyan);

            var matrix = GUI.matrix;
            var tint = GUI.color;
            GUIUtility.RotateAroundPivot(Sweep * (Mathf.Clamp01(magnitude / maximum) - .5f), center);
            var pointer = new Rect(center.x - radius * .024f, center.y - radius * 1.04f, radius * .048f, radius * .19f);
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(pointer.x - 1, pointer.y - 1, pointer.width + 2, pointer.height + 2), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(pointer, Texture2D.whiteTexture);
            GUI.color = tint;
            GUI.matrix = matrix;
        }

        private void BuildDial(Ride ride)
        {
            Dispose();
            maximum = ride.TopSpeed;
            turnLimit = ride.TurnLimitSpeed;
            for (int i = 0; i < marks.Length; i++)
                marks[i] = Mathf.RoundToInt(maximum * 3.6f * i / (marks.Length - 1)).ToString();

            const int size = 384;
            var pixels = new Color32[size * size];
            float warning = turnLimit / maximum;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (2f * x + 1f) / size - 1f;
                float dy = (2f * y + 1f) / size - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 1f)
                    continue;
                var color = new Color(.025f, .07f, .12f, .74f + r * .18f);
                float t = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg / Sweep + .5f;
                if (t >= 0f && t <= 1f)
                {
                    int tick = Mathf.RoundToInt(t * 40);
                    bool major = tick % 5 == 0;
                    if (r >= .91f && r <= .956f)
                        color = t > warning ? Amber : Cyan;
                    else if (r > (major ? .78f : .83f) && r < .89f &&
                        Mathf.Abs(t * 40 - tick) < (major ? .13f : .07f))
                        color = major ? Color.white : new Color(.65f, .77f, .84f);
                }
                pixels[y * size + x] = color;
            }
            dial = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FieldJump.Speedometer" };
            dial.SetPixels32(pixels);
            dial.Apply(true, true);
        }

        internal void Dispose()
        {
            if (dial != null)
                Object.Destroy(dial);
        }
    }
}
