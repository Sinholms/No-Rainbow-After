using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Konstruksi kanvas ScreenSpaceOverlay, latar belakang epilog, teks judul/isi,
    /// serta tombol navigasi Credits &amp; Main Menu pada EndingPresentationController.
    /// </summary>
    public sealed partial class EndingPresentationController
    {
        // =========================================================================
        // Pembangunan Kanvas & Elemen UI Epilog
        // =========================================================================

        private void BuildUi()
        {
            if (canvas != null)
            {
                return;
            }

            var root = new GameObject("EndingPresentationUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Layer 1: Gambar Background Ending
            var imgGo = new GameObject("BackgroundImage", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(root.transform, false);
            var imgRect = (RectTransform)imgGo.transform;
            imgRect.anchorMin = Vector2.zero;
            imgRect.anchorMax = Vector2.one;
            imgRect.offsetMin = imgRect.offsetMax = Vector2.zero;
            backgroundImage = imgGo.GetComponent<Image>();
            backgroundImage.preserveAspect = false;
            backgroundImage.color = Color.clear;

            // Layer 2: Lapisan Gelap Tipis agar Teks Tetap Terbaca
            var bgGo = new GameObject("BackdropOverlay", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(root.transform, false);
            var bgRect = (RectTransform)bgGo.transform;
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;
            backdropOverlay = bgGo.GetComponent<Image>();
            backdropOverlay.color = Color.clear;

            headerText = CreateText("EndingTitle", root.transform, "", 42, FontStyle.Bold,
                new Vector2(0f, 190f), new Vector2(1200f, 70f));
            bodyText = CreateText("EndingBody", root.transform, "", 26, FontStyle.Normal,
                new Vector2(0f, 10f), new Vector2(1060f, 280f));
            bodyText.lineSpacing = 1.35f;

            var btnRow = new GameObject("EndingActions", typeof(RectTransform), typeof(CanvasGroup));
            btnRow.transform.SetParent(root.transform, false);
            var rowRect = (RectTransform)btnRow.transform;
            rowRect.anchoredPosition = new Vector2(0f, -240f);
            rowRect.sizeDelta = new Vector2(680f, 64f);
            buttonGroup = btnRow.GetComponent<CanvasGroup>();

            creditsButton = CreateButton(btnRow.transform, "CreditsButton", "Lanjut ke Credits", new Vector2(-165f, 0f),
                () => LoadScene("Assets/_NoRainbowAfter/Scenes/Credits.unity"));
            menuButton = CreateButton(btnRow.transform, "MainMenuButton", "Kembali ke Menu", new Vector2(165f, 0f),
                () => LoadScene("Assets/_NoRainbowAfter/Scenes/MainMenu.unity"));

            canvas.enabled = false;
        }

        private static Text CreateText(string name, Transform parent, string text, int size, FontStyle style, Vector2 pos, Vector2 bounds)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = bounds;
            var label = go.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.fontStyle = style;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private static Button CreateButton(Transform parent, string name, string caption, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(280f, 54f);
            var img = go.GetComponent<Image>();
            img.color = new Color(0.16f, 0.25f, 0.27f, 0.94f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var txt = CreateText("Label", go.transform, caption, 22, FontStyle.Normal, Vector2.zero, new Vector2(260f, 44f));
            txt.color = new Color(0.90f, 0.94f, 0.93f, 1f);
            return btn;
        }
    }
}
