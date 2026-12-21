using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Pixel-art rendering: the gameplay camera renders into a low-resolution target (post FX run there,
    // adding outlines + dithered palette quantisation) and an output camera upscales it with point sampling.
    [RequireComponent(typeof(Camera))]
    public class NOPixel : MonoBehaviour
    {
        public static bool Enabled = true;
        public static int TargetHeight = 360;

        // hard texels: a bilinear smear inside one low-res pixel reads as blur, not as pixel art
        public static void CrispSceneTextures()
        {
            var seen = new HashSet<Texture>();
            var ids = new List<int>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    m.GetTexturePropertyNameIDs(ids);
                    foreach (int id in ids)
                    {
                        var t = m.GetTexture(id);
                        if (t == null || t is RenderTexture || !seen.Add(t)) continue;
                        t.filterMode = FilterMode.Point;
                        t.anisoLevel = 0;
                    }
                }
        }

        Camera cam;
        Camera output, overlay;
        NOPixelOutput outputBlit;
        RenderTexture low;
        int lastW, lastH, lastTarget;

        public static NOPixel Attach(Camera cam)
        {
            var p = cam.GetComponent<NOPixel>();
            if (p == null) p = cam.gameObject.AddComponent<NOPixel>();
            return p;
        }

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.depthTextureMode |= DepthTextureMode.Depth;
            // deferred: every neon sign's point light reaches walls, wet ground and people (forward capped it at 3
            // per object); at the 360p target hundreds of small lights stay cheap
            cam.renderingPath = RenderingPath.DeferredShading;
            Debug.Log($"[NightOwl] {name}: rendering path {cam.actualRenderingPath}");
            var go = new GameObject(name + " Pixel Output");
            go.transform.SetParent(transform, false);
            output = go.AddComponent<Camera>();
            output.cullingMask = 0;
            output.clearFlags = CameraClearFlags.SolidColor;
            output.backgroundColor = Color.black;
            output.depth = cam.depth + 0.5f;
            output.allowHDR = false;
            output.allowMSAA = false;
            outputBlit = go.AddComponent<NOPixelOutput>();
            // The overlay layer (the marks of blows landing) is drawn by a camera of its own over the finished picture,
            // after the upscale: fine lines need the screen's own pixels, and through the post stack the outline of
            // the body behind a mark was drawn across it and its white came out as the palette's cream.
            cam.cullingMask &= ~(1 << NOLayers.Overlay);
            var over = new GameObject(name + " Overlay");
            over.transform.SetParent(transform, false);
            overlay = over.AddComponent<Camera>();
            overlay.cullingMask = 1 << NOLayers.Overlay;
            overlay.clearFlags = CameraClearFlags.Depth;
            overlay.renderingPath = RenderingPath.Forward;
            overlay.allowHDR = false;
            overlay.allowMSAA = false;
            overlay.useOcclusionCulling = false;
            overlay.enabled = false;
        }

        void OnDestroy()
        {
            if (cam != null) cam.targetTexture = null;
            if (low != null) low.Release();
            if (output != null) Destroy(output.gameObject);
            if (overlay != null) Destroy(overlay.gameObject);
        }

        // the overlay sees what the gameplay camera sees this frame (its field of view is punched and zoomed)
        void OnPreCull()
        {
            overlay.fieldOfView = cam.fieldOfView;
            overlay.nearClipPlane = cam.nearClipPlane;
            overlay.farClipPlane = cam.farClipPlane;
            overlay.rect = cam.rect;
            overlay.depth = cam.depth + 0.75f;   // after the output camera's upscale
        }

        void LateUpdate()
        {
            overlay.enabled = cam.enabled;
            bool on = Enabled && cam.enabled;
            output.enabled = on;
            output.depth = cam.depth + 0.5f;
            if (!on)
            {
                if (cam.targetTexture == low && low != null) cam.targetTexture = null;
                return;
            }
            EnsureTarget();
        }

        void EnsureTarget()
        {
            int sw = Mathf.Max(64, Screen.width), sh = Mathf.Max(64, Screen.height);
            if (low != null && sw == lastW && sh == lastH && TargetHeight == lastTarget && cam.targetTexture == low) return;
            lastW = sw;
            lastH = sh;
            lastTarget = TargetHeight;
            int scale = Mathf.Max(1, Mathf.RoundToInt(sh / (float)TargetHeight));
            int w = Mathf.Max(32, sw / scale), h = Mathf.Max(32, sh / scale);
            if (low != null)
            {
                cam.targetTexture = null;
                low.Release();
            }
            low = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                antiAliasing = 1,
                name = "NightOwl Pixel Target",
            };
            low.Create();
            cam.targetTexture = low;
            outputBlit.source = low;
        }
    }

    public class NOPixelOutput : MonoBehaviour
    {
        public RenderTexture source;
        public float scanlines = 0.03f;
        Material mat;

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (source == null)
            {
                Graphics.Blit(src, dst);
                return;
            }
            if (mat == null)
            {
                var shader = NOConfig.Instance.postFxShader != null ? NOConfig.Instance.postFxShader : Shader.Find("Hidden/NightOwl/PostFX");
                mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            mat.SetVector("_LowRes", new Vector4(source.width, source.height, 0f, 0f));
            mat.SetFloat("_Scanlines", scanlines);
            Graphics.Blit(source, dst, mat, 4);
        }
    }

    // One shared night-city palette, hue-shifted ramps (shadows lean violet, highlights lean warm).
    // The post pass snaps every pixel to it through a 32^3 lookup, ordered-dithering between neighbours.
    public static class NOPalette
    {
        static readonly string[] Hex =
        {
            // night blues
            "05040a", "0b0916", "141127", "1d1a3a", "28264f", "363767", "484c82",
            // cool greys (concrete, steel)
            "2e3040", "444659", "5d6075", "7c8095", "a2a6b8", "c9ccd8", "f0eee6",
            // magenta / pink neon
            "2c0f33", "4d1652", "7a1d72", "b02a8f", "e83ea8", "ff7ac8", "ffc2e6",
            // violet
            "3a1f6b", "5a33a3", "8a5ad6",
            // cyan / teal neon
            "081f2a", "0c3a47", "0f5f6b", "138b91", "1fbcbc", "48e8dc", "b5fff4",
            // blue neon
            "1b3a8a", "2f6be0", "6aa8ff",
            // brass / amber lantern light
            "24130c", "452410", "6e3a14", "a2581a", "d98222", "f7b13d", "ffdd7a", "fff3c8",
            // blood / warning red
            "360b12", "66111c", "a51c2a", "e8333a", "ff7a6a",
            // toxic green
            "0d2a17", "17502a", "24873a", "4cc94a", "a6ff7a",
            // skin
            "4a2c2a", "7a4a3e", "b07a62", "e2b08e",
        };

        // The animated-cyberpunk palette (r33; -look pal=0 brings the r1 one back): concrete and steel lean indigo
        // instead of neutral grey (night scenes read blue-violet, not grey-teal) and four pure signal colours are
        // added for signs and effects.
        static readonly string[] AnimeGreys = { "2a2b4c", "3d4070", "565a92", "787fb4", "a2a9d4", "ccd2ec", "f2f0e8" };
        static readonly string[] AnimeSignals = { "fcee0a", "ff2a6d", "05d9e8", "c2ff3d" };
        // drawn faces are paler than the tan skin ramp ends: without these two a lit face snapped to the lavender
        // whites and read cold blue
        static readonly string[] AnimeSkin = { "f4c8ae", "ffe4d4" };

        static string[] Colours()
        {
            if (NOLook.Get("pal", 1f) < 0.5f) return Hex;
            var list = new List<string>(Hex);
            for (int i = 0; i < AnimeGreys.Length; i++) list[7 + i] = AnimeGreys[i];
            list.AddRange(AnimeSignals);
            list.AddRange(AnimeSkin);
            return list.ToArray();
        }

        static Texture3D lut;
        public static Texture3D Lut => lut != null ? lut : (lut = Build());

        static Texture3D Build()
        {
            const int N = 32;
            var hex = Colours();
            var pal = new Vector3[hex.Length];
            var cols = new Color32[hex.Length];
            for (int i = 0; i < hex.Length; i++)
            {
                ColorUtility.TryParseHtmlString("#" + hex[i], out var c);
                cols[i] = c;
                pal[i] = OkLab(c.r, c.g, c.b);
            }
            var data = new Color32[N * N * N];
            for (int b = 0; b < N; b++)
                for (int g = 0; g < N; g++)
                    for (int r = 0; r < N; r++)
                    {
                        var p = OkLab(r / (N - 1f), g / (N - 1f), b / (N - 1f));
                        int best = 0;
                        float bd = float.MaxValue;
                        for (int i = 0; i < pal.Length; i++)
                        {
                            float d = (pal[i] - p).sqrMagnitude;
                            if (d < bd) { bd = d; best = i; }
                        }
                        data[r + g * N + b * N * N] = cols[best];
                    }
            var t = new Texture3D(N, N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "NightOwl Palette LUT" };
            t.SetPixels32(data);
            t.Apply(false, true);
            return t;
        }

        static float Linear(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

        // perceptual distance (OKLab) so dark blues don't snap to grey and neon keeps its hue
        static Vector3 OkLab(float r, float g, float b)
        {
            r = Linear(r); g = Linear(g); b = Linear(b);
            float l = Mathf.Pow(0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b, 1f / 3f);
            float m = Mathf.Pow(0.2119034982f * r + 0.6806995451f * g + 0.1073969566f * b, 1f / 3f);
            float s = Mathf.Pow(0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b, 1f / 3f);
            return new Vector3(
                0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s,
                1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s,
                0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s);
        }
    }
}
