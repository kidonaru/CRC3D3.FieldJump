using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using CrcMove.Controller;
using UnityEngine;
using static CRC3D3.FieldJump.Course;

namespace CRC3D3.FieldJump
{
    internal sealed partial class StreetRace : MonoBehaviour
    {
        internal const string RaceId = "KickboardRace";
        private const float MashGuardSeconds = .5f;
        private const float DashWindowStart = 1f;
        private const float JumpVoiceDelay = .25f;
        private const float RankSettleSeconds = 1f;

        private enum Phase { Briefing, Countdown, Racing, Result }

        private Course course;
        private PlayerMoveController player;
        private Jump jump;
        private readonly List<Opponent> opponents = new List<Opponent>();
        private List<Opponent> standings;
        private RaceModels models;
        private List<Maid> hiddenNpcs;
        private readonly HashSet<Maid> formerPassengers = new HashSet<Maid>();
        private Phase phase;
        private Vector3 previous;
        private float elapsed, split, offCourseTime, recoveredUntil, tipUntil;
        private int last, target, passed, ticks;
        private static int tip = -1;
        private string message;
        private ConfigEntry<int> record;
        private int previousBest;
        private int finishMs;
        private int place;
        private GhostRun run, ghost;
        private string ghostPath;
        private GhostRider ghostRider;
        private float? revSince;
        private RaceVoice voice;
        private float airTime, rankTime;
        private int settledRank;
        internal bool Waiting => phase == Phase.Briefing || phase == Phase.Countdown;
        private int Countdown => Mathf.CeilToInt(3f - elapsed);
        internal bool Revving => phase == Phase.Countdown && revSince.HasValue;

        private static float DashSpeed(float? pressedAt) =>
            pressedAt >= DashWindowStart ? Mathf.Lerp(20f, 5f, (pressedAt.Value - DashWindowStart) / 2f) : 0f;

        internal void Begin(PlayerMoveController player, Jump jump, Course course)
        {
            this.player = player;
            this.jump = jump;
            this.course = course;
            if (course == null)
            {
                Result("コースを読み込めませんでした");
                return;
            }
            try
            {
                voice = new RaceVoice();
                record = Plugin.PersonalBestTimeMs(course);
                previousBest = record.Value;
                run = new GhostRun { SplitsMs = new int[course.GateCount] };
                ghostPath = Plugin.GhostPath(course);
                ghost = GhostRun.Load(ghostPath);
                if (ghost != null && (ghost.FinishMs != previousBest || ghost.SplitsMs.Length != course.GateCount))
                    ghost = null;
                var candidates = RaceRival.Candidates(player);
                if (candidates.Length == 0)
                {
                    Result("参加できる非同行メイドがいません");
                    return;
                }

                models = new RaceModels();
                models.SuspendPlacedCollisions();
                foreach (var maid in candidates)
                    opponents.Add(new Opponent(this, maid, opponents.Count));
                var route = course.Route;
                var path = Array.ConvertAll(route, p => p.At);
                models.RacingLine(path);
                foreach (var branch in course.Branches)
                    models.RacingLine(branch, skipFirst: true);
                for (int i = 1; i < route.Length; i++)
                {
                    var road = route[i].Road;
                    if ((road == Surface.Viaduct || road == Surface.Asphalt) && road != route[i - 1].Road)
                    {
                        int end = Array.FindIndex(route, i + 1, p => p.Road != road);
                        models.Road(new ArraySegment<Vector3>(path, i, end - i + 1), road == Surface.Viaduct,
                            route[i - 1].Road == Surface.Roof, route[end].Road == Surface.Roof);
                    }
                    if (route[i].Gate)
                        models.StreetGate(path[i], course.GateDirection(i), course.HalfWidth(i), i == route.Length - 1);
                    if (i + 1 < route.Length && route[i].AutoSign && course.Turn(i) > MinSignTurn(road))
                        models.Chevrons(path[i - 1], path[i], path[i + 1], course.HalfWidth(i) + 3f, jump.Geometry);
                }
                foreach (var sign in course.Signs)
                    for (int i = 1; i < sign.Points.Length; i++)
                        models.EdgeChevrons(sign.Points[i - 1], sign.Points[i], jump.Geometry,
                            left: sign.Arrows == Side.Left);
                foreach (var wall in course.Walls)
                    models.RoofWall(wall);
                models.HideLightsOnRoad();
                models.HideTrees(course.HiddenTrees, jump.Geometry);
                foreach (var ramp in course.Ramps)
                    models.JumpRamp(ramp.Lip, ramp.Direction, RampRun, ramp.Height);

                NextGate();
                Place();
                if (jump.Ride.Passenger == null)
                    jump.Ride.BoardPassenger();
                if (Plugin.HideMobs)
                    HideNpcs();
                if (ghost != null)
                    ghostRider = new GhostRider(player);
                if (!Plugin.ShowTutorial)
                    StartCountdown();
            }
            catch (Exception ex)
            {
                Debug.LogError("レースの準備に失敗しました。" + ex);
                Result("コースを準備できませんでした");
            }
        }

        private void StartCountdown()
        {
            phase = Phase.Countdown;
            elapsed = 0f;
            jump.Ride.Sound.Countdown();
        }

        internal void Say(RaceScene scene) => voice.Say(jump.Ride.Passenger?.maid, scene);

        internal bool CanSwapPassenger(Maid maid) => phase != Phase.Result && jump.Ride?.Passenger != null &&
            opponents.Exists(o => !o.Retired && o.Rider.Maid == maid);

        internal void SwapPassenger(Maid maid)
        {
            var opponent = opponents.Find(o => !o.Retired && o.Rider.Maid == maid);
            var former = jump.Ride.Passenger.maid;
            GameMain.SoundManager.StopVoice(former);
            jump.Ride.DropPassenger();
            opponent.Rider.Dispose();
            maid.bodyController.GetPositionAndRotation(out var position, out var rotation);
            bool swapped = maid.walkTogether.SetWalkTogetherType(
                CrcMove.WalkTogether.WalkTogetherType.Follow, restoreDailyActivity: false);
            if (swapped)
            {
                former.bodyController.SetPositionAndRotation(position, rotation);
                formerPassengers.Add(former);
            }
            opponent.Rider = new RaceRival(swapped ? former : maid);
            jump.Ride.BoardPassenger();
        }

        private void WatchRace(float dt)
        {
            float before = airTime;
            airTime = jump.InFlight ? airTime + dt : 0f;
            if (before < JumpVoiceDelay && airTime >= JumpVoiceDelay)
                Say(RaceScene.Jump);

            int rank = Rank();
            rankTime = rank == settledRank ? 0f : rankTime + dt;
            if (rankTime < RankSettleSeconds)
                return;
            Say(rank < settledRank ? RaceScene.Passed : RaceScene.Overtaken);
            settledRank = rank;
            rankTime = 0f;
        }

        private void NextGate()
        {
            target = course.NextGate(last);
            models.HighlightStreetGate(passed);
        }

        private void Place()
        {
            offCourseTime = 0f;
            previous = course.Route[last].At;
            jump.PlaceRider(player, previous, course.Route[last + 1].At - previous);
        }

        internal void Recover()
        {
            if (phase != Phase.Racing)
                return;
            Place();
            Say(RaceScene.Recover);
        }

        internal void ReturnToCourse()
        {
            Recover();
            recoveredUntil = elapsed + 1.2f;
            tipUntil = elapsed + 5f;
            tip = (tip + 1) % Tips.Length;
        }

        internal void Retire()
        {
            jump.Dismount();
            var rotation = Quaternion.LookRotation(course.StartDirection);
            player.SetPosWithChaser(course.StartPoint, rotation.eulerAngles);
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
                if (phase == Phase.Briefing)
                {
                    if (elapsed >= MashGuardSeconds && Plugin.IgnoredRaceKeyDown(KeyCode.E))
                    {
                        // 設定の保存で例外が出てもレースが始まるように、先にカウントダウンへ進める。
                        StartCountdown();
                        Plugin.ShowTutorial = false;
                    }
                    return;
                }
                bool revving = player.playerInput.MoveInput.y > 0f && Scourt.Utility.InputUtility.GetKey(KeyCode.LeftShift);
                revSince = revving ? revSince ?? elapsed : (float?)null;
                if (Countdown > 0)
                {
                    if (Countdown != count)
                        jump.Ride.Sound.Countdown();
                    return;
                }
                phase = Phase.Racing;
                elapsed = 0f;
                jump.Ride.Sound.RaceStart();
                jump.Ride.RaceMotion.Speed = DashSpeed(revSince);
                foreach (var opponent in opponents)
                    opponent.Launch();
                settledRank = Rank();
                Say(RaceScene.Start);
                return;
            }

            elapsed += dt;
            Simulate(Mathf.FloorToInt(elapsed * TickRate));
            foreach (var opponent in opponents)
                opponent.Draw();
            if (phase == Phase.Result)
                return;
            WatchRace(dt);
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
            float t = course.Entry(target, previous, current);
            previous = current;
            if (t < 0f)
            {
                offCourseTime = course.OffCourse(current, last, target) ? offCourseTime + dt : 0f;
                if (offCourseTime >= .8f)
                    ReturnToCourse();
                return;
            }

            offCourseTime = 0f;
            last = target;
            passed++;
            split = elapsed - (1f - t) * dt;
            run.SplitsMs[passed - 1] = Mathf.RoundToInt(split * 1000f);
            if (last < course.Route.Length - 1)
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
            Say(place == 1 ? RaceScene.Win : RaceScene.Lose);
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
                try { run.Save(ghostPath); }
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
            internal RaceRival Rider { get; set; }
            internal readonly int ColorIndex;
            internal RideMotion Motion;
            private Vector3 from, escape;
            private float avoidTime;
            internal Vector3 Position;
            internal int Gate;
            internal float Finish;
            internal bool Retired => Rider == null;
            internal float ProgressIndex { get; private set; }
            private readonly float lane, turnIn, pace, cornering, revAt;
            private readonly StreetRace race;
            private readonly Course course;
            private int next = 1, lastGate;
            private Vector3 destination;
            private bool airborne;
            private float rampExit, safeSpeed;
            private float yaw, slope, vertical, ground;

            internal Opponent(StreetRace race, Maid maid, int index)
            {
                this.race = race;
                course = race.course;
                Gate = course.NextGate(0);
                ColorIndex = index;
                (lane, turnIn, pace, cornering) = index switch
                {
                    0 => (-1.3f, .41f, 1f, 1.4f),
                    1 => (1.3f, .32f, .97f, 1.25f),
                    _ => (2.43f, .32f, .93f, 1.1f)
                };
                revAt = DashWindowStart + UnityEngine.Random.value;
                yaw = Quaternion.LookRotation(course.StartDirection).eulerAngles.y;
                Position = course.StartPoint + Vector3.Cross(Vector3.up, course.StartDirection) * (lane * .92f);
                ground = Position.y;
                Aim();
                Rider = new RaceRival(maid);
            }

            internal Opponent CopyForPrediction() => (Opponent)MemberwiseClone();

            internal void Launch() => Motion = new RideMotion { TravelYaw = yaw, Speed = DashSpeed(revAt) };

            private void Aim()
            {
                var forward = course.GateDirection(next);
                var right = Vector3.Cross(Vector3.up, forward);
                destination = course.Route[next].At + right * lane;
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
                rampExit = course.RampExit(next);

                safeSpeed = float.PositiveInfinity;
                float room = 0f, reach = Plugin.RaceTopSpeed * Plugin.RaceTopSpeed / (2f * RideMotion.Brake);
                for (int i = next; i < course.Route.Length - 1 && room < reach; room += course.Run(i), i++)
                {
                    safeSpeed = Mathf.Min(safeSpeed, RideMotion.BrakingSpeed(SpeedLimit(i), room));
                    float exit = course.RampExit(i + 1);
                    if (exit > 0f)
                        safeSpeed = Mathf.Min(safeSpeed,
                            RideMotion.BrakingSpeed(RampSpeed, room + course.Run(i) - exit - RampRun));
                }
            }

            private float SpeedLimit(int i)
            {
                var route = course.Route;
                float limit = cornering * RideMotion.CornerSpeed(route[i - 1].At, route[i].At, route[i + 1].At);
                float rise = course.Grade(i - 1);
                if (rise > 0f && course.Grade(i) <= LaunchGrade)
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
                if (next < course.Route.Length - 1 && delta.magnitude < lead)
                {
                    next++;
                    Aim();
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
                    if (Motion.Speed > RideMotion.DriftEntrySpeed)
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
                ProgressIndex = course.Progress(Position, Mathf.Min((int)ProgressIndex, next - 1), next, out _);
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
                float t = course.Entry(Gate, from, Position);
                if (t < 0f)
                {
                    if (next >= Gate && Vector3.Dot(Position - course.Route[Gate].At, course.GateDirection(Gate)) > 5f)
                        Recover();
                    return;
                }
                lastGate = Gate;
                if (Gate == course.Route.Length - 1)
                {
                    Finish = (tick + t) / TickRate;
                    next = 1;
                    ProgressIndex = 0f;
                    Aim();
                }
                else
                    Gate = course.NextGate(Gate);
            }

            private void Recover()
            {
                next = lastGate + 1;
                Position = course.Route[lastGate].At;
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
                int i = Mathf.Min((int)ProgressIndex, course.Route.Length - 2);
                float surface = Mathf.Lerp(course.Route[i].At.y, course.Route[i + 1].At.y, ProgressIndex - i);
                foreach (var ramp in course.Ramps)
                {
                    var offset = Position - ramp.Lip;
                    if (Mathf.Abs(surface - ramp.Lip.y) > 1f ||
                        Mathf.Abs(Vector3.Dot(offset, Vector3.Cross(Vector3.up, ramp.Direction))) > 4f)
                        continue;
                    float along = Vector3.Dot(offset, ramp.Direction);
                    if (along <= 0f)
                        surface += ramp.Height * Mathf.Clamp01(1f + along / RampRun);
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
                Rider.Move(Position, Quaternion.Euler(pitch, yaw, 0f), Motion, Mathf.Clamp01((Position.y - ground) / 2f),
                    race.phase == Phase.Countdown && race.elapsed >= revAt);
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
            models?.RestorePlacedCollisions();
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
            if (player == null || !player.isActiveAndEnabled || CRC.Save.GameSaveManager.IsLoading)
                return;
            foreach (var maid in formerPassengers)
                GameMain.GameManager.worldManager.RestoreDailyActivity(maid);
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
