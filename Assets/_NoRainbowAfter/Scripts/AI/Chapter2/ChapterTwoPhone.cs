using System;
using NoRainbowAfter.Interaction;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Properti interaktif tersembunyi ponsel Azril di kamar kos (Chapter 2) untuk membaca
    /// draf pesan kepada Ella dan menentukan cabang menuju Hidden Ending / Bad Ending.
    ///
    /// [GRAFIKA KOMPUTER]
    /// - BuildProps() menyusun bodi & layar ponsel prosedural dengan material URP/Lit
    ///   serta kanal Emissive (_EMISSION) agar layar ponsel tetap bercahaya redup di kamar gelap.
    /// - BuildUi() membangun kanvas ScreenSpaceOverlay dengan CanvasScaler adaptif (1920x1080).
    ///
    /// [TEKNIS KODING]
    /// - Mengimplementasikan IHiddenInteractable: dapat di-raycast tanpa memunculkan prompt di crosshair.
    /// - Callback Func&lt;bool&gt; sendMessage menghubungkan aksi UI langsung ke ChapterDirector/GameState.
    /// </summary>
    public sealed class ChapterTwoPhone : MonoBehaviour, IHiddenInteractable
    {
        // =========================================================================
        // Konstanta Pesan & Status Internal
        // =========================================================================

        private const string Draft = "El, maaf ya. Aku kangen denger suara kamu. Aku masih ingat janji kita buat wisuda bareng.";

        private FirstPersonPlayer player;
        private Func<bool> sendMessage;
        private Action onDraftRead;
        private Canvas canvas;
        private Text contactNameLabel;
        private Text contactSubLabel;
        private GameObject draftPanel;
        private GameObject sentPanel;
        private GameObject overtimePanel;
        private Text overtimeSenderLabel;
        private Text overtimeMessageLabel;
        private Button declineButton;
        private Button closeButton;
        private Material caseMaterial;
        private Material displayMaterial;
        private bool open;
        private bool sent;
        private bool overtimeMode;
        private int openedFrame = -1;

        public string StableId => "INT_C2_PHONE";
        public string DisplayName => "Ponsel Azril";
        public string Prompt => null;

        public void SetFocused(bool focused) { }

        // =========================================================================
        // Pembuatan Objek di Kamar & Interaksi Pemain
        // =========================================================================

        public static ChapterTwoPhone Create(Transform laptop, FirstPersonPlayer owner, Func<bool> onSend, Action onReadDraft)
        {
            var prop = new GameObject("C2 Phone", typeof(BoxCollider), typeof(ChapterTwoPhone));
            prop.transform.SetParent(laptop.parent, false);
            prop.transform.SetPositionAndRotation(laptop.position + new Vector3(.30f, 0f, -.01f), Quaternion.Euler(0f, 12f, 0f));

            var collider = prop.GetComponent<BoxCollider>();
            collider.center = Vector3.up * .014f;
            collider.size = new Vector3(.12f, .03f, .18f);

            var phone = prop.GetComponent<ChapterTwoPhone>();
            phone.player = owner;
            phone.sendMessage = onSend;
            phone.onDraftRead = onReadDraft;
            phone.BuildProps();
            return phone;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (open || player.IsPaused || player.IsInspecting || player.IsTransitionLocked || player.IsUsingLaptop)
            {
                return;
            }
            if (canvas == null)
            {
                BuildUi();
            }
            overtimeMode = false;
            open = true;
            openedFrame = Time.frameCount;
            player.SetInspecting(true);
            player.CloseInspectRequested += Close;
            onDraftRead?.Invoke();
            RefreshUi();
        }

        /// <summary>
        /// Menampilkan notifikasi pesan lembur menggunakan tampilan UI ponsel yang sama
        /// tanpa mengubah mekanik tersembunyi chat Ella di meja.
        /// </summary>
        public void ShowOvertimeNotification(string senderTitle, string messageBody)
        {
            if (player == null)
            {
                return;
            }
            if (canvas == null)
            {
                BuildUi();
            }
            if (open)
            {
                Dismiss();
            }

            overtimeMode = true;
            open = true;
            openedFrame = Time.frameCount;
            if (overtimeSenderLabel != null)
            {
                overtimeSenderLabel.text = string.IsNullOrWhiteSpace(senderTitle) ? "Tempat Kerja" : senderTitle;
            }
            if (overtimeMessageLabel != null)
            {
                overtimeMessageLabel.text = messageBody ?? string.Empty;
            }

            player.SetInspecting(true);
            player.CloseInspectRequested += Close;
            RefreshUi();
        }

        public void ResetMessage() => sent = false;

        public bool TrySendMessage()
        {
            if (!open || overtimeMode || sent || player.IsPaused || !sendMessage())
            {
                return false;
            }
            sent = true;
            RefreshUi();
            return true;
        }

        // =========================================================================
        // Siklus Update & Penutupan UI
        // =========================================================================

        private void Update()
        {
            if (open)
            {
                canvas.enabled = !player.IsPaused;
            }
        }

        private void Close()
        {
            if (player.IsPaused || Time.frameCount == openedFrame)
            {
                return;
            }
            Dismiss();
        }

        private void Dismiss()
        {
            if (!open)
            {
                return;
            }
            open = false;
            overtimeMode = false;
            if (player != null)
            {
                player.CloseInspectRequested -= Close;
                player.SetInspecting(false);
            }
            if (canvas != null)
            {
                canvas.enabled = false;
            }
        }

        private void OnDisable() => Dismiss();

        private void OnDestroy()
        {
            Destroy(caseMaterial);
            Destroy(displayMaterial);
        }

        // =========================================================================
        // Konstruksi & Pembaruan UI Chat Ella & Notifikasi Lembur (ScreenSpaceOverlay)
        // =========================================================================

        private void RefreshUi()
        {
            canvas.enabled = open && !player.IsPaused;

            if (contactNameLabel != null)
            {
                contactNameLabel.text = overtimeMode
                    ? (overtimeSenderLabel != null ? overtimeSenderLabel.text : "Tempat Kerja")
                    : "Ella";
            }
            if (contactSubLabel != null)
            {
                contactSubLabel.text = overtimeMode ? "Pesan masuk  ·  Baru saja" : "";
                contactSubLabel.enabled = overtimeMode;
            }

            draftPanel.SetActive(!overtimeMode && !sent);
            sentPanel.SetActive(!overtimeMode && sent);
            if (overtimePanel != null)
            {
                overtimePanel.SetActive(overtimeMode);
            }

            if (canvas.enabled && EventSystem.current != null)
            {
                var target = overtimeMode ? closeButton : (!sent ? declineButton : closeButton);
                if (target != null)
                {
                    EventSystem.current.SetSelectedGameObject(target.gameObject);
                }
            }
        }

        private void BuildUi()
        {
            var root = new GameObject("Ella Chat", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 28;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;

            var backdrop = Panel(root.transform, "Backdrop", Vector2.zero, Vector2.zero, new Color(.018f, .024f, .033f, .96f));
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;

            var frame = Panel(backdrop, "Messages", Vector2.zero, new Vector2(776f, 744f), new Color(.056f, .076f, .091f));
            var header = Panel(frame, "Contact", new Vector2(0f, 327f), new Vector2(776f, 90f), new Color(.09f, .13f, .16f));
            contactNameLabel = Label(header, "Contact Name", "Ella", new Vector2(-132f, 8f), new Vector2(440f, 44f), 34, TextAnchor.MiddleLeft);
            contactSubLabel = Label(header, "Contact Sub", "", new Vector2(-132f, -22f), new Vector2(440f, 24f), 17, TextAnchor.MiddleLeft);
            contactSubLabel.color = new Color(.61f, .75f, .77f);
            contactSubLabel.enabled = false;
            closeButton = Button(header, "Close", "Tutup [F]", new Vector2(264f, 0f), new Vector2(162f, 48f), Close);

            var draft = Panel(frame, "Draft", new Vector2(0f, -227f), new Vector2(704f, 214f), new Color(.09f, .14f, .16f));
            draftPanel = draft.gameObject;
            Label(draft, "Draft Text", Draft, new Vector2(0f, 30f), new Vector2(642f, 100f), 28, TextAnchor.MiddleLeft);
            declineButton = Button(draft, "DoNotSend", "Jangan kirim", new Vector2(-110f, -60f), new Vector2(240f, 54f), Close);
            declineButton.image.color = new Color(.13f, .19f, .22f);
            Button(draft, "Send", "Kirim", new Vector2(225f, -60f), new Vector2(224f, 54f), () => TrySendMessage());

            var bubble = Panel(frame, "Sent Message", new Vector2(53f, -254f), new Vector2(598f, 168f),
                new Color(.115f, .223f, .22f));
            sentPanel = bubble.gameObject;
            var sender = Label(bubble, "Sender", "Azril", new Vector2(0f, 58f), new Vector2(550f, 28f), 19, TextAnchor.MiddleLeft);
            sender.color = new Color(.61f, .75f, .77f);
            Label(bubble, "Message", Draft, new Vector2(0f, 6f), new Vector2(550f, 76f), 24, TextAnchor.MiddleLeft);
            var status = Label(bubble, "Send Status", "✓", new Vector2(252f, -56f), new Vector2(46f, 25f), 20, TextAnchor.MiddleRight);
            status.color = new Color(.61f, .75f, .77f);

            // Panel pesan masuk dari tempat kerja (notifikasi lembur) bergaya layar ponsel yang sama.
            var overtime = Panel(frame, "Overtime Message", new Vector2(-53f, 120f), new Vector2(610f, 198f),
                new Color(.11f, .165f, .20f));
            overtimePanel = overtime.gameObject;
            overtimeSenderLabel = Label(overtime, "Sender", "Tempat Kerja", new Vector2(0f, 68f), new Vector2(560f, 28f), 20, TextAnchor.MiddleLeft);
            overtimeSenderLabel.color = new Color(.88f, .74f, .50f);
            overtimeMessageLabel = Label(overtime, "Message", "", new Vector2(0f, -4f), new Vector2(560f, 102f), 25, TextAnchor.MiddleLeft);
            var timeTag = Label(overtime, "Timestamp", "21:42", new Vector2(246f, -72f), new Vector2(68f, 24f), 17, TextAnchor.MiddleRight);
            timeTag.color = new Color(.61f, .75f, .77f);
            overtimePanel.SetActive(false);
        }

        private static Button Button(Transform parent, string name, string title, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction click)
        {
            var panel = Panel(parent, name, position, size, new Color(.19f, .37f, .36f));
            var image = panel.GetComponent<Image>();
            image.raycastTarget = true;
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            Label(panel, "Label", title, Vector2.zero, size, 22, TextAnchor.MiddleCenter);
            return button;
        }

        private static Text Label(Transform parent, string name, string value, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            var text = Rect(parent, name, position, size).gameObject.AddComponent<Text>();
            text.text = value;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = new Color(.93f, .95f, .96f);
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform Panel(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var rect = Rect(parent, name, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        // =========================================================================
        // Visual 3D Prosedural Ponsel (URP/Lit + Emission Layar)
        // =========================================================================

        private void BuildProps()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            caseMaterial = new Material(shader) { color = new Color(.025f, .031f, .043f) };
            displayMaterial = new Material(shader) { color = new Color(.20f, .39f, .46f) };
            displayMaterial.EnableKeyword("_EMISSION");
            displayMaterial.SetColor("_EmissionColor", new Color(.10f, .33f, .38f));

            PhonePiece("Case", new Vector3(0f, .008f, 0f), new Vector3(.083f, .016f, .156f), caseMaterial);
            PhonePiece("Screen", new Vector3(0f, .017f, 0f), new Vector3(.075f, .004f, .142f), displayMaterial);
        }

        private void PhonePiece(string name, Vector3 position, Vector3 scale, Material material)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = name;
            piece.transform.SetParent(transform, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;

            // Collider pada anak dilepas karena raycast cukup memakai BoxCollider induk.
            var collider = piece.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            piece.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
