using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Pengelolaan audio langkah kaki dan bisikan jarak dekat monster bayangan
    /// (inisialisasi sumber audio, sinkronisasi pause, dan modulasi volume berdasar jarak)
    /// pada ShadowEncounterController.
    /// </summary>
    public sealed partial class ShadowEncounterController
    {
        // =========================================================================
        // Inisialisasi Audio & Sinkronisasi Pause/Aktif
        // =========================================================================

        private void InitializeProximityAudio()
        {
            footstepSource = gameObject.AddComponent<AudioSource>();
            footstepSource.playOnAwake = false;
            footstepSource.loop = false;

            whisperSource = gameObject.AddComponent<AudioSource>();
            whisperSource.playOnAwake = false;
            whisperSource.loop = true;

            if (footstepClip == null) footstepClip = Resources.Load<AudioClip>("Audio/step");
            if (whisperClip == null) whisperClip = Resources.Load<AudioClip>("Audio/waswes");
        }

        private void SyncAudioSuspension(bool suspended)
        {
            if (whisperSource == null)
            {
                return;
            }
            if (suspended)
            {
                if (whisperSource.isPlaying)
                {
                    whisperSource.Pause();
                }
            }
            else if (whisperClip != null && !whisperSource.isPlaying && State != ShadowEncounterState.Dormant)
            {
                whisperSource.UnPause();
            }
        }

        private void SetProximityAudioActive(bool active)
        {
            if (whisperSource != null)
            {
                if (active && whisperClip != null)
                {
                    whisperSource.clip = whisperClip;
                    if (!whisperSource.isPlaying)
                    {
                        whisperSource.Play();
                    }
                }
                else
                {
                    whisperSource.Stop();
                }
            }
            if (!active && footstepSource != null)
            {
                footstepSource.Stop();
            }
        }

        // =========================================================================
        // Modulasi Volume Bisikan & Langkah Kaki Sesuai Jarak
        // =========================================================================

        private void UpdateProximityAudio(float currentSpeed, float dt)
        {
            if (motor == null)
            {
                return;
            }
            float dist = HorizontalDistance(transform.position, motor.transform.position);
            float proximity = 1f - Mathf.InverseLerp(minAudioDistance, maxAudioDistance, dist);

            if (whisperSource != null && whisperClip != null)
            {
                whisperSource.volume = Mathf.Lerp(0.02f, maxWhisperVolume, proximity);
            }

            if (footstepSource != null && footstepClip != null && currentSpeed > 0.05f)
            {
                stepDistance += currentSpeed * dt;
                if (stepDistance >= strideLength)
                {
                    stepDistance %= strideLength;
                    footstepSource.pitch = Random.Range(0.94f, 1.06f);
                    footstepSource.PlayOneShot(footstepClip, Mathf.Lerp(0.18f, maxFootstepVolume, proximity));
                }
            }
        }
    }
}
