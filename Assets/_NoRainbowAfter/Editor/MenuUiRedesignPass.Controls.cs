using NoRainbowAfter.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.Editor
{
    /// <summary>
    /// Penataan komponen kontrol UI (tombol editorial dengan MenuItemFocus,
    /// tab preset kualitas organik, slider tetes hujan, &amp; toggle centang) pada MenuUiRedesignPass.
    /// </summary>
    public static partial class MenuUiRedesignPass
    {
        // =========================================================================
        // Tombol Fokus Editorial & Tab Preset Kualitas
        // =========================================================================

        private static void StyleEditorialButton(
            Button button,
            string captionText,
            Font font,
            UiSprites sprites,
            float y,
            float width,
            float height,
            int fontSize,
            bool isCautionAction)
        {
            PlaceMenuLeft((RectTransform)button.transform, y, new Vector2(width, height));
            ConfigureFocusButtonVisuals(button, captionText, font, sprites, fontSize, isCautionAction);
        }

        private static void StylePauseActionButton(
            Button button,
            string captionText,
            Font font,
            UiSprites sprites,
            Vector2 pos,
            Vector2 size,
            int fontSize,
            bool isCautionAction)
        {
            PlaceCenterLeft((RectTransform)button.transform, pos, size);
            ConfigureFocusButtonVisuals(button, captionText, font, sprites, fontSize, isCautionAction);
        }

        private static void ConfigureFocusButtonVisuals(
            Button button,
            string captionText,
            Font font,
            UiSprites sprites,
            int fontSize,
            bool isCautionAction)
        {
            var hitArea = button.GetComponent<Image>();
            hitArea.sprite = null;
            hitArea.color = Color.clear;
            hitArea.raycastTarget = true;

            Transform oldFill = button.transform.Find("FocusFill");
            if (oldFill != null) UnityEngine.Object.DestroyImmediate(oldFill.gameObject);
            var fillGo = new GameObject("FocusFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(button.transform, false);
            fillGo.transform.SetAsFirstSibling();
            var fillRect = (RectTransform)fillGo.transform;
            Stretch(fillRect);
            fillRect.offsetMin = new Vector2(-12f, -6f);
            fillRect.offsetMax = new Vector2(20f, 6f);
            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = sprites.MistHighlight;
            fillImg.color = isCautionAction
                ? new Color(0.52f, 0.16f, 0.16f, 0f)
                : new Color(0.62f, 0.48f, 0.30f, 0f);
            fillImg.raycastTarget = false;
            fillImg.enabled = false;

            Transform captionTr = button.transform.Find("Caption");
            Text caption = captionTr != null ? captionTr.GetComponent<Text>() : button.GetComponentInChildren<Text>(true);
            if (caption != null)
            {
                caption.gameObject.name = "Caption";
                StyleText(caption, font, fontSize, Color.white, TextAnchor.MiddleLeft, true);
                caption.text = captionText;
                Stretch(caption.rectTransform);
                caption.rectTransform.offsetMin = new Vector2(20f, 0f);
                caption.rectTransform.offsetMax = new Vector2(-16f, 0f);
                button.targetGraphic = caption;
            }

            var colors = button.colors;
            colors.normalColor = isCautionAction ? new Color32(168, 176, 180, 255) : new Color32(178, 196, 202, 255);
            colors.highlightedColor = isCautionAction ? QuietCrimsonHover : HoverIvory;
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = IvoryInk;
            colors.disabledColor = DisabledMist;
            colors.fadeDuration = 0.15f;
            button.colors = colors;

            Transform oldMarker = button.transform.Find("FocusMarker");
            if (oldMarker != null) UnityEngine.Object.DestroyImmediate(oldMarker.gameObject);
            var markerGo = new GameObject("FocusMarker", typeof(RectTransform), typeof(Image));
            markerGo.transform.SetParent(button.transform, false);
            var mr = (RectTransform)markerGo.transform;
            mr.anchorMin = mr.anchorMax = new Vector2(0f, 0.5f);
            mr.pivot = new Vector2(0f, 0.5f);
            mr.anchoredPosition = new Vector2(0f, 0f);
            mr.sizeDelta = new Vector2(18f, 2f);
            Image markerImg = markerGo.GetComponent<Image>();
            markerImg.color = isCautionAction ? new Color32(208, 114, 106, 255) : DoorwayAmber;
            markerImg.raycastTarget = false;
            markerImg.enabled = false;

            var focus = button.GetComponent<MenuItemFocus>();
            if (focus == null) focus = button.gameObject.AddComponent<MenuItemFocus>();
            var so = new SerializedObject(focus);
            so.FindProperty("marker").objectReferenceValue = markerImg;
            so.FindProperty("highlightFill").objectReferenceValue = fillImg;
            so.FindProperty("captionRect").objectReferenceValue = caption != null ? caption.rectTransform : null;
            so.FindProperty("hoverShiftX").floatValue = 12f;
            so.FindProperty("markerExpandedWidth").floatValue = 20f;
            so.FindProperty("fillTargetAlpha").floatValue = isCautionAction ? 0.36f : 0.32f;
            so.FindProperty("playAudio").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Button StyleOrganicQualityTab(
            Button button,
            string captionText,
            Font font,
            UiSprites sprites,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 pos,
            Vector2 size)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var oldFocus = button.GetComponent<MenuItemFocus>();
            if (oldFocus != null) UnityEngine.Object.DestroyImmediate(oldFocus);
            Transform oldMarker = button.transform.Find("FocusMarker");
            if (oldMarker != null) UnityEngine.Object.DestroyImmediate(oldMarker.gameObject);
            Transform oldFill = button.transform.Find("FocusFill");
            if (oldFill != null) UnityEngine.Object.DestroyImmediate(oldFill.gameObject);
            Transform oldBorder = button.transform.Find("Border");
            if (oldBorder != null) UnityEngine.Object.DestroyImmediate(oldBorder.gameObject);

            Image bg = button.GetComponent<Image>();
            bg.sprite = sprites.MistHighlight;
            bg.type = Image.Type.Simple;
            bg.color = captionText == "Tinggi"
                ? new Color(0.70f, 0.55f, 0.34f, 0.24f)
                : new Color(0f, 0f, 0f, 0f);
            bg.raycastTarget = true;
            button.targetGraphic = bg;

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.22f, 1.18f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.92f, 0.90f, 0.86f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;

            Image activeBar = UpsertImage(button.transform, "ActiveBar", sprites.SoftRule, DoorwayAmber);
            activeBar.rectTransform.anchorMin = new Vector2(0.16f, 0f);
            activeBar.rectTransform.anchorMax = new Vector2(0.84f, 0f);
            activeBar.rectTransform.pivot = new Vector2(0.5f, 0f);
            activeBar.rectTransform.anchoredPosition = new Vector2(0f, 3f);
            activeBar.rectTransform.sizeDelta = new Vector2(0f, 2f);
            activeBar.raycastTarget = false;
            activeBar.gameObject.SetActive(captionText == "Tinggi");

            Text caption = button.GetComponentInChildren<Text>(true);
            if (caption != null)
            {
                StyleText(caption, font, 22, SoftPaper, TextAnchor.MiddleCenter, true);
                caption.text = captionText;
                Stretch(caption.rectTransform);
                caption.rectTransform.offsetMin = Vector2.zero;
                caption.rectTransform.offsetMax = Vector2.zero;
            }

            button.interactable = true;
            return button;
        }

        // =========================================================================
        // Slider & Toggle Checkbox Organik
        // =========================================================================

        private static void StyleSlider(Slider slider, UiSprites sprites)
        {
            if (slider == null) return;
            Transform root = slider.transform;

            Transform track = root.Find("Track");
            if (track == null) track = root.Find("Background");
            if (track == null)
            {
                track = new GameObject("Track", typeof(RectTransform), typeof(Image)).transform;
                track.SetParent(root, false);
            }
            var trackRect = (RectTransform)track;
            trackRect.anchorMin = new Vector2(0f, 0.5f);
            trackRect.anchorMax = new Vector2(1f, 0.5f);
            trackRect.pivot = new Vector2(0.5f, 0.5f);
            trackRect.offsetMin = new Vector2(0f, -1.5f);
            trackRect.offsetMax = new Vector2(0f, 1.5f);
            Image trackImg = track.GetComponent<Image>();
            if (trackImg == null) trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = null;
            trackImg.color = SliderTrackCol;
            trackImg.raycastTarget = false;
            track.SetAsFirstSibling();

            Transform fillArea = root.Find("FillArea");
            if (fillArea == null)
            {
                fillArea = new GameObject("FillArea", typeof(RectTransform)).transform;
                fillArea.SetParent(root, false);
            }
            var fillAreaRect = (RectTransform)fillArea;
            fillAreaRect.anchorMin = new Vector2(0f, 0.5f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.5f);
            fillAreaRect.pivot = new Vector2(0.5f, 0.5f);
            fillAreaRect.offsetMin = new Vector2(0f, -1.75f);
            fillAreaRect.offsetMax = new Vector2(0f, 1.75f);
            fillArea.SetSiblingIndex(1);

            Transform fill = fillArea.Find("Fill");
            if (fill == null)
            {
                fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).transform;
                fill.SetParent(fillArea, false);
            }
            var fillRect = (RectTransform)fill;
            float norm = Mathf.InverseLerp(slider.minValue, slider.maxValue, slider.value);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(Mathf.Clamp01(norm), 1f);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            Image fillImg = fill.GetComponent<Image>();
            if (fillImg == null) fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = null;
            fillImg.color = SliderFillCol;
            fillImg.raycastTarget = false;
            slider.fillRect = fillRect;

            Transform handleArea = root.Find("HandleArea");
            if (handleArea == null) handleArea = root.Find("Handle Slide Area");
            if (handleArea == null)
            {
                handleArea = new GameObject("HandleArea", typeof(RectTransform)).transform;
                handleArea.SetParent(root, false);
            }
            var handleAreaRect = (RectTransform)handleArea;
            handleAreaRect.anchorMin = new Vector2(0f, 0.5f);
            handleAreaRect.anchorMax = new Vector2(1f, 0.5f);
            handleAreaRect.pivot = new Vector2(0.5f, 0.5f);
            handleAreaRect.offsetMin = new Vector2(11f, -11f);
            handleAreaRect.offsetMax = new Vector2(-11f, 11f);
            handleArea.SetAsLastSibling();

            Transform handle = handleArea.Find("Handle");
            if (handle == null && slider.handleRect != null) handle = slider.handleRect;
            if (handle == null)
            {
                handle = new GameObject("Handle", typeof(RectTransform), typeof(Image)).transform;
                handle.SetParent(handleArea, false);
            }
            var handleRect = (RectTransform)handle;
            handleRect.anchorMin = new Vector2(Mathf.Clamp01(norm), 0f);
            handleRect.anchorMax = new Vector2(Mathf.Clamp01(norm), 1f);
            handleRect.pivot = new Vector2(0.5f, 0.5f);
            handleRect.anchoredPosition = Vector2.zero;
            handleRect.sizeDelta = new Vector2(22f, 0f);
            Image handleImg = handle.GetComponent<Image>();
            if (handleImg == null) handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.sprite = sprites.SliderKnob;
            handleImg.color = IvoryInk;
            handleImg.raycastTarget = true;

            slider.handleRect = handleRect;
            slider.targetGraphic = handleImg;
            var colors = slider.colors;
            colors.normalColor = IvoryInk;
            colors.highlightedColor = DoorwayAmber;
            colors.selectedColor = DoorwayAmber;
            colors.pressedColor = Color.white;
            colors.fadeDuration = 0.12f;
            slider.colors = colors;
        }

        private static void StyleOrganicToggle(Toggle toggle, UiSprites sprites, Vector2 pos)
        {
            if (toggle == null) return;
            var rect = (RectTransform)toggle.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(26f, 26f);

            Transform oldBorder = toggle.transform.Find("Border");
            if (oldBorder != null) UnityEngine.Object.DestroyImmediate(oldBorder.gameObject);

            Image bg = toggle.GetComponent<Image>();
            bg.sprite = sprites.CheckboxBox;
            bg.type = Image.Type.Simple;
            bg.color = new Color(0.82f, 0.88f, 0.90f, 0.85f);

            Transform markTr = toggle.transform.Find("Checkmark");
            if (markTr != null)
            {
                var mr = (RectTransform)markTr;
                Stretch(mr);
                mr.offsetMin = new Vector2(4f, 4f);
                mr.offsetMax = new Vector2(-4f, -4f);
                Image markImg = markTr.GetComponent<Image>();
                markImg.sprite = sprites.Checkmark;
                markImg.color = DoorwayAmber;
                markImg.raycastTarget = false;
                toggle.graphic = markImg;
            }
            toggle.targetGraphic = bg;
        }

        private static Slider UpsertSliderFromTemplate(Transform parent, GameObject template, string name, float min, float max, float val)
        {
            Transform existing = parent.Find(name);
            if (existing == null)
            {
                GameObject clone = UnityEngine.Object.Instantiate(template, parent, false);
                clone.name = name;
                existing = clone.transform;
            }
            var slider = existing.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = val;
            return slider;
        }
    }
}
