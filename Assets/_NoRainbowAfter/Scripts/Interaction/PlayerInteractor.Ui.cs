using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.Interaction
{
    /// <summary>
    /// Pembangun UI titik bidik, prompt tombol [E], dan panel inspeksi catatan/foto
    /// pada PlayerInteractor.
    /// </summary>
    public sealed partial class PlayerInteractor
    {
        // =========================================================================
        // Tata Letak Panel Inspeksi & Konstruksi Kanvas Interaksi
        // =========================================================================

        private void ApplyInspectionLayout(string title, string text, Texture2D photo)
        {
            bool hasPhoto = photo != null;
            inspectionPhoto.texture = photo;
            inspectionPhoto.gameObject.SetActive(hasPhoto);

            heading.text = title;
            heading.rectTransform.anchoredPosition = new Vector2(0, hasPhoto ? 290 : 210);
            heading.alignment = hasPhoto ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;

            body.text = text;
            body.rectTransform.anchoredPosition = new Vector2(0, hasPhoto ? -220 : -10);
            body.rectTransform.sizeDelta = new Vector2(900, hasPhoto ? 90 : 340);
            body.alignment = hasPhoto ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft;
        }

        private void BuildUi()
        {
            var root = new GameObject("Interaction UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            reticle = Label(root.transform, "Reticle", "·", 28, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(40, 40));
            prompt = Label(root.transform, "Prompt", "", 25, TextAnchor.MiddleCenter, new Vector2(0, -55), new Vector2(600, 50));
            var promptOutline = prompt.gameObject.AddComponent<Outline>();
            promptOutline.effectColor = new Color(0f, 0f, 0f, .9f);
            promptOutline.effectDistance = new Vector2(1.5f, -1.5f);

            overlay = new GameObject("Inspect", typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(root.transform, false);
            var rect = (RectTransform)overlay.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().color = new Color(.015f, .018f, .02f, .95f);
            overlay.GetComponent<Image>().raycastTarget = false;

            heading = Label(overlay.transform, "Title", "", 38, TextAnchor.MiddleLeft, new Vector2(0, 210), new Vector2(900, 80));
            body = Label(overlay.transform, "Body", "", 30, TextAnchor.UpperLeft, new Vector2(0, -10), new Vector2(900, 340));

            var photoObject = new GameObject("Foto cetak", typeof(RectTransform), typeof(RawImage));
            photoObject.transform.SetParent(overlay.transform, false);
            inspectionPhoto = photoObject.GetComponent<RawImage>();
            inspectionPhoto.raycastTarget = false;
            var photoRect = inspectionPhoto.rectTransform;
            photoRect.anchorMin = photoRect.anchorMax = new Vector2(.5f, .5f);
            photoRect.anchoredPosition = new Vector2(0, 45);
            photoRect.sizeDelta = new Vector2(418, 418);

            Label(overlay.transform, "Close", "[F]  Tutup", 23, TextAnchor.MiddleCenter, new Vector2(0, -330), new Vector2(500, 50));
            overlay.SetActive(false);
        }

        private static Text Label(Transform parent, string name, string value, int size, TextAnchor align, Vector2 position, Vector2 dimensions)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;

            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = align;
            text.color = new Color(.94f, .94f, .90f);
            text.text = value;
            text.raycastTarget = false;
            return text;
        }
    }
}
