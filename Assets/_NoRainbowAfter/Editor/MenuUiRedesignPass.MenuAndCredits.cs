using System;
using System.IO;
using NoRainbowAfter.Core;
using NoRainbowAfter.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoRainbowAfter.Editor
{
    /// <summary>
    /// Konfigurasi tata letak editorial untuk MainMenu.unity (beserta SettingsPanel)
    /// dan Credits.unity pada MenuUiRedesignPass.
    /// </summary>
    public static partial class MenuUiRedesignPass
    {
        // =========================================================================
        // MainMenu.unity & Panel Pengaturan
        // =========================================================================

        private static void ApplyMainMenu(UiFonts fonts, UiSprites sprites, Material weatherMat, Material settingsScrimMat)
        {
            AssetDatabase.ImportAsset(ArtPath);
            var artwork = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath);
            var rainAudio = AssetDatabase.LoadAssetAtPath<AudioClip>(RainAudioPath);
            if (artwork == null)
                throw new InvalidOperationException("Missing menu artwork at " + ArtPath);

            Scene scene = EditorSceneManager.OpenScene(SceneFlow.PathFor(GameScene.MainMenu), OpenSceneMode.Single);
            GameObject canvas = FindRoot(scene, "UI_Root");
            GameObject systems = FindRoot(scene, "Systems");
            if (canvas == null || systems == null)
                throw new InvalidOperationException("UI_Root or Systems missing in MainMenu.");

            var shell = systems.GetComponent<ShellScreen>();
            Transform content = canvas.transform.Find("ScreenContent");
            if (shell == null || content == null)
                throw new InvalidOperationException("ShellScreen or ScreenContent missing in MainMenu.");

            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Stretch((RectTransform)content);

            // 1. Living Atmospheric Backdrop (wet raindrops + creeping shadow + kos doorway flicker)
            BuildAtmosphereBackdrop(canvas.transform, artwork, rainAudio, weatherMat, motionAmount: 0.42f, rainVolume: 0.24f);

            // 2. Editorial Title (bersih tanpa eyebrow, tagline, dan stamp)
            Transform eyebrowTr = content.Find("Eyebrow");
            if (eyebrowTr != null) eyebrowTr.gameObject.SetActive(false);
            Transform eyebrowAccTr = content.Find("EyebrowAccent");
            if (eyebrowAccTr != null) eyebrowAccTr.gameObject.SetActive(false);

            Text title = content.Find("Title").GetComponent<Text>();
            StyleText(title, fonts.TitleFont, 74, IvoryInk, TextAnchor.MiddleLeft, true);
            title.text = "NO RAINBOW\nAFTER";
            title.lineSpacing = 0.90f;
            PlaceMenuLeft(title.rectTransform, 256f, new Vector2(720f, 196f));
            var titleShadow = title.GetComponent<Shadow>();
            if (titleShadow != null)
            {
                titleShadow.effectColor = new Color(0.0f, 0.01f, 0.02f, 0.92f);
                titleShadow.effectDistance = new Vector2(2.5f, -3.5f);
            }

            Transform ruleTr = content.Find("TitleRule");
            if (ruleTr != null)
            {
                ruleTr.gameObject.SetActive(true);
                Image ruleImg = ruleTr.GetComponent<Image>();
                ruleImg.sprite = sprites.SoftRule;
                ruleImg.color = new Color(DoorwayAmber.r, DoorwayAmber.g, DoorwayAmber.b, 0.88f);
                ruleImg.raycastTarget = false;
                PlaceMenuLeft(ruleImg.rectTransform, 148f, new Vector2(310f, 2f));
            }

            Transform taglineTr = content.Find("TitleTagline");
            if (taglineTr != null) taglineTr.gameObject.SetActive(false);

            // 3. Navigation Stack
            StyleEditorialButton(content.Find("NewGameButton").GetComponent<Button>(), "Mulai Baru", fonts.NavFont, sprites, 42f, 460f, 56f, 44, false);
            StyleEditorialButton(content.Find("ContinueButton").GetComponent<Button>(), "Lanjutkan", fonts.NavFont, sprites, -22f, 460f, 56f, 44, false);
            StyleEditorialButton(content.Find("SettingsButton").GetComponent<Button>(), "Pengaturan", fonts.NavFont, sprites, -86f, 460f, 56f, 44, false);
            StyleEditorialButton(content.Find("CreditsButton").GetComponent<Button>(), "Kredit", fonts.NavFont, sprites, -150f, 460f, 56f, 44, false);
            StyleEditorialButton(content.Find("QuitButton").GetComponent<Button>(), "Keluar", fonts.NavFont, sprites, -214f, 460f, 56f, 44, true);

            Transform hintTr = content.Find("SaveHint");
            if (hintTr != null) hintTr.gameObject.SetActive(false);

            Text status = content.Find("LoadingStatus").GetComponent<Text>();
            StyleText(status, fonts.BodyBoldFont, 20, DoorwayAmber, TextAnchor.MiddleLeft, true);
            PlaceMenuLeft(status.rectTransform, -290f, new Vector2(640f, 36f), 20f);

            Transform footerRuleTr = content.Find("FooterRule");
            if (footerRuleTr != null) footerRuleTr.gameObject.SetActive(false);
            Transform footerTr = content.Find("Footer");
            if (footerTr != null) footerTr.gameObject.SetActive(false);
            Transform editionTr = content.Find("EditionStamp");
            if (editionTr != null) editionTr.gameObject.SetActive(false);

            // 4. SettingsPanel (bersih tanpa eyebrow, subtitle, dan hint bawah)
            Transform settings = canvas.transform.Find("SettingsPanel");
            if (settings == null) settings = content.Find("SettingsPanel");
            if (settings == null) throw new InvalidOperationException("SettingsPanel missing in MainMenu.");
            settings.SetParent(canvas.transform, false);
            Stretch((RectTransform)settings);

            Image settingsRootImg = settings.GetComponent<Image>();
            settingsRootImg.color = new Color(0f, 0f, 0f, 0.004f);
            settingsRootImg.raycastTarget = true;

            var settingsCg = settings.GetComponent<CanvasGroup>();
            if (settingsCg == null) settingsCg = settings.gameObject.AddComponent<CanvasGroup>();
            settingsCg.alpha = 1f;

            Transform oldCard = settings.Find("SettingsCard");
            if (oldCard != null) UnityEngine.Object.DestroyImmediate(oldCard.gameObject);

            Transform oldSettingsScrim = settings.Find("SettingsScrimBackdrop");
            if (oldSettingsScrim != null) UnityEngine.Object.DestroyImmediate(oldSettingsScrim.gameObject);
            RawImage settingsScrimImg = CreateRawImage("SettingsScrimBackdrop", settings);
            settingsScrimImg.material = settingsScrimMat;
            settingsScrimImg.color = Color.white;
            settingsScrimImg.transform.SetAsFirstSibling();

            Transform oldSettingsFrame = settings.Find("SettingsHairlineFrame");
            if (oldSettingsFrame != null) UnityEngine.Object.DestroyImmediate(oldSettingsFrame.gameObject);

            Transform sEyebrow = settings.Find("SettingsEyebrow");
            if (sEyebrow != null) sEyebrow.gameObject.SetActive(false);
            Transform sEyebrowBar = settings.Find("SettingsEyebrowAccent");
            if (sEyebrowBar != null) sEyebrowBar.gameObject.SetActive(false);
            Transform sSub = settings.Find("SettingsSubtitle");
            if (sSub != null) sSub.gameObject.SetActive(false);

            Text settingsTitle = settings.Find("SettingsTitle").GetComponent<Text>();
            StyleText(settingsTitle, fonts.TitleFont, 54, IvoryInk, TextAnchor.MiddleLeft, true);
            settingsTitle.text = "PENGATURAN";
            PlaceMenuLeft(settingsTitle.rectTransform, 260f, new Vector2(680f, 70f));

            Image settingsRule = UpsertImage(settings, "SettingsRule", sprites.SoftRule, new Color(DoorwayAmber.r, DoorwayAmber.g, DoorwayAmber.b, 0.86f));
            PlaceMenuLeft(settingsRule.rectTransform, 206f, new Vector2(280f, 2f));
            settingsRule.raycastTarget = false;

            Text masterLabel = settings.Find("MasterLabel").GetComponent<Text>();
            StyleText(masterLabel, fonts.BodyBoldFont, 24, SoftPaper, TextAnchor.MiddleLeft, true);
            masterLabel.text = "Volume Utama";
            PlaceMenuLeft(masterLabel.rectTransform, 120f, new Vector2(440f, 40f));

            Text valueLabel = settings.Find("VolumeValue").GetComponent<Text>();
            StyleText(valueLabel, fonts.BodyBoldFont, 22, DoorwayAmber, TextAnchor.MiddleRight, true);
            PlaceMenuLeft(valueLabel.rectTransform, 120f, new Vector2(180f, 40f), 440f);

            Slider masterSlider = settings.Find("MasterVolumeSlider").GetComponent<Slider>();
            PlaceMenuLeft((RectTransform)masterSlider.transform, 70f, new Vector2(620f, 30f));
            StyleSlider(masterSlider, sprites);

            Text qualitySection = UpsertText(settings, "QualitySectionLabel", fonts.BodyBoldFont, 24, SoftPaper, TextAnchor.MiddleLeft, true);
            qualitySection.text = "Kualitas Grafis";
            PlaceMenuLeft(qualitySection.rectTransform, -16f, new Vector2(620f, 40f));

            Text qualityPreset = UpsertText(settings, "QualityPresetLabel", fonts.BodyFont, 18, ColdMist, TextAnchor.MiddleLeft, true);
            qualityPreset.gameObject.SetActive(false);

            Button lowBtn = StyleOrganicQualityTab(settings.Find("QualityLowButton").GetComponent<Button>(), "Rendah", fonts.BodyBoldFont, sprites, new Vector2(0.075f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, -84f), new Vector2(190f, 48f));
            Button medBtn = StyleOrganicQualityTab(settings.Find("QualityMediumButton").GetComponent<Button>(), "Sedang", fonts.BodyBoldFont, sprites, new Vector2(0.075f, 0.5f), new Vector2(0f, 0.5f), new Vector2(215f, -84f), new Vector2(190f, 48f));
            Button highBtn = StyleOrganicQualityTab(settings.Find("QualityHighButton").GetComponent<Button>(), "Tinggi", fonts.BodyBoldFont, sprites, new Vector2(0.075f, 0.5f), new Vector2(0f, 0.5f), new Vector2(430f, -84f), new Vector2(190f, 48f));

            Button backBtn = settings.Find("SettingsBackButton").GetComponent<Button>();
            StyleEditorialButton(backBtn, "Kembali", fonts.NavFont, sprites, -196f, 360f, 56f, 42, false);

            Transform settingsHintTr = settings.Find("SettingsHint");
            if (settingsHintTr != null) settingsHintTr.gameObject.SetActive(false);

            // Smooth dark intro fade overlay
            Image introFade = UpsertImage(canvas.transform, "IntroFadeOverlay", null, new Color(VoidSlate.r, VoidSlate.g, VoidSlate.b, 0f));
            Stretch(introFade.rectTransform);
            introFade.raycastTarget = false;

            settings.SetAsLastSibling();
            introFade.transform.SetAsLastSibling();

            AssignObjectRef(shell, "qualityPresetLabel", qualityPreset);
            AssignObjectRef(shell, "qualityLowButton", lowBtn);
            AssignObjectRef(shell, "qualityMediumButton", medBtn);
            AssignObjectRef(shell, "qualityHighButton", highBtn);
            AssignObjectRef(shell, "settingsCanvasGroup", settingsCg);
            AssignObjectRef(shell, "settingsScrim", settingsScrimImg);
            AssignObjectRef(shell, "introFadeOverlay", introFade);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Failed to save redesigned MainMenu.unity.");
        }

        // =========================================================================
        // Credits.unity (Tentang Game, Tim Pengembang, & Atribusi)
        // =========================================================================

        private static void ApplyCredits(UiFonts fonts, UiSprites sprites, Material weatherMat, Material scrimMat)
        {
            string creditsPath = SceneFlow.PathFor(GameScene.Credits);
            if (!File.Exists(creditsPath)) return;

            var artwork = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath);
            var rainAudio = AssetDatabase.LoadAssetAtPath<AudioClip>(RainAudioPath);
            if (artwork == null)
                throw new InvalidOperationException("Missing menu artwork at " + ArtPath);

            Scene scene = EditorSceneManager.OpenScene(creditsPath, OpenSceneMode.Single);
            GameObject canvas = FindRoot(scene, "UI_Root");
            GameObject systems = FindRoot(scene, "Systems");
            if (canvas == null || systems == null)
                throw new InvalidOperationException("UI_Root or Systems missing in Credits.unity.");

            var shell = systems.GetComponent<ShellScreen>();
            Transform content = canvas.transform.Find("ScreenContent");
            if (shell == null || content == null)
                throw new InvalidOperationException("ShellScreen or ScreenContent missing in Credits.unity.");

            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }
            Stretch((RectTransform)content);

            // 1. Living Atmospheric Backdrop identik dengan Main Menu + scrim gelap lembut agar teks tajam terbaca.
            Transform oldScrim = canvas.transform.Find("CreditsScrimBackdrop");
            if (oldScrim != null) UnityEngine.Object.DestroyImmediate(oldScrim.gameObject);
            BuildAtmosphereBackdrop(canvas.transform, artwork, rainAudio, weatherMat, motionAmount: 0.34f, rainVolume: 0.20f);

            RawImage scrimImg = CreateRawImage("CreditsScrimBackdrop", canvas.transform);
            scrimImg.material = scrimMat;
            scrimImg.color = new Color(1f, 1f, 1f, 0.92f);
            scrimImg.transform.SetSiblingIndex(1);

            Transform eyebrowTr = content.Find("Eyebrow");
            if (eyebrowTr != null) eyebrowTr.gameObject.SetActive(false);
            Transform footerTr = content.Find("Footer");
            if (footerTr != null) footerTr.gameObject.SetActive(false);

            // 2. Header Editorial (AmaticSC-Bold + BarlowCondensed-SemiBold, selaras Main Menu & Pause)
            Text title = UpsertText(content, "Title", fonts.TitleFont, 70, IvoryInk, TextAnchor.MiddleLeft, true);
            title.text = "NO RAINBOW AFTER";
            title.lineSpacing = 0.92f;
            PlaceCenterLeft(title.rectTransform, new Vector2(-740f, 396f), new Vector2(820f, 92f));
            var titleShadow = title.GetComponent<Shadow>();
            if (titleShadow != null)
            {
                titleShadow.effectColor = new Color(0f, 0.01f, 0.02f, 0.92f);
                titleShadow.effectDistance = new Vector2(2.4f, -3.2f);
            }

            Text heading = UpsertText(content, "CreditsHeading", fonts.BodyBoldFont, 21, DoorwayAmber, TextAnchor.MiddleLeft, true);
            heading.text = "KREDIT   ·   ANALISA & TENTANG PERMAINAN";
            PlaceCenterLeft(heading.rectTransform, new Vector2(-736f, 338f), new Vector2(760f, 32f));

            Image ruleImg = UpsertImage(content, "TitleRule", sprites.SoftRule, new Color(DoorwayAmber.r, DoorwayAmber.g, DoorwayAmber.b, 0.78f));
            ruleImg.raycastTarget = false;
            PlaceCenterLeft(ruleImg.rectTransform, new Vector2(-740f, 310f), new Vector2(1480f, 2f));

            Image verticalDivider = UpsertImage(content, "CreditsColumnMistLine", sprites.VerticalFadeRule, new Color(0.45f, 0.62f, 0.69f, 0.28f));
            verticalDivider.raycastTarget = false;
            PlaceCenter(verticalDivider.rectTransform, new Vector2(70f, -24f), new Vector2(1.5f, 590f));

            // 3. Kolom Kiri: Analisa & Penjelasan Permainan
            Text aboutHeading = UpsertText(content, "AboutHeading", fonts.BodyBoldFont, 24, DoorwayAmber, TextAnchor.UpperLeft, true);
            aboutHeading.text = "TENTANG NO RAINBOW AFTER";
            PlaceCenterLeft(aboutHeading.rectTransform, new Vector2(-740f, 252f), new Vector2(740f, 36f));

            Text body = UpsertText(content, "CreditsBody", fonts.BodyFont, 21, SoftPaper, TextAnchor.UpperLeft, true);
            body.lineSpacing = 1.24f;
            body.text =
                "No Rainbow After adalah game horor psikologis orang pertama tentang perjalanan batin Azril " +
                "dalam menghadapi duka, kelelahan, dan rasa bersalah atas kepergian Ella.\n\n" +
                "ALUR TIGA BAB\n" +
                "•  Bab I — Tidak Mungkin: Terjebak di kamar kos dan lorong yang terus berulang, Azril harus " +
                "mengatur napas, bersembunyi, dan melepaskan diri dari jeratan bayangan trauma.\n" +
                "•  Bab II — Andaikan: Di malam hujan Pasar Malam, langkah berat menuju halte bus terakhir " +
                "menyimpan pilihan tersembunyi yang membekas hingga akhir.\n" +
                "•  Bab III — Pergi: Terkunci di basemen gelap bersama sosok yang terus mengejar — " +
                "terus melarikan diri hingga waktu habis atau berdamai dengan kenyataan menentukan tiga akhir cerita " +
                "(Good, Bad, dan Hidden Ending).\n\n" +
                "SOROTAN GRAFIKA KOMPUTER\n" +
                "Pencahayaan atmosferik URP, shader prosedural hujan, vignet stres & cincin pernapasan, " +
                "post-processing dinamis, navigasi NavMesh, serta animasi karakter dan kamera prosedural.";
            body.rectTransform.anchorMin = body.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            body.rectTransform.pivot = new Vector2(0f, 1f);
            body.rectTransform.anchoredPosition = new Vector2(-740f, 224f);
            body.rectTransform.sizeDelta = new Vector2(740f, 520f);

            // 4. Kolom Kanan: Kredit Tim (Kelompok 12 Rombel 2 Grafika Komputer 2026) & Atribusi
            Text teamHeading = UpsertText(content, "TeamHeading", fonts.BodyBoldFont, 24, DoorwayAmber, TextAnchor.UpperLeft, true);
            teamHeading.text = "DIKEMBANGKAN OLEH";
            PlaceCenterLeft(teamHeading.rectTransform, new Vector2(128f, 252f), new Vector2(610f, 36f));

            Text teamHighlight = UpsertText(content, "TeamHighlight", fonts.TitleFont, 58, IvoryInk, TextAnchor.UpperLeft, true);
            teamHighlight.text = "Kelompok 12  ·  Rombel 2";
            teamHighlight.rectTransform.anchorMin = teamHighlight.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            teamHighlight.rectTransform.pivot = new Vector2(0f, 1f);
            teamHighlight.rectTransform.anchoredPosition = new Vector2(128f, 226f);
            teamHighlight.rectTransform.sizeDelta = new Vector2(610f, 76f);

            Text courseLabel = UpsertText(content, "CourseLabel", fonts.BodyBoldFont, 24, ColdMist, TextAnchor.UpperLeft, true);
            courseLabel.text = "Mata Kuliah Grafika Komputer 2026";
            courseLabel.rectTransform.anchorMin = courseLabel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            courseLabel.rectTransform.pivot = new Vector2(0f, 1f);
            courseLabel.rectTransform.anchoredPosition = new Vector2(128f, 146f);
            courseLabel.rectTransform.sizeDelta = new Vector2(610f, 40f);

            Image teamRule = UpsertImage(content, "TeamDividerRule", sprites.SoftRule, new Color(0.45f, 0.62f, 0.69f, 0.36f));
            teamRule.raycastTarget = false;
            PlaceCenterLeft(teamRule.rectTransform, new Vector2(128f, 92f), new Vector2(560f, 1.5f));

            Text attrHeading = UpsertText(content, "AttributionHeading", fonts.BodyBoldFont, 22, DoorwayAmber, TextAnchor.UpperLeft, true);
            attrHeading.text = "TEKNOLOGI & ATRIBUSI ASET";
            PlaceCenterLeft(attrHeading.rectTransform, new Vector2(128f, 52f), new Vector2(610f, 32f));

            Text attrBody = UpsertText(content, "AttributionBody", fonts.BodyFont, 20, SoftPaper, TextAnchor.UpperLeft, true);
            attrBody.lineSpacing = 1.30f;
            attrBody.text =
                "•  Engine: Unity (Universal Render Pipeline)\n" +
                "•  Wajah polisi diadaptasi dari Infinite, 3D Head Scan\n" +
                "   Lee Perry-Smith / Infinite-Realities (CC BY 3.0)\n" +
                "•  Tipografi: Amatic SC & Barlow Condensed (SIL OFL)\n" +
                "•  Efek suara napas, detak jantung, & atmosfer dibangun secara prosedural.\n\n" +
                "Terima kasih telah memainkan No Rainbow After.";
            attrBody.rectTransform.anchorMin = attrBody.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            attrBody.rectTransform.pivot = new Vector2(0f, 1f);
            attrBody.rectTransform.anchoredPosition = new Vector2(128f, 24f);
            attrBody.rectTransform.sizeDelta = new Vector2(610f, 340f);

            // 5. Tombol Kembali ke Menu (gaya editorial identik Main Menu & Pause)
            Button backButton = content.Find("MainMenuButton").GetComponent<Button>();
            StyleEditorialButton(backButton, "Kembali ke Menu", fonts.NavFont, sprites, -402f, 380f, 56f, 44, false);
            RectTransform backRect = (RectTransform)backButton.transform;
            backRect.anchorMin = backRect.anchorMax = new Vector2(0.5f, 0.5f);
            backRect.pivot = new Vector2(0f, 0.5f);
            backRect.anchoredPosition = new Vector2(-740f, -402f);

            Text status = content.Find("LoadingStatus").GetComponent<Text>();
            StyleText(status, fonts.BodyBoldFont, 20, DoorwayAmber, TextAnchor.MiddleLeft, true);
            PlaceCenterLeft(status.rectTransform, new Vector2(-330f, -402f), new Vector2(460f, 36f));

            // 6. Intro fade overlay identik dengan MainMenu
            Image introFade = UpsertImage(canvas.transform, "IntroFadeOverlay", null, new Color(VoidSlate.r, VoidSlate.g, VoidSlate.b, 0f));
            Stretch(introFade.rectTransform);
            introFade.raycastTarget = false;
            introFade.transform.SetAsLastSibling();

            AssignObjectRef(shell, "introFadeOverlay", introFade);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Failed to save redesigned Credits.unity.");
        }
    }
}
