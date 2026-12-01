using UnityEngine;

namespace NoRainbowAfter.Narrative
{
    /// <summary>
    /// Orkestrasi beat Chapter 1 (C1-01..C1-06), pengulangan lorong kos, deteksi slip lembur,
    /// serta pemicu & penyelesaian encounter monster bayangan pada ChapterDirector.
    /// </summary>
    public sealed partial class ChapterDirector
    {
        // =========================================================================
        // Registrasi Encounter & Pencatatan Slip Lembur
        // =========================================================================

        public void SetEncounter(IShadowEncounter provider)
        {
            if (!ReferenceEquals(encounter, provider))
            {
                generation++;
                if (encounterBegun && !resolved)
                {
                    encounterBegun = false;
                }
            }
            if (encounter != null) encounter.Ready -= TryBeginEncounter;
            encounter = provider;
            if (encounter != null) encounter.Ready += TryBeginEncounter;
            TryBeginEncounter();
        }

        // Membatalkan percobaan aktif (mis. tertangkap) tanpa mengulang beat C1-04.
        public void ResetActiveEncounter()
        {
            if (!encounterBegun || resolved)
            {
                return;
            }
            generation++;
            encounterBegun = false;
            TryBeginEncounter();
        }

        private void OnInteraction(string id)
        {
            if (id == "INT_OVERTIME")
            {
                RegisterSlip();
            }
        }

        private void RegisterSlip()
        {
            // Slip hanya valid setelah loop pertama (beat 2); clue kedua dicatat sebelum encounter dimulai.
            if (State == null || BeatIndex != 2 || LoopIndex < 1)
            {
                return;
            }
            State.AddClue("CLUE_02");
            Complete("C1-03", "Azril", "Lembur lagi. Aku hampir lupa.", "c1_slip");
            TryBeginEncounter();
        }

        // =========================================================================
        // Pelacakan Posisi Lorong, Loop Kos, & Resolusi Encounter Chapter 1
        // =========================================================================

        private void Update()
        {
            if (State == null || ChapterOneFinished || playerTransform == null || player == null ||
                player.IsPaused || player.IsInspecting || player.IsUsingLaptop)
            {
                return;
            }
            if (Mathf.Abs(playerTransform.position.x) > 1.3f)
            {
                ResetCrossing();
            }
            else
            {
                SamplePosition(playerTransform.position.z);
            }
            TryBeginEncounter();
        }

        public void SamplePosition(float z)
        {
            if (State == null || ChapterOneFinished || BeatIndex > 4 || player == null ||
                player.IsPaused || player.IsInspecting || player.IsUsingLaptop)
            {
                return;
            }
            bool taskReady = interactor != null &&
                             (interactor.Flags.Contains("objective.laptop") || interactor.Flags.Contains("objective.book"));

            // Batas keluar dan masuk diberi histeresis agar langkah kecil di ambang pintu tidak dihitung satu loop.
            if (!outside && z >= thresholdZ + 1f && taskReady)
            {
                outside = true;
                armed = true;
                TryBeginEncounter();
            }
            else if (outside && z <= thresholdZ - .5f)
            {
                outside = false;
                if (!armed)
                {
                    return;
                }
                armed = false;
                if (BeatIndex < 4 && LoopIndex < 3)
                {
                    LoopIndex++;
                    State.LoopIndex = LoopIndex;
                    LoopChanged?.Invoke(LoopIndex);
                }
                if (BeatIndex == 1)
                {
                    overtimeSlip?.SetAvailable(true);
                    Complete("C1-02", "Azril", "Astaga! Apa yang terjadi disini?!", "c1_loop");
                }
            }
        }

        public void ResetCrossing()
        {
            outside = false;
            armed = false;
        }

        private void TryBeginEncounter()
        {
            // Encounter hanya berjalan di beat 3/4 ketika pemain berada di lorong dan provider siap.
            if (!isActiveAndEnabled || player == null || player.IsPaused || player.IsInspecting || player.IsUsingLaptop ||
                (BeatIndex != 3 && BeatIndex != 4) || !outside || encounterBegun || encounter == null || !encounter.IsReady)
            {
                return;
            }
            encounterBegun = true;
            int token = ++generation;
            var provider = encounter;
            if (BeatIndex == 3)
            {
                Complete("C1-04", "Azril", "Siapa di sana?!", "AUD_C1_SHADOW");
            }
            if (isActiveAndEnabled && token == generation && ReferenceEquals(provider, encounter))
            {
                provider.Begin(response => Resolve(token, response));
            }
        }

        private void Resolve(int token, EncounterResponse response)
        {
            // Abaikan callback lama; hanya Fight atau Hide pada beat respons yang sah.
            if (!isActiveAndEnabled || !encounterBegun || resolved || token != generation || BeatIndex != 4 ||
                (response != EncounterResponse.Fight && response != EncounterResponse.Hide))
            {
                return;
            }
            resolved = true;
            State.Chapter1Response = response;
            Complete("C1-05", "Azril", response == EncounterResponse.Fight ? "Hah... sudah pergi..." : "Apa tadi itu hantu?", "c1_resolve");
            if (!isActiveAndEnabled || token != generation)
            {
                return;
            }
            Complete("C1-06", "", "", "c1_transition");
        }

        public bool FinishChapterOne()
        {
            if (State == null || BeatIndex < 6 || ChapterOneFinished)
            {
                return false;
            }
            ChapterOneFinished = true;
            SetStressFloor(2);
            ChapterTransitionRequested?.Invoke();
            return true;
        }
    }
}
