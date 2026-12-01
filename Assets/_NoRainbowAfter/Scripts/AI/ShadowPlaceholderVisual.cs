using System.Collections.Generic;
using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Menggerakkan postur prosedural monster bayangan, membungkuk saat melewati kusen pintu,
    /// serta meneruskan animasi reaksi ke Animator atau ShadowMotionPlayback.
    ///
    /// [GRAFIKA KOMPUTER &amp; ANIMASI]
    /// - Memadukan pemutaran klip ShadowMotionPlayback dengan ayunan prosedural per state.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 2 file partial class:
    /// 1. ShadowPlaceholderVisual.cs (field, inisialisasi rig/lengan, &amp; update visual per state)
    /// 2. ShadowPlaceholderVisual.Posture.cs (deteksi kusen/langit-langit, animasi grab/recovery, &amp; ApplyPosture)
    /// </summary>
    public sealed partial class ShadowPlaceholderVisual : MonoBehaviour
    {
        // =========================================================================
        // Konfigurasi Tinggi Postur & State Rig Visual
        // =========================================================================

        [SerializeField] private Transform visualWrapper;
        [SerializeField] private Transform upperPivot;
        [SerializeField] private float standingVisualHeight = 2.28f;
        [SerializeField] private float stoopedVisualHeight = 1.88f;
        [SerializeField] private float doorwayStoopPitch = 46f;
        [SerializeField] private float doorwaySinkY = 0.08f;

        private static readonly RaycastHit[] CeilingHits = new RaycastHit[16];

        private Renderer[] renderers;
        private Quaternion upperRestOffset = Quaternion.identity;
        private Vector3 wrapperBaseLocalPos;
        private Quaternion wrapperBaseLocalRot = Quaternion.identity;
        private float phase;
        private float stoopBlend;
        private bool initialized;
        private ShadowMotionPlayback motion;
        private Animator heroAnimator;
        private string currentHeroState;
        private bool finalHit;
        private Transform[] grabArms;
        private Vector3[] armPositions;
        private Quaternion[] armRotations;

        public float CurrentVisualHeight => Mathf.Lerp(standingVisualHeight, stoopedVisualHeight, stoopBlend);

        public float HitDuration(bool final) => motion != null ? motion.HitDuration(final) : .52f;

        public void SetHitVariant(bool final) => finalHit = final;

        // =========================================================================
        // Konfigurasi & Inisialisasi Rig Visual
        // =========================================================================

        public void Configure(Transform wrapper, Transform upper)
        {
            visualWrapper = wrapper;
            upperPivot = upper;
            initialized = false;
            EnsureInitialized();
        }

        private void Awake() => EnsureInitialized();

        private void EnsureInitialized()
        {
            // Configure juga dipanggil di Editor oleh installer prefab. Rig runtime tidak boleh terbawa ke aset prefab.
            if (!Application.isPlaying || initialized)
            {
                return;
            }
            ResolveRigReferences();
            initialized = true;
            CacheGrabArms();
        }

        private void ResolveRigReferences()
        {
            if (visualWrapper == null && transform.childCount > 0)
            {
                visualWrapper = transform.GetChild(0);
            }
            if (upperPivot == null && visualWrapper != null)
            {
                foreach (var t in visualWrapper.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "PIV_ShadowUpper")
                    {
                        upperPivot = t;
                        break;
                    }
                }
            }
            if (visualWrapper != null)
            {
                wrapperBaseLocalPos = visualWrapper.localPosition;
                wrapperBaseLocalRot = visualWrapper.localRotation;
                renderers = visualWrapper.GetComponentsInChildren<Renderer>(true);
            }
            if (upperPivot != null)
            {
                upperPivot.localRotation = Quaternion.identity;
                upperRestOffset = Quaternion.Inverse(transform.rotation) * upperPivot.rotation;
            }

            motion = visualWrapper != null ? ShadowMotionPlayback.Attach(visualWrapper) : null;
            if (visualWrapper != null)
            {
                foreach (var anim in visualWrapper.GetComponentsInChildren<Animator>(true))
                {
                    if (anim.runtimeAnimatorController != null)
                    {
                        heroAnimator = anim;
                        break;
                    }
                }
            }
            if (motion != null)
            {
                upperPivot = motion.Spine;
                upperRestOffset = Quaternion.Inverse(transform.rotation) * upperPivot.rotation;
                if (heroAnimator == null)
                {
                    renderers = motion.GetComponentsInChildren<Renderer>(true);
                }
            }
        }

        private void CacheGrabArms()
        {
            if (visualWrapper == null)
            {
                return;
            }
            var arms = new List<Transform>();
            foreach (var t in visualWrapper.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("SM_ACT_ShadowArm"))
                {
                    arms.Add(t);
                }
            }
            grabArms = arms.ToArray();
            armPositions = new Vector3[grabArms.Length];
            armRotations = new Quaternion[grabArms.Length];
            for (int i = 0; i < grabArms.Length; i++)
            {
                armPositions[i] = grabArms[i].localPosition;
                armRotations[i] = grabArms[i].localRotation;
            }
        }

        // =========================================================================
        // Pembaruan Visual Per State & Pengukuran Tinggi Render
        // =========================================================================

        public void SetVisible(bool visible)
        {
            EnsureInitialized();
            if (visualWrapper != null)
            {
                visualWrapper.gameObject.SetActive(visible);
            }
        }

        public void ResetPostureImmediate(Transform ignoredPlayerRoot = null)
        {
            EnsureInitialized();
            phase = 0f;
            motion?.ResetPose();
            RestoreArms();
            stoopBlend = ComputeTargetStoop(ignoredPlayerRoot);
            ApplyPosture(0f, 0f, 0f, Vector3.zero);
        }

        public void TickSecondaryMotion(float deltaTime)
        {
            EnsureInitialized();
            if (visualWrapper != null && visualWrapper.gameObject.activeInHierarchy)
            {
                motion?.SampleHair(deltaTime);
            }
        }

        public void TickVisual(
            ShadowEncounterState state,
            float deltaTime,
            float moveSpeedNormalized,
            float stateProgressNormalized,
            Transform ignoredPlayerRoot = null,
            bool searching = false)
        {
            EnsureInitialized();
            if (visualWrapper == null || !visualWrapper.gameObject.activeSelf)
            {
                return;
            }
            RestoreArms();
            UpdateHeroAnimatorState(state, moveSpeedNormalized);

            if (motion != null)
            {
                if (state == ShadowEncounterState.FightResolved)
                {
                    motion.SampleHit(stateProgressNormalized, finalHit);
                    visualWrapper.localPosition = wrapperBaseLocalPos;
                    return;
                }
                if (motion.IsHero) motion.SampleLoop(state, deltaTime, moveSpeedNormalized, searching);
                else motion.ResetPose();
            }

            float dt = Mathf.Max(0f, deltaTime);
            phase += dt * (state == ShadowEncounterState.Pursue ? Mathf.Lerp(2.2f, 5.4f, moveSpeedNormalized) : 1.5f);

            float targetStoop = ComputeTargetStoop(ignoredPlayerRoot);
            stoopBlend = Mathf.MoveTowards(stoopBlend, targetStoop, dt * 6.5f);

            EvaluateProceduralSway(
                state,
                stateProgressNormalized,
                moveSpeedNormalized,
                out float extraPitch,
                out float swayYaw,
                out float swayRoll,
                out Vector3 recoilOffset);
            ApplyPosture(extraPitch, swayYaw, swayRoll, recoilOffset);
        }

        private void UpdateHeroAnimatorState(ShadowEncounterState state, float moveSpeedNormalized)
        {
            if (heroAnimator == null || !heroAnimator.isActiveAndEnabled || heroAnimator.runtimeAnimatorController == null)
            {
                return;
            }
            string desiredState = state == ShadowEncounterState.Spawn ? "Idle_Breath" :
                state == ShadowEncounterState.FightResolved ? "Fight_Reaction" :
                state == ShadowEncounterState.HideResolved ? "Hide_Pass" :
                moveSpeedNormalized > 0.45f ? "Pursue" : "Walk_Lurch";
            if (currentHeroState != desiredState)
            {
                currentHeroState = desiredState;
                heroAnimator.CrossFadeInFixedTime(desiredState, 0.12f, 0);
            }
        }

        private void EvaluateProceduralSway(
            ShadowEncounterState state,
            float stateProgressNormalized,
            float moveSpeedNormalized,
            out float extraPitch,
            out float swayYaw,
            out float swayRoll,
            out Vector3 recoilOffset)
        {
            extraPitch = 0f;
            swayYaw = 0f;
            swayRoll = 0f;
            recoilOffset = Vector3.zero;

            switch (state)
            {
                case ShadowEncounterState.Spawn:
                    extraPitch = Mathf.Sin(phase * 1.4f) * 2.2f;
                    swayRoll = Mathf.Sin(phase * 0.9f) * 1.4f;
                    break;
                case ShadowEncounterState.Pursue:
                    if (motion != null && motion.IsHero) break;
                    extraPitch = 5.5f * moveSpeedNormalized + Mathf.Sin(phase * 2f) * 2.8f;
                    swayYaw = Mathf.Sin(phase) * 3.5f * Mathf.Max(0.35f, moveSpeedNormalized);
                    swayRoll = Mathf.Cos(phase) * 3.2f * Mathf.Max(0.35f, moveSpeedNormalized);
                    break;
                case ShadowEncounterState.FightResolved:
                    float flinch = Mathf.Sin(Mathf.Clamp01(stateProgressNormalized) * Mathf.PI);
                    extraPitch = -18f * flinch;
                    swayRoll = 9f * flinch;
                    recoilOffset = new Vector3(0f, -0.14f * stateProgressNormalized, -0.48f * Mathf.Clamp01(stateProgressNormalized * 1.3f));
                    break;
                case ShadowEncounterState.HideResolved:
                    extraPitch = 10f * stateProgressNormalized;
                    recoilOffset = new Vector3(0f, -0.18f * stateProgressNormalized, 0f);
                    break;
            }
        }

        public float GetHighestRenderedY()
        {
            EnsureInitialized();
            if (renderers == null || renderers.Length == 0)
            {
                return transform.position.y + CurrentVisualHeight;
            }
            float maxY = transform.position.y;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                {
                    maxY = Mathf.Max(maxY, r.bounds.max.y);
                }
            }
            return maxY;
        }
    }
}
