using System.Collections;
using NoRainbowAfter.Narrative;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Layar epilog layar penuh untuk Good (Reality), Bad, dan Hidden Ending di Chapter 3,
    /// lengkap dengan animasi fade-in Time.unscaledDeltaTime serta tombol menuju Credits atau MainMenu.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 2 file partial class:
    /// 1. EndingPresentationController.cs (tampil epilog, konten teks/latar per ending, &amp; animasi fade-in)
    /// 2. EndingPresentationController.Ui.cs (konstruksi kanvas layar penuh, teks epilog, &amp; tombol aksi)
    /// </summary>
    public sealed partial class EndingPresentationController : MonoBehaviour
    {
        // =========================================================================
        // Konfigurasi Latar Ending & Referensi UI Runtime
        // =========================================================================

        [Header("Ending Backgrounds")]
        [SerializeField] private Sprite goodEndingBackground;
        [SerializeField] private Sprite badEndingBackground;
        [SerializeField] private Sprite hiddenEndingBackground;
        [SerializeField, Range(0f, 1f)] private float darkOverlayOpacity = 0.45f;

        private FirstPersonPlayer player;
        private Canvas canvas;
        private Image backgroundImage;
        private Image backdropOverlay;
        private Text headerText;
        private Text bodyText;
        private Button creditsButton;
        private Button menuButton;
        private CanvasGroup buttonGroup;
        private Coroutine activeRoutine;

        public bool IsShowing { get; private set; }
        public StoryEnding ShownEnding { get; private set; } = StoryEnding.None;

        // =========================================================================
        // Tampil Epilog, Sekuens Fade-In, & Pemuatan Scene Credits / Menu
        // =========================================================================

        public void Show(StoryEnding ending)
        {
            if (IsShowing || ending == StoryEnding.None)
            {
                return;
            }
            player = GetComponent<FirstPersonPlayer>();
            ShownEnding = ending;
            IsShowing = true;

            if (player != null)
            {
                player.SetPaused(false);
                player.SetInspecting(true);
                player.SetTransitionLocked(true);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            BuildUi();
            if (activeRoutine != null) StopCoroutine(activeRoutine);
            activeRoutine = StartCoroutine(PresentSequence(ending));
        }

        private void OnDestroy()
        {
            if (canvas != null)
            {
                Destroy(canvas.gameObject);
            }
        }

        private IEnumerator PresentSequence(StoryEnding ending)
        {
            canvas.enabled = true;
            buttonGroup.alpha = 0f;
            buttonGroup.interactable = false;
            buttonGroup.blocksRaycasts = false;

            ApplyEndingContent(ending, out bool hasSprite, out Color targetOverlay);

            float t = 0f;
            while (t < 1.1f)
            {
                t += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(t / 1.1f);
                if (hasSprite)
                {
                    backgroundImage.color = new Color(1f, 1f, 1f, a);
                }
                backdropOverlay.color = new Color(targetOverlay.r, targetOverlay.g, targetOverlay.b, a * targetOverlay.a);
                yield return null;
            }

            t = 0f;
            while (t < 0.9f)
            {
                t += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(t / 0.9f);
                var hc = headerText.color;
                hc.a = a;
                headerText.color = hc;

                var bc = bodyText.color;
                bc.a = a;
                bodyText.color = bc;
                yield return null;
            }

            buttonGroup.alpha = 1f;
            buttonGroup.interactable = true;
            buttonGroup.blocksRaycasts = true;
            if (EventSystem.current != null && creditsButton != null)
            {
                EventSystem.current.SetSelectedGameObject(creditsButton.gameObject);
            }
        }

        private void ApplyEndingContent(StoryEnding ending, out bool hasSprite, out Color targetOverlay)
        {
            Sprite selectedSprite = ending switch
            {
                StoryEnding.Good => goodEndingBackground,
                StoryEnding.Hidden => hiddenEndingBackground,
                _ => badEndingBackground
            };

            hasSprite = selectedSprite != null;
            backgroundImage.sprite = selectedSprite;
            backgroundImage.enabled = hasSprite;
            backgroundImage.color = new Color(1f, 1f, 1f, 0f);

            targetOverlay = ending == StoryEnding.Good
                ? new Color(0.05f, 0.07f, 0.08f, hasSprite ? darkOverlayOpacity : 0.98f)
                : new Color(0.015f, 0.018f, 0.024f, hasSprite ? darkOverlayOpacity : 0.99f);

            headerText.text = ending switch
            {
                StoryEnding.Good => "GOOD ENDING  —  REALITY",
                StoryEnding.Hidden => "HIDDEN ENDING  —  SEBUAH BALASAN",
                _ => "BAD ENDING"
            };
            headerText.color = ending == StoryEnding.Good
                ? new Color(0.62f, 0.85f, 0.80f, 0f)
                : ending == StoryEnding.Hidden
                    ? new Color(0.78f, 0.86f, 0.92f, 0f)
                    : new Color(0.76f, 0.42f, 0.40f, 0f);

            bodyText.text = ending switch
            {
                StoryEnding.Good =>
                    "''Selamat ya, Azril!''\n\n" +
                    "Begitu ucapan-ucapan yang ia terima di hari wisudanya. Mungkin salah satunya adalah dari seorang yang berharga, yang dengan berat hati ia terima kepergiannya. Bagaimanapun, hidup harus terus berjalan.",
                StoryEnding.Hidden =>
                    "Maafkan Aku, Ella\n\n" +
                    "Aku tak bisa menemuimu. Aku tak bisa menatapmu. Aku tak bisa mengucapkan selamat tinggal. Aku tak bisa menghapus rasa bersalah yang akan melahapku hidup-hidup. Maafkan aku... maafkan aku...\n\n",
                _ =>
                    "Selamat Tinggal dan Selamat Malam\n\n" +
                    "Mungkin semua ini memang kesalahanku."
            };
            bodyText.color = new Color(0.86f, 0.90f, 0.90f, 0f);
        }

        private void LoadScene(string path)
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Application.CanStreamedLevelBeLoaded(path))
            {
                SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
            }
        }
    }
}
