using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace NoRainbowAfter.Narrative
{
    [Serializable]
    public sealed class PrologueStep
    {
        public string speaker;
        [TextArea(2, 5)]
        public string dialogueText;

        [Header("Video")]
        public VideoClip videoClip;
        public bool loopVideo;
        public bool fadeInVideo;
        public bool fadeOutVideo;
        public bool clearToBlack;

        [Header("Audio")]
        public AudioClip soundEffect;
        public bool stopSfxOnNextStep;
        public bool stopBgm;
    }

    /// <summary>
    /// Sutradara adegan prolog pembuka sebelum masuk ke gameplay utama: memutar rangkaian klip
    /// video, musik latar, efek suara, dan teks dialog bergaya mesin tik per langkah.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 3 file partial class:
    /// 1. PrologueDirector.cs (data langkah, siklus hidup, input lanjut, mesin tik, & transisi akhir)
    /// 2. PrologueDirector.Media.cs (kontrol BGM/SFX, RenderTexture video, & animasi fade)
    /// 3. PrologueDirector.Ui.cs (konstruksi Canvas, layar video, kotak dialog, & overlay fade)
    /// </summary>
    public sealed partial class PrologueDirector : MonoBehaviour
    {
        // =========================================================================
        // Konfigurasi Inspector & Referensi Komponen Runtime
        // =========================================================================

        [Header("Flow")]
        [SerializeField] private string nextGameplaySceneName = "MasterGameplay";
        [SerializeField] private float typewriterCharsPerSecond = 38f;
        [SerializeField] private float videoFadeDuration = 0.8f;
        [SerializeField] private float endFadeDuration = 1.2f;

        [Header("Background Music")]
        [SerializeField] private AudioClip prologueBgm;
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.5f;

        [Header("Steps")]
        [SerializeField] private List<PrologueStep> steps = new List<PrologueStep>();

        private VideoPlayer videoPlayer;
        private RenderTexture videoRenderTexture;
        private RawImage videoDisplay;
        private AudioSource bgmSource;
        private AudioSource sfxSource;

        private GameObject dialogueBox;
        private Text speakerText;
        private Text bodyText;
        private GameObject continueIndicator;
        private Image fadeOverlay;

        private int currentStepIndex = -1;
        private bool isTyping;
        private bool isTransitioning;
        private bool isVideoFadingOut;
        private bool isPreparingVideo;
        private Coroutine typingCoroutine;
        private Coroutine videoFadeCoroutine;

        // =========================================================================
        // Siklus Hidup & Pembersihan RenderTexture
        // =========================================================================

        private void Awake()
        {
            SetupAudio();
            SetupVideoAndUi();
        }

        private void Start()
        {
            if (prologueBgm != null)
            {
                bgmSource.clip = prologueBgm;
                bgmSource.volume = bgmVolume;
                bgmSource.loop = true;
                bgmSource.Play();
            }

            if (steps == null || steps.Count == 0)
            {
                StartCoroutine(FadeAndLoadNextScene());
                return;
            }

            StartCoroutine(AdvanceStepRoutine());
        }

        private void OnDestroy()
        {
            if (videoRenderTexture != null)
            {
                videoRenderTexture.Release();
                Destroy(videoRenderTexture);
            }
        }

        // =========================================================================
        // Input Lanjut, Alur Langkah Prolog, Mesin Tik, & Transisi Scene
        // =========================================================================

        private void Update()
        {
            if (isTransitioning || isVideoFadingOut || isPreparingVideo)
            {
                return;
            }

            bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool keyPressed = Keyboard.current != null &&
                              (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame);

            if (clicked || keyPressed)
            {
                OnAdvanceInput();
            }
        }

        private void OnAdvanceInput()
        {
            if (currentStepIndex < 0 || currentStepIndex >= steps.Count)
            {
                return;
            }

            if (isTyping)
            {
                if (typingCoroutine != null) StopCoroutine(typingCoroutine);
                bodyText.text = steps[currentStepIndex].dialogueText;
                isTyping = false;
                if (continueIndicator != null) continueIndicator.SetActive(true);
                return;
            }

            StartCoroutine(AdvanceStepRoutine());
        }

        private IEnumerator AdvanceStepRoutine()
        {
            StopPreviousStepSfx();

            bool previousFadedOut = currentStepIndex >= 0 && currentStepIndex < steps.Count && steps[currentStepIndex].fadeOutVideo;
            if (previousFadedOut)
            {
                yield return StartCoroutine(FadeOutPreviousVideo());
            }

            currentStepIndex++;
            if (currentStepIndex >= steps.Count)
            {
                StartCoroutine(FadeAndLoadNextScene());
                yield break;
            }

            PrologueStep step = steps[currentStepIndex];
            ApplyStepAudio(step);

            if (step.clearToBlack)
            {
                ClearVideoToBlack();
            }

            if (step.videoClip != null && videoPlayer != null)
            {
                yield return StartCoroutine(PrepareAndPlayStepVideo(step, previousFadedOut));
            }
            else if (step.fadeInVideo && videoDisplay != null)
            {
                if (videoFadeCoroutine != null) StopCoroutine(videoFadeCoroutine);
                videoFadeCoroutine = StartCoroutine(FadeVideo(videoDisplay.color, Color.white, videoFadeDuration));
            }

            ShowStepDialogue(step);
        }

        private void ShowStepDialogue(PrologueStep step)
        {
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);

            bool hasDialogue = !string.IsNullOrWhiteSpace(step.dialogueText);
            if (dialogueBox != null) dialogueBox.SetActive(hasDialogue);

            if (!hasDialogue)
            {
                isTyping = false;
                if (speakerText != null) speakerText.text = string.Empty;
                if (bodyText != null) bodyText.text = string.Empty;
                return;
            }

            if (speakerText != null)
            {
                bool hasSpeaker = !string.IsNullOrWhiteSpace(step.speaker);
                speakerText.gameObject.SetActive(hasSpeaker);
                speakerText.text = hasSpeaker ? step.speaker : string.Empty;
            }

            typingCoroutine = StartCoroutine(TypeDialogue(step.dialogueText));
        }

        private IEnumerator TypeDialogue(string fullText)
        {
            isTyping = true;
            if (continueIndicator != null) continueIndicator.SetActive(false);
            bodyText.text = string.Empty;

            if (string.IsNullOrEmpty(fullText) || typewriterCharsPerSecond <= 0f)
            {
                bodyText.text = fullText;
                isTyping = false;
                if (continueIndicator != null) continueIndicator.SetActive(true);
                yield break;
            }

            float delay = 1f / typewriterCharsPerSecond;
            for (int i = 0; i < fullText.Length; i++)
            {
                bodyText.text += fullText[i];
                yield return new WaitForSeconds(delay);
            }

            isTyping = false;
            if (continueIndicator != null) continueIndicator.SetActive(true);
        }

        private IEnumerator FadeAndLoadNextScene()
        {
            isTransitioning = true;
            float elapsed = 0f;
            float startBgmVol = bgmSource != null ? bgmSource.volume : 0f;

            while (elapsed < endFadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, endFadeDuration));

                if (fadeOverlay != null)
                {
                    fadeOverlay.color = new Color(0f, 0f, 0f, t);
                }

                if (bgmSource != null && bgmSource.isPlaying)
                {
                    bgmSource.volume = Mathf.Lerp(startBgmVol, 0f, t);
                }

                yield return null;
            }

            if (bgmSource != null) bgmSource.Stop();
            if (sfxSource != null) sfxSource.Stop();
            SceneManager.LoadScene(nextGameplaySceneName);
        }
    }
}
