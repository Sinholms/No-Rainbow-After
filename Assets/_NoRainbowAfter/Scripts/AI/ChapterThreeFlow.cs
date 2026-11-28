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
    /// Orchestrates Chapter 3: wide open underground basement parking arena, ??? objective,
    /// faint 2-minute countdown timer, Shadow monster pursuit, grapple QTE escape (fail -> Bad Ending),
    /// calm approach acceptance mechanic (unlocked after 2 grapples -> Good Ending), and Hide/Survive endings.
    /// </summary>
    public sealed class ChapterThreeFlow : MonoBehaviour
    {
        public const float SurvivalDurationSeconds = 120f;
        public const float ApproachTriggerDistance = 1.80f;
        public const float CalmApproachDetectDistance = 9.0f;
        public const float CalmAcceptInteractDistance = 2.65f;
        public const float ChaseSpeed = 2.45f;
        public const float PatrolSpeed = 2.15f;

        private const float BeatTrackWidth = 460f;
        private const float SweetSpotMin = 0.33f;
        private const float SweetSpotMax = 0.67f;

        private static readonly (string id, string text, string audio)[] AzrilStruggleCues =
        {
            ("C3-GRAPPLE-01", "Agh!! Lepaskan aku!", "c3_grapple_01"),
            ("C3-GRAPPLE-02", "Apa yang kau mau dariku, hah?!", "c3_grapple_02"),
            ("C3-GRAPPLE-03", "Berhenti mengejarku!", "c3_grapple_03")
        };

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
        [SerializeField, Min(0.5f)] private float escapeStunDuration = 3.2f;
        [SerializeField, Min(0.5f)] private float beatCursorSpeed = 1.45f;

        private FirstPersonPlayer player;
        private FirstPersonMotor motor;
        private ChapterDirector director;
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

        // Grapple & camera shake state
        private bool isGrappled;
        private int grappleCount;
        private bool calmHintShown;
        private float grappleElapsed;
        private float struggleTimeRemaining;
        private float struggleProgress;
        private float feedbackFlashTimer;
        private float monsterStunTimer;
        private int lastTriggeredCycleIndex = -1;
        private Transform shakeCamera;
        private Vector3 cachedCamLocalPos;
        private Quaternion cachedCamLocalRot;
        private bool hasCachedCamTransform;

        // Grapple Struggle & Rhythm Guide UI
        private GameObject grappleUiRoot;
        private Image struggleFillBar;
        private RectTransform beatCursorRect;
        private Text grapplePromptLabel;
        private Text grappleFeedbackLabel;
        private Text grappleTimerLabel;

        // Calm Approach Acceptance Prompt UI
        private GameObject calmPromptRoot;
        private Text calmPromptLabel;

        public bool IsActive { get; private set; }
        public bool AutoTick { get; set; } = true;
        public float RemainingSeconds { get; private set; } = SurvivalDurationSeconds;
        public StoryEnding ResolvedEnding { get; private set; } = StoryEnding.None;
        public FinalChoice ResolvedChoice { get; private set; } = FinalChoice.None;
        public ChapterThreeArena Arena => arena;
        public Transform MonsterTransform => monsterObject != null ? monsterObject.transform : null;
        public Text FaintTimerLabel => faintTimerLabel;

        public event Action<StoryEnding> EndingResolved;

        private void Awake()
        {
            player = GetComponent<FirstPersonPlayer>();
            motor = GetComponent<FirstPersonMotor>();
            director = GetComponent<ChapterDirector>();
            endingPresenter = GetComponent<EndingPresentationController>() ?? gameObject.AddComponent<EndingPresentationController>();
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
                director.ChapterThreeTransitionRequested -= OnChapterThreeRequested;
            RestoreCameraTransform();
        }

        private void OnDestroy()
        {
            RestoreCameraTransform();
            if (timerCanvas != null) Destroy(timerCanvas.gameObject);
            if (monsterObject != null) Destroy(monsterObject);
            if (arena != null) Destroy(arena.gameObject);
            if (chaseClip != null) Destroy(chaseClip);
        }

        private void OnChapterThreeRequested()
        {
            if (!IsActive && !transitioning)
                StartCoroutine(EnterChapterThreeRoutine());
        }

        private IEnumerator EnterChapterThreeRoutine()
        {
            transitioning = true;
            while (player != null && player.IsTransitionLocked)
                yield return null;

            player?.SetTransitionLocked(true);

            var street = FindAnyObjectByType<ChapterTwoStreet>();
            if (street != null) street.Leave();

            yield return null;

            bool entered = BeginChapterThree();
            player?.SetTransitionLocked(false);
            transitioning = false;
            if (!entered)
                Debug.LogError("[NRA] Failed to enter Chapter 3 arena.", this);
        }

        public bool BeginChapterThree()
        {
            if (IsActive) return true;
            if (motor == null) motor = GetComponent<FirstPersonMotor>();
            if (player == null) player = GetComponent<FirstPersonPlayer>();
            if (director == null) director = GetComponent<ChapterDirector>();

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

            if (arena == null || !arena.Enter(motor)) return false;

            director?.EnterChapterThree();

            motor.MovementScale = 1.0f;
            RemainingSeconds = SurvivalDurationSeconds;
            ResolvedEnding = StoryEnding.None;
            ResolvedChoice = FinalChoice.None;
            patrolIndex = 0;
            patrolWaitTimer = 0f;
            stepDistanceAccum = 0f;
            isGrappled = false;
            grappleCount = 0;
            calmHintShown = false;
            monsterStunTimer = 0f;
            lastTriggeredCycleIndex = -1;

            SpawnMonster();
            BuildTimerUi();
            StartChaseAudio();
            IsActive = true;
            RefreshTimerUi();

            Complete("C3-01", "Azril", "Tempat apa ini...? Aku harus bertahan.", "c3_start");

            return true;
        }

        private void Update()
        {
            if (!IsActive || !AutoTick) return;
            TickChase(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (!IsActive || !isGrappled || ResolvedEnding != StoryEnding.None) return;

            bool paused = player != null && (player.IsPaused || player.IsTransitionLocked);
            if (paused) return;

            ApplyGrappleCameraMotion();
        }

        public void TickChase(float deltaTime)
        {
            if (!IsActive || ResolvedEnding != StoryEnding.None) return;

            bool paused = player != null && (player.IsPaused || player.IsTransitionLocked);
            arena?.SetAudioPaused(paused);
            if (timerCanvas != null) timerCanvas.enabled = !paused;
            if (chaseAudio != null)
            {
                if (paused && chaseAudio.isPlaying) chaseAudio.Pause();
                else if (!paused && !chaseAudio.isPlaying) chaseAudio.UnPause();
            }
            if (whisperSource != null && whisperClip != null)
            {
                if (paused && whisperSource.isPlaying) whisperSource.Pause();
                else if (!paused && !whisperSource.isPlaying) whisperSource.UnPause();
            }
            if (paused) return;

            float dt = Mathf.Clamp(deltaTime, 0f, 0.1f);

            if (isGrappled)
            {
                UpdateGrappleStruggle(dt);
                return;
            }

            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - dt);
            RefreshTimerUi();

            if (RemainingSeconds <= 0f)
            {
                if (HidingWardrobe.Occupied != null)
                    HidingWardrobe.Occupied.Release();
                TriggerEnding(FinalChoice.Hide);
                return;
            }

            UpdateMonsterChase(dt);
        }

        private void BeginGrapple()
        {
            isGrappled = true;
            grappleCount++;
            grappleElapsed = 0f;
            struggleTimeRemaining = struggleTimeLimit;
            struggleProgress = 0.22f;
            feedbackFlashTimer = 0f;
            lastTriggeredCycleIndex = -1;

            if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
            if (motor != null) motor.MovementScale = 0f;

            var cam = Camera.main != null ? Camera.main : GetComponentInChildren<Camera>();
            if (cam != null)
            {
                shakeCamera = cam.transform;
                cachedCamLocalPos = shakeCamera.localPosition;
                cachedCamLocalRot = shakeCamera.localRotation;
                hasCachedCamTransform = true;
            }

            if (grappleUiRoot != null) grappleUiRoot.SetActive(true);
            if (grappleFeedbackLabel != null) grappleFeedbackLabel.text = "";

            SyncDialogueWithBrutalCycle();
            UpdateGrappleUi();
        }

        private void UpdateGrappleStruggle(float dt)
        {
            grappleElapsed += dt;
            struggleTimeRemaining = Mathf.Max(0f, struggleTimeRemaining - dt);

            // Bar terus menyusut pelan untuk menjaga tension
            struggleProgress = Mathf.Max(0f, struggleProgress - 0.14f * dt);

            // Hanya memicu monolog baru saat memasuki fase shake brutal pada tiap siklus
            SyncDialogueWithBrutalCycle();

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

            // Posisi jarum irama bolak-balik (0..1)
            float beatNormalized = Mathf.PingPong(grappleElapsed * beatCursorSpeed, 1f);

            // Baca tombol Space menggunakan Unity Input System baru
            bool spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            if (spacePressed)
            {
                bool isSweetSpot = beatNormalized >= SweetSpotMin && beatNormalized <= SweetSpotMax;
                float gain = isSweetSpot ? 0.18f : 0.05f;
                struggleProgress = Mathf.Min(1f, struggleProgress + gain);
                feedbackFlashTimer = 0.45f;

                if (struggleFillBar != null)
                    struggleFillBar.color = isSweetSpot
                        ? new Color(1f, 0.32f, 0.32f, 1f)
                        : new Color(0.38f, 0.10f, 0.10f, 0.95f);

                if (grappleFeedbackLabel != null)
                {
                    grappleFeedbackLabel.text = isSweetSpot ? "PAS! TERUSKAN!" : "MELESET! IKUTI GARIS!";
                    grappleFeedbackLabel.color = isSweetSpot
                        ? new Color(1f, 0.36f, 0.36f, 1f)
                        : new Color(0.75f, 0.75f, 0.78f, 1f);
                }
            }
            else
            {
                if (struggleFillBar != null)
                    struggleFillBar.color = Color.Lerp(
                        struggleFillBar.color,
                        new Color(0.86f, 0.22f, 0.22f, 0.95f),
                        10f * dt);

                if (feedbackFlashTimer > 0f)
                {
                    feedbackFlashTimer -= dt;
                    if (feedbackFlashTimer <= 0f && grappleFeedbackLabel != null)
                        grappleFeedbackLabel.text = "";
                }
            }

            UpdateGrappleUi(beatNormalized);

            // Berhasil melepaskan diri
            if (struggleProgress >= 1f)
            {
                ReleaseFromGrapple();
                return;
            }

            // Gagal lepas sebelum waktu habis -> langsung Bad Ending
            if (struggleTimeRemaining <= 0f)
            {
                EndGrappleState();
                TriggerEnding(FinalChoice.Hide, StoryEnding.Bad);
            }
        }

        private void GetCycleTiming(float elapsed, out int cycleIndex, out float cyclePos, out float brutalDur, out float oscDur)
        {
            float[] brutals = { 0.75f, 0.65f, 0.55f };
            float[] oscs = { 2.25f, 1.75f, 1.25f };

            float t = elapsed;
            for (int i = 0; i < brutals.Length; i++)
            {
                float len = brutals[i] + oscs[i];
                if (t < len || i == brutals.Length - 1)
                {
                    cycleIndex = i;
                    cyclePos = (i == brutals.Length - 1) ? (t % len) : t;
                    brutalDur = brutals[i];
                    oscDur = oscs[i];
                    return;
                }
                t -= len;
            }

            cycleIndex = 0;
            cyclePos = 0f;
            brutalDur = brutalShakeDuration;
            oscDur = normalOscillateDuration;
        }

        private void SyncDialogueWithBrutalCycle()
        {
            GetCycleTiming(grappleElapsed, out int cycleIndex, out float cyclePos, out float brutalDur, out float oscDur);
            bool isBrutalPhase = cyclePos < brutalDur;

            if (isBrutalPhase && cycleIndex > lastTriggeredCycleIndex && cycleIndex < AzrilStruggleCues.Length)
            {
                lastTriggeredCycleIndex = cycleIndex;
                var cue = AzrilStruggleCues[cycleIndex];
                float displayDuration = Mathf.Max(1.4f, (brutalDur + oscDur) - 0.25f);
                Complete(cue.id, "Azril", cue.text, cue.audio, displayDuration);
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

            // Dorong monster mundur agar Azril punya ruang untuk kabur
            if (monsterObject != null && monsterController != null && motor != null)
            {
                Vector3 pushDir = monsterObject.transform.position - motor.transform.position;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.001f) pushDir = -motor.transform.forward;
                monsterController.Move(pushDir.normalized * 2.4f);
            }

            // Setelah berhasil lepas 2 kali, Azril sadar cara menghadapinya tanpa panik
            if (grappleCount >= 2 && !calmHintShown)
            {
                calmHintShown = true;
                Complete(
                    "C3-CALM-HINT",
                    "Azril",
                    "Dia hanya mengamuk saat aku lari dan panik... Aku harus berhenti berlari dan menatapnya dengan tenang.",
                    "c3_calm_hint",
                    4.5f);
            }
        }

        private void EndGrappleState()
        {
            isGrappled = false;
            if (motor != null) motor.MovementScale = 1.0f;
            if (grappleUiRoot != null) grappleUiRoot.SetActive(false);
            if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
            RestoreCameraTransform();
        }

        private void ApplyGrappleCameraMotion()
        {
            if (shakeCamera == null) return;

            GetCycleTiming(grappleElapsed, out _, out float cyclePos, out float brutalDur, out _);
            bool isBrutalPhase = cyclePos < brutalDur;

            if (isBrutalPhase)
            {
                const float freq = 48f;
                const float rotAmp = 6.5f;
                float nx = (Mathf.PerlinNoise(grappleElapsed * freq, 1.3f) - 0.5f) * 2f;
                float ny = (Mathf.PerlinNoise(4.7f, grappleElapsed * freq) - 0.5f) * 2f;
                float nz = (Mathf.PerlinNoise(grappleElapsed * freq, 9.1f) - 0.5f) * 2f;

                shakeCamera.localPosition = cachedCamLocalPos + new Vector3(nx, ny, nz * 0.4f) * brutalShakeIntensity;
                shakeCamera.localRotation = cachedCamLocalRot * Quaternion.Euler(ny * rotAmp * 0.6f, nx * rotAmp * 0.6f, nz * rotAmp);
            }
            else
            {
                float oscTime = cyclePos - brutalDur;
                float swayX = Mathf.Sin(oscTime * 4.2f) * normalOscillateIntensity;
                float swayY = Mathf.Cos(oscTime * 6.4f) * (normalOscillateIntensity * 0.65f);
                float rollZ = Mathf.Sin(oscTime * 3.8f) * 1.6f;
                float pitchX = Mathf.Cos(oscTime * 5.2f) * 1.1f;

                shakeCamera.localPosition = cachedCamLocalPos + new Vector3(swayX, swayY, 0f);
                shakeCamera.localRotation = cachedCamLocalRot * Quaternion.Euler(pitchX, swayX * 18f, rollZ);
            }
        }

        private void RestoreCameraTransform()
        {
            if (shakeCamera != null && hasCachedCamTransform)
            {
                shakeCamera.localPosition = cachedCamLocalPos;
                shakeCamera.localRotation = cachedCamLocalRot;
            }
            hasCachedCamTransform = false;
        }

        private void UpdateGrappleUi(float beatNormalized = 0.5f)
        {
            if (struggleFillBar != null)
                struggleFillBar.fillAmount = Mathf.Clamp01(struggleProgress);

            if (grappleTimerLabel != null)
                grappleTimerLabel.text = $"{struggleTimeRemaining:0.0}s";

            if (beatCursorRect != null)
            {
                float usableWidth = BeatTrackWidth - 14f;
                float xPos = (beatNormalized - 0.5f) * usableWidth;
                beatCursorRect.anchoredPosition = new Vector2(xPos, 0f);
            }
        }

        private bool IsCalmlyFacingMonster(float flatDist)
        {
            if (grappleCount < 2 || flatDist > CalmApproachDetectDistance || motor == null || monsterObject == null)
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
            if (monsterObject == null || monsterController == null || motor == null) return;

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

            if (!hiding && !calmApproachActive && flatDist <= ApproachTriggerDistance)
            {
                if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
                BeginGrapple();
                return;
            }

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
                monsterVerticalVelocity = -2f;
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
                            return corner;
                    }
                    return hitTo.position;
                }
            }
            return to;
        }

        public StoryEnding TriggerEnding(FinalChoice choice, StoryEnding? overrideEnding = null)
        {
            if (ResolvedEnding != StoryEnding.None) return ResolvedEnding;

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

        private void SpawnMonster()
        {
            if (monsterObject != null) Destroy(monsterObject);

            Vector3 spawnPos = arena.MonsterSpawn != null
                ? arena.MonsterSpawn.position
                : arena.transform.position + new Vector3(0f, 0.12f, 19.5f);
            Quaternion spawnRot = arena.MonsterSpawn != null
                ? arena.MonsterSpawn.rotation
                : Quaternion.Euler(0f, 180f, 0f);

            monsterObject = new GameObject("C3_ShadowMonster", typeof(CharacterController));
            monsterObject.transform.SetPositionAndRotation(spawnPos, spawnRot);
            monsterController = monsterObject.GetComponent<CharacterController>();
            monsterController.radius = 0.34f;
            monsterController.height = 2.0f;
            monsterController.center = new Vector3(0f, 1.0f, 0f);

            Transform visualWrapper = null;
            var existingController = FindAnyObjectByType<ShadowEncounterController>(FindObjectsInactive.Include);
            if (existingController != null && existingController.transform.childCount > 0)
            {
                var cloned = Instantiate(existingController.transform.GetChild(0).gameObject, monsterObject.transform);
                cloned.SetActive(true);
                visualWrapper = cloned.transform;
            }
            else
            {
                var motionPrefab = Resources.Load<GameObject>("C1ShadowMotion");
                if (motionPrefab != null)
                {
                    var cloned = Instantiate(motionPrefab, monsterObject.transform);
                    visualWrapper = cloned.transform;
                }
            }

            if (visualWrapper != null)
            {
                monsterVisual = monsterObject.AddComponent<ShadowPlaceholderVisual>();
                monsterVisual.Configure(visualWrapper, null);
                monsterVisual.SetVisible(true);
                monsterVisual.ResetPostureImmediate();
            }
        }

        private void StartChaseAudio()
        {
            if (chaseAudio == null)
            {
                chaseAudio = gameObject.AddComponent<AudioSource>();
                chaseAudio.playOnAwake = false;
                chaseAudio.loop = true;
                chaseAudio.spatialBlend = 0f;
                chaseAudio.volume = 0.14f;

                const int rate = 22050;
                const float dur = 0.85f;
                int count = Mathf.RoundToInt(rate * dur);
                var data = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / rate;
                    float beat1 = Mathf.Exp(-Mathf.Pow((t - 0.12f) / 0.04f, 2f)) * Mathf.Sin(2f * Mathf.PI * 50f * t);
                    float beat2 = Mathf.Exp(-Mathf.Pow((t - 0.30f) / 0.05f, 2f)) * Mathf.Sin(2f * Mathf.PI * 44f * t) * 0.72f;
                    data[i] = Mathf.Clamp((beat1 + beat2) * 0.85f, -1f, 1f);
                }
                chaseClip = AudioClip.Create("Chapter3ChasePulse", count, 1, rate, false);
                chaseClip.SetData(data, 0);
                chaseAudio.clip = chaseClip;
            }
            if (!chaseAudio.isPlaying) chaseAudio.Play();

            if (footstepSource == null)
            {
                footstepSource = gameObject.AddComponent<AudioSource>();
                footstepSource.playOnAwake = false;
                footstepSource.loop = false;
                stepClip = Resources.Load<AudioClip>("Audio/step");
            }

            if (whisperSource == null)
            {
                whisperSource = gameObject.AddComponent<AudioSource>();
                whisperSource.playOnAwake = false;
                whisperSource.loop = true;
                whisperSource.spatialBlend = 0f;
                whisperSource.priority = 32;
                whisperClip = Resources.Load<AudioClip>("Audio/waswes");
                if (whisperClip != null) whisperSource.clip = whisperClip;
            }
            if (whisperClip != null && !whisperSource.isPlaying)
                whisperSource.Play();
        }

        private void BuildTimerUi()
        {
            if (timerCanvas != null)
            {
                timerCanvas.enabled = true;
                return;
            }

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var go = new GameObject("ChapterThreeTimerUI", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            timerCanvas = go.GetComponent<Canvas>();
            timerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            timerCanvas.sortingOrder = 14;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var labelGo = new GameObject("FaintCountdown", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)labelGo.transform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -26f);
            rect.sizeDelta = new Vector2(220f, 44f);

            faintTimerLabel = labelGo.GetComponent<Text>();
            faintTimerLabel.font = font;
            faintTimerLabel.fontSize = 24;
            faintTimerLabel.alignment = TextAnchor.MiddleCenter;
            faintTimerLabel.color = new Color(0.68f, 0.76f, 0.76f, 0.36f);
            faintTimerLabel.raycastTarget = false;

            BuildGrappleUi(go.transform, font);
            BuildCalmPromptUi(go.transform, font);
        }

        private void BuildGrappleUi(Transform parent, Font font)
        {
            grappleUiRoot = new GameObject("GrappleStruggleUI", typeof(RectTransform));
            grappleUiRoot.transform.SetParent(parent, false);
            var rootRect = (RectTransform)grappleUiRoot.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            // 1. Rhythm Beat Track (Panduan visual irama Space)
            var beatTrackGo = new GameObject("RhythmBeatTrack", typeof(RectTransform), typeof(Image));
            beatTrackGo.transform.SetParent(grappleUiRoot.transform, false);
            var beatTrackRect = (RectTransform)beatTrackGo.transform;
            beatTrackRect.anchorMin = new Vector2(0.5f, 0.48f);
            beatTrackRect.anchorMax = new Vector2(0.5f, 0.48f);
            beatTrackRect.pivot = new Vector2(0.5f, 0.5f);
            beatTrackRect.sizeDelta = new Vector2(BeatTrackWidth, 16f);
            beatTrackGo.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.11f, 0.90f);

            // Zona Merah (Sweet Spot di tengah track: 33% - 67%)
            var sweetZoneGo = new GameObject("SweetSpotZone", typeof(RectTransform), typeof(Image));
            sweetZoneGo.transform.SetParent(beatTrackGo.transform, false);
            var sweetZoneRect = (RectTransform)sweetZoneGo.transform;
            sweetZoneRect.anchorMin = new Vector2(SweetSpotMin, 0f);
            sweetZoneRect.anchorMax = new Vector2(SweetSpotMax, 1f);
            sweetZoneRect.offsetMin = new Vector2(0f, 2f);
            sweetZoneRect.offsetMax = new Vector2(0f, -2f);
            sweetZoneGo.GetComponent<Image>().color = new Color(0.90f, 0.16f, 0.16f, 0.88f);

            // Jarum putih yang bergerak bolak-balik
            var cursorGo = new GameObject("BeatCursor", typeof(RectTransform), typeof(Image));
            cursorGo.transform.SetParent(beatTrackGo.transform, false);
            beatCursorRect = (RectTransform)cursorGo.transform;
            beatCursorRect.anchorMin = new Vector2(0.5f, 0.5f);
            beatCursorRect.anchorMax = new Vector2(0.5f, 0.5f);
            beatCursorRect.pivot = new Vector2(0.5f, 0.5f);
            beatCursorRect.sizeDelta = new Vector2(8f, 24f);
            cursorGo.GetComponent<Image>().color = Color.white;

            // 2. Struggle Progress Bar (Bar merah utama)
            var barBgGo = new GameObject("StruggleBarBG", typeof(RectTransform), typeof(Image));
            barBgGo.transform.SetParent(grappleUiRoot.transform, false);
            var barBgRect = (RectTransform)barBgGo.transform;
            barBgRect.anchorMin = new Vector2(0.5f, 0.445f);
            barBgRect.anchorMax = new Vector2(0.5f, 0.445f);
            barBgRect.pivot = new Vector2(0.5f, 0.5f);
            barBgRect.sizeDelta = new Vector2(BeatTrackWidth, 22f);
            barBgGo.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.08f, 0.85f);

            var barFillGo = new GameObject("StruggleBarFill", typeof(RectTransform), typeof(Image));
            barFillGo.transform.SetParent(barBgGo.transform, false);
            var barFillRect = (RectTransform)barFillGo.transform;
            barFillRect.anchorMin = Vector2.zero;
            barFillRect.anchorMax = Vector2.one;
            barFillRect.offsetMin = new Vector2(3f, 3f);
            barFillRect.offsetMax = new Vector2(-3f, -3f);
            struggleFillBar = barFillGo.GetComponent<Image>();
            struggleFillBar.color = new Color(0.86f, 0.22f, 0.22f, 0.95f);
            struggleFillBar.type = Image.Type.Filled;
            struggleFillBar.fillMethod = Image.FillMethod.Horizontal;
            struggleFillBar.fillAmount = 0.22f;

            // 3. Prompt instruksi jelas
            var promptGo = new GameObject("GrapplePrompt", typeof(RectTransform), typeof(Text));
            promptGo.transform.SetParent(grappleUiRoot.transform, false);
            var promptRect = (RectTransform)promptGo.transform;
            promptRect.anchorMin = new Vector2(0.5f, 0.53f);
            promptRect.anchorMax = new Vector2(0.5f, 0.53f);
            promptRect.sizeDelta = new Vector2(680f, 38f);
            grapplePromptLabel = promptGo.GetComponent<Text>();
            grapplePromptLabel.font = font;
            grapplePromptLabel.fontSize = 21;
            grapplePromptLabel.fontStyle = FontStyle.Bold;
            grapplePromptLabel.alignment = TextAnchor.MiddleCenter;
            grapplePromptLabel.color = new Color(0.98f, 0.95f, 0.88f, 0.98f);
            grapplePromptLabel.text = "TEKAN [SPACE] SAAT GARIS DI ZONA MERAH!";

            // 4. Feedback hit/miss
            var feedbackGo = new GameObject("GrappleFeedback", typeof(RectTransform), typeof(Text));
            feedbackGo.transform.SetParent(grappleUiRoot.transform, false);
            var feedbackRect = (RectTransform)feedbackGo.transform;
            feedbackRect.anchorMin = new Vector2(0.5f, 0.403f);
            feedbackRect.anchorMax = new Vector2(0.5f, 0.403f);
            feedbackRect.sizeDelta = new Vector2(420f, 30f);
            grappleFeedbackLabel = feedbackGo.GetComponent<Text>();
            grappleFeedbackLabel.font = font;
            grappleFeedbackLabel.fontSize = 18;
            grappleFeedbackLabel.fontStyle = FontStyle.Bold;
            grappleFeedbackLabel.alignment = TextAnchor.MiddleCenter;
            grappleFeedbackLabel.color = new Color(1f, 0.36f, 0.36f, 1f);

            // 5. Tension countdown label
            var timerGo = new GameObject("GrappleCountdown", typeof(RectTransform), typeof(Text));
            timerGo.transform.SetParent(grappleUiRoot.transform, false);
            var timerRect = (RectTransform)timerGo.transform;
            timerRect.anchorMin = new Vector2(0.5f, 0.37f);
            timerRect.anchorMax = new Vector2(0.5f, 0.37f);
            timerRect.sizeDelta = new Vector2(200f, 30f);
            grappleTimerLabel = timerGo.GetComponent<Text>();
            grappleTimerLabel.font = font;
            grappleTimerLabel.fontSize = 19;
            grappleTimerLabel.alignment = TextAnchor.MiddleCenter;
            grappleTimerLabel.color = new Color(0.95f, 0.42f, 0.42f, 0.95f);

            grappleUiRoot.SetActive(false);
        }

        private void BuildCalmPromptUi(Transform parent, Font font)
        {
            calmPromptRoot = new GameObject("CalmAcceptancePromptUI", typeof(RectTransform), typeof(Image));
            calmPromptRoot.transform.SetParent(parent, false);
            var rect = (RectTransform)calmPromptRoot.transform;
            rect.anchorMin = new Vector2(0.5f, 0.44f);
            rect.anchorMax = new Vector2(0.5f, 0.44f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(360f, 48f);
            calmPromptRoot.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.08f, 0.78f);

            var textGo = new GameObject("CalmPromptText", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(calmPromptRoot.transform, false);
            var textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            calmPromptLabel = textGo.GetComponent<Text>();
            calmPromptLabel.font = font;
            calmPromptLabel.fontSize = 21;
            calmPromptLabel.fontStyle = FontStyle.Bold;
            calmPromptLabel.alignment = TextAnchor.MiddleCenter;
            calmPromptLabel.color = new Color(0.96f, 0.95f, 0.92f, 0.98f);
            calmPromptLabel.text = "[E] Aku mengerti...";

            calmPromptRoot.SetActive(false);
        }

        private void RefreshTimerUi()
        {
            if (faintTimerLabel == null) return;
            int total = Mathf.CeilToInt(Mathf.Max(0f, RemainingSeconds));
            int mins = total / 60;
            int secs = total % 60;
            faintTimerLabel.text = $"{mins:00}:{secs:00}";
        }
    }
}