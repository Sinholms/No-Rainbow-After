using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace NoRainbowAfter.Narrative
{
    /// <summary>
    /// Konstruksi antarmuka kanvas prolog: layar video RenderTexture, panel kotak dialog
    /// (pembicara, isi teks, indikator lanjut), serta lapisan fade-to-black penutup.
    /// </summary>
    public sealed partial class PrologueDirector
    {
        // =========================================================================
        // Pembangunan Kanvas, Video Display, Kotak Dialog, & Overlay Fade
        // =========================================================================

        private void SetupVideoAndUi()
        {
            Canvas canvas = EnsureCanvas();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            BuildVideoScreen(canvas.transform);
            BuildDialogueBox(canvas.transform, font);
            BuildFadeOverlay(canvas.transform);
        }

        private static Canvas EnsureCanvas()
        {
            Canvas canvas = FindFirstObjectByType<Canvas>();
            if (canvas != null)
            {
                return canvas;
            }

            var canvasGo = new GameObject("PrologueCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return canvas;
        }

        private void BuildVideoScreen(Transform canvasTransform)
        {
            var videoGo = new GameObject("VideoScreen", typeof(RectTransform), typeof(RawImage));
            videoGo.transform.SetParent(canvasTransform, false);
            var videoRect = (RectTransform)videoGo.transform;
            videoRect.anchorMin = Vector2.zero;
            videoRect.anchorMax = Vector2.one;
            videoRect.offsetMin = videoRect.offsetMax = Vector2.zero;

            videoDisplay = videoGo.GetComponent<RawImage>();
            videoDisplay.color = Color.black;

            videoRenderTexture = new RenderTexture(1920, 1080, 0);
            videoDisplay.texture = videoRenderTexture;

            videoPlayer = gameObject.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = videoRenderTexture;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
        }

        private void BuildDialogueBox(Transform canvasTransform, Font font)
        {
            var boxGo = new GameObject("DialogueBox", typeof(RectTransform), typeof(Image));
            dialogueBox = boxGo;
            boxGo.transform.SetParent(canvasTransform, false);
            var boxRect = (RectTransform)boxGo.transform;
            boxRect.anchorMin = new Vector2(0.08f, 0.05f);
            boxRect.anchorMax = new Vector2(0.92f, 0.25f);
            boxRect.offsetMin = boxRect.offsetMax = Vector2.zero;
            boxGo.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.07f, 0.84f);

            speakerText = CreateUiText(
                "SpeakerText",
                boxGo.transform,
                font,
                26,
                FontStyle.Bold,
                new Color32(226, 188, 128, 255),
                TextAnchor.MiddleLeft,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -16f),
                new Vector2(-64f, 36f));

            bodyText = CreateUiText(
                "BodyText",
                boxGo.transform,
                font,
                24,
                FontStyle.Normal,
                new Color32(238, 240, 232, 255),
                TextAnchor.UpperLeft,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            bodyText.rectTransform.offsetMin = new Vector2(32f, 24f);
            bodyText.rectTransform.offsetMax = new Vector2(-32f, -56f);

            var indText = CreateUiText(
                "ContinueIndicator",
                boxGo.transform,
                font,
                18,
                FontStyle.Normal,
                new Color32(152, 180, 190, 255),
                TextAnchor.MiddleRight,
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-28f, 14f),
                new Vector2(180f, 28f));
            indText.text = "Klik untuk lanjut ›";
            continueIndicator = indText.gameObject;
        }

        private void BuildFadeOverlay(Transform canvasTransform)
        {
            var fadeGo = new GameObject("FadeOverlay", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(canvasTransform, false);
            var fadeRect = (RectTransform)fadeGo.transform;
            fadeRect.anchorMin = Vector2.zero;
            fadeRect.anchorMax = Vector2.one;
            fadeRect.offsetMin = fadeRect.offsetMax = Vector2.zero;
            fadeOverlay = fadeGo.GetComponent<Image>();
            fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            fadeOverlay.raycastTarget = false;
        }

        private static Text CreateUiText(
            string name,
            Transform parent,
            Font font,
            int fontSize,
            FontStyle fontStyle,
            Color32 color,
            TextAnchor alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;

            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.color = color;
            text.alignment = alignment;
            return text;
        }
    }
}
