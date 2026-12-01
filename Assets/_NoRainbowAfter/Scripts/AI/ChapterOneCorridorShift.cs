using NoRainbowAfter.Level;
using NoRainbowAfter.Narrative;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.AI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Mengelola pergeseran koridor horor Chapter 1 (NavMesh, stres bertahap di lorong,
    /// pintu ujung kos, pintu keluar lorong horor, serta transisi menuju scene Chapter2.unity).
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 3 file partial class:
    /// 1. ChapterOneCorridorShift.cs (siklus hidup, deteksi jatuh &amp; stres koridor, panduan objektif, NavMesh)
    /// 2. ChapterOneCorridorShift.Transitions.cs (transisi blackout masuk koridor horor &amp; keluar ke Chapter 2)
    /// 3. ChapterOneCorridorShift.ExitDoor.cs (konstruksi pintu keluar ujung lorong &amp; komponen ChapterOneExitDoor)
    /// </summary>
    public sealed partial class ChapterOneCorridorShift : MonoBehaviour
    {
        // =========================================================================
        // Konstanta Stres Koridor & Referensi Scene
        // =========================================================================

        public const float CorridorStressIntervalSeconds = 3.0f;
        public const float CorridorStressIncrement = 4f;

        public GameObject Corridor;
        public NavMeshData Navigation;
        public Vector3 Entry;
        public Vector3 MonsterSpawn;

        public bool Expanded { get; private set; }
        public bool OwnsPlayer => Expanded && motor != null && motor.transform.position.x > 45f;
        public bool CanBegin => OwnsPlayer && !shifting &&
                                motor.transform.position.x >= 79.8f &&
                                motor.transform.position.z < 2f &&
                                motor.transform.position.z > -4f;

        public int FallRecoveryCount { get; private set; }
        internal SharedCorridorDoor SharedExit { get; private set; }
        public static bool ShowCrashMemoryOnStart { get; set; }

        private ChapterDirector director;
        private FirstPersonPlayer player;
        private FirstPersonMotor motor;
        private StressBarometer stressBarometer;
        private NavMeshDataInstance instance;
        private ObjectiveTracker objectives;
        private ChapterTwoFlow chapterTwo;

        private bool shifting;
        private bool arrivalNarrated;
        private Vector3 lastSafePosition;
        private float corridorStressTimer;

        // =========================================================================
        // Siklus Hidup & Pemulihan Posisi
        // =========================================================================

        private void Start()
        {
            director = GetComponent<ChapterDirector>();
            player = GetComponent<FirstPersonPlayer>();
            motor = GetComponent<FirstPersonMotor>();
            stressBarometer = GetComponent<StressBarometer>();
            objectives = GetComponent<ObjectiveTracker>();

            if (GetComponent<ChapterStressRestart>() == null)
            {
                gameObject.AddComponent<ChapterStressRestart>();
            }
            if (motor != null)
            {
                motor.PoseRestored += OnPlayerPoseRestored;
            }

            chapterTwo = GetComponent<ChapterTwoFlow>() ?? gameObject.AddComponent<ChapterTwoFlow>();
            if (Navigation != null)
            {
                instance = NavMesh.AddNavMeshData(Navigation);
            }
            if (Corridor != null)
            {
                CreateExitDoor();
                Corridor.SetActive(false);
            }

            SharedExit = SharedCorridorDoor.ReplaceEndWall(player, CanCrossSharedExit, CrossSharedExit);
            if (SharedExit == null)
            {
                Debug.LogError("[NRA] Missing end wall at the normal corridor exit.", this);
            }

            if (ShowCrashMemoryOnStart)
            {
                ShowCrashMemoryOnStart = false;
                chapterTwo.PlayOpeningMemory();
            }
        }

        private void OnDestroy()
        {
            if (motor != null)
            {
                motor.PoseRestored -= OnPlayerPoseRestored;
            }
            if (instance.valid)
            {
                instance.Remove();
            }
        }

        private void OnPlayerPoseRestored()
        {
            // Saat checkpoint mengembalikan pemain ke kamar, tutup versi lorong horor.
            if (Expanded && !shifting && !OwnsPlayer)
            {
                LeaveCorridor();
            }
        }

        // =========================================================================
        // Update Harian: Deteksi Jatuh, Stres Koridor, & Panduan Objektif
        // =========================================================================

        private void LateUpdate()
        {
            UpdateFallRecoveryAndStress();
            UpdateChapterOneGuidance();

            if (director == null || director.ChapterOneFinished || player.IsPaused ||
                player.IsInspecting || player.IsUsingLaptop || player.IsTransitionLocked)
            {
                return;
            }
            if (CanBegin)
            {
                director.SamplePosition(6.5f);
            }
        }

        private void UpdateFallRecoveryAndStress()
        {
            if (!OwnsPlayer || shifting || player.IsPaused || player.IsTransitionLocked)
            {
                return;
            }

            if (motor.transform.position.y < -1f)
            {
                if (motor.TryRestorePose(lastSafePosition + Vector3.up * .08f, motor.transform.rotation))
                {
                    FallRecoveryCount++;
                }
            }
            else if (!player.IsHiding && motor.GetComponent<CharacterController>().isGrounded)
            {
                if (NavMesh.SamplePosition(motor.transform.position, out NavMeshHit safe, .35f, NavMesh.AllAreas))
                {
                    lastSafePosition = safe.position;
                }
            }
            TickCorridorStress(Time.deltaTime);
        }

        private void UpdateChapterOneGuidance()
        {
            if (objectives == null || director == null || director.ChapterOneFinished)
            {
                return;
            }

            if (!OwnsPlayer)
            {
                objectives.SetChapterGuidance(null, null);
            }
            else if (director.BeatIndex >= 6)
            {
                objectives.SetChapterGuidance(
                    "Cari pintu keluar",
                    player.IsHiding
                        ? "Bayangan itu telah pergi. Tekan E untuk keluar dari lemari."
                        : "Temukan pintu keluar di ujung lorong.");
            }
            else if (player.IsHiding)
            {
                objectives.SetChapterGuidance(
                    "Tetap bersembunyi",
                    "Tekan [TAB] untuk atur napas. Tunggu langkah menjauh lalu tekan E untuk keluar.");
            }
            else if (director.BeatIndex >= 4)
            {
                objectives.SetChapterGuidance(
                    "Lolos dari bayangan",
                    "Cari lemari (E) untuk bersembunyi & atur napas [TAB]. Jika tertangkap, tekan [A] dan [D] bergantian untuk lepas.");
            }
            else
            {
                objectives.SetChapterGuidance(
                    "Cari jalan keluar",
                    "Berjalan ke ujung lorong. Hati-hati, stres meningkat di dalam koridor.");
            }
        }

        private bool CanCrossSharedExit()
        {
            if (shifting || director == null || director.State == null || player.IsTransitionLocked)
            {
                return false;
            }
            return director.ChapterOneFinished
                ? chapterTwo.CanEnterStreet
                : !Expanded && director.HasReadOvertimeSlip;
        }

        private void CrossSharedExit()
        {
            if (!CanCrossSharedExit())
            {
                return;
            }
            if (director.ChapterOneFinished)
            {
                chapterTwo.UseStreetExit();
            }
            else
            {
                StartCoroutine(Shift());
            }
        }

        public void TickCorridorStress(float deltaTime)
        {
            if (director == null || director.ChapterOneFinished || player == null || motor == null)
            {
                return;
            }
            if (!OwnsPlayer || shifting || player.IsPaused || player.IsTransitionLocked)
            {
                return;
            }
            if (stressBarometer == null)
            {
                stressBarometer = GetComponent<StressBarometer>();
            }

            // Kenaikan stres berhenti sementara saat pemain di lemari, mengatur napas, atau sedang QTE lepas jeratan.
            if (player.IsHiding || player.IsBreathing || player.IsGrappled)
            {
                return;
            }

            corridorStressTimer += Mathf.Max(0f, deltaTime);
            while (corridorStressTimer >= CorridorStressIntervalSeconds)
            {
                corridorStressTimer -= CorridorStressIntervalSeconds;
                stressBarometer?.AddStress(CorridorStressIncrement);
            }
        }

        // =========================================================================
        // Pembersihan Koridor & Navigasi Jalur NavMesh
        // =========================================================================

        private void LeaveCorridor()
        {
            HidingWardrobe.Occupied?.Release();
            player.SetBreathRecoveryRequired(false);
            corridorStressTimer = 0f;
            if (Corridor != null) Corridor.SetActive(false);
            Expanded = false;
            SharedExit?.ResetDoor();
            Physics.SyncTransforms();
            director.ResetCrossing();
        }

        // Cari jalur NavMesh lengkap, lalu gunakan belokan berikutnya sebagai tujuan gerak bayangan.
        public Vector3 Navigate(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, 2f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(to, out NavMeshHit b, 2f, NavMesh.AllAreas))
            {
                return from;
            }
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete)
            {
                return from;
            }
            foreach (var corner in path.corners)
            {
                if (Vector3.Distance(new Vector3(from.x, 0, from.z), new Vector3(corner.x, 0, corner.z)) > .2f)
                {
                    return corner;
                }
            }
            return b.position;
        }
    }
}
