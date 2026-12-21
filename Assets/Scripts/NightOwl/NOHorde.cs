using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Playables;
using UnityEngine.Animations;

namespace NightOwl
{
    // ======================================================================
    // The horde layer (Megabonk-scale swarms):
    //   * horde kinds have no CharacterController / Animator / skinned renderer - they are a trigger
    //     hitbox + a few floats, steered by one shared flow field and drawn in instanced batches from
    //     animation frames baked once at load.
    //   * they are still NOEnemy, so every weapon, skill, status and item keeps working on them.
    // ======================================================================
    // cheap rolling timers for the autotest log (ms, exponentially smoothed)
    public static class NOPerf
    {
        public static float Enemy, Render, Flow, Frame, Ui;
        static readonly System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
        public static long Now => System.Diagnostics.Stopwatch.GetTimestamp();
        public static float Ms(long start) => (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000f / System.Diagnostics.Stopwatch.Frequency;
        public static void Add(ref float acc, float ms) => acc = acc * 0.95f + ms * 0.05f;

        // engine-side timings (GPU vs main vs render thread) + render counters for the perf log
        public static float Gpu, CpuMain, CpuRender, Batches, SetPass, Tris;
        static readonly FrameTiming[] timings = new FrameTiming[1];
        static Unity.Profiling.ProfilerRecorder batches, setpass, tris;
        static bool recorders;
        // development builds: engine profiler markers (ms, smoothed) for the bench log
        static readonly string[] MarkerNames =
        {
            "PlayerLoop", "FixedUpdate.PhysicsFixedUpdate", "Physics.Simulate", "Physics.SyncColliderTransform", "Physics.UpdateBodies",
            "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "Update.ScriptRunDelayedDynamicFrameRate",
            "FixedUpdate.ScriptRunBehaviourFixedUpdate", "PostLateUpdate.PlayerUpdateCanvases", "PostLateUpdate.UpdateAudio",
            "PreLateUpdate.ParticleSystemBeginUpdateAll", "PostLateUpdate.ParticleSystemEndUpdateAll", "PostLateUpdate.FinishFrameRendering",
            "Gfx.WaitForPresentOnGfxThread", "PreUpdate.AIUpdatePostScript", "Update.DirectorUpdate", "PreLateUpdate.DirectorUpdateAnimationBegin",
            "PostLateUpdate.UpdateAllSkinnedMeshes", "PostLateUpdate.UpdateAllRenderers", "GC.Collect", "Camera.Render",
            "GC.Alloc", "Loading.ReadObject", "TextCore.FontEngine", "TMP.GenerateText", "Font.CreateDynamicFontTexture", "Canvas.SendWillRenderCanvases",
            "PreUpdate.NewInputUpdate", "Update.ScriptRunBehaviourUpdate", "Shader.CreateGPUProgram", "Mesh.UploadMeshData", "ParticleSystem.Update", "AudioManager.Update",
        };
        static readonly List<(string name, Unity.Profiling.ProfilerRecorder rec)> markers = new List<(string, Unity.Profiling.ProfilerRecorder)>();
        public static readonly Dictionary<string, float> MarkerMs = new Dictionary<string, float>();
        static bool markersStarted;

        static void SampleMarkers()
        {
            if (!Debug.isDebugBuild) return;
            if (!markersStarted)
            {
                markersStarted = true;
                var handles = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
                Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(handles);
                foreach (var h in handles)
                {
                    var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h);
                    bool phase = d.Name.StartsWith("Initialization.") || d.Name.StartsWith("EarlyUpdate.") || d.Name.StartsWith("FixedUpdate.") || d.Name.StartsWith("PreUpdate.")
                        || d.Name.StartsWith("Update.") || d.Name.StartsWith("PreLateUpdate.") || d.Name.StartsWith("PostLateUpdate.");
                    if (System.Array.IndexOf(MarkerNames, d.Name) < 0 && !phase) continue;
                    bool dup = false;
                    foreach (var m in markers) if (m.name == d.Name) dup = true;
                    if (dup) continue;
                    markers.Add((d.Name, Unity.Profiling.ProfilerRecorder.StartNew(d.Category, d.Name)));
                }
            }
            foreach (var (name, rec) in markers)
            {
                if (!rec.Valid) continue;
                MarkerMs.TryGetValue(name, out float v);
                v = v * 0.95f + rec.LastValue / 1e6f * 0.05f;
                MarkerMs[name] = v;
            }
        }

        // last frame only (dev builds): which engine stages blew the budget
        public static string HitchReport()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var (name, rec) in markers)
                if (rec.Valid && rec.LastValue / 1e6f > 8f) sb.Append(' ').Append(name).Append('=').Append((rec.LastValue / 1e6f).ToString("F0"));
            return sb.ToString();
        }

        public static string MarkerReport()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var kv in MarkerMs) if (kv.Value > 0.15f) sb.Append(' ').Append(kv.Key.Replace("PostLateUpdate.", "PL.").Replace("PreLateUpdate.", "PreL.").Replace("Update.", "U.")).Append('=').Append(kv.Value.ToString("F1"));
            return sb.ToString();
        }

        public static void SampleEngine()
        {
            if (!recorders)
            {
                recorders = true;
                batches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
                setpass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
                tris = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            }
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                Add(ref Gpu, (float)timings[0].gpuFrameTime);
                Add(ref CpuMain, (float)timings[0].cpuMainThreadFrameTime);
                Add(ref CpuRender, (float)timings[0].cpuRenderThreadFrameTime);
            }
            SampleMarkers();
            if (batches.Valid) Add(ref Batches, batches.LastValue);
            if (setpass.Valid) Add(ref SetPass, setpass.LastValue);
            if (tris.Valid) Add(ref Tris, tris.LastValue / 1000f);
        }
    }

    public static class NOHorde
    {
        public static bool IsHorde(EnemyKind k) => k >= EnemyKind.Husk;
        // bulk fodder (separate alive budget from the "real" infected)
        public static bool IsFodder(EnemyKind k) => k == EnemyKind.Husk || k == EnemyKind.Spider || k == EnemyKind.Bat || k == EnemyKind.Hound;
        public static bool Flies(EnemyKind k) => k == EnemyKind.Bat || k == EnemyKind.Drone || k == EnemyKind.Wraith;
        public static bool Robot(EnemyKind k) => k == EnemyKind.Sentry || k == EnemyKind.Drone || k == EnemyKind.Mech;

        public static float Hover(EnemyKind k) => k == EnemyKind.Bat ? 1.9f : k == EnemyKind.Drone ? 3.2f : k == EnemyKind.Wraith ? 1.2f : 0f;

        public static float BodyRadius(EnemyKind k, float scale) => k switch
        {
            EnemyKind.Spider => 0.5f,
            EnemyKind.Hound => 0.42f,
            EnemyKind.Mech => 1.0f,
            EnemyKind.Bat => 0.42f,
            _ => Mathf.Max(0.3f, 0.32f * scale),
        };

        public static string KoreanName(EnemyKind k) => k switch
        {
            EnemyKind.Husk => "허스크",
            EnemyKind.Spider => "변이 거미",
            EnemyKind.Bat => "흡혈 박쥐",
            EnemyKind.Hound => "감염견",
            EnemyKind.Sentry => "보안 로봇",
            EnemyKind.Drone => "공격 드론",
            EnemyKind.Mech => "중장갑 메크",
            EnemyKind.Stalker => "스토커",
            EnemyKind.Wraith => "글리치 해골",
            _ => k.ToString(),
        };
    }

    // ======================================================================
    // Flow field: the navmesh rasterised into a layered 2.5D grid once, then a BFS from every standing
    // player a few times a second. A swarm unit looks up its cell and steps to the neighbour closest to a player.
    // ======================================================================
    public static class NOFlowField
    {
        public const float Cell = 1.5f;
        const int MaxLayers = 4;
        const float LayerMerge = 0.9f;     // samples closer than this collapse into one walkable layer
        const float StepHeight = 1.05f;    // ramps / stairs connect, roofs next to streets do not
        const int MaxSteps = 110;          // BFS radius in cells (~165 m)
        static float ox, oz;
        static int w, h;
        static int[] colStart;             // column -> first node
        static byte[] colCount;
        static float[] nodeY;
        static int[] nodeCol;
        static int[] nbr;                  // node * 8 -> neighbour node or -1
        static int[] dist, stamp, queue;
        static int curStamp, nodeCount;
        static readonly Dictionary<int, int> lastSource = new Dictionary<int, int>();
        static float timer;
        public static bool Ready { get; private set; }
        public static int Nodes => nodeCount;
        public static float BuildMs { get; private set; }

        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public static void Reset() { Ready = false; nodeCount = 0; lastSource.Clear(); }

        public static void Build()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Ready = false;
            var tri = NavMesh.CalculateTriangulation();
            if (tri.vertices == null || tri.vertices.Length == 0) return;
            float extent = NOArena.MapHalf + 12f;
            ox = oz = -extent;
            w = h = Mathf.CeilToInt(extent * 2f / Cell);
            int cols = w * h;
            var layerY = new float[cols * MaxLayers];
            var cnt = new byte[cols];
            var v = tri.vertices;
            var idx = tri.indices;
            for (int t = 0; t + 2 < idx.Length; t += 3)
            {
                Vector3 a = v[idx[t]], b = v[idx[t + 1]], c = v[idx[t + 2]];
                int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - ox) / Cell));
                int x1 = Mathf.Min(w - 1, Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - ox) / Cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - oz) / Cell));
                int z1 = Mathf.Min(h - 1, Mathf.FloorToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) - oz) / Cell));
                float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(den) < 1e-6f) continue;
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = ox + (x + 0.5f) * Cell, pz = oz + (z + 0.5f) * Cell;
                        float l1 = ((b.z - c.z) * (px - c.x) + (c.x - b.x) * (pz - c.z)) / den;
                        float l2 = ((c.z - a.z) * (px - c.x) + (a.x - c.x) * (pz - c.z)) / den;
                        float l3 = 1f - l1 - l2;
                        const float eps = -0.12f;   // a little slack so thin ramps still rasterise
                        if (l1 < eps || l2 < eps || l3 < eps) continue;
                        float y = l1 * a.y + l2 * b.y + l3 * c.y;
                        int col = x + z * w;
                        int n = cnt[col];
                        bool merged = false;
                        for (int k = 0; k < n; k++)
                            if (Mathf.Abs(layerY[col * MaxLayers + k] - y) < LayerMerge) { merged = true; break; }
                        if (merged || n >= MaxLayers) continue;
                        layerY[col * MaxLayers + n] = y;
                        cnt[col] = (byte)(n + 1);
                    }
            }
            colStart = new int[cols];
            colCount = cnt;
            int total = 0;
            for (int i = 0; i < cols; i++) { colStart[i] = total; total += cnt[i]; }
            nodeCount = total;
            nodeY = new float[total];
            nodeCol = new int[total];
            for (int i = 0; i < cols; i++)
                for (int k = 0; k < cnt[i]; k++) { nodeY[colStart[i] + k] = layerY[i * MaxLayers + k]; nodeCol[colStart[i] + k] = i; }
            nbr = new int[total * 8];
            for (int n = 0; n < total; n++)
            {
                int col = nodeCol[n];
                int cx = col % w, cz = col / w;
                float y = nodeY[n];
                for (int d = 0; d < 8; d++)
                {
                    nbr[n * 8 + d] = -1;
                    int nx = cx + DX[d], nz = cz + DZ[d];
                    if (nx < 0 || nz < 0 || nx >= w || nz >= h) continue;
                    int best = Closest(nx + nz * w, y, StepHeight);
                    nbr[n * 8 + d] = best;
                }
                // no corner cutting: a diagonal needs both of its orthogonal steps
                for (int d = 4; d < 8; d++)
                {
                    if (nbr[n * 8 + d] < 0) continue;
                    int ox1 = DX[d] > 0 ? 0 : 1, oz1 = DZ[d] > 0 ? 2 : 3;
                    if (nbr[n * 8 + ox1] < 0 || nbr[n * 8 + oz1] < 0) nbr[n * 8 + d] = -1;
                }
            }
            dist = new int[total];
            stamp = new int[total];
            queue = new int[total];
            curStamp = 0;
            Ready = total > 0;
            BuildMs = (float)sw.Elapsed.TotalMilliseconds;
            Debug.Log($"[NightOwl] flow field {w}x{h} cells, {total} nodes in {BuildMs:0} ms");
        }

        static int Closest(int col, float y, float maxDy)
        {
            int best = -1;
            float bd = maxDy;
            int s = colStart[col], n = colCount[col];
            for (int k = 0; k < n; k++)
            {
                float d = Mathf.Abs(nodeY[s + k] - y);
                if (d < bd) { bd = d; best = s + k; }
            }
            return best;
        }

        public static int NodeAt(Vector3 p, float maxDy = 2.6f)
        {
            if (!Ready) return -1;
            int x = (int)((p.x - ox) / Cell), z = (int)((p.z - oz) / Cell);
            if (x < 0 || z < 0 || x >= w || z >= h) return -1;
            return Closest(x + z * w, p.y, maxDy);
        }

        static Vector3 NodePos(int n)
        {
            int col = nodeCol[n];
            return new Vector3(ox + (col % w + 0.5f) * Cell, nodeY[n], oz + (col / w + 0.5f) * Cell);
        }

        // ground height under p on the layer closest to `y` (false = no walkable cell there)
        public static bool Ground(Vector3 p, float y, out float gy)
        {
            gy = y;
            int n = NodeAt(new Vector3(p.x, y, p.z), 1.6f);
            if (n < 0) return false;
            gy = nodeY[n];
            return true;
        }

        // nearest walkable point (spawn scatter)
        public static bool Snap(Vector3 p, out Vector3 snapped)
        {
            snapped = p;
            int n = NodeAt(p, 3f);
            if (n < 0) return false;
            snapped = new Vector3(p.x, nodeY[n], p.z);
            return true;
        }

        public static void Tick(float dt)
        {
            if (!Ready) return;
            timer -= dt;
            if (timer > 0f) return;
            timer = 0.2f;
            long t0 = NOPerf.Now;
            Bfs();
            NOPerf.Add(ref NOPerf.Flow, NOPerf.Ms(t0));
        }

        static void Bfs()
        {
            var g = NOGame.Instance;
            if (g == null) return;
            curStamp++;
            int head = 0, tail = 0;
            foreach (var p in g.Pawns)
            {
                if (p == null || p.IsDead) continue;
                Vector3 pp = p.transform.position;
                int n = NodeAt(pp + Vector3.up * 0.2f, 4f);
                // standing on a prop / ledge off the grid: anchor to the nearest navmesh point (or the last good cell)
                if (n < 0 && NavMesh.SamplePosition(pp, out var nh, 8f, NavMesh.AllAreas)) n = NodeAt(nh.position + Vector3.up * 0.2f, 3f);
                int id = p.GetInstanceID();
                if (n < 0) lastSource.TryGetValue(id, out n);
                else lastSource[id] = n;
                if (n < 0 || n >= nodeCount || stamp[n] == curStamp) continue;
                stamp[n] = curStamp;
                dist[n] = 0;
                queue[tail++] = n;
            }
            while (head < tail)
            {
                int n = queue[head++];
                int dn = dist[n] + 1;
                if (dn > MaxSteps) continue;
                int b = n * 8;
                for (int d = 0; d < 8; d++)
                {
                    int m = nbr[b + d];
                    if (m < 0 || stamp[m] == curStamp) continue;
                    stamp[m] = curStamp;
                    dist[m] = dn;
                    queue[tail++] = m;
                }
            }
        }

        // next waypoint towards the closest player; false when off the field / unreachable
        public static bool Next(Vector3 pos, out Vector3 next)
        {
            next = pos;
            int n = NodeAt(pos);
            if (n < 0 || stamp[n] != curStamp) return false;
            int bestD = dist[n], best = -1;
            int b = n * 8;
            for (int d = 0; d < 8; d++)
            {
                int m = nbr[b + d];
                if (m < 0 || stamp[m] != curStamp) continue;
                if (dist[m] < bestD) { bestD = dist[m]; best = m; }
            }
            if (best < 0) return false;
            next = NodePos(best);
            return true;
        }
    }

    // ======================================================================
    // Baked bodies: animation frames sampled into single-submesh, vertex-coloured meshes once, drawn instanced.
    // ======================================================================
    public class NOBakedArch
    {
        public string id;
        public int index;
        public Mesh[][] clips;          // [clip][frame]  clip 0 = move (loop), 1 = attack (once)
        public float[] clipLen;
        public Material mat, eliteMat;
        public float bakedHeight = 1f;
        public Quaternion yaw = Quaternion.identity;
    }

    public static class NOBaked
    {
        public const int MoveFrames = 14, AttackFrames = 8, DeathFrames = 8;
        static readonly Dictionary<EnemyKind, List<NOBakedArch>> byKind = new Dictionary<EnemyKind, List<NOBakedArch>>();
        public static readonly List<NOBakedArch> All = new List<NOBakedArch>();
        static bool baked;
        public static float BakeMs { get; private set; }

        static readonly Dictionary<Color, Material> friendly = new Dictionary<Color, Material>();

        // a static frame of a baked body for non-enemy visuals (support / orbit drones), re-skinned in the player's colour
        public static Mesh FriendlyMesh(EnemyKind kind, Color tint, out Material mat)
        {
            mat = null;
            EnsureBaked();
            if (!byKind.TryGetValue(kind, out var l) || l.Count == 0) return null;
            var a = l[0];
            if (!friendly.TryGetValue(tint, out mat) || mat == null)
            {
                mat = new Material(a.mat) { name = "Friendly " + kind };
                mat.SetColor("_OutlineColor", tint);
                mat.SetColor("_RimColor", tint);
                mat.SetFloat("_RimStrength", 1.4f);
                mat.SetFloat("_Veins", 0f);
                friendly[tint] = mat;
            }
            return a.clips[0][0];
        }

        public static NOBakedArch Pick(EnemyKind kind)
        {
            EnsureBaked();
            if (byKind.TryGetValue(kind, out var l) && l.Count > 0) return l[Random.Range(0, l.Count)];
            if (byKind.TryGetValue(EnemyKind.Husk, out l) && l.Count > 0) return l[0];
            return All.Count > 0 ? All[0] : null;
        }

        public static void EnsureBaked()
        {
            if (baked) return;
            baked = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var cfg = NOConfig.Instance;
            // husks: three rigged zombie bodies wearing the walk / bite clips
            if (cfg.zombieBodies != null && cfg.zombieController != null)
            {
                string[] bodies = { "Worker", "Punk", "Suit" };
                foreach (var name in bodies)
                {
                    var prefab = System.Array.Find(cfg.zombieBodies, b => b != null && b.name == name);
                    if (prefab == null) continue;
                    var arch = BakeHumanoid(prefab, cfg.zombieController);
                    if (arch != null) Add(EnemyKind.Husk, arch);
                }
            }
            if (cfg.monsters != null)
                foreach (var m in cfg.monsters)
                {
                    if (m == null || m.prefab == null || m.move == null) continue;
                    var kind = m.id switch
                    {
                        "Spider" => EnemyKind.Spider,
                        "Bat" => EnemyKind.Bat,
                        "Wolf" => EnemyKind.Hound,
                        "RobotSentry" => EnemyKind.Sentry,
                        "RobotDrone" => EnemyKind.Drone,
                        "Mech" => EnemyKind.Mech,
                        "Alien" => EnemyKind.Stalker,
                        "GhostSkull" => EnemyKind.Wraith,
                        _ => EnemyKind.Husk,
                    };
                    var arch = BakeGeneric(m, kind);
                    if (arch != null) Add(kind, arch);
                }
            BakeMs = (float)sw.Elapsed.TotalMilliseconds;
            Debug.Log($"[NightOwl] baked {All.Count} horde bodies in {BakeMs:0} ms");
        }

        static void Add(EnemyKind k, NOBakedArch a)
        {
            if (!byKind.TryGetValue(k, out var l)) byKind[k] = l = new List<NOBakedArch>();
            l.Add(a);
            a.index = All.Count;
            All.Add(a);
        }

        static NOBakedArch BakeHumanoid(GameObject prefab, RuntimeAnimatorController ctrl)
        {
            var go = Object.Instantiate(prefab, new Vector3(0f, -900f, 0f), Quaternion.identity);
            go.SetActive(true);
            var anim = go.GetComponent<Animator>();
            if (anim == null) { Object.Destroy(go); return null; }
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var arch = new NOBakedArch { id = "Husk_" + prefab.name, clips = new Mesh[3][], clipLen = new[] { 1.1f, 0.9f, 1.0f } };
            arch.clips[0] = new Mesh[MoveFrames];
            arch.clips[1] = new Mesh[AttackFrames];
            arch.clips[2] = new Mesh[DeathFrames];
            Color eye = new Color(1f, 0.1f, 0.06f);
            System.Func<Material, Color> colour = src => FlatColour(NOEnemy.InfectedMaterial(EnemyKind.Husk, src, eye));
            for (int c = 0; c < 3; c++)
            {
                int frames = arch.clips[c].Length;
                for (int f = 0; f < frames; f++)
                {
                    float nt = c == 0 ? f / (float)frames : f / (float)(frames - 1) * (c == 2 ? 0.98f : 0.92f);
                    anim.SetFloat("Speed", 0.55f);
                    anim.SetFloat("Offset", 0f);
                    anim.Play(c == 0 ? "Locomotion" : c == 1 ? "Attack1" : "Death", 0, nt);
                    anim.Update(0f);
                    arch.clips[c][f] = Snapshot(go, colour);
                }
            }
            arch.mat = HordeMaterial(EnemyKind.Husk, eye);
            arch.eliteMat = EliteVariant(arch.mat);
            arch.bakedHeight = Mathf.Max(0.1f, arch.clips[0][0].bounds.max.y);
            Object.Destroy(go);
            return arch;
        }

        static NOBakedArch BakeGeneric(NOConfig.MonsterModel m, EnemyKind kind)
        {
            var go = Object.Instantiate(m.prefab, new Vector3(0f, -900f, 0f), Quaternion.identity);
            go.SetActive(true);
            // players can't SampleAnimation a generic clip without an Animator: drive the pose through a manual playable graph
            var anim = go.GetComponent<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.applyRootMotion = false;
            var graph = PlayableGraph.Create("bake " + m.id);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "pose", anim);
            var arch = new NOBakedArch { id = m.id, clips = new Mesh[3][], clipLen = new float[3], yaw = Quaternion.Euler(0f, m.yaw, 0f) };
            Color eye = NOHorde.Robot(kind) ? new Color(1f, 0.15f, 0.1f) : kind == EnemyKind.Wraith ? new Color(0.3f, 1f, 0.9f) : new Color(1f, 0.25f, 0.1f);
            System.Func<Material, Color> colour = src => CreatureColour(kind, src, eye);
            var srcClips = new[] { m.move, m.attack != null ? m.attack : m.move, m.death != null ? m.death : (m.attack != null ? m.attack : m.move) };
            for (int c = 0; c < 3; c++)
            {
                var clip = srcClips[c];
                int frames = c == 0 ? MoveFrames : c == 1 ? AttackFrames : DeathFrames;
                arch.clips[c] = new Mesh[frames];
                arch.clipLen[c] = Mathf.Max(0.2f, clip.length);
                var cp = AnimationClipPlayable.Create(graph, clip);
                cp.SetApplyFootIK(false);
                output.SetSourcePlayable(cp);
                for (int f = 0; f < frames; f++)
                {
                    float t = c == 0 ? clip.length * f / frames : clip.length * f / (frames - 1) * (c == 2 ? 0.99f : 0.95f);
                    cp.SetTime(t);
                    cp.SetTime(t);
                    graph.Evaluate(0f);
                    arch.clips[c][f] = Snapshot(go, colour);
                }
                cp.Destroy();
            }
            graph.Destroy();
            // bake diagnostics (one line per body)
            var sb = new System.Text.StringBuilder();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                sb.Append($" [{r.GetType().Name} {r.name} ls={r.transform.lossyScale.x:0.###} mesh={(mesh != null ? mesh.name + " v" + mesh.vertexCount + " b" + mesh.bounds.size.ToString("F2") + " rd" + mesh.isReadable : "-")}]");
            }
            Debug.Log($"[NightOwl] bake {m.id}: root ls={go.transform.lossyScale.x:0.###} frame0 b={arch.clips[0][0].bounds.size.ToString("F2")} v={arch.clips[0][0].vertexCount}{sb}");
            arch.mat = HordeMaterial(kind, eye);
            arch.eliteMat = EliteVariant(arch.mat);
            var b = arch.clips[0][0].bounds;
            arch.bakedHeight = Mathf.Max(0.05f, b.max.y - Mathf.Min(0f, b.min.y));
            Object.Destroy(go);
            return arch;
        }

        static readonly List<Vector3> sv = new List<Vector3>(), sn = new List<Vector3>();
        static readonly List<int> st = new List<int>();
        static readonly List<Vector3> ov = new List<Vector3>(), on = new List<Vector3>();
        static readonly List<Color> oc = new List<Color>();
        static readonly List<int> ot = new List<int>();

        // every renderer of the posed hierarchy -> one mesh in root space; each material slot becomes a vertex colour
        static Mesh Snapshot(GameObject root, System.Func<Material, Color> colourOf)
        {
            ov.Clear(); on.Clear(); oc.Clear(); ot.Clear();
            var toRoot = root.transform.worldToLocalMatrix;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                // the poly.pizza GLBs carry a 2 m preview icosphere: never part of the body
                if (!r.enabled || r.name.StartsWith("Icosphere")) continue;
                Mesh mesh;
                Matrix4x4 m;
                bool temp = false;
                if (r is SkinnedMeshRenderer smr)
                {
                    if (smr.sharedMesh == null) continue;
                    mesh = new Mesh();
                    // useScale=false: world-sized vertices in the renderer's position / rotation frame (Blender FBX
                    // armatures carry a x100 node scale; this keeps the skin and bone-attached static parts consistent)
                    smr.BakeMesh(mesh, false);
                    temp = true;
                    m = toRoot * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                }
                else if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    mesh = mf.sharedMesh;
                    m = toRoot * r.transform.localToWorldMatrix;
                }
                else continue;
                mesh.GetVertices(sv);
                mesh.GetNormals(sn);
                var sm = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = sm.Length == 0 ? null : sm[Mathf.Min(s, sm.Length - 1)];
                    Color col = colourOf(mat);
                    mesh.GetTriangles(st, s);
                    // each submesh gets its own copy of the vertices it uses (keeps colours crisp)
                    int baseIndex = ov.Count;
                    var remap = new Dictionary<int, int>();
                    foreach (int vi in st)
                    {
                        if (!remap.TryGetValue(vi, out int ni))
                        {
                            ni = ov.Count;
                            remap[vi] = ni;
                            ov.Add(m.MultiplyPoint3x4(sv[vi]));
                            on.Add(sn.Count > vi ? m.MultiplyVector(sn[vi]).normalized : Vector3.up);
                            oc.Add(col);
                        }
                        ot.Add(ni);
                    }
                }
                if (temp) Object.Destroy(mesh);
            }
            var outMesh = new Mesh { name = root.name + " frame", indexFormat = IndexFormat.UInt32 };
            outMesh.SetVertices(ov);
            outMesh.SetNormals(on);
            outMesh.SetColors(oc);
            outMesh.SetTriangles(ot, 0);
            outMesh.RecalculateBounds();
            outMesh.UploadMeshData(true);
            return outMesh;
        }

        // converted infected material -> vertex colour (alpha 0 = glowing part)
        static Color FlatColour(Material m)
        {
            if (m == null) return new Color(0.4f, 0.4f, 0.4f, 1f);
            Color c = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.grey;
            Color e = m.HasProperty("_Emission") ? m.GetColor("_Emission") : Color.black;
            float el = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
            if (el > 0.5f) return new Color(e.r / el, e.g / el, e.b / el, 0f);
            c.a = 1f;
            return c;
        }

        // creature / robot flat colours -> infected look: darker, desaturated flesh, gunmetal robots, glowing eyes / lights
        static Color CreatureColour(EnemyKind kind, Material source, Color eye)
        {
            if (source == null) return new Color(0.3f, 0.3f, 0.3f, 1f);
            string n = source.name.ToLowerInvariant();
            Color c = source.HasProperty("_Color") ? source.color : Color.grey;
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            bool glow = n.Contains("eye") || n.Contains("light") || n.Contains("glow") || n.Contains("emiss") || (c.r > 0.75f && c.g < 0.3f && c.b < 0.3f);
            if (glow) return new Color(eye.r, eye.g, eye.b, 0f);
            if (NOHorde.Robot(kind)) c = Color.Lerp(new Color(l, l, l) * 0.55f, c * 0.6f, 0.35f);
            else if (kind == EnemyKind.Wraith) c = Color.Lerp(new Color(l, l, l), new Color(0.4f, 0.9f, 1f), 0.35f) * 0.85f;
            else c = Color.Lerp(Color.Lerp(new Color(l, l, l), c, 0.4f), new Color(0.25f, 0.12f, 0.1f), 0.25f) * 0.85f;
            c.a = 1f;
            return c;
        }

        static Material HordeMaterial(EnemyKind kind, Color eye)
        {
            var tmpl = NOConfig.Instance.hordeTemplate;
            var m = tmpl != null ? new Material(tmpl) : new Material(Shader.Find("NightOwl/Infected Horde"));
            m.name = "Horde " + kind;
            m.SetColor("_RimColor", Color.Lerp(eye, new Color(1f, 0.15f, 0.1f), 0.5f));
            m.SetColor("_VeinColor", eye * 0.8f);
            m.SetFloat("_Veins", NOHorde.Robot(kind) ? 0f : kind == EnemyKind.Husk ? 0.8f : 0.55f);
            m.SetFloat("_RimStrength", 1.4f);   // same as the rigged infected: silhouettes must read against the night street
            m.SetFloat("_Glow", 3.4f);
            m.SetColor("_OutlineColor", new Color(1f, 0.08f, 0.06f));
            m.enableInstancing = true;
            return m;
        }

        static Material EliteVariant(Material m)
        {
            var e = new Material(m) { name = m.name + " Elite" };
            e.SetColor("_OutlineColor", new Color(1f, 0.85f, 0.15f));
            e.SetColor("_RimColor", new Color(1f, 0.75f, 0.15f));
            e.SetFloat("_RimStrength", 1.8f);
            e.enableInstancing = true;
            return e;
        }
    }
    // ======================================================================
    // Instanced drawing of every live horde unit (buckets: body x clip x frame x elite)
    // ======================================================================
    public class NOHordeRenderer : MonoBehaviour
    {
        public static NOHordeRenderer Instance { get; private set; }
        static readonly List<NOEnemy> units = new List<NOEnemy>();
        public static int Drawn { get; private set; }
        public static int DrawCalls { get; private set; }

        class Bucket
        {
            public Matrix4x4[] m = new Matrix4x4[64];
            public float[] flash = new float[64];
            public int n;
            public MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        }
        readonly Dictionary<long, Bucket> buckets = new Dictionary<long, Bucket>();
        readonly List<long> used = new List<long>();
        static readonly float[] flashBatch = new float[1023];
        static readonly Matrix4x4[] matBatch = new Matrix4x4[1023];

        static bool skipDraw;

        void Awake()
        {
            // headless tests / GPUs without instancing: simulate the horde, draw nothing
            skipDraw = NOGame.HasArg("-autotest-nohordedraw") || !SystemInfo.supportsInstancing
                || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
        }

        public static void Register(NOEnemy e)
        {
            if (Instance == null) Instance = new GameObject("Horde Renderer").AddComponent<NOHordeRenderer>();
            if (!units.Contains(e)) units.Add(e);
        }

        public static void ResetAll() => units.Clear();

        void LateUpdate()
        {
            long t0 = NOPerf.Now;
            if (!skipDraw) Draw();
            NOPerf.Add(ref NOPerf.Render, NOPerf.Ms(t0));
            NOPerf.Add(ref NOPerf.Frame, NOTime.Delta * 1000f);
            NOPerf.SampleEngine();
        }

        void Draw()
        {
            foreach (var k in used) buckets[k].n = 0;
            used.Clear();
            int drawn = 0;
            for (int i = units.Count - 1; i >= 0; i--)
            {
                var e = units[i];
                if (e == null) { units.RemoveAt(i); continue; }
                if (!e.gameObject.activeInHierarchy) continue;
                if (!e.HordeRenderState(out var arch, out int clip, out int frame, out Matrix4x4 m, out float flash, out bool elite)) continue;
                int ai = arch.index;
                long key = ((long)ai << 24) | ((long)clip << 16) | ((long)frame << 1) | (elite ? 1L : 0L);
                if (!buckets.TryGetValue(key, out var b)) buckets[key] = b = new Bucket();
                if (b.n == 0) used.Add(key);
                if (b.n == b.m.Length)
                {
                    System.Array.Resize(ref b.m, b.n * 2);
                    System.Array.Resize(ref b.flash, b.n * 2);
                }
                b.m[b.n] = m;
                b.flash[b.n] = flash;
                b.n++;
                drawn++;
            }
            Drawn = drawn;
            int calls = 0;
            var bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            int layer = NOLayers.Enemy;
            foreach (var key in used)
            {
                var b = buckets[key];
                var arch = NOBaked.All[(int)(key >> 24)];
                int clip = (int)((key >> 16) & 0xff);
                int frame = (int)((key >> 1) & 0x7fff);
                bool elite = (key & 1L) != 0;
                var mesh = arch.clips[clip][frame];
                var rp = new RenderParams(elite ? arch.eliteMat : arch.mat)
                {
                    layer = layer,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    matProps = b.mpb,
                    worldBounds = bounds,
                };
                for (int start = 0; start < b.n; start += 1023)
                {
                    int count = Mathf.Min(1023, b.n - start);
                    System.Array.Copy(b.flash, start, flashBatch, 0, count);
                    System.Array.Copy(b.m, start, matBatch, 0, count);
                    b.mpb.SetFloatArray("_Flash", flashBatch);
                    Graphics.RenderMeshInstanced(rp, mesh, 0, matBatch, count);
                    calls++;
                }
            }
            DrawCalls = calls;
        }
    }

    // ======================================================================
    // Enemy bolt: straight, glowing, dodgeable (sentries / drones / mechs)
    // ======================================================================
    public class NOBolt : MonoBehaviour
    {
        Vector3 vel;
        float damage, life;
        static Material mat;
        static readonly Stack<NOBolt> pool = new Stack<NOBolt>();
        TrailRenderer trail;

        public static void Fire(Vector3 from, Vector3 target, float damage, float speed = 20f, float size = 0.28f)
        {
            if (mat == null) mat = NOMaterials.Emissive(new Color(1f, 0.25f, 0.15f), 5f);
            NOBolt b = null;
            while (pool.Count > 0 && b == null) b = pool.Pop();
            if (b == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.name = "Enemy Bolt";
                go.layer = NOLayers.IgnoreRaycast;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                b = go.AddComponent<NOBolt>();
                b.trail = go.AddComponent<TrailRenderer>();
                b.trail.time = 0.18f;
                b.trail.startWidth = 0.22f;
                b.trail.endWidth = 0f;
                b.trail.sharedMaterial = mat;
                b.trail.shadowCastingMode = ShadowCastingMode.Off;
            }
            b.transform.position = from;
            b.transform.localScale = Vector3.one * size;
            b.gameObject.SetActive(true);
            b.trail.Clear();
            b.damage = damage;
            b.life = 3.5f;
            Vector3 d = target - from;
            b.vel = d.sqrMagnitude > 0.001f ? d.normalized * speed : Vector3.forward * speed;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            Vector3 p = transform.position;
            Vector3 next = p + vel * dt;
            bool hit = Physics.Linecast(p, next, out _, NOArena.FloorMask, QueryTriggerInteraction.Ignore);
            NOPawn victim = null;
            foreach (var pw in NOGame.Instance.Pawns)
            {
                if (pw == null || pw.IsDead) continue;
                Vector3 c = pw.transform.position + Vector3.up * 1f;
                // segment vs capsule-ish sphere
                Vector3 seg = next - p;
                float t = Mathf.Clamp01(Vector3.Dot(c - p, seg) / Mathf.Max(1e-5f, seg.sqrMagnitude));
                if ((p + seg * t - c).sqrMagnitude < 0.75f * 0.75f) { victim = pw; break; }
            }
            transform.position = next;
            // the trail thins out over the last few metres to the eye: a 0.22 m glowing red trail streaking past the
            // lens bloomed into a red band across the whole view
            var cam = Camera.main;
            if (cam != null) trail.widthMultiplier = Mathf.Clamp01((Vector3.Distance(cam.transform.position, next) - 1.5f) / 5f);
            if (victim != null) victim.TakeDamage(damage, p);
            if (victim != null || hit || life <= 0f)
            {
                NOFx.Instance.Burst(next, new Color(1f, 0.35f, 0.2f), 8);
                gameObject.SetActive(false);
                pool.Push(this);
            }
        }
    }
}
