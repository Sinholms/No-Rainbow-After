using System;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    public enum GrappleOutcome
    {
        Ongoing,
        Escaped,
        Failed
    }

    /// <summary>
    /// Mesin QTE lepas cengkeraman monster bersama untuk Chapter 1 dan Chapter 3.
    /// Menampilkan rhythm beat track dengan zona merah, bar progres struggle,
    /// countdown ketegangan, serta efek guncangan kamera brutal/oskilasi pada LateUpdate.
    /// </summary>
    public sealed class GrappleStruggleController
    {
        private const float BeatTrackWidth = 460f;
        private const float SweetSpotMin = 0.33f;
        private const float SweetSpotMax = 0.67f;

        private static readonly (string id, string text, string audio)[] AzrilStruggleCues =
        {
            ("GRAPPLE-01", "Agh!! Lepaskan aku!", "c3_grapple_01"),
            ("GRAPPLE-02", "Apa yang kau mau dariku, hah?!", "c3_grapple_02"),
            ("GRAPPLE-03", "Berhenti mengejarku!", "c3_grapple_03")
        };

        private float struggleTimeLimit = 7.5f;
        private float brutalShakeDuration = 0.75f;
        private float normalOscillateDuration = 2.25f;
        private float brutalShakeIntensity = 0.14f;
        private float normalOscillateIntensity = 0.03f;
        private float beatCursorSpeed = 1.45f;

        private float grappleElapsed;
        private float struggleTimeRemaining;
        private float struggleProgress;
        private float feedbackFlashTimer;
        private int lastTriggeredCycleIndex = -1;

        private Transform shakeCamera;
        private Vector3 cachedCamLocalPos;
        private Quaternion cachedCamLocalRot;
        private bool hasCachedCamTransform;

        private GameObject grappleUiRoot;
        private Image struggleFillBar;
        private RectTransform beatCursorRect;
        private Text grapplePromptLabel;
        private Text grappleFeedbackLabel;
        private Text grappleTimerLabel;

        public bool IsActive { get; private set; }
        public int GrappleCount { get; private set; }
        public float Elapsed => grappleElapsed;

        public void Configure(
            float timeLimit,
            float brutalDuration,
            float oscillateDuration,
            float brutalIntensity,
            float oscillateIntensity,
            float cursorSpeed)
        {
            struggleTimeLimit = Mathf.Max(2f, timeLimit);
            brutalShakeDuration = Mathf.Max(0.1f, brutalDuration);
            normalOscillateDuration = Mathf.Max(0.1f, oscillateDuration);
            brutalShakeIntensity = Mathf.Max(0.01f, brutalIntensity);
            normalOscillateIntensity = Mathf.Max(0.005f, oscillateIntensity);
            beatCursorSpeed = Mathf.Max(0.5f, cursorSpeed);
        }

        public void ResetCount() => GrappleCount = 0;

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

            // 1. Rhythm Beat Track (Panduan visual irama Space)
            var beatTrackGo = new GameObject("RhythmBeatTrack", typeof(RectTransform), typeof(Image));
            beatTrackGo.transform.SetParent(grappleUiRoot.transform, false);
            var beatTrackRect = (RectTransform)beatTrackGo.transform;
            beatTrackRect.anchorMin = new Vector2(0.5f, 0.48f);
            beatTrackRect.anchorMax = new Vector2(0.5f, 0.48f);
            beatTrackRect.pivot = new Vector2(0.5f, 0.5f);
            beatTrackRect.sizeDelta = new Vector2(BeatTrackWidth, 16f);
            beatTrackGo.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.11f, 0.90f);

            // Zona Merah (Sweet Spot di tengah track: 33% - 67%)
            var sweetZoneGo = new GameObject("SweetSpotZone", typeof(RectTransform), typeof(Image));
            sweetZoneGo.transform.SetParent(beatTrackGo.transform, false);
            var sweetZoneRect = (RectTransform)sweetZoneGo.transform;
            sweetZoneRect.anchorMin = new Vector2(SweetSpotMin, 0f);
            sweetZoneRect.anchorMax = new Vector2(SweetSpotMax, 1f);
            sweetZoneRect.offsetMin = new Vector2(0f, 2f);
            sweetZoneRect.offsetMax = new Vector2(0f, -2f);
            sweetZoneGo.GetComponent<Image>().color = new Color(0.90f, 0.16f, 0.16f, 0.88f);

            // Jarum putih yang bergerak bolak-balik
            var cursorGo = new GameObject("BeatCursor", typeof(RectTransform), typeof(Image));
            cursorGo.transform.SetParent(beatTrackGo.transform, false);
            beatCursorRect = (RectTransform)cursorGo.transform;
            beatCursorRect.anchorMin = new Vector2(0.5f, 0.5f);
            beatCursorRect.anchorMax = new Vector2(0.5f, 0.5f);
            beatCursorRect.pivot = new Vector2(0.5f, 0.5f);
            beatCursorRect.sizeDelta = new Vector2(8f, 24f);
            cursorGo.GetComponent<Image>().color = Color.white;

            // 2. Struggle Progress Bar
            var barBgGo = new GameObject("StruggleBarBG", typeof(RectTransform), typeof(Image));
            barBgGo.transform.SetParent(grappleUiRoot.transform, false);
            var barBgRect = (RectTransform)barBgGo.transform;
            barBgRect.anchorMin = new Vector2(0.5f, 0.445f);
            barBgRect.anchorMax = new Vector2(0.5f, 0.445f);
            barBgRect.pivot = new Vector2(0.5f, 0.5f);
            barBgRect.sizeDelta = new Vector2(BeatTrackWidth, 22f);
            barBgGo.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.08f, 0.85f);

            var barFillGo = new GameObject("StruggleBarFill", typeof(RectTransform), typeof(Image));
            barFillGo.transform.SetParent(barBgGo.transform, false);
            var barFillRect = (RectTransform)barFillGo.transform;
            barFillRect.anchorMin = Vector2.zero;
            barFillRect.anchorMax = Vector2.one;
            barFillRect.offsetMin = new Vector2(3f, 3f);
            barFillRect.offsetMax = new Vector2(-3f, -3f);
            struggleFillBar = barFillGo.GetComponent<Image>();
            struggleFillBar.color = new Color(0.86f, 0.22f, 0.22f, 0.95f);
            struggleFillBar.type = Image.Type.Filled;
            struggleFillBar.fillMethod = Image.FillMethod.Horizontal;
            struggleFillBar.fillAmount = 0.22f;

            // 3. Prompt instruksi jelas
            var promptGo = new GameObject("GrapplePrompt", typeof(RectTransform), typeof(Text));
            promptGo.transform.SetParent(grappleUiRoot.transform, false);
            var promptRect = (RectTransform)promptGo.transform;
            promptRect.anchorMin = new Vector2(0.5f, 0.53f);
            promptRect.anchorMax = new Vector2(0.5f, 0.53f);
            promptRect.sizeDelta = new Vector2(680f, 38f);
            grapplePromptLabel = promptGo.GetComponent<Text>();
            grapplePromptLabel.font = font;
            grapplePromptLabel.fontSize = 21;
            grapplePromptLabel.fontStyle = FontStyle.Bold;
            grapplePromptLabel.alignment = TextAnchor.MiddleCenter;
            grapplePromptLabel.color = new Color(0.98f, 0.95f, 0.88f, 0.98f);
            grapplePromptLabel.text = "TEKAN [SPACE] SAAT GARIS DI ZONA MERAH!";
            grapplePromptLabel.raycastTarget = false;

            // 4. Feedback hit/miss
            var feedbackGo = new GameObject("GrappleFeedback", typeof(RectTransform), typeof(Text));
            feedbackGo.transform.SetParent(grappleUiRoot.transform, false);
            var feedbackRect = (RectTransform)feedbackGo.transform;
            feedbackRect.anchorMin = new Vector2(0.5f, 0.403f);
            feedbackRect.anchorMax = new Vector2(0.5f, 0.403f);
            feedbackRect.sizeDelta = new Vector2(420f, 30f);
            grappleFeedbackLabel = feedbackGo.GetComponent<Text>();
            grappleFeedbackLabel.font = font;
            grappleFeedbackLabel.fontSize = 18;
            grappleFeedbackLabel.fontStyle = FontStyle.Bold;
            grappleFeedbackLabel.alignment = TextAnchor.MiddleCenter;
            grappleFeedbackLabel.color = new Color(1f, 0.36f, 0.36f, 1f);
            grappleFeedbackLabel.raycastTarget = false;

            // 5. Tension countdown label
            var timerGo = new GameObject("GrappleCountdown", typeof(RectTransform), typeof(Text));
            timerGo.transform.SetParent(grappleUiRoot.transform, false);
            var timerRect = (RectTransform)timerGo.transform;
            timerRect.anchorMin = new Vector2(0.5f, 0.37f);
            timerRect.anchorMax = new Vector2(0.5f, 0.37f);
            timerRect.sizeDelta = new Vector2(200f, 30f);
            grappleTimerLabel = timerGo.GetComponent<Text>();
            grappleTimerLabel.font = font;
            grappleTimerLabel.fontSize = 19;
            grappleTimerLabel.alignment = TextAnchor.MiddleCenter;
            grappleTimerLabel.color = new Color(0.95f, 0.42f, 0.42f, 0.95f);
            grappleTimerLabel.raycastTarget = false;

            grappleUiRoot.SetActive(false);
        }

        public void Begin(
            FirstPersonMotor motor,
            Camera fallbackCamera,
            Action<string, string, string, float> onBrutalCycleDialogue)
        {
            IsActive = true;
            GrappleCount++;
            grappleElapsed = 0f;
            struggleTimeRemaining = struggleTimeLimit;
            struggleProgress = 0.22f;
            feedbackFlashTimer = 0f;
            lastTriggeredCycleIndex = -1;

            if (motor != null)
            {
                motor.MovementScale = 0f;
                motor.StopMotion();
            }

            Camera cam = motor != null && motor.ViewCamera != null
                ? motor.ViewCamera
                : (Camera.main != null ? Camera.main : fallbackCamera);
            if (cam != null)
            {
                shakeCamera = cam.transform;
                cachedCamLocalPos = shakeCamera.localPosition;
                cachedCamLocalRot = shakeCamera.localRotation;
                hasCachedCamTransform = true;
            }

            if (grappleUiRoot != null) grappleUiRoot.SetActive(true);
            if (grappleFeedbackLabel != null) grappleFeedbackLabel.text = "";

            SyncDialogueWithBrutalCycle(onBrutalCycleDialogue);
            UpdateUi(0.5f);
        }

        public GrappleOutcome Tick(float dt, Action<string, string, string, float> onBrutalCycleDialogue)
        {
            if (!IsActive)
            {
                return GrappleOutcome.Ongoing;
            }

            grappleElapsed += dt;
            struggleTimeRemaining = Mathf.Max(0f, struggleTimeRemaining - dt);
            struggleProgress = Mathf.Max(0f, struggleProgress - 0.14f * dt);

            SyncDialogueWithBrutalCycle(onBrutalCycleDialogue);

            float beatNormalized = Mathf.PingPong(grappleElapsed * beatCursorSpeed, 1f);
            bool spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            if (spacePressed)
            {
                bool isSweetSpot = beatNormalized >= SweetSpotMin && beatNormalized <= SweetSpotMax;
                float gain = isSweetSpot ? 0.18f : 0.05f;
                struggleProgress = Mathf.Min(1f, struggleProgress + gain);
                feedbackFlashTimer = 0.45f;

                if (struggleFillBar != null)
                {
                    struggleFillBar.color = isSweetSpot
                        ? new Color(1f, 0.32f, 0.32f, 1f)
                        : new Color(0.38f, 0.10f, 0.10f, 0.95f);
                }

                if (grappleFeedbackLabel != null)
                {
                    grappleFeedbackLabel.text = isSweetSpot ? "PAS! TERUSKAN!" : "MELESET! IKUTI GARIS!";
                    grappleFeedbackLabel.color = isSweetSpot
                        ? new Color(1f, 0.36f, 0.36f, 1f)
                        : new Color(0.75f, 0.75f, 0.78f, 1f);
                }
            }
            else
            {
                if (struggleFillBar != null)
                {
                    struggleFillBar.color = Color.Lerp(
                        struggleFillBar.color,
                        new Color(0.86f, 0.22f, 0.22f, 0.95f),
                        10f * dt);
                }

                if (feedbackFlashTimer > 0f)
                {
                    feedbackFlashTimer -= dt;
                    if (feedbackFlashTimer <= 0f && grappleFeedbackLabel != null)
                    {
                        grappleFeedbackLabel.text = "";
                    }
                }
            }

            UpdateUi(beatNormalized);

            if (struggleProgress >= 1f)
            {
                return GrappleOutcome.Escaped;
            }

            if (struggleTimeRemaining <= 0f)
            {
                return GrappleOutcome.Failed;
            }

            return GrappleOutcome.Ongoing;
        }

        public void ApplyCameraMotion()
        {
            if (!IsActive || shakeCamera == null)
            {
                return;
            }

            GetCycleTiming(grappleElapsed, out _, out float cyclePos, out float brutalDur, out _);
            bool isBrutalPhase = cyclePos < brutalDur;

            if (isBrutalPhase)
            {
                const float freq = 48f;
                const float rotAmp = 6.5f;
                float nx = (Mathf.PerlinNoise(grappleElapsed * freq, 1.3f) - 0.5f) * 2f;
                float ny = (Mathf.PerlinNoise(4.7f, grappleElapsed * freq) - 0.5f) * 2f;
                float nz = (Mathf.PerlinNoise(grappleElapsed * freq, 9.1f) - 0.5f) * 2f;

                shakeCamera.localPosition = cachedCamLocalPos + new Vector3(nx, ny, nz * 0.4f) * brutalShakeIntensity;
                shakeCamera.localRotation = cachedCamLocalRot * Quaternion.Euler(ny * rotAmp * 0.6f, nx * rotAmp * 0.6f, nz * rotAmp);
            }
            else
            {
                float oscTime = cyclePos - brutalDur;
                float swayX = Mathf.Sin(oscTime * 4.2f) * normalOscillateIntensity;
                float swayY = Mathf.Cos(oscTime * 6.4f) * (normalOscillateIntensity * 0.65f);
                float rollZ = Mathf.Sin(oscTime * 3.8f) * 1.6f;
                float pitchX = Mathf.Cos(oscTime * 5.2f) * 1.1f;

                shakeCamera.localPosition = cachedCamLocalPos + new Vector3(swayX, swayY, 0f);
                shakeCamera.localRotation = cachedCamLocalRot * Quaternion.Euler(pitchX, swayX * 18f, rollZ);
            }
        }

        public void SetUiVisible(bool visible)
        {
            if (grappleUiRoot != null)
            {
                grappleUiRoot.SetActive(IsActive && visible);
            }
        }

        public void End(FirstPersonMotor motor, float restoredMovementScale = 1.0f)
        {
            IsActive = false;
            if (motor != null)
            {
                motor.MovementScale = restoredMovementScale;
            }
            if (grappleUiRoot != null)
            {
                grappleUiRoot.SetActive(false);
            }
            RestoreCameraTransform();
        }

        public void RestoreCameraTransform()
        {
            if (shakeCamera != null && hasCachedCamTransform)
            {
                shakeCamera.localPosition = cachedCamLocalPos;
                shakeCamera.localRotation = cachedCamLocalRot;
            }
            hasCachedCamTransform = false;
        }

        private void GetCycleTiming(float elapsed, out int cycleIndex, out float cyclePos, out float brutalDur, out float oscDur)
        {
            float[] brutals = { 0.75f, 0.65f, 0.55f };
            float[] oscs = { 2.25f, 1.75f, 1.25f };

            float t = elapsed;
            for (int i = 0; i < brutals.Length; i++)
            {
                float len = brutals[i] + oscs[i];
                if (t < len || i == brutals.Length - 1)
                {
                    cycleIndex = i;
                    cyclePos = (i == brutals.Length - 1) ? (t % len) : t;
                    brutalDur = brutals[i];
                    oscDur = oscs[i];
                    return;
                }
                t -= len;
            }

            cycleIndex = 0;
            cyclePos = 0f;
            brutalDur = brutalShakeDuration;
            oscDur = normalOscillateDuration;
        }

        private void SyncDialogueWithBrutalCycle(Action<string, string, string, float> onBrutalCycleDialogue)
        {
            if (onBrutalCycleDialogue == null)
            {
                return;
            }

            GetCycleTiming(grappleElapsed, out int cycleIndex, out float cyclePos, out float brutalDur, out float oscDur);
            bool isBrutalPhase = cyclePos < brutalDur;
            if (isBrutalPhase && cycleIndex > lastTriggeredCycleIndex && cycleIndex < AzrilStruggleCues.Length)
            {
                lastTriggeredCycleIndex = cycleIndex;
                var cue = AzrilStruggleCues[cycleIndex];
                float displayDuration = Mathf.Max(1.4f, (brutalDur + oscDur) - 0.25f);
                onBrutalCycleDialogue(cue.id, cue.text, cue.audio, displayDuration);
            }
        }

        private void UpdateUi(float beatNormalized)
        {
            if (struggleFillBar != null)
            {
                struggleFillBar.fillAmount = Mathf.Clamp01(struggleProgress);
            }

            if (grappleTimerLabel != null)
            {
                grappleTimerLabel.text = $"{struggleTimeRemaining:0.0}s";
            }

            if (beatCursorRect != null)
            {
                float usableWidth = BeatTrackWidth - 14f;
                float xPos = (beatNormalized - 0.5f) * usableWidth;
                beatCursorRect.anchoredPosition = new Vector2(xPos, 0f);
            }
        }
    }
}
