using System;
using System.IO;
using NoRainbowAfter.Interaction;
using NoRainbowAfter.Player;
using UnityEngine;

namespace NoRainbowAfter.Narrative
{
    public sealed class NarrativeCue
    {
        public string Speaker;
        public string Text;
        public string AudioCueId;
        public float Duration;

        public NarrativeCue(string speaker, string text, float duration, string audioCueId)
        {
            Speaker = speaker;
            Text = text;
            Duration = duration;
            AudioCueId = audioCueId;
        }
    }

    // AudioDirector dapat berlangganan aliran cue ini; tidak ada pemutaran audio langsung di sini.
    public interface IAudioCueSource
    {
        event Action<NarrativeCue> CueRequested;
    }

    public interface IShadowEncounter
    {
        bool IsReady { get; }
        event Action Ready;
        void Begin(Action<EncounterResponse> resolve);
    }

    /// <summary>
    /// Sutradara narasi utama permainan: mengatur progression beat Chapter 1 (C1-01..C1-06),
    /// state machine Chapter 2, perpindahan ke Chapter 3, penyimpanan clue, dan transfer
    /// GameState antar scene (Chapter1 -> Chapter2 -> Chapter3).
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 3 file partial class:
    /// 1. ChapterDirector.cs (konfigurasi scene, siklus hidup, inisialisasi GameState, & transfer antar-scene)
    /// 2. ChapterDirector.ChapterOne.cs (loop lorong Chapter 1, slip lembur, & orkestrasi Shadow encounter)
    /// 3. ChapterDirector.Progression.cs (state machine Chapter 2, pesan Ella, & transisi ke Chapter 3)
    /// </summary>
    public sealed partial class ChapterDirector : MonoBehaviour, IAudioCueSource
    {
        // =========================================================================
        // Konfigurasi Scene & Event Naratif
        // =========================================================================

        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private FirstPersonPlayer player;
        [SerializeField] private FirstPersonMotor motor;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private float thresholdZ = 5f;
        [SerializeField, Range(1, 3)] private int sceneChapter = 1;

        public event Action<NarrativeCue> CueRequested;
        public event Action<int> LoopChanged;
        public event Action<string> BeatCompleted;
        public event Action ChapterTransitionRequested;
        public event Action ChapterThreeTransitionRequested;

        public GameState State { get; private set; }
        public int LoopIndex { get; private set; }
        public int BeatIndex { get; private set; }
        public int PreviewChapter { get; private set; }
        public int SceneChapter => sceneChapter;
        public bool ChapterOneFinished { get; private set; }
        public bool HasReadOvertimeSlip => BeatIndex >= 3;
        public bool AwaitingEncounter => (BeatIndex == 3 || BeatIndex == 4) && !encounterBegun && !resolved;
        public bool IsCurrentEncounter(IShadowEncounter candidate) => ReferenceEquals(encounter, candidate);

        // Pengujian & runner dapat menimpa jalur penyimpanan clue JSON sementara.
        public static string StoragePathOverride { get; set; }

        public void RequestNarrativeCue(NarrativeCue cue)
        {
            if (cue != null)
            {
                CueRequested?.Invoke(cue);
            }
        }

        // =========================================================================
        // State Internal & Transfer Antar-Scene
        // =========================================================================

        private bool outside;
        private bool armed;
        private bool encounterBegun;
        private bool resolved;
        private bool bound;
        private bool pathConfigured;
        private SceneInteractable overtimeSlip;
        private int generation;
        private IShadowEncounter encounter;
        private string storagePath;

        private static (int chapter, GameState state) pendingRestart;
        private static GameState carriedState;

        public void Configure(PlayerInteractor source, FirstPersonPlayer input, FirstPersonMotor movement, Transform actor, float doorwayZ)
        {
            Unbind();
            interactor = source;
            player = input;
            motor = movement;
            playerTransform = actor;
            thresholdZ = doorwayZ;
            if (isActiveAndEnabled)
            {
                Bind();
            }
        }

        public void SetStoragePath(string path)
        {
            if (State != null)
            {
                throw new InvalidOperationException("State already initialized");
            }
            storagePath = path;
            pathConfigured = true;
        }

        public void ConfigureChapterPreview(int chapter)
        {
            if (State != null)
            {
                throw new InvalidOperationException("State already initialized");
            }
            if (chapter < 1 || chapter > 3)
            {
                throw new ArgumentOutOfRangeException(nameof(chapter));
            }
            PreviewChapter = chapter;
        }

        public void PrepareChapterRestart(int chapter) => pendingRestart = (chapter, State);

        /// <summary>Menitipkan GameState (clue & pilihan EllaMessageSent) ke scene chapter berikutnya.</summary>
        public static void CarryStateToNextChapter(GameState state) => carriedState = state;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void CancelChapterRestart()
        {
            pendingRestart = default;
            carriedState = null;
        }

        // =========================================================================
        // Inisialisasi State Game & Siklus Hidup
        // =========================================================================

        private void OnEnable() => Bind();

        private void Start()
        {
            int activeChapter = PreviewChapter > 0 ? PreviewChapter : Mathf.Clamp(sceneChapter, 1, 3);
            ResolveInitialGameState(activeChapter);
            SetStressFloor(activeChapter == 1 ? 1 : 2);
            BindOvertimeSlip();
            InitializeChapterStartState(activeChapter);
        }

        private void ResolveInitialGameState(int activeChapter)
        {
            var mainStorage = pathConfigured
                ? storagePath
                : StoragePathOverride ?? Path.Combine(Application.persistentDataPath, "clues-v1.json");

            if (pendingRestart.state != null && pendingRestart.chapter == activeChapter)
            {
                // Restart bab membersihkan progres bab tersebut namun tetap mempertahankan clue terkumpul.
                State = pendingRestart.state;
                CancelChapterRestart();
                State.ResetChapterForRestart(activeChapter);
                BeatIndex = State.Chapter1Beat;
                LoopIndex = State.LoopIndex;
                if (interactor != null)
                {
                    foreach (string objective in State.CompletedObjectives)
                    {
                        interactor.Flags.Set(objective);
                    }
                }
                return;
            }

            if (carriedState != null)
            {
                State = carriedState;
                carriedState = null;
                return;
            }

            State = new GameState(PreviewChapter == 0 ? mainStorage : null);
        }

        private void BindOvertimeSlip()
        {
            foreach (var target in FindObjectsByType<SceneInteractable>(FindObjectsInactive.Include))
            {
                if (target.gameObject.scene == gameObject.scene && target.StableId == "INT_OVERTIME")
                {
                    overtimeSlip = target;
                    overtimeSlip.SetAvailable(false);
                    break;
                }
            }
        }

        private void OnDisable()
        {
            Unbind();
            generation++;
            SetEncounter(null);
        }

        private void Bind()
        {
            if (bound)
            {
                return;
            }
            if (interactor != null) interactor.InteractionCompleted += OnInteraction;
            if (motor != null) motor.PoseRestored += ResetCrossing;
            bound = true;
            ResetCrossing();
        }

        private void Unbind()
        {
            if (!bound)
            {
                return;
            }
            if (interactor != null) interactor.InteractionCompleted -= OnInteraction;
            if (motor != null) motor.PoseRestored -= ResetCrossing;
            bound = false;
        }

        private void SetStressFloor(int chapter)
        {
            var stress = GetComponent<StressBarometer>();
            if (stress != null)
            {
                stress.SetMinimumStress(chapter == 2
                    ? StressBarometer.ChapterTwoMinimumStress
                    : StressBarometer.ChapterOneMinimumStress);
            }
        }

        private void Complete(string id, string speaker, string text, string audio)
        {
            BeatIndex++;
            State.Chapter1Beat = BeatIndex;
            BeatCompleted?.Invoke(id);
            CueRequested?.Invoke(new NarrativeCue(speaker, text, 4f, audio));
        }
    }
}
