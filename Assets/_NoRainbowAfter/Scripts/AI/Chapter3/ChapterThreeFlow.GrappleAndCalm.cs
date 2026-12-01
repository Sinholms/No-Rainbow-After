using NoRainbowAfter.Narrative;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Pengelolaan QTE lepas jeratan (Grapple Struggle A–D), dorongan stun ke NavMesh,
    /// serta deteksi pendekatan tenang (Calm Approach) setelah 2x lepas pada ChapterThreeFlow.
    ///
    /// [GRAFIKA KOMPUTER &amp; INTERAKSI]
    /// - Menggunakan produk skalar (Vector3.Dot &gt;= 0.72f) pada bidang datar untuk memastikan
    ///   arah pandang kamera Azril menatap lurus ke arah monster saat Calm Approach.
    /// - NavMesh.SamplePosition menjamin dorongan stun tidak melempar monster keluar arena.
    /// </summary>
    public sealed partial class ChapterThreeFlow
    {
        // =========================================================================
        // Siklus Grapple Struggle QTE (A–D) & Pemulihan Stun
        // =========================================================================

        private void BeginGrapple()
        {
            if (calmPromptRoot != null) calmPromptRoot.SetActive(false);

            // Tertangkap monster di Chapter 3 menambah stres sebesar +5%.
            if (stressBarometer == null) stressBarometer = GetComponent<StressBarometer>();
            stressBarometer?.AddStress(StressOnGrapple);

            Camera fallbackCam = motor != null && motor.ViewCamera != null
                ? motor.ViewCamera
                : (Camera.main != null ? Camera.main : GetComponentInChildren<Camera>());

            grappleController.Configure(grappleSettings);
            grappleController.Begin(
                player,
                motor,
                monsterObject != null ? monsterObject.transform : null,
                fallbackCam,
                (id, text, audio, duration) => Complete(id, "Azril", text, audio, duration));
        }

        private void UpdateGrappleStruggle(float dt)
        {
            // Monster tetap menghadap Azril tepat di depan kamera
            if (monsterObject != null && motor != null)
            {
                Vector3 toPlayer = motor.transform.position - monsterObject.transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    monsterObject.transform.rotation = Quaternion.Slerp(
                        monsterObject.transform.rotation,
                        Quaternion.LookRotation(toPlayer.normalized, Vector3.up),
                        12f * dt);
                }

                if (monsterVisual != null)
                {
                    monsterVisual.TickVisual(ShadowEncounterState.Pursue, dt, 0.15f, 1f, motor.transform, false);
                    monsterVisual.TickSecondaryMotion(dt);
                }
            }

            // Pastikan bisikan & detak monster tetap terdengar jelas saat ketangkap
            if (chaseAudio != null)
            {
                chaseAudio.volume = 0.18f;
                chaseAudio.pitch = 1.24f;
            }
            if (whisperSource != null && whisperClip != null)
            {
                whisperSource.UnPause();
                if (!whisperSource.isPlaying) whisperSource.Play();
                whisperSource.volume = maxWhisperVolume;
            }

            GrappleOutcome outcome = grappleController.Tick(
                dt,
                (id, text, audio, duration) => Complete(id, "Azril", text, audio, duration));

            if (outcome == GrappleOutcome.Escaped)
            {
                ReleaseFromGrapple();
            }
            else if (outcome == GrappleOutcome.Failed)
            {
                EndGrappleState(smoothCameraReturn: false);
                TriggerEnding(FinalChoice.Hide, StoryEnding.Bad);
            }
        }

        private void ReleaseFromGrapple()
        {
            EndGrappleState(smoothCameraReturn: true);
            monsterStunTimer = escapeStunDuration;

            // Dorong monster mundur agar Azril punya ruang untuk kabur selama 3 detik stun,
            // lalu snap ke NavMesh agar dorongan tidak pernah melempar monster keluar arena.
            if (monsterObject != null && monsterController != null && motor != null)
            {
                Vector3 pushDir = monsterObject.transform.position - motor.transform.position;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.001f) pushDir = -motor.transform.forward;
                monsterController.Move(pushDir.normalized * 2.4f);

                if (NavMesh.SamplePosition(monsterObject.transform.position, out NavMeshHit safeHit, 4f, NavMesh.AllAreas))
                {
                    monsterController.enabled = false;
                    monsterObject.transform.position = safeHit.position;
                    monsterController.enabled = true;
                }
            }

            // Setelah berhasil lepas 2 kali, Azril sadar cara menghadapinya tanpa panik
            if (grappleController.GrappleCount >= 2 && !calmHintShown)
            {
                calmHintShown = true;
                Complete(
                    "C3-CALM-HINT",
                    "Azril",
                    "Dia akan terus mengejarku... kemanapun aku pergi... kemanapun aku berlari...",
                    "c3_calm_hint",
                    4.5f);
            }
        }

        private void EndGrappleState(bool smoothCameraReturn = false)
        {
            grappleController.End(player, motor, smoothCameraReturn, restoredMovementScale: 1.0f);
            if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
        }

        // =========================================================================
        // Deteksi Pendekatan Tenang (Calm Approach -> Good Ending)
        // =========================================================================

        private bool IsCalmlyFacingMonster(float flatDist)
        {
            if (grappleController.GrappleCount < 2 || flatDist > CalmApproachDetectDistance || motor == null || monsterObject == null)
                return false;

            if (player != null && player.IsHiding)
                return false;

            // Tidak boleh panik menekan tombol lari (Shift)
            bool isSprinting = Keyboard.current != null &&
                               (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            if (isSprinting)
                return false;

            // Harus menatap lurus ke arah monster (tidak membelakangi)
            Transform lookTransform = motor.ViewCamera != null
                ? motor.ViewCamera.transform
                : (Camera.main != null ? Camera.main.transform : motor.transform);
            Vector3 toMonster = monsterObject.transform.position - lookTransform.position;
            toMonster.y = 0f;
            Vector3 lookForward = lookTransform.forward;
            lookForward.y = 0f;

            if (toMonster.sqrMagnitude < 0.001f || lookForward.sqrMagnitude < 0.001f)
                return false;

            float dot = Vector3.Dot(lookForward.normalized, toMonster.normalized);
            return dot >= 0.72f;
        }
    }
}
