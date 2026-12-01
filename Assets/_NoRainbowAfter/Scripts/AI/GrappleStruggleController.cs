using System;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NoRainbowAfter.AI
{
    public enum GrappleOutcome
    {
        Ongoing,
        Escaped,
        Failed
    }

    public enum GrappleKey
    {
        None,
        LeftA,
        RightD
    }

    /// <summary>
    /// Parameter konfigurasi Inspector untuk mekanik lepas jeratan bergantian A–D,
    /// toleransi panik, grace period, decay moderat, serta kinematika kamera & vignette horor.
    /// </summary>
    [Serializable]
    public struct GrappleStruggleSettings
    {
        [Header("Timing & Progress")]
        [Min(2f)] public float timeLimit;
        [Range(0f, 0.4f)] public float initialProgress;
        [Range(0.03f, 0.35f)] public float alternatingGain;
        [Range(0f, 0.08f)] public float sameKeyGain;
        [Min(0f)] public float decayGracePeriod;
        [Min(0f)] public float decayRate;
        public bool allowArrowKeyAliases;

        [Header("Camera & Horror Game Feel")]
        [Range(0.10f, 0.35f)] public float entryBlendDuration;
        [Range(0.10f, 0.40f)] public float releaseBlendDuration;
        [Min(0f)] public float swayIntensity;
        [Min(0f)] public float directionalKickPosition;
        [Min(0f)] public float directionalKickRoll;
        [Min(0f)] public float directionalKickYaw;
        [Min(0f)] public float microShakeIntensity;
        [Min(0f)] public float sameKeyTremorIntensity;
        [Range(0f, 1f)] public float vignetteMaxAlpha;

        public static GrappleStruggleSettings Default => new GrappleStruggleSettings
        {
            timeLimit = 7.5f,
            initialProgress = 0.16f,
            alternatingGain = 0.105f,
            sameKeyGain = 0.018f,
            decayGracePeriod = 0.42f,
            decayRate = 0.11f,
            allowArrowKeyAliases = true,
            entryBlendDuration = 0.20f,
            releaseBlendDuration = 0.22f,
            swayIntensity = 0.018f,
            directionalKickPosition = 0.042f,
            directionalKickRoll = 4.2f,
            directionalKickYaw = 2.6f,
            microShakeIntensity = 0.014f,
            sameKeyTremorIntensity = 0.012f,
            vignetteMaxAlpha = 0.52f
        };

        public GrappleStruggleSettings Sanitized()
        {
            var s = this;
            if (s.timeLimit <= 0.1f && s.alternatingGain <= 0.001f)
            {
                return Default;
            }
            s.timeLimit = Mathf.Max(2f, s.timeLimit);
            s.initialProgress = Mathf.Clamp(s.initialProgress, 0f, 0.4f);
            s.alternatingGain = Mathf.Clamp(s.alternatingGain, 0.03f, 0.35f);
            s.sameKeyGain = Mathf.Clamp(s.sameKeyGain, 0f, 0.08f);
            s.decayGracePeriod = Mathf.Max(0f, s.decayGracePeriod);
            s.decayRate = Mathf.Max(0f, s.decayRate);
            s.entryBlendDuration = Mathf.Clamp(s.entryBlendDuration, 0.10f, 0.35f);
            s.releaseBlendDuration = Mathf.Clamp(s.releaseBlendDuration, 0.10f, 0.40f);
            s.swayIntensity = Mathf.Max(0f, s.swayIntensity);
            s.directionalKickPosition = Mathf.Max(0f, s.directionalKickPosition);
            s.directionalKickRoll = Mathf.Max(0f, s.directionalKickRoll);
            s.directionalKickYaw = Mathf.Max(0f, s.directionalKickYaw);
            s.microShakeIntensity = Mathf.Max(0f, s.microShakeIntensity);
            s.sameKeyTremorIntensity = Mathf.Max(0f, s.sameKeyTremorIntensity);
            s.vignetteMaxAlpha = Mathf.Clamp01(s.vignetteMaxAlpha);
            return s;
        }
    }

    /// <summary>
    /// Mesin lepas cengkeraman monster (grapple struggle) bergantian A–D bersama untuk Chapter 1 & Chapter 3.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 3 file partial class:
    /// 1. GrappleStruggleController.cs (konfigurasi Inspector, state machine input A–D, grace period & decay)
    /// 2. GrappleStruggleController.Ui.cs (UI minimalis mid-lower [A]/[D], pulse tombol lawan, bar & vignette)
    /// 3. GrappleStruggleController.Camera.cs (blend masuk/keluar kamera halus, sway, hentakan A/D & tremor)
    /// </summary>
    public sealed partial class GrappleStruggleController
    {
        // =========================================================================
        // Konstanta Dialog & State QTE Pergantian A–D
        // =========================================================================

        private static readonly (string id, string text, string audio)[] AzrilStruggleCues =
        {
            ("GRAPPLE-01", "Agh!! Lepaskan aku!", "c3_grapple_01"),
            ("GRAPPLE-02", "Apa yang kau mau dariku, hah?!", "c3_grapple_02"),
            ("GRAPPLE-03", "Berhenti mengejarku!", "c3_grapple_03")
        };

        private static readonly float[] DialogueCueTimes = { 0f, 2.5f, 4.9f };

        private GrappleStruggleSettings settings = GrappleStruggleSettings.Default;

        private float grappleElapsed;
        private float struggleTimeRemaining;
        private float struggleProgress;
        private float decayGraceTimer;
        private int lastDialogueIndex = -1;

        private GrappleKey lastPressedKey = GrappleKey.None;
        private GrappleKey recommendedKey = GrappleKey.LeftA;

        public bool IsActive { get; private set; }
        public bool IsReleasingCamera { get; private set; }
        public int GrappleCount { get; private set; }
        public float Progress => struggleProgress;
        public float TimeRemaining => struggleTimeRemaining;
        public float Elapsed => grappleElapsed;
        public GrappleKey RecommendedKey => recommendedKey;

        // =========================================================================
        // Siklus Mulai, Tick QTE, & Selesai Grapple
        // =========================================================================

        public void Configure(GrappleStruggleSettings newSettings)
        {
            settings = newSettings.Sanitized();
        }

        public void ResetCount() => GrappleCount = 0;

        public void Begin(
            FirstPersonPlayer player,
            FirstPersonMotor motor,
            Transform threatTransform,
            Camera fallbackCamera,
            Action<string, string, string, float> onDialogue)
        {
            settings = settings.Sanitized();
            IsActive = true;
            IsReleasingCamera = false;
            GrappleCount++;

            grappleElapsed = 0f;
            struggleTimeRemaining = settings.timeLimit;
            struggleProgress = settings.initialProgress;
            decayGraceTimer = settings.decayGracePeriod;
            lastDialogueIndex = -1;
            lastPressedKey = GrappleKey.None;
            recommendedKey = GrappleKey.LeftA;

            if (player != null)
            {
                if (player.IsBreathing)
                {
                    player.GetComponent<BreathingMinigame>()?.StopBreathing();
                }
                player.SetGrappled(true);
            }
            if (motor != null)
            {
                motor.MovementScale = 0f;
                motor.StopMotion();
            }

            Camera cam = motor != null && motor.ViewCamera != null
                ? motor.ViewCamera
                : (Camera.main != null ? Camera.main : fallbackCamera);

            BeginCameraState(cam, threatTransform);
            ShowUiOnBegin();
            TryEmitDialogueCue(onDialogue);
            UpdateUi(0f);
        }

        public GrappleOutcome Tick(float dt, Action<string, string, string, float> onDialogue)
        {
            if (!IsActive)
            {
                return GrappleOutcome.Ongoing;
            }

            float safeDt = Mathf.Clamp(dt, 0f, 0.1f);
            grappleElapsed += safeDt;
            struggleTimeRemaining = Mathf.Max(0f, struggleTimeRemaining - safeDt);

            TryEmitDialogueCue(onDialogue);

            GrappleKey pressed = ReadStruggleInput();
            if (pressed != GrappleKey.None)
            {
                HandleStruggleInput(pressed);
            }
            else
            {
                if (decayGraceTimer > 0f)
                {
                    decayGraceTimer = Mathf.Max(0f, decayGraceTimer - safeDt);
                }
                else if (settings.decayRate > 0f)
                {
                    struggleProgress = Mathf.Max(0f, struggleProgress - settings.decayRate * safeDt);
                }
            }

            UpdateUi(safeDt);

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

        public void End(
            FirstPersonPlayer player,
            FirstPersonMotor motor,
            bool smoothCameraReturn,
            float restoredMovementScale = 1.0f)
        {
            bool wasActive = IsActive;
            IsActive = false;

            if (player != null)
            {
                player.SetGrappled(false);
            }
            if (motor != null)
            {
                motor.MovementScale = restoredMovementScale;
            }

            HideUiOnEnd();
            if (wasActive)
            {
                EndCameraState(smoothCameraReturn);
            }
            else if (!smoothCameraReturn)
            {
                ResetCameraImmediate();
            }
        }

        public void Dispose()
        {
            ResetCameraImmediate();
            DisposeUiResources();
        }

        // =========================================================================
        // Pembacaan Input A–D, Penilaian Progres, & Cue Dialog
        // =========================================================================

        private GrappleKey ReadStruggleInput()
        {
            var kb = Keyboard.current;
            if (kb == null)
            {
                return GrappleKey.None;
            }

            bool leftPressed = kb.aKey.wasPressedThisFrame ||
                               (settings.allowArrowKeyAliases && kb.leftArrowKey.wasPressedThisFrame);
            bool rightPressed = kb.dKey.wasPressedThisFrame ||
                                (settings.allowArrowKeyAliases && kb.rightArrowKey.wasPressedThisFrame);

            if (leftPressed && rightPressed)
            {
                return recommendedKey != GrappleKey.None ? recommendedKey : GrappleKey.LeftA;
            }
            if (leftPressed) return GrappleKey.LeftA;
            if (rightPressed) return GrappleKey.RightD;
            return GrappleKey.None;
        }

        private void HandleStruggleInput(GrappleKey pressed)
        {
            bool isAlternating = lastPressedKey == GrappleKey.None || pressed != lastPressedKey;
            GrappleKey opposite = pressed == GrappleKey.LeftA ? GrappleKey.RightD : GrappleKey.LeftA;

            if (isAlternating)
            {
                struggleProgress = Mathf.Clamp01(struggleProgress + settings.alternatingGain);
                decayGraceTimer = settings.decayGracePeriod;
                lastPressedKey = pressed;
                recommendedKey = opposite;

                float direction = pressed == GrappleKey.LeftA ? -1f : 1f;
                TriggerDirectionalCameraImpulse(direction, struggleProgress);
                TriggerAlternatingUiFeedback(pressed);
            }
            else
            {
                // Toleransi panik: jangan hukum dengan pengurangan progres besar; beri kenaikan mikro
                // atau tahan progres, sambil menyorot lembut tombol lawan agar ritme mudah kembali.
                if (settings.sameKeyGain > 0f)
                {
                    struggleProgress = Mathf.Clamp01(struggleProgress + settings.sameKeyGain);
                }
                decayGraceTimer = Mathf.Max(decayGraceTimer, settings.decayGracePeriod * 0.65f);
                recommendedKey = opposite;

                TriggerSameKeyTremor();
                TriggerSameKeyUiFeedback(pressed, opposite);
            }
        }

        private void TryEmitDialogueCue(Action<string, string, string, float> onDialogue)
        {
            if (onDialogue == null)
            {
                return;
            }

            int nextIndex = lastDialogueIndex + 1;
            if (nextIndex < AzrilStruggleCues.Length && nextIndex < DialogueCueTimes.Length &&
                grappleElapsed >= DialogueCueTimes[nextIndex])
            {
                lastDialogueIndex = nextIndex;
                var cue = AzrilStruggleCues[nextIndex];
                onDialogue(cue.id, cue.text, cue.audio, 2.2f);
            }
        }
    }
}
