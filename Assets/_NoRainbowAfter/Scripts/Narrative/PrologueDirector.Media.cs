using System.Collections;
using UnityEngine;

namespace NoRainbowAfter.Narrative
{
    /// <summary>
    /// Pengelolaan pemutaran audio (BGM/SFX) serta kontrol video berbasis RenderTexture
    /// pada PrologueDirector.
    ///
    /// [GRAFIKA KOMPUTER]
    /// - Memutar VideoClip ke RenderTexture 1920x1080 dan membersihkan buffer GPU dengan
    ///   GL.Clear(true, true, Color.black) sebelum video baru dimulai agar tidak muncul frame sisa.
    /// - Color.Lerp menginterpolasi kecerahan RawImage video saat fade-in/fade-out.
    /// </summary>
    public sealed partial class PrologueDirector
    {
        // =========================================================================
        // Kontrol Sumber Audio BGM & SFX Per Langkah
        // =========================================================================

        private void SetupAudio()
        {
            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
        }

        private void StopPreviousStepSfx()
        {
            if (currentStepIndex >= 0 && currentStepIndex < steps.Count && steps[currentStepIndex].stopSfxOnNextStep)
            {
                if (sfxSource != null && sfxSource.isPlaying)
                {
                    sfxSource.Stop();
                }
            }
        }

        private void ApplyStepAudio(PrologueStep step)
        {
            if (step.stopBgm && bgmSource != null && bgmSource.isPlaying)
            {
                bgmSource.Stop();
            }

            if (step.soundEffect != null && sfxSource != null)
            {
                sfxSource.Stop();
                sfxSource.clip = step.soundEffect;
                sfxSource.Play();
            }
        }

        // =========================================================================
        // Pemutaran Video RenderTexture, Clear Buffer, & Animasi Fade
        // =========================================================================

        private IEnumerator FadeOutPreviousVideo()
        {
            isVideoFadingOut = true;
            if (continueIndicator != null) continueIndicator.SetActive(false);

            if (videoFadeCoroutine != null) StopCoroutine(videoFadeCoroutine);
            yield return StartCoroutine(FadeVideo(videoDisplay.color, Color.black, videoFadeDuration));

            ClearRenderTexture();
            isVideoFadingOut = false;
        }

        private void ClearVideoToBlack()
        {
            if (videoFadeCoroutine != null) StopCoroutine(videoFadeCoroutine);
            if (videoPlayer != null && videoPlayer.isPlaying) videoPlayer.Stop();
            ClearRenderTexture();
            if (videoDisplay != null) videoDisplay.color = Color.black;
        }

        private IEnumerator PrepareAndPlayStepVideo(PrologueStep step, bool previousFadedOut)
        {
            isPreparingVideo = true;
            if (videoFadeCoroutine != null) StopCoroutine(videoFadeCoroutine);

            bool useBlackScreen = step.fadeInVideo || previousFadedOut || currentStepIndex == 0;
            if (useBlackScreen)
            {
                videoDisplay.color = Color.black;
                ClearRenderTexture();
            }

            videoPlayer.Stop();
            videoPlayer.clip = step.videoClip;
            videoPlayer.isLooping = step.loopVideo;
            videoPlayer.Prepare();

            while (!videoPlayer.isPrepared)
            {
                yield return null;
            }

            videoPlayer.Play();

            // Tunggu 1 frame agar frame pertama video baru sudah tertulis ke RenderTexture.
            yield return null;

            isPreparingVideo = false;

            if (step.fadeInVideo)
            {
                videoFadeCoroutine = StartCoroutine(FadeVideo(Color.black, Color.white, videoFadeDuration));
            }
            else
            {
                videoDisplay.color = Color.white;
            }
        }

        private void ClearRenderTexture()
        {
            if (videoRenderTexture == null)
            {
                return;
            }
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = videoRenderTexture;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = active;
        }

        private IEnumerator FadeVideo(Color fromColor, Color toColor, float duration)
        {
            if (videoDisplay == null)
            {
                yield break;
            }

            if (duration <= 0.01f)
            {
                videoDisplay.color = toColor;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                videoDisplay.color = Color.Lerp(fromColor, toColor, t);
                yield return null;
            }

            videoDisplay.color = toColor;
        }
    }
}
