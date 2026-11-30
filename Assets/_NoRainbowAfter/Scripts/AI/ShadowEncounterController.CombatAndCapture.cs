using System;
using NoRainbowAfter.Narrative;
using NoRainbowAfter.Player;
using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Resolusi perlawanan (Fight 3x), sembunyi berhasil, cengkeraman pertama (Grabbed),
    /// dan tertangkap dengan pemulihan checkpoint pada ShadowEncounterController.
    /// </summary>
    public sealed partial class ShadowEncounterController
    {
        // =========================================================================
        // Penyelesaian Jalur Berhasil (Mekanik pukul 3x dihapus pada Chapter 1)
        // =========================================================================

        public bool CanFightRightNow() => false;

        private void TickFightResolved(float dt)
        {
            stateTimer = 0f;
            SetState(ShadowEncounterState.Pursue);
        }

        private void TickHideResolved(float dt)
        {
            stateTimer += dt;
            float t = Mathf.Clamp01(stateTimer / hideResolveDuration);
            placeholderVisual?.TickVisual(ShadowEncounterState.HideResolved, dt, 0f, t, motor.transform);

            // Sembunyi baru mengirim hasil setelah animasi pendek selesai, seperti jalur Fight.
            if (stateTimer >= hideResolveDuration)
            {
                CompleteSuccessResolution(EncounterResponse.Hide);
            }
        }

        private void CompleteSuccessResolution(EncounterResponse response)
        {
            captureFeedback?.ResetFeedback();
            permanentlyResolved = true;
            currentBlackoutAlpha = 0f;
            SetMonsterActiveInWorld(false, dormantPosition, Quaternion.Euler(0f, 180f, 0f));

            Action<EncounterResponse> callback = activeResolve;
            activeResolve = null;
            RefreshUi();

            // Hanya di sini hasil Fight/Hide diteruskan ke callback ChapterDirector.
            callback?.Invoke(response);
        }

        // =========================================================================
        // Cengkeram Pertama (Grabbed) & Tertangkap (Caught -> Checkpoint)
        // =========================================================================

        // Bayangan perlu berada dalam batas jarak horizontal dan vertikal serta punya garis pandang ke pemain.
        private bool ShouldTriggerCaught()
        {
            if (motor == null)
            {
                return false;
            }
            Vector3 mPos = transform.position;
            Vector3 pPos = motor.transform.position;
            if (Mathf.Abs(mPos.y - pPos.y) > 1.35f)
            {
                return false;
            }
            if (HorizontalDistance(mPos, pPos) > catchDistance)
            {
                return false;
            }
            return ShadowVisibility.HasAnyClearSightlineToPlayer(GetMonsterEyePosition(), motor, transform);
        }

        private void EnterCaught()
        {
            if (State == ShadowEncounterState.Grabbed || State == ShadowEncounterState.Caught || permanentlyResolved)
            {
                return;
            }

            // Mulai mekanik lepas jeratan bergantian A–D seperti Chapter 3
            // agar pemain tidak langsung otomatis loop/reset saat tertangkap.
            stateTimer = 0f;
            ResetHideTracking();
            SetState(ShadowEncounterState.Grabbed);
            grappleController.Configure(grappleSettings);
            grappleController.Begin(
                player,
                motor,
                transform,
                motor != null ? motor.ViewCamera : Camera.main,
                (_, text, audio, duration) => CueRequested?.Invoke(new NarrativeCue("Azril", text, duration, audio)));
        }

        private void TickGrabbed(float dt)
        {
            stateTimer += dt;

            // Monster tetap menghadap Azril di jarak dekat selama QTE berlangsung.
            if (motor != null)
            {
                FaceHorizontallyToward(motor.transform.position, dt);
                placeholderVisual?.TickVisual(ShadowEncounterState.Pursue, dt, 0.15f, 1f, motor.transform, false);
            }

            if (whisperSource != null && whisperClip != null)
            {
                whisperSource.UnPause();
                if (!whisperSource.isPlaying) whisperSource.Play();
                whisperSource.volume = maxWhisperVolume;
            }

            GrappleOutcome outcome = grappleController.Tick(
                dt,
                (_, text, audio, duration) => CueRequested?.Invoke(new NarrativeCue("Azril", text, duration, audio)));

            if (outcome == GrappleOutcome.Escaped)
            {
                grappleController.End(player, motor, smoothCameraReturn: true, restoredMovementScale: 1f);
                escapeUsed = true;
                postCaughtGraceTimer = EscapeRecoveryDuration;
                currentBlackoutAlpha = 0f;
                placeholderVisual?.ResetPostureImmediate(motor != null ? motor.transform : null);

                // Dorong monster mundur agar Azril punya ruang kabur & bersembunyi selama stun 3 detik.
                if (monsterController != null && monsterController.enabled && motor != null)
                {
                    Vector3 pushDir = transform.position - motor.transform.position;
                    pushDir.y = 0f;
                    if (pushDir.sqrMagnitude < 0.001f) pushDir = -motor.transform.forward;
                    monsterController.Move(pushDir.normalized * 2.2f);
                }

                SetState(ShadowEncounterState.Pursue);
                CueRequested?.Invoke(new NarrativeCue("Azril", "Aku harus cari tempat sembunyi...", 3f, "AUD_C1_ESCAPE"));
            }
            else if (outcome == GrappleOutcome.Failed)
            {
                grappleController.End(player, motor, smoothCameraReturn: false, restoredMovementScale: 1f);
                BeginCheckpointCaught();
            }
        }

        private void BeginCheckpointCaught()
        {
            CaughtCount++;
            successfulHits = 0;
            placeholderVisual?.SetHitVariant(false);
            stateTimer = 0f;
            caughtRestoredPose = false;
            ResetHideTracking();

            // Tertangkap membatalkan callback aktif agar Director tidak mencatat respons/beat berhasil;
            // setelah fade, pemain dipulihkan ke checkpoint dan encounter dapat dimulai ulang.
            activeResolve = null;
            director?.ResetActiveEncounter();
            player?.SetTransitionLocked(true);
            SetState(ShadowEncounterState.Caught);
        }

        private void TickCaught(float dt)
        {
            stateTimer += dt;
            float totalDuration = caughtFadeOutDuration + caughtFadeInDuration;

            if (!caughtRestoredPose && stateTimer >= caughtFadeOutDuration)
            {
                caughtRestoredPose = true;
                currentBlackoutAlpha = 1f;

                // Pindahkan dan nonaktifkan collider bayangan agar tidak menghalangi titik pemulihan pemain.
                SetMonsterActiveInWorld(false, dormantPosition, Quaternion.Euler(0f, 180f, 0f));
                captureFeedback?.ResetFeedback();
                RestoreSafeCheckpointPose();
                string caughtLine = shiftedWorld != null && shiftedWorld.Expanded
                    ? "Stresku memuncak..."
                    : "Napas dulu... aku harus menenangkan diri.";
                CueRequested?.Invoke(new NarrativeCue("Azril", caughtLine, 2.8f, "AUD_C1_CAUGHT"));
            }

            if (!caughtRestoredPose)
            {
                currentBlackoutAlpha = Mathf.Clamp01(stateTimer / caughtFadeOutDuration);
            }
            else
            {
                float fadeInProgress = (stateTimer - caughtFadeOutDuration) / caughtFadeInDuration;
                currentBlackoutAlpha = 1f - Mathf.Clamp01(fadeInProgress);
            }

            if (stateTimer >= totalDuration)
            {
                currentBlackoutAlpha = 0f;
                postCaughtGraceTimer = 0.75f;
                player?.SetTransitionLocked(false);
                SetState(ShadowEncounterState.Dormant);
                if (IsReady)
                {
                    Ready?.Invoke();
                }
            }
        }

        private void RestoreSafeCheckpointPose()
        {
            internalCheckpointRestore = true;
            try
            {
                if (shiftedWorld != null && shiftedWorld.OwnsPlayer)
                {
                    // Tertangkap di lorong horor langsung memaksimalkan stres dan memicu pemuatan ulang bab.
                    player?.GetComponent<StressBarometer>()?.SetStress(StressBarometer.MaxStress);
                    return;
                }

                bool restored = checkpoint != null && checkpoint.TryRestore();
                if (!restored && motor != null)
                {
                    Quaternion fallbackRot = Quaternion.Euler(0f, 10f, 0f);
                    for (int i = 0; i < DormFallbackSpawns.Length; i++)
                    {
                        if (motor.TryRestorePose(DormFallbackSpawns[i], fallbackRot))
                        {
                            break;
                        }
                    }
                }

                player?.GetComponent<StressBarometer>()?.SetStress(StressBarometer.MaxStress);

                // Reset status lintasan agar encounter menunggu pemain melewati batas pemicu lagi.
                director?.ResetCrossing();
            }
            finally
            {
                internalCheckpointRestore = false;
            }
        }

        private void OnPlayerPoseRestored()
        {
            if (internalCheckpointRestore || permanentlyResolved)
            {
                return;
            }
            if (State == ShadowEncounterState.Spawn ||
                State == ShadowEncounterState.Pursue ||
                State == ShadowEncounterState.Grabbed ||
                State == ShadowEncounterState.Caught)
            {
                AbortToDormant(notifyDirectorReset: true);
            }
        }
    }
}
