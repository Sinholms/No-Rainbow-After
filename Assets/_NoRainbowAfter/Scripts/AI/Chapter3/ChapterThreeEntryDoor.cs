using System;
using NoRainbowAfter.Interaction;
using NoRainbowAfter.Player;
using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Satu-satunya pintu di ujung lorong pembuka Chapter 3.
    /// Pemain membuka pintu dengan [E] untuk masuk ke ruangan arena basemen; setelah melewati
    /// ambang pintu, pintu membanting tertutup &amp; terkunci permanen di belakang pemain,
    /// lalu memicu event EnteredArena untuk memulai pengejaran monster Chapter 3.
    ///
    /// [GRAFIKA KOMPUTER &amp; AUDIO PROSEDURAL]
    /// - Rotasi lokal engsel DoorHinge diinterpolasi mulus dengan Mathf.MoveTowards saat terbuka/membanting.
    /// - CreateCreakClip &amp; CreateSlamClip menyintesis efek suara derit pintu dan bantingan logam
    ///   langsung melalui AudioClip.Create secara prosedural.
    /// </summary>
    public sealed class ChapterThreeEntryDoor : MonoBehaviour, IInteractable
    {
        public Transform DoorHinge;
        public BoxCollider SealCollider;

        private Transform playerTransform;
        private FirstPersonPlayer player;
        private AudioSource audioSource;
        private AudioClip openClip;
        private AudioClip slamClip;
        private float currentAngle;

        public string StableId => "INT_C3_ENTRY_DOOR";
        public string DisplayName => "Pintu ruangan";
        public string Prompt => IsLockedShut ? "Pintu terkunci rapat" : (IsOpen ? null : "Buka pintu");

        public bool IsOpen { get; private set; }
        public bool IsLockedShut { get; private set; }

        public event Action EnteredArena;

        public void SetFocused(bool focused) { }

        public void ResetDoor()
        {
            IsOpen = false;
            IsLockedShut = false;
            currentAngle = 0f;
            playerTransform = null;
            player = null;
            if (DoorHinge != null)
            {
                DoorHinge.localRotation = Quaternion.identity;
            }
            if (SealCollider != null)
            {
                SealCollider.enabled = false;
            }
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (IsOpen || IsLockedShut || interactor == null)
            {
                return;
            }

            playerTransform = interactor.transform;
            player = interactor.GetComponent<FirstPersonPlayer>();
            if (player != null && (player.IsPaused || player.IsInspecting || player.IsTransitionLocked))
            {
                return;
            }

            IsOpen = true;
            PlayDoorSound(open: true);
        }

        private void LateUpdate()
        {
            if (player != null && (player.IsPaused || player.IsTransitionLocked))
            {
                return;
            }

            if (IsOpen && !IsLockedShut)
            {
                currentAngle = Mathf.MoveTowards(currentAngle, 96f, 225f * Time.deltaTime);
                if (DoorHinge != null)
                {
                    // Rotasi negatif pada sumbu Y mengayunkan daun pintu ke dalam (+Z).
                    DoorHinge.localRotation = Quaternion.Euler(0f, -currentAngle, 0f);
                }

                if (playerTransform != null)
                {
                    Vector3 localPos = transform.InverseTransformPoint(playerTransform.position);
                    bool passedLeaf = localPos.z >= 1.65f || (localPos.z >= 1.25f && Mathf.Abs(localPos.x) > 0.90f);
                    if (passedLeaf)
                    {
                        LockDoorBehindPlayer();
                    }
                }
            }
            else if (IsLockedShut && currentAngle > 0.01f)
            {
                currentAngle = Mathf.MoveTowards(currentAngle, 0f, 540f * Time.deltaTime);
                if (DoorHinge != null)
                {
                    DoorHinge.localRotation = Quaternion.Euler(0f, -currentAngle, 0f);
                }
            }
        }

        private void LockDoorBehindPlayer()
        {
            IsOpen = false;
            IsLockedShut = true;
            if (SealCollider != null)
            {
                SealCollider.enabled = true;
            }
            PlayDoorSound(open: false);
            EnteredArena?.Invoke();
        }

        private void PlayDoorSound(bool open)
        {
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0.7f;
                audioSource.minDistance = 2f;
                audioSource.maxDistance = 20f;
            }

            if (open)
            {
                if (openClip == null) openClip = CreateCreakClip();
                audioSource.PlayOneShot(openClip, 0.55f);
            }
            else
            {
                if (slamClip == null) slamClip = CreateSlamClip();
                audioSource.PlayOneShot(slamClip, 0.85f);
            }
        }

        private static AudioClip CreateCreakClip()
        {
            const int rate = 22050;
            int count = Mathf.RoundToInt(rate * 0.45f);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Sin(Mathf.PI * (t / 0.45f));
                float freq = Mathf.Lerp(175f, 128f, t / 0.45f);
                float sample = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.45f +
                                Mathf.Sin(2f * Mathf.PI * freq * 2.13f * t) * 0.25f) * env;
                data[i] = Mathf.Clamp(sample * 0.75f, -1f, 1f);
            }
            var clip = AudioClip.Create("C3DoorCreak", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSlamClip()
        {
            const int rate = 22050;
            int count = Mathf.RoundToInt(rate * 0.52f);
            var data = new float[count];
            var rng = new System.Random(42);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float thud = Mathf.Exp(-t * 15f) * Mathf.Sin(2f * Mathf.PI * 62f * t) * 0.85f;
                float clang = Mathf.Exp(-t * 24f) * ((float)rng.NextDouble() * 2f - 1f) * 0.42f;
                float latch = t > 0.14f && t < 0.22f
                    ? Mathf.Exp(-(t - 0.14f) * 55f) * Mathf.Sin(2f * Mathf.PI * 520f * (t - 0.14f)) * 0.35f
                    : 0f;
                data[i] = Mathf.Clamp(thud + clang + latch, -1f, 1f);
            }
            var clip = AudioClip.Create("C3DoorSlam", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (openClip != null) Destroy(openClip);
            if (slamClip != null) Destroy(slamClip);
        }
    }
}
