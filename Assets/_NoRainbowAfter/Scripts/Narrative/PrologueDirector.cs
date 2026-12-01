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

    public sealed class PrologueDirector : MonoBehaviour
    {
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

        private void Update()
        {
            if (isTransitioning || isVideoFadingOut || isPreparingVideo) return;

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
            if (currentStepIndex < 0 || currentStepIndex >= steps.Count) return;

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
            bool previousFadedOut = false;

            // Hentikan SFX dari elemen sebelumnya jika stopSfxOnNextStep dicentang
            if (currentStepIndex >= 0 && currentStepIndex < steps.Count && steps[currentStepIndex].stopSfxOnNextStep)
            {
                if (sfxSource != null && sfxSource.isPlaying)
                {
                    sfxSource.Stop();
                }
            }

            // Jalankan Fade Out jika step sebelumnya mencentang fadeOutVideo
            if (currentStepIndex >= 0 && currentStepIndex < steps.Count && steps[currentStepIndex].fadeOutVideo)
            {
                isVideoFadingOut = true;
                previousFadedOut = true;
                if (continueIndicator != null) continueIndicator.SetActive(false);

                if (videoFadeCoroutine != null) StopCoroutine(videoFadeCoroutine);
                yield return StartCoroutine(FadeVideo(videoDisplay.color, Color.black, videoFadeDuration));

                ClearRenderTexture();
                isVideoFadingOut = false;
            }

            currentStepIndex++;
            if (currentStepIndex >= steps.Count)
            {
                StartCoroutine(FadeAndLoadNextScene());
                yield break;
            }

            PrologueStep step = steps[currentStepIndex];

            // 1. Kontrol BGM
            if (step.stopBgm && bgmSource != null && bgmSource.isPlaying)
            {
                bgmSource.Stop();
            }

            // 2. Kontrol SFX per step
            if (step.soundEffect != null && sfxSource != null)
            {
                sfxSource.Stop();
                sfxSource.clip = step.soundEffect;
                sfxSource.Play();
            }

            // Hitamkan
            if (step.clearToBlack)
            {
                if (videoFadeCoroutine != null) StopCoroutine(videoFadeCoroutine);
                if (videoPlayer != null && videoPlayer.isPlaying) videoPlayer.Stop();
                ClearRenderTexture();
                if (videoDisplay != null) videoDisplay.color = Color.black;
            }

            // 3. Kontrol Video (tanpa black flash jika tidak pakai fade)
            if (step.videoClip != null && videoPlayer != null)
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

                // Tunggu 1 frame agar frame pertama video baru sudah tertulis ke RenderTexture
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
            else if (step.fadeInVideo && videoDisplay != null)
            {
                if (videoFadeCoroutine != null) StopCoroutine(videoFadeCoroutine);
                videoFadeCoroutine = StartCoroutine(FadeVideo(videoDisplay.color, Color.white, videoFadeDuration));
            }

            // 4. Tampilkan atau Sembunyikan Text Box & Dialog
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);

            bool hasDialogue = !string.IsNullOrWhiteSpace(step.dialogueText);
            if (dialogueBox != null) dialogueBox.SetActive(hasDialogue);

            if (!hasDialogue)
            {
                isTyping = false;
                if (speakerText != null) speakerText.text = string.Empty;
                if (bodyText != null) bodyText.text = string.Empty;
            }
            else
            {
                if (speakerText != null)
                {
                    bool hasSpeaker = !string.IsNullOrWhiteSpace(step.speaker);
                    speakerText.gameObject.SetActive(hasSpeaker);
                    speakerText.text = hasSpeaker ? step.speaker : string.Empty;
                }

                typingCoroutine = StartCoroutine(TypeDialogue(step.dialogueText));
            }
        }

        private void ClearRenderTexture()
        {
            if (videoRenderTexture == null) return;
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = videoRenderTexture;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = active;
        }

        private IEnumerator FadeVideo(Color fromColor, Color toColor, float duration)
        {
            if (videoDisplay == null) yield break;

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
                    fadeOverlay.color = new Color(0f, 0f, 0f, t);

                if (bgmSource != null && bgmSource.isPlaying)
                    bgmSource.volume = Mathf.Lerp(startBgmVol, 0f, t);

                yield return null;
            }

            if (bgmSource != null) bgmSource.Stop();
            if (sfxSource != null) sfxSource.Stop();
            SceneManager.LoadScene(nextGameplaySceneName);
        }

        private void SetupAudio()
        {
            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
        }

        private void SetupVideoAndUi()
        {
            Canvas canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                var canvasGo = new GameObject("PrologueCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }

            // Video Display Layer
            var videoGo = new GameObject("VideoScreen", typeof(RectTransform), typeof(RawImage));
            videoGo.transform.SetParent(canvas.transform, false);
            var videoRect = (RectTransform)videoGo.transform;
            videoRect.anchorMin = Vector2.zero;
            videoRect.anchorMax = Vector2.one;
            videoRect.offsetMin = videoRect.offsetMax = Vector2.zero;

            videoDisplay = videoGo.GetComponent<RawImage>();
            videoDisplay.color = Color.black;

            videoRenderTexture = new RenderTexture(1920, 1080, 0);
            videoDisplay.texture = videoRenderTexture;

            videoPlayer = gameObject.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = videoRenderTexture;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;

            // Dialogue Box Panel
            var boxGo = new GameObject("DialogueBox", typeof(RectTransform), typeof(Image));
            dialogueBox = boxGo;
            boxGo.transform.SetParent(canvas.transform, false);
            var boxRect = (RectTransform)boxGo.transform;
            boxRect.anchorMin = new Vector2(0.08f, 0.05f);
            boxRect.anchorMax = new Vector2(0.92f, 0.25f);
            boxRect.offsetMin = boxRect.offsetMax = Vector2.zero;
            var boxImg = boxGo.GetComponent<Image>();
            boxImg.color = new Color(0.03f, 0.05f, 0.07f, 0.84f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Speaker Text
            var speakerGo = new GameObject("SpeakerText", typeof(RectTransform), typeof(Text));
            speakerGo.transform.SetParent(boxGo.transform, false);
            var speakerRect = (RectTransform)speakerGo.transform;
            speakerRect.anchorMin = new Vector2(0f, 1f);
            speakerRect.anchorMax = new Vector2(1f, 1f);
            speakerRect.pivot = new Vector2(0.5f, 1f);
            speakerRect.anchoredPosition = new Vector2(0f, -16f);
            speakerRect.sizeDelta = new Vector2(-64f, 36f);
            speakerText = speakerGo.GetComponent<Text>();
            speakerText.font = font;
            speakerText.fontSize = 26;
            speakerText.fontStyle = FontStyle.Bold;
            speakerText.color = new Color32(226, 188, 128, 255);
            speakerText.alignment = TextAnchor.MiddleLeft;

            // Body Text
            var bodyGo = new GameObject("BodyText", typeof(RectTransform), typeof(Text));
            bodyGo.transform.SetParent(boxGo.transform, false);
            var bodyRect = (RectTransform)bodyGo.transform;
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = new Vector2(32f, 24f);
            bodyRect.offsetMax = new Vector2(-32f, -56f);
            bodyText = bodyGo.GetComponent<Text>();
            bodyText.font = font;
            bodyText.fontSize = 24;
            bodyText.color = new Color32(238, 240, 232, 255);
            bodyText.alignment = TextAnchor.UpperLeft;

            // Click Indicator
            var indGo = new GameObject("ContinueIndicator", typeof(RectTransform), typeof(Text));
            indGo.transform.SetParent(boxGo.transform, false);
            var indRect = (RectTransform)indGo.transform;
            indRect.anchorMin = indRect.anchorMax = new Vector2(1f, 0f);
            indRect.pivot = new Vector2(1f, 0f);
            indRect.anchoredPosition = new Vector2(-28f, 14f);
            indRect.sizeDelta = new Vector2(180f, 28f);
            var indText = indGo.GetComponent<Text>();
            indText.font = font;
            indText.fontSize = 18;
            indText.color = new Color32(152, 180, 190, 255);
            indText.alignment = TextAnchor.MiddleRight;
            indText.text = "Klik untuk lanjut ›";
            continueIndicator = indGo;

            // Fade Overlay
            var fadeGo = new GameObject("FadeOverlay", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(canvas.transform, false);
            var fadeRect = (RectTransform)fadeGo.transform;
            fadeRect.anchorMin = Vector2.zero;
            fadeRect.anchorMax = Vector2.one;
            fadeRect.offsetMin = fadeRect.offsetMax = Vector2.zero;
            fadeOverlay = fadeGo.GetComponent<Image>();
            fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            fadeOverlay.raycastTarget = false;
        }

        private void OnDestroy()
        {
            if (videoRenderTexture != null)
            {
                videoRenderTexture.Release();
                Destroy(videoRenderTexture);
            }
        }
    }
}