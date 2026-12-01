using System;
using NoRainbowAfter.Core;
using NoRainbowAfter.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoRainbowAfter.Editor
{
    /// <summary>
    /// Pass desain ulang UI horor psikologis organik untuk seluruh menu, Credits, layar jeda (Pause),
    /// dan HUD objektif di seluruh scene No Rainbow After.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 5 file partial class:
    /// 1. MenuUiRedesignPass.cs (palet warna, orkestrasi ApplyAll, pemuatan font, &amp; backdrop atmosferik)
    /// 2. MenuUiRedesignPass.MenuAndCredits.cs (tata letak MainMenu.unity &amp; Credits.unity)
    /// 3. MenuUiRedesignPass.PauseAndHud.cs (layar Pause, legend kontrol, pembacaan stres, &amp; HUD objektif)
    /// 4. MenuUiRedesignPass.Controls.cs (styling tombol fokus editorial, tab kualitas, slider, &amp; toggle)
    /// 5. MenuUiRedesignPass.SpritesAndHelpers.cs (generator tekstur sprite SDF prosedural &amp; helper RectTransform)
    ///
    /// [GRAFIKA KOMPUTER]
    /// - Menggunakan shader kustom NoRainbowAfter/UI/MenuAtmosphere dan PauseScrim untuk efek
    ///   tetes hujan, kabut merayap, serta siluet bayangan tanpa kartu/kotak kaku.
    /// - Semua elemen sprite UI (sorotan asap, garis pudar, knob tetes air, centang) disintesis secara prosedural.
    /// </summary>
    public static partial class MenuUiRedesignPass
    {
        // =========================================================================
        // Jalur Aset & Palet Warna Editorial Horor Psikologis
        // =========================================================================

        private const string Root = "Assets/_NoRainbowAfter/";
        private const string ArtPath = Root + "Art/Textures/Menu/T_Menu_KosRain_v1.png";
        private const string RainAudioPath = Root + "Audio/Ambience/AUD_KosRain.wav";
        private const string TitleFontPath = Root + "UI/Fonts/AmaticSC/AmaticSC-Bold.ttf";
        private const string NavFontPath = Root + "UI/Fonts/AmaticSC/AmaticSC-Bold.ttf";
        private const string BodyFontPath = Root + "UI/Fonts/BarlowCondensed/BarlowCondensed-Medium.ttf";
        private const string BodyBoldFontPath = Root + "UI/Fonts/BarlowCondensed/BarlowCondensed-SemiBold.ttf";
        private const string SpriteDir = Root + "UI/Sprites/";
        private const string MenuAtmosphereMatPath = Root + "Art/Materials/MAT_MenuAtmosphere.mat";
        private const string PauseScrimMatPath = Root + "Art/Materials/MAT_PauseScrim.mat";
        private const string SettingsScrimMatPath = Root + "Art/Materials/MAT_SettingsScrim.mat";

        private static readonly Color VoidSlate = new Color32(7, 14, 19, 255);
        private static readonly Color IvoryInk = new Color32(238, 240, 232, 255);
        private static readonly Color SoftPaper = new Color32(216, 224, 222, 255);
        private static readonly Color ColdMist = new Color32(152, 180, 190, 255);
        private static readonly Color MutedSlate = new Color32(130, 156, 166, 255);
        private static readonly Color DisabledMist = new Color32(96, 120, 130, 255);
        private static readonly Color DoorwayAmber = new Color32(226, 188, 128, 255);
        private static readonly Color HoverIvory = new Color32(250, 244, 228, 255);
        private static readonly Color QuietCrimsonHover = new Color32(236, 188, 180, 255);
        private static readonly Color SliderTrackCol = new Color(0.22f, 0.34f, 0.40f, 0.52f);
        private static readonly Color SliderFillCol = new Color(0.87f, 0.71f, 0.46f, 0.94f);

        private sealed class UiFonts
        {
            public Font TitleFont;
            public Font NavFont;
            public Font BodyFont;
            public Font BodyBoldFont;
        }

        private sealed class UiSprites
        {
            public Sprite MistHighlight;
            public Sprite SoftRule;
            public Sprite VerticalFadeRule;
            public Sprite SliderKnob;
            public Sprite ToggleRing;
            public Sprite Checkmark;
            public Sprite CheckboxBox;
        }

        // =========================================================================
        // Orkestrasi Pass Desain Ulang & Setup Backdrop Atmosferik Bersama
        // =========================================================================

        [MenuItem("No Rainbow After/Apply Menu & Pause UI Redesign")]
        public static void ApplyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before applying menu UI redesign.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes before applying menu UI redesign.");

            UiSprites sprites = EnsureUiSprites();
            UiFonts fonts = LoadUiFonts();

            Material menuWeatherMat = EnsureMaterial(MenuAtmosphereMatPath, "NoRainbowAfter/UI/MenuAtmosphere");

            Material pauseScrimMat = EnsureMaterial(PauseScrimMatPath, "NoRainbowAfter/UI/PauseScrim");
            pauseScrimMat.SetFloat("_ShowShadowFigure", 1f);
            pauseScrimMat.SetFloat("_StressLevel", 0.5f);
            EditorUtility.SetDirty(pauseScrimMat);

            Material settingsScrimMat = EnsureMaterial(SettingsScrimMatPath, "NoRainbowAfter/UI/PauseScrim");
            settingsScrimMat.SetFloat("_ShowShadowFigure", 0.28f);
            settingsScrimMat.SetFloat("_StressLevel", 0.25f);
            EditorUtility.SetDirty(settingsScrimMat);

            ApplyMainMenu(fonts, sprites, menuWeatherMat, settingsScrimMat);
            ApplyCredits(fonts, sprites, menuWeatherMat, settingsScrimMat);
            ApplyPauseScene(SceneFlow.PathFor(GameScene.Chapter1), fonts, sprites, pauseScrimMat, hasCheckpointAndQuality: true);
            ApplyPauseScene(SceneFlow.PathFor(GameScene.Chapter2), fonts, sprites, pauseScrimMat, hasCheckpointAndQuality: true);
            ApplyPauseScene(SceneFlow.PathFor(GameScene.Chapter3), fonts, sprites, pauseScrimMat, hasCheckpointAndQuality: true);
            ApplyPauseScene(SceneFlow.PathFor(GameScene.FirstPersonTest), fonts, sprites, pauseScrimMat, hasCheckpointAndQuality: false);

            AssetDatabase.SaveAssets();
            Debug.Log("[NRA] Clean minimal Menu & Pause UI redesign applied successfully.");
        }

        private static UiFonts LoadUiFonts()
        {
            Font titleFont = AssetDatabase.LoadAssetAtPath<Font>(TitleFontPath);
            Font navFont = AssetDatabase.LoadAssetAtPath<Font>(NavFontPath);
            Font bodyFont = AssetDatabase.LoadAssetAtPath<Font>(BodyFontPath);
            Font bodyBoldFont = AssetDatabase.LoadAssetAtPath<Font>(BodyBoldFontPath);
            if (titleFont == null || navFont == null || bodyFont == null || bodyBoldFont == null)
            {
                throw new InvalidOperationException(
                    $"Missing required UI font(s): Title={TitleFontPath} ({titleFont != null}), Nav={NavFontPath} ({navFont != null}), Body={BodyFontPath} ({bodyFont != null}), BodyBold={BodyBoldFontPath} ({bodyBoldFont != null}).");
            }
            return new UiFonts
            {
                TitleFont = titleFont,
                NavFont = navFont,
                BodyFont = bodyFont,
                BodyBoldFont = bodyBoldFont
            };
        }

        private static void BuildAtmosphereBackdrop(
            Transform canvasTransform,
            Texture2D artwork,
            AudioClip rainAudio,
            Material weatherMat,
            float motionAmount,
            float rainVolume)
        {
            Transform oldBackdrop = canvasTransform.Find("Backdrop");
            if (oldBackdrop != null) UnityEngine.Object.DestroyImmediate(oldBackdrop.gameObject);
            Transform oldAtmos = canvasTransform.Find("MenuAtmosphere");
            if (oldAtmos != null) UnityEngine.Object.DestroyImmediate(oldAtmos.gameObject);

            var atmosRoot = new GameObject("MenuAtmosphere", typeof(RectTransform));
            atmosRoot.transform.SetParent(canvasTransform, false);
            atmosRoot.transform.SetAsFirstSibling();
            Stretch((RectTransform)atmosRoot.transform);

            RawImage artImg = CreateRawImage("GeneratedArtwork", atmosRoot.transform);
            artImg.texture = artwork;
            RawImage weatherImg = CreateRawImage("AnimatedRainAndMist", atmosRoot.transform);
            weatherImg.material = weatherMat;

            var atmos = atmosRoot.AddComponent<MenuAtmosphere>();
            var atmosSo = new SerializedObject(atmos);
            atmosSo.FindProperty("artwork").objectReferenceValue = artImg;
            atmosSo.FindProperty("weather").objectReferenceValue = weatherImg;
            atmosSo.FindProperty("motionAmount").floatValue = motionAmount;
            atmosSo.FindProperty("rainAmbienceClip").objectReferenceValue = rainAudio;
            atmosSo.FindProperty("rainTargetVolume").floatValue = rainVolume;
            atmosSo.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
