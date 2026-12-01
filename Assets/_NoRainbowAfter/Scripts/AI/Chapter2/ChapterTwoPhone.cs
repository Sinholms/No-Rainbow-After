using System;
using NoRainbowAfter.Interaction;
using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Properti interaktif tersembunyi ponsel Azril di kamar kos (Chapter 2) untuk membaca
    /// draf pesan kepada Ella dan menentukan cabang menuju Hidden Ending / Bad Ending.
    ///
    /// [TEKNIS KODING]
    /// - Mengimplementasikan IHiddenInteractable: dapat di-raycast tanpa memunculkan prompt di crosshair.
    /// - Callback Func&lt;bool&gt; sendMessage menghubungkan aksi UI langsung ke ChapterDirector/GameState.
    /// - Dipecah menjadi 2 file partial class:
    ///   1. ChapterTwoPhone.cs (state ponsel, pembuatan prop di meja, &amp; siklus buka/kirim pesan)
    ///   2. ChapterTwoPhone.UiAndProps.cs (antarmuka chat Ella/lembur &amp; properti 3D URP/Lit)
    /// </summary>
    public sealed partial class ChapterTwoPhone : MonoBehaviour, IHiddenInteractable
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
    }
}
