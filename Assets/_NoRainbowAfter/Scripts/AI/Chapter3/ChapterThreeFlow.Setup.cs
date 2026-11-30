using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Pemunculan monster bayangan beserta rig animasinya, audio detak jantung/langkah/bisikan kejaran,
    /// serta UI penghitung mundur 2 menit samar, grapple QTE, dan calm approach prompt pada ChapterThreeFlow.
    /// </summary>
    public sealed partial class ChapterThreeFlow
    {
        private void SpawnMonster()
        {
            if (monsterObject != null)
            {
                Destroy(monsterObject);
            }

            Vector3 spawnPos = arena.MonsterSpawn != null
                ? arena.MonsterSpawn.position
                : arena.transform.position + new Vector3(0f, 0.12f, 19.5f);
            Quaternion spawnRot = arena.MonsterSpawn != null
                ? arena.MonsterSpawn.rotation
                : Quaternion.Euler(0f, 180f, 0f);

            monsterObject = new GameObject("C3_ShadowMonster", typeof(CharacterController));
            monsterObject.transform.SetPositionAndRotation(spawnPos, spawnRot);
            monsterController = monsterObject.GetComponent<CharacterController>();
            monsterController.radius = 0.34f;
            monsterController.height = 2.0f;
            monsterController.center = new Vector3(0f, 1.0f, 0f);

            // Prioritas visual: prefab khusus Chapter 3 (di dalam VisualWrapper agar ShadowMotionPlayback
            // mendapat facingRoot tepat ke monsterObject), lalu fallback ke scene Chapter 1 atau Resources.
            Transform visualWrapper = null;
            if (monsterVisualPrefab != null)
            {
                var wrapper = new GameObject("VisualWrapper");
                wrapper.transform.SetParent(monsterObject.transform, false);
                var cloned = Instantiate(monsterVisualPrefab, wrapper.transform);
                cloned.SetActive(true);
                visualWrapper = wrapper.transform;
            }
            else
            {
                var existingController = FindAnyObjectByType<ShadowEncounterController>(FindObjectsInactive.Include);
                if (existingController != null && existingController.transform.childCount > 0)
                {
                    var cloned = Instantiate(existingController.transform.GetChild(0).gameObject, monsterObject.transform);
                    cloned.SetActive(true);
                    visualWrapper = cloned.transform;
                }
                else
                {
                    var motionPrefab = Resources.Load<GameObject>("C1ShadowMotion");
                    if (motionPrefab != null)
                    {
                        var cloned = Instantiate(motionPrefab, monsterObject.transform);
                        visualWrapper = cloned.transform;
                    }
                }
            }

            if (visualWrapper != null)
            {
                monsterVisual = monsterObject.AddComponent<ShadowPlaceholderVisual>();
                monsterVisual.Configure(visualWrapper, null);
                monsterVisual.SetVisible(true);
                monsterVisual.ResetPostureImmediate();
            }
        }

        private void StartChaseAudio()
        {
            if (chaseAudio == null)
            {
                chaseAudio = gameObject.AddComponent<AudioSource>();
                chaseAudio.playOnAwake = false;
                chaseAudio.loop = true;
                chaseAudio.spatialBlend = 0f;
                chaseAudio.volume = 0.14f;

                const int rate = 22050;
                const float dur = 0.85f;
                int count = Mathf.RoundToInt(rate * dur);
                var data = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / rate;
                    float beat1 = Mathf.Exp(-Mathf.Pow((t - 0.12f) / 0.04f, 2f)) * Mathf.Sin(2f * Mathf.PI * 50f * t);
                    float beat2 = Mathf.Exp(-Mathf.Pow((t - 0.30f) / 0.05f, 2f)) * Mathf.Sin(2f * Mathf.PI * 44f * t) * 0.72f;
                    data[i] = Mathf.Clamp((beat1 + beat2) * 0.85f, -1f, 1f);
                }
                chaseClip = AudioClip.Create("Chapter3ChasePulse", count, 1, rate, false);
                chaseClip.SetData(data, 0);
                chaseAudio.clip = chaseClip;
            }
            if (!chaseAudio.isPlaying)
            {
                chaseAudio.Play();
            }

            if (footstepSource == null)
            {
                footstepSource = gameObject.AddComponent<AudioSource>();
                footstepSource.playOnAwake = false;
                footstepSource.loop = false;
                stepClip = Resources.Load<AudioClip>("Audio/step");
            }

            if (whisperSource == null)
            {
                whisperSource = gameObject.AddComponent<AudioSource>();
                whisperSource.playOnAwake = false;
                whisperSource.loop = true;
                whisperSource.spatialBlend = 0f;
                whisperSource.priority = 32;
                whisperClip = Resources.Load<AudioClip>("Audio/waswes");
                if (whisperClip != null)
                {
                    whisperSource.clip = whisperClip;
                }
            }
            if (whisperClip != null && !whisperSource.isPlaying)
            {
                whisperSource.Play();
            }
        }

        private void BuildTimerUi()
        {
            if (timerCanvas != null)
            {
                timerCanvas.enabled = true;
                return;
            }

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var go = new GameObject("ChapterThreeTimerUI", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            timerCanvas = go.GetComponent<Canvas>();
            timerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            timerCanvas.sortingOrder = 14;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var labelGo = new GameObject("FaintCountdown", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)labelGo.transform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -26f);
            rect.sizeDelta = new Vector2(220f, 44f);

            faintTimerLabel = labelGo.GetComponent<Text>();
            faintTimerLabel.font = font;
            faintTimerLabel.fontSize = 24;
            faintTimerLabel.alignment = TextAnchor.MiddleCenter;
            // Teks countdown sengaja dibuat samar dan pucat sesuai desain horor Chapter 3.
            faintTimerLabel.color = new Color(0.68f, 0.76f, 0.76f, 0.36f);
            faintTimerLabel.raycastTarget = false;

            BuildGrappleUi(go.transform, font);
            BuildCalmPromptUi(go.transform, font);
        }

        private void BuildGrappleUi(Transform parent, Font font)
        {
            grappleUiRoot = new GameObject("GrappleStruggleUI", typeof(RectTransform));
            grappleUiRoot.transform.SetParent(parent, false);
            var rootRect = (RectTransform)grappleUiRoot.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            // 1. Rhythm Beat Track (Panduan visual irama Space)
            var beatTrackGo = new GameObject("RhythmBeatTrack", typeof(RectTransform), typeof(Image));
            beatTrackGo.transform.SetParent(grappleUiRoot.transform, false);
            var beatTrackRect = (RectTransform)beatTrackGo.transform;
            beatTrackRect.anchorMin = new Vector2(0.5f, 0.48f);
            beatTrackRect.anchorMax = new Vector2(0.5f, 0.48f);
            beatTrackRect.pivot = new Vector2(0.5f, 0.5f);
            beatTrackRect.sizeDelta = new Vector2(BeatTrackWidth, 16f);
            beatTrackGo.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.11f, 0.90f);

            // Zona Merah (Sweet Spot di tengah track: 33% - 67%)
            var sweetZoneGo = new GameObject("SweetSpotZone", typeof(RectTransform), typeof(Image));
            sweetZoneGo.transform.SetParent(beatTrackGo.transform, false);
            var sweetZoneRect = (RectTransform)sweetZoneGo.transform;
            sweetZoneRect.anchorMin = new Vector2(SweetSpotMin, 0f);
            sweetZoneRect.anchorMax = new Vector2(SweetSpotMax, 1f);
            sweetZoneRect.offsetMin = new Vector2(0f, 2f);
            sweetZoneRect.offsetMax = new Vector2(0f, -2f);
            sweetZoneGo.GetComponent<Image>().color = new Color(0.90f, 0.16f, 0.16f, 0.88f);

            // Jarum putih yang bergerak bolak-balik
            var cursorGo = new GameObject("BeatCursor", typeof(RectTransform), typeof(Image));
            cursorGo.transform.SetParent(beatTrackGo.transform, false);
            beatCursorRect = (RectTransform)cursorGo.transform;
            beatCursorRect.anchorMin = new Vector2(0.5f, 0.5f);
            beatCursorRect.anchorMax = new Vector2(0.5f, 0.5f);
            beatCursorRect.pivot = new Vector2(0.5f, 0.5f);
            beatCursorRect.sizeDelta = new Vector2(8f, 24f);
            cursorGo.GetComponent<Image>().color = Color.white;

            // 2. Struggle Progress Bar (Bar merah utama)
            var barBgGo = new GameObject("StruggleBarBG", typeof(RectTransform), typeof(Image));
            barBgGo.transform.SetParent(grappleUiRoot.transform, false);
            var barBgRect = (RectTransform)barBgGo.transform;
            barBgRect.anchorMin = new Vector2(0.5f, 0.445f);
            barBgRect.anchorMax = new Vector2(0.5f, 0.445f);
            barBgRect.pivot = new Vector2(0.5f, 0.5f);
            barBgRect.sizeDelta = new Vector2(BeatTrackWidth, 22f);
            barBgGo.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.08f, 0.85f);

            var barFillGo = new GameObject("StruggleBarFill", typeof(RectTransform), typeof(Image));
            barFillGo.transform.SetParent(barBgGo.transform, false);
            var barFillRect = (RectTransform)barFillGo.transform;
            barFillRect.anchorMin = Vector2.zero;
            barFillRect.anchorMax = Vector2.one;
            barFillRect.offsetMin = new Vector2(3f, 3f);
            barFillRect.offsetMax = new Vector2(-3f, -3f);
            struggleFillBar = barFillGo.GetComponent<Image>();
            struggleFillBar.color = new Color(0.86f, 0.22f, 0.22f, 0.95f);
            struggleFillBar.type = Image.Type.Filled;
            struggleFillBar.fillMethod = Image.FillMethod.Horizontal;
            struggleFillBar.fillAmount = 0.22f;

            // 3. Prompt instruksi jelas
            var promptGo = new GameObject("GrapplePrompt", typeof(RectTransform), typeof(Text));
            promptGo.transform.SetParent(grappleUiRoot.transform, false);
            var promptRect = (RectTransform)promptGo.transform;
            promptRect.anchorMin = new Vector2(0.5f, 0.53f);
            promptRect.anchorMax = new Vector2(0.5f, 0.53f);
            promptRect.sizeDelta = new Vector2(680f, 38f);
            grapplePromptLabel = promptGo.GetComponent<Text>();
            grapplePromptLabel.font = font;
            grapplePromptLabel.fontSize = 21;
            grapplePromptLabel.fontStyle = FontStyle.Bold;
            grapplePromptLabel.alignment = TextAnchor.MiddleCenter;
            grapplePromptLabel.color = new Color(0.98f, 0.95f, 0.88f, 0.98f);
            grapplePromptLabel.text = "TEKAN [SPACE] SAAT GARIS DI ZONA MERAH!";

            // 4. Feedback hit/miss
            var feedbackGo = new GameObject("GrappleFeedback", typeof(RectTransform), typeof(Text));
            feedbackGo.transform.SetParent(grappleUiRoot.transform, false);
            var feedbackRect = (RectTransform)feedbackGo.transform;
            feedbackRect.anchorMin = new Vector2(0.5f, 0.403f);
            feedbackRect.anchorMax = new Vector2(0.5f, 0.403f);
            feedbackRect.sizeDelta = new Vector2(420f, 30f);
            grappleFeedbackLabel = feedbackGo.GetComponent<Text>();
            grappleFeedbackLabel.font = font;
            grappleFeedbackLabel.fontSize = 18;
            grappleFeedbackLabel.fontStyle = FontStyle.Bold;
            grappleFeedbackLabel.alignment = TextAnchor.MiddleCenter;
            grappleFeedbackLabel.color = new Color(1f, 0.36f, 0.36f, 1f);

            // 5. Tension countdown label
            var timerGo = new GameObject("GrappleCountdown", typeof(RectTransform), typeof(Text));
            timerGo.transform.SetParent(grappleUiRoot.transform, false);
            var timerRect = (RectTransform)timerGo.transform;
            timerRect.anchorMin = new Vector2(0.5f, 0.37f);
            timerRect.anchorMax = new Vector2(0.5f, 0.37f);
            timerRect.sizeDelta = new Vector2(200f, 30f);
            grappleTimerLabel = timerGo.GetComponent<Text>();
            grappleTimerLabel.font = font;
            grappleTimerLabel.fontSize = 19;
            grappleTimerLabel.alignment = TextAnchor.MiddleCenter;
            grappleTimerLabel.color = new Color(0.95f, 0.42f, 0.42f, 0.95f);

            grappleUiRoot.SetActive(false);
        }

        private void BuildCalmPromptUi(Transform parent, Font font)
        {
            calmPromptRoot = new GameObject("CalmAcceptancePromptUI", typeof(RectTransform), typeof(Image));
            calmPromptRoot.transform.SetParent(parent, false);
            var rect = (RectTransform)calmPromptRoot.transform;
            rect.anchorMin = new Vector2(0.5f, 0.44f);
            rect.anchorMax = new Vector2(0.5f, 0.44f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(360f, 48f);
            calmPromptRoot.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.08f, 0.78f);

            var textGo = new GameObject("CalmPromptText", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(calmPromptRoot.transform, false);
            var textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            calmPromptLabel = textGo.GetComponent<Text>();
            calmPromptLabel.font = font;
            calmPromptLabel.fontSize = 21;
            calmPromptLabel.fontStyle = FontStyle.Bold;
            calmPromptLabel.alignment = TextAnchor.MiddleCenter;
            calmPromptLabel.color = new Color(0.96f, 0.95f, 0.92f, 0.98f);
            calmPromptLabel.text = "[E] Aku mengerti...";

            calmPromptRoot.SetActive(false);
        }

        private void RefreshTimerUi()
        {
            if (faintTimerLabel == null)
            {
                return;
            }
            int total = Mathf.CeilToInt(Mathf.Max(0f, RemainingSeconds));
            int mins = total / 60;
            int secs = total % 60;
            faintTimerLabel.text = $"{mins:00}:{secs:00}";
        }
    }
}
