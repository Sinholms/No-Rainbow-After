using NoRainbowAfter.Level;
using NoRainbowAfter.Narrative;
using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Logika fase Spawn, pengejaran (Pursue), pemeriksaan lemari, dan evaluasi progres
    /// bersembunyi di zona cover pada ShadowEncounterController.
    ///
    /// [GRAFIKA KOMPUTER &amp; TEKNIS KODING]
    /// - ShadowVisibility.EvaluateCover memeriksa posisi jongkok, garis pandang mata/dada,
    ///   serta sudut pandang monster untuk menentukan persembunyian yang adil.
    /// </summary>
    public sealed partial class ShadowEncounterController
    {
        // =========================================================================
        // Fase Spawn & Pursue (Pengejaran / Pencarian)
        // =========================================================================

        private void TickSpawn(float dt)
        {
            FaceHorizontallyToward(motor.transform.position, dt);
            placeholderVisual?.TickVisual(ShadowEncounterState.Spawn, dt, 0f, stateTimer / spawnHoldDuration, motor.transform);
            stateTimer += dt;
            if (stateTimer >= spawnHoldDuration)
            {
                stateTimer = 0f;
                CueRequested?.Invoke(new NarrativeCue("", "", 0f, "AUD_C1_SHADOW_PURSUE"));
                SetState(ShadowEncounterState.Pursue);
            }
        }

        private void TickPursue(float dt)
        {
            if (postCaughtGraceTimer > 0f)
            {
                currentBlackoutAlpha = Mathf.MoveTowards(currentBlackoutAlpha, 0f, dt);
                placeholderVisual?.AnimateRecovery(1f - postCaughtGraceTimer / EscapeRecoveryDuration);
                return;
            }

            var wardrobe = HidingWardrobe.Occupied;
            if (wardrobe != null && wardrobe.Occupant == motor)
            {
                TickWardrobePursuit(wardrobe, dt);
                return;
            }

            wardrobeHideTime = 0f;
            wardrobeCuePlayed = false;
            Vector3 eyePos = GetMonsterEyePosition();
            CoverEvaluation cover = ShadowVisibility.EvaluateCover(
                motor,
                coverZones,
                eyePos,
                transform.forward,
                transform,
                crouchedGazeHalfAngle);

            UpdateHideProgress(cover, dt);
            if (State != ShadowEncounterState.Pursue)
            {
                return;
            }

            bool concealed = cover.IsConcealedFromMonster && !spottedEnteringCover;
            Vector3 destination = shiftedWorld != null && shiftedWorld.OwnsPlayer
                ? shiftedWorld.Navigate(transform.position, motor.transform.position)
                : concealed ? SelectSearchPassWaypoint(dt) : SelectPursuitWaypoint(motor.transform.position);
            float moveSpeed = concealed ? searchPassSpeed : pursueSpeed;

            float actualHorizontalSpeed = MoveAlongFloor(destination, moveSpeed, dt);
            UpdateProximityAudio(actualHorizontalSpeed, dt);
            placeholderVisual?.TickVisual(
                ShadowEncounterState.Pursue,
                dt,
                Mathf.Clamp01(actualHorizontalSpeed / Mathf.Max(0.1f, searchPassSpeed)),
                0f,
                motor.transform);

            if (!concealed && postCaughtGraceTimer <= 0f && ShouldTriggerCaught())
            {
                EnterCaught();
            }
        }

        private void TickWardrobePursuit(HidingWardrobe wardrobe, float dt)
        {
            // Shadow mengingat apakah ia melihat pemain masuk. Jika ketahuan, setelah 2 detik ia menangkap;
            // jika tidak terlihat, monster memeriksa sekilas area lemari lalu menjauh ke titik pencarian terjauh.
            wardrobeHideTime += dt;
            if (wardrobe.Spotted)
            {
                placeholderVisual?.TickVisual(ShadowEncounterState.Pursue, dt, 0f, 0f, motor.transform, true);
                if (wardrobeHideTime > 2f)
                {
                    wardrobe.TryExit();
                    wardrobe.Release();
                    EnterCaught();
                    wardrobeHideTime = 0f;
                }
                return;
            }

            // Monster memeriksa sebentar sekitar lemari sambil menyapu arah pandang, lalu pergi.
            if (wardrobeHideTime <= wardrobeInspectDuration)
            {
                if (!wardrobeCuePlayed)
                {
                    wardrobeCuePlayed = true;
                    wardrobeSearchTarget = PickFarthestSearchPoint(wardrobe.transform.position);
                    CueRequested?.Invoke(new NarrativeCue("Azril", "Jangan bersuara...", 1.5f, "AUD_C1_BREATH"));
                }

                Vector3 toWardrobe = wardrobe.transform.position - transform.position;
                toWardrobe.y = 0f;
                if (toWardrobe.sqrMagnitude > 0.01f)
                {
                    float sweepAngle = Mathf.Sin(wardrobeHideTime * 4.2f) * 48f;
                    Vector3 lookDir = Quaternion.Euler(0f, sweepAngle, 0f) * toWardrobe.normalized;
                    FaceDirection(lookDir, dt);
                }
                placeholderVisual?.TickVisual(ShadowEncounterState.Pursue, dt, 0f, 0f, null, true);
                return;
            }

            // Monster menjauh menuju titik pencarian terjauh agar tidak menunggu tepat di depan lemari.
            if (HorizontalDistance(transform.position, wardrobeSearchTarget) < 1.1f)
            {
                wardrobeSearchTarget = PickFarthestSearchPoint(transform.position);
            }

            Vector3 next = shiftedWorld != null ? shiftedWorld.Navigate(transform.position, wardrobeSearchTarget) : wardrobeSearchTarget;
            float searchSpeed = MoveAlongFloor(next, searchPassSpeed, dt);
            UpdateProximityAudio(searchSpeed, dt);
            placeholderVisual?.TickVisual(ShadowEncounterState.Pursue, dt, searchSpeed / searchPassSpeed, 0f, null, true);

            if (wardrobeHideTime >= wardrobeTotalHideDuration)
            {
                stateTimer = 0f;
                wardrobeCuePlayed = false;
                CueRequested?.Invoke(new NarrativeCue("Azril", "Langkahnya menjauh...", 2.5f, "AUD_C1_HIDE"));
                SetState(ShadowEncounterState.HideResolved);
            }
        }

        // =========================================================================
        // Evaluasi Progres Sembunyi di Zona Cover
        // =========================================================================

        private void UpdateHideProgress(CoverEvaluation cover, float dt)
        {
            // Cover biasa baru mulai menghitung bila pemain jongkok di zona. Pindah zona atau berdiri
            // menghapus timer; masuk dari dekat, terlihat, dan tanpa penghalang menandai pemain spotted.
            if (!cover.IsCrouchedInCover || cover.ActiveZone == null)
            {
                ResetHideTracking();
                return;
            }

            if (!ReferenceEquals(trackedCoverZone, cover.ActiveZone))
            {
                trackedCoverZone = cover.ActiveZone;
                sawMonsterNorthOfCover = false;
                sawMonsterSouthOfCover = false;
                hideTimer = 0f;

                float horizontalDist = HorizontalDistance(transform.position, motor.transform.position);
                // Bayangan mengingat pemain yang mulai jongkok dari dekat di dalam sudut pandang tanpa penghalang.
                spottedEnteringCover = !cover.IsPhysicallyOccluded &&
                    cover.AngleFromMonsterGaze <= crouchedGazeHalfAngle &&
                    horizontalDist <= 3.1f;
            }

            if (spottedEnteringCover || !cover.IsConcealedFromMonster)
            {
                hideTimer = 0f;
                return;
            }

            float coverZ = trackedCoverZone.transform.position.z;
            float deltaZ = transform.position.z - coverZ;
            if (deltaZ >= 0.6f) sawMonsterNorthOfCover = true;
            if (deltaZ <= -0.6f) sawMonsterSouthOfCover = true;

            hideTimer += dt;

            // Tunggu hingga bayangan melewati zona, atau menjauh cukup lama saat pemain tetap tertutup.
            bool passedSouth = sawMonsterNorthOfCover && deltaZ <= -coverPassClearanceZ;
            bool passedNorth = sawMonsterSouthOfCover && deltaZ >= coverPassClearanceZ;
            bool farAndOccluded = Mathf.Abs(deltaZ) >= 3.6f && cover.IsPhysicallyOccluded && hideTimer >= requiredHideDuration + 1.0f;

            if (hideTimer >= requiredHideDuration && cover.IsPhysicallyOccluded && (passedSouth || passedNorth || farAndOccluded))
            {
                stateTimer = 0f;
                CueRequested?.Invoke(new NarrativeCue("", "", 0f, "AUD_C1_HIDE"));
                SetState(ShadowEncounterState.HideResolved);
            }
        }

        private void ResetHideTracking()
        {
            hideTimer = 0f;
            trackedCoverZone = null;
            spottedEnteringCover = false;
            sawMonsterNorthOfCover = false;
            sawMonsterSouthOfCover = false;
        }
    }
}
