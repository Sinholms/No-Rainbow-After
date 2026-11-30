using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// UI minimalis grapple A–D di area mid-lower layar (dekat titik fokus tengah):
    /// indikator tombol [A] & [D] berdampingan dengan sorotan dinamis tombol berikutnya,
    /// pulse terarah ke tombol lawan saat same-key panic, bar progres menyatu,
    /// serta efek vignette tepi layar yang perlahan menipis mendekati 100%.
    /// </summary>
    public sealed partial class GrappleStruggleController
    {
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

        private GameObject grappleUiRoot;
        private Image edgeVignetteImage;
        private Texture2D edgeVignetteTex;
        private Sprite edgeVignetteSprite;

        private RectTransform keyARect;
        private RectTransform keyDRect;
        private Image keyABg;
        private Image keyDBg;
        private Image keyABorder;
        private Image keyDBorder;
        private Image keyAPulseRing;
        private Image keyDPulseRing;
        private Text keyALabel;
        private Text keyDLabel;

        private Image struggleFillBar;
        private Text grappleTimerLabel;

        private float keyAPunchTimer;
        private float keyDPunchTimer;
        private float keyAJitterTimer;
        private float keyDJitterTimer;
        private float oppositePulseTimer;
        private GrappleKey oppositePulseTarget = GrappleKey.None;

        public void BuildUi(Transform parentCanvas, Font font)
        {
            if (grappleUiRoot != null || parentCanvas == null)
            {
                return;
            }

            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            grappleUiRoot = new GameObject("GrappleStruggleUI", typeof(RectTransform));
            grappleUiRoot.transform.SetParent(parentCanvas, false);
            var rootRect = (RectTransform)grappleUiRoot.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            // 1. Edge vignette prosedural: pekat di awal grapple, perlahan menipis saat progres mendekati 100%.
            BuildEdgeVignette(grappleUiRoot.transform);

            // 2. Kontainer fokus mid-lower (dekat tengah layar, tidak di pojok)
            var cluster = new GameObject("StrugglePromptCluster", typeof(RectTransform));
            cluster.transform.SetParent(grappleUiRoot.transform, false);
            var clusterRect = (RectTransform)cluster.transform;
            clusterRect.anchorMin = new Vector2(0.5f, 0.31f);
            clusterRect.anchorMax = new Vector2(0.5f, 0.31f);
            clusterRect.pivot = new Vector2(0.5f, 0.5f);
            clusterRect.sizeDelta = new Vector2(320f, 150f);

            // Label minimalis di atas [A] [D]
            var headerGo = new GameObject("StruggleTitle", typeof(RectTransform), typeof(Text), typeof(Shadow));
            headerGo.transform.SetParent(cluster.transform, false);
            var headerRect = (RectTransform)headerGo.transform;
            headerRect.anchorMin = headerRect.anchorMax = new Vector2(0.5f, 0.5f);
            headerRect.anchoredPosition = new Vector2(0f, 56f);
            headerRect.sizeDelta = new Vector2(280f, 26f);
            var headerText = headerGo.GetComponent<Text>();
            headerText.font = font;
            headerText.fontSize = 15;
            headerText.fontStyle = FontStyle.Bold;
            headerText.alignment = TextAnchor.MiddleCenter;
            headerText.color = new Color(0.92f, 0.90f, 0.85f, 0.88f);
            headerText.text = "LEPASKAN  ·  BERGANTIAN";
            headerText.raycastTarget = false;
            var headerShadow = headerGo.GetComponent<Shadow>();
            headerShadow.effectColor = new Color(0f, 0f, 0f, 0.90f);
            headerShadow.effectDistance = new Vector2(1.2f, -1.2f);

            // Indikator tombol A & D berdampingan
            BuildKeycap(cluster.transform, "KeyA", "A", new Vector2(-KeycapSpacing, 4f), font,
                out keyARect, out keyABg, out keyABorder, out keyAPulseRing, out keyALabel);
            BuildKeycap(cluster.transform, "KeyD", "D", new Vector2(KeycapSpacing, 4f), font,
                out keyDRect, out keyDBg, out keyDBorder, out keyDPulseRing, out keyDLabel);

            // Panah kecil halus di tengah antara A dan D
            var sepGo = new GameObject("SwapGlyph", typeof(RectTransform), typeof(Text));
            sepGo.transform.SetParent(cluster.transform, false);
            var sepRect = (RectTransform)sepGo.transform;
            sepRect.anchorMin = sepRect.anchorMax = new Vector2(0.5f, 0.5f);
            sepRect.anchoredPosition = new Vector2(0f, 4f);
            sepRect.sizeDelta = new Vector2(36f, 36f);
            var sepText = sepGo.GetComponent<Text>();
            sepText.font = font;
            sepText.fontSize = 20;
            sepText.alignment = TextAnchor.MiddleCenter;
            sepText.color = new Color(0.75f, 0.80f, 0.82f, 0.65f);
            sepText.text = "⇄";
            sepText.raycastTarget = false;

            // 3. Progress bar menyatu tepat di bawah tombol A–D
            var barBgGo = new GameObject("StruggleBarBG", typeof(RectTransform), typeof(Image));
            barBgGo.transform.SetParent(cluster.transform, false);
            var barBgRect = (RectTransform)barBgGo.transform;
            barBgRect.anchorMin = barBgRect.anchorMax = new Vector2(0.5f, 0.5f);
            barBgRect.anchoredPosition = new Vector2(0f, -44f);
            barBgRect.sizeDelta = new Vector2(ProgressBarWidth, 10f);
            var barBgImg = barBgGo.GetComponent<Image>();
            barBgImg.color = new Color(0.04f, 0.055f, 0.07f, 0.88f);
            barBgImg.raycastTarget = false;

            var barFillGo = new GameObject("StruggleBarFill", typeof(RectTransform), typeof(Image));
            barFillGo.transform.SetParent(barBgGo.transform, false);
            var barFillRect = (RectTransform)barFillGo.transform;
            barFillRect.anchorMin = Vector2.zero;
            barFillRect.anchorMax = Vector2.one;
            barFillRect.offsetMin = new Vector2(1.5f, 1.5f);
            barFillRect.offsetMax = new Vector2(-1.5f, -1.5f);
            struggleFillBar = barFillGo.GetComponent<Image>();
            struggleFillBar.color = new Color(0.86f, 0.28f, 0.24f, 0.96f);
            struggleFillBar.type = Image.Type.Filled;
            struggleFillBar.fillMethod = Image.FillMethod.Horizontal;
            struggleFillBar.fillAmount = settings.initialProgress;
            struggleFillBar.raycastTarget = false;

            // 4. Countdown tipis di bawah bar
            var timerGo = new GameObject("GrappleCountdown", typeof(RectTransform), typeof(Text), typeof(Shadow));
            timerGo.transform.SetParent(cluster.transform, false);
            var timerRect = (RectTransform)timerGo.transform;
            timerRect.anchorMin = timerRect.anchorMax = new Vector2(0.5f, 0.5f);
            timerRect.anchoredPosition = new Vector2(0f, -64f);
            timerRect.sizeDelta = new Vector2(140f, 22f);
            grappleTimerLabel = timerGo.GetComponent<Text>();
            grappleTimerLabel.font = font;
            grappleTimerLabel.fontSize = 15;
            grappleTimerLabel.alignment = TextAnchor.MiddleCenter;
            grappleTimerLabel.color = new Color(0.90f, 0.62f, 0.54f, 0.82f);
            grappleTimerLabel.raycastTarget = false;
            var timerShadow = timerGo.GetComponent<Shadow>();
            timerShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            timerShadow.effectDistance = new Vector2(1f, -1f);

            grappleUiRoot.SetActive(false);
        }

        public void SetUiVisible(bool visible)
        {
            if (grappleUiRoot != null)
            {
                grappleUiRoot.SetActive(IsActive && visible);
            }
        }

        private void ShowUiOnBegin()
        {
            keyAPunchTimer = 0f;
            keyDPunchTimer = 0f;
            keyAJitterTimer = 0f;
            keyDJitterTimer = 0f;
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
            if (pressed == GrappleKey.LeftA)
            {
                keyAPunchTimer = 0.14f;
                keyAJitterTimer = 0f;
            }
            else if (pressed == GrappleKey.RightD)
            {
                keyDPunchTimer = 0.14f;
                keyDJitterTimer = 0f;
            }
            oppositePulseTimer = 0f;
            oppositePulseTarget = GrappleKey.None;
        }

        private void TriggerSameKeyUiFeedback(GrappleKey repeated, GrappleKey opposite)
        {
            if (repeated == GrappleKey.LeftA)
            {
                keyAJitterTimer = 0.16f;
            }
            else if (repeated == GrappleKey.RightD)
            {
                keyDJitterTimer = 0.16f;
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

            keyAPunchTimer = Mathf.Max(0f, keyAPunchTimer - dt);
            keyDPunchTimer = Mathf.Max(0f, keyDPunchTimer - dt);
            keyAJitterTimer = Mathf.Max(0f, keyAJitterTimer - dt);
            keyDJitterTimer = Mathf.Max(0f, keyDJitterTimer - dt);
            oppositePulseTimer = Mathf.Max(0f, oppositePulseTimer - dt);

            UpdateKeycapVisual(
                keyARect, keyABg, keyABorder, keyAPulseRing, keyALabel,
                basePos: new Vector2(-KeycapSpacing, 4f),
                isRecommended: recommendedKey == GrappleKey.LeftA,
                punchTimer: keyAPunchTimer,
                jitterTimer: keyAJitterTimer,
                nudgeTimer: oppositePulseTarget == GrappleKey.LeftA ? oppositePulseTimer : 0f);

            UpdateKeycapVisual(
                keyDRect, keyDBg, keyDBorder, keyDPulseRing, keyDLabel,
                basePos: new Vector2(KeycapSpacing, 4f),
                isRecommended: recommendedKey == GrappleKey.RightD,
                punchTimer: keyDPunchTimer,
                jitterTimer: keyDJitterTimer,
                nudgeTimer: oppositePulseTarget == GrappleKey.RightD ? oppositePulseTimer : 0f);

            if (struggleFillBar != null)
            {
                float p = Mathf.Clamp01(struggleProgress);
                struggleFillBar.fillAmount = p;
                // Warna bar bertransisi halus dari merah marun -> amber hangat -> ivory cerah saat hampir lepas.
                Color lowCol = new Color(0.84f, 0.22f, 0.20f, 0.96f);
                Color midCol = new Color(0.92f, 0.68f, 0.34f, 0.98f);
                Color highCol = new Color(0.94f, 0.96f, 0.90f, 1.0f);
                struggleFillBar.color = p < 0.55f
                    ? Color.Lerp(lowCol, midCol, p / 0.55f)
                    : Color.Lerp(midCol, highCol, (p - 0.55f) / 0.45f);
            }

            if (grappleTimerLabel != null)
            {
                grappleTimerLabel.text = $"{struggleTimeRemaining:0.0}s";
            }

            if (edgeVignetteImage != null)
            {
                // Vignette menipis seiring progres lepas mendekati 100%, ditambah denyut lembut.
                float remainingGrip = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(struggleProgress));
                float pulse = 1f + Mathf.Sin(grappleElapsed * 7.5f) * 0.08f * remainingGrip;
                float alpha = Mathf.Clamp01(settings.vignetteMaxAlpha * remainingGrip * pulse);
                edgeVignetteImage.color = new Color(0.18f, 0.015f, 0.018f, alpha);
            }
        }

        private void UpdateKeycapVisual(
            RectTransform rect,
            Image bg,
            Image border,
            Image pulseRing,
            Text label,
            Vector2 basePos,
            bool isRecommended,
            float punchTimer,
            float jitterTimer,
            float nudgeTimer)
        {
            if (rect == null)
            {
                return;
            }

            float scale = isRecommended
                ? 1.04f + Mathf.Sin(grappleElapsed * 9.5f) * 0.035f
                : 0.93f;

            if (punchTimer > 0f)
            {
                scale += (punchTimer / 0.14f) * 0.14f;
            }

            Vector2 offset = Vector2.zero;
            if (jitterTimer > 0f)
            {
                float amp = (jitterTimer / 0.16f) * 5.5f;
                offset.x = Mathf.Sin(grappleElapsed * 78f) * amp;
            }

            if (nudgeTimer > 0f)
            {
                float nt = nudgeTimer / 0.42f;
                scale += Mathf.Sin(nt * Mathf.PI) * 0.12f;
            }

            rect.localScale = Vector3.one * scale;
            rect.anchoredPosition = basePos + offset;

            if (bg != null)
            {
                if (punchTimer > 0f) bg.color = Color.Lerp(KeyBgActive, KeyBgPunch, punchTimer / 0.14f);
                else if (jitterTimer > 0f) bg.color = Color.Lerp(KeyBgIdle, KeyBgSameKey, jitterTimer / 0.16f);
                else bg.color = isRecommended ? KeyBgActive : KeyBgIdle;
            }

            if (border != null)
            {
                if (nudgeTimer > 0f) border.color = Color.Lerp(BorderActive, BorderNudge, nudgeTimer / 0.42f);
                else border.color = isRecommended ? BorderActive : BorderIdle;
            }

            if (label != null)
            {
                label.color = (isRecommended || punchTimer > 0f) ? TextActive : TextIdle;
            }

            if (pulseRing != null)
            {
                if (nudgeTimer > 0f)
                {
                    float progress = 1f - (nudgeTimer / 0.42f);
                    pulseRing.enabled = true;
                    pulseRing.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.02f, 1.38f, progress);
                    pulseRing.color = new Color(BorderNudge.r, BorderNudge.g, BorderNudge.b, (1f - progress) * 0.78f);
                }
                else
                {
                    pulseRing.enabled = false;
                }
            }
        }

        private void BuildKeycap(
            Transform parent,
            string name,
            string letter,
            Vector2 pos,
            Font font,
            out RectTransform rootRect,
            out Image bgImg,
            out Image borderImg,
            out Image pulseImg,
            out Text textLabel)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            rootRect = (RectTransform)go.transform;
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = pos;
            rootRect.sizeDelta = new Vector2(KeycapSize, KeycapSize);

            // Pulse ring luar (muncul saat pemain menekan tombol yang sama berulang agar mengarah ke tombol lawan)
            var pulseGo = new GameObject("OppositePulseRing", typeof(RectTransform), typeof(Image));
            pulseGo.transform.SetParent(go.transform, false);
            var pulseRect = (RectTransform)pulseGo.transform;
            pulseRect.anchorMin = Vector2.zero;
            pulseRect.anchorMax = Vector2.one;
            pulseRect.offsetMin = new Vector2(-4f, -4f);
            pulseRect.offsetMax = new Vector2(4f, 4f);
            pulseImg = pulseGo.GetComponent<Image>();
            pulseImg.color = new Color(BorderNudge.r, BorderNudge.g, BorderNudge.b, 0f);
            pulseImg.raycastTarget = false;
            pulseImg.enabled = false;

            // Bingkai luar tipis ber-kontras tinggi
            var borderGo = new GameObject("Border", typeof(RectTransform), typeof(Image));
            borderGo.transform.SetParent(go.transform, false);
            var borderRect = (RectTransform)borderGo.transform;
            borderRect.anchorMin = Vector2.zero;
            borderRect.anchorMax = Vector2.one;
            borderRect.offsetMin = Vector2.zero;
            borderRect.offsetMax = Vector2.zero;
            borderImg = borderGo.GetComponent<Image>();
            borderImg.color = BorderIdle;
            borderImg.raycastTarget = false;

            // Isi latar keycap gelap
            var bgGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(go.transform, false);
            var bgRect = (RectTransform)bgGo.transform;
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = new Vector2(2.5f, 2.5f);
            bgRect.offsetMax = new Vector2(-2.5f, -2.5f);
            bgImg = bgGo.GetComponent<Image>();
            bgImg.color = KeyBgIdle;
            bgImg.raycastTarget = false;

            // Huruf A / D tebal kontras tinggi
            var txtGo = new GameObject("Letter", typeof(RectTransform), typeof(Text), typeof(Shadow));
            txtGo.transform.SetParent(go.transform, false);
            var txtRect = (RectTransform)txtGo.transform;
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;
            textLabel = txtGo.GetComponent<Text>();
            textLabel.font = font;
            textLabel.fontSize = 30;
            textLabel.fontStyle = FontStyle.Bold;
            textLabel.alignment = TextAnchor.MiddleCenter;
            textLabel.color = TextActive;
            textLabel.text = letter;
            textLabel.raycastTarget = false;
            var shadow = txtGo.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.90f);
            shadow.effectDistance = new Vector2(1.2f, -1.4f);
        }

        private void BuildEdgeVignette(Transform parent)
        {
            var vigGo = new GameObject("GrappleEdgeVignette", typeof(RectTransform), typeof(Image));
            vigGo.transform.SetParent(parent, false);
            vigGo.transform.SetAsFirstSibling();
            var rect = (RectTransform)vigGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            const int size = 128;
            edgeVignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            edgeVignetteTex.wrapMode = TextureWrapMode.Clamp;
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
            edgeVignetteImage = vigGo.GetComponent<Image>();
            edgeVignetteImage.sprite = edgeVignetteSprite;
            edgeVignetteImage.color = new Color(0.18f, 0.015f, 0.018f, 0f);
            edgeVignetteImage.raycastTarget = false;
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
    }
}
