using UnityEngine;
using UnityEngine.UI;

namespace NightOwl
{
    // Anime-style radial speed lines at the screen edge: sprint, slide, dash, grav-lift flight and hard falls.
    // One full-screen RawImage under its own canvas (its alpha changes every frame without dirtying the HUD).
    public class NOSpeedLines : MonoBehaviour
    {
        public static NOSpeedLines Instance { get; private set; }
        RawImage img;
        float intensity, punch, jitter;
        static Texture2D tex;

        public static void Create(RectTransform hud)
        {
            if (Instance != null) return;
            var go = new GameObject("Speed Lines", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(hud, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsFirstSibling();
            go.AddComponent<Canvas>();
            Instance = go.AddComponent<NOSpeedLines>();
            Instance.img = go.AddComponent<RawImage>();
            Instance.img.texture = Lines();
            Instance.img.raycastTarget = false;
            Instance.img.color = new Color(1f, 1f, 1f, 0f);
        }

        // a burst for dashes / launches (decays on its own)
        public static void Punch(float amount)
        {
            if (Instance != null) Instance.punch = Mathf.Max(Instance.punch, amount);
        }

        static Texture2D Lines()
        {
            if (tex != null) return tex;
            const int S = 512;
            tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Speed Lines" };
            var px = new Color32[S * S];
            var rng = new System.Random(11);
            const int Rays = 180;
            var len = new float[Rays];
            var wid = new float[Rays];
            for (int i = 0; i < Rays; i++)
            {
                len[i] = rng.NextDouble() < 0.45 ? 0f : 0.55f + (float)rng.NextDouble() * 0.3f;   // where the streak starts (0 = none)
                wid[i] = 0.25f + (float)rng.NextDouble() * 0.5f;
            }
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx * 0.78f + dy * dy * 1.25f);
                    float a = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 0.5f) * Rays;
                    int ray = (int)a % Rays;
                    float f = a - Mathf.Floor(a);
                    float alpha = 0f;
                    if (len[ray] > 0f && r > len[ray])
                    {
                        float across = 1f - Mathf.Abs(f - 0.5f) * 2f / wid[ray];
                        if (across > 0f) alpha = across * Mathf.Clamp01((r - len[ray]) / 0.25f);
                    }
                    byte b = (byte)(Mathf.Clamp01(alpha) * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, b);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        void LateUpdate()
        {
            var g = NOGame.Instance;
            var p = g != null ? g.Player : null;
            float target = 0f;
            if (p != null && !p.IsDead && !g.Paused)
            {
                float hs = p.HorizontalSpeed;
                target = Mathf.Clamp01((hs - 7.5f) / 6f) * 0.55f;          // sprint barely, slides / dashes clearly
                if (p.Rolling) target = Mathf.Max(target, 0.5f);
                if (p.Dashing) target = 1f;
                if (p.Airborne && p.VerticalSpeed < -11f) target = Mathf.Max(target, Mathf.Clamp01((-p.VerticalSpeed - 11f) / 10f) * 0.7f);
                if (p.Launched) target = Mathf.Max(target, 0.7f);
            }
            punch = Mathf.MoveTowards(punch, 0f, NOTime.Delta * 2.2f);
            intensity = Mathf.Lerp(intensity, Mathf.Max(target, punch), NOTime.Delta * 10f);
            if (intensity < 0.01f)
            {
                if (img.enabled) img.enabled = false;
                return;
            }
            if (!img.enabled) img.enabled = true;
            // flicker: the streak pattern jumps a little every couple of frames
            jitter -= NOTime.Delta;
            if (jitter <= 0f)
            {
                jitter = 0.035f;
                img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                float s = 1.15f + Random.Range(0f, 0.08f) - intensity * 0.1f;
                img.rectTransform.localScale = new Vector3(s * 1.4f, s * 1.4f, 1f);
            }
            img.color = new Color(0.85f, 0.95f, 1f, intensity * 0.42f * NOSettings.SpeedLines);
        }
    }
}
