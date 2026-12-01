using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NoRainbowAfter.Player
{
    /// <summary>
    /// Efek kamera organik (anggukan kepala, FOV paru, micro-shake Perlin Noise)
    /// serta modulasi Volume post-processing URP (Vignette + ChromaticAberration)
    /// pada BreathingMinigame.
    ///
    /// [GRAFIKA KOMPUTER]
    /// - Menggunakan kurva AnimationCurve + PerlinNoise 2D untuk micro-shake kamera saat di luar zona.
    /// - Mengelola runtime VolumeProfile URP tanpa menyentuh aset di disk.
    /// </summary>
    public sealed partial class BreathingMinigame
    {
        // =========================================================================
        // Efek Kamera Napas & Volume Post-Processing URP Dinamis
        // =========================================================================

        private void UpdateSensoryCamera(float dt, bool holdInhale)
        {
            float levelNod = (0.5f - IndicatorValue) * 7.5f;
            float actionBias = holdInhale ? -2.25f : 2.25f;
            float desiredPitch = Mathf.Clamp(levelNod + actionBias, -MaxCameraNodDegrees, MaxCameraNodDegrees);
            CurrentCameraPitchOffset = Mathf.MoveTowards(CurrentCameraPitchOffset, desiredPitch, 18f * dt);

            float lungNorm = Mathf.InverseLerp(0.18f, 0.84f, IndicatorValue);
            float curveEval = breathCameraCurve != null ? breathCameraCurve.Evaluate(lungNorm) : lungNorm;
            float targetFov = curveEval * MaxBreathFovBoost;
            float targetEyeY = curveEval * MaxBreathEyeLift;
            float smooth = dt > 0f ? 1f - Mathf.Exp(-7f * dt) : 1f;
            currentFovOffset = Mathf.Lerp(currentFovOffset, targetFov, smooth);
            currentEyeOffsetY = Mathf.Lerp(currentEyeOffsetY, targetEyeY, smooth);

            float stressNorm = stressBarometer != null ? stressBarometer.NormalizedStress : 0.5f;
            float targetShake = IsInGreenZone ? 0f : Mathf.Lerp(0.12f, 0.42f, stressNorm);
            currentMicroShake = Mathf.MoveTowards(currentMicroShake, targetShake, (IsInGreenZone ? 1.4f : 0.9f) * dt);

            Vector2 shakeOffset = Vector2.zero;
            if (currentMicroShake > 0.001f)
            {
                float timeSeed = Time.unscaledTime * 23f;
                float sx = (Mathf.PerlinNoise(timeSeed, 1.3f) - 0.5f) * 2f * currentMicroShake;
                float sy = (Mathf.PerlinNoise(4.7f, timeSeed) - 0.5f) * 2f * currentMicroShake;
                shakeOffset = new Vector2(sx, sy);
            }

            motor?.SetBreathingCameraEffects(CurrentCameraPitchOffset, currentFovOffset, currentEyeOffsetY, shakeOffset);
        }

        private void UpdatePostProcessing(float dt)
        {
            if (postVolume == null || postProfile == null)
            {
                return;
            }
            postVolume.weight = 1f;

            float stressNorm = stressBarometer != null ? stressBarometer.NormalizedStress : 0.5f;
            float zonePenalty = IsInGreenZone
                ? 0f
                : Mathf.Clamp01((Mathf.Abs(IndicatorValue - TargetCenter) - GreenZoneHalfWidth) / 0.35f);
            float targetVignette = IsInGreenZone
                ? Mathf.Lerp(0.16f, 0.24f, stressNorm)
                : Mathf.Lerp(0.32f, 0.50f, Mathf.Max(stressNorm, zonePenalty));
            float targetChromatic = IsInGreenZone
                ? 0f
                : Mathf.Lerp(0.12f, 0.36f, Mathf.Max(stressNorm, zonePenalty));

            float smooth = dt > 0f ? 1f - Mathf.Exp(-4.5f * dt) : 1f;
            currentVignetteIntensity = Mathf.Lerp(currentVignetteIntensity, targetVignette, smooth);
            currentChromaticIntensity = Mathf.Lerp(currentChromaticIntensity, targetChromatic, smooth);

            if (vignetteOverride != null)
            {
                vignetteOverride.intensity.value = currentVignetteIntensity;
            }
            if (chromaticOverride != null)
            {
                chromaticOverride.intensity.value = currentChromaticIntensity;
            }
        }

        private void EnsurePostProcessingVolume()
        {
            if (postVolume != null)
            {
                return;
            }
            var volGo = new GameObject("BreathingSensoryVolume");
            volGo.transform.SetParent(transform, false);
            postVolume = volGo.AddComponent<Volume>();
            postVolume.isGlobal = true;
            postVolume.priority = 50f;
            postVolume.weight = 0f;

            postProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            postProfile.name = "BreathingSensoryProfile_Runtime";

            vignetteOverride = postProfile.Add<Vignette>(true);
            vignetteOverride.color.overrideState = true;
            vignetteOverride.color.value = new Color(0.04f, 0.05f, 0.06f, 1f);
            vignetteOverride.intensity.overrideState = true;
            vignetteOverride.intensity.value = 0.25f;
            vignetteOverride.smoothness.overrideState = true;
            vignetteOverride.smoothness.value = 0.48f;

            chromaticOverride = postProfile.Add<ChromaticAberration>(true);
            chromaticOverride.intensity.overrideState = true;
            chromaticOverride.intensity.value = 0f;

            postVolume.sharedProfile = postProfile;
        }
    }
}
