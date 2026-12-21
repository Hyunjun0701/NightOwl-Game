using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Stylised effect shapes: rings that open from a thick band to a hairline, striped domes, crowns of spikes,
    // crescent cuts, star flashes. Each is a pooled mesh on the one NightOwl/Vfx material, animated here (size,
    // erosion, ring width) through a property block. They run on the game clock, so a hit stop holds them too.
    //   NOVfx.Ring(pos, Vector3.up, 0.4f, 5f, colour, 0.4f).Band(0.45f, 0.94f);
    public class NOVfx : MonoBehaviour
    {
        public class Piece
        {
            internal Transform t;
            internal MeshFilter mf;
            internal MeshRenderer mr;
            internal float age, life, delay, cut0, cut1 = 1f, inner0, inner1, coreDepth = 0.18f, opacity = 0.7f, ease = 3f, seed, roll, spin, through, ink;
            internal Vector3 size0, size1;
            internal Color tint, core;
            internal Vector4 grain = new Vector4(6f, 3f, 0f, 0f);
            internal int shape;
            internal bool billboard, kill;
            internal Transform follow;

            // the hot inside (default: the tint pushed toward white)
            public Piece Core(Color c) { core = new Color(c.r * Exposure, c.g * Exposure, c.b * Exposure, 1f); return this; }
            // ring: the hole as a share of the radius, at birth and at the end (0 a disc, 0.95 a hairline)
            public Piece Band(float from, float to) { inner0 = from; inner1 = to; return this; }
            // how much of the shape is eaten away at birth and at the end
            public Piece Erode(float from, float to) { cut0 = from; cut1 = to; return this; }
            // noise cells along / across the shape, and their drift a second
            public Piece Grain(float u, float v, float driftU = 0f, float driftV = 0f) { grain = new Vector4(Mathf.Max(1f, Mathf.Round(u)), v, driftU, driftV); return this; }
            // 0 pure light, 1 covers what is behind it
            public Piece Solid(float o) { opacity = o; return this; }
            public Piece After(float seconds) { delay = seconds; if (seconds > 0f && mr != null) mr.enabled = false; return this; }
            // 1 grows evenly, higher bursts out and settles
            public Piece Ease(float power) { ease = power; return this; }
            public Piece Spin(float degreesPerSecond) { spin = degreesPerSecond; return this; }
            // rides along with something that moves (a muzzle)
            public Piece On(Transform parent) { follow = parent; return this; }
            public Piece Roll(float degrees) { roll = degrees; return this; }
            // bands and rings: a black line along the edges, and it covers what is behind it
            public Piece Ink() { ink = 1f; return this; }
        }

        static NOVfx instance;
        static NOVfx I => instance != null ? instance : (instance = new GameObject("Vfx").AddComponent<NOVfx>());

        const int MaxLive = 290, MaxBlots = 48, BlotShape = 4, MarkShape = 5;
        const float BlotDry = 1.5f;
        // Callers give colours as light (1 = full, 2 to 3 = hot). Drawn that bright every shape burnt out to the
        // palette's cream (at 0.55 the rings still did); scaled down so that 2.4 lands on the full colour, the body
        // keeps its hue and only the core goes near white.
        const float Exposure = 0.42f;
        static readonly int TintId = Shader.PropertyToID("_Tint"), CoreId = Shader.PropertyToID("_Core"), CutId = Shader.PropertyToID("_Cut"),
            GrainId = Shader.PropertyToID("_Grain"), AgeId = Shader.PropertyToID("_Age"), ShapeId = Shader.PropertyToID("_Shape"), MarkId = Shader.PropertyToID("_Mark");
        readonly List<Piece> live = new List<Piece>();
        readonly Stack<Piece> free = new Stack<Piece>();
        Material mat, markMat;
        MaterialPropertyBlock mpb;
        Mesh quad, dome, crown, crescent, tube, spikes;

        void Awake()
        {
            var shader = NOConfig.Instance.vfxShader != null ? NOConfig.Instance.vfxShader : Shader.Find("NightOwl/Vfx");
            mat = new Material(shader) { name = "Vfx", hideFlags = HideFlags.HideAndDontSave };
            var markShader = NOConfig.Instance.markShader != null ? NOConfig.Instance.markShader : Shader.Find("NightOwl/Mark");
            markMat = new Material(markShader) { name = "Vfx Mark", hideFlags = HideFlags.HideAndDontSave };
            mpb = new MaterialPropertyBlock();
            quad = Quad();
            dome = Dome(28, 7);
            crown = Crown(11);
            crescent = Crescent(150f, 22, 0.46f);
            tube = Tube(24);
            spikes = Spikes(7);
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
            if (markMat != null) Destroy(markMat);
        }

        // ---------------------------------------------------------------- shapes

        // a flat ring on the plane facing `normal`, growing from radius r0 to r1
        public static Piece Ring(Vector3 pos, Vector3 normal, float r0, float r1, Color tint, float life)
        {
            var p = I.Take(I.quad, 1, pos, Quaternion.LookRotation(normal.sqrMagnitude > 1e-4f ? normal : Vector3.up), Vector3.one * (r0 * 2f), Vector3.one * (r1 * 2f), tint, life);
            // the hot core is the outer half only (at the default depth the whole band was core: every ring came out
            // white); half of it shows through what hides it: lying flat, steps and slopes swallowed most of a ring
            if (p != null) { p.inner0 = 0.45f; p.inner1 = 0.94f; p.grain = new Vector4(10f, 1.5f, 0f, 0f); p.cut1 = 0.75f; p.coreDepth = 0.45f; p.through = 0.5f; }
            return p ?? Null;
        }

        // the same ring turned to the camera
        public static Piece Halo(Vector3 pos, float r0, float r1, Color tint, float life)
        {
            var p = Ring(pos, Vector3.up, r0, r1, tint, life);
            p.billboard = true;
            p.through = 0f;
            if (p.t != null) p.t.rotation = Facing(0f);
            return p;
        }

        // a four-point flash turned to the camera
        public static Piece Star(Vector3 pos, float size0, float size1, Color tint, float life)
        {
            var p = I.Take(I.quad, 2, pos, Quaternion.identity, Vector3.one * size0, Vector3.one * size1, tint, life);
            if (p == null) return Null;
            p.billboard = true;
            p.roll = Random.Range(0f, 90f);
            p.t.rotation = Facing(p.roll);
            p.coreDepth = 0.12f;
            p.cut1 = 0.9f;
            return p;
        }

        // The mark of a blow landing, `size` across, turned to the camera: a white star of needles (0.4 of the size),
        // brush strokes in `tint` swept through it along the direction `roll` turns it to, impact dashes round it and,
        // for a kill, thin circles opening out. It is drawn in ink, not light (on a street of neon a flash was one more
        // light), over the finished picture at the screen's own resolution, and is redrawn as it is held.
        public static Piece Mark(Vector3 pos, float size, Color tint, float life, bool kill, float roll)
        {
            var p = I.Take(I.quad, MarkShape, pos, Quaternion.identity, Vector3.one * size, Vector3.one * size, tint, life);
            if (p == null) return Null;
            p.billboard = true;
            p.roll = roll;
            p.t.rotation = Facing(roll);
            p.tint = new Color(tint.r, tint.g, tint.b, 1f);
            p.kill = kill;
            p.mr.sortingOrder = kill ? 1 : 0;   // over the mark of the hit that did it
            I.Apply(p, 0f);
            return p;
        }

        // A blot thrown down on the ground at `pos`, folded down its middle like an ink test: it lands in the bright
        // of `tint`, cools to its dark and dries up at the end of `life`. The oldest one starts drying when there are
        // too many.
        public static Piece Blot(Vector3 pos, Vector3 normal, float radius, Color tint, float life)
        {
            int blots = 0;
            Piece oldest = null;
            foreach (var b in I.live)
            {
                if (b.shape != BlotShape) continue;
                blots++;
                if (oldest == null && b.life - b.age > BlotDry) oldest = b;
            }
            if (blots >= MaxBlots + 16) return Null;
            if (blots >= MaxBlots && oldest != null) oldest.age = oldest.life - BlotDry;
            var rot = Quaternion.LookRotation(normal.sqrMagnitude > 1e-4f ? normal : Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var p = I.Take(I.quad, BlotShape, pos, rot, Vector3.one * (radius * 0.7f), Vector3.one * (radius * 2f), tint, Mathf.Max(life, BlotDry + 0.5f));
            if (p == null) return Null;
            p.tint = new Color(tint.r * 0.3f, tint.g * 0.3f, tint.b * 0.3f, 1f);
            p.core = Color.Lerp(tint, Color.white, 0.25f);
            return p;
        }

        // a soft ball of light turned to the camera
        public static Piece Glow(Vector3 pos, float size0, float size1, Color tint, float life)
        {
            var p = I.Take(I.quad, 3, pos, Quaternion.identity, Vector3.one * size0, Vector3.one * size1, tint, life);
            if (p == null) return Null;
            p.billboard = true;
            p.t.rotation = Facing(0f);
            p.opacity = 0f;
            return p;
        }

        // a striped half-sphere standing on `pos`
        public static Piece Dome(Vector3 pos, float r0, float r1, Color tint, float life)
        {
            var p = I.Take(I.dome, 0, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Vector3.one * r0, Vector3.one * r1, tint, life);
            if (p != null) { p.grain = new Vector4(3f, 7f, 0.4f, -3.5f); p.cut0 = 0.12f; }
            return p ?? Null;
        }

        // a crown of spikes thrown up round `pos`
        public static Piece Crown(Vector3 pos, float r0, float r1, float height, Color tint, float life)
        {
            var p = I.Take(I.crown, 0, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), new Vector3(r0, height * 0.3f, r0), new Vector3(r1, height, r1), tint, life);
            if (p != null) { p.grain = new Vector4(11f, 2f, 0f, -2f); p.cut1 = 0.95f; }
            return p ?? Null;
        }

        // a crescent in the plane of `rot` (its bow toward rot's forward), growing from radius r0 to r1
        public static Piece Cut(Vector3 pos, Quaternion rot, float r0, float r1, Color tint, float life)
        {
            var p = I.Take(I.crescent, 0, pos, rot, Vector3.one * r0, Vector3.one * r1, tint, life);
            if (p != null) { p.grain = new Vector4(5f, 2.5f, -9f, 0f); p.cut1 = 1f; p.coreDepth = 0.3f; }
            return p ?? Null;
        }

        // a column of light standing on `pos`
        public static Piece Pillar(Vector3 pos, float r0, float r1, float h0, float h1, Color tint, float life)
        {
            var p = I.Take(I.tube, 0, pos, Quaternion.identity, new Vector3(r0, h0, r0), new Vector3(r1, h1, r1), tint, life);
            if (p != null) { p.grain = new Vector4(5f, 2f, 1.5f, -3f); p.cut0 = 0.15f; p.spin = 240f; }
            return p ?? Null;
        }

        // a fan of spikes thrown out along `dir`
        public static Piece Spikes(Vector3 pos, Vector3 dir, float len0, float len1, Color tint, float life)
        {
            var rot = Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.forward) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var p = I.Take(I.spikes, 0, pos, rot, Vector3.one * len0, Vector3.one * len1, tint, life);
            if (p != null) { p.grain = new Vector4(7f, 2f, 0f, -4f); p.cut1 = 0.95f; }
            return p ?? Null;
        }

        // what a shape call hands back when the pool is full: the settings chained onto it go nowhere
        static readonly Piece Null = new Piece();

        static Quaternion Facing(float roll)
        {
            var player = NOGame.Instance != null ? NOGame.Instance.Player : null;
            Transform cam = player != null && player.Cam != null ? player.Cam.transform : Camera.main != null ? Camera.main.transform : null;
            return cam != null ? cam.rotation * Quaternion.Euler(0f, 0f, roll) : Quaternion.identity;
        }

        Piece Take(Mesh mesh, int shape, Vector3 pos, Quaternion rot, Vector3 size0, Vector3 size1, Color tint, float life)
        {
            if (live.Count >= MaxLive) return null;
            Piece p = free.Count > 0 ? free.Pop() : null;
            if (p == null)
            {
                var go = new GameObject("Vfx Piece") { layer = NOLayers.IgnoreRaycast };
                go.transform.SetParent(transform, false);
                p = new Piece { t = go.transform, mf = go.AddComponent<MeshFilter>(), mr = go.AddComponent<MeshRenderer>() };
                p.mr.sharedMaterial = mat;
                p.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p.mr.receiveShadows = false;
                p.mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            }
            p.mf.sharedMesh = mesh;
            p.shape = shape;
            // a mark goes over the finished picture: whole, in its own colours, in front of whoever stands there
            p.mr.sharedMaterial = shape == MarkShape ? markMat : mat;
            p.mr.sortingOrder = 0;
            p.t.gameObject.layer = shape == MarkShape ? NOLayers.Overlay : NOLayers.IgnoreRaycast;
            p.kill = false;
            p.t.SetPositionAndRotation(pos, rot);
            p.t.localScale = size0;
            p.size0 = size0;
            p.size1 = size1;
            p.tint = new Color(tint.r * Exposure, tint.g * Exposure, tint.b * Exposure, 1f);
            float top = p.tint.maxColorComponent;
            p.core = Color.Lerp(p.tint, new Color(top, top, top, 1f), 0.6f) * 1.5f;
            p.life = Mathf.Max(0.02f, life);
            p.age = p.delay = p.cut0 = p.inner0 = p.inner1 = p.roll = p.spin = p.through = p.ink = 0f;
            p.cut1 = 1f;
            p.coreDepth = 0.18f;
            p.opacity = 0.7f;
            p.ease = 3f;
            p.grain = new Vector4(6f, 3f, 0f, 0f);
            p.seed = Random.value * 17f;
            p.billboard = false;
            p.follow = null;
            p.t.gameObject.SetActive(true);
            p.mr.enabled = true;
            live.Add(p);
            Apply(p, 0f);
            return p;
        }

        void Apply(Piece p, float k)
        {
            if (p.shape == MarkShape)
            {
                // whole by its second frame, drawn afresh every 0.05 s like a held drawing (the strokes keep their place)
                p.t.localScale = p.size1 * Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(p.age / 0.03f));
                mpb.SetColor(TintId, p.tint);
                mpb.SetVector(MarkId, new Vector4(k, p.seed + Mathf.Floor(p.age / 0.05f) * 1.37f, p.kill ? 1f : 0f, p.seed));
                p.mr.SetPropertyBlock(mpb);
                return;
            }
            // the shape holds for the first part of its life, then goes quickly
            float e = 1f - Mathf.Pow(1f - k, p.ease), cut = Mathf.Lerp(p.cut0, p.cut1, k * k), seed = p.seed;
            if (p.shape == BlotShape)
            {
                float land = 1f - Mathf.Clamp01(p.age / 0.1f);
                e = 1f - land * land;
                cut = Mathf.InverseLerp(p.life - BlotDry, p.life, p.age);
            }
            p.t.localScale = Vector3.LerpUnclamped(p.size0, p.size1, e);
            mpb.SetColor(TintId, p.tint);
            mpb.SetColor(CoreId, p.core);
            mpb.SetVector(CutId, new Vector4(cut, Mathf.Lerp(p.inner0, p.inner1, e), p.coreDepth, p.opacity));
            mpb.SetVector(GrainId, p.grain);
            mpb.SetVector(AgeId, new Vector4(p.age, seed, p.through, p.ink));
            mpb.SetFloat(ShapeId, p.shape);
            p.mr.SetPropertyBlock(mpb);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            var player = NOGame.Instance != null ? NOGame.Instance.Player : null;
            Transform cam = player != null && player.Cam != null ? player.Cam.transform : Camera.main != null ? Camera.main.transform : null;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                if (p.delay > 0f)
                {
                    p.delay -= dt;
                    if (p.delay > 0f) continue;
                    p.mr.enabled = true;
                }
                p.age += dt;
                float k = p.age / p.life;
                if (k >= 1f || (p.follow == null && !ReferenceEquals(p.follow, null)))
                {
                    p.t.gameObject.SetActive(false);
                    live.RemoveAt(i);
                    free.Push(p);
                    continue;
                }
                if (p.follow != null) p.t.SetPositionAndRotation(p.follow.position, p.follow.rotation);
                if (p.billboard && cam != null) p.t.rotation = cam.rotation * Quaternion.Euler(0f, 0f, p.roll);
                else if (p.spin != 0f) p.t.Rotate(0f, p.spin * dt, 0f, Space.Self);
                Apply(p, k);
            }
        }

        // ---------------------------------------------------------------- meshes (unit size; vertex alpha = body)

        static Mesh Build(string name, List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> tri)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetColors(c);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh Quad()
        {
            var v = new List<Vector3> { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            var uv = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            var c = new List<Color> { Color.white, Color.white, Color.white, Color.white };
            return Build("Vfx Quad", v, uv, c, new List<int> { 0, 2, 1, 0, 3, 2 });
        }

        // half-sphere: u round it, v from the ground to the top; thinnest at the top
        static Mesh Dome(int seg, int rows)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var tri = new List<int>();
            for (int j = 0; j <= rows; j++)
            {
                float h = j / (float)rows, phi = h * Mathf.PI * 0.5f;
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(phi), Mathf.Sin(phi), Mathf.Sin(a) * Mathf.Cos(phi)));
                    uv.Add(new Vector2(i / (float)seg, h));
                    c.Add(new Color(1f, 1f, 1f, 1f - 0.7f * Mathf.Pow(h, 1.3f)));
                }
            }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = j * (seg + 1) + i, b = a + seg + 1;
                    tri.Add(a); tri.Add(b); tri.Add(a + 1);
                    tri.Add(a + 1); tri.Add(b); tri.Add(b + 1);
                }
            return Build("Vfx Dome", v, uv, c, tri);
        }

        // petals standing on the unit circle, leaning out; every other one shorter
        static Mesh Crown(int petals)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var tri = new List<int>();
            var rng = new System.Random(11);
            for (int k = 0; k < petals; k++)
            {
                float a = (k + (float)rng.NextDouble() * 0.5f) / petals * Mathf.PI * 2f, half = Mathf.PI / petals * 0.62f;
                float tall = (k % 2 == 0 ? 1f : 0.55f) * (0.8f + (float)rng.NextDouble() * 0.4f), lean = 1.25f + (float)rng.NextDouble() * 0.45f;
                int at = v.Count;
                v.Add(new Vector3(Mathf.Cos(a - half), 0f, Mathf.Sin(a - half)));
                v.Add(new Vector3(Mathf.Cos(a + half), 0f, Mathf.Sin(a + half)));
                v.Add(new Vector3(Mathf.Cos(a + half * 0.4f) * lean, tall, Mathf.Sin(a + half * 0.4f) * lean));
                uv.Add(new Vector2(k / (float)petals, 0f)); uv.Add(new Vector2((k + 1f) / petals, 0f)); uv.Add(new Vector2((k + 0.5f) / petals, 1f));
                c.Add(Color.white); c.Add(Color.white); c.Add(new Color(1f, 1f, 1f, 0.45f));
                tri.Add(at); tri.Add(at + 2); tri.Add(at + 1);
            }
            return Build("Vfx Crown", v, uv, c, tri);
        }

        // an arc in the XZ plane, bowed toward +Z, tapering to a point at both ends; u along it, v from the inner edge out
        static Mesh Crescent(float arcDegrees, int steps, float width)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var tri = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float s = i / (float)steps, a = Mathf.Lerp(-arcDegrees, arcDegrees, s) * 0.5f * Mathf.Deg2Rad;
                float w = width * Mathf.Pow(Mathf.Sin(s * Mathf.PI), 0.8f);
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v.Add(dir * (1f - w)); v.Add(dir);
                uv.Add(new Vector2(s, 0f)); uv.Add(new Vector2(s, 1f));
                // the leading end (s = 1) and the outer edge keep their body longest
                float lead = 0.4f + 0.6f * s;
                c.Add(new Color(1f, 1f, 1f, 0.3f * lead)); c.Add(new Color(1f, 1f, 1f, lead));
                if (i == steps) break;
                int at = i * 2;
                tri.Add(at); tri.Add(at + 1); tri.Add(at + 2);
                tri.Add(at + 2); tri.Add(at + 1); tri.Add(at + 3);
            }
            return Build("Vfx Crescent", v, uv, c, tri);
        }

        // open tube of unit radius and height; thinnest at the top
        static Mesh Tube(int seg)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))); v.Add(new Vector3(Mathf.Cos(a), 1f, Mathf.Sin(a)));
                uv.Add(new Vector2(i / (float)seg, 0f)); uv.Add(new Vector2(i / (float)seg, 1f));
                c.Add(Color.white); c.Add(new Color(1f, 1f, 1f, 0.12f));
                if (i == seg) break;
                int at = i * 2;
                tri.Add(at); tri.Add(at + 1); tri.Add(at + 2);
                tri.Add(at + 2); tri.Add(at + 1); tri.Add(at + 3);
            }
            return Build("Vfx Tube", v, uv, c, tri);
        }

        // long thin blades fanning out from the origin along +Z, unit length
        static Mesh Spikes(int blades)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var tri = new List<int>();
            var rng = new System.Random(3);
            for (int k = 0; k < blades; k++)
            {
                float round = (k + (float)rng.NextDouble() * 0.6f) / blades * Mathf.PI * 2f, open = (k == 0 ? 0f : 0.2f + (float)rng.NextDouble() * 0.5f);
                float len = k == 0 ? 1f : 0.45f + (float)rng.NextDouble() * 0.5f, half = 0.05f + (float)rng.NextDouble() * 0.04f;
                Vector3 axis = new Vector3(Mathf.Cos(round) * open, Mathf.Sin(round) * open, 1f).normalized;
                Vector3 side = Vector3.Cross(axis, new Vector3(Mathf.Sin(round), -Mathf.Cos(round), 0.3f)).normalized * half;
                int at = v.Count;
                v.Add(axis * 0.06f - side); v.Add(axis * 0.06f + side); v.Add(axis * len);
                uv.Add(new Vector2(k / (float)blades, 0f)); uv.Add(new Vector2((k + 1f) / blades, 0f)); uv.Add(new Vector2((k + 0.5f) / blades, 1f));
                c.Add(Color.white); c.Add(Color.white); c.Add(new Color(1f, 1f, 1f, 0.5f));
                tri.Add(at); tri.Add(at + 1); tri.Add(at + 2);
            }
            return Build("Vfx Spikes", v, uv, c, tri);
        }
    }
}
