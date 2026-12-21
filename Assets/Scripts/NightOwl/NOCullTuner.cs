using UnityEngine;

namespace NightOwl
{
    // The megacity has ~13k renderers; most are small dressing (lanterns, stalls, crates, signs) that nobody can
    // read beyond a few dozen metres. After the navmesh is baked, static Default-layer renderers are sorted into
    // two size bands on spare layers, and the camera stops drawing them past a quality-dependent distance.
    public static class NOCullTuner
    {
        public const int SmallLayer = 17, MediumLayer = 18;
        public static int Small { get; private set; }
        public static int Medium { get; private set; }
        static bool done;

        public static void Run()
        {
            if (done) return;
            done = true;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var go = r.gameObject;
                if (go.layer != 0 || r is SkinnedMeshRenderer || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (go.GetComponentInParent<NOEnemy>() != null || go.GetComponentInParent<NOPlayer>() != null || go.GetComponentInParent<NOPickup>() != null) continue;
                float size = r.bounds.extents.magnitude;
                if (size < 1.6f) { go.layer = SmallLayer; Small++; }
                else if (size < 5f) { go.layer = MediumLayer; Medium++; }
            }
            Apply();
            Debug.Log($"[NightOwl] distance culling: {Small} small, {Medium} medium renderers");
        }

        // quality 0..3 -> how far small dressing stays visible
        public static void Apply()
        {
            var cam = NOGame.Instance != null && NOGame.Instance.Player != null ? NOGame.Instance.Player.Cam : Camera.main;
            if (cam == null) return;
            float d = NOSettings.Quality switch { 0 => 40f, 1 => 60f, 2 => 85f, _ => 130f };
            var dist = new float[32];
            dist[SmallLayer] = d;
            dist[MediumLayer] = d * 1.9f;
            cam.layerCullDistances = dist;
            cam.layerCullSpherical = true;
        }
    }
}
