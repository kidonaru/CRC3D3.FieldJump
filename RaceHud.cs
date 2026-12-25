using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed partial class StreetRace
    {
        private static readonly Color Navy = new Color(.027f, .063f, .115f, .94f);
        private static readonly Color Ice = new Color(.66f, .78f, .87f);
        private static readonly Color Lime = new Color(.76f, 1f, .13f);
        private static readonly Color Mint = new Color(.1f, .93f, .66f);
        private static readonly Color Blue = new Color(.18f, .85f, 1f);
        private static readonly Color Amber = new Color(1f, .58f, .2f);
        private static readonly Color Slate = new Color(.09f, .16f, .23f);
        private static string SlowDown =>
            GameMain.ConfigManager.game.DefaultMoveRun ? "左 Shift を押して減速" : "左 Shift を離して減速";
        private static string[] Tips => new[]
        {
            $"急カーブの手前では {SlowDown}しましょう",
            "ジャンプ中にマウスでカーブの出口を向くと、着地からドリフトできます",
            $"坂の頂上で飛び出さないように、{SlowDown}しましょう"
        };
        private GUIStyle label;
        private float scale;

        private static string Clock(int ms) => ms == 0 ? "--:--.---" :
            $"{ms / 60000:00}:{ms / 1000 % 60:00}.{ms % 1000:000}";

        private Rect Box(float x, float y, float w, float h) =>
            new Rect(Screen.width * .5f + x * scale, y * scale, w * scale, h * scale);

        private void Bar(float x, float y, float w, float h, Color color)
        {
            var tint = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(Box(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = tint;
        }

        private void Text(float x, float y, float width, float height, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            label.normal.textColor = color;
            label.alignment = anchor;
            label.fontSize = Mathf.RoundToInt(size * scale);
            GUI.Label(Box(x, y, width, height), text, label);
        }

        private void Panel(float x, float y, float width, float height, Color color)
        {
            var original = GUI.matrix;
            var tilt = Matrix4x4.identity;
            tilt.m01 = -.17f;
            tilt.m03 = (y + height * .5f) * scale * .17f;
            GUI.matrix = original * tilt;
            Bar(x, y, width, height, color);
            GUI.matrix = original;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
                return;
            label ??= new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold, wordWrap = false, richText = false, padding = new RectOffset()
            };
            scale = Mathf.Min(Screen.height / 900f, Screen.width / 720f);
            if (phase == Phase.Result)
            {
                if (finishMs > 0)
                    Results();
                else
                {
                    Bar(-260, 35, 520, 48, Navy);
                    Text(-260, 35, 520, 48, message, 20, Color.white);
                }
            }
            else if (phase == Phase.Briefing)
                Tutorial();
            else if (Waiting)
            {
                int count = Countdown;
                Panel(-68, 88, 136, 88, Navy);
                Text(-60, 86, 120, 88, count.ToString(), 56, Color.white);
                for (int i = 0; i < 3; i++)
                    Panel(-75 + 47 * i, 178, 42, 6, i < count ? Lime : Navy);
            }
            else
            {
                DrawMap();
                Running();
            }
        }

        private void Tutorial()
        {
            bool run = GameMain.ConfigManager.game.DefaultMoveRun;
            var rows = new (string Label, string Text, Color Color)[]
            {
                ("W", run ? "高速で前に進む" : "前に進む", Lime),
                ("マウス", "視点を回した方向に曲がる", Lime),
                ("左 Shift + W", run ? "低速で走る" : "高速で走る", Lime),
                (Plugin.JumpKey.ToString(), "ジャンプ。空中でもう一度押すと二段ジャンプ", Lime),
                ("スタートダッシュ", run ? "「2」で 左 Shift + W。発進後は Shift を離す" :
                    "カウント「2」の直後に 左 Shift + W を長押し", Amber),
                ("赤い矢印", $"急カーブ。手前で {SlowDown}", Amber)
            };
            float bottom = 157 + rows.Length * 39;
            Panel(-300, 36, 600, 50, Blue);
            Text(-300, 36, 600, 50, "レースの遊び方", 25, Navy);
            Bar(-300, 91, 600, bottom - 36, Navy);
            Text(-284, 103, 568, 42, $"矢印に沿って、{course.GateCount} か所のゲートを順番に通ります", 18, Color.white);
            for (int i = 0; i < rows.Length; i++)
            {
                float row = 151 + i * 39;
                Bar(-284, row, 160, 34, Slate);
                Text(-284, row, 160, 34, rows[i].Label, 16, rows[i].Color);
                Text(-108, row, 392, 34, rows[i].Text, 17, Color.white, TextAnchor.MiddleLeft);
            }
            Text(-284, bottom, 568, 40, "E でカウントダウン開始", 20, Lime);
        }

        private void Running()
        {
            var point = course.Route[target].At;
            var delta = point - transform.position;
            var view = player.Camera.transform.forward;
            float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(view, Vector3.up),
                Vector3.ProjectOnPlane(delta, Vector3.up), Vector3.up);

            Panel(-246, 23, 94, 60, Blue);
            Panel(-148, 23, 214, 60, Navy);
            Panel(70, 23, 176, 60, Navy);
            Text(-243, 22, 53, 60, Rank().ToString(), 38, Navy);
            Text(-196, 30, 39, 45, $"/ {opponents.Count + 1}", 19, Navy);

            bool finish = target == course.Route.Length - 1;
            Text(-145, 26, 86, 21, finish ? "ゴール" : "ゲート", 12, Ice);
            Text(-145, 44, 86, 32, $"{passed:00}/{course.GateCount}", 19, Color.white);
            var arrow = Box(-51, 38, 31, 31);
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, arrow.center);
            GUI.DrawTexture(arrow, pointer);
            GUI.matrix = matrix;
            Text(-22, 23, 84, 60, $"{delta.magnitude:F0} m", 21, Lime);

            Text(78, 26, 160, 21, "タイム", 12, Ice);
            Text(78, 44, 160, 32, Clock(Mathf.RoundToInt(elapsed * 1000)), 23, Color.white);
            float width = 495f / course.GateCount;
            for (int i = 0; i < course.GateCount; i++)
                Panel(-252 + width * i, 86, width - 3, 5, i < passed ? Mint : i == passed ? Lime : Navy);

            if (elapsed < recoveredUntil)
            {
                Panel(-95, 111, 190, 34, Blue);
                Text(-95, 111, 190, 34, "コースに復帰", 17, Navy);
            }
            else if (elapsed < .9f)
            {
                Panel(-76, 116, 152, 44, Lime);
                Text(-76, 116, 152, 44, "スタート！", 23, Navy);
            }
            else if (passed > 0 && elapsed - split < 1.45f)
            {
                float x = ghost == null ? -125 : -174;
                Panel(x, 111, 107, 34, Mint);
                Panel(x + 109, 111, 141, 34, Navy);
                Text(x, 111, 107, 34, $"CP {passed:00} 通過", 16, Navy);
                Text(x + 109, 111, 141, 34, Clock(run.SplitsMs[passed - 1]), 18, Color.white);
                if (ghost != null)
                {
                    int gap = run.SplitsMs[passed - 1] - ghost.SplitsMs[passed - 1];
                    Panel(x + 252, 111, 96, 34, Navy);
                    Text(x + 252, 111, 96, 34, $"{gap / 1000f:+0.000;-0.000;0.000}", 18, gap <= 0 ? Mint : Amber);
                }
            }

            var screen = player.Camera.GetComponent<Camera>().WorldToScreenPoint(point + Vector3.up * 6.7f);
            float y = (Screen.height - screen.y) / scale;
            if (screen.z > 6f && y > 176f)
            {
                float x = (screen.x - Screen.width * .5f) / scale;
                Panel(x - 41, y - 25, 82, 25, Lime);
                Text(x - 41, y - 25, 82, 25, finish ? "ゴール" : $"CP {passed + 1:00}", 16, Navy);
            }

            if (elapsed < tipUntil)
            {
                Panel(-280, 150, 560, 34, Navy);
                Text(-280, 150, 560, 34, Tips[tip], 16, Color.white);
            }
        }

        private int Rank()
        {
            int rank = 1;
            float progress = course.Progress(transform.position, last, target, out _);
            foreach (var opponent in opponents)
                if (opponent.Finish > 0f || opponent.Gate > target ||
                    (opponent.Gate == target && opponent.ProgressIndex > progress))
                    rank++;
            return rank;
        }

        private void Results()
        {
            int count = standings.Count + 1;
            float bottom = 143 + count * 39;
            float leader = place == 1 ? split : standings[0].Finish;
            bool best = previousBest == 0 || finishMs < previousBest;
            Panel(-208, 36, 126, 65, place == 1 ? Lime : Blue);
            Panel(-78, 36, 286, 65, Navy);
            Text(-208, 36, 126, 65, $"{place} 位", 32, Navy);
            Text(-78, 36, 286, 65, Clock(finishMs), 33, Color.white);

            Bar(-208, 106, 416, bottom - 48, Navy);
            Text(-192, 109, 62, 30, "順位", 14, Ice);
            Text(-104, 109, 140, 30, "タイム", 14, Ice);
            Text(55, 109, 127, 30, "首位との差", 14, Ice, TextAnchor.MiddleRight);
            for (int i = 1; i <= count; i++)
            {
                bool mine = i == place;
                var rival = mine ? null : standings[i < place ? i - 1 : i - 2];
                float time = mine ? split : rival.Finish;
                bool dnf = float.IsInfinity(time);
                float row = 142 + (i - 1) * 39;
                Bar(-194, row, 388, 36, mine ? Blue : Slate);
                Bar(-194, row, 6, 36, mine ? Color.white : RivalColors[rival.ColorIndex]);
                var ink = mine ? Navy : Color.white;
                Text(-188, row, 56, 36, i.ToString("00"), 18, ink);
                Text(-104, row, 140, 36, dnf ? "未完走" : Clock(Mathf.RoundToInt(time * 1000f)), 19, ink);
                string gap = i == 1 || dnf ? "—" : $"+{time - leader:F3}";
                Text(54, row, 128, 36, gap, 17, mine ? Navy : Ice, TextAnchor.MiddleRight);
            }

            string badge = previousBest == 0 ? "初完走" : best ? "自己ベスト更新" : "自己ベスト";
            string diff = previousBest == 0 ? "" : $"   {(finishMs - previousBest) / 1000f:+0.000;-0.000;0.000} 秒";
            Text(-204, bottom, 408, 47, message ?? $"{badge}    {Clock(record.Value)}{diff}", 17, best ? Mint : Ice);
        }
    }
}
