using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace CRC3D3.FieldJump
{
    internal sealed class Course
    {
        internal const float RampRun = 12f;
        internal const float RampSpeed = 50f;
        internal const float LaunchGrade = .001f;
        private const float OffCourseDistance = 36f;
        private const float OffCourseDrop = 6f;

        internal enum Surface { Existing, Viaduct, Asphalt, Roof }
        internal enum Side { Left, Right }

        internal sealed class Point
        {
            public Vector3 At { get; private set; }
            public Surface Road { get; private set; }
            public bool Gate { get; private set; }
            public float? GateWidth { get; private set; }
            public bool AutoSign { get; private set; } = true;
        }

        internal sealed class Ramp
        {
            private Vector3 direction;
            public Vector3 Lip { get; private set; }
            public Vector3 Direction { get => direction; private set => direction = value.normalized; }
            public float Height { get; private set; } = 2.1f;
        }

        internal sealed class Sign
        {
            public Side Arrows { get; private set; }
            public Vector3[] Points { get; private set; }
        }

        internal sealed class Tree
        {
            public Vector3 At { get; private set; }
            public float Width { get; private set; } = 4f;
            public bool Planter { get; private set; }
        }

        public string Name { get; private set; }
        public string Id { get; private set; }
        public Point[] Route { get; private set; }
        public Vector3[][] Branches { get; private set; }
        public Ramp[] Ramps { get; private set; }
        public Sign[] Signs { get; private set; }
        public Vector3[][] Walls { get; private set; }
        public Tree[] HiddenTrees { get; private set; }

        internal int GateCount { get; private set; }
        internal Vector3 StartPoint => Route[0].At;
        internal Vector3 StartDirection => Vector3.ProjectOnPlane(Route[1].At - Route[0].At, Vector3.up).normalized;

        internal static string[] Files()
        {
            var files = Directory.GetFiles(Path.GetDirectoryName(typeof(Course).Assembly.Location), "*.yaml");
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }

        internal static Course Load(string path)
        {
            try
            {
                return Read(path);
            }
            catch (Exception ex)
            {
                string line = ex is YamlException yaml ? $"（{yaml.Start.Line} 行目）" : "";
                Plugin.Log.LogError($"コースを読み込めませんでした。{path}{line}\n{ex.GetBaseException().Message}");
                return null;
            }
        }

        private static Course Read(string path)
        {
            var course = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance)
                .WithTypeConverter(new VectorConverter()).Build().Deserialize<Course>(File.ReadAllText(path))
                ?? throw new InvalidDataException("ファイルが空です。");
            course.Branches ??= Array.Empty<Vector3[]>();
            course.Ramps ??= Array.Empty<Ramp>();
            course.Signs ??= Array.Empty<Sign>();
            course.Walls ??= Array.Empty<Vector3[]>();
            course.HiddenTrees ??= Array.Empty<Tree>();
            course.Validate();
            course.GateCount = Array.FindAll(course.Route, p => p.Gate).Length;
            return course;
        }

        private void Validate()
        {
            void Require(bool ok, string message)
            {
                if (!ok)
                    throw new InvalidDataException(message);
            }

            Require(!string.IsNullOrWhiteSpace(Name), "name にコースの表示名が必要です。");
            Require(Regex.IsMatch(Id ?? "", "^[A-Za-z0-9_-]+$"), "id には半角英数字と _ - だけが使えます。");
            Require(Route?.Length >= 2, "route には点が2つ以上必要です。");
            Require(!Array.Exists(Route, p => p == null), "route に中身のない項目があります。");
            int last = Route.Length - 1;
            Require(!Route[0].Gate, "route の 1 番目（スタート）には gate を付けられません。");
            Require(Route[last].Gate, $"route の {last + 1} 番目（ゴール）には gate: true が必要です。");
            foreach (int i in new[] { 0, last })
                Require(Route[i].Road == Surface.Existing, $"route の {i + 1} 番目には road を指定できません。");
            for (int i = 0; i < last; i++)
                Require(Run(i) > 0f, $"route の {i + 1} 番目と {i + 2} 番目の水平位置が同じです。");
            for (int i = 0; i < Route.Length; i++)
                Require(!(Route[i].GateWidth <= 0f), $"route の {i + 1} 番目の gateWidth は 0 より大きくしてください。");
            for (int i = 0; i < Branches.Length; i++)
            {
                var branch = Branches[i];
                Require(branch?.Length >= 2, $"branches の {i + 1} 番目には点が2つ以上必要です。");
                Require(Array.Exists(Route, p => p.At == branch[0]),
                    $"branches の {i + 1} 番目は route にある点から始めてください。");
                for (int j = 1; j < branch.Length; j++)
                    Require(Vector3.ProjectOnPlane(branch[j] - branch[j - 1], Vector3.up) != Vector3.zero,
                        $"branches の {i + 1} 番目の {j} 番目と {j + 1} 番目の水平位置が同じです。");
            }
            for (int i = 0; i < Signs.Length; i++)
                Require(Signs[i]?.Points?.Length >= 2, $"signs の {i + 1} 番目には points が2つ以上必要です。");
            for (int i = 0; i < Walls.Length; i++)
                Require(Walls[i]?.Length >= 2, $"walls の {i + 1} 番目には点が2つ以上必要です。");
        }

        internal int NextGate(int from) => Array.FindIndex(Route, from + 1, p => p.Gate);

        internal float Turn(int i) => Vector3.Angle(
            Vector3.ProjectOnPlane(Route[i].At - Route[i - 1].At, Vector3.up),
            Vector3.ProjectOnPlane(Route[i + 1].At - Route[i].At, Vector3.up));

        internal static float MinSignTurn(Surface road) => road switch
        {
            Surface.Viaduct => 35f,
            Surface.Roof => 15f,
            _ => 25f
        };

        internal float Run(int i) => Vector3.ProjectOnPlane(Route[i + 1].At - Route[i].At, Vector3.up).magnitude;

        internal float Grade(int i) => (Route[i + 1].At.y - Route[i].At.y) / Run(i);

        internal float RampExit(int i)
        {
            foreach (var ramp in Ramps)
            {
                var delta = Route[i].At - ramp.Lip;
                float exit = Vector3.Dot(delta, ramp.Direction);
                if (exit > 0 && exit < (Route[i].At - Route[i - 1].At).magnitude &&
                    (delta - exit * ramp.Direction).sqrMagnitude < 1f)
                    return exit;
            }
            return 0f;
        }

        internal float HalfWidth(int i) => Route[i].GateWidth / 2f ??
            (Route[i].Road == Surface.Viaduct || Route[i - 1].Road == Surface.Viaduct ? 8.4f : 5.3f);

        internal Vector3 GateDirection(int i)
        {
            Vector3 point = Route[i].At;
            var incoming = Vector3.ProjectOnPlane(point - Route[i - 1].At, Vector3.up).normalized;
            if (i == Route.Length - 1)
                return incoming;
            var outgoing = Vector3.ProjectOnPlane(Route[i + 1].At - point, Vector3.up).normalized;
            return (incoming + outgoing).normalized;
        }

        internal float Entry(int gate, Vector3 from, Vector3 to)
        {
            var delta = to - from;
            var start = from - Route[gate].At;
            var normal = GateDirection(gate);
            float before = Vector3.Dot(start, normal);
            float after = Vector3.Dot(to - Route[gate].At, normal);
            if (before >= 0 || after < 0)
                return -1f;
            float fraction = -before / (after - before);
            var hit = start + delta * fraction;
            float side = Vector3.Dot(hit, Vector3.Cross(Vector3.up, normal));
            return Mathf.Abs(side) <= HalfWidth(gate) + 3.5f && Mathf.Abs(hit.y) <= 8f ? fraction : -1f;
        }

        internal float Progress(Vector3 position, int start, int end, out float nearest)
        {
            nearest = float.PositiveInfinity;
            float progress = start;
            for (int i = start; i < end; i++)
            {
                float distance = SqrDistance(position, Route[i].At, Route[i + 1].At, out float t);
                if (distance >= nearest)
                    continue;
                nearest = distance;
                progress = i + t;
            }
            return progress;
        }

        internal bool OffCourse(Vector3 position, int start, int end)
        {
            float progress = Progress(position, start, end, out float nearest);
            int index = Mathf.Min((int)progress, end - 1);
            float roadY = Mathf.Lerp(Route[index].At.y, Route[index + 1].At.y, progress - index);
            foreach (var branch in Branches)
            {
                int rejoin = Array.FindLastIndex(Route, p => p.At == branch[branch.Length - 1]);
                if (Array.FindIndex(Route, p => p.At == branch[0]) >= end || (rejoin >= 0 && rejoin <= start))
                    continue;
                for (int i = 1; i < branch.Length; i++)
                {
                    float distance = SqrDistance(position, branch[i - 1], branch[i], out float t);
                    if (distance >= nearest)
                        continue;
                    nearest = distance;
                    roadY = Mathf.Lerp(branch[i - 1].y, branch[i].y, t);
                }
            }
            return nearest >= OffCourseDistance * OffCourseDistance || position.y <= roadY - OffCourseDrop;
        }

        private static float SqrDistance(Vector3 position, Vector3 from, Vector3 to, out float t)
        {
            var edge = to - from;
            var offset = position - from;
            edge.y = offset.y = 0f;
            t = Mathf.Clamp01(Vector3.Dot(offset, edge) / edge.sqrMagnitude);
            return (offset - t * edge).sqrMagnitude;
        }

        private sealed class VectorConverter : IYamlTypeConverter
        {
            public bool Accepts(Type type) => type == typeof(Vector3);

            public object ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
            {
                float Number() => float.Parse(parser.Consume<Scalar>().Value, CultureInfo.InvariantCulture);
                parser.Consume<SequenceStart>();
                var vector = new Vector3(Number(), Number(), Number());
                parser.Consume<SequenceEnd>();
                return vector;
            }

            public void WriteYaml(IEmitter emitter, object value, Type type, ObjectSerializer serializer) =>
                throw new NotSupportedException();
        }
    }
}
