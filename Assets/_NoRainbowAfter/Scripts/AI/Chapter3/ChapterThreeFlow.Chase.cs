using NoRainbowAfter.Narrative;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Logika kejaran monster di atas NavMesh, patroli saat Azril bersembunyi,
    /// stres jarak dekat, serta modulasi audio langkah dan bisikan pada ChapterThreeFlow.
    ///
    /// [GRAFIKA KOMPUTER &amp; NAVIGASI]
    /// - Memanfaatkan NavMeshPath yang di-cache (arenaNavPath) agar perhitungan lintasan per frame
    ///   tidak memicu alokasi memori berulang.
    /// - Interpolasi invers jarak (Mathf.InverseLerp) mengatur volume &amp; pitch detak jantung,
    ///   bisikan, dan langkah kaki secara progresif.
    /// </summary>
    public sealed partial class ChapterThreeFlow
    {
        // =========================================================================
        // Pengejaran, Patroli Lemari, & Pendekatan Tenang (UpdateMonsterChase)
        // =========================================================================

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

            // Cek mekanik Calm Approach (terbuka setelah 2x ketangkap).
            bool calmApproachActive = !hiding && IsCalmlyFacingMonster(flatDist);

            TickProximityStress(
                dt,
                shouldAccumulate: !hiding && !calmApproachActive && (player == null || !player.IsBreathing) && flatDist < ProximityStressRadius,
                shouldDecay: hiding || calmApproachActive || flatDist >= ProximityStressRadius);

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
                targetPos = ResolvePatrolTarget(monsterPos, dt, out speed);
            }
            else if (calmApproachActive)
            {
                if (EvaluateCalmApproach(flatDist, out speed))
                {
                    return;
                }
            }
            else if (calmPromptRoot != null)
            {
                calmPromptRoot.SetActive(false);
            }

            Vector3 moveStep = MoveMonsterAlongArena(monsterPos, playerPos, targetPos, speed, calmApproachActive, dt, out Vector3 actualMoved);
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

            UpdateChaseHeartbeatAudio(dt, calmApproachActive);
        }

        private void TickProximityStress(float dt, bool shouldAccumulate, bool shouldDecay)
        {
            // Stres naik halus (+2% tiap 4 detik) saat monster berada dekat (< 9m)
            // dan pemain tidak bersembunyi, tidak tenang, dan tidak sedang atur napas.
            if (shouldAccumulate)
            {
                proximityStressTimer += dt;
                while (proximityStressTimer >= ProximityStressInterval)
                {
                    proximityStressTimer -= ProximityStressInterval;
                    if (stressBarometer == null) stressBarometer = GetComponent<StressBarometer>();
                    stressBarometer?.AddStress(ProximityStressAmount);
                }
            }
            else if (shouldDecay)
            {
                proximityStressTimer = Mathf.Max(0f, proximityStressTimer - dt * 0.5f);
            }
        }

        private Vector3 ResolvePatrolTarget(Vector3 monsterPos, float dt, out float speed)
        {
            if (arena == null || arena.PatrolWaypoints == null || arena.PatrolWaypoints.Length == 0)
            {
                speed = 0f;
                return monsterPos;
            }

            speed = patrolSpeed;
            Transform wp = arena.PatrolWaypoints[patrolIndex % arena.PatrolWaypoints.Length];
            Vector3 targetPos = wp != null ? wp.position : monsterPos;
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
            return targetPos;
        }

        private bool EvaluateCalmApproach(float flatDist, out float speed)
        {
            // Monster melambat seiring langkah tenang Azril, lalu berhenti diam di depan Azril.
            if (flatDist <= CalmAcceptInteractDistance)
            {
                speed = 0f;
                if (calmPromptRoot != null) calmPromptRoot.SetActive(true);

                // Tekan [E] untuk berdamai dengan kenyataan -> Good Ending.
                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
                    TriggerEnding(FinalChoice.Approach, StoryEnding.Good);
                    return true;
                }
                return false;
            }

            if (calmPromptRoot != null) calmPromptRoot.SetActive(false);
            float slowFactor = Mathf.InverseLerp(CalmAcceptInteractDistance, CalmApproachDetectDistance, flatDist);
            speed = chaseSpeed * Mathf.Lerp(0.15f, 0.55f, slowFactor);
            return false;
        }

        private Vector3 MoveMonsterAlongArena(
            Vector3 monsterPos,
            Vector3 playerPos,
            Vector3 targetPos,
            float speed,
            bool calmApproachActive,
            float dt,
            out Vector3 actualMoved)
        {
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
                // Monster berdiri diam menatap Azril dengan tenang.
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
            actualMoved = monsterObject.transform.position - beforeMove;
            actualMoved.y = 0f;
            return moveStep;
        }

        // =========================================================================
        // Audio Kedekatan, Detak Jantung, & Navigasi Lintasan NavMesh Arena
        // =========================================================================

        private void UpdateChaseHeartbeatAudio(float dt, bool calmApproachActive)
        {
            if (chaseAudio == null || motor == null)
            {
                return;
            }
            if (calmApproachActive)
            {
                // Detak jantung panik perlahan mereda saat Azril berjalan tenang.
                chaseAudio.volume = Mathf.MoveTowards(chaseAudio.volume, 0.04f, 0.25f * dt);
                chaseAudio.pitch = Mathf.MoveTowards(chaseAudio.pitch, 0.82f, 0.25f * dt);
                return;
            }

            float d = Vector3.Distance(monsterObject.transform.position, motor.transform.position);
            float proximity = 1f - Mathf.InverseLerp(2f, 24f, d);
            chaseAudio.volume = Mathf.Lerp(0.10f, 0.36f, proximity);
            chaseAudio.pitch = Mathf.Lerp(0.88f, 1.24f, proximity);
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
                    footstepSource.pitch = Random.Range(0.94f, 1.06f);
                    footstepSource.PlayOneShot(stepClip, Mathf.Lerp(0.18f, maxFootstepVolume, proximity));
                }
            }
        }

        private Vector3 NavigateOnArena(Vector3 from, Vector3 to)
        {
            arenaNavPath ??= new NavMeshPath();
            if (NavMesh.SamplePosition(from, out NavMeshHit hitFrom, 2.5f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(to, out NavMeshHit hitTo, 2.5f, NavMesh.AllAreas))
            {
                if (NavMesh.CalculatePath(hitFrom.position, hitTo.position, NavMesh.AllAreas, arenaNavPath) &&
                    arenaNavPath.status != NavMeshPathStatus.PathInvalid)
                {
                    Vector3[] corners = arenaNavPath.corners;
                    for (int i = 0; i < corners.Length; i++)
                    {
                        Vector3 corner = corners[i];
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
    }
}
