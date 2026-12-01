using NoRainbowAfter.Player;
using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Kinematika kamera &amp; game feel horor selama grapple struggle:
    /// - Transisi masuk halus (0.15–0.25s) ke arah ancaman tanpa mengunci kamera secara kaku mati.
    /// - Sway teredam terus-menerus selama cengkeraman berlangsung.
    /// - Hentakan kiri/kanan &amp; micro-shake progresif saat pergantian A–D.
    /// - Tremor halus di tempat saat menekan tombol yang sama berulang.
    /// - Transisi keluar halus saat lepas 100% agar tidak ada lompatan kamera (camera pop).
    ///
    /// [GRAFIKA KOMPUTER]
    /// - Quaternion.Slerp mencondongkan arah pandang ke wajah monster secara halus (bobot 0.78).
    /// - Redaman eksponensial (1 - exp(-14 * dt)) mengembalikan offset hentakan secara organik.
    /// - Mathf.SmoothStep menghaluskan bobot transisi masuk dan keluar kamera (anti camera pop).
    /// - Mathf.PerlinNoise 2D menghasilkan micro-shake progresif saat pergantian A–D.
    /// </summary>
    public sealed partial class GrappleStruggleController
    {
        // =========================================================================
        // State Kamera Grapple & Pemicu Impuls / Tremor
        // =========================================================================

        private Transform grappleCamera;
        private Transform grappleThreat;

        private float entryBlendTimer;
        private float releaseBlendTimer;

        private Vector3 kickPosOffset;
        private float kickRollOffset;
        private float kickYawOffset;
        private float microShakeTimer;
        private float microShakeStrength;
        private float sameKeyTremorTimer;

        private Vector3 lastAppliedPosDelta;
        private Quaternion lastAppliedRotDelta = Quaternion.identity;
        private Vector3 releaseStartPosDelta;
        private Quaternion releaseStartRotDelta = Quaternion.identity;

        private void BeginCameraState(Camera cam, Transform threatTransform)
        {
            grappleCamera = cam != null ? cam.transform : null;
            grappleThreat = threatTransform;
            entryBlendTimer = 0f;
            releaseBlendTimer = 0f;
            IsReleasingCamera = false;

            kickPosOffset = Vector3.zero;
            kickRollOffset = 0f;
            kickYawOffset = 0f;
            microShakeTimer = 0f;
            microShakeStrength = 0f;
            sameKeyTremorTimer = 0f;
            lastAppliedPosDelta = Vector3.zero;
            lastAppliedRotDelta = Quaternion.identity;
        }

        private void TriggerDirectionalCameraImpulse(float directionSign, float progressNormalized)
        {
            // Kekuatan dorongan terasa makin meyakinkan seiring bar lepas mendekati penuh.
            float scale = Mathf.Lerp(0.78f, 1.35f, Mathf.Clamp01(progressNormalized));
            kickPosOffset.x += directionSign * settings.directionalKickPosition * scale;
            kickPosOffset.y -= settings.directionalKickPosition * 0.22f * scale;
            kickRollOffset += -directionSign * settings.directionalKickRoll * scale;
            kickYawOffset += directionSign * settings.directionalKickYaw * scale;

            kickPosOffset.x = Mathf.Clamp(kickPosOffset.x, -settings.directionalKickPosition * 1.8f, settings.directionalKickPosition * 1.8f);
            kickRollOffset = Mathf.Clamp(kickRollOffset, -settings.directionalKickRoll * 2.2f, settings.directionalKickRoll * 2.2f);
            kickYawOffset = Mathf.Clamp(kickYawOffset, -settings.directionalKickYaw * 2.2f, settings.directionalKickYaw * 2.2f);

            microShakeTimer = 0.14f;
            microShakeStrength = settings.microShakeIntensity * scale;
        }

        private void TriggerSameKeyTremor()
        {
            sameKeyTremorTimer = 0.14f;
        }

        private void EndCameraState(bool smoothReturn)
        {
            grappleThreat = null;
            if (smoothReturn && grappleCamera != null && settings.releaseBlendDuration > 0.01f)
            {
                IsReleasingCamera = true;
                releaseBlendTimer = 0f;
                releaseStartPosDelta = lastAppliedPosDelta;
                releaseStartRotDelta = lastAppliedRotDelta;
            }
            else
            {
                ResetCameraImmediate();
            }
        }

        private void ResetCameraImmediate()
        {
            IsReleasingCamera = false;
            grappleThreat = null;
            lastAppliedPosDelta = Vector3.zero;
            lastAppliedRotDelta = Quaternion.identity;
            kickPosOffset = Vector3.zero;
            kickRollOffset = 0f;
            kickYawOffset = 0f;
            microShakeTimer = 0f;
            sameKeyTremorTimer = 0f;
        }

        // =========================================================================
        // Pembaruan Kinematika Kamera & Transisi Masuk/Keluar Halus
        // =========================================================================

        /// <summary>
        /// Dipanggil pada LateUpdate(). Menangani blend masuk, sway, hentakan A/D, tremor same-key,
        /// serta blend keluar halus setelah pemain berhasil melepaskan diri.
        /// </summary>
        public void ApplyCameraMotion(float dt, FirstPersonPlayer player = null)
        {
            if (grappleCamera == null || (!IsActive && !IsReleasingCamera))
            {
                return;
            }
            if (player != null && (player.IsPaused || player.IsInspecting || player.IsUsingLaptop || player.IsBreathing || player.IsTransitionLocked))
            {
                return;
            }

            float safeDt = Mathf.Clamp(dt, 0f, 0.1f);

            if (IsActive)
            {
                ApplyActiveGrappleCamera(safeDt);
            }
            else if (IsReleasingCamera)
            {
                ApplySmoothReleaseCamera(safeDt);
            }
        }

        private void ApplyActiveGrappleCamera(float dt)
        {
            entryBlendTimer = Mathf.Min(settings.entryBlendDuration, entryBlendTimer + dt);
            float entryWeight = Mathf.SmoothStep(0f, 1f, entryBlendTimer / Mathf.Max(0.01f, settings.entryBlendDuration));

            // Redam hentakan A/D secara eksponensial sehingga kembali organik ke posisi tengah.
            float kickDamp = 1f - Mathf.Exp(-14f * dt);
            kickPosOffset = Vector3.Lerp(kickPosOffset, Vector3.zero, kickDamp);
            kickRollOffset = Mathf.Lerp(kickRollOffset, 0f, kickDamp);
            kickYawOffset = Mathf.Lerp(kickYawOffset, 0f, kickDamp);

            // 1. Arah pandang halus menuju tubuh atas/wajah monster (bobot 0.78 agar tidak kaku mati).
            Quaternion currentLocalRot = grappleCamera.localRotation;
            Quaternion lookBiasDelta = Quaternion.identity;
            if (grappleThreat != null && grappleCamera.parent != null)
            {
                Vector3 toThreat = (grappleThreat.position + Vector3.up * 1.62f) - grappleCamera.position;
                if (toThreat.sqrMagnitude > 0.01f)
                {
                    Quaternion desiredWorld = Quaternion.LookRotation(toThreat.normalized, Vector3.up);
                    Quaternion desiredLocal = Quaternion.Inverse(grappleCamera.parent.rotation) * desiredWorld;
                    Quaternion blendedLocal = Quaternion.Slerp(currentLocalRot, desiredLocal, entryWeight * 0.78f);
                    lookBiasDelta = Quaternion.Inverse(currentLocalRot) * blendedLocal;
                }
            }

            // 2. Sway horor teredam selama cengkeraman berlangsung.
            float swayX = Mathf.Sin(grappleElapsed * 3.1f) * settings.swayIntensity * entryWeight;
            float swayY = Mathf.Cos(grappleElapsed * 4.7f) * (settings.swayIntensity * 0.65f) * entryWeight;
            float swayRoll = Mathf.Sin(grappleElapsed * 2.6f) * 1.65f * entryWeight;
            float swayPitch = Mathf.Cos(grappleElapsed * 3.8f) * 1.05f * entryWeight;

            // 3. Micro-shake progresif (saat A/D bergantian) + tremor kecil di tempat (saat same-key).
            Vector3 shakePos = Vector3.zero;
            Vector3 shakeEuler = Vector3.zero;
            if (microShakeTimer > 0f)
            {
                microShakeTimer = Mathf.Max(0f, microShakeTimer - dt);
                float f = (microShakeTimer / 0.14f) * microShakeStrength;
                float nx = (Mathf.PerlinNoise(grappleElapsed * 52f, 1.7f) - 0.5f) * 2f;
                float ny = (Mathf.PerlinNoise(5.3f, grappleElapsed * 52f) - 0.5f) * 2f;
                shakePos += new Vector3(nx, ny, 0f) * f;
                shakeEuler += new Vector3(ny * 28f * f, nx * 24f * f, nx * 42f * f);
            }

            if (sameKeyTremorTimer > 0f)
            {
                sameKeyTremorTimer = Mathf.Max(0f, sameKeyTremorTimer - dt);
                float tf = (sameKeyTremorTimer / 0.14f) * settings.sameKeyTremorIntensity;
                float tx = Mathf.Sin(grappleElapsed * 92f) * tf;
                float ty = Mathf.Cos(grappleElapsed * 108f) * (tf * 0.65f);
                shakePos += new Vector3(tx, ty, 0f);
                shakeEuler += new Vector3(0f, 0f, tx * 45f);
            }

            Vector3 grapplePullPos = new Vector3(0f, -0.042f, 0.032f) * entryWeight;
            Vector3 totalPosDelta = grapplePullPos + new Vector3(swayX, swayY, 0f) + kickPosOffset + shakePos;
            Quaternion impulseRot = Quaternion.Euler(
                swayPitch + shakeEuler.x,
                kickYawOffset + shakeEuler.y,
                swayRoll + kickRollOffset + shakeEuler.z);
            Quaternion totalRotDelta = lookBiasDelta * impulseRot;

            grappleCamera.localPosition += totalPosDelta;
            grappleCamera.localRotation = currentLocalRot * totalRotDelta;

            lastAppliedPosDelta = totalPosDelta;
            lastAppliedRotDelta = totalRotDelta;
        }

        private void ApplySmoothReleaseCamera(float dt)
        {
            releaseBlendTimer += dt;
            float duration = Mathf.Max(0.01f, settings.releaseBlendDuration);
            float t = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(releaseBlendTimer / duration));

            grappleCamera.localPosition += releaseStartPosDelta * t;
            grappleCamera.localRotation = grappleCamera.localRotation * Quaternion.Slerp(Quaternion.identity, releaseStartRotDelta, t);

            if (releaseBlendTimer >= duration)
            {
                IsReleasingCamera = false;
                releaseStartPosDelta = Vector3.zero;
                releaseStartRotDelta = Quaternion.identity;
            }
        }
    }
}
