using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CRC3D3.FieldJump
{
    internal sealed class RaceKeyGuide
    {
        private const float KeyStep = 33f, Gap = 10f;
        private static readonly AccessTools.FieldRef<ShowRomancePoints, GameObject> FollowGuide =
            AccessTools.FieldRefAccess<ShowRomancePoints, GameObject>("m_rIcon");
        private RectTransform guide;
        private TMP_Text[] keys;

        private static string Label(KeyCode key) =>
            key == KeyCode.LeftArrow ? "←" : key == KeyCode.RightArrow ? "→" : key.ToString();

        internal void Show()
        {
            var follow = (RectTransform)FollowGuide(GameMain.GameManager.gameUI.showRomancePoints).transform;
            if (guide == null)
                Create(follow);
            keys[0].text = Label(Plugin.PreviousDifficultyKey);
            keys[1].text = Label(Plugin.NextDifficultyKey);
            float right = follow.anchoredPosition.x + follow.rect.width / 2f -
                (follow.gameObject.activeSelf ? follow.rect.width + Gap : 0f);
            guide.anchoredPosition = new Vector2(right - guide.rect.width / 2f, follow.anchoredPosition.y);
            guide.gameObject.SetActive(true);
        }

        internal void Hide()
        {
            if (guide != null)
                guide.gameObject.SetActive(false);
        }

        internal void Destroy()
        {
            if (guide != null)
                Object.Destroy(guide.gameObject);
        }

        private void Create(RectTransform follow)
        {
            guide = (RectTransform)Object.Instantiate(follow.gameObject, follow.parent, false).transform;
            guide.name = "FieldJump.RaceKeyGuide";
            var caption = guide.GetComponentInChildren<TextMeshProUGUI>(true);
            Object.DestroyImmediate(caption.GetComponent<I2.Loc.Localize>());
            var key = (RectTransform)caption.transform.parent;
            caption.transform.SetParent(guide, true);

            var face = new GameObject("Face", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            face.rectTransform.SetParent(key, false);
            face.rectTransform.anchorMin = Vector2.zero;
            face.rectTransform.anchorMax = Vector2.one;
            face.rectTransform.sizeDelta = new Vector2(-6f, -6f);
            face.color = new Color32(18, 117, 163, 255);
            var label = Object.Instantiate(caption, face.rectTransform, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = Vector2.zero;
            label.rectTransform.anchoredPosition = Vector2.zero;
            label.margin = Vector4.zero;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 8f;
            label.fontSizeMax = 20f;
            var next = Object.Instantiate(key, guide, false);
            next.anchoredPosition += Vector2.right * KeyStep;
            keys = new TMP_Text[] { label, next.GetComponentInChildren<TMP_Text>(true) };

            caption.text = "難易度変更";
            caption.rectTransform.anchoredPosition += Vector2.right * KeyStep;
            float extraKeyAndCharWidth = KeyStep + caption.fontSize;
            guide.sizeDelta += Vector2.right * extraKeyAndCharWidth;
            foreach (RectTransform child in guide)
                child.anchoredPosition -= Vector2.right * extraKeyAndCharWidth / 2f;
        }
    }
}
