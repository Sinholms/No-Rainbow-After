using System;
using System.Collections;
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
        [Tooltip("Isi jika ingin mengganti video pada baris ini. Kosongkan jika masih memakai video sebelumnya.")]
        public VideoClip videoClip;

        [Tooltip("Isi jika ada efek suara (misal: Suara 1) yang diputar saat baris ini masuk.")]
        public AudioClip soundEffect;

        [Tooltip("Nama pembicara (misal: Azril, Ella). Kosongkan jika narasi tanpa nama.")]
        public string speaker;

        [TextArea(2, 4)]
        public string dialogueText;
    }

    /// <summary>
    /// Mengatur urutan prolog dengan gaya textbox identik SubtitlePlaceholder (klik di mana saja untuk lanjut).
    /// </summary>
    public sealed class PrologueDirector : MonoBehaviour
    {
        [Header("Target Scene Setelah Prolog")]
        [SerializeField] private string nextGameplaySceneName = "MasterGameplay";

        [Header("Pengaturan Timing & Teks")]
        [SerializeField, Min(0.2f)] private float fadeDuration = 1.2f;
        [SerializeField, Min(0.01f)] private float typewriterSpeed = 0.03f;

        [Header("Urutan Adegan & Dialog Prolog")]
        [SerializeField] private PrologueStep[] steps =
        {
            new PrologueStep { speaker = "Azril", dialogueText = "Selamat pagi." },
            new PrologueStep { speaker = "Azril", dialogueText = "Hai." },
            new PrologueStep { speaker = "Ella",  dialogueText = "Selamat pagi." },
            new PrologueStep { speaker = "Ella",  dialogueText = "Apa itu?" },
            new PrologueStep { speaker = "Azril", dialogueText = "Entahlah." }
        };

        private VideoPlayer videoPlayer;
        private RenderTexture videoRenderTexture;
        private AudioSource sfxSource;

        private CanvasGroup fadeOverlay;
        private RawImage videoScreen;
        private GameObject subtitleRoot;
        private Text label;
        private Text continueHintLabel;

        private bool advanceRequested;
        private bool isFinished;

        private void Awake()
        {
            SetupMediaComponents();
            BuildPrologueUi();
        }

        private void Start()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            StartCoroutine(RunPrologueSequence());
        }

        private void Update()
        {
            if (isFinished) return;

            bool clicked = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                           (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) ||
                           (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame);

            if (clicked)
                advanceRequested = true;
        }

        private void OnDestroy()
        {
            if (videoRenderTexture != null)
            {
                videoRenderTexture.Release();
                Destroy(videoRenderTexture);
            }
        }

        private IEnumerator RunPrologueSequence()
        {
            subtitleRoot.SetActive(false);
            fadeOverlay.alpha = 1f;

            if (steps != null && steps.Length > 0 && steps[0].videoClip != null)
                yield return PrepareAndPlayVideo(steps[0].videoClip);

            yield return FadeRoutine(1f, 0f, fadeDuration);

            if (steps != null)
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    PrologueStep step = steps[i];

                    if (i > 0 && step.videoClip != null)
                        yield return PrepareAndPlayVideo(step.videoClip);

                    if (step.soundEffect != null && sfxSource != null)
                        sfxSource.PlayOneShot(step.soundEffect);

                    yield return ShowDialogueStep(step);
                }
            }

            isFinished = true;
            subtitleRoot.SetActive(false);
            yield return FadeRoutine(0f, 1f, fadeDuration);

            if (!string.IsNullOrWhiteSpace(nextGameplaySceneName))
                SceneManager.LoadScene(nextGameplaySceneName);
            else
                Debug.LogWarning("[NRA] Nama scene berikutnya belum diisi pada PrologueDirector.", this);
        }

        private IEnumerator PrepareAndPlayVideo(VideoClip clip)
        {
            if (videoPlayer == null || clip == null) yield break;

            videoPlayer.Stop();
            videoPlayer.clip = clip;
            videoPlayer.Prepare();

            while (!videoPlayer.isPrepared)
                yield return null;

            videoScreen.color = Color.white;
            videoPlayer.Play();
        }

        private IEnumerator ShowDialogueStep(PrologueStep step)
        {
            subtitleRoot.SetActive(true);
            continueHintLabel.enabled = false;

            string speakerPrefix = string.IsNullOrWhiteSpace(step.speaker)
                ? string.Empty
                : step.speaker.Trim() + "\n";
            string fullText = step.dialogueText ?? string.Empty;

            label.text = speakerPrefix;
            advanceRequested = false;

            for (int c = 1; c <= fullText.Length; c++)
            {
                if (advanceRequested)
                {
                    label.text = speakerPrefix + fullText;
                    advanceRequested = false;
                    break;
                }

                label.text = speakerPrefix + fullText.Substring(0, c);
                yield return new WaitForSeconds(typewriterSpeed);
            }

            continueHintLabel.enabled = true;
            advanceRequested = false;
            while (!advanceRequested)
                yield return null;

            advanceRequested = false;
        }

        private IEnumerator FadeRoutine(float fromAlpha, float toAlpha, float duration)
        {
            float elapsed = 0f;
            fadeOverlay.alpha = fromAlpha;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                fadeOverlay.alpha = Mathf.Lerp(fromAlpha, toAlpha, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            fadeOverlay.alpha = toAlpha;
        }

        private void SetupMediaComponents()
        {
            videoRenderTexture = new RenderTexture(1920, 1080, 0);
            videoRenderTexture.Create();

            videoPlayer = gameObject.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = videoRenderTexture;
            videoPlayer.isLooping = true;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }

        private void BuildPrologueUi()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("PrologueCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 1. Layar Video Full-Screen
            var screenGo = new GameObject("VideoScreen", typeof(RectTransform), typeof(RawImage));
            screenGo.transform.SetParent(canvasGo.transform, false);
            var screenRect = (RectTransform)screenGo.transform;
            screenRect.anchorMin = Vector2.zero;
            screenRect.anchorMax = Vector2.one;
            screenRect.offsetMin = Vector2.zero;
            screenRect.offsetMax = Vector2.zero;
            videoScreen = screenGo.GetComponent<RawImage>();
            videoScreen.texture = videoRenderTexture;
            videoScreen.color = Color.black;

            // 2. Subtitle Box (gaya identik dengan SubtitlePlaceholder.cs)
            subtitleRoot = new GameObject("Subtitle", typeof(RectTransform), typeof(Image));
            subtitleRoot.transform.SetParent(canvasGo.transform, false);
            var panelRect = (RectTransform)subtitleRoot.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 36f);
            panelRect.sizeDelta = new Vector2(1420f, 140f);
            var panel = subtitleRoot.GetComponent<Image>();
            panel.color = new Color(0.015f, 0.018f, 0.02f, 0.78f);
            panel.raycastTarget = false;

            var labelObject = new GameObject("Subtitle Text", typeof(RectTransform), typeof(Text), typeof(Outline));
            labelObject.transform.SetParent(subtitleRoot.transform, false);
            var textRect = (RectTransform)labelObject.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(28f, 12f);
            textRect.offsetMax = new Vector2(-28f, -12f);
            label = labelObject.GetComponent<Text>();
            label.font = font;
            label.fontSize = 30;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.color = new Color(0.97f, 0.96f, 0.92f);
            label.raycastTarget = false;

            var outline = labelObject.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            // Indikator tipis klik untuk lanjut di pojok kanan bawah kotak
            var hintGo = new GameObject("ContinueHint", typeof(RectTransform), typeof(Text));
            hintGo.transform.SetParent(subtitleRoot.transform, false);
            var hintRect = (RectTransform)hintGo.transform;
            hintRect.anchorMin = new Vector2(1f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(1f, 0f);
            hintRect.anchoredPosition = new Vector2(-20f, 8f);
            hintRect.sizeDelta = new Vector2(340f, 24f);
            continueHintLabel = hintGo.GetComponent<Text>();
            continueHintLabel.font = font;
            continueHintLabel.fontSize = 16;
            continueHintLabel.fontStyle = FontStyle.Italic;
            continueHintLabel.alignment = TextAnchor.MiddleRight;
            continueHintLabel.color = new Color(0.85f, 0.84f, 0.80f, 0.65f);
            continueHintLabel.raycastTarget = false;
            continueHintLabel.text = "Klik untuk lanjut >>";

            // 3. Layer Hitam untuk Fade In / Fade Out
            var fadeGo = new GameObject("FadeOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            fadeGo.transform.SetParent(canvasGo.transform, false);
            var fadeRect = (RectTransform)fadeGo.transform;
            fadeRect.anchorMin = Vector2.zero;
            fadeRect.anchorMax = Vector2.one;
            fadeRect.offsetMin = Vector2.zero;
            fadeRect.offsetMax = Vector2.zero;
            fadeGo.GetComponent<Image>().color = Color.black;
            fadeOverlay = fadeGo.GetComponent<CanvasGroup>();
            fadeOverlay.blocksRaycasts = false;
        }
    }
}