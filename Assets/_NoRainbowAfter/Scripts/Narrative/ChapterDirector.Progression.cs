namespace NoRainbowAfter.Narrative
{
    /// <summary>
    /// Routing awal bab dan mesin keadaan progres Chapter 2 menuju Chapter 3
    /// (termasuk pencatatan pesan rahasia Ella) pada ChapterDirector.
    /// </summary>
    public sealed partial class ChapterDirector
    {
        // =========================================================================
        // Inisialisasi Awal Bab & State Machine Chapter 2 -> Chapter 3
        // =========================================================================

        private void InitializeChapterStartState(int activeChapter)
        {
            if (activeChapter == 1)
            {
                Complete("C1-01", "Azril", "Apa yang telah aku lakukan...?", "c1_wake");
                return;
            }

            ChapterOneFinished = true;
            if (activeChapter == 2)
            {
                State.ActiveChapter = "Chapter2";
                State.Chapter2Beat = ChapterTwoBeat.None;
            }
            else
            {
                State.Chapter2Beat = ChapterTwoBeat.BoardedBus;
                State.ActiveChapter = "Chapter3";
                if (PreviewChapter == 3)
                {
                    ChapterThreeTransitionRequested?.Invoke();
                }
            }
        }

        public bool RecordEllaMessage()
        {
            if (State == null || State.EllaMessageSent ||
                (State.Chapter2Beat != ChapterTwoBeat.WokeInDorm && State.Chapter2Beat != ChapterTwoBeat.OvertimeRequested))
            {
                return false;
            }
            State.EllaMessageSent = true;
            return true;
        }

        public void EnterChapterThree()
        {
            if (State != null)
            {
                State.ActiveChapter = "Chapter3";
            }
        }

        public bool AdvanceChapterTwo(ChapterTwoBeat next)
        {
            if (!ChapterOneFinished || State == null)
            {
                return false;
            }

            // State machine sah untuk perkembangan alur cerita Chapter 2.
            bool allowed = (State.Chapter2Beat, next) switch
            {
                (ChapterTwoBeat.None, ChapterTwoBeat.WokeInDorm) => true,
                (ChapterTwoBeat.WokeInDorm, ChapterTwoBeat.StayedInBed) => true,
                (ChapterTwoBeat.WokeInDorm, ChapterTwoBeat.OvertimeRequested) => true,
                (ChapterTwoBeat.StayedInBed, ChapterTwoBeat.WokeInDorm) => true,
                (ChapterTwoBeat.OvertimeRequested, ChapterTwoBeat.StreetEntered) => true,
                (ChapterTwoBeat.StreetEntered, ChapterTwoBeat.ShelterReached) => true,
                (ChapterTwoBeat.ShelterReached, ChapterTwoBeat.BoardedBus) => true,
                _ => false
            };
            if (!allowed)
            {
                return false;
            }

            if (next == ChapterTwoBeat.WokeInDorm)
            {
                State.EllaMessageSent = false;
            }
            State.Chapter2Beat = next;
            State.ActiveChapter = next == ChapterTwoBeat.BoardedBus ? "Chapter3" : "Chapter2";
            BeatCompleted?.Invoke($"C2-{(int)next:00}");
            if (next == ChapterTwoBeat.BoardedBus)
            {
                ChapterThreeTransitionRequested?.Invoke();
            }
            return true;
        }
    }
}
