using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Konstruksi dan pembaruan antarmuka Chapter 3: penghitung waktu mundur samar 2 menit,
    /// integrasi UI grapple QTE bersama, dan prompt pendekatan tenang (Calm Approach).
    /// </summary>
    public sealed partial class ChapterThreeFlow
    {
        // =========================================================================
        // Pembangunan Kanvas Timer, Grapple QTE, & Calm Approach Prompt
        // =========================================================================

        private void BuildTimerUi()
        {
            if (timerCanvas != null)
            {
                timerCanvas.enabled = true;
                return;
            }

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var go = new GameObject("ChapterThreeTimerUI", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            timerCanvas = go.GetComponent<Canvas>();
            timerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            timerCanvas.sortingOrder = 14;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var labelGo = new GameObject("FaintCountdown", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)labelGo.transform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -26f);
            rect.sizeDelta = new Vector2(220f, 44f);

            faintTimerLabel = labelGo.GetComponent<Text>();
            faintTimerLabel.font = font;
            faintTimerLabel.fontSize = 24;
            faintTimerLabel.alignment = TextAnchor.MiddleCenter;
            // Teks countdown sengaja dibuat samar dan pucat sesuai desain horor Chapter 3.
            faintTimerLabel.color = new Color(0.68f, 0.76f, 0.76f, 0.36f);
            faintTimerLabel.raycastTarget = false;

            grappleController.BuildUi(go.transform, font);
            BuildCalmPromptUi(go.transform, font);
        }

        private void BuildCalmPromptUi(Transform parent, Font font)
        {
            calmPromptRoot = new GameObject("CalmAcceptancePromptUI", typeof(RectTransform), typeof(Image));
            calmPromptRoot.transform.SetParent(parent, false);
            var rect = (RectTransform)calmPromptRoot.transform;
            rect.anchorMin = new Vector2(0.5f, 0.44f);
            rect.anchorMax = new Vector2(0.5f, 0.44f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(360f, 48f);
            calmPromptRoot.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.08f, 0.78f);

            var textGo = new GameObject("CalmPromptText", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(calmPromptRoot.transform, false);
            var textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            calmPromptLabel = textGo.GetComponent<Text>();
            calmPromptLabel.font = font;
            calmPromptLabel.fontSize = 21;
            calmPromptLabel.fontStyle = FontStyle.Bold;
            calmPromptLabel.alignment = TextAnchor.MiddleCenter;
            calmPromptLabel.color = new Color(0.96f, 0.95f, 0.92f, 0.98f);
            calmPromptLabel.text = "[E] Aku mengerti...";

            calmPromptRoot.SetActive(false);
        }

        private void RefreshTimerUi()
        {
            if (faintTimerLabel == null)
            {
                return;
            }
            int total = Mathf.CeilToInt(Mathf.Max(0f, RemainingSeconds));
            int mins = total / 60;
            int secs = total % 60;
            faintTimerLabel.text = $"{mins:00}:{secs:00}";
        }
    }
}
