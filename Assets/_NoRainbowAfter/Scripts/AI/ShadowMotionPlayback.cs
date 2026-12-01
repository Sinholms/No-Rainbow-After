using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Pemutar animasi rig generik deterministik berbasis jam encounter (bukan Animator.Update),
    /// sehingga jeda (pause), cengkeram, dan reset checkpoint selalu sinkron sempurna.
    ///
    /// [GRAFIKA KOMPUTER &amp; KINEMATIKA]
    /// - AnimationClip.SampleAnimation mengevaluasi kurva keyframe langsung di waktu t.
    /// - SampleLoop melakukan interpolasi Slerp/Lerp tulang selama 0.2 detik saat transisi klip.
    /// - ReachArm menggunakan 2-Bone Analytic Inverse Kinematics (Hukum Kosinus) untuk
    ///   merentangkan kedua lengan ke bahu pemain saat adegan Grabbed.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 2 file partial class:
    /// 1. ShadowMotionPlayback.cs (evaluasi keyframe klip, crossfade Slerp/Lerp, &amp; 2-Bone Arm IK)
    /// 2. ShadowMotionPlayback.RigSetup.cs (deteksi rig hero/fallback &amp; pemetaan klip/tulang)
    /// </summary>
    public sealed partial class ShadowMotionPlayback : MonoBehaviour
    {
        // =========================================================================
        // Referensi Klip Animasi, Tulang Armature, & Buffer Blending
        // =========================================================================

        public AnimationClip ChestHit;
        public AnimationClip FinalHit;
        public AnimationClip Grab;
        public AnimationClip Rest;
        public Transform Spine;

        public bool IsHero { get; private set; }

        private AnimationClip search;
        private AnimationClip hide;
        private AnimationClip hairSway;
        private ShadowStride stride;
        private float hairTime;

        private Transform facingRoot;
        private Transform upperLeft;
        private Transform foreLeft;
        private Transform handLeft;
        private Transform upperRight;
        private Transform foreRight;
        private Transform handRight;

        private float loopTime;
        private AnimationClip loopClip;
        private Vector3 rootPosition;
        private Vector3 rootScale;
        private Quaternion rootRotation;
        private Transform[] poseBones;
        private Quaternion[] blendRotations;
        private Vector3[] blendPositions;
        private float blendTime;

        // =========================================================================
        // Evaluasi Pose Hit, Grab (2-Bone IK), Loop, & Rambut Sekunder
        // =========================================================================

        public float HitDuration(bool final) => IsHero
            ? (final ? 1.2f : .65f)
            : (final ? FinalHit : ChestHit).length;

        public void SampleHit(float progress, bool final)
        {
            var clip = final ? FinalHit : ChestHit;
            if (IsHero)
            {
                stride.Reset();
                Sample(clip, Mathf.Clamp01(progress) * clip.length);
                if (final && Spine != null)
                {
                    Spine.rotation = Quaternion.AngleAxis(-35f * Mathf.SmoothStep(0f, 1f, progress), facingRoot.right) * Spine.rotation;
                }
                loopClip = null;
                return;
            }
            clip.SampleAnimation(gameObject, Mathf.Clamp01(progress) * clip.length);
        }

        public void SampleGrab(float progress)
        {
            if (!IsHero)
            {
                Grab.SampleAnimation(gameObject, Mathf.Clamp01(progress) * Grab.length);
                return;
            }
            ResetPose();
            float reach = Mathf.SmoothStep(0f, 1f, progress / .27f) *
                          (1f - Mathf.SmoothStep(0f, 1f, (progress - .78f) / .22f));
            ReachArm(upperLeft, foreLeft, handLeft, -1f, reach);
            ReachArm(upperRight, foreRight, handRight, 1f, reach);
        }

        // Analytic 2-Bone Arm IK (Hukum Kosinus menentukan sudut tekuk siku).
        private void ReachArm(Transform upper, Transform fore, Transform hand, float side, float reach)
        {
            if (upper == null || fore == null || hand == null || reach <= 0f)
            {
                return;
            }
            Vector3 shoulder = upper.position;
            Vector3 target = facingRoot.TransformPoint(new Vector3(side * .29f, 1.54f, .9f));
            Vector3 wrist = Vector3.Lerp(hand.position, target, reach);

            float a = Vector3.Distance(shoulder, fore.position);
            float b = Vector3.Distance(fore.position, hand.position);
            Vector3 delta = wrist - shoulder;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            Vector3 axis = delta.normalized;
            wrist = shoulder + axis * distance;

            Vector3 pole = Vector3.ProjectOnPlane(facingRoot.right * side - facingRoot.up * .6f, axis).normalized;
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            Vector3 elbow = shoulder + axis * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));

            upper.rotation = Quaternion.FromToRotation(fore.position - shoulder, elbow - shoulder) * upper.rotation;
            fore.rotation = Quaternion.FromToRotation(hand.position - fore.position, wrist - fore.position) * fore.rotation;
        }

        public void ResetPose()
        {
            stride?.Reset();
            Sample(Rest, 0f);
            loopClip = null;
            loopTime = 0f;
        }

        public void SampleLoop(ShadowEncounterState state, float dt, float speed, bool searching = false)
        {
            AnimationClip clip = state == ShadowEncounterState.HideResolved ? hide : searching ? search : Rest;
            if (clip != loopClip)
            {
                loopClip = clip;
                loopTime = 0f;
                blendTime = 0f;
                for (int i = 0; i < poseBones.Length; i++)
                {
                    blendRotations[i] = poseBones[i].localRotation;
                    blendPositions[i] = poseBones[i].localPosition;
                }
            }

            loopTime += dt;
            Sample(clip, Mathf.Repeat(loopTime, clip.length));

            if (state == ShadowEncounterState.Pursue)
            {
                stride.Sample(dt, speed > 0f);
            }
            else
            {
                stride.Reset();
            }

            blendTime += dt;
            float blend = Mathf.SmoothStep(0f, 1f, blendTime / .20f);
            if (blend < 1f)
            {
                for (int i = 0; i < poseBones.Length; i++)
                {
                    poseBones[i].localRotation = Quaternion.Slerp(blendRotations[i], poseBones[i].localRotation, blend);
                    poseBones[i].localPosition = Vector3.Lerp(blendPositions[i], poseBones[i].localPosition, blend);
                }
            }
        }

        public void SampleHair(float deltaTime)
        {
            if (hairSway == null || deltaTime <= 0f)
            {
                return;
            }
            hairTime = Mathf.Repeat(hairTime + deltaTime, hairSway.length);
            hairSway.SampleAnimation(gameObject, hairTime);
        }

        public void ResetHair()
        {
            hairTime = 0f;
            if (hairSway != null)
            {
                hairSway.SampleAnimation(gameObject, 0f);
            }
        }

        public void SampleRecovery(float progress)
        {
            stride?.Reset();
            Sample(IsHero ? ChestHit : Rest, IsHero ? Mathf.Clamp01(progress) * ChestHit.length : 0f);
            loopClip = null;
        }

        private void Sample(AnimationClip clip, float time)
        {
            stride?.RestorePelvis();
            clip.SampleAnimation(gameObject, time);
            // Animasi hanya mengatur pose visual. Sistem AI tetap pemilik sah translasi dunia.
            if (IsHero)
            {
                transform.SetLocalPositionAndRotation(rootPosition, rootRotation);
                transform.localScale = rootScale;
            }
        }
    }
}
