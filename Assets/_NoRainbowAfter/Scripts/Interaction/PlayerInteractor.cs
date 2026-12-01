using NoRainbowAfter.Player;
using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.Interaction
{
    /// <summary>
    /// Mencari objek IInteractable di arah pandang kamera (Physics.RaycastAll jarak 2.3m),
    /// menampilkan titik bidik &amp; prompt "[E] ...", serta membuka panel inspeksi catatan/foto.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 2 file partial class:
    /// 1. PlayerInteractor.cs (deteksi raycast target, fokus, aksi interaksi, &amp; buka/tutup inspeksi)
    /// 2. PlayerInteractor.Ui.cs (konstruksi kanvas reticle, prompt, &amp; tata letak panel inspeksi)
    /// </summary>
    [RequireComponent(typeof(FirstPersonPlayer))]
    public sealed partial class PlayerInteractor : MonoBehaviour
    {
        // =========================================================================
        // Konstanta, Referensi UI, Flag Objektif, & State Fokus
        // =========================================================================

        public const float Reach = 2.3f;

        [SerializeField] private Camera viewCamera;

        private FirstPersonPlayer player;
        private IInteractable focused;
        private Canvas canvas;
        private Text reticle;
        private Text prompt;
        private Text heading;
        private Text body;
        private RawImage inspectionPhoto;
        private GameObject overlay;

        public IObjectiveFlags Flags { get; set; } = new SessionObjectiveFlags();
        public event System.Action<string> InteractionCompleted;

        public bool IsInspecting => overlay != null && overlay.activeSelf;
        public IInteractable Focused => focused;

        public void NotifyInteraction(string stableId) => InteractionCompleted?.Invoke(stableId);

        // =========================================================================
        // Siklus Hidup & Pelacakan Raycast Target Interaksi
        // =========================================================================

        private void Awake()
        {
            player = GetComponent<FirstPersonPlayer>();
            if (viewCamera == null)
            {
                viewCamera = GetComponentInChildren<Camera>();
            }
            BuildUi();
        }

        private void OnEnable()
        {
            if (player != null)
            {
                player.InteractRequested += Interact;
                player.CloseInspectRequested += OnCloseInspectRequested;
            }
            if (canvas != null)
            {
                canvas.enabled = true;
            }
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.InteractRequested -= Interact;
                player.CloseInspectRequested -= OnCloseInspectRequested;
                CloseInspection();
            }
            SetFocus(null);
            if (canvas != null)
            {
                canvas.enabled = false;
            }
        }

        private void OnCloseInspectRequested()
        {
            if (player != null && !player.IsPaused && !player.IsUsingLaptop && !player.IsBreathing)
            {
                CloseInspection();
            }
        }

        private void Update()
        {
            if (canvas != null)
            {
                canvas.enabled = !player.IsPaused;
            }
            bool showWorldUi = !player.IsPaused && !player.IsInspecting && !player.IsUsingLaptop &&
                               !player.IsBreathing && !player.IsTransitionLocked && !player.IsGrappled;
            reticle.enabled = showWorldUi;
            prompt.enabled = showWorldUi;

            if (!showWorldUi || viewCamera == null)
            {
                SetFocus(null);
                return;
            }
            if (player.IsHiding)
            {
                SetFocus(null);
                prompt.text = "[E] Keluar lemari";
                return;
            }

            SetFocus(FindTarget(new Ray(viewCamera.transform.position, viewCamera.transform.forward), transform));
        }

        // =========================================================================
        // Pencarian Raycast, Fokus, & Buka/Tutup Panel Inspeksi
        // =========================================================================

        // Sinar kamera berhenti di collider padat terdekat sehingga tombol E tidak menembus dinding.
        public static IInteractable FindTarget(Ray ray, Transform ignoredRoot = null)
        {
            var hits = Physics.RaycastAll(ray, Reach, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider closest = null;

            foreach (var hit in hits)
            {
                if (ignoredRoot != null && hit.collider.transform.IsChildOf(ignoredRoot))
                {
                    continue;
                }
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    closest = hit.collider;
                }
            }
            return closest != null ? closest.GetComponentInParent<IInteractable>() : null;
        }

        private void SetFocus(IInteractable next)
        {
            if (next != null && !(next is IHiddenInteractable) && string.IsNullOrEmpty(next.Prompt))
            {
                next = null;
            }
            if (!ReferenceEquals(focused, next))
            {
                focused?.SetFocused(false);
                focused = next;
                focused?.SetFocused(true);
            }
            bool showPrompt = focused != null && !string.IsNullOrEmpty(focused.Prompt);
            if (reticle != null) reticle.color = showPrompt ? Color.white : new Color(1, 1, 1, .65f);
            if (prompt != null) prompt.text = showPrompt ? "[E] " + focused.Prompt : "";
        }

        public void Interact()
        {
            if (player.IsPaused || player.IsInspecting || player.IsUsingLaptop ||
                player.IsBreathing || player.IsHiding || player.IsTransitionLocked || player.IsGrappled || viewCamera == null)
            {
                return;
            }
            SetFocus(FindTarget(new Ray(viewCamera.transform.position, viewCamera.transform.forward), transform));
            focused?.Interact(this);
        }

        public void ShowInspection(string title, string text, Texture2D photo = null)
        {
            SetFocus(null);
            reticle.enabled = false;
            prompt.enabled = false;

            ApplyInspectionLayout(title, text, photo);

            overlay.SetActive(true);
            player.SetInspecting(true);
        }

        public bool CloseInspection()
        {
            if (!IsInspecting)
            {
                return false;
            }
            overlay.SetActive(false);
            player.SetInspecting(false);
            return true;
        }
    }
}
