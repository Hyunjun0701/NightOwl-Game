using UnityEngine;

namespace NightOwl
{
    // Lightweight built-in pipeline post stack: bloom + ACES + grade + vignette + CA + grain + damage pulse.
    [RequireComponent(typeof(Camera))]
    public class NOPostFx : MonoBehaviour
    {
        public static NOPostFx Instance { get; set; }

        public float bloomIntensity = 0.3f;
        public float threshold = 1.6f;
        public float exposure = 0.98f;
        public float vignette = 1.2f;
        public float chromatic = 0.003f;
        public float grain = 0.012f;
        // animated-cyberpunk grade (r33): at 0.94 / no contrast the city read as one grey-teal mass
        public float saturation = 1.4f;
        public float contrast = 1.2f;        // around mid grey, after the tonemap
        public Color lift = new Color(0.01f, 0.011f, 0.016f);
        public Color gain = new Color(1.03f, 0.99f, 0.95f);
        public float damagePulse;
        public Color damageColor = new Color(0.55f, 0.02f, 0.03f);
        [Header("Pixel art")]
        public float levels = 28f;
        public float dither = 0.7f;
        public float outline = 0.75f;
        public float outlineDepth = 0.03f;
        public float outlineFar = 45f;       // outlines start fading here (gone 60 m later)
        public Color outlineColor = new Color(0.02f, 0.016f, 0.04f);
        public float palette = 1f;           // 0 = per-channel levels, 1 = snap to NOPalette
        public float paletteSpread = 0f;     // dither amplitude before the palette snap; 0 = flat cel fills (0.06 checkered every surface)
        public float crease = 1f;            // lit ridges / shaded seams from depth
        [Header("World effects")]
        public bool worldFx = true;
        public float ao = 0.75f;
        public float aoRadius = 0.7f;
        public float ssr = 0.4f;             // 0.55 made the street the loudest surface on screen
        public float ssrMaxDist = 38f;
        public Color fogColor = new Color(0.2f, 0.13f, 0.19f, 0.85f);
        public Vector4 fogParams = new Vector4(0.028f, 0.2f, 0.45f, 0.75f);   // density, base height, falloff, max
        // the city beyond the fight (spawn ring ends at ~30 m) falls back into indigo so actors read against it
        public Color hazeColor = new Color(0.035f, 0.03f, 0.1f);
        public Vector4 hazeParams = new Vector4(34f, 70f, 0.8f, 0.3f);        // start, range, strength, scene share kept
        NOPixel pixel;
        Camera cam;

        Material mat;
        const int Iterations = 6;
        readonly RenderTexture[] chain = new RenderTexture[Iterations];

        public static NOPostFx Attach(Camera cam)
        {
            var fx = cam.gameObject.AddComponent<NOPostFx>();
            Instance = fx;
            return fx;
        }

        void Awake()
        {
            var shader = NOConfig.Instance.postFxShader != null ? NOConfig.Instance.postFxShader : Shader.Find("Hidden/NightOwl/PostFX");
            if (shader == null || !shader.isSupported)
            {
                enabled = false;
                return;
            }
            mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            cam = GetComponent<Camera>();
            cam.depthTextureMode |= DepthTextureMode.Depth;
            if (NOGame.HasArg("-no-worldfx")) worldFx = false;
            saturation = NOLook.Get("sat", saturation);
            bloomIntensity *= NOLook.Get("bloom", 1f);
            exposure *= NOLook.Get("exp", 1f);
            fogColor = new Color(NOLook.Get("fogr", fogColor.r), NOLook.Get("fogg", fogColor.g), NOLook.Get("fogb", fogColor.b), NOLook.Get("foga", fogColor.a));
            fogParams.x *= NOLook.Get("fogd", 1f);
            paletteSpread = NOLook.Get("spread", paletteSpread);
            contrast = NOLook.Get("con", contrast);
            ssr = NOLook.Get("ssr", ssr);
            hazeParams = new Vector4(NOLook.Get("hz0", hazeParams.x), NOLook.Get("hz1", hazeParams.y), NOLook.Get("hzs", hazeParams.z), NOLook.Get("hzk", hazeParams.w));
            GameEvents.EnemyKilled += OnKill;
        }

        void OnDestroy() => GameEvents.EnemyKilled -= OnKill;

        // kill punch: the player's own kills split the colour channels and pop the exposure for a few frames
        // (a headshot hits harder); many kills at once do not stack past one full punch
        float punch;
        public void Punch(float amount) => punch = Mathf.Max(punch, amount);
        void OnKill(EnemyKilledInfo info)
        {
            if (info.byPlayer) punch = Mathf.Max(punch, info.headshot ? 1f : 0.55f);
        }

        void Update()
        {
            damagePulse = Mathf.MoveTowards(damagePulse, 0f, NOTime.Delta * 1.4f);
            punch = Mathf.MoveTowards(punch, 0f, NOTime.Delta * 5f);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null)
            {
                Graphics.Blit(src, dst);
                return;
            }
            mat.SetVector("_Threshold", new Vector4(threshold, threshold * 0.5f, 20f, 0f));
            int w = src.width / 2, h = src.height / 2;
            var fmt = RenderTextureFormat.DefaultHDR;
            RenderTexture current = chain[0] = RenderTexture.GetTemporary(w, h, 0, fmt);
            Graphics.Blit(src, current, mat, 0);
            int i = 1;
            for (; i < Iterations; i++)
            {
                w /= 2;
                h /= 2;
                if (w < 4 || h < 4) break;
                chain[i] = RenderTexture.GetTemporary(w, h, 0, fmt);
                Graphics.Blit(current, chain[i], mat, 1);
                current = chain[i];
            }
            for (i -= 2; i >= 0; i--)
            {
                Graphics.Blit(current, chain[i], mat, 2);
                current = chain[i];
            }

            mat.SetTexture("_BloomTex", current);
            mat.SetTexture("_SourceTex", src);
            mat.SetFloat("_BloomIntensity", bloomIntensity);
            mat.SetFloat("_Exposure", exposure * (1f + punch * 0.1f));
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_Chromatic", chromatic + damagePulse * 0.05f + punch * 0.03f);
            mat.SetFloat("_Grain", grain);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Contrast", contrast);
            mat.SetVector("_Lift", lift);
            mat.SetVector("_Gain", gain);
            mat.SetFloat("_DamagePulse", Mathf.Clamp01(damagePulse));
            mat.SetColor("_DamageColor", damageColor);
            mat.SetFloat("_Time01", NOTime.Now % 10f);
            if (pixel == null) pixel = GetComponent<NOPixel>();
            bool pix = pixel != null && NOPixel.Enabled;
            mat.SetFloat("_PixelMode", pix ? 1f : 0f);
            mat.SetFloat("_Levels", levels);
            var cb = NOSettings.ColorAssistMatrix;
            mat.SetVector("_CB0", cb.GetRow(0));
            mat.SetVector("_CB1", cb.GetRow(1));
            mat.SetVector("_CB2", cb.GetRow(2));
            mat.SetFloat("_Dither", dither);
            // low preset: no depth texture at all (the depth pre-pass redraws the whole city), so no depth outlines / SSAO
            bool depthFx = NOSettings.Quality > 0;
            if (cam != null) cam.depthTextureMode = depthFx ? cam.depthTextureMode | DepthTextureMode.Depth : DepthTextureMode.None;
            mat.SetFloat("_Outline", depthFx ? outline : 0f);
            mat.SetFloat("_OutlineDepth", outlineDepth);
            mat.SetFloat("_OutlineFar", outlineFar);
            mat.SetColor("_OutlineColor", outlineColor);
            mat.SetFloat("_Crease", depthFx ? crease : 0f);
            if (pix)
            {
                mat.SetTexture("_PaletteLUT", NOPalette.Lut);
                mat.SetFloat("_Palette", palette);
                mat.SetFloat("_PaletteSpread", paletteSpread);
            }
            if (pix) mat.SetFloat("_Chromatic", chromatic * 0.4f + damagePulse * 0.03f + punch * 0.02f);
            bool world = worldFx && NOSettings.WorldFx && depthFx && cam != null && !cam.orthographic;
            mat.SetFloat("_WorldFx", world ? 1f : 0f);
            if (world)
            {
                mat.SetMatrix("_Proj", cam.projectionMatrix);
                mat.SetMatrix("_InvProj", cam.projectionMatrix.inverse);
                mat.SetMatrix("_CamToWorld", cam.cameraToWorldMatrix);
                mat.SetFloat("_AO", ao);
                mat.SetFloat("_AORadius", aoRadius);
                mat.SetFloat("_SSR", ssr);
                mat.SetFloat("_SSRMaxDist", ssrMaxDist);
                mat.SetColor("_FogColor", fogColor);
                mat.SetVector("_FogParams", fogParams);
                mat.SetColor("_HazeColor", hazeColor);
                mat.SetVector("_HazeParams", hazeParams);
            }
            Graphics.Blit(src, dst, mat, 3);

            for (int k = 0; k < Iterations; k++)
            {
                if (chain[k] != null) RenderTexture.ReleaseTemporary(chain[k]);
                chain[k] = null;
            }
        }
    }
}
