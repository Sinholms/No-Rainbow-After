using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Arena parkir basemen bawah tanah terbuka untuk kejar-kejaran 2 menit pada Chapter 3.
    ///
    /// [GRAFIKA KOMPUTER &amp; NAVIGASI]
    /// - Mendaftarkan NavMeshData yang sudah di-bake di transform.position arena.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 2 file partial class:
    /// 1. ChapterThreeArena.cs (siklus masuk/keluar arena, registrasi NavMesh, &amp; kontrol pause audio)
    /// 2. ChapterThreeArena.AtmosphereAndAudio.cs (kabut/ambient basemen, flicker MaterialPropertyBlock, &amp; dengung prosedural)
    /// </summary>
    public sealed partial class ChapterThreeArena : MonoBehaviour
    {
        // =========================================================================
        // Referensi Arena & State Internal Atmosfer / Audio / NavMesh
        // =========================================================================

        public NavMeshData Navigation;
        public Transform PlayerSpawn;
        public Transform MonsterSpawn;
        public ChapterThreeEntryDoor EntryDoor;
        public Transform[] PatrolWaypoints;
        public Light[] FlickerLights;
        public Renderer[] FlickerEmissives;
        public Light[] HazardLights;
        public float ArenaHalfExtent = 23.5f;

        private NavMeshDataInstance navInstance;
        private AudioSource humAudio;
        private AudioClip humClip;
        private float[] baseIntensities;
        private float[] baseHazardIntensities;
        private float[] nextToggle;
        private bool[] lightOn;
        private MaterialPropertyBlock emissiveBlock;

        private bool atmosphereSaved;
        private bool savedFog;
        private Color savedFogColor;
        private FogMode savedFogMode;
        private float savedFogDensity;
        private AmbientMode savedAmbientMode;
        private Color savedAmbientSky;
        private Color savedAmbientEquator;
        private Color savedAmbientGround;

        public bool IsEntered { get; private set; }

        // =========================================================================
        // Siklus Aktif Arena, Masuk/Keluar Pemain, & NavMesh
        // =========================================================================

        public void Stage()
        {
            // Hanya geser arena ke koordinat jauh jika berjalan satu scene dengan Chapter1Root.
            if (GameObject.Find("Chapter1Root") != null)
            {
                transform.position = new Vector3(480f, 0f, 180f);
            }
            gameObject.SetActive(true);
            EnsureNavMesh();
            InitFlicker();
            Physics.SyncTransforms();
        }

        public bool Enter(FirstPersonMotor target)
        {
            if (target == null)
            {
                return false;
            }
            Stage();
            EntryDoor?.ResetDoor();
            Vector3 spawnPos = PlayerSpawn != null ? PlayerSpawn.position : transform.position + Vector3.up * 0.08f;
            Quaternion spawnRot = PlayerSpawn != null ? PlayerSpawn.rotation : Quaternion.identity;
            if (!target.TryRestorePose(spawnPos, spawnRot))
            {
                return false;
            }

            IsEntered = true;
            ApplyBasementAtmosphere();
            StartHumAudio();
            Physics.SyncTransforms();
            return true;
        }

        public void Leave()
        {
            IsEntered = false;
            RestoreAtmosphere();
            if (humAudio != null && humAudio.isPlaying) humAudio.Stop();
            if (navInstance.valid) navInstance.Remove();
            gameObject.SetActive(false);
        }

        public void SetAudioPaused(bool paused)
        {
            if (humAudio == null)
            {
                return;
            }
            if (paused && humAudio.isPlaying) humAudio.Pause();
            else if (!paused && IsEntered && !humAudio.isPlaying) humAudio.UnPause();
        }

        private void OnDestroy()
        {
            RestoreAtmosphere();
            if (navInstance.valid) navInstance.Remove();
            if (humClip != null) Destroy(humClip);
        }

        private void EnsureNavMesh()
        {
            if (Navigation != null && !navInstance.valid)
            {
                navInstance = NavMesh.AddNavMeshData(Navigation, transform.position, transform.rotation);
            }
        }
    }
}
