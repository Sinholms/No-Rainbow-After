using NoRainbowAfter.Quality;
using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.UI
{
    /// <summary>
    /// Animasi transisi fade intro &amp; shader scrim pengaturan, kontrol volume utama,
    /// serta pemilihan preset kualitas grafis URP pada ShellScreen.
    /// </summary>
    public sealed partial class ShellScreen
    {
        // =========================================================================
        // Animasi Transisi Intro / Scrim & Panel Pengaturan
        // =========================================================================

        private void UpdateTransitions()
        {
            if (introFadeOverlay != null && introFadeAlpha > 0f)
            {
                introFadeAlpha = Mathf.MoveTowards(introFadeAlpha, 0f, Time.unscaledDeltaTime * 1.65f);
                Color c = introFadeOverlay.color;
                c.a = introFadeAlpha * introFadeAlpha;
                introFadeOverlay.color = c;
                if (introFadeAlpha <= 0.001f)
                {
                    introFadeAlpha = 0f;
                    introFadeOverlay.gameObject.SetActive(false);
                }
            }

            if (settingsCanvasGroup != null && settingsPanel != null && settingsPanel.activeSelf && settingsFadeAlpha < 1f)
            {
                settingsFadeAlpha = Mathf.MoveTowards(settingsFadeAlpha, 1f, Time.unscaledDeltaTime * 6.5f);
                settingsCanvasGroup.alpha = 1f - (1f - settingsFadeAlpha) * (1f - settingsFadeAlpha);
            }

            if (settingsScrimInstance != null && settingsPanel != null && settingsPanel.activeSelf)
            {
                settingsScrimInstance.SetFloat("_UnscaledTime", Time.unscaledTime);
                if (settingsScrimRect != null && settingsScrimRect.rect.height > 1f)
                    settingsScrimInstance.SetFloat("_Aspect", settingsScrimRect.rect.width / settingsScrimRect.rect.height);
            }
        }

        private void ShowSettings(bool visible)
        {
            if (settingsPanel == null) return;
            settingsPanel.SetActive(visible);
            if (visible && masterVolume != null)
            {
                masterVolume.SetValueWithoutNotify(AudioListener.volume);
                UpdateVolumeLabel(AudioListener.volume);
            }
            if (settingsCanvasGroup != null)
            {
                settingsFadeAlpha = visible ? 0.12f : 0f;
                settingsCanvasGroup.alpha = visible ? settingsFadeAlpha : 0f;
            }
            MenuUiAudio.PlayPanelTransition();
            RefreshState();
            Focus(visible ? (Selectable)masterVolume : settingsButton);
            if (!visible) PlayerPrefs.Save();
        }

        // =========================================================================
        // Kontrol Volume Utama & Preset Kualitas Grafis URP
        // =========================================================================

        private void SetVolume(float value)
        {
            AudioListener.volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat("NRA.MasterVolume", AudioListener.volume);
            UpdateVolumeLabel(AudioListener.volume);
        }

        private void UpdateVolumeLabel(float value)
        {
            if (volumeValue != null) volumeValue.text = Mathf.RoundToInt(value * 100f) + "%";
        }

        public void SelectQualityPreset(QualityPreset preset)
        {
            GraphicsQualityService.ApplyPreset(preset, savePreference: true);
            MenuUiAudio.PlayConfirm();
        }

        private void RefreshQualityControls(QualityPreset activePreset)
        {
            if (qualityPresetLabel != null)
                qualityPresetLabel.text = "Kualitas Grafis  —  " + GraphicsQualityService.GetDisplayLabel(activePreset);
            StyleMenuQualityButton(qualityLowButton, activePreset == QualityPreset.Low);
            StyleMenuQualityButton(qualityMediumButton, activePreset == QualityPreset.Medium);
            StyleMenuQualityButton(qualityHighButton, activePreset == QualityPreset.High);
        }

        private static void StyleMenuQualityButton(Button button, bool selected)
        {
            if (button == null) return;
            var bg = button.GetComponent<Image>();
            if (bg != null)
                bg.color = selected ? QualitySelectedBg : QualityIdleBg;

            Transform activeBar = button.transform.Find("ActiveBar");
            if (activeBar != null) activeBar.gameObject.SetActive(selected);

            Transform outline = button.transform.Find("Border");
            if (outline != null) outline.gameObject.SetActive(false);

            var caption = button.GetComponentInChildren<Text>(true);
            if (caption != null)
            {
                caption.color = selected ? QualitySelectedText : QualityIdleText;
                caption.fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
            }
        }
    }
}
