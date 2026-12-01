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
    /// </summary>
    public sealed class EndingPresentationController : MonoBehaviour
    {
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

            Sprite selectedSprite = ending switch
            {
                StoryEnding.Good => goodEndingBackground,
                StoryEnding.Hidden => hiddenEndingBackground,
                _ => badEndingBackground
            };

            bool hasSprite = selectedSprite != null;
            backgroundImage.sprite = selectedSprite;
            backgroundImage.enabled = hasSprite;
            backgroundImage.color = new Color(1f, 1f, 1f, 0f);

            Color targetOverlay = ending == StoryEnding.Good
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

        private void BuildUi()
        {
            if (canvas != null)
            {
                return;
            }

            var root = new GameObject("EndingPresentationUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Layer 1: Gambar Background Ending
            var imgGo = new GameObject("BackgroundImage", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(root.transform, false);
            var imgRect = (RectTransform)imgGo.transform;
            imgRect.anchorMin = Vector2.zero;
            imgRect.anchorMax = Vector2.one;
            imgRect.offsetMin = imgRect.offsetMax = Vector2.zero;
            backgroundImage = imgGo.GetComponent<Image>();
            backgroundImage.preserveAspect = false;
            backgroundImage.color = Color.clear;

            // Layer 2: Lapisan Gelap Tipis agar Teks Tetap Terbaca
            var bgGo = new GameObject("BackdropOverlay", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(root.transform, false);
            var bgRect = (RectTransform)bgGo.transform;
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;
            backdropOverlay = bgGo.GetComponent<Image>();
            backdropOverlay.color = Color.clear;

            headerText = CreateText("EndingTitle", root.transform, "", 42, FontStyle.Bold,
                new Vector2(0f, 190f), new Vector2(1200f, 70f));
            bodyText = CreateText("EndingBody", root.transform, "", 26, FontStyle.Normal,
                new Vector2(0f, 10f), new Vector2(1060f, 280f));
            bodyText.lineSpacing = 1.35f;

            var btnRow = new GameObject("EndingActions", typeof(RectTransform), typeof(CanvasGroup));
            btnRow.transform.SetParent(root.transform, false);
            var rowRect = (RectTransform)btnRow.transform;
            rowRect.anchoredPosition = new Vector2(0f, -240f);
            rowRect.sizeDelta = new Vector2(680f, 64f);
            buttonGroup = btnRow.GetComponent<CanvasGroup>();

            creditsButton = CreateButton(btnRow.transform, "CreditsButton", "Lanjut ke Credits", new Vector2(-165f, 0f),
                () => LoadScene("Assets/_NoRainbowAfter/Scenes/Credits.unity"));
            menuButton = CreateButton(btnRow.transform, "MainMenuButton", "Kembali ke Menu", new Vector2(165f, 0f),
                () => LoadScene("Assets/_NoRainbowAfter/Scenes/MainMenu.unity"));

            canvas.enabled = false;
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

        private static Text CreateText(string name, Transform parent, string text, int size, FontStyle style, Vector2 pos, Vector2 bounds)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = bounds;
            var label = go.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.fontStyle = style;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private static Button CreateButton(Transform parent, string name, string caption, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(280f, 54f);
            var img = go.GetComponent<Image>();
            img.color = new Color(0.16f, 0.25f, 0.27f, 0.94f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var txt = CreateText("Label", go.transform, caption, 22, FontStyle.Normal, Vector2.zero, new Vector2(260f, 44f));
            txt.color = new Color(0.90f, 0.94f, 0.93f, 1f);
            return btn;
        }
    }
}