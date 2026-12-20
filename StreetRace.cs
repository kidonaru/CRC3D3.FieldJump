using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed partial class StreetRace : MonoBehaviour
    {
        internal const string RaceId = "KickboardGrandPrix";

        private enum Phase { Countdown, Racing, Result }

        private const float RampRun = 12f;
        private const float RampHeight = 2.1f;
        private const float RampSpeed = 50f;
        private const float LaunchGrade = .001f;
        private static readonly Vector3 roofLip = new Vector3(-148, 20, 69.3f);
        private static readonly Vector3[] roofBypass =
        {
            new Vector3(-177, 20, 69), new Vector3(-164, 20, 66), new Vector3(-132, 20, 53),
            new Vector3(-111, 20, 53), new Vector3(-97, 20, 65), new Vector3(-87, 20, 70)
        };

        private static readonly (Vector3 Lip, Vector3 Forward)[] ramps =
        {
            (roofLip, Vector3.right),
            (new Vector3(-230, -.04f, 289), new Vector3(-5, 0, -6).normalized),
            (new Vector3(171, 0, 110), Vector3.right),
            (new Vector3(46, 22, -130), Vector3.left)
        };

        private enum Surface { Existing, Viaduct, Asphalt, Roof }

        private readonly struct Point
        {
            internal readonly Vector3 Position;
            internal readonly Surface RoadToNext;
            internal readonly bool Gate;

            internal Point(float x, float y, float z, Surface roadToNext = Surface.Existing, bool gate = false)
            {
                Position = new Vector3(x, y, z);
                RoadToNext = roadToNext;
                Gate = gate;
            }
        }

        private static readonly Point[] route =
        {
            new Point(-275, -.04f, -113),
            new Point(-275, -.04f, -16, Surface.Viaduct),
            new Point(-275, 3.2f, 0, Surface.Viaduct),
            new Point(-270, 7.3f, 19, Surface.Viaduct),
            new Point(-258, 11.5f, 35, Surface.Viaduct, gate: true),
            new Point(-239, 16.3f, 47, Surface.Viaduct),
            new Point(-216, 21.6f, 56, Surface.Viaduct),
            new Point(-196, 22, 64, Surface.Viaduct),
            new Point(-177, 20, 69, Surface.Roof),
            new Point(-87, 20, 70, Surface.Viaduct),
            new Point(-65, 25, 75, Surface.Viaduct),
            new Point(-34, 30, 81, Surface.Viaduct),
            new Point(0, 32, 88, Surface.Viaduct, gate: true),
            new Point(34, 31, 76, Surface.Viaduct),
            new Point(59, 29, 59, Surface.Viaduct),
            new Point(76, 26, 55, Surface.Viaduct),
            new Point(100, 20, 55, Surface.Roof),
            new Point(131, 20, 53, Surface.Roof),
            new Point(164, 20, 68, Surface.Roof),
            new Point(177, 20, 69, Surface.Viaduct),
            new Point(199, 22, 67, Surface.Viaduct),
            new Point(218, 22.5f, 69, Surface.Viaduct),
            new Point(247, 16, 80, Surface.Viaduct),
            new Point(268, 8, 106, Surface.Viaduct),
            new Point(275, -.04f, 144),
            new Point(275, -.04f, 197, gate: true),
            new Point(275, -.04f, 236),
            new Point(242, -.04f, 276, Surface.Viaduct),
            new Point(209, 2, 297, Surface.Viaduct),
            new Point(161, 5, 301, Surface.Viaduct),
            new Point(125, 6.5f, 318, Surface.Viaduct, gate: true),
            new Point(114, 7, 347, Surface.Viaduct),
            new Point(126, 6, 375, Surface.Viaduct),
            new Point(122, 4, 397, Surface.Viaduct),
            new Point(101, 2, 414, Surface.Viaduct),
            new Point(68, -.04f, 427),
            new Point(0, -.04f, 452),
            new Point(-68, -.04f, 427),
            new Point(-135, -.04f, 403, gate: true),
            new Point(-245, -.04f, 271),
            new Point(-275, -.04f, 236),
            new Point(-275, -.04f, 200, Surface.Asphalt, gate: true),
            new Point(-259, 0, 162, Surface.Asphalt),
            new Point(-221, 0, 146, Surface.Asphalt),
            new Point(-120, 0, 146, Surface.Viaduct),
            new Point(-64, 8, 123, Surface.Viaduct),
            new Point(-28, 9, 97, Surface.Viaduct),
            new Point(0, 9.5f, 87, Surface.Viaduct, gate: true),
            new Point(32, 9, 97, Surface.Viaduct),
            new Point(64, 8, 110, Surface.Viaduct),
            new Point(110, 0, 110, Surface.Asphalt),
            new Point(157, 0, 110, Surface.Asphalt),
            new Point(220, 0, 110, Surface.Asphalt),
            new Point(259, 0, 94, Surface.Asphalt),
            new Point(275, -.04f, 55, Surface.Viaduct, gate: true),
            new Point(275, 7, 20, Surface.Viaduct),
            new Point(275, 20, -44, Surface.Viaduct),
            new Point(275, 22, -64, Surface.Viaduct),
            new Point(263, 23, -103, Surface.Viaduct),
            new Point(232, 23, -130, Surface.Viaduct),
            new Point(190, 22, -136, Surface.Viaduct),
            new Point(160, 19, -148, Surface.Viaduct),
            new Point(147, 15, -179, Surface.Viaduct),
            new Point(160, 12, -210, Surface.Viaduct),
            new Point(190, 10, -223, Surface.Viaduct, gate: true),
            new Point(221, 10, -210, Surface.Viaduct),
            new Point(234, 11, -179, Surface.Viaduct),
            new Point(229, 13, -145, Surface.Viaduct),
            new Point(202, 15, -107, Surface.Viaduct, gate: true),
            new Point(157, 17, -105, Surface.Viaduct),
            new Point(117, 21, -123, Surface.Viaduct),
            new Point(83, 22, -130, Surface.Viaduct),
            new Point(-3, 22, -130, Surface.Viaduct),
            new Point(-37, 22, -144, Surface.Viaduct),
            new Point(-51, 22, -178, Surface.Viaduct, gate: true),
            new Point(-37, 22, -212, Surface.Viaduct),
            new Point(-3, 22, -226, Surface.Viaduct),
            new Point(50, 18, -226, Surface.Viaduct),
            new Point(110, 14, -226, Surface.Viaduct),
            new Point(145, 14, -233, Surface.Viaduct),
            new Point(178, 14, -246, Surface.Viaduct),
            new Point(191, 14, -263, Surface.Viaduct, gate: true),
            new Point(180, 14, -284, Surface.Viaduct),
            new Point(135, -.04f, -338),
            new Point(68, -.04f, -363, gate: true),
            new Point(0, -.04f, -387),
            new Point(-68, -.04f, -363),
            new Point(-135, -.04f, -338, gate: true),
            new Point(-171, -.04f, -295),
            new Point(-222, -.04f, -235),
            new Point(-275, -.04f, -171),
            new Point(-275, -.04f, -113, gate: true)
        };

        private static readonly int gateCount = Array.FindAll(route, p => p.Gate).Length;
        private PlayerMoveController player;
        private Jump jump;
        private readonly List<Opponent> opponents = new List<Opponent>();
        private List<Opponent> standings;
        private RaceModels models;
        private List<Maid> hiddenNpcs;
        private Phase phase;
        private Vector3 previous;
        private float elapsed, split, offCourseTime, recoveredUntil;
        private int last, target, passed, ticks;
        private string message;
        private ConfigEntry<int> record;
        private int previousBest;
        private int finishMs;
        private int place;
        private GhostRun run, ghost;
        private GhostRider ghostRider;
        internal bool Waiting => phase == Phase.Countdown;
        private int Countdown => Mathf.CeilToInt(3f - elapsed);
        internal static Vector3 StartPoint => route[0].Position;

        internal void Begin(PlayerMoveController player, Jump jump)
        {
            this.player = player;
            this.jump = jump;
            try
            {
                record = Plugin.PersonalBestTimeMs();
                previousBest = record.Value;
                run = new GhostRun { SplitsMs = new int[gateCount] };
                ghost = GhostRun.Load(Plugin.GhostPath());
                if (ghost != null && (ghost.FinishMs != previousBest || ghost.SplitsMs.Length != gateCount))
                    ghost = null;
                foreach (var maid in RaceRival.Candidates(player))
                    opponents.Add(new Opponent(this, maid, opponents.Count));
                if (opponents.Count == 0)
                {
                    Result("参加できる非同行メイドがいません");
                    return;
                }

                models = new RaceModels();
                var path = Array.ConvertAll(route, p => p.Position);
                models.RacingLine(path);
                models.RacingLine(roofBypass, bypass: true);
                for (int i = 1; i < route.Length; i++)
                {
                    var road = route[i].RoadToNext;
                    if ((road == Surface.Viaduct || road == Surface.Asphalt) && road != route[i - 1].RoadToNext)
                    {
                        int end = Array.FindIndex(route, i + 1, p => p.RoadToNext != road);
                        models.Road(new ArraySegment<Vector3>(path, i, end - i + 1), road == Surface.Viaduct,
                            route[i - 1].RoadToNext == Surface.Roof, route[end].RoadToNext == Surface.Roof);
                    }
                    if (route[i].Gate)
                        models.StreetGate(path[i], GateDirection(i), HalfWidth(i), i == route.Length - 1);
                    if (i + 1 < route.Length && Turn(i) > 15f)
                        models.Chevrons(path[i - 1], path[i], path[i + 1], HalfWidth(i) + 3f, jump.Geometry);
                }
                models.LeftChevrons(new Vector3(138.3f, 21, 45.9f), new Vector3(165.5f, 21, 60.7f), jump.Geometry);
                models.LeftChevrons(new Vector3(223, 23, 54), new Vector3(233, 23, 61.5f), jump.Geometry);
                models.HideLightsOnRoad();
                foreach (var ramp in ramps)
                    models.JumpRamp(ramp.Lip, ramp.Forward, RampRun, RampHeight);

                NextGate();
                Place();
                if (jump.Ride.Passenger == null)
                    jump.Ride.BoardPassenger();
                if (Plugin.HideMobs)
                    HideNpcs();
                if (ghost != null)
                    ghostRider = new GhostRider(player);
                jump.Ride.Sound.Countdown();
            }
            catch (Exception ex)
            {
                Debug.LogError("レースの準備に失敗しました。" + ex);
                Result("コースを準備できませんでした");
            }
        }

        private static float Turn(int i) => Vector3.Angle(
            Vector3.ProjectOnPlane(route[i].Position - route[i - 1].Position, Vector3.up),
            Vector3.ProjectOnPlane(route[i + 1].Position - route[i].Position, Vector3.up));

        private static float Run(int i) =>
            Vector3.ProjectOnPlane(route[i + 1].Position - route[i].Position, Vector3.up).magnitude;

        private static float Grade(int i) => (route[i + 1].Position.y - route[i].Position.y) / Run(i);

        private static int RampBefore(int i, out float exit)
        {
            exit = 0f;
            for (int r = 0; r < ramps.Length; r++)
            {
                var delta = route[i].Position - ramps[r].Lip;
                exit = Vector3.Dot(delta, ramps[r].Forward);
                if (exit > 0 && exit < (route[i].Position - route[i - 1].Position).magnitude &&
                    (delta - exit * ramps[r].Forward).sqrMagnitude < 1f)
                    return r;
            }
            return -1;
        }

        private static float HalfWidth(int i) =>
            route[i].RoadToNext == Surface.Viaduct || route[i - 1].RoadToNext == Surface.Viaduct ? 8.4f : 5.3f;

        private static Vector3 GateDirection(int i)
        {
            Vector3 point = route[i].Position;
            var incoming = Vector3.ProjectOnPlane(point - route[i - 1].Position, Vector3.up).normalized;
            if (i == route.Length - 1)
                return incoming;
            var outgoing = Vector3.ProjectOnPlane(route[i + 1].Position - point, Vector3.up).normalized;
            return (incoming + outgoing).normalized;
        }

        private void NextGate()
        {
            target = Array.FindIndex(route, last + 1, p => p.Gate);
            models.HighlightStreetGate(passed);
        }

        private void Place()
        {
            offCourseTime = 0f;
            previous = route[last].Position;
            jump.PlaceRider(player, previous, route[last + 1].Position - previous);
        }

        internal void Recover()
        {
            if (phase == Phase.Racing)
                Place();
        }

        internal void Retire()
        {
            jump.Dismount();
            var rotation = Quaternion.LookRotation(route[1].Position - StartPoint);
            player.SetPosWithChaser(StartPoint, rotation.eulerAngles);
            player.Camera.aroundAngle = new Vector2(rotation.eulerAngles.y, player.Camera.aroundAngle.y);
        }

        private void LateUpdate()
        {
            if (phase == Phase.Result && finishMs == 0)
                return;
            if (player == null || !player.isActiveAndEnabled || (phase != Phase.Result && jump.Ride == null))
            {
                StopRace();
                return;
            }

            float dt = Time.deltaTime;
            models.Pulse(Time.time);
            if (Waiting)
            {
                foreach (var opponent in opponents)
                    opponent.Draw();
                ghostRider?.Show(ghost.Frames[0], transform.position);
                if (elapsed == 0f)
                    jump.Ride.Passenger?.maid.body0.PhysicsReset();
                int count = Countdown;
                elapsed += dt;
                if (Countdown > 0)
                {
                    if (Countdown != count)
                        jump.Ride.Sound.Countdown();
                    return;
                }
                phase = Phase.Racing;
                elapsed = 0f;
                jump.Ride.Sound.RaceStart();
                return;
            }

            elapsed += dt;
            Simulate(Mathf.FloorToInt(elapsed * TickRate));
            foreach (var opponent in opponents)
                opponent.Draw();
            if (phase == Phase.Result)
                return;
            if (ghostRider != null)
            {
                if (ghost.TryPose(elapsed, out var frame))
                    ghostRider.Show(frame, transform.position);
                else
                    ghostRider.Hide();
            }
            var frames = run.Frames;
            if (frames.Count == 0 ||
                (int)(elapsed * GhostRun.Rate) > (int)(frames[frames.Count - 1].Time * GhostRun.Rate))
                Record();
            Vector3 current = transform.position;
            float t = Entry(target, previous, current);
            previous = current;
            if (t < 0f)
            {
                float progress = Progress(current, last, target, out float distanceSquared);
                int i = Mathf.Min((int)progress, target - 1);
                float roadY = Mathf.Lerp(route[i].Position.y, route[i + 1].Position.y, progress - i);
                bool outside = distanceSquared >= 24f * 24f || current.y <= roadY - 6f;
                offCourseTime = outside ? offCourseTime + dt : 0f;
                if (offCourseTime >= .8f)
                {
                    Recover();
                    recoveredUntil = elapsed + 1.2f;
                }
                return;
            }

            offCourseTime = 0f;
            last = target;
            passed++;
            split = elapsed - (1f - t) * dt;
            run.SplitsMs[passed - 1] = Mathf.RoundToInt(split * 1000f);
            if (last < route.Length - 1)
            {
                jump.Ride.Sound.Checkpoint();
                NextGate();
                return;
            }

            jump.Ride.Sound.Goal();
            jump.Ride.FinishRace();
            models.HighlightStreetGate(passed);
            standings = opponents.ConvertAll(o => o.CopyForPrediction());
            Simulate(ticks + TickRate * 600, standings);
            foreach (var opponent in standings)
                if (opponent.Finish == 0f)
                    opponent.Finish = float.PositiveInfinity;
            standings.Sort((a, b) => a.Finish.CompareTo(b.Finish));
            finishMs = Mathf.RoundToInt(split * 1000f);
            place = 1;
            foreach (var opponent in standings)
                if (opponent.Finish < split)
                    place++;
            if (previousBest == 0 || finishMs < previousBest)
            {
                try { record.Value = finishMs; }
                catch (Exception ex)
                {
                    Debug.LogError("自己ベストの保存に失敗しました。" + ex);
                    message = "自己ベストを保存できませんでした";
                }
                if (frames[frames.Count - 1].Time < elapsed)
                    Record();
                run.FinishMs = finishMs;
                try { run.Save(Plugin.GhostPath()); }
                catch (Exception ex)
                {
                    Debug.LogError("ゴーストの保存に失敗しました。" + ex);
                    message = "ゴーストを保存できませんでした";
                }
            }
            Result(message);
        }

        private void Record()
        {
            var posture = jump.Ride.Posture;
            run.Frames.Add(new GhostFrame(elapsed, transform.position, transform.rotation, posture.Board, posture.Lift,
                posture.Speed, posture.Steer, posture.Crouch));
        }

        private static float Entry(int gate, Vector3 from, Vector3 to)
        {
            var delta = to - from;
            var start = from - route[gate].Position;
            var normal = GateDirection(gate);
            float before = Vector3.Dot(start, normal);
            float after = Vector3.Dot(to - route[gate].Position, normal);
            if (before >= 0 || after < 0)
                return -1f;
            float fraction = -before / (after - before);
            var hit = start + delta * fraction;
            float side = Vector3.Dot(hit, Vector3.Cross(Vector3.up, normal));
            return Mathf.Abs(side) <= HalfWidth(gate) + 3.5f && Mathf.Abs(hit.y) <= 8f ? fraction : -1f;
        }

        private static float Progress(Vector3 position, int start, int end, out float nearest)
        {
            nearest = float.PositiveInfinity;
            float progress = start;
            for (int i = start; i < end; i++)
            {
                var edge = route[i + 1].Position - route[i].Position;
                var offset = position - route[i].Position;
                edge.y = offset.y = 0f;
                float t = Mathf.Clamp01(Vector3.Dot(offset, edge) / edge.sqrMagnitude);
                float distance = (offset - t * edge).sqrMagnitude;
                if (distance >= nearest)
                    continue;
                nearest = distance;
                progress = i + t;
            }
            return progress;
        }

        private const int TickRate = 120;

        private void Simulate(int until, List<Opponent> prediction = null)
        {
            var racers = prediction ?? opponents;
            bool withPlayer = prediction == null && phase == Phase.Racing;
            var push = Vector3.zero;
            var end = transform.position;
            for (int tick = ticks; tick < until; tick++)
            {
                bool running = false;
                foreach (var opponent in racers)
                {
                    if (opponent.Retired || (prediction != null && opponent.Finish > 0f))
                        continue;
                    running = true;
                    opponent.Step();
                }
                if (!running)
                    break;

                var rider = Vector3.Lerp(previous, end, (tick + 1f - ticks) / (until - ticks)) + push;
                push += ResolveContacts(racers, rider, withPlayer);
                foreach (var opponent in racers)
                    if (opponent.Finish == 0f)
                        opponent.CheckGate(tick);
            }
            if (prediction == null)
                ticks = until;
            if (push != Vector3.zero)
                player.MoveCharacterController(push);
        }

        private sealed class Opponent
        {
            internal RaceRival Rider { get; private set; }
            internal readonly int ColorIndex;
            internal RideMotion Motion;
            private Vector3 from, escape;
            private float avoidTime;
            internal Vector3 Position;
            internal int Gate = Array.FindIndex(route, 1, p => p.Gate);
            internal float Finish;
            internal bool Retired => Rider == null;
            internal float ProgressIndex { get; private set; }
            private readonly float lane, turnIn, pace;
            private readonly StreetRace race;
            private int next = 1, lastGate, bypass;
            private Vector3 destination;
            private bool airborne;
            private float rampExit, safeSpeed;
            private float yaw, slope, vertical, ground;

            internal Opponent(StreetRace race, Maid maid, int index)
            {
                this.race = race;
                ColorIndex = index;
                (lane, turnIn, pace) = index switch
                {
                    0 => (-1.3f, .4f, 1f),
                    1 => (1.3f, .24f, .92f),
                    _ => (2.43f, .23f, .84f)
                };
                Position = route[0].Position + Vector3.right * (lane * .92f);
                ground = Position.y;
                Aim();
                Rider = new RaceRival(maid);
            }

            internal Opponent CopyForPrediction() => (Opponent)MemberwiseClone();

            private bool CanJumpRoof(float run)
            {
                var approach = Motion;
                approach.Speed = Mathf.Min(Plugin.RaceTopSpeed * pace, Mathf.Sqrt(Motion.Speed * Motion.Speed +
                    2f * RideMotion.Acceleration * Mathf.Max(0f, run)));
                float gravity = race.player.gravity;
                float lift = Mathf.Min(approach.LaunchSpeed(RampHeight / RampRun), Mathf.Sqrt(2f * gravity * Plugin.JumpHeight));
                float flight = (lift + Mathf.Sqrt(lift * lift + 2f * gravity * RampHeight)) / gravity;
                return approach.Speed * flight >= 42f;
            }

            private void Aim()
            {
                bypass = 0;
                var forward = GateDirection(next);
                var right = Vector3.Cross(Vector3.up, forward);
                destination = route[next].Position + right * lane;
                var path = destination - Position;
                if (Mathf.Abs(path.y) < .5f && race.Obstacle(Position, path, out _, out _))
                {
                    for (int i = 1; i <= 4; i++)
                    {
                        float shift = i % 2 == 1 ? i + 1 : -i;
                        if (race.Obstacle(Position, path + shift * right, out _, out _))
                            continue;
                        destination += shift * right;
                        break;
                    }
                }
                rampExit = 0f;
                int ramp = RampBefore(next, out float exit);
                if (ramp >= 0 && ramps[ramp].Lip != roofLip)
                    rampExit = exit;
                else if (ramp >= 0 && !CanJumpRoof(roofLip.x - Position.x))
                    destination = roofBypass[++bypass];

                safeSpeed = float.PositiveInfinity;
                float room = 0f, reach = Plugin.RaceTopSpeed * Plugin.RaceTopSpeed / (2f * RideMotion.Brake);
                for (int i = next; i < route.Length - 1 && room < reach; room += Run(i), i++)
                {
                    safeSpeed = Mathf.Min(safeSpeed, Reachable(SpeedLimit(i), room));
                    ramp = RampBefore(i + 1, out exit);
                    if (ramp >= 0 && ramps[ramp].Lip != roofLip)
                        safeSpeed = Mathf.Min(safeSpeed, Reachable(RampSpeed, room + Run(i) - exit - RampRun));
                }
            }

            private static float Reachable(float limit, float room) =>
                Mathf.Sqrt(limit * limit + 2f * RideMotion.Brake * room);

            private float SpeedLimit(int i)
            {
                float radius = Vector3.ProjectOnPlane(route[i + 1].Position - route[i - 1].Position, Vector3.up).magnitude /
                    (2f * Mathf.Sin(Turn(i) * Mathf.Deg2Rad));
                float limit = pace * RideMotion.MinGripRate * Mathf.Deg2Rad * radius;
                float rise = Grade(i - 1);
                if (rise > 0f && Grade(i) <= LaunchGrade)
                    limit = Mathf.Min(limit, RideMotion.MinLaunchSpeed * Mathf.Sqrt(1f + rise * rise) / rise);
                return limit;
            }

            internal void Step()
            {
                const float dt = 1f / TickRate;
                var delta = destination - Position;
                delta.y = 0f;
                float lookAhead = airborne && ColorIndex == 0 ? .9f : turnIn;
                float lead = Mathf.Max(3f, Motion.Speed * lookAhead);
                if (next < route.Length - 1 && delta.magnitude < lead)
                {
                    if (bypass > 0 && bypass < roofBypass.Length - 1)
                        destination = roofBypass[++bypass];
                    else
                    {
                        next++;
                        Aim();
                    }
                    delta = destination - Position;
                    delta.y = 0f;
                }

                bool approach = rampExit > 0 && delta.magnitude > rampExit + RampRun;
                float target = approach ? RampSpeed : safeSpeed;
                float brakingRoom = delta.magnitude - (approach ? rampExit + RampRun : lead);
                if (avoidTime > 0f)
                {
                    avoidTime -= dt;
                    delta = escape;
                }
                float angle = Mathf.DeltaAngle(yaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
                var input = Vector2.up * pace;
                if (Mathf.Abs(angle) >= 15f)
                {
                    if (Motion.Speed > RideMotion.RaceTurnLimit)
                        input = Vector2.down;
                }
                else if (Motion.Speed * Motion.Speed > target * target + 2f * RideMotion.Brake * brakingRoom)
                {
                    input = Vector2.down;
                    angle = 0f;
                }

                yaw = Mathf.Repeat(yaw + Motion.Step(yaw, angle, input, dt, true, !airborne), 360f);
                from = Position;
                Move(Motion.Velocity * dt);
                ProgressIndex = Progress(Position, Mathf.Min((int)ProgressIndex, next - 1), next, out _);
                UpdateHeight(race.player.gravity, dt);
            }

            internal void Move(Vector3 offset)
            {
                if (!race.Obstacle(Position, offset, out var normal, out float travel))
                {
                    Position += offset;
                    return;
                }

                var advance = offset.normalized * travel;
                Position += advance;
                var remaining = Vector3.ProjectOnPlane(offset - advance, normal);
                if (race.Obstacle(Position, remaining, out _, out float along))
                    remaining = remaining.normalized * along;
                Position += remaining;
                var velocity = Motion.Velocity;
                if (Vector3.Dot(velocity, normal) >= 0f)
                    return;
                var slide = Vector3.ProjectOnPlane(velocity, normal);
                Motion.Velocity = slide;
                if (slide.sqrMagnitude < velocity.sqrMagnitude * .25f && avoidTime <= 0f)
                {
                    var tangent = Vector3.Cross(Vector3.up, normal);
                    if (Vector3.Dot(tangent, destination - Position) < 0f)
                        tangent = -tangent;
                    escape = tangent + normal * .18f;
                    avoidTime = .65f;
                }
            }

            internal void CheckGate(int tick)
            {
                float t = Entry(Gate, from, Position);
                if (t < 0f)
                {
                    if (next >= Gate && Vector3.Dot(Position - route[Gate].Position, GateDirection(Gate)) > 5f)
                        Recover();
                    return;
                }
                lastGate = Gate;
                if (Gate == route.Length - 1)
                {
                    Finish = (tick + t) / TickRate;
                    next = 1;
                    ProgressIndex = 0f;
                    Aim();
                }
                else
                    Gate = Array.FindIndex(route, Gate + 1, p => p.Gate);
            }

            private void Recover()
            {
                next = lastGate + 1;
                Position = route[lastGate].Position;
                ProgressIndex = lastGate;
                ground = Position.y;
                slope = vertical = avoidTime = 0f;
                airborne = false;
                Aim();
                yaw = Quaternion.LookRotation(destination - Position).eulerAngles.y;
                Motion = new RideMotion { TravelYaw = yaw };
            }

            private void UpdateHeight(float gravity, float dt)
            {
                int i = Mathf.Min((int)ProgressIndex, route.Length - 2);
                float surface = Mathf.Lerp(route[i].Position.y, route[i + 1].Position.y, ProgressIndex - i);
                foreach (var ramp in ramps)
                {
                    var offset = Position - ramp.Lip;
                    if (Mathf.Abs(surface - ramp.Lip.y) > 1f ||
                        Mathf.Abs(Vector3.Dot(offset, Vector3.Cross(Vector3.up, ramp.Forward))) > 4f)
                        continue;
                    float distance = Mathf.Abs(Vector3.Dot(offset, ramp.Forward));
                    surface += RampHeight * Mathf.Clamp01(1f - distance / RampRun);
                }

                float grade = (surface - ground) / Mathf.Max(.001f, Motion.Speed * dt);
                if (!airborne && grade <= LaunchGrade)
                {
                    vertical = Mathf.Min(Motion.LaunchSpeed(slope), Mathf.Sqrt(2f * gravity * Plugin.JumpHeight));
                    airborne = vertical > 0f;
                }
                ground = surface;
                slope = grade;
                if (airborne)
                {
                    Position.y += (vertical - .5f * gravity * dt) * dt;
                    vertical -= gravity * dt;
                    airborne = Position.y > ground;
                }
                if (!airborne)
                    Position.y = ground;
            }

            internal void Draw()
            {
                if (Retired)
                    return;
                if (Finish > 0f && race.elapsed >= Finish + 8f)
                {
                    Rider.Dispose();
                    Rider = null;
                    return;
                }
                float pitch = airborne ? 0f : -Mathf.Atan(slope) * Mathf.Rad2Deg;
                Rider.Move(Position, Quaternion.Euler(pitch, yaw, 0f), Motion, Mathf.Clamp01((Position.y - ground) / 2f));
            }
        }

        private void Result(string text)
        {
            phase = Phase.Result;
            message = text;
            if (finishMs > 0)
                EndRace();
            else
                Release();
            Destroy(this, finishMs > 0 ? 12f : 5f);
        }

        private void HideNpcs()
        {
            hiddenNpcs = new List<Maid>();
            NpcController.ApplyFieldNpcConfigVisible(false);
            var mainMaids = GameMain.GameManager.castManager.GetMainMaidList();
            foreach (var maid in GameMain.CharacterManager.allCharaList)
            {
                if (maid == null || !(maid.MoveController is NPCMoveController) || mainMaids.Contains(maid) ||
                    !maid.Visible || !maid.gameObject.activeSelf)
                    continue;
                hiddenNpcs.Add(maid);
                // セーブやイベントの復元に使われる Maid.Visible は変更しない。
                maid.gameObject.SetActive(false);
            }
        }

        private void EndRace()
        {
            if (jump != null && jump.Race == this)
                jump.Race = null;
            ghostRider?.Dispose();
            ghostRider = null;
            if (hiddenNpcs != null)
            {
                foreach (var maid in hiddenNpcs)
                {
                    if (maid == null || !maid.Visible)
                        continue;
                    maid.gameObject.SetActive(true);
                    var point = maid.GetComponentInChildren<CrcMove.Event.MoveRuntimeEventPoint>();
                    if (point != null && point.isActiveAndEnabled)
                        point.RefreshAvailability();
                }
                hiddenNpcs = null;
                NpcController.ApplyFieldNpcConfigVisible(GameMain.ConfigManager?.system.fieldLowPolyNpcVisible ?? true);
            }
        }

        private void Release()
        {
            EndRace();
            ReleaseMap();
            models?.Dispose();
            models = null;
            foreach (var opponent in opponents)
                opponent.Rider?.Dispose();
        }

        internal void StopRace()
        {
            enabled = false;
            Destroy(this);
        }

        private void OnDisable()
        {
            if (phase != Phase.Result || finishMs > 0)
                Release();
        }
    }
}
