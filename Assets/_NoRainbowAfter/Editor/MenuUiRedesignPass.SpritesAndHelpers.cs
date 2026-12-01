using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoRainbowAfter.Editor
{
    /// <summary>
    /// Sintesis sprite UI prosedural (Signed Distance Field / fungsi analitik 2D),
    /// manajemen material shader, serta helper layout RectTransform &amp; SerializedObject
    /// pada MenuUiRedesignPass.
    ///
    /// [GRAFIKA KOMPUTER]
    /// - Menghasilkan tekstur sprite PNG secara analitik per piksel (mist highlight berpola sinus,
    ///   garis aturan pudar, orb tetes hujan dengan halo radial, cincin SDF, dan tanda centang berbasis
    ///   jarak segmen garis) agar UI tajam pada berbagai skala resolusi.
    /// </summary>
    public static partial class MenuUiRedesignPass
    {
        // =========================================================================
        // Generator Tekstur & Sprite SDF Prosedural
        // =========================================================================

        private static UiSprites EnsureUiSprites()
        {
            Directory.CreateDirectory(SpriteDir);
            return new UiSprites
            {
                MistHighlight = SaveProceduralSprite("UI_MistHighlight.png", BuildOrganicMistHighlightTex(256, 64), Vector4.zero),
                SoftRule = SaveProceduralSprite("UI_SoftRule.png", BuildSoftRuleTex(256, 8), Vector4.zero),
                VerticalFadeRule = SaveProceduralSprite("UI_VerticalFadeRule.png", BuildVerticalFadeRuleTex(8, 256), Vector4.zero),
                SliderKnob = SaveProceduralSprite("UI_SliderKnob.png", BuildRaindropOrbKnobTex(48), Vector4.zero),
                ToggleRing = SaveProceduralSprite("UI_ToggleRing.png", BuildSoftRingTex(48), Vector4.zero),
                Checkmark = SaveProceduralSprite("UI_Checkmark.png", BuildCheckmarkTex(48), Vector4.zero),
                CheckboxBox = SaveProceduralSprite("UI_CheckboxBox.png", BuildCheckboxBoxTex(48), Vector4.zero)
            };
        }

        private static Sprite SaveProceduralSprite(string fileName, Texture2D tex, Vector4 border)
        {
            string path = SpriteDir + fileName;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Texture2D BuildOrganicMistHighlightTex(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / (height - 1);
                float verticalBell = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 1.45f);
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / (width - 1);
                    float leftFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.14f));
                    float rightFade = Mathf.Pow(1f - u, 1.75f);
                    float wisp = 0.84f + 0.16f * Mathf.Sin(u * 14f + v * 5.2f) * Mathf.Cos(u * 7.3f - v * 9.1f);
                    float alpha = Mathf.Clamp01(leftFade * rightFade * verticalBell * wisp);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildSoftRuleTex(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / (height - 1);
                float vy = Mathf.Sin(v * Mathf.PI);
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / (width - 1);
                    float alpha = Mathf.Pow(1f - u, 1.75f) * vy;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildVerticalFadeRuleTex(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / (height - 1);
                float vy = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 1.35f);
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / (width - 1);
                    float vx = Mathf.Sin(u * Mathf.PI);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, vx * vy));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildRaindropOrbKnobTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float outerGlowR = half - 1.0f;
            float coreR = half * 0.62f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dy = (y + 0.5f) - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Clamp01(coreR - d + 0.8f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - d / outerGlowR), 2.4f) * 0.42f;
                    float alpha = Mathf.Clamp01(Mathf.Max(core, halo));
                    float shade = Mathf.Lerp(0.86f, 1f, core);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildSoftRingTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float ringR = half - 4.5f;
            float halfThick = 1.6f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dy = (y + 0.5f) - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(halfThick - Mathf.Abs(d - ringR) + 0.85f);
                    float innerTint = Mathf.Clamp01(ringR - d) * 0.14f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(ring, innerTint))));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildCheckmarkTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 p0 = new Vector2(0.22f, 0.50f) * size;
            Vector2 p1 = new Vector2(0.43f, 0.28f) * size;
            Vector2 p2 = new Vector2(0.80f, 0.74f) * size;
            float thickness = size * 0.082f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(DistToSegment(p, p0, p1), DistToSegment(p, p1, p2));
                    float alpha = Mathf.Clamp01(thickness - d + 0.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildCheckboxBoxTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            int pad = 4;
            int innerMin = pad;
            int innerMax = size - 1 - pad;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x < innerMin || x > innerMax || y < innerMin || y > innerMax)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    int edgeDist = Mathf.Min(Mathf.Min(x - innerMin, innerMax - x), Mathf.Min(y - innerMin, innerMax - y));
                    if (edgeDist == 0)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.90f));
                    else if (edgeDist == 1)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.45f));
                    else
                        tex.SetPixel(x, y, new Color(0.04f, 0.07f, 0.09f, 0.36f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, Vector2.Dot(ab, ab)));
            return Vector2.Distance(p, a + ab * t);
        }

        // =========================================================================
        // Helper Material, Konstruksi UI, & Penempatan RectTransform
        // =========================================================================

        private static Material EnsureMaterial(string path, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
                throw new InvalidOperationException("Shader not found: " + shaderName);

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static RawImage CreateRawImage(string name, Transform parent)
        {
            var raw = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            raw.transform.SetParent(parent, false);
            Stretch(raw.rectTransform);
            raw.raycastTarget = false;
            return raw;
        }

        private static Image UpsertImage(Transform parent, string name, Sprite sprite, Color color)
        {
            Transform tr = parent.Find(name);
            GameObject go = tr != null ? tr.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image));
            if (tr == null) go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            if (img == null) img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            return img;
        }

        private static Text UpsertText(Transform parent, string name, Font font, int fontSize, Color color, TextAnchor align, bool addShadow = false)
        {
            Transform tr = parent.Find(name);
            GameObject go = tr != null ? tr.gameObject : new GameObject(name, typeof(RectTransform), typeof(Text));
            if (tr == null) go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            if (txt == null) txt = go.AddComponent<Text>();
            StyleText(txt, font, fontSize, color, align, addShadow);
            return txt;
        }

        private static void StyleText(Text text, Font font, int size, Color color, TextAnchor align, bool addShadow = false)
        {
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Normal;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            if (addShadow)
            {
                var shadow = text.GetComponent<Shadow>();
                if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0.012f, 0.024f, 0.86f);
                shadow.effectDistance = new Vector2(1.2f, -1.6f);
            }
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private static void PlaceMenuLeft(RectTransform rect, float y, Vector2 size, float xOffset = 0f)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.075f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(xOffset, y);
        }

        private static void PlaceCenter(RectTransform rect, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = pos;
        }

        private static void PlaceCenterLeft(RectTransform rect, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = pos;
        }

        private static GameObject FindRoot(Scene scene, string rootName)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == rootName) return root;
            return null;
        }

        private static void AssignObjectRef(UnityEngine.Object target, string fieldName, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(target);
            }
        }
    }
}
