using System;
using System.Collections;
using NoRainbowAfter.Narrative;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Mengatur alur Chapter 3: arena parkir basemen bawah tanah terbuka, objektif "???",
    /// penghitung waktu mundur samar 2 menit, pengejaran monster bayangan di atas NavMesh,
    /// mekanik lepas cengkeraman QTE (grapple struggle -> gagal memicu Bad Ending),
    /// mekanik pendekatan tenang setelah 2x lepas (Calm Approach -> Good Ending),
    /// serta penyelesaian Hide/Survive (Bad atau Hidden Ending berdasarkan pesan Ella).
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 5 file partial class:
    /// 1. ChapterThreeFlow.cs (konfigurasi, siklus hidup, autostart &amp; transisi masuk arena, TickChase, TriggerEnding)
    /// 2. ChapterThreeFlow.Chase.cs (AI kejaran/patroli NavMesh, stres jarak dekat, audio langkah &amp; bisikan)
    /// 3. ChapterThreeFlow.GrappleAndCalm.cs (grapple struggle QTE A–D, stun dorongan, &amp; pendekatan tenang Calm Approach)
    /// 4. ChapterThreeFlow.Setup.cs (spawn monster, resolusi titik spawn bebas kolisi, &amp; audio detak prosedural)
    /// 5. ChapterThreeFlow.Ui.cs (UI penghitung mundur 2 menit samar, grapple QTE, &amp; calm approach prompt)
    /// </summary>
    public sealed partial class ChapterThreeFlow : MonoBehaviour
    {
        // =========================================================================
        // Konstanta Kecepatan & Konfigurasi SerializeField
        // =========================================================================

        public const float SurvivalDurationSeconds = 120f;
        public const float ApproachTriggerDistance = 1.80f;
        public const float CalmApproachDetectDistance = 9.0f;
        public const float CalmAcceptInteractDistance = 2.65f;
        public const float ChaseSpeed = 2.45f;
        public const float PatrolSpeed = 2.15f;
        public const float StressOnGrapple = 5f;
        public const float ProximityStressRadius = 9f;
        public const float ProximityStressInterval = 4f;
        public const float ProximityStressAmount = 2f;

        [SerializeField] private GameObject monsterVisualPrefab;

        [Header("Monster speed")]
        [SerializeField, Min(0f)] private float chaseSpeed = ChaseSpeed;
        [SerializeField, Min(0f)] private float patrolSpeed = PatrolSpeed;

        [Header("Monster proximity audio")]
        [SerializeField, Min(0.3f)] private float strideLength = 1.15f;
        [SerializeField, Min(0.5f)] private float minAudioDistance = 2.5f;
        [SerializeField, Min(2.0f)] private float maxAudioDistance = 22.0f;
        [SerializeField, Range(0f, 1f)] private float maxFootstepVolume = 1.0f;
        [SerializeField, Range(0f, 1f)] private float maxWhisperVolume = 1.0f;

        [Header("Grapple & struggle settings (A-D)")]
        [SerializeField] private GrappleStruggleSettings grappleSettings = GrappleStruggleSettings.Default;
        [SerializeField, Min(0.5f)] private float escapeStunDuration = 3.0f;

        // =========================================================================
        // Referensi Komponen, State Monster, Audio, Grapple QTE, & UI Timer
        // =========================================================================

        private FirstPersonPlayer player;
        private FirstPersonMotor motor;
        private ChapterDirector director;
        private StressBarometer stressBarometer;
        private EndingPresentationController endingPresenter;

        private ChapterThreeArena arena;
        private GameObject monsterObject;
        private CharacterController monsterController;
        private ShadowPlaceholderVisual monsterVisual;
        private NavMeshPath arenaNavPath;
        private float monsterVerticalVelocity;
        private int patrolIndex;
        private float patrolWaitTimer;

        private Canvas timerCanvas;
        private Text faintTimerLabel;
        private AudioSource chaseAudio;
        private AudioClip chaseClip;
        private AudioSource footstepSource;
        private AudioSource whisperSource;
        private AudioClip stepClip;
        private AudioClip whisperClip;
        private float stepDistanceAccum;
        private bool transitioning;
        private bool chaseStarted;
        private float proximityStressTimer;

        // Grapple QTE bersama & state stun
        private readonly GrappleStruggleController grappleController = new GrappleStruggleController();
        private bool calmHintShown;
        private float monsterStunTimer;

        // Calm Approach Acceptance Prompt UI
        private GameObject calmPromptRoot;
        private Text calmPromptLabel;

        public bool IsActive { get; private set; }
        public bool ChaseStarted => chaseStarted;
        public bool AutoTick { get; set; } = true;
        public float RemainingSeconds { get; private set; } = SurvivalDurationSeconds;
        public StoryEnding ResolvedEnding { get; private set; } = StoryEnding.None;
        public FinalChoice ResolvedChoice { get; private set; } = FinalChoice.None;
        public ChapterThreeArena Arena => arena;
        public Transform MonsterTransform => monsterObject != null ? monsterObject.transform : null;
        public Text FaintTimerLabel => faintTimerLabel;

        public event Action<StoryEnding> EndingResolved;

        // =========================================================================
        // Siklus Hidup, Autostart Scene Chapter 3, & Transisi Masuk Arena
        // =========================================================================

        private void Awake()
        {
            arenaNavPath = new NavMeshPath();
            player = GetComponent<FirstPersonPlayer>();
            motor = GetComponent<FirstPersonMotor>();
            director = GetComponent<ChapterDirector>();
            stressBarometer = GetComponent<StressBarometer>();
            endingPresenter = GetComponent<EndingPresentationController>() ?? gameObject.AddComponent<EndingPresentationController>();
            if (GetComponent<ChapterStressRestart>() == null)
            {
                gameObject.AddComponent<ChapterStressRestart>();
            }

            // Temukan ChapterThreeArena yang sudah diletakkan di scene agar dapat dipakai ulang.
            foreach (var existing in FindObjectsByType<ChapterThreeArena>(FindObjectsInactive.Include))
            {
                if (existing.gameObject.scene != gameObject.scene)
                {
                    continue;
                }
                arena = existing;
                arena.gameObject.SetActive(false);
                break;
            }
        }

        private void Start() => StartCoroutine(AutoStartIfChapterThreeScene());

        private IEnumerator AutoStartIfChapterThreeScene()
        {
            // Tunggu satu frame agar ChapterDirector.Start() selesai memulihkan state & clue lintas scene.
            yield return null;
            if (director != null && director.SceneChapter == 3 && !IsActive)
            {
                BeginChapterThree();
            }
        }

        private void OnEnable()
        {
            if (director == null) director = GetComponent<ChapterDirector>();
            if (director != null)
            {
                director.ChapterThreeTransitionRequested -= OnChapterThreeRequested;
                director.ChapterThreeTransitionRequested += OnChapterThreeRequested;
            }
        }

        private void OnDisable()
        {
            if (director != null)
            {
                director.ChapterThreeTransitionRequested -= OnChapterThreeRequested;
            }
            if (arena != null && arena.EntryDoor != null)
            {
                arena.EntryDoor.EnteredArena -= OnArenaEntered;
            }
            grappleController.End(player, motor, smoothCameraReturn: false, restoredMovementScale: 1f);
        }

        private void OnDestroy()
        {
            if (arena != null && arena.EntryDoor != null)
            {
                arena.EntryDoor.EnteredArena -= OnArenaEntered;
            }
            grappleController.End(player, motor, smoothCameraReturn: false, restoredMovementScale: 1f);
            grappleController.Dispose();
            if (timerCanvas != null) Destroy(timerCanvas.gameObject);
            if (monsterObject != null) Destroy(monsterObject);
            if (arena != null) Destroy(arena.gameObject);
            if (chaseClip != null) Destroy(chaseClip);
        }

        private void OnChapterThreeRequested()
        {
            if (!IsActive && !transitioning)
            {
                StartCoroutine(EnterChapterThreeRoutine());
            }
        }

        private IEnumerator EnterChapterThreeRoutine()
        {
            transitioning = true;
            while (player != null && player.IsTransitionLocked)
            {
                yield return null;
            }

            player?.SetTransitionLocked(true);

            var street = FindAnyObjectByType<ChapterTwoStreet>();
            if (street != null)
            {
                street.Leave();
            }

            yield return null;

            bool entered = BeginChapterThree();
            player?.SetTransitionLocked(false);
            transitioning = false;
            if (!entered)
            {
                Debug.LogError("[NRA] Failed to enter Chapter 3 arena.", this);
            }
        }

        public bool BeginChapterThree()
        {
            if (IsActive)
            {
                return true;
            }
            if (motor == null) motor = GetComponent<FirstPersonMotor>();
            if (player == null) player = GetComponent<FirstPersonPlayer>();
            if (director == null) director = GetComponent<ChapterDirector>();
            if (stressBarometer == null) stressBarometer = GetComponent<StressBarometer>();

            if (arena == null)
            {
                var prefab = Resources.Load<GameObject>("ChapterThreeArena");
                if (prefab == null)
                {
                    Debug.LogError("[NRA] Missing Resources/ChapterThreeArena.prefab.", this);
                    return false;
                }
                arena = Instantiate(prefab).GetComponent<ChapterThreeArena>();
            }

            if (arena == null || !arena.Enter(motor))
            {
                return false;
            }

            director?.EnterChapterThree();

            motor.MovementScale = 1.0f;
            RemainingSeconds = SurvivalDurationSeconds;
            ResolvedEnding = StoryEnding.None;
            ResolvedChoice = FinalChoice.None;
            patrolIndex = 0;
            patrolWaitTimer = 0f;
            stepDistanceAccum = 0f;
            proximityStressTimer = 0f;
            chaseStarted = false;
            calmHintShown = false;
            monsterStunTimer = 0f;

            grappleController.Configure(grappleSettings);
            grappleController.ResetCount();

            SpawnMonster();
            BuildTimerUi();
            IsActive = true;
            RefreshTimerUi();

            if (arena.EntryDoor != null)
            {
                arena.EntryDoor.EnteredArena -= OnArenaEntered;
                arena.EntryDoor.EnteredArena += OnArenaEntered;
                if (faintTimerLabel != null) faintTimerLabel.enabled = false;
                GetComponent<SubtitlePlaceholder>()?.ClearQueuedCues();
                Complete("C3-ARRIVAL-01", "Azril", "Tunggu... kenapa aku bisa di sini? Bukannya tadi aku naik bus?", "c3_arrival_01", 3.6f);
                Complete("C3-ARRIVAL-02", "Azril", "Kenapa semuanya jadi gelap dan sunyi begini...", "c3_arrival_02", 3.2f);
                Complete("C3-CORRIDOR", "Azril", "Lorong apa ini...? Cuma ada satu pintu di depan.", "c3_corridor", 3.6f);
            }
            else
            {
                StartArenaChase();
            }

            return true;
        }

        private void OnArenaEntered()
        {
            if (arena != null && arena.EntryDoor != null)
            {
                arena.EntryDoor.EnteredArena -= OnArenaEntered;
            }
            if (!IsActive || chaseStarted)
            {
                return;
            }
            StartArenaChase();
        }

        private void StartArenaChase()
        {
            chaseStarted = true;
            proximityStressTimer = 0f;
            if (faintTimerLabel != null)
            {
                faintTimerLabel.enabled = true;
                RefreshTimerUi();
            }
            StartChaseAudio();
            GetComponent<SubtitlePlaceholder>()?.ClearQueuedCues();
            Complete("C3-01", "Azril", "Pintunya terkunci... Tempat apa lagi ini?!", "c3_start", 4f);
        }

        // =========================================================================
        // Update Per Frame, Sinkronisasi Pause, & Resolusi Akhir Cerita
        // =========================================================================

        private void Update()
        {
            if (!IsActive || !AutoTick)
            {
                return;
            }
            TickChase(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (!IsActive || ResolvedEnding != StoryEnding.None)
            {
                return;
            }
            grappleController.ApplyCameraMotion(Time.deltaTime, player);
        }

        public void TickChase(float deltaTime)
        {
            if (!IsActive || ResolvedEnding != StoryEnding.None)
            {
                return;
            }

            bool paused = player != null && (player.IsPaused || player.IsTransitionLocked);
            SyncPauseAndAudio(paused);
            if (paused)
            {
                return;
            }

            float dt = Mathf.Clamp(deltaTime, 0f, 0.1f);

            // Selama pemain masih di lorong pembuka (belum membuka & melewati pintu),
            // monster diam menunggu di dalam ruangan dan timer belum dimulai.
            if (!chaseStarted)
            {
                if (monsterVisual != null && motor != null)
                {
                    monsterVisual.TickVisual(ShadowEncounterState.Spawn, dt, 0f, 0f, motor.transform, false);
                    monsterVisual.TickSecondaryMotion(dt);
                }
                return;
            }

            if (grappleController.IsActive)
            {
                UpdateGrappleStruggle(dt);
                return;
            }

            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - dt);
            RefreshTimerUi();

            // Bertahan sampai waktu habis memilih Hide, termasuk saat Azril masih berada di luar lemari.
            if (RemainingSeconds <= 0f)
            {
                if (HidingWardrobe.Occupied != null)
                {
                    HidingWardrobe.Occupied.Release();
                }
                TriggerEnding(FinalChoice.Hide);
                return;
            }

            UpdateMonsterChase(dt);
        }

        private void SyncPauseAndAudio(bool paused)
        {
            arena?.SetAudioPaused(paused);
            if (timerCanvas != null) timerCanvas.enabled = !paused;
            if (chaseAudio != null)
            {
                if (paused && chaseAudio.isPlaying) chaseAudio.Pause();
                else if (!paused && chaseStarted && !chaseAudio.isPlaying) chaseAudio.UnPause();
            }
            if (whisperSource != null && whisperClip != null)
            {
                if (paused && whisperSource.isPlaying) whisperSource.Pause();
                else if (!paused && chaseStarted && !whisperSource.isPlaying) whisperSource.UnPause();
            }
        }

        private void Complete(string id, string speaker, string text, string audio, float duration = 4f)
        {
            if (director == null) director = GetComponent<ChapterDirector>();
            director?.RequestNarrativeCue(new NarrativeCue(speaker, text, duration, audio));
        }

        public StoryEnding TriggerEnding(FinalChoice choice, StoryEnding? overrideEnding = null)
        {
            if (ResolvedEnding != StoryEnding.None)
            {
                return ResolvedEnding;
            }

            EndGrappleState();
            IsActive = false;
            ResolvedChoice = choice;
            ResolvedEnding = overrideEnding ?? EndingResolver.Resolve(choice, director != null ? director.State : null);

            if (chaseAudio != null && chaseAudio.isPlaying) chaseAudio.Stop();
            if (whisperSource != null && whisperSource.isPlaying) whisperSource.Stop();
            if (footstepSource != null && footstepSource.isPlaying) footstepSource.Stop();
            if (timerCanvas != null) timerCanvas.enabled = false;
            arena?.SetAudioPaused(true);

            EndingResolved?.Invoke(ResolvedEnding);
            endingPresenter?.Show(ResolvedEnding);
            return ResolvedEnding;
        }
    }
}
