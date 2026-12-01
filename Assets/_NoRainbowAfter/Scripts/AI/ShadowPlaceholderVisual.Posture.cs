using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Animasi grab/recovery, deteksi kusen pintu serta langit-langit untuk postur membungkuk,
    /// dan penerapan rotasi komposit tulang punggung pada ShadowPlaceholderVisual.
    ///
    /// [GRAFIKA KOMPUTER &amp; ANIMASI]
    /// - ComputeTargetStoop() menembakkan Physics.SphereCastNonAlloc ke atas untuk mendeteksi
    ///   langit-langit atau kusen rendah sehingga kepala monster membungkuk halus tanpa tembus tembok.
    /// - ApplyPosture() memodifikasi rotasi tulang punggung (upperPivot) dengan kuaternion komposit.
    /// </summary>
    public sealed partial class ShadowPlaceholderVisual
    {
        // =========================================================================
        // Animasi Cengkeram (Grab), Pemulihan, & Reset Lengan
        // =========================================================================

        private void RestoreArms()
        {
            if (grabArms == null)
            {
                return;
            }
            for (int i = 0; i < grabArms.Length; i++)
            {
                if (grabArms[i] != null)
                {
                    grabArms[i].SetLocalPositionAndRotation(armPositions[i], armRotations[i]);
                }
            }
        }

        public void AnimateGrab(float progress)
        {
            EnsureInitialized();
            RestoreArms();
            if (motion != null)
            {
                motion.SampleGrab(progress);
                return;
            }

            float reach = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
            ApplyPosture(
                18 * reach,
                Mathf.Sin(progress * 28) * 2 * reach,
                Mathf.Sin(progress * 36) * 3 * reach,
                new Vector3(0, -.07f * reach, .18f * reach));

            if (grabArms == null)
            {
                return;
            }
            foreach (var arm in grabArms)
            {
                float side = arm.name.Contains("Left") ? -1 : 1;
                Vector3 shoulder = transform.position + Vector3.up * 1.8f + transform.right * (.27f * side);
                arm.RotateAround(shoulder, transform.right, -72 * reach);
            }
        }

        public void AnimateRecovery(float progress)
        {
            EnsureInitialized();
            RestoreArms();
            motion?.SampleRecovery(progress);
            float stagger = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
            ApplyPosture(-12f * stagger, 0f, 4f * stagger, Vector3.zero);
        }

        // =========================================================================
        // Deteksi Kusen / Langit-Langit & Penerapan Postur Tulang Punggung
        // =========================================================================

        private float ComputeTargetStoop(Transform ignoredPlayerRoot)
        {
            float z = transform.position.z;
            // Kusen pintu kos berada di z = 5.0 (min.y = 2.05m); mulai membungkuk sebelum masuk.
            float doorwayFactor = 0f;
            if (z >= 4.25f && z <= 6.25f)
            {
                float distFromDoor = Mathf.Abs(z - 5.15f);
                doorwayFactor = Mathf.Clamp01(1f - (distFromDoor - 0.35f) / 0.75f);
            }

            // Uji pula geometri langit-langit nyata di atas kepala agar mesh tidak tembus balok/kusen.
            Vector3 probeOrigin = transform.position + Vector3.up * 1.35f;
            int hitCount = Physics.SphereCastNonAlloc(
                probeOrigin,
                0.18f,
                Vector3.up,
                CeilingHits,
                1.08f,
                ~0,
                QueryTriggerInteraction.Ignore);

            float minCeilingY = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = CeilingHits[i].collider;
                if (col == null) continue;
                Transform t = col.transform;
                if (t.IsChildOf(transform)) continue;
                if (ignoredPlayerRoot != null && t.IsChildOf(ignoredPlayerRoot)) continue;
                float hitY = CeilingHits[i].point.y > 0.01f ? CeilingHits[i].point.y : col.bounds.min.y;
                minCeilingY = Mathf.Min(minCeilingY, hitY);
            }

            float ceilingFactor = minCeilingY < 2.40f
                ? Mathf.Clamp01((2.40f - minCeilingY) / 0.32f)
                : 0f;

            return Mathf.Max(doorwayFactor, ceilingFactor);
        }

        private void ApplyPosture(float extraPitch, float swayYaw, float swayRoll, Vector3 localRecoil)
        {
            if (visualWrapper != null)
            {
                visualWrapper.localPosition = wrapperBaseLocalPos +
                    Vector3.down * (doorwaySinkY * stoopBlend) +
                    localRecoil;
                visualWrapper.localRotation = wrapperBaseLocalRot;
            }

            if (upperPivot != null)
            {
                float totalPitch = doorwayStoopPitch * stoopBlend + extraPitch;
                if (motion != null)
                {
                    upperPivot.rotation = transform.rotation * Quaternion.Euler(totalPitch, swayYaw, swayRoll) *
                        Quaternion.Inverse(transform.rotation) * upperPivot.rotation;
                }
                else
                {
                    upperPivot.rotation = transform.rotation * Quaternion.Euler(totalPitch, swayYaw, swayRoll) * upperRestOffset;
                }
            }
        }
    }
}
