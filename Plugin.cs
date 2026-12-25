using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using CrcMove;
using CrcMove.Controller;
using HarmonyLib;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    [BepInPlugin("CRC3D3.FieldJump", "CRC3D3.FieldJump", "0.9.0")]
    [HarmonyPatch(typeof(BaseMoveController))]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        private static ConfigEntry<KeyCode> jumpKey;
        private static ConfigEntry<KeyCode> rideKey;
        private static ConfigEntry<KeyCode> passengerKey;
        private static ConfigEntry<KeyCode> returnToCheckpointKey;
        private static ConfigEntry<KeyCode> previousDifficultyKey;
        private static ConfigEntry<KeyCode> nextDifficultyKey;
        private static ConfigEntry<RaceDifficulty> raceDifficulty;
        private static ConfigEntry<bool> hideMobs;
        private static ConfigEntry<bool> showTutorial;
        private static ConfigFile records;
        internal static BepInEx.Logging.ManualLogSource Log { get; private set; }
        private static ConfigEntry<float> height;
        private static ConfigEntry<bool> adjustFollow;
        private static ConfigEntry<float> warpDistance;
        private static ConfigEntry<bool> reduceSkirtSway;
        private static ConfigEntry<bool> avoidWalls;
        private Speedometer speedometer;

        internal static bool AvoidWalls => avoidWalls.Value;
        internal static bool ReduceSkirtSway => reduceSkirtSway.Value;
        internal static float JumpHeight => height.Value;
        internal static KeyCode JumpKey => jumpKey.Value;
        internal static KeyCode ReturnToCheckpointKey => returnToCheckpointKey.Value;
        internal static KeyCode PreviousDifficultyKey => previousDifficultyKey.Value;
        internal static KeyCode NextDifficultyKey => nextDifficultyKey.Value;
        internal static RaceDifficulty Difficulty => raceDifficulty.Value;
        internal static float RaceTopSpeed => Difficulty.Level().Kmh / 3.6f;
        internal static bool HideMobs => hideMobs.Value;
        internal static bool ShowTutorial
        {
            get => showTutorial.Value;
            set => showTutorial.Value = value;
        }

        private static string CourseKey(Course course) =>
            course.Id + "_" + Difficulty.Level().Kmh.ToString(System.Globalization.CultureInfo.InvariantCulture);

        internal static ConfigEntry<int> PersonalBestTimeMs(Course course) => records.Bind(StreetRace.RaceId,
            $"BestTimeMs_{CourseKey(course)}Kmh", 0, "最高速設定ごとの自己ベスト（ミリ秒、0 は未完走）");

        internal static string GhostPath(Course course) =>
            System.IO.Path.Combine(Paths.ConfigPath, "FieldJump", $"ghost_{CourseKey(course)}Kmh.bin");

        internal static void SelectDifficulty()
        {
            int step = (Scourt.Utility.InputUtility.GetKeyDown(nextDifficultyKey.Value) ? 1 : 0) -
                (Scourt.Utility.InputUtility.GetKeyDown(previousDifficultyKey.Value) ? 1 : 0);
            if (step != 0)
                raceDifficulty.Value = (RaceDifficulty)Mathf.Clamp((int)Difficulty + step, 0,
                    RaceDifficulties.Levels.Length - 1);
        }

        private void Awake()
        {
            Log = Logger;
            records = new ConfigFile(System.IO.Path.Combine(Paths.ConfigPath, "FieldJump", "records.cfg"), false);
            jumpKey = Config.Bind("Input", "Jump", KeyCode.Space, "フィールドでジャンプするキー");
            rideKey = Config.Bind("Input", "Ride", KeyCode.B, "フィールドで電動キックボードに乗り降りするキー");
            passengerKey = Config.Bind("Input", "Passenger", KeyCode.Q, "同行メイドをキックボードの後ろに乗せる・降ろすキー");
            returnToCheckpointKey = Config.Bind("Input", "ReturnToCheckpoint", KeyCode.Backspace, "レースで直前のチェックポイントに戻るキー");
            previousDifficultyKey = Config.Bind("Input", "PreviousDifficulty", KeyCode.LeftArrow,
                "スタート地点のコース全体図でレースの難易度を1段下げるキー");
            nextDifficultyKey = Config.Bind("Input", "NextDifficulty", KeyCode.RightArrow,
                "スタート地点のコース全体図でレースの難易度を1段上げるキー");
            string levels = string.Join("、", System.Array.ConvertAll(
                (RaceDifficulty[])System.Enum.GetValues(typeof(RaceDifficulty)),
                d => $"{d} は{d.Level().Label}（最高速 {d.Level().Kmh} km/h）"));
            raceDifficulty = Config.Bind(StreetRace.RaceId, "Difficulty", RaceDifficulty.Normal,
                $"キックボード・レースの難易度。{levels}。自己ベストとゴーストは難易度ごとに保存する");
            if (!System.Enum.IsDefined(typeof(RaceDifficulty), raceDifficulty.Value))
                raceDifficulty.Value = RaceDifficulty.Normal;
            foreach (var obsoleteKey in new[] { "TopSpeedKmh", "ReduceGripOnTurnIn" })
                Config.Remove(Config.Bind(StreetRace.RaceId, obsoleteKey, "").Definition);
            hideMobs = Config.Bind(StreetRace.RaceId, "HideMobs", true,
                "レース中だけフィールドのモブとメインメイド以外のNPCを非表示にする");
            showTutorial = Config.Bind(StreetRace.RaceId, "ShowTutorial", true,
                "次のレースの前に遊び方を表示する。一度読むと false になる");
            reduceSkirtSway = Config.Bind("Motion", "ReduceSkirtSway", true,
                "ジャンプ中、ダッシュ中、乗車中にスカートの揺れを抑える");
            height = Config.Bind("Jump", "Height", 1.8f, new ConfigDescription(
                "ジャンプの高さ（m）", new AcceptableValueRange<float>(0.2f, 4f)));
            adjustFollow = Config.Bind("Follow", "AdjustFollow", true,
                "同行メイドの動き出しを早め、主人公との距離に合わせて追従速度を調整する（自動ジャンプとワープには影響しません）");
            warpDistance = Config.Bind("Follow", "WarpDistance", 20f, new ConfigDescription(
                "同行メイドがプレイヤーの近くにワープする距離（m）", new AcceptableValueRange<float>(3f, 100f)));
            avoidWalls = Config.Bind("Camera", "AvoidWalls", true,
                "フィールドの三人称視点で壁が主人公を遮るとカメラを近づける");
            Harmony.CreateAndPatchAll(typeof(Plugin));
            Harmony.CreateAndPatchAll(typeof(FieldCamera));
            Harmony.CreateAndPatchAll(typeof(RaceEntry));
        }

        private void OnGUI()
        {
            if (settings != null && settings.isShowWnd)
                windows.OnGUI();
            if (Event.current.type != EventType.Repaint)
                return;
            var player = PlayerMoveController.Instance;
            if (player != null && player.isActiveAndEnabled && player.IsFieldCameraMode &&
                player.inputEnabled && player.TryGetComponent<Jump>(out var jump) && jump.Ride != null)
            {
                speedometer ??= new Speedometer();
                speedometer.Draw(jump.Ride);
            }
            RaceEntry.DrawPreview();
        }

        private void OnDestroy() => speedometer?.Dispose();

        internal static bool CanControl(PlayerMoveController player) =>
            player.inputEnabled && !player.IsInputLocked && !player.IsMoveSuppressed &&
            player.playerInput.currentMode == PlayerInput.Mode.Move && (!player.IsStartEvent || RaceEntry.InRange(player));

        internal static bool CanUseField(BaseMoveController actor, PlayerMoveController player) =>
            player != null && actor.CharacterController.enabled && !actor.IsHoldingNow &&
            (actor.CurrentMoveState == BaseMoveController.MoveState.Idle ||
             (actor is ChaserMoveController && actor.CurrentMoveState == BaseMoveController.MoveState.Chase)) &&
            !actor.InElevator && !player.inElevatorNow && !MovingWalkway.IsRiding(actor.CharacterController);

        [HarmonyPrefix, HarmonyPatch("ProcessMovement")]
        private static bool Drive(BaseMoveController __instance, ref float ___m_ForwardSpeed)
        {
            if (!(__instance is PlayerMoveController player) || !player.TryGetComponent<Jump>(out var jump) ||
                jump.Ride == null)
                return true;
            if (!CanUseField(player, player) || !CanControl(player) || player.IsSetMovePoint ||
                player.AnimationManager.IsPlayingClip)
            {
                jump.Dismount();
                return true;
            }
            ___m_ForwardSpeed = jump.WaitingForStart ? 0f : jump.Ride.Drive(jump.InFlight);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(ChaserMoveController), "Update")]
        private static bool FollowOnFoot(ChaserMoveController __instance)
        {
            var player = __instance.Target;
            return player == null || !player.TryGetComponent<Jump>(out var jump) ||
                jump.Ride?.Passenger != __instance;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Scourt.Utility.InputUtility), nameof(Scourt.Utility.InputUtility.GetKeyDown), typeof(KeyCode))]
        private static void IgnoreRaceKeys(KeyCode key, ref bool __result)
        {
            if (!__result || (key != KeyCode.E && key != KeyCode.B))
                return;
            var player = PlayerMoveController.Instance;
            if (player != null && player.TryGetComponent<Jump>(out var jump) && jump.Race != null)
                __result = false;
        }

        internal static bool IgnoredRaceKeyDown(KeyCode key) => Input.GetKeyDown(key);

        [HarmonyPostfix, HarmonyPatch(typeof(PlayerInput), nameof(PlayerInput.ProcessInput))]
        private static void ThrottleWithShift(PlayerInput __instance, bool __result, ref Vector2 ___m_Movement,
            ref bool ___m_HasMoveDirection, ref bool ___m_Dash)
        {
            if (!__result || __instance.currentMode != PlayerInput.Mode.Move || ___m_Movement != Vector2.zero ||
                !Scourt.Utility.InputUtility.GetKey(KeyCode.LeftShift) ||
                Scourt.Utility.InputUtility.GetKey(KeyCode.S) || Scourt.Utility.InputUtility.GetKey(KeyCode.A))
                return;
            var player = PlayerMoveController.Instance;
            if (player == null || !player.TryGetComponent<Jump>(out var jump) || jump.Ride == null)
                return;
            ___m_Movement.y = 1f;
            ___m_HasMoveDirection = true;
            ___m_Dash = !GameMain.ConfigManager.game.DefaultMoveRun;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(CRC.InputManager), nameof(CRC.InputManager.GetKeyDown))]
        private static bool AllowWalkToggle(CRC.VirtualKeyCode virtualKeyCode)
        {
            if (virtualKeyCode != CRC.VirtualKeyCode.ToggleWalkTogetherType ||
                !CRC.InputManager.KeyCodeTable.TryGetValue(virtualKeyCode, out var key) || key != passengerKey.Value)
                return true;
            var player = PlayerMoveController.Instance;
            return player == null || !player.TryGetComponent<Jump>(out var jump) || jump.Ride == null;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(CRC.GameManager), nameof(CRC.GameManager.CallMainMenu))]
        private static void RetireFromRace()
        {
            var player = PlayerMoveController.Instance;
            if (player != null && player.TryGetComponent<Jump>(out var jump))
                jump.Race?.Retire();
        }

        [HarmonyPrefix, HarmonyPatch("SetFootGround")]
        private static bool UpdateGround(BaseMoveController __instance)
        {
            var actor = __instance;
            var chaser = actor as ChaserMoveController;
            if (!(actor is PlayerMoveController) && chaser == null)
                return true;

            var player = chaser != null ? chaser.Target : (PlayerMoveController)actor;
            actor.TryGetComponent<Jump>(out var jump);
            if (!CanUseField(actor, player))
            {
                jump?.ResetMotion();
                return true;
            }

            bool canMove = CanControl(player) && !actor.AnimationManager.IsPlayingClip;
            if (!canMove && (jump == null || !jump.InFlight))
            {
                jump?.ResetMotion();
                return true;
            }

            if (jump == null)
                jump = actor.gameObject.AddComponent<Jump>();
            if (Time.deltaTime > 0f)
            {
                if (canMove && chaser != null && actor.CurrentMoveState == BaseMoveController.MoveState.Chase &&
                    Vector3.Distance(player.transform.position, actor.transform.position) >= warpDistance.Value &&
                    player.TryGetComponent<Jump>(out var leader) && leader.Ride == null && leader.TryBringNear(chaser))
                    return false;

                bool pressed = chaser == null && canMove && !jump.WaitingForStart && Scourt.Utility.InputUtility.GetKeyDown(jumpKey.Value);
                jump.Step(actor, pressed, height.Value);
                if (chaser == null && canMove && !player.IsSetMovePoint)
                {
                    if (jump.Race != null && Scourt.Utility.InputUtility.GetKeyDown(returnToCheckpointKey.Value))
                        jump.Race.Recover();
                    else if (Scourt.Utility.InputUtility.GetKeyDown(rideKey.Value))
                        jump.ToggleRide(player);
                    else if (jump.Ride != null && jump.Race == null && Scourt.Utility.InputUtility.GetKeyDown(passengerKey.Value))
                        jump.TogglePassenger();
                }
                jump.UpdateSkirt(ReduceSkirtSway);
            }
            return false;
        }

        [HarmonyPostfix, HarmonyPatch("CalculateMoveVector")]
        private static void ApplyMomentum(BaseMoveController __instance, ref Vector3 __result)
        {
            if (__instance is PlayerMoveController player && player.CurrentMoveState == BaseMoveController.MoveState.Idle &&
                !player.IsHoldingNow && player.TryGetComponent<Jump>(out var jump))
                __result = jump.HorizontalMove(player, __result);
        }

        // 追従開始、停止、経路の到着判定を同じフレームだけ揃える。
        [HarmonyPrefix, HarmonyPatch("Update")]
        private static void StartFollowing(BaseMoveController __instance, ref float ___m_ChaseStartDistance,
            ref float ___m_ChaseStopDistance, ref float ___m_NearCharaDistance,
            out (float start, float stop, float near) __state)
        {
            __state = default;
            if (!(__instance is ChaserMoveController chaser) || !adjustFollow.Value ||
                chaser.Target == null || chaser.IsHoldingNow ||
                (chaser.CurrentMoveState != BaseMoveController.MoveState.Idle &&
                 chaser.CurrentMoveState != BaseMoveController.MoveState.Chase))
                return;

            var player = chaser.Target;
            var delta = player.transform.position - chaser.transform.position;
            if (!player.IsMove || !player.inputEnabled || delta.sqrMagnitude > ___m_ChaseStartDistance * ___m_ChaseStartDistance ||
                Vector3.Dot(player.transform.forward, delta) <= 0f)
                return;

            __state = (___m_ChaseStartDistance, ___m_ChaseStopDistance, ___m_NearCharaDistance);
            float spacing = chaser.CharacterController.radius + player.CharacterController.radius;
            ___m_ChaseStartDistance = spacing + 0.05f;
            ___m_ChaseStopDistance = ___m_NearCharaDistance = spacing;
        }

        [HarmonyPostfix, HarmonyPatch("Update")]
        private static void RestoreFollowDistances(ref float ___m_ChaseStartDistance, ref float ___m_ChaseStopDistance,
            ref float ___m_NearCharaDistance, (float start, float stop, float near) __state)
        {
            if (__state.start > 0f)
                (___m_ChaseStartDistance, ___m_ChaseStopDistance, ___m_NearCharaDistance) = __state;
        }

        [HarmonyPostfix, HarmonyPatch("CalculateTargetSpeed")]
        private static void AdjustFollowSpeed(BaseMoveController __instance, ref float __result)
        {
            if (!(__instance is ChaserMoveController chaser) || !adjustFollow.Value || chaser.Target == null ||
                chaser.CurrentMoveState != BaseMoveController.MoveState.Chase || chaser.IsHoldingNow ||
                !chaser.Target.IsMove || !chaser.TryGetComponent<Jump>(out var jump) || jump.InFlight)
                return;

            var player = chaser.Target;
            var delta = player.transform.position - chaser.transform.position;
            float distance = Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
            // 主人公と同じ最高速度では、ダッシュ中に開いた差を縮められない。
            const float followDistance = 1.6f;
            float targetSpeed = player.CurrentSpeed + (distance - followDistance) * 3f;
            if (Vector3.Dot(player.transform.forward, delta) > 0f)
                targetSpeed = Mathf.Max(targetSpeed, player.CurrentSpeed * 0.65f);
            __result = Mathf.Clamp(targetSpeed, 0f, __result * 1.2f);
        }

        [HarmonyPrefix, HarmonyPatch("CalculateMoveVector")]
        private static void MatchFollowSpeed(BaseMoveController __instance, ref float ___m_ForwardSpeed, float ___m_MaxSpeed)
        {
            if (!(__instance is ChaserMoveController chaser) || chaser.Target == null ||
                chaser.CurrentMoveState != BaseMoveController.MoveState.Chase || chaser.IsHoldingNow ||
                !chaser.TryGetComponent<Jump>(out var jump) || Time.deltaTime <= 0f ||
                (!adjustFollow.Value && !jump.InFlight))
                return;

            var player = chaser.Target;
            var delta = Vector3.ProjectOnPlane(player.transform.position - chaser.transform.position, Vector3.up);
            float distance = delta.magnitude;
            float approachTime = Time.deltaTime;
            if (jump.InFlight || !player.IsMove)
                approachTime = Mathf.Max(0.15f, approachTime);
            else if (player.IsDush && Vector3.Dot(chaser.transform.forward, delta) > 0f)
            {
                // 短い停止後は主人公にだけダッシュ速度が残るため、離れていく速度に追従する。
                float awaySpeed = player.CurrentSpeed * Vector3.Dot(player.transform.forward, delta.normalized);
                float deficit = Mathf.Min(awaySpeed, ___m_MaxSpeed) - ___m_ForwardSpeed;
                if (deficit > 0f)
                    ___m_ForwardSpeed += deficit * (1f - Mathf.Exp(-Time.deltaTime / 0.08f));
            }
            float spacing = chaser.CharacterController.radius + player.CharacterController.radius;
            float limit = Mathf.Max(0f, distance - spacing) / approachTime;
            ___m_ForwardSpeed = Mathf.Min(___m_ForwardSpeed, limit);
        }

        [HarmonyPostfix, HarmonyPatch(nameof(BaseMoveController.SetPos), typeof(Vector3))]
        private static void CancelOnWarp(BaseMoveController __instance)
        {
            if ((__instance is PlayerMoveController || __instance is ChaserMoveController) &&
                __instance.TryGetComponent<Jump>(out var jump))
            {
                jump.ResetMotion();
                Physics.SyncTransforms();
            }
        }
    }

    internal sealed class Jump : MonoBehaviour
    {
        private enum Phase { Ground, PushOff, Flight, SecondFlight, Landing }
        private const float PushTime = 0.07f;
        private const float LandTime = 0.18f;
        private const float AirAcceleration = 9f;
        private const float AirTurnAcceleration = 14f;
        private const float DashAirTurnAcceleration = 22f;
        private const float AirDrag = 0.35f;
        private const float DashAirDrag = 2.3f;
        private Vector3 horizontalVelocity;
        private float takeoffSpeed;
        private float? dashLean;
        private BaseMoveController owner;
        private FieldFloor floor;
        internal FieldGeometry Geometry => floor?.Geometry;
        private readonly ParkBoundary boundary = new ParkBoundary();
        private bool runningJump;
        private bool standingJump;
        private bool captureStride;
        private Phase phase;
        private float elapsed;
        private float speed;
        private float launchSpeed;
        private float takeoffY;
        private float fallWeight;
        private float armFallWeight;
        private Vector3? lastGround;
        private JumpPose pose;
        private const float SkirtInertia = 0.16f;
        private static readonly System.Func<BaseMoveController, bool> IsDashing =
            AccessTools.MethodDelegate<System.Func<BaseMoveController, bool>>(
                AccessTools.Method(typeof(BaseMoveController), "IsDashing"));
        private readonly List<DynamicSkirtBone> skirts = new List<DynamicSkirtBone>();
        private bool reducingSway;

        internal bool InFlight => phase == Phase.Flight || phase == Phase.SecondFlight;
        internal Ride Ride { get; private set; }
        internal StreetRace Race { get; set; }
        internal bool WaitingForStart => Race != null && Race.Waiting;

        internal bool CanStartRace => Race == null && phase == Phase.Ground;

        internal void StartRace(PlayerMoveController player, Course course)
        {
            foreach (var result in GetComponents<StreetRace>())
                result.StopRace();
            Race = gameObject.AddComponent<StreetRace>();
            Race.Begin(player, this, course);
        }

        internal void PlaceRider(PlayerMoveController player, Vector3 point, Vector3 direction)
        {
            ResetJump();
            direction.y = 0f;
            var rotation = Quaternion.LookRotation(direction);
            Ride ??= new Ride(player, this);
            player.Camera.aroundAngle = new Vector2(rotation.eulerAngles.y, Ride.ViewPitch + Ride.ViewTilt);
            player.SetRotation(rotation);
            player.maid.body0.AddMoveControllerDelta(point - transform.position);
            Ride.Recover(point);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit) => Ride?.HitWall(hit);

        internal void ToggleRide(PlayerMoveController player)
        {
            if (phase != Phase.Ground)
                return;
            if (Ride != null)
            {
                Dismount();
                return;
            }
            horizontalVelocity = Vector3.zero;
            UpdateSkirt(false);
            Ride = new Ride(player, this);
        }

        internal void TogglePassenger()
        {
            if (phase != Phase.Ground)
                return;
            if (Ride.Passenger == null)
                Ride.BoardPassenger();
            else
            {
                TryBringNear(Ride.Passenger);
                Ride.DropPassenger();
            }
        }

        internal void Dismount()
        {
            Race?.StopRace();
            if (Ride == null)
                return;
            Ride.Destroy();
            Ride = null;
            if (owner != null && !owner.IsSetMovePoint)
                owner.StopMovementImmediately();
        }

        internal void UpdateSkirt(bool enabled)
        {
            bool active = enabled && Ride == null && owner != null && owner.maid != null && owner.maid.body0 != null &&
                (phase != Phase.Ground || (owner.IsMove && IsDashing(owner)));
            if (active == reducingSway)
                return;

            reducingSway = active;
            if (active)
            {
                owner.maid.body0.GetComponentsInChildren(skirts);
                skirts.RemoveAll(s => s.IsAnchorInertiaChanged || !s.isActiveAndEnabled);
                foreach (var skirt in skirts)
                    skirt.ChangeInertia(SkirtInertia, transform);
                return;
            }

            foreach (var skirt in skirts)
                if (skirt != null && skirt.IsAnchorInertiaChanged && skirt.TempAnchorInertiaValue == SkirtInertia)
                    skirt.RevertInertia();
            skirts.Clear();
        }

        internal Vector3 HorizontalMove(PlayerMoveController player, Vector3 movement)
        {
            if (phase == Phase.Ground)
            {
                horizontalVelocity = player.IsMove ? Vector3.ProjectOnPlane(movement, Vector3.up) : Vector3.zero;
                return movement;
            }

            if (phase == Phase.Landing)
            {
                float remaining = 1f - Mathf.Clamp01(Time.deltaTime / (LandTime - elapsed));
                var target = player.IsMove ? movement : Vector3.zero;
                horizontalVelocity = Vector3.Lerp(target, horizontalVelocity, remaining * remaining);
            }
            else if (player.IsMove)
            {
                float alignment = horizontalVelocity == Vector3.zero ? 1f :
                    Vector3.Dot(horizontalVelocity.normalized, movement.normalized);
                float turn = InFlight && runningJump && player.IsDush ? DashAirTurnAcceleration : AirTurnAcceleration;
                float acceleration = Mathf.Lerp(turn, AirAcceleration, alignment);
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, movement, acceleration * Time.deltaTime);
            }
            else
            {
                float drag = runningJump && InFlight ? DashAirDrag : AirDrag;
                horizontalVelocity *= Mathf.Exp(-drag * Time.deltaTime);
            }
            return horizontalVelocity;
        }

        internal void ResetMotion()
        {
            Dismount();
            ResetJump();
        }

        private void ResetJump()
        {
            UpdateSkirt(false);
            phase = Phase.Ground;
            fallWeight = armFallWeight = 0f;
            horizontalVelocity = Vector3.zero;
            lastGround = null;
            runningJump = false;
            standingJump = false;
            boundary.Restore();
            pose?.Restore();
        }

        internal bool TryBringNear(ChaserMoveController chaser)
        {
            if (!lastGround.HasValue || InFlight || phase == Phase.PushOff)
                return false;

            var controller = chaser.CharacterController;
            var feet = transform.position;
            float radius = controller.radius;
            float spacing = owner.CharacterController.radius + radius + 0.3f;
            for (int i = 0; i < 8; i++)
            {
                var offset = Quaternion.AngleAxis(i * 45f, Vector3.up) * -transform.forward * spacing;
                var target = feet + offset;
                if (!floor.Find(target, 0.35f, 0.25f, out float ground))
                    continue;

                target.y = ground;
                var waist = Vector3.up * controller.center.y;
                var bottom = target + Vector3.up * (radius + controller.skinWidth);
                var top = target + Vector3.up * (controller.height - radius);
                if (Physics.Linecast(feet + waist, target + waist, FieldFloor.GroundMask, QueryTriggerInteraction.Ignore) ||
                    Physics.CheckCapsule(bottom, top, radius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                    continue;

                chaser.SetFollowNavmeshAgent(false);
                chaser.StopMovementImmediately();
                chaser.SetPosAsMovement(target);
                chaser.SetRotation(transform.rotation);
                return true;
            }
            return false;
        }

        private bool NeedsJump(ChaserMoveController chaser, float height)
        {
            if (chaser.CurrentMoveState != BaseMoveController.MoveState.Chase || !chaser.IsMove)
                return false;

            var controller = chaser.CharacterController;
            var feet = transform.position;
            var toTarget = Vector3.ProjectOnPlane(chaser.Target.transform.position - feet, Vector3.up);
            var direction = toTarget.normalized;
            var origin = feet + Vector3.up * controller.stepOffset;
            float reach = Mathf.Min(controller.radius + 0.65f, toTarget.magnitude);
            if (!Physics.Raycast(origin, direction, out var hit, reach, FieldFloor.GroundMask, QueryTriggerInteraction.Ignore) ||
                hit.normal.y > 0.3f)
                return false;

            var apex = feet + Vector3.up * height;
            if (hit.collider is BoxCollider wall && ParkBoundary.CanCross(wall, controller, floor, apex))
                return true;

            if (height <= controller.stepOffset)
                return false;
            var above = apex + direction * (hit.distance + 0.05f);
            return Physics.Raycast(above, Vector3.down, out var ledge, height - controller.stepOffset,
                       FieldFloor.GroundMask, QueryTriggerInteraction.Ignore) &&
                   ledge.collider == hit.collider && ledge.normal.y > 0.5f;
        }

        private void BeginFlight(float velocity)
        {
            if (velocity > 0f)
                Ride?.Sound.Jump();
            phase = Phase.Flight;
            takeoffY = transform.position.y;
            fallWeight = armFallWeight = 0f;
            speed = launchSpeed = velocity;
            takeoffSpeed = horizontalVelocity.magnitude;
            dashLean = null;
        }

        internal void Step(BaseMoveController actor, bool pressed, float height)
        {
            owner = actor;
            var chaser = actor as ChaserMoveController;
            if (chaser != null)
            {
                if (!chaser.Target.TryGetComponent<Jump>(out var leader) || leader.floor == null)
                    return;
                if (floor?.Geometry != leader.floor.Geometry)
                    floor = new FieldFloor(leader.floor.Geometry);
            }
            else
                floor ??= new FieldFloor(new FieldGeometry());

            float dt = Time.deltaTime;
            float gravity = actor.gravity;
            // 本体は移動入力がないフレームに水平移動を省略する。
            if (chaser == null && Ride == null && phase != Phase.Ground && !actor.IsMove && !actor.IsSetMovePoint)
                actor.MoveCharacterController(horizontalVelocity * dt);
            elapsed += dt;
            if (!InFlight)
            {
                float below = .25f;
                if (Race != null && lastGround.HasValue)
                    below += .3f * Vector3.Distance(lastGround.Value, transform.position);
                bool grounded = floor.Find(transform.position, 0.35f, below, out float ground, out var normal);
                bool rolling = phase == Phase.Ground || phase == Phase.Landing;
                float lift = Ride?.UpdateGround(normal, rolling && !pressed ? lastGround : null) ?? 0f;
                if (grounded)
                {
                    Snap(actor, ground);
                    lastGround = transform.position;
                }
                if (!grounded || lift > 0f)
                {
                    BeginFlight(Mathf.Min(lift, Mathf.Sqrt(2f * gravity * height)));
                    elapsed = 0f;
                    runningJump = false;
                    standingJump = false;
                }
                else
                {
                    if (phase == Phase.Landing && elapsed >= LandTime)
                        phase = Phase.Ground;
                    if (phase == Phase.Ground && (pressed || (chaser != null && NeedsJump(chaser, height))))
                    {
                        runningJump = Ride == null && (chaser != null ||
                            (actor is PlayerMoveController player && player.IsDush && player.IsMove));
                        standingJump = Ride == null && chaser == null && !actor.IsMove;
                        captureStride = standingJump;
                        fallWeight = armFallWeight = 0f;
                        phase = Phase.PushOff;
                        elapsed = 0f;
                    }
                    if (phase != Phase.PushOff || elapsed < PushTime)
                        return;

                    BeginFlight(Mathf.Sqrt(2f * gravity * height));
                    if (chaser != null && chaser.GetMoveSpeed() > chaser.WalkSpeed * 0.02f)
                        dashLean = 20f;
                    captureStride |= runningJump;
                    elapsed -= PushTime;
                    dt = elapsed;
                }
            }
            else if (Ride != null && pressed && phase == Phase.Flight && launchSpeed > 0f)
            {
                phase = Phase.SecondFlight;
                Ride.Sound.AirJump();
                speed = launchSpeed;
                elapsed = 0f;
            }

            float nextSpeed = Mathf.Max(speed - gravity * dt, -25f);
            float rise = (speed + nextSpeed) * 0.5f * dt;
            speed = nextSpeed;
            float landingY = 0f;
            bool contact = rise < 0f && floor.Find(transform.position, 0.05f, -rise, out landingY);
            if (contact)
                rise = landingY - transform.position.y;

            var controller = actor.CharacterController;
            if (Mathf.Abs(rise) >= controller.minMoveDistance)
            {
                actor.MoveCharacterController(Vector3.up * rise);
                if (rise > 0f && (controller.collisionFlags & CollisionFlags.Above) != 0)
                    speed = 0f;
                contact |= rise < 0f && (controller.collisionFlags & CollisionFlags.Below) != 0;
            }
            if (contact)
            {
                if (floor.Find(transform.position, 0.1f, controller.skinWidth + 0.05f, out float ground))
                    Snap(actor, ground);
                boundary.Restore();
                Ride?.Sound.Land(-speed);
                phase = Phase.Landing;
                elapsed = 0f;
            }
            else if (transform.position.y < (lastGround ?? actor.InitPos).y - 80f ||
                     (transform.position.y <= floor.LowerLimit && (lastGround ?? actor.InitPos).y > floor.LowerLimit))
            {
                var ground = lastGround ?? actor.InitPos;
                if (Ride == null)
                    actor.SetPos(ground);
                else
                {
                    Ride.Recover(ground);
                    ResetJump();
                }
            }
            else if (launchSpeed > 0f)
                boundary.AllowCrossing(controller, floor);
        }

        private static void Snap(BaseMoveController actor, float y)
        {
            var delta = Vector3.up * (y - actor.transform.position.y);
            if (Mathf.Abs(delta.y) < 0.0001f)
                return;
            actor.transform.position += delta;
            actor.maid.body0.AddMoveControllerDelta(delta);
        }

        private void Update()
        {
            pose?.Restore();
            Ride?.Restore();
        }

        private void OnDisable()
        {
            ResetMotion();
            if (owner is PlayerMoveController)
                floor?.Geometry.Clear();
            floor = null;
        }

        private void LateUpdate()
        {
            if (phase == Phase.Ground && Ride == null)
                return;
            var actor = owner;
            if (actor == null || !actor.isActiveAndEnabled || actor.IsHoldingNow ||
                actor.maid == null || actor.maid.body0 == null || actor.maid.body0.m_trBones == null)
            {
                ResetMotion();
                return;
            }
            if (Ride != null)
            {
                float bend = phase switch
                {
                    Phase.PushOff => elapsed / PushTime,
                    Phase.Flight => 0.5f,
                    Phase.SecondFlight => Mathf.SmoothStep(1f, 0.5f, elapsed / LandTime),
                    Phase.Landing => Mathf.Sin(Mathf.PI * elapsed / LandTime),
                    _ => 0f
                };
                Ride.Apply(actor.maid.body0.m_trBones, bend, InFlight ? null : floor);
                return;
            }
            if (pose == null || pose.Root != actor.maid.body0.m_trBones)
                pose = new JumpPose(actor.maid.body0.m_trBones);

            if (InFlight)
            {
                float drop = takeoffY - transform.position.y;
                fallWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 2.5f, drop));
                armFallWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 6f, drop));
            }
            float blend = phase == Phase.Landing ? Mathf.SmoothStep(1f, 0f, elapsed / 0.12f)
                : InFlight ? 1f : 0f;
            float crouch = 0f;
            float tuck = 0f;
            if (captureStride)
            {
                pose.Dash.Capture(transform);
                captureStride = false;
            }
            if (runningJump)
            {
                if (phase == Phase.PushOff)
                    crouch = 0.25f * Mathf.SmoothStep(0f, 1f, elapsed / PushTime);
                else if (phase == Phase.Landing)
                {
                    pose.Dash.Apply(transform, Mathf.SmoothStep(1f, 0f, elapsed / 0.13f), 1f, 1f, dashLean);
                    crouch = Mathf.Lerp(0.32f, 1f, fallWeight) * Mathf.Sin(Mathf.PI * elapsed / LandTime);
                }
                else
                {
                    if (actor is PlayerMoveController)
                    {
                        float ratio = horizontalVelocity.magnitude / Mathf.Max(takeoffSpeed, 0.1f);
                        dashLean = Mathf.SmoothStep(-7f, 15f, Mathf.InverseLerp(0.4f, 1f, ratio));
                    }
                    pose.Dash.Apply(transform, Mathf.SmoothStep(0f, 1f, elapsed / 0.15f),
                        Mathf.SmoothStep(0f, 1f, elapsed / 0.35f),
                        Mathf.SmoothStep(0f, 1f, -speed / launchSpeed), dashLean);
                }
            }
            else if (phase == Phase.PushOff)
                crouch = Mathf.SmoothStep(0f, 1f, elapsed / PushTime);
            else if (InFlight)
            {
                if (launchSpeed > 0f)
                    crouch = Mathf.Clamp01(1f - elapsed / 0.08f);
                tuck = Mathf.SmoothStep(0f, 1f, elapsed / 0.2f);
                if (speed < 0f)
                {
                    tuck *= launchSpeed > 0f ? Mathf.Lerp(1f, 0.5f, -speed / launchSpeed) : 0.5f;
                    if (floor.Find(transform.position, 0f, 1.1f, out float ground))
                        tuck *= Mathf.SmoothStep(0f, 1f, (transform.position.y - ground) / 1.1f);
                }
            }
            else
                crouch = Mathf.Sin(Mathf.PI * elapsed / LandTime);
            if (standingJump)
            {
                pose.Dash.ApplyStanding(transform, phase == Phase.Landing ? blend : 1f, tuck);
                crouch *= Mathf.Lerp(0.45f, 1f, fallWeight);
                tuck = 0f;
            }
            pose.Apply(crouch, tuck, transform, fallWeight * blend, armFallWeight * blend,
                runningJump && dashLean.HasValue && phase == Phase.Landing);
        }
    }
}
