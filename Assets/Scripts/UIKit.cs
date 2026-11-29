using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cove
{
    /// Runtime-made UI sprites (rounded box, circle, ring, star) and small builders.
    public static class UIKit
    {
        static Sprite rounded, circle, ring, star, diamond, glow, vgrad;
        public static TMP_FontAsset Font;
        public static Material Outline;

        public static Sprite Rounded => rounded ? rounded : rounded = MakeRounded(64, 24);
        public static Sprite Circle => circle ? circle : circle = MakeShape(128, (x, y) => Disc(x, y, 0.5f));
        public static Sprite Ring => ring ? ring : ring = MakeShape(128, (x, y) => Mathf.Min(Disc(x, y, 0.5f), 1f - Disc(x, y, 0.4f)));
        public static Sprite Diamond => diamond ? diamond : diamond = MakeShape(128, (x, y) => Mathf.Clamp01((0.46f - (Mathf.Abs(x - 0.5f) * 1.25f + Mathf.Abs(y - 0.5f))) * 128f + 0.5f));
        public static Sprite Glow => glow ? glow : glow = MakeShape(128, (x, y) => { float d = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f)) * 2f; return Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d); });
        public static Sprite VGrad => vgrad ? vgrad : vgrad = MakeShape(64, (x, y) => y * y);
        public static Sprite Star => star ? star : star = MakeShape(128, StarShape);

        delegate float Shape(float x, float y);

        static float Disc(float x, float y, float r)
        {
            float d = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f));
            return Mathf.Clamp01((r - d) * 128f + 0.5f);
        }

        static float StarShape(float x, float y)
        {
            float px = x - 0.5f, py = y - 0.52f;
            float a = Mathf.Atan2(py, px) + Mathf.PI / 2f;
            float d = Mathf.Sqrt(px * px + py * py);
            float k = Mathf.PI * 2f / 5f;
            float m = Mathf.Repeat(a, k) - k / 2f;
            // distance to a star edge, approximated with a polar profile
            float outer = 0.48f, inner = 0.21f;
            float t = Mathf.Abs(m) / (k / 2f);
            float edge = Mathf.Lerp(outer, inner, Mathf.Pow(t, 0.85f));
            edge = 1f / Mathf.Lerp(1f / outer, 1f / inner, t);
            return Mathf.Clamp01((edge - d) * 128f + 0.5f);
        }

        static Sprite MakeShape(int size, Shape f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = f((x + 0.5f) / size, (y + 0.5f) / size);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static Image Img(string name, Transform parent, Sprite s, Color c, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = Rect(name, parent, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s; img.color = c;
            if (s != null && s.border != Vector4.zero) img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color c, Vector2 anchor, Vector2 pos, Vector2 box, bool outline = true, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = Rect(name, parent, anchor, pos, box);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Font;
            if (outline && Outline) t.fontSharedMaterial = Outline;
            t.text = text; t.fontSize = size; t.color = c; t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
