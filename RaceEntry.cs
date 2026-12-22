using System.Collections.Generic;
using CRC;
using CrcMove;
using CrcMove.Controller;
using CrcMove.UI;
using CrcNavigation;
using HarmonyLib;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    [HarmonyPatch(typeof(FastTravelManager))]
    internal sealed class RaceEntry : MonoBehaviour
    {
        private const string Title = "キックボード・レース";
        private const float PromptSpeed = 5f;
        private static RaceEntry entry;
        private GameObject marker;
        private FastTravelData destination;
        private bool promptVisible;
        private Course shown;
        private StreetRace.CoursePreview preview;
        private readonly RaceKeyGuide keyGuide = new RaceKeyGuide();

        [HarmonyPostfix, HarmonyPatch(nameof(FastTravelManager.Initialization))]
        private static void PlaceEntry()
        {
            if (!MoveManager.MoveBGManager.BGInstanceList.TryGetValue("Island", out var island) ||
                (entry != null && entry.transform.parent == island.transform))
                return;

            Course.Reload();
            if (Course.Current == null)
                return;
            var point = new GameObject("FieldJump.RaceEntry");
            point.transform.SetParent(island.transform, false);
            entry = point.AddComponent<RaceEntry>();
        }

        [HarmonyPostfix, HarmonyPatch(nameof(FastTravelManager.GetVisibleFastTravelDataList), MethodType.Getter)]
        private static void AddDestination(List<FastTravelData> __result)
        {
            if (entry != null && entry.isActiveAndEnabled && __result.Count > 0)
                __result.Add(entry.destination);
        }

        private void Awake()
        {
            marker = GameResource.Instantiate<GameObject>("EventAreaObj", transform);
            ShowCourse();
            marker.GetComponent<EventAreaCircle>().ChangeEventAreaCircle(
                CRC.Database.Field.FieldEvent.EventCircleIcontType.General, false);

            destination = new FastTravelData { Visible = true };
            var data = Traverse.Create(destination);
            data.Field("uniqueName").SetValue("FieldJump." + StreetRace.RaceId);
            data.Field("name").SetValue(Title);
            data.Field("transform").SetValue(transform);
            data.Field("magnification").SetValue(.75f);
            data.Field("mapIcon").SetValue(CreateMapIcon());
        }

        private void ShowCourse()
        {
            shown = Course.Current;
            transform.position = shown.StartPoint - Vector3.forward * 1.8f;
            marker.transform.position = shown.StartPoint;
            if (preview != null)
                Destroy(preview.Map);
            preview = null;
        }

        internal static bool InRange(PlayerMoveController player) =>
            entry != null && entry.isActiveAndEnabled &&
            (player.transform.position - Course.Current.StartPoint).sqrMagnitude <= 3f * 3f;

        private void LateUpdate()
        {
            var player = PlayerMoveController.Instance;
            Jump jump = null;
            bool visible = player != null && player.isActiveAndEnabled && player.TryGetComponent(out jump) &&
                jump.Race == null && player.IsFieldCameraMode && GameMain.GameManager.CanStartFieldInteraction;
            if (marker.activeSelf != visible)
                marker.SetActive(visible);

            bool ready = visible && InRange(player) && jump.CanStartRace && Plugin.CanUseField(player, player) &&
                Plugin.CanControl(player) && !player.IsSetMovePoint && !player.AnimationManager.IsPlayingClip &&
                (jump.Ride == null || Mathf.Abs(jump.Ride.SignedSpeed) < PromptSpeed);
            bool start = ready && player.IsStartEvent;
            SetPrompt(ready && !start);
            if (shown != Course.Current)
                ShowCourse();
            if (promptVisible)
            {
                Plugin.SelectDifficulty();
                keyGuide.Show();
            }
            if (start)
            {
                marker.SetActive(false);
                jump.StartRace(player);
            }
        }

        private void SetPrompt(bool show)
        {
            if (show == promptVisible)
                return;
            promptVisible = show;
            if (show)
            {
                Course.Reload();
                EventStartImage.AddCanStartEvent(marker.transform, Vector3.up * 2f, Title);
            }
            else
            {
                EventStartImage.RemoveCanStartEvent(marker.transform);
                keyGuide.Hide();
            }
        }

        private void OnDisable() => SetPrompt(false);

        internal static void DrawPreview()
        {
            if (entry == null || !entry.promptVisible)
                return;
            entry.preview ??= new StreetRace.CoursePreview(entry.shown);
            entry.preview.Draw();
        }

        private void OnDestroy()
        {
            keyGuide.Destroy();
            if (preview != null)
                Destroy(preview.Map);
            if (destination?.MapIcon != null)
            {
                Destroy(destination.MapIcon.texture);
                Destroy(destination.MapIcon);
            }
        }

        private static Sprite CreateMapIcon()
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color32[size * size];
            var navy = new Color32(12, 29, 51, 255);
            var cyan = new Color32(0, 207, 255, 255);
            Color32 white = Color.white;
            for (int i = 0; i < pixels.Length; i++)
            {
                int x = i % size, y = i / size;
                float r = new Vector2(x - 47.5f, y - 47.5f).magnitude;
                if (r <= 47f)
                    pixels[i] = r > 44f ? navy : r > 41f ? white : r > 35f ? cyan :
                        (x / 16 + y / 16) % 2 == 0 ? navy : white;
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f);
        }
    }
}
