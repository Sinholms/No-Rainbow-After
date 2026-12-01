using System;
using System.IO;
using NoRainbowAfter.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoRainbowAfter.Editor
{
    /// <summary>
    /// Desain ulang PausePanel (scrim shader bayangan, kolom aksi, slider pengaturan,
    /// ringkasan kontrol singkat, status mental/stres) serta tipografi HUD objektif gameplay.
    /// </summary>
    public static partial class MenuUiRedesignPass
    {
        // =========================================================================
        // PausePanel & Pengaturan Gameplay Per Scene
        // =========================================================================

        private static void ApplyPauseScene(string scenePath, UiFonts fonts, UiSprites sprites, Material pauseScrimMat, bool hasCheckpointAndQuality)
        {
            if (!File.Exists(scenePath)) return;

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameObject uiRoot = FindRoot(scene, "UI_FirstPerson");
            if (uiRoot == null)
                throw new InvalidOperationException("UI_FirstPerson missing in " + scenePath);

            var session = uiRoot.GetComponent<FirstPersonSession>();
            Transform pause = uiRoot.transform.Find("PausePanel");
            if (session == null || pause == null)
                throw new InvalidOperationException("FirstPersonSession or PausePanel missing in " + scenePath);

            var scaler = uiRoot.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }

            Stretch((RectTransform)pause);
            Image pauseRootImg = pause.GetComponent<Image>();
            if (pauseRootImg != null)
            {
                pauseRootImg.color = new Color(0f, 0f, 0f, 0.004f);
                pauseRootImg.raycastTarget = true;
            }
            var pauseCg = pause.GetComponent<CanvasGroup>();
            if (pauseCg == null) pauseCg = pause.gameObject.AddComponent<CanvasGroup>();
            pauseCg.alpha = 1f;

            // Layer 0: Translucent wet-raindrops + creeping black shadows + lurking shadow figure shader
            Transform oldScrim = pause.Find("PauseScrimBackdrop");
            if (oldScrim != null) UnityEngine.Object.DestroyImmediate(oldScrim.gameObject);
            RawImage scrimImg = CreateRawImage("PauseScrimBackdrop", pause);
            scrimImg.material = pauseScrimMat;
            scrimImg.color = Color.white;
            scrimImg.transform.SetAsFirstSibling();

            Transform oldSettingsFrame = pause.Find("PauseSettingsFrame");
            if (oldSettingsFrame != null) UnityEngine.Object.DestroyImmediate(oldSettingsFrame.gameObject);
            Transform oldRightCard = pause.Find("PauseSettingsCard");
            if (oldRightCard != null) UnityEngine.Object.DestroyImmediate(oldRightCard.gameObject);

            // Convert PauseControlsCard & PauseContextCard into borderless containers
            Transform controlsContainer = MakeBorderlessContainer(pause, "PauseControlsCard", new Vector2(-505f, -206f), new Vector2(450f, 250f));
            controlsContainer.SetSiblingIndex(1);
            PopulateControlsLegend(controlsContainer, fonts, sprites);

            Transform contextContainer = MakeBorderlessContainer(pause, "PauseContextCard", new Vector2(510f, 406f), new Vector2(440f, 92f));
            contextContainer.SetSiblingIndex(2);
            BuildContextReadout(contextContainer, fonts, sprites, out Text chapterStatusLabel, out Text stressStatusLabel, out RectTransform stressFillBar, out Image stressFillImg);

            // Delicate fading mist hairlines
            Image headerLine = UpsertImage(pause, "PauseHeaderRule", sprites.SoftRule, new Color(0.45f, 0.62f, 0.69f, 0.28f));
            PlaceCenterLeft(headerLine.rectTransform, new Vector2(-730f, 340f), new Vector2(1460f, 1.5f));
            headerLine.raycastTarget = false;
            headerLine.transform.SetSiblingIndex(3);

            Image verticalDivider = UpsertImage(pause, "PauseColumnMistLine", sprites.VerticalFadeRule, new Color(0.45f, 0.62f, 0.69f, 0.26f));
            PlaceCenter(verticalDivider.rectTransform, new Vector2(8f, -34f), new Vector2(1.5f, 640f));
            verticalDivider.raycastTarget = false;
            verticalDivider.transform.SetSiblingIndex(4);

            Transform footerLineTr = pause.Find("PauseFooterRule");
            if (footerLineTr != null) footerLineTr.gameObject.SetActive(false);

            // Layer 2: Top Header
            Transform pEyebrow = pause.Find("PauseEyebrow");
            if (pEyebrow != null) pEyebrow.gameObject.SetActive(false);
            Transform pEyebrowBar = pause.Find("PauseEyebrowAccent");
            if (pEyebrowBar != null) pEyebrowBar.gameObject.SetActive(false);

            Text pauseTitle = pause.Find("PauseTitle").GetComponent<Text>();
            StyleText(pauseTitle, fonts.TitleFont, 56, IvoryInk, TextAnchor.MiddleLeft, true);
            pauseTitle.text = "JEDA";
            PlaceCenterLeft(pauseTitle.rectTransform, new Vector2(-730f, 392f), new Vector2(520f, 70f));

            Image titleAccentRule = UpsertImage(pause, "PauseTitleRule", sprites.SoftRule, new Color(DoorwayAmber.r, DoorwayAmber.g, DoorwayAmber.b, 0.90f));
            PlaceCenterLeft(titleAccentRule.rectTransform, new Vector2(-730f, 340f), new Vector2(270f, 2f));
            titleAccentRule.raycastTarget = false;

            // Layer 3: Left Column — Floating Actions
            Transform actHeader = pause.Find("ActionsSectionHeader");
            if (actHeader != null) actHeader.gameObject.SetActive(false);

            Button resumeBtn = pause.Find("ResumeButton").GetComponent<Button>();
            StylePauseActionButton(resumeBtn, "Lanjutkan Permainan", fonts.NavFont, sprites, new Vector2(-730f, 246f), new Vector2(480f, 58f), 40, false);

            Transform checkpointTr = pause.Find("CheckpointButton");
            float menuBtnY = 174f;
            if (checkpointTr != null)
            {
                StylePauseActionButton(checkpointTr.GetComponent<Button>(), "Kembali ke Titik Awal", fonts.NavFont, sprites, new Vector2(-730f, 174f), new Vector2(480f, 58f), 40, false);
                menuBtnY = 102f;
            }

            Button menuBtn = pause.Find("ReturnToMenuButton").GetComponent<Button>();
            StylePauseActionButton(menuBtn, "Kembali ke Menu Utama", fonts.NavFont, sprites, new Vector2(-730f, menuBtnY), new Vector2(480f, 58f), 40, true);

            // Layer 4: Right Column — Floating Controls
            const float rightX = 84f;
            const float rightW = 646f;

            Transform setHeader = pause.Find("SettingsSectionHeader");
            if (setHeader != null) setHeader.gameObject.SetActive(false);
            Transform setHeaderRule = pause.Find("SettingsSectionRule");
            if (setHeaderRule != null) setHeaderRule.gameObject.SetActive(false);

            Text volLabel = UpsertText(pause, "MasterVolumeLabel", fonts.BodyFont, 21, SoftPaper, TextAnchor.MiddleLeft, true);
            volLabel.text = "Volume utama  80%";
            PlaceCenterLeft(volLabel.rectTransform, new Vector2(rightX, 250f), new Vector2(rightW, 30f));

            Slider volSlider = UpsertSliderFromTemplate(pause, pause.Find("FovSlider").gameObject, "MasterVolumeSlider", 0f, 1f, 0.8f);
            PlaceCenterLeft((RectTransform)volSlider.transform, new Vector2(rightX, 214f), new Vector2(rightW, 28f));
            StyleSlider(volSlider, sprites);

            Text sensLabel = pause.Find("SensitivityLabel").GetComponent<Text>();
            StyleText(sensLabel, fonts.BodyFont, 21, SoftPaper, TextAnchor.MiddleLeft, true);
            sensLabel.text = "Sensitivitas mouse  0.08";
            PlaceCenterLeft(sensLabel.rectTransform, new Vector2(rightX, 162f), new Vector2(rightW, 30f));

            Slider sensSlider = pause.Find("SensitivitySlider").GetComponent<Slider>();
            PlaceCenterLeft((RectTransform)sensSlider.transform, new Vector2(rightX, 126f), new Vector2(rightW, 28f));
            StyleSlider(sensSlider, sprites);

            Text fovLabel = pause.Find("FovLabel").GetComponent<Text>();
            StyleText(fovLabel, fonts.BodyFont, 21, SoftPaper, TextAnchor.MiddleLeft, true);
            fovLabel.text = "Bidang pandang  75°";
            PlaceCenterLeft(fovLabel.rectTransform, new Vector2(rightX, 74f), new Vector2(rightW, 30f));

            Slider fovSlider = pause.Find("FovSlider").GetComponent<Slider>();
            PlaceCenterLeft((RectTransform)fovSlider.transform, new Vector2(rightX, 38f), new Vector2(rightW, 28f));
            StyleSlider(fovSlider, sprites);

            Transform viewRadiusLabelTr = pause.Find("ViewRadiusLabel");
            Transform viewRadiusSliderTr = pause.Find("ViewRadiusSlider");
            if (viewRadiusLabelTr != null && viewRadiusSliderTr != null)
            {
                Text vrLabel = viewRadiusLabelTr.GetComponent<Text>();
                StyleText(vrLabel, fonts.BodyFont, 21, SoftPaper, TextAnchor.MiddleLeft, true);
                vrLabel.text = "Lebar pandang  50%";
                PlaceCenterLeft(vrLabel.rectTransform, new Vector2(rightX, -14f), new Vector2(rightW, 30f));

                Slider vrSlider = viewRadiusSliderTr.GetComponent<Slider>();
                PlaceCenterLeft((RectTransform)vrSlider.transform, new Vector2(rightX, -50f), new Vector2(rightW, 28f));
                StyleSlider(vrSlider, sprites);
            }

            Transform toggleTr = pause.Find("CircularViewToggle");
            Transform toggleCapTr = pause.Find("CircularViewCaption");
            if (toggleTr != null)
            {
                StyleOrganicToggle(toggleTr.GetComponent<Toggle>(), sprites, new Vector2(rightX + 14f, -106f));
            }
            if (toggleCapTr != null)
            {
                Text capText = toggleCapTr.GetComponent<Text>();
                StyleText(capText, fonts.BodyFont, 21, SoftPaper, TextAnchor.MiddleLeft, true);
                capText.text = "Tepi pandangan melingkar";
                PlaceCenterLeft(capText.rectTransform, new Vector2(rightX + 42f, -106f), new Vector2(rightW - 42f, 34f));
            }

            if (hasCheckpointAndQuality)
            {
                Transform qLabelTr = pause.Find("QualityPresetLabel");
                if (qLabelTr != null)
                    qLabelTr.gameObject.SetActive(false);

                Transform qLow = pause.Find("QualityLowButton");
                Transform qMed = pause.Find("QualityMediumButton");
                Transform qHigh = pause.Find("QualityHighButton");
                if (qLow != null) StyleOrganicQualityTab(qLow.GetComponent<Button>(), "Rendah", fonts.BodyBoldFont, sprites, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(rightX + 100f, -182f), new Vector2(200f, 48f));
                if (qMed != null) StyleOrganicQualityTab(qMed.GetComponent<Button>(), "Sedang", fonts.BodyBoldFont, sprites, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(rightX + 323f, -182f), new Vector2(200f, 48f));
                if (qHigh != null) StyleOrganicQualityTab(qHigh.GetComponent<Button>(), "Tinggi", fonts.BodyBoldFont, sprites, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(rightX + 546f, -182f), new Vector2(200f, 48f));
            }

            Transform pFooter = pause.Find("PauseFooter");
            if (pFooter != null) pFooter.gameObject.SetActive(false);

            AssignObjectRef(session, "masterVolumeSlider", volSlider);
            AssignObjectRef(session, "masterVolumeLabel", volLabel);
            AssignObjectRef(session, "pauseCanvasGroup", pauseCg);
            AssignObjectRef(session, "pauseScrim", scrimImg);
            AssignObjectRef(session, "chapterStatusLabel", chapterStatusLabel);
            AssignObjectRef(session, "stressStatusLabel", stressStatusLabel);
            AssignObjectRef(session, "stressFillBar", stressFillBar);
            AssignObjectRef(session, "stressFillImage", stressFillImg);

            ApplyGameplayObjectiveStyle(uiRoot, fonts);

            pause.gameObject.SetActive(false);
            EditorUtility.SetDirty(session);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Failed to save redesigned pause UI in " + scenePath);
        }

        // =========================================================================
        // HUD Objektif Gameplay, Legend Kontrol, & Readout Konteks Stres
        // =========================================================================

        private static void ApplyGameplayObjectiveStyle(GameObject uiRoot, UiFonts fonts)
        {
            Transform hud = uiRoot.transform.Find("GameplayHUD");
            if (hud == null) return;

            Transform objTr = hud.Find("TestObjective");
            if (objTr != null)
            {
                Text objText = objTr.GetComponent<Text>();
                if (objText != null)
                {
                    objText.font = fonts.NavFont;
                    objText.fontSize = 44;
                    objText.fontStyle = FontStyle.Normal;
                    objText.color = IvoryInk;
                    objText.alignment = TextAnchor.MiddleLeft;
                    objText.horizontalOverflow = HorizontalWrapMode.Overflow;
                    objText.verticalOverflow = VerticalWrapMode.Overflow;
                    objText.raycastTarget = false;

                    RectTransform rect = objText.rectTransform;
                    rect.sizeDelta = new Vector2(Mathf.Max(560f, rect.sizeDelta.x), Mathf.Max(58f, rect.sizeDelta.y));
                    if (rect.anchoredPosition.y > 405f)
                        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 405f);

                    var shadow = objTr.GetComponent<Shadow>() ?? objTr.gameObject.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0f, 0.01f, 0.02f, 0.92f);
                    shadow.effectDistance = new Vector2(1.8f, -2.0f);

                    var outline = objTr.GetComponent<Outline>() ?? objTr.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(0f, 0f, 0f, 0.65f);
                    outline.effectDistance = new Vector2(0.8f, -0.8f);

                    EditorUtility.SetDirty(objText);
                }
            }

            Transform hintTr = hud.Find("ControlHint");
            if (hintTr != null)
            {
                Text hintText = hintTr.GetComponent<Text>();
                if (hintText != null)
                {
                    hintText.font = fonts.BodyFont;
                    hintText.fontSize = 24;
                    hintText.fontStyle = FontStyle.Normal;
                    hintText.color = SoftPaper;
                    hintText.verticalOverflow = VerticalWrapMode.Overflow;
                    hintText.raycastTarget = false;

                    var shadow = hintTr.GetComponent<Shadow>() ?? hintTr.gameObject.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0f, 0.01f, 0.02f, 0.90f);
                    shadow.effectDistance = new Vector2(1.2f, -1.5f);

                    EditorUtility.SetDirty(hintText);
                }
            }
        }

        private static Transform MakeBorderlessContainer(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            Transform tr = parent.Find(name);
            GameObject go = tr != null ? tr.gameObject : new GameObject(name, typeof(RectTransform));
            if (tr == null) go.transform.SetParent(parent, false);

            Image img = go.GetComponent<Image>();
            if (img != null) UnityEngine.Object.DestroyImmediate(img);
            for (int i = go.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);

            PlaceCenter((RectTransform)go.transform, pos, size);
            return go.transform;
        }

        private static void PopulateControlsLegend(Transform container, UiFonts fonts, UiSprites sprites)
        {
            Text header = UpsertText(container, "ControlsTitle", fonts.BodyBoldFont, 17, ColdMist, TextAnchor.MiddleLeft, true);
            header.text = "KONTROL SINGKAT";
            header.rectTransform.anchorMin = header.rectTransform.anchorMax = new Vector2(0f, 1f);
            header.rectTransform.pivot = new Vector2(0f, 1f);
            header.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            header.rectTransform.sizeDelta = new Vector2(440f, 24f);

            Image rule = UpsertImage(container, "ControlsRule", sprites.SoftRule, new Color(0.45f, 0.62f, 0.69f, 0.36f));
            rule.rectTransform.anchorMin = rule.rectTransform.anchorMax = new Vector2(0f, 1f);
            rule.rectTransform.pivot = new Vector2(0f, 1f);
            rule.rectTransform.anchoredPosition = new Vector2(0f, -28f);
            rule.rectTransform.sizeDelta = new Vector2(260f, 1.5f);
            rule.raycastTarget = false;

            (string key, string action)[] rows =
            {
                ("WASD", "Bergerak"),
                ("SHIFT", "Berlari"),
                ("CTRL", "Merunduk / Bersembunyi"),
                ("E", "Interaksi / Periksa"),
                ("F / TAB", "Tutup Catatan / Laptop"),
                ("ESC", "Jeda Permainan")
            };

            for (int i = 0; i < rows.Length; i++)
            {
                float y = -46f - i * 31f;
                Text k = UpsertText(container, "Key_" + i, fonts.BodyBoldFont, 17, DoorwayAmber, TextAnchor.MiddleLeft, true);
                k.text = rows[i].key;
                k.rectTransform.anchorMin = k.rectTransform.anchorMax = new Vector2(0f, 1f);
                k.rectTransform.pivot = new Vector2(0f, 1f);
                k.rectTransform.anchoredPosition = new Vector2(0f, y);
                k.rectTransform.sizeDelta = new Vector2(118f, 26f);

                Text a = UpsertText(container, "Action_" + i, fonts.BodyFont, 18, SoftPaper, TextAnchor.MiddleLeft, true);
                a.text = rows[i].action;
                a.rectTransform.anchorMin = a.rectTransform.anchorMax = new Vector2(0f, 1f);
                a.rectTransform.pivot = new Vector2(0f, 1f);
                a.rectTransform.anchoredPosition = new Vector2(126f, y);
                a.rectTransform.sizeDelta = new Vector2(320f, 26f);
            }
        }

        private static void BuildContextReadout(
            Transform container,
            UiFonts fonts,
            UiSprites sprites,
            out Text chapterLabel,
            out Text stressLabel,
            out RectTransform stressFillBar,
            out Image stressFillImg)
        {
            Image rightAccent = UpsertImage(container, "RightAccent", null, new Color(DoorwayAmber.r, DoorwayAmber.g, DoorwayAmber.b, 0.85f));
            rightAccent.rectTransform.anchorMin = new Vector2(1f, 0.14f);
            rightAccent.rectTransform.anchorMax = new Vector2(1f, 0.88f);
            rightAccent.rectTransform.pivot = new Vector2(1f, 0.5f);
            rightAccent.rectTransform.anchoredPosition = Vector2.zero;
            rightAccent.rectTransform.sizeDelta = new Vector2(2f, 0f);
            rightAccent.raycastTarget = false;

            chapterLabel = UpsertText(container, "ChapterStatusLabel", fonts.BodyBoldFont, 17, DoorwayAmber, TextAnchor.MiddleRight, true);
            chapterLabel.text = "Chapter 1";
            chapterLabel.rectTransform.anchorMin = chapterLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            chapterLabel.rectTransform.pivot = new Vector2(1f, 1f);
            chapterLabel.rectTransform.anchoredPosition = new Vector2(-16f, -8f);
            chapterLabel.rectTransform.sizeDelta = new Vector2(410f, 22f);

            stressLabel = UpsertText(container, "StressStatusLabel", fonts.BodyFont, 20, IvoryInk, TextAnchor.MiddleRight, true);
            stressLabel.text = "Kondisi Mental  ·  Gelisah (50%)";
            stressLabel.rectTransform.anchorMin = stressLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            stressLabel.rectTransform.pivot = new Vector2(1f, 1f);
            stressLabel.rectTransform.anchoredPosition = new Vector2(-16f, -35f);
            stressLabel.rectTransform.sizeDelta = new Vector2(410f, 26f);

            Image track = UpsertImage(container, "StressBarTrack", null, new Color(0.20f, 0.30f, 0.35f, 0.58f));
            track.raycastTarget = false;
            track.rectTransform.anchorMin = track.rectTransform.anchorMax = new Vector2(1f, 0f);
            track.rectTransform.pivot = new Vector2(1f, 0f);
            track.rectTransform.anchoredPosition = new Vector2(-16f, 12f);
            track.rectTransform.sizeDelta = new Vector2(360f, 3.5f);

            var fillGo = new GameObject("StressBarFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(track.transform, false);
            stressFillBar = (RectTransform)fillGo.transform;
            stressFillBar.anchorMin = Vector2.zero;
            stressFillBar.anchorMax = new Vector2(0.5f, 1f);
            stressFillBar.offsetMin = stressFillBar.offsetMax = Vector2.zero;
            stressFillImg = fillGo.GetComponent<Image>();
            stressFillImg.color = new Color(0.84f, 0.65f, 0.39f, 0.94f);
            stressFillImg.raycastTarget = false;
        }
    }
}
