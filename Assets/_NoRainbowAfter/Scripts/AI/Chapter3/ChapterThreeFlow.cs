using System;
using System.Collections;
using NoRainbowAfter.Narrative;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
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
    /// Dipecah menjadi 2 file partial class:
    /// 1. ChapterThreeFlow.cs (siklus hidup, autostart scene Chapter 3, grapple QTE, calm approach, loop kejaran, NavMesh, ending)
    /// 2. ChapterThreeFlow.Setup.cs (spawn monster bayangan &amp; visual rig, audio detak/langkah/bisikan, UI timer, grapple &amp; calm prompt)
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

        [Header("Grapple & struggle settings")]
        [SerializeField, Min(2f)] private float struggleTimeLimit = 7.5f;
        [SerializeField, Min(0.1f)] private float brutalShakeDuration = 0.75f;
        [SerializeField, Min(0.1f)] private float normalOscillateDuration = 2.25f;
        [SerializeField, Min(0.01f)] private float brutalShakeIntensity = 0.14f;
        [SerializeField, Min(0.005f)] private float normalOscillateIntensity = 0.03f;
        [SerializeField, Min(0.5f)] private float escapeStunDuration = 3.0f;
        [SerializeField, Min(0.5f)] private float beatCursorSpeed = 1.45f;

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
            grappleController.End(motor, 1f);
        }

        private void OnDestroy()
        {
            if (arena != null && arena.EntryDoor != null)
            {
                arena.EntryDoor.EnteredArena -= OnArenaEntered;
            }
            grappleController.End(motor, 1f);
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

            grappleController.Configure(
                struggleTimeLimit,
                brutalShakeDuration,
                normalOscillateDuration,
                brutalShakeIntensity,
                normalOscillateIntensity,
                beatCursorSpeed);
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
                Complete("C3-CORRIDOR", "Azril", "Lorong apa ini...? Cuma ada satu pintu di depan.", "c3_corridor", 4f);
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
            Complete("C3-01", "Azril", "Pintunya terkunci... Tempat apa lagi ini?!", "c3_start", 4f);
        }

        // =========================================================================
        // Update Harian, Pengejaran NavMesh, & Resolusi Akhir Cerita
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
            if (!IsActive || !grappleController.IsActive || ResolvedEnding != StoryEnding.None) return;

            bool paused = player != null && (player.IsPaused || player.IsTransitionLocked);
            if (paused) return;

            grappleController.ApplyCameraMotion();
        }

        public void TickChase(float deltaTime)
        {
            if (!IsActive || ResolvedEnding != StoryEnding.None)
            {
                return;
            }

            bool paused = player != null && (player.IsPaused || player.IsTransitionLocked);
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

        private void BeginGrapple()
        {
            if (calmPromptRoot != null) calmPromptRoot.SetActive(false);

            // Tertangkap monster di Chapter 3 menambah stres sebesar +5%.
            if (stressBarometer == null) stressBarometer = GetComponent<StressBarometer>();
            stressBarometer?.AddStress(StressOnGrapple);

            grappleController.Begin(
                motor,
                Camera.main != null ? Camera.main : GetComponentInChildren<Camera>(),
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

            // Pastikan bisikan monster tetap terdengar jelas saat ketangkap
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
                EndGrappleState();
                TriggerEnding(FinalChoice.Hide, StoryEnding.Bad);
            }
        }

        private void Complete(string id, string speaker, string text, string audio, float duration = 4f)
        {
            if (director == null) director = GetComponent<ChapterDirector>();
            director?.RequestNarrativeCue(new NarrativeCue(speaker, text, duration, audio));
        }

        private void ReleaseFromGrapple()
        {
            EndGrappleState();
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

        private void EndGrappleState()
        {
            grappleController.End(motor, 1.0f);
            if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
        }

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
            Transform lookTransform = Camera.main != null ? Camera.main.transform : motor.transform;
            Vector3 toMonster = monsterObject.transform.position - lookTransform.position;
            toMonster.y = 0f;
            Vector3 lookForward = lookTransform.forward;
            lookForward.y = 0f;

            if (toMonster.sqrMagnitude < 0.001f || lookForward.sqrMagnitude < 0.001f)
                return false;

            float dot = Vector3.Dot(lookForward.normalized, toMonster.normalized);
            return dot >= 0.72f;
        }

        private void UpdateMonsterChase(float dt)
        {
            if (monsterObject == null || monsterController == null || motor == null)
            {
                return;
            }

            if (monsterStunTimer > 0f)
            {
                if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
                monsterStunTimer = Mathf.Max(0f, monsterStunTimer - dt);
                if (monsterVisual != null)
                {
                    monsterVisual.TickVisual(ShadowEncounterState.Pursue, dt, 0f, 0f, motor.transform, false);
                    monsterVisual.TickSecondaryMotion(dt);
                }
                return;
            }

            bool hiding = player != null && player.IsHiding;
            Vector3 monsterPos = monsterObject.transform.position;
            Vector3 playerPos = motor.transform.position;
            float flatDist = Vector3.Distance(
                new Vector3(monsterPos.x, 0f, monsterPos.z),
                new Vector3(playerPos.x, 0f, playerPos.z));

            // Cek mekanik Calm Approach (terbuka setelah 2x ketangkap)
            bool calmApproachActive = !hiding && IsCalmlyFacingMonster(flatDist);

            // Opsi A: Stres naik halus (+2% tiap 4 detik) saat monster berada dekat (< 9m)
            // dan pemain tidak bersembunyi, tidak tenang, dan tidak sedang atur napas.
            if (!hiding && !calmApproachActive && (player == null || !player.IsBreathing) && flatDist < ProximityStressRadius)
            {
                proximityStressTimer += dt;
                while (proximityStressTimer >= ProximityStressInterval)
                {
                    proximityStressTimer -= ProximityStressInterval;
                    if (stressBarometer == null) stressBarometer = GetComponent<StressBarometer>();
                    stressBarometer?.AddStress(ProximityStressAmount);
                }
            }
            else if (hiding || calmApproachActive || flatDist >= ProximityStressRadius)
            {
                proximityStressTimer = Mathf.Max(0f, proximityStressTimer - dt * 0.5f);
            }

            if (!hiding && !calmApproachActive && flatDist <= ApproachTriggerDistance)
            {
                if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
                BeginGrapple();
                return;
            }

            // Monster mengejar Azril. Saat Azril bersembunyi di lemari, monster berpatroli memutari arena.
            Vector3 targetPos = playerPos;
            float speed = chaseSpeed;

            if (hiding)
            {
                if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
                speed = patrolSpeed;
                if (arena != null && arena.PatrolWaypoints != null && arena.PatrolWaypoints.Length > 0)
                {
                    Transform wp = arena.PatrolWaypoints[patrolIndex % arena.PatrolWaypoints.Length];
                    targetPos = wp != null ? wp.position : monsterPos;
                    float wpDist = Vector3.Distance(
                        new Vector3(monsterPos.x, 0f, monsterPos.z),
                        new Vector3(targetPos.x, 0f, targetPos.z));
                    if (wpDist < 1.35f)
                    {
                        patrolWaitTimer += dt;
                        if (patrolWaitTimer >= 1.1f)
                        {
                            patrolWaitTimer = 0f;
                            patrolIndex = (patrolIndex + 1) % arena.PatrolWaypoints.Length;
                        }
                        speed = 0f;
                    }
                }
                else
                {
                    speed = 0f;
                }
            }
            else if (calmApproachActive)
            {
                // Monster melambat seiring langkah tenang Azril, lalu berhenti diam di depan Azril
                if (flatDist <= CalmAcceptInteractDistance)
                {
                    speed = 0f;
                    if (calmPromptRoot != null) calmPromptRoot.SetActive(true);

                    // Tekan [E] untuk berdamai dengan kenyataan -> Good Ending
                    if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    {
                        if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
                        TriggerEnding(FinalChoice.Approach, StoryEnding.Good);
                        return;
                    }
                }
                else
                {
                    if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
                    float slowFactor = Mathf.InverseLerp(CalmAcceptInteractDistance, CalmApproachDetectDistance, flatDist);
                    speed = chaseSpeed * Mathf.Lerp(0.15f, 0.55f, slowFactor);
                }
            }
            else
            {
                if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
            }

            Vector3 moveStep = Vector3.zero;
            if (speed > 0f && dt > 0f)
            {
                Vector3 nextCorner = NavigateOnArena(monsterPos, targetPos);
                Vector3 toTarget = new Vector3(nextCorner.x - monsterPos.x, 0f, nextCorner.z - monsterPos.z);
                if (toTarget.sqrMagnitude > 0.0025f)
                {
                    Vector3 dir = toTarget.normalized;
                    Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
                    monsterObject.transform.rotation = Quaternion.RotateTowards(
                        monsterObject.transform.rotation, desiredRot, 300f * dt);
                    moveStep = dir * speed;
                }
            }
            else if (calmApproachActive)
            {
                // Monster berdiri diam menatap Azril dengan tenang
                Vector3 toPlayer = new Vector3(playerPos.x - monsterPos.x, 0f, playerPos.z - monsterPos.z);
                if (toPlayer.sqrMagnitude > 0.0025f)
                {
                    monsterObject.transform.rotation = Quaternion.RotateTowards(
                        monsterObject.transform.rotation,
                        Quaternion.LookRotation(toPlayer.normalized, Vector3.up),
                        180f * dt);
                }
            }

            if (monsterController.isGrounded && monsterVerticalVelocity < 0f)
            {
                monsterVerticalVelocity = -2f;
            }
            monsterVerticalVelocity += -20f * dt;

            Vector3 beforeMove = monsterObject.transform.position;
            monsterController.Move((moveStep + Vector3.up * monsterVerticalVelocity) * dt);
            Vector3 actualMoved = monsterObject.transform.position - beforeMove;
            actualMoved.y = 0f;

            UpdateProximityAudio(actualMoved.magnitude, dt, calmApproachActive);

            if (monsterVisual != null)
            {
                monsterVisual.TickVisual(
                    ShadowEncounterState.Pursue,
                    dt,
                    Mathf.Clamp01(moveStep.magnitude / Mathf.Max(0.1f, chaseSpeed)),
                    0f,
                    motor.transform,
                    hiding);
                monsterVisual.TickSecondaryMotion(dt);
            }

            if (chaseAudio != null && motor != null)
            {
                if (calmApproachActive)
                {
                    // Detak jantung panik perlahan mereda saat Azril berjalan tenang
                    chaseAudio.volume = Mathf.MoveTowards(chaseAudio.volume, 0.04f, 0.25f * dt);
                    chaseAudio.pitch = Mathf.MoveTowards(chaseAudio.pitch, 0.82f, 0.25f * dt);
                }
                else
                {
                    float d = Vector3.Distance(monsterObject.transform.position, motor.transform.position);
                    float proximity = 1f - Mathf.InverseLerp(2f, 24f, d);
                    chaseAudio.volume = Mathf.Lerp(0.10f, 0.36f, proximity);
                    chaseAudio.pitch = Mathf.Lerp(0.88f, 1.24f, proximity);
                }
            }
        }

        private void UpdateProximityAudio(float movedDistance, float dt, bool calmApproachActive = false)
        {
            if (monsterObject == null || motor == null) return;

            float dist = Vector3.Distance(
                new Vector3(monsterObject.transform.position.x, 0f, monsterObject.transform.position.z),
                new Vector3(motor.transform.position.x, 0f, motor.transform.position.z));
            float proximity = 1f - Mathf.InverseLerp(minAudioDistance, maxAudioDistance, dist);

            if (whisperSource != null && whisperClip != null)
            {
                if (!whisperSource.isPlaying) whisperSource.Play();
                float targetWhisper = calmApproachActive
                    ? Mathf.Lerp(0.05f, 0.30f, proximity)
                    : Mathf.Lerp(0.05f, maxWhisperVolume, proximity);
                whisperSource.volume = Mathf.MoveTowards(whisperSource.volume, targetWhisper, 1.5f * dt);
            }

            if (footstepSource != null && stepClip != null && movedDistance > 0.0005f)
            {
                stepDistanceAccum += movedDistance;
                if (stepDistanceAccum >= strideLength)
                {
                    stepDistanceAccum %= strideLength;
                    footstepSource.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
                    footstepSource.PlayOneShot(stepClip, Mathf.Lerp(0.18f, maxFootstepVolume, proximity));
                }
            }
        }

        private static Vector3 NavigateOnArena(Vector3 from, Vector3 to)
        {
            if (NavMesh.SamplePosition(from, out NavMeshHit hitFrom, 2.5f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(to, out NavMeshHit hitTo, 2.5f, NavMesh.AllAreas))
            {
                var path = new NavMeshPath();
                if (NavMesh.CalculatePath(hitFrom.position, hitTo.position, NavMesh.AllAreas, path) &&
                    path.status != NavMeshPathStatus.PathInvalid)
                {
                    for (int i = 0; i < path.corners.Length; i++)
                    {
                        Vector3 corner = path.corners[i];
                        if (Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(corner.x, 0f, corner.z)) > 0.35f)
                        {
                            return corner;
                        }
                    }
                    return hitTo.position;
                }
            }
            return to;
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