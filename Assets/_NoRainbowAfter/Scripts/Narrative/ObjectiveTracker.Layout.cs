using UnityEngine;
using UnityEngine.UI;

namespace NoRainbowAfter.Narrative
{
    /// <summary>
    /// Penataan tata letak teks panduan objektif di pojok kiri atas HUD beserta bullet indicator
    /// pada ObjectiveTracker.
    /// </summary>
    public sealed partial class ObjectiveTracker
    {
        // =========================================================================
        // Layout HUD Pojok Kiri Atas & Visibilitas Bullet
        // =========================================================================

        private void EnsureTopLeftObjectiveLayout()
        {
            if (objective == null || hint == null)
            {
                return;
            }

            RectTransform objRect = objective.rectTransform;
            if (layoutApplied && objRect.anchoredPosition == lastObjectivePos)
            {
                return;
            }
            layoutApplied = true;
            lastObjectivePos = objRect.anchoredPosition;

            RectTransform hintRect = hint.rectTransform;
            if (hintRect.parent != objRect.parent)
            {
                hintRect.SetParent(objRect.parent, false);
            }

            hintRect.anchorMin = objRect.anchorMin;
            hintRect.anchorMax = objRect.anchorMax;
            hintRect.pivot = new Vector2(0f, 1f);

            float objLeftX = objRect.anchoredPosition.x - objRect.pivot.x * objRect.sizeDelta.x;
            float objBottomY = objRect.anchoredPosition.y - objRect.pivot.y * objRect.sizeDelta.y;

            hintRect.anchoredPosition = new Vector2(objLeftX + 22f, objBottomY - 2f);
            hintRect.sizeDelta = new Vector2(560f, 84f);

            hint.alignment = TextAnchor.UpperLeft;
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            hint.verticalOverflow = VerticalWrapMode.Overflow;
            hint.fontSize = Mathf.Max(16, objective.fontSize - 8);
            hint.lineSpacing = 1.15f;
            hint.color = new Color(0.84f, 0.89f, 0.88f, 0.90f);

            if (bulletLabel == null)
            {
                Transform existing = objRect.parent != null ? objRect.parent.Find("ObjectiveBullet") : null;
                if (existing != null)
                {
                    bulletLabel = existing.GetComponent<Text>();
                }
            }
            if (bulletLabel == null)
            {
                var bulletGo = new GameObject("ObjectiveBullet", typeof(RectTransform), typeof(Text));
                bulletGo.transform.SetParent(objRect.parent, false);
                bulletLabel = bulletGo.GetComponent<Text>();
            }

            RectTransform bulletRect = bulletLabel.rectTransform;
            bulletRect.anchorMin = objRect.anchorMin;
            bulletRect.anchorMax = objRect.anchorMax;
            bulletRect.pivot = new Vector2(0f, 1f);
            bulletRect.anchoredPosition = new Vector2(objLeftX + 4f, objBottomY - 2f);
            bulletRect.sizeDelta = new Vector2(20f, 32f);

            bulletLabel.font = hint.font;
            bulletLabel.fontSize = hint.fontSize;
            bulletLabel.alignment = TextAnchor.UpperLeft;
            bulletLabel.color = hint.color;
            bulletLabel.text = "•";
            bulletLabel.raycastTarget = false;
            UpdateBulletVisibility();
        }

        private void UpdateBulletVisibility()
        {
            if (bulletLabel != null)
            {
                bulletLabel.enabled = hint != null && !string.IsNullOrWhiteSpace(hint.text);
            }
        }
    }
}
