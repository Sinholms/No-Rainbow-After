using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// UI minimalis grapple A–D di area mid-lower layar (dekat titik fokus tengah):
    /// indikator tombol [A] &amp; [D] berdampingan dengan sorotan dinamis tombol berikutnya,
    /// pulse terarah ke tombol lawan saat same-key panic, bar progres menyatu,
    /// serta efek vignette tepi layar yang perlahan menipis mendekati 100%.
    ///
    /// [GRAFIKA KOMPUTER]
    /// - Membangun Texture2D vignet radial 128x128 secara prosedural menggunakan jarak Euklidean
    ///   dan kurva Mathf.SmoothStep agar pinggiran layar tergelapkan tanpa aset tekstur tambahan.
    /// - Interpolasi warna Color.Lerp (merah marun -&gt; amber -&gt; ivory) mengikuti progres lepas.
    /// </summary>
    public sealed partial class GrappleStruggleController
    {
        // =========================================================================
        // Konstanta Layout, Palet Keycap, & State Animasi UI
        // =========================================================================

        private const float KeycapSize = 64f;
        private const float KeycapSpacing = 54f;
        private const float ProgressBarWidth = 228f;

        private static readonly Color KeyBgIdle = new Color(0.055f, 0.075f, 0.095f, 0.86f);
        private static readonly Color KeyBgActive = new Color(0.16f, 0.14f, 0.11f, 0.94f);
        private static readonly Color KeyBgPunch = new Color(0.88f, 0.75f, 0.50f, 0.96f);
        private static readonly Color KeyBgSameKey = new Color(0.32f, 0.12f, 0.12f, 0.92f);

        private static readonly Color BorderIdle = new Color(0.42f, 0.52f, 0.58f, 0.45f);
        private static readonly Color BorderActive = new Color(0.92f, 0.78f, 0.52f, 0.96f);
        private static readonly Color BorderNudge = new Color(1.0f, 0.88f, 0.56f, 1.0f);

        private static readonly Color TextIdle = new Color(0.62f, 0.70f, 0.74f, 0.76f);
        private static readonly Color TextActive = new Color(0.97f, 0.95f, 0.89f, 1.0f);

        private static readonly Color BarLowColor = new Color(0.84f, 0.22f, 0.20f, 0.96f);
        private static readonly Color BarMidColor = new Color(0.92f, 0.68f, 0.34f, 0.98f);
        private static readonly Color BarHighColor = new Color(0.94f, 0.96f, 0.90f, 1.0f);

        private sealed class KeycapView
        {
            public RectTransform Rect;
            public Image Bg;
            public Image Border;
            public Image PulseRing;
            public Text Label;
            public Vector2 BasePos;
            public float PunchTimer;
            public float JitterTimer;
        }

        private readonly KeycapView keyA = new KeycapView { BasePos = new Vector2(-KeycapSpacing, 4f) };
        private readonly KeycapView keyD = new KeycapView { BasePos = new Vector2(KeycapSpacing, 4f) };

        private GameObject grappleUiRoot;
        private Image edgeVignetteImage;
        private Texture2D edgeVignetteTex;
        private Sprite edgeVignetteSprite;

        private RectTransform struggleFillRect;
        private Image struggleFillBar;
        private Text grappleTimerLabel;

        private float oppositePulseTimer;
        private GrappleKey oppositePulseTarget = GrappleKey.None;

        private KeycapView KeycapFor(GrappleKey key) =>
            key == GrappleKey.LeftA ? keyA : (key == GrappleKey.RightD ? keyD : null);

        // =========================================================================
        // Konstruksi UI Mid-Lower & Vignet Radial Prosedural
        // =========================================================================

        public void BuildUi(Transform parentCanvas, Font font)
        {
            if (grappleUiRoot != null || parentCanvas == null)
            {
                return;
            }
            font ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            grappleUiRoot = new GameObject("GrappleStruggleUI", typeof(RectTransform));
            grappleUiRoot.transform.SetParent(parentCanvas, false);
            Stretch((RectTransform)grappleUiRoot.transform);

            BuildEdgeVignette(grappleUiRoot.transform);

            var cluster = CreateRect(grappleUiRoot.transform, "StrugglePromptCluster",
                new Vector2(0.5f, 0.31f), new Vector2(0.5f, 0.31f), Vector2.zero, new Vector2(320f, 150f));

            CreateLabel(cluster, "StruggleTitle", "LEPASKAN  ·  BERGANTIAN", font, 15, FontStyle.Bold,
                new Color(0.92f, 0.90f, 0.85f, 0.88f), new Vector2(0f, 56f), new Vector2(280f, 26f),
                new Vector2(1.2f, -1.2f), 0.90f);

            BuildKeycap(cluster, "KeyA", "A", keyA, font);
            BuildKeycap(cluster, "KeyD", "D", keyD, font);

            CreateLabel(cluster, "SwapGlyph", "⇄", font, 20, FontStyle.Normal,
                new Color(0.75f, 0.80f, 0.82f, 0.65f), new Vector2(0f, 4f), new Vector2(36f, 36f));

            // Bar progres menggunakan anchorMax X pada child agar akurat tanpa sprite khusus Image.Type.Filled.
            var barBg = CreateImage(cluster, "StruggleBarBG", new Color(0.04f, 0.055f, 0.07f, 0.88f),
                new Vector2(0f, -44f), new Vector2(ProgressBarWidth, 10f));
            var barTrack = new GameObject("StruggleBarTrack", typeof(RectTransform)).GetComponent<RectTransform>();
            barTrack.SetParent(barBg.transform, false);
            Stretch(barTrack, 1.5f);

            var barFillImg = CreateImage(barTrack, "StruggleBarFill", BarLowColor, Vector2.zero, Vector2.zero);
            struggleFillBar = barFillImg;
            struggleFillRect = barFillImg.rectTransform;
            struggleFillRect.anchorMin = Vector2.zero;
            struggleFillRect.anchorMax = new Vector2(settings.initialProgress, 1f);
            struggleFillRect.offsetMin = Vector2.zero;
            struggleFillRect.offsetMax = Vector2.zero;

            grappleTimerLabel = CreateLabel(cluster, "GrappleCountdown", string.Empty, font, 15, FontStyle.Normal,
                new Color(0.90f, 0.62f, 0.54f, 0.82f), new Vector2(0f, -64f), new Vector2(140f, 22f),
                new Vector2(1f, -1f), 0.85f);

            grappleUiRoot.SetActive(false);
        }

        private static void BuildKeycap(Transform parent, string name, string letter, KeycapView view, Font font)
        {
            view.Rect = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                view.BasePos, new Vector2(KeycapSize, KeycapSize));

            view.PulseRing = CreateImage(view.Rect, "OppositePulseRing",
                new Color(BorderNudge.r, BorderNudge.g, BorderNudge.b, 0f), Vector2.zero, Vector2.zero);
            Stretch(view.PulseRing.rectTransform, -4f);
            view.PulseRing.enabled = false;

            view.Border = CreateImage(view.Rect, "Border", BorderIdle, Vector2.zero, Vector2.zero);
            Stretch(view.Border.rectTransform);

            view.Bg = CreateImage(view.Rect, "Fill", KeyBgIdle, Vector2.zero, Vector2.zero);
            Stretch(view.Bg.rectTransform, 2.5f);

            view.Label = CreateLabel(view.Rect, "Letter", letter, font, 30, FontStyle.Bold,
                TextActive, Vector2.zero, Vector2.zero, new Vector2(1.2f, -1.4f), 0.90f);
            Stretch(view.Label.rectTransform);
        }

        private void BuildEdgeVignette(Transform parent)
        {
            var vigImg = CreateImage(parent, "GrappleEdgeVignette", new Color(0.18f, 0.015f, 0.018f, 0f), Vector2.zero, Vector2.zero);
            vigImg.transform.SetAsFirstSibling();
            Stretch(vigImg.rectTransform);

            const int size = 128;
            edgeVignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.32f, dist));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            edgeVignetteTex.SetPixels(pixels);
            edgeVignetteTex.Apply();

            edgeVignetteSprite = Sprite.Create(edgeVignetteTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            edgeVignetteImage = vigImg;
            edgeVignetteImage.sprite = edgeVignetteSprite;
        }

        // =========================================================================
        // Siklus Tampil, Umpan Balik Input, & Pembaruan Animasi Per Frame
        // =========================================================================

        public void SetUiVisible(bool visible)
        {
            if (grappleUiRoot != null)
            {
                grappleUiRoot.SetActive(IsActive && visible);
            }
        }

        private void ShowUiOnBegin()
        {
            keyA.PunchTimer = 0f;
            keyA.JitterTimer = 0f;
            keyD.PunchTimer = 0f;
            keyD.JitterTimer = 0f;
            oppositePulseTimer = 0f;
            oppositePulseTarget = GrappleKey.None;

            if (grappleUiRoot != null)
            {
                grappleUiRoot.SetActive(true);
            }
        }

        private void HideUiOnEnd()
        {
            if (grappleUiRoot != null)
            {
                grappleUiRoot.SetActive(false);
            }
            if (edgeVignetteImage != null)
            {
                Color c = edgeVignetteImage.color;
                c.a = 0f;
                edgeVignetteImage.color = c;
            }
        }

        private void TriggerAlternatingUiFeedback(GrappleKey pressed)
        {
            var view = KeycapFor(pressed);
            if (view != null)
            {
                view.PunchTimer = 0.14f;
                view.JitterTimer = 0f;
            }
            oppositePulseTimer = 0f;
            oppositePulseTarget = GrappleKey.None;
        }

        private void TriggerSameKeyUiFeedback(GrappleKey repeated, GrappleKey opposite)
        {
            var view = KeycapFor(repeated);
            if (view != null)
            {
                view.JitterTimer = 0.16f;
            }
            oppositePulseTarget = opposite;
            oppositePulseTimer = 0.42f;
        }

        private void UpdateUi(float dt)
        {
            if (grappleUiRoot == null)
            {
                return;
            }

            oppositePulseTimer = Mathf.Max(0f, oppositePulseTimer - dt);
            UpdateKeycapVisual(keyA, dt, recommendedKey == GrappleKey.LeftA,
                oppositePulseTarget == GrappleKey.LeftA ? oppositePulseTimer : 0f);
            UpdateKeycapVisual(keyD, dt, recommendedKey == GrappleKey.RightD,
                oppositePulseTarget == GrappleKey.RightD ? oppositePulseTimer : 0f);

            float p = Mathf.Clamp01(struggleProgress);
            if (struggleFillRect != null)
            {
                struggleFillRect.anchorMax = new Vector2(p, 1f);
            }
            if (struggleFillBar != null)
            {
                struggleFillBar.color = p < 0.55f
                    ? Color.Lerp(BarLowColor, BarMidColor, p / 0.55f)
                    : Color.Lerp(BarMidColor, BarHighColor, (p - 0.55f) / 0.45f);
            }

            if (grappleTimerLabel != null)
            {
                grappleTimerLabel.text = $"{struggleTimeRemaining:0.0}s";
            }

            if (edgeVignetteImage != null)
            {
                float remainingGrip = 1f - Mathf.SmoothStep(0f, 1f, p);
                float pulse = 1f + Mathf.Sin(grappleElapsed * 7.5f) * 0.08f * remainingGrip;
                float alpha = Mathf.Clamp01(settings.vignetteMaxAlpha * remainingGrip * pulse);
                edgeVignetteImage.color = new Color(0.18f, 0.015f, 0.018f, alpha);
            }
        }

        private void UpdateKeycapVisual(KeycapView view, float dt, bool isRecommended, float nudgeTimer)
        {
            view.PunchTimer = Mathf.Max(0f, view.PunchTimer - dt);
            view.JitterTimer = Mathf.Max(0f, view.JitterTimer - dt);
            if (view.Rect == null)
            {
                return;
            }

            float scale = isRecommended ? 1.04f + Mathf.Sin(grappleElapsed * 9.5f) * 0.035f : 0.93f;
            if (view.PunchTimer > 0f) scale += (view.PunchTimer / 0.14f) * 0.14f;
            if (nudgeTimer > 0f) scale += Mathf.Sin((nudgeTimer / 0.42f) * Mathf.PI) * 0.12f;

            Vector2 offset = Vector2.zero;
            if (view.JitterTimer > 0f)
            {
                offset.x = Mathf.Sin(grappleElapsed * 78f) * ((view.JitterTimer / 0.16f) * 5.5f);
            }

            view.Rect.localScale = Vector3.one * scale;
            view.Rect.anchoredPosition = view.BasePos + offset;

            if (view.Bg != null)
            {
                view.Bg.color = view.PunchTimer > 0f ? Color.Lerp(KeyBgActive, KeyBgPunch, view.PunchTimer / 0.14f)
                    : view.JitterTimer > 0f ? Color.Lerp(KeyBgIdle, KeyBgSameKey, view.JitterTimer / 0.16f)
                    : (isRecommended ? KeyBgActive : KeyBgIdle);
            }
            if (view.Border != null)
            {
                view.Border.color = nudgeTimer > 0f
                    ? Color.Lerp(BorderActive, BorderNudge, nudgeTimer / 0.42f)
                    : (isRecommended ? BorderActive : BorderIdle);
            }
            if (view.Label != null)
            {
                view.Label.color = (isRecommended || view.PunchTimer > 0f) ? TextActive : TextIdle;
            }
            if (view.PulseRing != null)
            {
                view.PulseRing.enabled = nudgeTimer > 0f;
                if (nudgeTimer > 0f)
                {
                    float progress = 1f - (nudgeTimer / 0.42f);
                    view.PulseRing.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.02f, 1.38f, progress);
                    view.PulseRing.color = new Color(BorderNudge.r, BorderNudge.g, BorderNudge.b, (1f - progress) * 0.78f);
                }
            }
        }

        private void DisposeUiResources()
        {
            if (edgeVignetteSprite != null)
            {
                Object.Destroy(edgeVignetteSprite);
                edgeVignetteSprite = null;
            }
            if (edgeVignetteTex != null)
            {
                Object.Destroy(edgeVignetteTex);
                edgeVignetteTex = null;
            }
        }

        // =========================================================================
        // Helper Pembentuk Elemen RectTransform, Image, & Text uGUI
        // =========================================================================

        private static RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect, float padding = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        private static Image CreateImage(Transform parent, string name, Color color, Vector2 pos, Vector2 size)
        {
            var rect = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var img = rect.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Text CreateLabel(Transform parent, string name, string value, Font font, int size, FontStyle style,
            Color color, Vector2 pos, Vector2 boxSize, Vector2? shadowDist = null, float shadowAlpha = 0f)
        {
            var rect = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, boxSize);
            var txt = rect.gameObject.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.text = value;
            txt.raycastTarget = false;
            if (shadowDist.HasValue)
            {
                var shadow = rect.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, shadowAlpha);
                shadow.effectDistance = shadowDist.Value;
            }
            return txt;
        }
    }
}
