using System;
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
        private const float PromptSpeed = 5f;
        private static readonly List<RaceEntry> entries = new List<RaceEntry>();
        private string path;
        private Course course;
        private GameObject marker;
        private FastTravelData destination;
        private bool promptVisible;
        private StreetRace.CoursePreview preview;
        private readonly RaceKeyGuide keyGuide = new RaceKeyGuide();

        [HarmonyPostfix, HarmonyPatch(nameof(FastTravelManager.Initialization))]
        private static void PlaceEntry()
        {
            if (!MoveManager.MoveBGManager.BGInstanceList.TryGetValue("Island", out var island))
                return;

            entries.RemoveAll(e => e == null || e.transform.parent != island.transform);
            foreach (string path in Course.Files())
            {
                if (entries.Exists(e => e.path == path))
                    continue;
                var course = Load(path);
                if (course == null)
                    continue;
                var point = new GameObject("FieldJump.RaceEntry");
                point.transform.SetParent(island.transform, false);
                var entry = point.AddComponent<RaceEntry>();
                entry.Place(path, course);
                entries.Add(entry);
            }
        }

        private static Course Load(string path)
        {
            var course = Course.Load(path);
            if (course == null || !entries.Exists(e =>
                e.path != path && string.Equals(e.course.Id, course.Id, StringComparison.OrdinalIgnoreCase)))
                return course;
            Plugin.Log.LogError($"id: {course.Id} は別のコースで使われているため、コースを読み込めませんでした。{path}");
            return null;
        }

        [HarmonyPostfix, HarmonyPatch(nameof(FastTravelManager.GetVisibleFastTravelDataList), MethodType.Getter)]
        private static void AddDestination(List<FastTravelData> __result)
        {
            if (__result.Count == 0)
                return;
            foreach (var entry in entries)
                if (entry.isActiveAndEnabled)
                    __result.Add(entry.destination);
        }

        private void Place(string path, Course course)
        {
            this.path = path;
            marker = GameResource.Instantiate<GameObject>("EventAreaObj", transform);
            marker.GetComponent<EventAreaCircle>().ChangeEventAreaCircle(
                CRC.Database.Field.FieldEvent.EventCircleIcontType.General, false);

            destination = new FastTravelData { Visible = true };
            var data = Traverse.Create(destination);
            data.Field("transform").SetValue(transform);
            data.Field("magnification").SetValue(.75f);
            data.Field("mapIcon").SetValue(CreateMapIcon());
            ShowCourse(course);
        }

        private Course Reload()
        {
            var loaded = Load(path);
            if (loaded != null)
                ShowCourse(loaded);
            return loaded;
        }

        private void ShowCourse(Course course)
        {
            this.course = course;
            transform.SetPositionAndRotation(course.StartPoint - course.StartDirection * 1.8f,
                Quaternion.LookRotation(course.StartDirection));
            marker.transform.position = course.StartPoint;
            var data = Traverse.Create(destination);
            data.Field("uniqueName").SetValue("FieldJump." + course.Id);
            data.Field("name").SetValue(course.Name);
            if (preview != null)
                Destroy(preview.Map);
            preview = null;
        }

        internal static bool InRange(PlayerMoveController player) =>
            entries.Exists(e => e.isActiveAndEnabled && e.IsNear(player));

        private bool IsNear(PlayerMoveController player) =>
            (player.transform.position - course.StartPoint).sqrMagnitude <= 3f * 3f;

        private void LateUpdate()
        {
            var player = PlayerMoveController.Instance;
            Jump jump = null;
            bool visible = player != null && player.isActiveAndEnabled && player.TryGetComponent(out jump) &&
                jump.Race == null && player.IsFieldCameraMode && GameMain.GameManager.CanStartFieldInteraction;
            if (marker.activeSelf != visible)
                marker.SetActive(visible);

            bool ready = visible && IsNear(player) && jump.CanStartRace && Plugin.CanUseField(player, player) &&
                Plugin.CanControl(player) && !player.IsSetMovePoint && !player.AnimationManager.IsPlayingClip &&
                (jump.Ride == null || Mathf.Abs(jump.Ride.SignedSpeed) < PromptSpeed);
            bool start = ready && player.IsStartEvent;
            SetPrompt(ready && !start);
            if (promptVisible)
            {
                Plugin.SelectDifficulty();
                keyGuide.Show();
            }
            if (start)
            {
                marker.SetActive(false);
                jump.StartRace(player, Reload());
            }
        }

        private void SetPrompt(bool show)
        {
            if (show == promptVisible)
                return;
            promptVisible = show;
            if (show)
            {
                Reload();
                EventStartImage.AddCanStartEvent(marker.transform, Vector3.up * 2f, destination.Name);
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
            var entry = entries.Find(e => e.promptVisible);
            if (entry == null)
                return;
            entry.preview ??= new StreetRace.CoursePreview(entry.course);
            entry.preview.Draw();
        }

        private void OnDestroy()
        {
            entries.Remove(this);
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
