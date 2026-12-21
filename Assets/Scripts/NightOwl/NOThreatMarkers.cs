using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NightOwl
{
    // X-ray threat markers: a red chevron over every infected (visible through walls) and a
    // swarm of "signal" chevrons behind the active gates showing the horde still waiting to pour in.
    public class NOThreatMarkers : MonoBehaviour
    {
        const int PoolSize = 360;
        const int GhostsPerGate = 90;

        RectTransform root;
        NOQuadBatch batch;   // every chevron is a quad in one mesh
        readonly Vector3[,] ghostSpots = new Vector3[4, GhostsPerGate];
        readonly float[,] ghostPhase = new float[4, GhostsPerGate];
        Sprite chevron;
        Camera cam;

        public static NOThreatMarkers Create(RectTransform hud)
        {
            var go = new GameObject("Threat Markers", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(hud, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsFirstSibling();
            go.AddComponent<Canvas>(); // own canvas: rebuilding hundreds of markers doesn't dirty the HUD
            var m = go.AddComponent<NOThreatMarkers>();
            m.root = rt;
            return m;
        }

        void Start()
        {
            chevron = MakeChevron();
            batch = NOQuadBatch.Create(root, "Chevrons", chevron.texture, new Vector2(0.5f, 0f));
            var arena = NOGame.Instance.Arena;
            var rng = new System.Random(77);
            for (int g = 0; g < 4; g++)
            {
                Vector3 gate = arena.GatePosition((Gate)g);
                Vector3 outward = new Vector3(gate.x, 0f, gate.z).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, outward);
                for (int i = 0; i < GhostsPerGate; i++)
                {
                    // packed corridor behind the blast door, getting wider and deeper
                    float depth = 4f + (float)rng.NextDouble() * 26f;
                    float width = 5f + depth * 0.35f;
                    ghostSpots[g, i] = gate + outward * depth + side * (((float)rng.NextDouble() * 2f - 1f) * width) + Vector3.up * (1.6f + (float)rng.NextDouble() * 0.6f);
                    ghostPhase[g, i] = (float)rng.NextDouble() * 10f;
                }
            }
        }

        static Sprite MakeChevron()
        {
            const int S = 16;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                // downward-pointing chevron with a hollow centre
                float cx = Mathf.Abs(x + 0.5f - S / 2f);
                float top = S - 2f, tip = 2f;
                float edge = Mathf.Lerp(tip, top, cx / (S / 2f));
                bool inside = y >= edge - 0.5f && y <= top + 1f;
                bool hollow = false;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, inside && !hollow ? 1f : 0f));
            }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0f), 100f);
        }

        int used;

        bool Place(Vector3 world, float baseSize, Color c)
        {
            if (used >= PoolSize) return false;
            Vector3 vp = cam.WorldToViewportPoint(world);
            if (vp.z <= 0.3f || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f) return false;
            used++;
            Vector2 size = root.rect.size;
            // constant on-screen size (canvas units scale with the player's resolution)
            batch.Add(new Vector2((vp.x - 0.5f) * size.x, (vp.y - 0.5f) * size.y), baseSize, 0f, c);
            return true;
        }

        // FPS has no eyes in the back: close threats outside the view sit on an ellipse at the screen edge,
        // pointing where they are (top = ahead, bottom = behind), bigger and brighter the closer they get
        // off-screen threats merge per 30 degree sector: one chevron each, the nearest (and the most dangerous colour) wins
        const int Bins = 12;
        readonly float[] binDist = new float[Bins];
        readonly Color[] binColor = new Color[Bins];
        readonly Vector3[] binPos = new Vector3[Bins];
        readonly int[] binRank = new int[Bins];

        void ClearBins() { for (int i = 0; i < Bins; i++) { binDist[i] = float.MaxValue; binRank[i] = -1; } }

        void QueueEdge(Vector3 world, float dist, Color c, int rank)
        {
            Vector3 f = cam.transform.forward; f.y = 0f;
            Vector3 to = world - cam.transform.position; to.y = 0f;
            if (f.sqrMagnitude < 0.001f || to.sqrMagnitude < 0.001f) return;
            float a = Vector3.SignedAngle(f, to, Vector3.up);
            int bin = Mathf.Clamp(Mathf.FloorToInt((a + 180f) / (360f / Bins)), 0, Bins - 1);
            if (rank > binRank[bin] || (rank == binRank[bin] && dist < binDist[bin]))
            {
                binRank[bin] = rank;
                binDist[bin] = Mathf.Min(binDist[bin], dist);
                binColor[bin] = c;
                binPos[bin] = world;
            }
            else binDist[bin] = Mathf.Min(binDist[bin], dist);
        }

        void FlushBins()
        {
            for (int i = 0; i < Bins; i++)
                if (binRank[i] >= 0) PlaceEdge(binPos[i], binDist[i], binColor[i]);
        }

        void PlaceEdge(Vector3 world, float dist, Color c)
        {
            if (used >= PoolSize) return;
            Vector3 f = cam.transform.forward; f.y = 0f;
            Vector3 to = world - cam.transform.position; to.y = 0f;
            if (f.sqrMagnitude < 0.001f || to.sqrMagnitude < 0.001f) return;
            float a = Vector3.SignedAngle(f, to, Vector3.up);
            used++;
            Vector2 size = root.rect.size;
            float r = a * Mathf.Deg2Rad;
            float near = Mathf.Clamp01(1f - dist / 14f);
            float s = Mathf.Lerp(26f, 52f, near);
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * (6f + near * 10f));
            batch.Add(new Vector2(size.x * Mathf.Sin(r) * 0.43f, size.y * Mathf.Cos(r) * 0.41f), s, 180f - a, new Color(c.r, c.g, c.b, Mathf.Lerp(0.45f, 1f, near) * pulse));
        }

        static Color ThreatColor(NOEnemy e) =>
            e.Kind == EnemyKind.Titan ? new Color(1f, 0.2f, 0.85f, 1f)
            : e.Kind == EnemyKind.Exploder ? new Color(1f, 0.85f, 0.1f, 1f)
            : e.Kind == EnemyKind.Bruiser ? new Color(1f, 0.55f, 0.1f, 0.95f)
            : e.Kind == EnemyKind.Runner || e.Kind == EnemyKind.Leaper ? new Color(0.3f, 0.95f, 1f, 0.9f)
            : new Color(1f, 0.15f, 0.12f, 0.9f);

        static readonly bool noMarkers = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autotest-nomarkers") >= 0;

        void LateUpdate()
        {
            var game = NOGame.Instance;
            used = 0;
            if (batch == null) return;
            batch.Begin();
            bool show = (game.State == GameState.Ready || game.State == GameState.Wave || game.State == GameState.Cleared) && !noMarkers;
            if (show && game.Player != null)
            {
                cam = game.Player.Cam;
                float t = Time.time;
                // live infected
                Vector3 camPos = cam.transform.position;
                ClearBins();
                int overhead = 0;
                foreach (var e in game.Alive)
                {
                    if (e == null || e.IsDead) continue;
                    // horde fodder carries no overhead marker (hundreds of them): only the ones about to bite you get an edge chevron
                    if (e.Fodder && e.Affix == EnemyAffix.None && !e.Golden)
                    {
                        float fd = (e.transform.position - camPos).sqrMagnitude;
                        if (fd < 6f * 6f)
                        {
                            Vector3 vp = cam.WorldToViewportPoint(e.AimPoint);
                            if (vp.z < 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) QueueEdge(e.transform.position, Mathf.Sqrt(fd), new Color(1f, 0.3f, 0.2f, 0.85f), 0);
                        }
                        continue;
                    }
                    // horde specials far away stay off the screen unless they are the big ones / elites
                    if (e.Lite && e.Affix == EnemyAffix.None && e.Kind != EnemyKind.Mech && (e.transform.position - camPos).sqrMagnitude > 40f * 40f) continue;
                    Color c = e.Golden ? new Color(1f, 0.85f, 0.2f, 1f) : ThreatColor(e);
                    float size = e.Kind == EnemyKind.Titan ? 46f : e.Kind == EnemyKind.Bruiser || e.Kind == EnemyKind.Exploder ? 32f : 24f;
                    bool important = e.Kind == EnemyKind.Titan || e.Kind == EnemyKind.Exploder || e.Kind == EnemyKind.Mech || e.Golden || e.Affix != EnemyAffix.None;
                    float dist = Vector3.Distance(e.transform.position, camPos);
                    Vector3 hp = e.HeadPoint + Vector3.up * (e.Kind == EnemyKind.Titan ? 1.2f : 0.55f);
                    Vector3 vpe = cam.WorldToViewportPoint(hp);
                    bool onScreen = vpe.z > 0.3f && vpe.x > -0.05f && vpe.x < 1.05f && vpe.y > -0.05f && vpe.y < 1.05f;
                    if (onScreen)
                    {
                        // anything close and in view is plainly visible: only the dangerous ones keep a pip, and never more than 24
                        if ((dist > 10f || important) && overhead < 24 && Place(hp, size, c)) overhead++;
                    }
                    else if (dist < 14f || e.Kind == EnemyKind.Titan)
                        QueueEdge(e.transform.position, Mathf.Min(dist, 14f), c, e.Kind == EnemyKind.Titan ? 3 : important ? 2 : 1);
                }
                FlushBins();
                // the horde behind the doors
                int waiting = game.QueuedEnemies;
                int gates = 0;
                for (int g = 0; g < 4; g++) if (game.ActiveGates[g]) gates++;
                if (waiting > 0 && gates > 0 && game.State != GameState.Cleared)
                {
                    if (NOArena.IsMegacity) waiting = 0;
                    int perGate = Mathf.Min(GhostsPerGate, Mathf.CeilToInt(waiting / (float)gates));
                    for (int g = 0; g < 4; g++)
                    {
                        if (!game.ActiveGates[g]) continue;
                        for (int i = 0; i < perGate; i++)
                        {
                            float ph = ghostPhase[g, i];
                            float flicker = Mathf.Repeat(t * 0.7f + ph, 1f) > 0.08f ? 1f : 0.2f;
                            Vector3 wobble = new Vector3(Mathf.Sin(t * 0.9f + ph), Mathf.Sin(t * 2.3f + ph) * 0.15f, Mathf.Cos(t * 0.7f + ph)) * 0.6f;
                            Place(ghostSpots[g, i] + wobble, 20f, new Color(1f, 0.12f, 0.1f, 0.5f * flicker));
                        }
                    }
                }
            }
            batch.End();
        }
    }
}
