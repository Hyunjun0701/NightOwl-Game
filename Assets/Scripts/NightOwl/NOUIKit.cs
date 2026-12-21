using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NightOwl
{
    // Small helpers to build a styled uGUI in code.
    public static class NOUIKit
    {
        // ---- premium theme: one ink base, ivory type, a single cool accent; colour is used sparingly.
        public static readonly Color Ink = new Color(0.028f, 0.034f, 0.052f, 0.9f);
        public static readonly Color InkSoft = new Color(0.05f, 0.06f, 0.085f, 0.78f);
        public static readonly Color Ivory = new Color(0.93f, 0.92f, 0.88f);
        public static readonly Color Muted = new Color(0.55f, 0.59f, 0.66f);
        public static readonly Color Hair = new Color(0.93f, 0.92f, 0.88f, 0.16f);
        public static readonly Color AccentIce = new Color(0.55f, 0.9f, 1f);
        public static readonly Color AccentGold = new Color(1f, 0.78f, 0.45f);

        // Accents stay close to the caller's signal colour: the look is flat poster colour on ink, not washed-out pastel.
        public static Color Tame(Color c, float keep = 0.94f)
        {
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            var grey = new Color(l, l, l);
            var t = Color.Lerp(grey, c, keep);
            t.a = c.a;
            return t;
        }

        static Sprite sunburst;

        // reward backdrop: alternating rays from the centre in hard pixel steps (spun slowly by NOSpin)
        public static Sprite Sunburst
        {
            get
            {
                if (sunburst != null) return sunburst;
                const int S = 512, Rays = 12;
                var t = PixelTex(S, S);
                var px = new Color32[S * S];
                float c = (S - 1) * 0.5f;
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float a = Mathf.Atan2(y - c, x - c) / (Mathf.PI * 2f) + 0.5f;
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                        bool ray = Mathf.FloorToInt(a * Rays * 2f) % 2 == 0;
                        // the rays thin out towards the rim in three flat steps
                        float fall = d < 0.05f ? 0f : d < 0.5f ? 1f : d < 0.72f ? 0.6f : d < 0.92f ? 0.28f : 0f;
                        px[y * S + x] = new Color32(255, 255, 255, (byte)(ray ? fall * 255f : 0f));
                    }
                t.SetPixels32(px);
                t.Apply();
                sunburst = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), ArtPPU);
                return sunburst;
            }
        }

        // ---- pixel-art UI: one art pixel = Px canvas units (3 screen px at 1080p), point-sampled sprites
        public const float Px = 3f;
        const float ArtPPU = 100f / Px;

        static Texture2D PixelTex(int w, int h, TextureWrapMode wrap = TextureWrapMode.Clamp)
            => new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = FilterMode.Point };

        static Sprite pixelBox, segments;

        // 1 art-pixel square border (thin bars, chips)
        public static Sprite PixelBox
        {
            get
            {
                if (pixelBox != null) return pixelBox;
                var t = PixelTex(3, 3);
                for (int y = 0; y < 3; y++)
                    for (int x = 0; x < 3; x++)
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, x == 1 && y == 1 ? 0f : 1f));
                t.Apply();
                pixelBox = Sprite.Create(t, new Rect(0, 0, 3, 3), new Vector2(0.5f, 0.5f), ArtPPU, 0, SpriteMeshType.FullRect, new Vector4(1, 1, 1, 1));
                return pixelBox;
            }
        }

        // gauge segmentation: a dark 1 art-pixel notch every 4 art pixels (tiled)
        public static Sprite Segments
        {
            get
            {
                if (segments != null) return segments;
                var t = PixelTex(4, 1, TextureWrapMode.Repeat);
                for (int x = 0; x < 4; x++) t.SetPixel(x, 0, new Color(1f, 1f, 1f, x == 3 ? 1f : 0f));
                t.Apply();
                segments = Sprite.Create(t, new Rect(0, 0, 4, 1), new Vector2(0.5f, 0.5f), ArtPPU, 0, SpriteMeshType.FullRect);
                return segments;
            }
        }

        // posterised alpha ramp: pixel art bands instead of a smooth gradient
        static float Band(float a, int steps) => Mathf.Ceil(Mathf.Clamp01(a) * steps - 0.001f) / steps;

        static Sprite white;

        public static Sprite White
        {
            get
            {
                if (white == null)
                {
                    var t = new Texture2D(4, 4);
                    var px = new Color[16];
                    for (int i = 0; i < 16; i++) px[i] = Color.white;
                    t.SetPixels(px);
                    t.Apply();
                    white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(1, 1, 1, 1));
                }
                return white;
            }
        }

        static Sprite chamferFill, chamferLine, scan;

        // 16x16 art-pixel panel with stepped 45-degree cuts (top-right, bottom-left), 9-sliced, hard edges.
        static Sprite MakeChamfer(bool outline)
        {
            const int S = 16, C = 4;
            var t = PixelTex(S, S);
            bool Inside(int x, int y) => x >= 0 && y >= 0 && x < S && y < S && (S - 1 - x) + (S - 1 - y) >= C && x + y >= C;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool inside = Inside(x, y);
                    bool border = inside && (!Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y - 1) || !Inside(x, y + 1));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, outline ? (border ? 1f : 0f) : (inside ? 1f : 0f)));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), ArtPPU, 0, SpriteMeshType.FullRect, new Vector4(C + 2, C + 2, C + 2, C + 2));
        }

        static Sprite gradH;

        // horizontal fade (opaque on the left -> transparent on the right) in hard pixel bands
        public static Sprite GradientH
        {
            get
            {
                if (gradH != null) return gradH;
                const int W = 32, H = 4;
                var t = PixelTex(W, H);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, Band(Mathf.Pow(1f - x / (float)(W - 1), 1.6f), 6)));
                t.Apply();
                gradH = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), ArtPPU);
                return gradH;
            }
        }

        // readability backplate that fades out towards the screen centre, with an accent hairline and caption
        public static Image Plate(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color accent, bool fromLeft, string caption)
        {
            accent = Tame(accent);
            var img = Panel(parent, "Plate", anchor, pivot, pos, size, new Color(0.01f, 0.015f, 0.03f, 0.62f));
            img.sprite = GradientH;
            img.raycastTarget = false;
            if (!fromLeft) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            img.transform.SetAsFirstSibling();
            var line = Panel(img.transform, "Hair", new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(size.x * 0.55f, 2), new Color(accent.r, accent.g, accent.b, 0.85f));
            line.raycastTarget = false;
            var tick = Panel(img.transform, "Tick", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(size.x * 0.55f + 6f, 0), new Vector2(10, 2), new Color(accent.r, accent.g, accent.b, 0.5f));
            tick.raycastTarget = false;
            if (!string.IsNullOrEmpty(caption))
            {
                var cap = Text(parent, "Caption", caption, 12, new Color(accent.r, accent.g, accent.b, 0.7f), fromLeft ? TMPro.TextAlignmentOptions.Left : TMPro.TextAlignmentOptions.Right,
                    anchor, pivot, pos + new Vector2(fromLeft ? 8f : -8f, size.y * (1f - pivot.y) + 14f - (anchor.y > 0.5f ? size.y : 0f) * 0f), new Vector2(size.x, 16));
                cap.characterSpacing = 6f;
                cap.raycastTarget = false;
            }
            return img;
        }

        public static Sprite ChamferFill => chamferFill != null ? chamferFill : (chamferFill = MakeChamfer(false));
        public static Sprite ChamferLine => chamferLine != null ? chamferLine : (chamferLine = MakeChamfer(true));

        public static Sprite Scanlines
        {
            get
            {
                if (scan == null)
                {
                    var t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
                    for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++)
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, y % 2 == 0 ? 0.06f : 0f));
                    t.Apply();
                    scan = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
                }
                return scan;
            }
        }

        static Sprite ringSprite, softDot;

        // pixel ring, 1-2 art pixels thick, no anti-aliasing (emblems, cooldown rings)
        public static Sprite RingSprite
        {
            get
            {
                if (ringSprite != null) return ringSprite;
                const int S = 32;
                var t = PixelTex(S, S);
                float c = (S - 1) * 0.5f, r = S * 0.43f;
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = Mathf.Abs(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) - r);
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, d <= 0.85f ? 1f : 0f));
                    }
                t.Apply();
                ringSprite = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), ArtPPU);
                return ringSprite;
            }
        }

        // radial glow in three hard bands
        public static Sprite SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int S = 16;
                var t = PixelTex(S, S);
                float c = (S - 1) * 0.5f;
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (c + 0.5f);
                        float a = d < 0.34f ? 0.85f : d < 0.62f ? 0.42f : d < 0.92f ? 0.14f : 0f;
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                t.Apply();
                softDot = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), ArtPPU);
                return softDot;
            }
        }

        static Sprite glowTop;

        // vertical sheen in hard bands: bright cap at the top, two fainter steps below
        public static Sprite GlowTop
        {
            get
            {
                if (glowTop != null) return glowTop;
                const int H = 16;
                var t = PixelTex(1, H);
                for (int y = 0; y < H; y++)
                    t.SetPixel(0, y, new Color(1f, 1f, 1f, y >= H - 2 ? 0.9f : y >= H - 5 ? 0.42f : y >= H - 9 ? 0.16f : 0f));
                t.Apply();
                glowTop = Sprite.Create(t, new Rect(0, 0, 1, H), new Vector2(0.5f, 0.5f), ArtPPU);
                return glowTop;
            }
        }

        // Pixel frame: hard drop shadow, ink fill, banded sheen, accent border with an inner bevel line,
        // a tab on the top edge and corner ticks. All edges are whole art pixels.
        public static void Frame(RectTransform rt, Color accent, float fillAlpha = 0.72f, bool scanlines = true)
        {
            var a = Tame(accent);
            var shadow = Stretch(rt, "Frame Shadow").gameObject.AddComponent<Image>();
            shadow.sprite = ChamferFill;
            shadow.type = Image.Type.Sliced;
            shadow.color = new Color(0f, 0f, 0f, 0.55f * Mathf.Clamp01(fillAlpha + 0.2f));
            shadow.raycastTarget = false;
            shadow.rectTransform.offsetMin = new Vector2(Px, -Px);
            shadow.rectTransform.offsetMax = new Vector2(Px, -Px);
            shadow.transform.SetAsFirstSibling();
            var fill = Stretch(rt, "Frame Fill").gameObject.AddComponent<Image>();
            fill.sprite = ChamferFill;
            fill.type = Image.Type.Sliced;
            fill.color = new Color(Ink.r, Ink.g, Ink.b, Mathf.Clamp01(fillAlpha + 0.08f));
            fill.raycastTarget = false;
            fill.transform.SetSiblingIndex(1);
            var sheen = Stretch(rt, "Frame Sheen").gameObject.AddComponent<Image>();
            sheen.sprite = GlowTop;
            sheen.color = new Color(a.r, a.g, a.b, 0.09f);
            sheen.raycastTarget = false;
            sheen.transform.SetSiblingIndex(2);
            var line = Stretch(rt, "Frame Line").gameObject.AddComponent<Image>();
            line.sprite = ChamferLine;
            line.type = Image.Type.Sliced;
            line.color = new Color(a.r, a.g, a.b, 0.78f);
            line.raycastTarget = false;
            line.transform.SetSiblingIndex(3);
            var bevel = Stretch(rt, "Frame Bevel").gameObject.AddComponent<Image>();
            bevel.sprite = ChamferLine;
            bevel.type = Image.Type.Sliced;
            bevel.color = new Color(Ivory.r, Ivory.g, Ivory.b, 0.1f);
            bevel.raycastTarget = false;
            bevel.rectTransform.offsetMin = new Vector2(Px, Px);
            bevel.rectTransform.offsetMax = new Vector2(-Px, -Px);
            bevel.transform.SetSiblingIndex(4);
            // accent tab riding the top edge + corner ticks
            var tab = Panel(rt, "Frame Tab", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f * Px, Px), new Vector2(22f * Px, 2f * Px), new Color(a.r, a.g, a.b, 0.95f));
            tab.transform.SetSiblingIndex(5);
            Ticks(rt, new Color(a.r, a.g, a.b, 0.85f), 4f * Px, Px);
        }

        // L-shaped pixel corner ticks (bottom-right and top-left)
        public static void Ticks(RectTransform rt, Color color, float len = 4f * Px, float thick = Px)
        {
            foreach (var c in new[] { new Vector2(1, 0), new Vector2(0, 0) })
            {
                var h = Panel(rt, "Tick H", c, c, Vector2.zero, new Vector2(len, thick), color);
                h.rectTransform.pivot = c;
                var v = Panel(rt, "Tick V", c, c, Vector2.zero, new Vector2(thick, len), color);
                v.rectTransform.pivot = c;
            }
        }

        static Sprite gradient;

        public static Sprite HorizontalGradient
        {
            get
            {
                if (gradient == null)
                {
                    var t = PixelTex(32, 1);
                    for (int x = 0; x < 32; x++) t.SetPixel(x, 0, new Color(1f, 1f, 1f, Band(Mathf.Pow(1f - x / 31f, 1.4f), 6)));
                    t.Apply();
                    gradient = Sprite.Create(t, new Rect(0, 0, 32, 1), new Vector2(0.5f, 0.5f), ArtPPU);
                }
                return gradient;
            }
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
            => Rect(parent, name, anchor, anchor, pivot, pos, size);

        public static RectTransform Stretch(Transform parent, string name)
        {
            var rt = Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return rt;
        }

        public static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var rt = Rect(parent, name, anchor, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = White;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image Fill(Transform parent, string name, Color color)
        {
            var rt = Stretch(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = White;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box)
        {
            var rt = Rect(parent, name, anchor, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = size >= 34f ? NOUI.Display : NOUI.Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fill, out Image back)
        {
            back = Panel(parent, name, anchor, pivot, pos, size, new Color(0.02f, 0.03f, 0.05f, 0.85f));
            var edge = Stretch(back.transform, "Edge").gameObject.AddComponent<Image>();
            edge.sprite = PixelBox;
            edge.type = Image.Type.Sliced;
            edge.color = new Color(fill.r * 0.7f, fill.g * 0.7f, fill.b * 0.7f, 0.8f);
            edge.raycastTarget = false;
            var f = Fill(back.transform, "Fill", fill);
            f.type = Image.Type.Filled;
            f.fillMethod = Image.FillMethod.Horizontal;
            f.fillOrigin = 0;
            var frt = f.rectTransform;
            frt.offsetMin = new Vector2(Px, Px);
            frt.offsetMax = new Vector2(-Px, -Px);
            // segmented gauge: dark notches every 4 art pixels over the fill
            var seg = Stretch(back.transform, "Segments").gameObject.AddComponent<Image>();
            seg.sprite = Segments;
            seg.type = Image.Type.Tiled;
            seg.color = new Color(0f, 0f, 0f, 0.38f);
            seg.raycastTarget = false;
            seg.rectTransform.offsetMin = new Vector2(Px, Px);
            seg.rectTransform.offsetMax = new Vector2(-Px, -Px);
            return f;
        }

        public static void Outline(GameObject go, Color color, float width = 1.5f)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(width, -width);
            o.useGraphicAlpha = false;
        }

        // Cyberpunk corner brackets
        public static void Brackets(RectTransform rt, Color color, float len = 18f, float thick = 3f)
        {
            Vector2[] corners = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            foreach (var c in corners)
            {
                var h = Panel(rt, "Bracket H", c, c, Vector2.zero, new Vector2(len, thick), color);
                h.rectTransform.pivot = new Vector2(c.x, c.y);
                var v = Panel(rt, "Bracket V", c, c, Vector2.zero, new Vector2(thick, len), color);
                v.rectTransform.pivot = new Vector2(c.x, c.y);
            }
        }

        public static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color accent, Action onClick, float fontSize = 30f)
        {
            var a = Tame(accent);
            var bg = Panel(parent, name, anchor, new Vector2(0.5f, 0.5f), pos, size, new Color(Ink.r, Ink.g, Ink.b, 0.82f));
            bg.sprite = ChamferFill;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = true;
            var sheen = Stretch(bg.transform, "Sheen").gameObject.AddComponent<Image>();
            sheen.sprite = GlowTop;
            sheen.color = new Color(a.r, a.g, a.b, 0.06f);
            sheen.raycastTarget = false;
            var border = Stretch(bg.transform, "Border").gameObject.AddComponent<Image>();
            border.sprite = ChamferLine;
            border.type = Image.Type.Sliced;
            border.color = new Color(a.r, a.g, a.b, 0.55f);
            border.raycastTarget = false;
            var bevel = Stretch(bg.transform, "Bevel").gameObject.AddComponent<Image>();
            bevel.sprite = ChamferLine;
            bevel.type = Image.Type.Sliced;
            bevel.color = new Color(Ivory.r, Ivory.g, Ivory.b, 0.08f);
            bevel.raycastTarget = false;
            bevel.rectTransform.offsetMin = new Vector2(Px, Px);
            bevel.rectTransform.offsetMax = new Vector2(-Px, -Px);
            // accent underline that grows on hover
            var stripe = Panel(bg.transform, "Stripe", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(3f * Px, 2f * Px), new Vector2(6f * Px, Px), new Color(a.r, a.g, a.b, 0.95f));
            var txt = Text(bg.transform, "Label", label, fontSize * 0.86f, Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            txt.characterSpacing = 4f;
            var btn = bg.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.5f, 1.55f, 1.7f);
            colors.pressedColor = new Color(0.8f, 0.85f, 0.95f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() =>
            {
                NOAudio.Instance?.PlayUI(NOConfig.Instance.uiClick, 0.7f);
                onClick?.Invoke();
            });
            var hover = bg.gameObject.AddComponent<NOHoverFx>();
            hover.stripe = stripe.rectTransform;
            hover.label = txt;
            return btn;
        }

        public static Slider Slider(Transform parent, string label, Vector2 pos, float min, float max, float value, Action<float> onChange, Func<float, string> format)
        {
            var row = Rect(parent, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(760, 56));
            var title = Text(row, "Label", label, 26, new Color(0.8f, 0.9f, 1f), TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(250, 50));
            var valueText = Text(row, "Value", format(value), 26, NOUI.Cyan, TextAlignmentOptions.MidlineRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(110, 50));

            var sliderRt = Rect(row, "Slider", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(270, 0), new Vector2(360, 20));
            var back = sliderRt.gameObject.AddComponent<Image>();
            back.sprite = White;
            back.color = new Color(0.05f, 0.08f, 0.12f, 0.9f);
            var fillArea = Stretch(sliderRt, "Fill Area");
            var fill = Fill(fillArea, "Fill", new Color(NOUI.Cyan.r, NOUI.Cyan.g, NOUI.Cyan.b, 0.8f));
            var handleArea = Stretch(sliderRt, "Handle Area");
            var handle = Panel(handleArea, "Handle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 34), Color.white);
            handle.raycastTarget = true;
            var s = sliderRt.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = min;
            s.maxValue = max;
            s.value = value;
            s.onValueChanged.AddListener(v =>
            {
                valueText.text = format(v);
                onChange(v);
            });
            return s;
        }
    }

    // slow turn on the menu clock (reward rays)
    public class NOSpin : MonoBehaviour
    {
        public float speed = 9f;
        void Update() => transform.Rotate(0f, 0f, speed * NOTime.Delta);
    }

    // gentle alpha breathing for "next" markers
    public class NOPulse : MonoBehaviour
    {
        Graphic g;
        float baseA;
        void Awake() { g = GetComponent<Graphic>(); if (g != null) baseA = g.color.a; }
        void Update()
        {
            if (g == null) return;
            var c = g.color;
            c.a = baseA * (0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(NOTime.Now * 5f)));
            g.color = c;
        }
    }

    public class NOHoverFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public RectTransform stripe;
        public TextMeshProUGUI label;
        bool hover;

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            NOAudio.Instance?.PlayUI(NOConfig.Instance.uiHover, 0.25f);
        }

        public void OnPointerExit(PointerEventData e) => hover = false;

        void Update()
        {
            if (stripe == null) return;
            var parent = stripe.parent as RectTransform;
            float full = parent != null ? parent.rect.width - 16f : 120f;
            float w = Mathf.Lerp(stripe.sizeDelta.x, hover ? full : 18f, 1f - Mathf.Exp(-NOTime.Delta * 14f));
            stripe.sizeDelta = new Vector2(w, stripe.sizeDelta.y);
            if (label != null) label.characterSpacing = Mathf.MoveTowards(label.characterSpacing, hover ? 7f : 4f, NOTime.Delta * 30f);
        }
    }
}
