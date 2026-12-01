using System;
using UnityEngine;

namespace NoRainbowAfter.Interaction
{
    /// <summary>
    /// Bank kalimat kuliah, evaluasi ketikan per karakter, penilaian kiriman bagian
    /// tugas/esai, serta pencatatan flag progres objektif pada LaptopTypingMinigame.
    /// </summary>
    public sealed partial class LaptopTypingMinigame
    {
        // =========================================================================
        // Bank Kalimat Kuliah & Kurva Batas Waktu
        // =========================================================================

        public static float GetTimeLimitForSentence(int completedCount) => completedCount switch
        {
            <= 0 => 60f,
            1 => 52.5f,
            2 => 45f,
            3 => 37.5f,
            _ => MinSentenceTimeLimit
        };

        private static readonly string[] CollegeSentenceBank =
        {
            "laporan praktikum grafika komputer harus dikumpulkan malam ini",
            "revisi bab metodologi penelitian masih kurang referensi jurnal",
            "jadwal kuliah semester lima bentrok dengan lembur kerja lagi",
            "implementasi shader kamera dan pencahayaan ruang harus diuji",
            "analisis struktur data dan algoritma membutuhkan evaluasi ulang",
            "batas waktu pengumpulan tugas besar kuliah tidak diperpanjang"
        };

        private static readonly string[] RandomTopicSuffixes =
        {
            "sebelum pukul dua belas",
            "untuk evaluasi dosen pembimbing",
            "agar nilai semester tidak turun",
            "meski waktu istirahat hampir habis"
        };

        // =========================================================================
        // Pemrosesan Karakter Ketikan & Pengiriman Bagian Tugas / Esai
        // =========================================================================

        // Karakter dibandingkan dengan posisi yang sama pada kalimat target.
        public void ProcessTypedCharacter(char c)
        {
            if (!IsActive || Time.frameCount == openedFrame)
            {
                return;
            }

            if (c == '\b')
            {
                if (CurrentInput.Length > 0)
                {
                    CurrentInput = CurrentInput.Substring(0, CurrentInput.Length - 1);
                    PlayTypingSound();
                    RefreshUi();
                }
                return;
            }

            if (char.IsControl(c) || CurrentInput.Length >= TargetSentence.Length + 12)
            {
                return;
            }

            int idx = CurrentInput.Length;
            bool isCorrect = idx < TargetSentence.Length &&
                             char.ToLowerInvariant(c) == char.ToLowerInvariant(TargetSentence[idx]);
            CurrentInput += c;
            PlayTypingSound();

            if (!isCorrect)
            {
                stressBarometer?.AddStress(TypoStressPenalty);
                PlayErrorSound();
                if (feedbackLabel != null)
                {
                    feedbackLabel.text = "<color=#FF5555>Periksa huruf yang merah.</color>";
                }
            }
            else if (feedbackLabel != null && CurrentInput.Length == TargetSentence.Length)
            {
                feedbackLabel.text = "<color=#9EE6A0>Kalimat lengkap! Tekan [ENTER] untuk mengirim.</color>";
            }

            RefreshUi();
        }

        // Nilai ketikan saat Enter atau waktu habis, lalu lanjutkan sesuai mode (Tugas / Esai).
        public void SubmitInput(bool fromTimeout = false)
        {
            if (!IsActive)
            {
                return;
            }
            SubmittedAttempts++;

            bool exactMatch = string.Equals(CurrentInput, TargetSentence, StringComparison.OrdinalIgnoreCase);
            // Pada tugas biasa, kalimat tepat tetap dihitung saat waktu habis. Esai harus dikirim sebelum itu.
            bool passed = exactMatch && (!IsEssay || !fromTimeout);
            float penalty = fromTimeout ? TimeoutStressPenalty : IncompleteSubmitStressPenalty;
            if (!passed)
            {
                stressBarometer?.AddStress(penalty);
            }

            if (IsEssay)
            {
                SubmitEssaySection(passed, fromTimeout);
                return;
            }

            if (exactMatch)
            {
                CompletedSentences++;
                MarkObjectiveProgress();
                PlaySubmitSound();
                SentenceSubmitted?.Invoke(true);

                if (CompletedSentences >= RequiredSentences)
                {
                    CloseLaptop();
                    return;
                }

                if (feedbackLabel != null)
                {
                    feedbackLabel.text = "<color=#8BE78B>Bagian terkirim.</color>";
                }
            }
            else
            {
                PlayErrorSound();
                if (feedbackLabel != null)
                {
                    feedbackLabel.text = fromTimeout
                        ? "<color=#FF5555>Waktu habis. Lanjut ke bagian berikutnya.</color>"
                        : "<color=#FF5555>Bagian belum tepat. Perbaiki sebelum waktu habis.</color>";
                }
                SentenceSubmitted?.Invoke(false);
            }

            LoadNextSentence();
            RefreshUi();
        }

        private void SubmitEssaySection(bool passed, bool fromTimeout)
        {
            if (!passed && !fromTimeout)
            {
                PlayErrorSound();
                feedbackLabel.text = "<color=#FF5555>Bagian belum tepat. Perbaiki sebelum waktu habis.</color>";
                SentenceSubmitted?.Invoke(false);
                return;
            }

            if (passed)
            {
                CompletedSentences++;
                PlaySubmitSound();
            }
            else
            {
                PlayErrorSound();
            }

            JudgedEssaySections++;
            if (IsEssayComplete)
            {
                CloseLaptop();
                SentenceSubmitted?.Invoke(passed);
                EssayFinished?.Invoke(CompletedSentences);
                return;
            }

            feedbackLabel.text = passed
                ? "<color=#8BE78B>Bagian terkirim.</color>"
                : "<color=#FF5555>Waktu habis. Lanjut ke bagian berikutnya.</color>";
            LoadNextSentence();
            RefreshUi();
            SentenceSubmitted?.Invoke(passed);
        }

        // Setelah jumlah kalimat objektif tercapai, simpan flag dan kirim pemberitahuan.
        private void MarkObjectiveProgress()
        {
            if (activeInteractor == null)
            {
                return;
            }
            if (CompletedSentences >= RequiredSentencesForObjective)
            {
                activeInteractor.Flags.Set("objective.laptop");
                activeInteractor.Flags.Set("objective.book");
                activeInteractor.NotifyInteraction(StableId);
            }
        }

        private void LoadNextSentence()
        {
            CurrentInput = string.Empty;
            if (IsEssay)
            {
                TargetSentence = essaySections[JudgedEssaySections];
                CurrentSentenceTimeLimit = RemainingTime = EssaySectionSeconds;
                return;
            }

            string baseSentence = CollegeSentenceBank[sentenceIndex % CollegeSentenceBank.Length];
            TargetSentence = baseSentence;
            if (sentenceIndex >= CollegeSentenceBank.Length)
            {
                string extra = RandomTopicSuffixes[(sentenceIndex / CollegeSentenceBank.Length) % RandomTopicSuffixes.Length];
                TargetSentence += " " + extra;
            }
            sentenceIndex++;
            CurrentSentenceTimeLimit = GetTimeLimitForSentence(CompletedSentences);
            RemainingTime = CurrentSentenceTimeLimit;
        }
    }
}
