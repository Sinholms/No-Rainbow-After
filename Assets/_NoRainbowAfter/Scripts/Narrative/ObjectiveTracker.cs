using System;
using NoRainbowAfter.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.Narrative
{
    /// <summary>
    /// Menampilkan judul &amp; petunjuk objektif aktif di pojok kiri atas HUD sesuai
    /// bab dan beat cerita saat ini pada ChapterDirector.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 2 file partial class:
    /// 1. ObjectiveTracker.cs (sinkronisasi flag objektif &amp; pemilihan teks panduan per bab)
    /// 2. ObjectiveTracker.Layout.cs (penataan posisi HUD pojok kiri atas &amp; ikon bullet)
    /// </summary>
    public sealed partial class ObjectiveTracker : MonoBehaviour
    {
        // =========================================================================
        // Referensi HUD, Flag Progres, & State Internal
        // =========================================================================

        [SerializeField] private ChapterDirector director;
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private Text objective;
        [SerializeField] private Text hint;

        private static readonly string[] KnownFlags =
        {
            "objective.laptop",
            "objective.book",
            "objective.overtime",
            "objective.doorChecked"
        };

        public event Action<string> ObjectiveCompleted;

        private string chapterTitle;
        private string chapterHint;
        private Text bulletLabel;
        private bool layoutApplied;
        private Vector2 lastObjectivePos;

        // =========================================================================
        // Konfigurasi Publik & Siklus Update Panduan Objektif
        // =========================================================================

        public void SetChapterGuidance(string title, string detail)
        {
            chapterTitle = title;
            chapterHint = detail;
        }

        public void Configure(ChapterDirector source, PlayerInteractor interaction, Text title, Text detail)
        {
            director = source;
            interactor = interaction;
            objective = title;
            hint = detail;
            layoutApplied = false;
        }

        public bool IsCompleted(string flag) =>
            director != null && director.State != null && director.State.HasObjective(flag);

        private void Awake() => EnsureTopLeftObjectiveLayout();

        private void Update()
        {
            EnsureTopLeftObjectiveLayout();
            if (director == null || interactor == null || director.State == null)
            {
                return;
            }

            SyncCompletedObjectiveFlags();

            if (director.State.ActiveChapter == "Chapter3")
            {
                ShowGuidance("???", "");
                return;
            }
            if (director.State.ActiveChapter == "Chapter2")
            {
                ShowChapterTwoGuidance(director.State.Chapter2Beat);
                return;
            }
            if (director.ChapterOneFinished)
            {
                ShowGuidance("", "");
                return;
            }

            ShowChapterOneGuidance();
        }

        private void SyncCompletedObjectiveFlags()
        {
            // Flag interaksi diubah menjadi catatan progres satu kali agar objective tidak tercatat ulang.
            foreach (string flag in KnownFlags)
            {
                if (flag == "objective.overtime" && !director.HasReadOvertimeSlip)
                {
                    continue;
                }
                if (interactor.Flags.Contains(flag) && director.State.CompleteObjective(flag))
                {
                    ObjectiveCompleted?.Invoke(flag);
                }
            }
        }

        private void ShowChapterOneGuidance()
        {
            if (!string.IsNullOrEmpty(chapterTitle))
            {
                if (objective != null) objective.text = chapterTitle;
                if (hint != null) hint.text = chapterHint;
                return;
            }

            if (objective != null)
            {
                objective.text = "Mengerjakan tugas";
            }
            if (hint == null)
            {
                return;
            }

            bool taskDone = interactor.Flags.Contains("objective.laptop") || interactor.Flags.Contains("objective.book");
            if (director.BeatIndex >= 6)
                hint.text = "";
            else if (!taskDone)
                hint.text = "Kerjakan tugas di laptop meja belajar. Arahkan pandangan ke laptop dan tekan E.";
            else if (director.LoopIndex == 0)
                hint.text = "Telusuri lorong, lalu kembali ke kamar.";
            else if (!director.HasReadOvertimeSlip)
                hint.text = "Periksa slip lembur di kamar.";
            else if (director.BeatIndex < 4)
                hint.text = "Buka pintu di ujung lorong, lalu melangkah keluar.";
            else
                hint.text = "Hindari sosok di lorong dan cari tempat sembunyi.";

            UpdateBulletVisibility();
        }

        private void ShowChapterTwoGuidance(ChapterTwoBeat beat)
        {
            // Petunjuk mengikuti beat aktif agar perubahan cerita otomatis memperbarui HUD Chapter 2.
            switch (beat)
            {
                case ChapterTwoBeat.WokeInDorm:
                    ShowGuidance("Kerjakan esai di laptop", "Tekan E di depan laptop untuk mengerjakan esai kuliah.");
                    break;
                case ChapterTwoBeat.StayedInBed:
                    ShowGuidance("", "");
                    break;
                case ChapterTwoBeat.OvertimeRequested:
                    ShowGuidance("Berangkat lembur", "Buka pintu di ujung lorong, lalu melangkah keluar.");
                    break;
                case ChapterTwoBeat.StreetEntered:
                    ShowGuidance("Capai halte dan naik bus", "Jongkok di balik peti dan tunggu sorot senter lewat.");
                    break;
                case ChapterTwoBeat.ShelterReached:
                    ShowGuidance("Naik bus", "Dekati pintu bus dan tekan E.");
                    break;
            }
        }

        private void ShowGuidance(string title, string detail)
        {
            if (objective != null) objective.text = title;
            if (hint != null) hint.text = detail;
            UpdateBulletVisibility();
        }
    }
}
