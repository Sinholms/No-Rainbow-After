using System.Collections;
using NoRainbowAfter.Narrative;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Transisi blackout masuk ke lorong horor ekstensi Chapter 1 dan pemuatan scene Chapter 2
    /// (dengan fallback ke ChapterTwoFlow in-scene bila scene terpisah tidak terdaftar).
    /// </summary>
    public sealed partial class ChapterOneCorridorShift
    {
        // =========================================================================
        // Pergeseran ke Lorong Horor & Transisi Keluar Menuju Chapter 2
        // =========================================================================

        private IEnumerator Shift()
        {
            shifting = true;
            player.SetTransitionLocked(true);

            GameObject root = CreateBlackoutOverlay("Corridor transition", 40, Color.black, out _);

            yield return new WaitForSeconds(.35f);
            Corridor.SetActive(true);
            Physics.SyncTransforms();

            if (motor.TryRestorePose(Entry, Quaternion.Euler(0, 180, 0)))
            {
                Expanded = true;
                lastSafePosition = Entry;
            }
            else
            {
                Corridor.SetActive(false);
                Debug.LogError("[NRA] Horror corridor entry is blocked.");
            }

            yield return new WaitForSeconds(.2f);
            Destroy(root);
            player.SetTransitionLocked(false);
            shifting = false;

            if (Expanded && !arrivalNarrated)
            {
                arrivalNarrated = true;
                GetComponent<SubtitlePlaceholder>()?.ClearQueuedCues();
                director.RequestNarrativeCue(new NarrativeCue("Azril", "Aku di mana? Kenapa aku bisa di sini?", 3.4f, "AUD_C1_CORRIDOR_ARRIVAL"));
                director.RequestNarrativeCue(new NarrativeCue("Azril", "Aku harus menemukan jalan keluar dan pergi kerja.", 3.6f, "AUD_C1_CORRIDOR_FIND_EXIT"));
            }
        }

        public void UseExit()
        {
            if (!shifting && director != null && director.BeatIndex >= 6 && !director.ChapterOneFinished)
            {
                StartCoroutine(ExitToChapterTwo());
            }
        }

        private IEnumerator ExitToChapterTwo()
        {
            shifting = true;
            const string chapterTwoPath = "Assets/_NoRainbowAfter/Scenes/Chapter2.unity";
            if (Application.CanStreamedLevelBeLoaded(chapterTwoPath))
            {
                player?.SetTransitionLocked(true);
                CreateBlackoutOverlay("Chapter 1 Exit Fade", 50, Color.clear, out Image img);

                float t = 0f;
                while (t < 0.38f)
                {
                    t += Time.deltaTime;
                    img.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / 0.38f));
                    yield return null;
                }
                img.color = Color.black;

                LeaveCorridor();
                director.FinishChapterOne();
                ChapterDirector.CarryStateToNextChapter(director.State);
                Time.timeScale = 1f;
                var op = SceneManager.LoadSceneAsync(chapterTwoPath, LoadSceneMode.Single);
                while (op != null && !op.isDone)
                {
                    yield return null;
                }
                yield break;
            }

            yield return chapterTwo.WakeFromChapterOne(LeaveCorridor);
            shifting = false;
        }

        private static GameObject CreateBlackoutOverlay(
            string canvasName,
            int sortingOrder,
            Color initialColor,
            out Image overlayImage)
        {
            var root = new GameObject(canvasName, typeof(Canvas));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var panel = new GameObject("Blackout", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            overlayImage = panel.GetComponent<Image>();
            overlayImage.color = initialColor;
            overlayImage.raycastTarget = false;
            return root;
        }
    }
}
