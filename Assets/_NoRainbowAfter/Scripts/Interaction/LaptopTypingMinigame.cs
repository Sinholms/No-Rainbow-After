using System;
using System.Collections.Generic;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NoRainbowAfter.Interaction
{
    /// <summary>
    /// Minigame mengetik gaya Monkeytype pada laptop di meja belajar Azril (INT_LAPTOP).
    /// Dipakai di Chapter 1 ("Kerjakan Tugas" 5 kalimat) maupun Chapter 2 ("Kerjakan esai" 3 bagian).
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 4 file partial class:
    /// 1. LaptopTypingMinigame.cs (konfigurasi, state sesi, siklus buka/tutup, loop waktu, &amp; hook keyboard)
    /// 2. LaptopTypingMinigame.Evaluation.cs (bank kalimat, penilaian karakter, pengiriman bagian, &amp; flag objektif)
    /// 3. LaptopTypingMinigame.Ui.cs (kanvas UI, Rich Text pewarnaan per karakter, bilah timer)
    /// 4. LaptopTypingMinigame.Audio.cs (sintesis klik keyboard mekanikal &amp; suara kirim/salah)
    /// </summary>
    public sealed partial class LaptopTypingMinigame : MonoBehaviour, IInteractable
    {
        // =========================================================================
        // Konstanta Aturan & Batas Penalti Stres
        // =========================================================================

        public const float SentenceTimeLimit = 60f;
        public const float MinSentenceTimeLimit = 30f;
        public const int RequiredSentencesForObjective = 5;
        public const float TypoStressPenalty = 2f;
        public const float IncompleteSubmitStressPenalty = 10f;
        public const float TimeoutStressPenalty = 15f;

        private const float EssaySectionSeconds = 45f;

        // =========================================================================
        // Referensi Scene, Komponen UI, Audio, & State Pengetikan
        // =========================================================================

        private PlayerInteractor activeInteractor;
        private FirstPersonPlayer player;
        private StressBarometer stressBarometer;

        private Canvas overlayCanvas;
        private GameObject panelRoot;
        private Text headerLabel;
        private Text timerLabel;
        private RectTransform timerFill;
        private Text targetDisplay;
        private Text typedDisplay;
        private Text feedbackLabel;
        private Text exitHintLabel;

        private int sentenceIndex;
        private int openedFrame = -1;
        private string[] essaySections;

        private AudioSource typingSource;
        private AudioClip typingClip;
        private AudioClip submitClip;
        private AudioClip errorClip;

        public string StableId => "INT_LAPTOP";
        public string DisplayName => "Laptop Azril";
        public string Prompt => IsEssayComplete ? null : IsEssay ? "Kerjakan esai" : "Kerjakan Tugas";

        public bool IsActive { get; private set; }
        public string TargetSentence { get; private set; } = string.Empty;
        public string CurrentInput { get; private set; } = string.Empty;
        public float CurrentSentenceTimeLimit { get; private set; } = SentenceTimeLimit;
        public float RemainingTime { get; private set; } = SentenceTimeLimit;
        public int CompletedSentences { get; private set; }
        public int SubmittedAttempts { get; private set; }
        public int JudgedEssaySections { get; private set; }
        public bool IsEssayComplete => IsEssay && JudgedEssaySections == essaySections.Length;

        private bool IsEssay => essaySections != null;
        private int RequiredSentences => essaySections?.Length ?? RequiredSentencesForObjective;

        public event Action<bool> SessionStateChanged;
        public event Action<bool> SentenceSubmitted;
        public event Action<int> EssayFinished;

        // =========================================================================
        // Konfigurasi Mode Esai (Chapter 2) & Siklus Hidup
        // =========================================================================

        public void ConfigureEssay(IReadOnlyList<string> sections)
        {
            if (IsActive || sections == null || sections.Count == 0)
            {
                return;
            }
            essaySections = new string[sections.Count];
            for (int i = 0; i < sections.Count; i++)
            {
                essaySections[i] = sections[i];
            }
            ResetEssay();
        }

        public void ResetEssay()
        {
            if (!IsEssay || IsActive)
            {
                return;
            }
            JudgedEssaySections = 0;
            CompletedSentences = 0;
            SubmittedAttempts = 0;
            LoadNextSentence();
        }

        public void SkipEssay()
        {
            if (!IsEssay || IsEssayComplete)
            {
                return;
            }
            if (IsActive)
            {
                CloseLaptop();
            }
            CompletedSentences = Mathf.Max(1, CompletedSentences);
            JudgedEssaySections = essaySections.Length;
        }

        private void Awake() => BuildUi();

        private void OnDisable()
        {
            UnhookTextInput();
            if (IsActive)
            {
                CloseLaptop();
            }
        }

        private void OnDestroy()
        {
            UnhookTextInput();
            if (overlayCanvas != null) Destroy(overlayCanvas.gameObject);
            if (typingClip != null) Destroy(typingClip);
            if (submitClip != null) Destroy(submitClip);
            if (errorClip != null) Destroy(errorClip);
        }

        // =========================================================================
        // Interaksi, Buka/Tutup Sesi Laptop, & Loop Input Karakter
        // =========================================================================

        public void SetFocused(bool focused) { }

        public void Interact(PlayerInteractor interactor)
        {
            if (interactor == null || IsActive || IsEssayComplete)
            {
                return;
            }
            activeInteractor = interactor;
            player = interactor.GetComponent<FirstPersonPlayer>();
            stressBarometer = interactor.GetComponent<StressBarometer>();
            if (stressBarometer == null && player != null)
            {
                stressBarometer = player.GetComponent<StressBarometer>();
            }
            OpenLaptop();
        }

        // Membuka sesi mengetik dan mengalihkan kendali pemain ke laptop.
        public void OpenLaptop()
        {
            if (IsActive || IsEssayComplete)
            {
                return;
            }
            BuildUi();
            if (!IsEssay && CompletedSentences >= RequiredSentencesForObjective)
            {
                CompletedSentences = 0;
            }

            IsActive = true;
            openedFrame = Time.frameCount;
            if (player != null)
            {
                player.SetUsingLaptop(true);
                player.BreatheRequested -= OnTabCloseRequested;
                player.BreatheRequested += OnTabCloseRequested;
            }

            PrepareTypingSound();
            if (!IsEssay)
            {
                LoadNextSentence();
            }
            HookTextInput();

            if (feedbackLabel != null)
            {
                feedbackLabel.text = IsEssay
                    ? "Ketik bagian esai. Tekan [ENTER] untuk kirim."
                    : "Ketik bagian tugas. Tekan [ENTER] untuk kirim.";
            }
            RefreshUi();
            SessionStateChanged?.Invoke(true);
        }

        public void CloseLaptop()
        {
            if (!IsActive)
            {
                return;
            }
            IsActive = false;
            if (player != null)
            {
                player.BreatheRequested -= OnTabCloseRequested;
            }
            UnhookTextInput();
            if (typingSource != null) typingSource.Stop();
            if (panelRoot != null) panelRoot.SetActive(false);
            if (overlayCanvas != null) overlayCanvas.enabled = false;
            player?.SetUsingLaptop(false);
            SessionStateChanged?.Invoke(false);
        }

        private void OnTabCloseRequested()
        {
            if (IsActive && Time.frameCount != openedFrame)
            {
                CloseLaptop();
            }
        }

        private void Update()
        {
            if (!IsActive)
            {
                return;
            }
            if (player != null && player.IsPaused)
            {
                if (overlayCanvas != null) overlayCanvas.enabled = false;
                if (typingSource != null && typingSource.isPlaying) typingSource.Stop();
                return;
            }
            if (overlayCanvas != null && !overlayCanvas.enabled)
            {
                overlayCanvas.enabled = true;
            }

            bool enterPressed = false;
            bool tabPressed = false;
            var kb = Keyboard.current;
            if (kb != null && Time.frameCount != openedFrame)
            {
                enterPressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                tabPressed = kb.tabKey.wasPressedThisFrame;
            }

            Tick(Time.unscaledDeltaTime, enterPressed, tabPressed);
        }

        public void Tick(float deltaTime, bool enterPressed, bool tabPressed = false)
        {
            if (!IsActive)
            {
                return;
            }
            if (tabPressed)
            {
                CloseLaptop();
                return;
            }

            float dt = Mathf.Max(0f, deltaTime);
            RemainingTime -= dt;
            if (RemainingTime <= 0f)
            {
                SubmitInput(fromTimeout: true);
                return;
            }

            if (enterPressed)
            {
                SubmitInput(fromTimeout: false);
                if (!IsActive)
                {
                    return;
                }
            }

            RefreshUi();
        }

        private void OnTextInput(char ch)
        {
            if (!IsActive || (player != null && player.IsPaused))
            {
                return;
            }
            ProcessTypedCharacter(ch);
        }

        private void HookTextInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                kb.onTextInput -= OnTextInput;
                kb.onTextInput += OnTextInput;
            }
        }

        private void UnhookTextInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                kb.onTextInput -= OnTextInput;
            }
        }
    }
}
