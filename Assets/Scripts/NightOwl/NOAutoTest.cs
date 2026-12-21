using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace NightOwl
{
    // frame-cost breakdown for autotest logs (markers only resolve in development players)
    static class NOAutoProfile
    {
        static readonly string[] Markers =
        {
            "PlayerLoop", "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "FixedUpdate.PhysicsFixedUpdate",
            "PostLateUpdate.FinishFrameRendering", "Culling", "Render.OpaqueGeometry", "Shadows.RenderShadowmap", "Gfx.WaitForPresentOnGfxThread",
            "ParticleSystem.Update", "NOEnemySystem.Update()", "NOPassives.Update()", "NOGame.Update()", "NOEnemy.Update()", "NOHud.Update()", "NOFx.Update()",
            "NOPickup.Update()", "NOTurret.Update()", "Animator.Update", "Physics.Processing", "Director.ProcessFrame",
            "Update.ScriptRunDelayedDynamicFrameRate", "PreLateUpdate.DirectorUpdateAnimationBegin", "PreLateUpdate.DirectorUpdateAnimationEnd",
            "PostLateUpdate.UpdateAllSkinnedMeshes", "FixedUpdate.ScriptRunBehaviourFixedUpdate", "PostLateUpdate.UpdateAudio", "GC.Collect",
            "PreUpdate.AIUpdatePostScript", "Physics.SyncColliderTransform", "PostLateUpdate.UpdateAllRenderers", "EarlyUpdate.UpdateMainGameViewRect",
            "Update.ScriptRunDelayedTasks", "PostLateUpdate.PlayerSendFrameComplete", "FixedUpdate.Physics2DFixedUpdate", "PreLateUpdate.ParticleSystemBeginUpdateAll",
            "PostLateUpdate.ParticleSystemEndUpdateAll", "PostLateUpdate.UpdateCustomRenderTextures", "TimeUpdate.WaitForLastPresentationAndUpdateTime",
        };
        static readonly string[] Counters = { "Batches Count", "SetPass Calls Count", "Shadow Casters Count", "Triangles Count", "Visible Skinned Meshes Count" };
        static Unity.Profiling.ProfilerRecorder[] rec, cnt;

        public static void Start()
        {
            rec = new Unity.Profiling.ProfilerRecorder[Markers.Length];
            for (int i = 0; i < Markers.Length; i++) rec[i] = Unity.Profiling.ProfilerRecorder.StartNew(new Unity.Profiling.ProfilerCategory("Any"), Markers[i], 300);
            cnt = new Unity.Profiling.ProfilerRecorder[Counters.Length];
            for (int i = 0; i < Counters.Length; i++) cnt[i] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, Counters[i], 300);
        }

        static double Avg(Unity.Profiling.ProfilerRecorder r)
        {
            int n = r.Capacity < r.Count ? r.Capacity : r.Count;
            if (n == 0) return 0;
            double s = 0;
            var buf = new System.Collections.Generic.List<Unity.Profiling.ProfilerRecorderSample>(n);
            r.CopyTo(buf);
            foreach (var x in buf) s += x.Value;
            return s / buf.Count;
        }

        public static string Line()
        {
            if (rec == null) return null;
            var sb = new StringBuilder("  prof(ms)");
            bool any = false;
            for (int i = 0; i < rec.Length; i++)
            {
                if (!rec[i].Valid) continue;
                double v = Avg(rec[i]) * 1e-6;
                if (v < 0.05) continue;
                any = true;
                sb.Append($" {Markers[i]}={v:F2}");
            }
            for (int i = 0; i < cnt.Length; i++)
                if (cnt[i].Valid) { any = true; sb.Append($" {Counters[i]}={Avg(cnt[i]):F0}"); }
            return any ? sb.ToString() : null;
        }
    }

    // Automated play-test driver used by the build pipeline:
    //   NightOwl.exe -autotest [-autotest-out <dir>] [-autotest-time <sec>] [-autotest-speed <x>] [-autotest-god]
    // Starts the game, aims/fires at enemies, builds turrets, captures screenshots and writes a log.
    public partial class NOAutoTest : MonoBehaviour
    {
        public static NOAutoTest Instance { get; private set; }

        string outDir;
        float maxTime = 900f;
        float speed = 1f;
        bool god, lose, headAim, scopeTest;
        float stragglerTime, noProgress;
        int lastKills = -1;
        bool botOnDais;
        int lastGc;
        int frames;
        StreamWriter log;
        int shot;
        float nextShot;
        float nextLog;
        float startTime;
        NOEnemy target;
        readonly NOInput.BotState bot = new NOInput.BotState();

        static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        void Awake()
        {
            Application.logMessageReceived += OnLogMessage;
            Instance = this;
            outDir = Arg("-autotest-out", Path.Combine(Application.dataPath, "..", "AutoTest"));
            Directory.CreateDirectory(outDir);
            maxTime = float.Parse(Arg("-autotest-time", "900"));
            speed = float.Parse(Arg("-autotest-speed", "1"));
            god = Environment.GetCommandLineArgs().Contains("-autotest-god");
            NOAutoProfile.Start();
            NOPlayer.TestInvulnerable = god;
            lose = Environment.GetCommandLineArgs().Contains("-autotest-lose");
            log = new StreamWriter(Path.Combine(outDir, "autotest.log"), false, Encoding.UTF8) { AutoFlush = true };
            Log("AutoTest start " + DateTime.Now);
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error) Log($"[{type}] {msg}\n{stack}");
            };
        }

        void LogProfile()
        {
            var line = NOAutoProfile.Line();
            if (line != null) Log(line);
        }

        void Log(string s) => log?.WriteLine($"[{Time.realtimeSinceStartup,7:F1}] {s}");

        IEnumerator Start()
        {
            startTime = Time.realtimeSinceStartup;
            if (NOGame.HasArg("-autotest-trailer")) { yield return Trailer(); yield break; }
            if (NOGame.HasArg("-autotest-motion")) { yield return Motion(); yield break; }
            if (NOGame.HasArg("-autotest-fx")) { yield return Fx(); yield break; }
            if (NOGame.HasArg("-autotest-balance")) { yield return Balance(); yield break; }
            if (NOGame.HasArg("-autotest-briefing")) { yield return BriefingShots(); yield break; }
            var shotOnce = new System.Collections.Generic.HashSet<string>();
            NOGame.AutoShot = s => { if (shotOnce.Add(s)) Capture(s); };
            StartCoroutine(VacuumShot());
            if (NOGame.HasArg("-autotest-film")) StartCoroutine(Film());
            if (NOGame.HasArg("-autotest-audio")) StartCoroutine(AudioProbe());
            yield return new WaitForSecondsRealtime(3f);
            Capture("title");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return BeautyShots();
            var game = NOGame.Instance;
            // menu screens: class select (campaign + endless label) and the co-op lobby (needs a GPU for font fallbacks)
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                yield return MenuShots();
            yield return null;
            game.StartGame();
            yield return new WaitForSecondsRealtime(3f);
            NOInput.Bot = bot;
            Time.timeScale = speed;
            Capture("ready_start");
            if (NOGame.HasArg("-autotest-bench")) { yield return HordeBench(); Application.Quit(); yield break; }
            if (NOGame.HasArg("-autotest-move")) yield return MoveShots();
            if (NOGame.HasArg("-autotest-visual")) yield return VisualAudit();
            if (NOGame.HasArg("-autotest-vm")) yield return ViewmodelShots();
            if (NOGame.HasArg("-autotest-lift")) yield return LiftShots();
            if (NOGame.HasArg("-autotest-props")) yield return PropShots();
            if (NOGame.HasArg("-autotest-clientchest")) StartCoroutine(ClientChestTest());
            if (NOGame.HasArg("-autotest-freezetest")) StartCoroutine(FreezeTest());
            if (NOGame.HasArg("-autotest-merchant")) StartCoroutine(MerchantTest());
            if (NOGame.HasArg("-autotest-altars")) StartCoroutine(AltarShots());
            if (NOArena.IsCity) yield return GunShowcase();

            // Build a few turrets on the core corners and one mid-ring pad
            var pads = game.Arena.pads;
            if (NOArena.IsMegacity)
            {
                // walkability: can the player actually reach every outer district from the start?
                string[] names = { "Foundry N", "Terraces E", "Docks S", "RailYard W" };
                for (int g = 0; g < 4; g++)
                {
                    Vector3 target = Quaternion.Euler(0f, g * 90f, 0f) * new Vector3(0f, 0f, 170f);
                    var path = new UnityEngine.AI.NavMeshPath();
                    Vector3 from = game.Arena.playerStart;
                    bool ok = UnityEngine.AI.NavMesh.SamplePosition(from, out var a, 4f, UnityEngine.AI.NavMesh.AllAreas)
                        && UnityEngine.AI.NavMesh.SamplePosition(target, out var b, 6f, UnityEngine.AI.NavMesh.AllAreas)
                        && UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, UnityEngine.AI.NavMesh.AllAreas, path);
                    float len = 0f;
                    for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                    Vector3 endP = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : Vector3.zero;
                    Log($"  reach {names[g]}: {(ok ? path.status.ToString() : "no path")} walk={len:0}m end={endP}");
                }
            }
            if (NOArena.IsMegacity)
            {
                var pairs = new (Vector3 a, Vector3 b, string n)[]
                {
                    (new Vector3(0f, 0f, -26f), new Vector3(0f, 0f, 170f), "plaza->foundry"),
                    (new Vector3(0f, 0f, -26f), new Vector3(0f, 4f, -8f), "plaza->dais"),
                    (new Vector3(18f, 0f, 17f), new Vector3(28.5f, 4f, 19.5f), "towerFoot->L1"),
                    (new Vector3(28.5f, 4f, 19.5f), new Vector3(28.5f, 8f, 28.5f), "L1->L2"),
                    (new Vector3(28.5f, 8f, 28.5f), new Vector3(19.5f, 12f, 28.5f), "L2->top"),
                    (new Vector3(19.5f, 12f, 28.5f), new Vector3(25f, 12f, 38f), "top->roofA"),
                    (new Vector3(50f, 0f, 70f), new Vector3(50f, 0f, 120f), "crossStreet->out"),
                };
                foreach (var (pa, pb, n) in pairs)
                {
                    var path = new UnityEngine.AI.NavMeshPath();
                    bool sa = UnityEngine.AI.NavMesh.SamplePosition(pa, out var ha, 3f, UnityEngine.AI.NavMesh.AllAreas);
                    bool sb = UnityEngine.AI.NavMesh.SamplePosition(pb, out var hb, 3f, UnityEngine.AI.NavMesh.AllAreas);
                    bool ok = sa && sb && UnityEngine.AI.NavMesh.CalculatePath(ha.position, hb.position, UnityEngine.AI.NavMesh.AllAreas, path);
                    Vector3 endP = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : Vector3.zero;
                    Log($"  seg {n}: sampleA={sa}{(sa ? ha.position.ToString() : "")} sampleB={sb}{(sb ? hb.position.ToString() : "")} {(ok ? path.status.ToString() : "fail")} end={endP}");
                }
            }
            if (NOArena.IsMegacity)
                foreach (var probe in new[] { new Vector3(-75f, 0f, 75f), new Vector3(27f, 0f, 38f), new Vector3(46f, 0f, 128f) })
                {
                    bool hitNav = UnityEngine.AI.NavMesh.SamplePosition(probe, out var nh, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                    bool hitPhys = Physics.Raycast(probe + Vector3.up * 100f, Vector3.down, out var ph, 200f, ~0, QueryTriggerInteraction.Ignore);
                    var cols = Physics.OverlapSphere(probe + Vector3.up * 1f, 0.5f, ~0, QueryTriggerInteraction.Ignore);
                    Log($"  probe {probe}: nav={hitNav}{(hitNav ? nh.position.ToString() : "")} rayHit={(hitPhys ? ph.collider.name + "@" + ph.point.y.ToString("0.0") + " layer=" + LayerMask.LayerToName(ph.collider.gameObject.layer) : "none")} overlap={string.Join(",", cols.Select(c => c.name + "/" + c.GetType().Name + "/" + c.enabled))}");
                }
            if (NOArena.IsMegacity && Environment.GetCommandLineArgs().Contains("-autotest-navmap")) DumpNavMap(Path.Combine(outDir, "navmap.png"), 500f, 1000);
            Log($"Pads found: {pads.Count}, routes: {string.Join(" | ", game.Arena.routes.Select(r => r.Length.ToString()))}, core: {game.Arena.CorePosition}");
            if (pads.Count >= 4)
            {
                game.turretKits[2]++;
                pads[0].TryBuild(TurretKind.Gatling);
                pads[2].TryBuild(TurretKind.Arc);
            }
            else if (NOArena.IsMegacity)
            {
                game.turretKits[2]++;
                Vector3 c0 = game.Arena.CorePosition + new Vector3(0f, -3.4f, 0f);
                NOPlayer.PlaceTurret(TurretKind.Gatling, c0 + new Vector3(-7f, 0f, 7f));
                NOPlayer.PlaceTurret(TurretKind.Arc, c0 + new Vector3(7f, 0f, -7f));
            }
            yield return new WaitForSecondsRealtime(1f);
            Capture("turrets_built");
            // CaptureScreenshot grabs the end of this frame: opening the shop now put it in the turret shot
            yield return null;
            // UI screens
            NOUI.Instance.ToggleShop();
            yield return new WaitForSecondsRealtime(0.6f);
            Capture("ui_shop");
            yield return new WaitForSecondsRealtime(0.3f);
            NOUI.Instance.CloseShop();
            game.SetPaused(true);
            yield return new WaitForSecondsRealtime(0.4f);
            Capture("ui_pause");
            yield return new WaitForSecondsRealtime(0.3f);
            NOUI.Instance.DebugSettings(true);
            yield return new WaitForSecondsRealtime(0.4f);
            Capture("ui_settings");
            yield return new WaitForSecondsRealtime(0.3f);   // let the capture land before the overlay opens
            NOUI.Instance.DebugControls(true);
            yield return new WaitForSecondsRealtime(0.3f);
            Capture("ui_controls");
            yield return new WaitForSecondsRealtime(0.3f);
            NOUI.Instance.DebugControls(false);
            NOUI.Instance.DebugKeys(true);
            yield return new WaitForSecondsRealtime(0.3f);
            Capture("ui_keys");
            yield return new WaitForSecondsRealtime(0.3f);
            NOUI.Instance.DebugKeys(false);
            yield return new WaitForSecondsRealtime(0.2f);
            NOUI.Instance.DebugSettings(false);
            game.SetPaused(false);
            NOInput.Bot = bot;
            StartCoroutine(HandsAndGrenadeShots());
            if (NOSettings.ThirdPerson) StartCoroutine(ThirdPersonShots());
            StartCoroutine(TurretShot(pads.Count > 0 ? pads[0] : null));
            StartCoroutine(EnemyShot());
            StartCoroutine(GateShot());
        }

        IEnumerator MenuShots()
        {
            NOUI.Instance.ShowClassSelect();
            yield return new WaitForSecondsRealtime(0.8f);
            Capture("ui_class_select");
            yield return new WaitForSecondsRealtime(0.3f);
            NOUI.Instance.DebugCloseMenus();
            NOUI.Instance.ShowCoop();
            yield return new WaitForSecondsRealtime(0.8f);
            Capture("ui_coop");
            yield return new WaitForSecondsRealtime(0.3f);
            NOUI.Instance.DebugCloseMenus();
            NOUI.Instance.DebugLab();
            yield return new WaitForSecondsRealtime(0.6f);
            Capture("ui_lab");
            yield return null;
            yield return null;
            NOUI.Instance.DebugLab();
        }

        IEnumerator BeautyShots()
        {
            var canvas = FindAnyObjectByType<Canvas>();
            if (canvas != null) canvas.enabled = false;
            var go = new GameObject("Beauty Cam");
            var cam = go.AddComponent<Camera>();
            cam.depth = 60;
            cam.fieldOfView = 62f;
            cam.farClipPlane = 600f;
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
            cam.allowHDR = true;
            go.AddComponent<NOPostFx>();
            NOPixel.Attach(cam);
            // -autotest-panelonly: just the poster shots, then quit (a camera nudge is a 40 s run, not a whole playthrough)
            if (NOGame.HasArg("-autotest-panelonly"))
            {
                yield return new WaitForSecondsRealtime(1f);
                yield return PanelHero(cam);
                yield return PanelAgents(cam);
                Log("panel shots done");
                Application.Quit();
                yield break;
            }
            var poses = new (Vector3 pos, Vector3 look, string name)[]
            {
                (new Vector3(0f, 30f, -37f), new Vector3(0f, 6f, 0f), "overview"),
                (new Vector3(-6f, 2.2f, 14f), new Vector3(0f, 5f, 40f), "gate_north"),
                (new Vector3(12f, 15f, -12f), new Vector3(0f, 15f, 0f), "core"),
                (new Vector3(0f, 15.2f, -35f), new Vector3(0f, 12f, 0f), "deck_view"),
                (new Vector3(-30f, 9.8f, 30f), new Vector3(0f, 6f, 0f), "gallery_corner"),
                (new Vector3(0f, 45f, -30f), new Vector3(0f, 60f, 120f), "skyline"),
                (new Vector3(-8f, 10f, 4f), new Vector3(-10f, 22f, 40f), "facade_north"),
                (new Vector3(-31f, 9.8f, -30f), new Vector3(-37f, 18f, 30f), "facade_street"),
                (new Vector3(20f, 16f, -6f), new Vector3(-10f, 24f, 20f), "skybridge"),
                (new Vector3(12f, 2.4f, 29f), new Vector3(18f, 2f, 37.5f), "night_market"),
            };
            var authored = new System.Collections.Generic.List<(Vector3 pos, Vector3 look, string name)>();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.name.StartsWith("Beauty Pose ")) authored.Add((t.position, t.position + t.forward * 20f, t.name.Substring(12)));
            if (authored.Count > 0)
            {
                authored.Sort((a, b) => a.name == "overview" ? -1 : b.name == "overview" ? 1 : string.CompareOrdinal(a.name, b.name));
                poses = authored.ToArray();
            }
            Vector3 prevPos = poses[0].pos;
            Quaternion prevRot = Quaternion.LookRotation(poses[0].look - poses[0].pos);
            foreach (var p in poses)
            {
                // ~1s cinematic glide between shots
                Quaternion rot = Quaternion.LookRotation(p.look - p.pos);
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.SmoothStep(0f, 1f, t);
                    go.transform.position = Vector3.Lerp(prevPos, p.pos, k);
                    go.transform.rotation = Quaternion.Slerp(prevRot, rot, k);
                    yield return null;
                }
                go.transform.SetPositionAndRotation(p.pos, rot);
                yield return null;
                Capture("beauty_" + p.name);
                yield return new WaitForSecondsRealtime(1.4f);
                prevPos = p.pos;
                prevRot = rot;
            }
            // enemy lineup (AI frozen, idle animation playing)
            var game = NOGame.Instance;
            var lineup = new System.Collections.Generic.List<NOEnemy>();
            var kinds = new[] { EnemyKind.Walker, EnemyKind.Runner, EnemyKind.Bruiser, EnemyKind.Titan };
            for (int i = 0; i < kinds.Length; i++)
            {
                Vector3 b0 = NOGame.Instance.Arena.playerStart;
                Vector3 p = NOArena.IsCity ? new Vector3(b0.x - 6.5f + i * 4.2f + (i == 3 ? 1f : 0f), b0.y - 0.28f, b0.z - 3f) : new Vector3(-9f + i * 5f + (i == 3 ? 1.5f : 0f), 13.55f, -33f);
                var e = NOEnemy.Create(kinds[i], p, new[] { p, p + Vector3.back }, 1f);
                e.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                e.FinishSpawnPop();
                e.enabled = false;
                lineup.Add(e);
            }
            Vector3 bs = NOGame.Instance.Arena.playerStart;
            Vector3 lp = NOArena.IsCity ? new Vector3(bs.x + 0.5f, bs.y + 2.2f, bs.z + 4.2f) : new Vector3(-0.5f, 16.2f, -22.5f);
            Vector3 lk = NOArena.IsCity ? new Vector3(bs.x + 0.5f, bs.y + 0.9f, bs.z - 3f) : new Vector3(-0.5f, 15.2f, -33f);
            float tl = 0f;
            Vector3 fromP = go.transform.position;
            Quaternion fromR = go.transform.rotation;
            while (tl < 1f)
            {
                tl += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, tl);
                go.transform.position = Vector3.Lerp(fromP, lp, k);
                go.transform.rotation = Quaternion.Slerp(fromR, Quaternion.LookRotation(lk - lp), k);
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.4f);
            Capture("beauty_enemy_lineup");
            yield return new WaitForSecondsRealtime(2.5f);
            foreach (var e in lineup) if (e != null) Destroy(e.gameObject);
            lineup.Clear();
            // horde layer lineup: the instanced fodder + the new specials
            if (NOArena.IsCity)
            {
                var hk = new[] { EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Hound, EnemyKind.Bat, EnemyKind.Stalker, EnemyKind.Mech, EnemyKind.Sentry, EnemyKind.Drone, EnemyKind.Wraith };
                float[] gap = { 0f, 2.0f, 2.1f, 2.1f, 2.0f, 2.8f, 2.9f, 2.1f, 2.1f };
                float x = bs.x - 9f;
                for (int i = 0; i < hk.Length; i++)
                {
                    x += gap[i];
                    var p = new Vector3(x, bs.y - 0.28f, bs.z - 3f);
                    var e = NOEnemy.Create(hk[i], p, new[] { p, p + Vector3.back }, 1f);
                    e.transform.rotation = Quaternion.Euler(0f, i % 2 == 0 ? 20f : -20f, 0f);
                    e.FinishSpawnPop();
                    e.enabled = false;
                    lineup.Add(e);
                }
                go.transform.position = new Vector3(bs.x + 0.5f, bs.y + 3.4f, bs.z + 9.5f);
                go.transform.rotation = Quaternion.LookRotation(new Vector3(bs.x + 0.5f, bs.y + 0.5f, bs.z - 3f) - go.transform.position);
                yield return new WaitForSecondsRealtime(0.6f);
                Capture("beauty_horde_lineup");
                yield return new WaitForSecondsRealtime(1.5f);
                foreach (var e in lineup) if (e != null) Destroy(e.gameObject);
                if (NOGame.HasArg("-autotest-panel"))
                {
                    yield return PanelSquad(cam);
                    yield return PanelHero(cam);
                    yield return PanelAgents(cam);
                }
            }
            Destroy(go);
            if (canvas != null) canvas.enabled = true;
        }

        static float GroundY(float x, float z) =>
            Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out var hit, 30f, NOArena.FloorMask, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;

        // poster key art (-autotest-panel, run with -pixel 4): the five operatives on the market street with a pack of
        // infected up the street behind them, then the same standoff over their shoulders
        IEnumerator PanelSquad(Camera cam)
        {
            float fov = cam.fieldOfView;
            Vector3 eye = new Vector3(1.2f, 0f, 55.5f);
            eye.y = GroundY(eye.x, eye.z) + 0.95f;
            var squad = new System.Collections.Generic.List<GameObject>();
            (PlayerClass c, float x, float z)[] spots =
            {
                (PlayerClass.Samurai, -0.6f, 61.2f), (PlayerClass.Rifleman, -2.4f, 62.4f), (PlayerClass.Gunslinger, 1.2f, 62.2f),
                (PlayerClass.Sniper, -4f, 63.8f), (PlayerClass.Engineer, 2.8f, 63.6f),
            };
            foreach (var (c, x, z) in spots)
            {
                var b = NOClasses.SpawnBody(c, new Vector3(x, GroundY(x, z), z));
                if (b == null) continue;
                b.transform.rotation = Quaternion.LookRotation(Vector3.Scale(eye - b.transform.position, new Vector3(1f, 0f, 1f)));
                squad.Add(b);
            }
            var pack = new System.Collections.Generic.List<NOEnemy>();
            var kinds = new[] { EnemyKind.Walker, EnemyKind.Runner, EnemyKind.Bruiser, EnemyKind.Walker, EnemyKind.Titan, EnemyKind.Runner, EnemyKind.Walker, EnemyKind.Bruiser, EnemyKind.Walker, EnemyKind.Runner };
            for (int i = 0; i < kinds.Length; i++)
            {
                float x = -5f + (i % 5) * 2.4f + (i / 5) * 1.2f, z = 72f + (i / 5) * 4f + (i % 2) * 1.3f;
                var p = new Vector3(x, GroundY(x, z), z);
                var e = NOEnemy.Create(kinds[i], p, new[] { p, p + Vector3.back }, 1f);
                e.transform.rotation = Quaternion.LookRotation(Vector3.Scale(eye - p, new Vector3(1f, 0f, 1f)));
                e.FinishSpawnPop();
                e.enabled = false;
                pack.Add(e);
            }
            cam.fieldOfView = 48f;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(new Vector3(-1.2f, eye.y + 1.7f, 68f) - eye));
            yield return new WaitForSecondsRealtime(1.2f);
            Capture("panel_squad");
            yield return new WaitForSecondsRealtime(1.4f);
            foreach (var b in squad) b.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Vector3 back = new Vector3(-0.2f, 0f, 58f);
            back.y = GroundY(back.x, back.z) + 1.7f;
            cam.transform.SetPositionAndRotation(back, Quaternion.LookRotation(new Vector3(-0.8f, back.y + 0.4f, 76f) - back));
            yield return new WaitForSecondsRealtime(1.2f);
            Capture("panel_standoff");
            yield return new WaitForSecondsRealtime(1.4f);
            foreach (var e in pack) if (e != null) Destroy(e.gameObject);
            foreach (var b in squad) Destroy(b);
            cam.fieldOfView = fov;
        }

        // an operative body frozen in one frame of a controller state (poster shots)
        static GameObject Posed(PlayerClass c, Vector3 p, float yaw, string state, float time, float speed = 0f)
        {
            p.y = GroundY(p.x, p.z);
            var b = NOClasses.SpawnBody(c, p, true);
            if (b == null) return null;
            b.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var a = b.GetComponent<Animator>();
            a.SetFloat("Speed", speed);
            a.Play(state, 0, time);
            a.Update(0f);
            a.speed = 0f;
            return b;
        }

        // poster key art (-autotest-panelonly in a portrait window, see docs/panel_a0/build_panel.py): a samurai's dash
        // up the market street, frozen mid-slash with the trail of hue-shifted copies the third-person view draws
        // behind a dashing body, the squad firing past him and the pack coming on. Framed low from behind so the
        // street's signs tower over them and the wet road in front of the camera is left for the title.
        // The staging can be nudged per run:
        // -look hpx=..,hpz=..,hx=..,hy=..,hz=..,hlx=..,hly=..,htilt=..,hfov=..,hpose=..,hyaw=..,hgap=..,hlag=..,hsq=..,htx=..
        IEnumerator PanelHero(Camera cam)
        {
            float fov = cam.fieldOfView;
            // the swing's follow-through, turned half right: from straight behind his own back hides the blade
            float gap = NOLook.Get("hgap", 0.3f), spread = NOLook.Get("hsq", 0.65f), pose = NOLook.Get("hpose", 0.47f), facing = NOLook.Get("hyaw", 55f);
            // on the street's centre line, between two of its lane dashes: his legs cover the dash ahead, and the one
            // behind stays under the camera (in front of it, it filled the title area)
            Vector3 hero = new Vector3(0.05f + NOLook.Get("hpx", 0f), 0f, 61.5f + NOLook.Get("hpz", 0f));
            hero.y = GroundY(hero.x, hero.z);
            var made = new List<GameObject>();
            void Keep(GameObject g) { if (g != null) made.Add(g); }
            Keep(Posed(PlayerClass.Samurai, hero, facing, "Melee", pose));
            // the dash came in from the left: three echoes of the same swing, each a step back along the run and a
            // moment earlier, tucked behind the one before so they read as one trail (standing apart, each in a pose
            // of its own, they read as strangers holding bats)
            for (int i = 1; i <= 3; i++)
            {
                var g = Posed(PlayerClass.Samurai, hero + new Vector3(-gap * i, 0f, 0.2f * i), facing, "Melee", pose - i * NOLook.Get("hlag", 0.03f));
                if (g == null) continue;
                // flat signal-colour silhouettes in the order the in-game trail ages (cyan, violet, pink), dimmer with
                // age (additive copies all snapped to the same teal-white); black albedo so the street lights do not
                // paint patches on them
                Color[] hues = { new Color(0.02f, 0.85f, 0.91f), new Color(0.54f, 0.35f, 0.84f), new Color(1f, 0.16f, 0.43f) };
                var mat = new Material(NOMaterials.Emissive(hues[i - 1], 1.15f - i * 0.14f)) { color = Color.black };
                foreach (var r in g.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                made.Add(g);
            }
            // the squad, each mid-shot, and a line of fire from every muzzle into the pack
            (PlayerClass c, Vector3 off, float yaw)[] squad =
            {
                (PlayerClass.Gunslinger, new Vector3(2.7f, 0f, 1.4f), -4f), (PlayerClass.Rifleman, new Vector3(-3.3f, 0f, 2.4f), 5f),
                (PlayerClass.Sniper, new Vector3(4.6f, 0f, -0.6f), -8f), (PlayerClass.Engineer, new Vector3(-5f, 0f, 0.4f), 9f),
            };
            foreach (var (c, off, yaw) in squad)
            {
                // a portrait frame is narrow: the squad stands closer in than it would in play
                var b = Posed(c, hero + new Vector3(off.x * spread, 0f, off.z), yaw, "Shoot", 0.18f);
                if (b == null) continue;
                made.Add(b);
                Color col = NOClasses.Get(c).color;
                Vector3 from = b.transform.position + Vector3.up * 1.35f + b.transform.forward * 0.9f + b.transform.right * 0.15f;
                Vector3 to = from + b.transform.forward * 22f + Vector3.up * UnityEngine.Random.Range(-0.3f, 0.2f);
                NOFx.Instance.Tracer(from, to, col, 0.07f, 4f);
                NOFx.Instance.FlashLight(from, col, 3.5f, 7f, 4f);
            }
            // the slash: a red crescent in front of the blade
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(-75f, 70f, i / 8f) * Mathf.Deg2Rad;
                Vector3 pt = hero + Quaternion.Euler(0f, facing - 6f, 0f) * new Vector3(Mathf.Sin(a) * 1.7f, 1.25f + 0.35f * Mathf.Sin(a), Mathf.Cos(a) * 1.7f + 0.2f);
                if (i > 0)
                {
                    NOFx.Instance.Tracer(prev, pt, new Color(1f, 0.16f, 0.22f), 0.2f, 4f);
                    NOFx.Instance.Tracer(prev, pt, new Color(1f, 0.85f, 0.8f), 0.06f, 4f);
                }
                prev = pt;
            }
            var pack = new List<NOEnemy>();
            var kinds = new[]
            {
                EnemyKind.Runner, EnemyKind.Walker, EnemyKind.Walker, EnemyKind.Bruiser, EnemyKind.Runner, EnemyKind.Walker, EnemyKind.Walker,
                EnemyKind.Bruiser, EnemyKind.Titan, EnemyKind.Walker, EnemyKind.Runner, EnemyKind.Walker, EnemyKind.Walker, EnemyKind.Runner,
            };
            for (int i = 0; i < kinds.Length; i++)
            {
                float x = hero.x - 5.4f + (i % 7) * 1.8f + (i / 7) * 0.9f, z = hero.z + 2.7f + (i / 7) * 5f + ((i * 5) % 7) * 0.5f;
                if (kinds[i] == EnemyKind.Titan) { x = hero.x + NOLook.Get("htx", 2.2f); z = hero.z + 15f; }   // clear of the samurai's back
                var p = new Vector3(x, GroundY(x, z), z);
                var e = NOEnemy.Create(kinds[i], p, new[] { p, p + Vector3.back }, 1f);
                e.transform.rotation = Quaternion.LookRotation(Vector3.Scale(hero - p, new Vector3(1f, 0f, 1f)));
                e.FinishSpawnPop();
                e.enabled = false;
                pack.Add(e);
            }
            cam.fieldOfView = NOLook.Get("hfov", 70f);
            Vector3 eye = hero + new Vector3(0.3f + NOLook.Get("hx", 0f), 0.5f + NOLook.Get("hy", 0f), -3.1f + NOLook.Get("hz", 0f));
            Vector3 look = hero + new Vector3(-0.3f + NOLook.Get("hlx", 0f), 1.83f + NOLook.Get("hly", 0f), 7f);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye) * Quaternion.Euler(0f, 0f, NOLook.Get("htilt", 9f)));
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("panel_hero");
            yield return new WaitForSecondsRealtime(1.4f);
            foreach (var e in pack) if (e != null) Destroy(e.gameObject);
            foreach (var b in made) Destroy(b);
            cam.fieldOfView = fov;
        }

        // poster portraits (-autotest-panel): each operative alone, far above the city, in front of a flat backdrop in
        // the class colour with a white key light and a class-colour rim light
        IEnumerator PanelAgents(Camera cam)
        {
            float fov = cam.fieldOfView;
            cam.fieldOfView = 30f;
            Vector3 at = new Vector3(0f, 300f, 0f);
            Light Lamp(Vector3 off, float intensity)
            {
                var l = new GameObject("Portrait Light").AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 9f;
                l.intensity = intensity;
                l.shadows = LightShadows.None;
                l.transform.position = at + off;
                return l;
            }
            var key = Lamp(new Vector3(-1.7f, 2.5f, 2.3f), 3.2f);
            // cool key: under a warm one dark suits snapped to the palette's browns in patches
            key.color = new Color(0.86f, 0.9f, 1f);
            var rim = Lamp(new Vector3(1.6f, 2f, -1.2f), 5f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(wall.GetComponent<Collider>());
            wall.transform.SetPositionAndRotation(at + new Vector3(0f, 1.2f, -2.4f), Quaternion.Euler(0f, 180f, 0f));
            wall.transform.localScale = new Vector3(14f, 9f, 1f);
            Vector3 eye = at + new Vector3(0.3f, 1.3f, 2.75f);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at + new Vector3(0f, 1.22f, 0f) - eye));
            foreach (var def in NOClasses.All)
            {
                var body = NOClasses.SpawnBody(def.id, at, true);
                if (body == null) continue;
                body.transform.rotation = Quaternion.Euler(0f, 24f, 0f);
                var a = body.GetComponent<Animator>();
                a.Play(def.id == PlayerClass.Samurai ? "Melee" : "Shoot", 0, def.id == PlayerClass.Samurai ? 0.3f : 0.18f);
                a.Update(0f);
                a.speed = 0f;
                rim.color = def.color;
                wall.GetComponent<Renderer>().sharedMaterial = NOMaterials.Emissive(def.color * 0.45f, 1f);
                yield return new WaitForSecondsRealtime(0.5f);
                Capture("panel_agent_" + (int)def.id);
                yield return new WaitForSecondsRealtime(1.2f);
                Destroy(body);
            }
            Destroy(key.gameObject);
            Destroy(rim.gameObject);
            Destroy(wall);
            cam.fieldOfView = fov;
        }

        // the same firing range every build, so hit feel can be compared clip to clip: on the open south avenue five
        // walkers rise 14 m out and charge, and the bot's normal aim/fire loop cuts them down (muzzle, impacts, hit
        // flash, damage numbers, deaths). Runs inside the Ready countdown, which is paused and handed back after.
        bool showcase;

        IEnumerator GunShowcase()
        {
            var game = NOGame.Instance;
            var p = game.Player;
            float readyLeft = game.StateTimer;
            Vector3 homePos = p.transform.position, homeFwd = p.transform.forward;
            if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(0f, 0f, -40f), out var stand, 4f, UnityEngine.AI.NavMesh.AllAreas)) yield break;
            p.Teleport(stand.position, Vector3.back);
            showcase = true;
            // a pack that survives long enough to close in: tougher walkers plus two runners, 22-26 m out
            var pack = new List<NOEnemy>();
            for (int i = 0; i < 8; i++)
            {
                Vector3 want = stand.position + new Vector3((i % 4 - 1.5f) * 3f, 0f, -22f - (i / 4) * 4f);
                if (UnityEngine.AI.NavMesh.SamplePosition(want, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas))
                    pack.Add(game.SpawnAt(i % 4 == 1 ? EnemyKind.Runner : EnemyKind.Walker, hit.position, 2.5f, EnemyAffix.None));
            }
            Log($"Showcase: {pack.Count} enemies at {stand.position}");
            StartCoroutine(Clip("showcase_gun"));
            float t = 0f;
            while (t < 5f)
            {
                game.DebugHoldReady(readyLeft);   // frozen, not 999: the HUD countdown is in the clip
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            int killed = pack.Count(e => e == null || e.IsDead);
            Log($"Showcase: {killed}/{pack.Count} down in 5 s");
            foreach (var e in pack) if (e != null && !e.IsDead) e.TakeDamage(99999f, e.AimPoint, Vector3.up, true, false);
            showcase = false;
            target = null;
            p.Teleport(homePos, homeFwd);
            game.DebugHoldReady(readyLeft);
        }

        IEnumerator FixedShot(Vector3 pos, Vector3 look, string name)
        {
            // a Capture() made by the caller this frame is grabbed at the end of it: never show it this camera
            yield return null;
            while (perkSequence) yield return null;
            // keep a line of sight: a pose 9 m back from a street lift sat inside a building and saw only the sky
            Vector3 toCam = pos - look;
            if (Physics.Raycast(look, toCam.normalized, out var block, toCam.magnitude, NOArena.FloorMask, QueryTriggerInteraction.Ignore))
                pos = block.point - toCam.normalized * 0.4f;
            // every screen-space canvas, not just the first one found: mid-run the HUD was often not that one and
            // stayed over the fixed shots
            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(cv => cv.enabled && cv.renderMode != RenderMode.WorldSpace).ToArray();
            var go = new GameObject("Shot Cam");
            var cam = go.AddComponent<Camera>();
            cam.depth = 60;
            cam.fieldOfView = 55f;
            cam.farClipPlane = 600f;
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
            cam.allowHDR = true;
            go.AddComponent<NOPostFx>();
            NOPixel.Attach(cam);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(look - pos);
            foreach (var cv in canvases) cv.enabled = false;
            // glide in for ~1s, then hold so the shot can actually be watched
            Vector3 endPos = pos;
            Vector3 startPos = pos + (pos - look).normalized * 3f + Vector3.up * 1f;
            float gt = 0f;
            while (gt < 1.2f)
            {
                gt += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, gt / 1.2f);
                go.transform.position = Vector3.Lerp(startPos, endPos, k);
                go.transform.rotation = Quaternion.LookRotation(look - go.transform.position);
                yield return null;
            }
            // a level-up during the glide runs the perk / chest captures: give them their canvases back, wait them out
            if (perkSequence)
            {
                foreach (var cv in canvases) if (cv != null) cv.enabled = true;
                while (perkSequence) yield return null;
                foreach (var cv in canvases) if (cv != null) cv.enabled = false;
            }
            Capture(name);
            yield return new WaitForSecondsRealtime(2.2f);
            foreach (var cv in canvases) if (cv != null) cv.enabled = true;
            Destroy(go);
        }

        IEnumerator TurretShot(NOTurretPad pad)
        {
            yield return new WaitForSecondsRealtime(2f);
            if (pad == null) yield break;
            Vector3 p = pad.transform.position;
            Vector3 outDir = new Vector3(p.x, 0f, p.z).normalized;
            yield return FixedShot(p + outDir * 4.5f + Vector3.up * 2.2f + Vector3.Cross(Vector3.up, outDir) * 2f, p + Vector3.up * 1.2f, "turret_closeup");
        }

        IEnumerator EnemyShot()
        {
            var game = NOGame.Instance;
            while (game.WaveIndex < 1 || game.Alive.Count < 6) yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSecondsRealtime(3f);
            NOEnemy e = null;
            foreach (var a in game.Alive) if (a != null && !a.IsDead && a.transform.position.y < 1f) { e = a; break; }
            if (e == null) yield break;
            Vector3 fwd = e.transform.forward;
            yield return FixedShot(e.transform.position + fwd * 6.5f + Vector3.up * 1.8f + e.transform.right * 2f, e.transform.position + Vector3.up * 1.2f, "enemy_closeup");
            PrimitiveCensus();
            // railgun scope check
            var w = game.Player.Weapons;
            w.Unlock(2);
            bot.aim = true;
            scopeTest = true;
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("ui_scope");
            yield return new WaitForSecondsRealtime(2f);
            scopeTest = false;
            bot.weaponSlot = 0;
        }

        // first-person gun: hip, ADS and the reload choreography
        IEnumerator ViewmodelShots()
        {
            var w = NOGame.Instance.Player.Weapons;
            yield return new WaitForSecondsRealtime(1.2f);
            Capture("vm_hip");
            scopeTest = true;
            yield return new WaitForSecondsRealtime(1f);
            Capture("vm_ads");
            scopeTest = false;
            yield return new WaitForSecondsRealtime(0.8f);
            if (!w.DebugReload()) yield break;
            foreach (var f in new[] { 0.12f, 0.3f, 0.45f, 0.62f, 0.74f, 0.88f })
            {
                while (w.Reloading && w.ReloadProgress < f) yield return null;
                Capture("vm_reload_" + Mathf.RoundToInt(f * 100));
                yield return null;
            }
            while (w.Reloading) yield return null;
            for (int i = 0; i < 2; i++) w.UpgradeWeapon();
            yield return new WaitForSecondsRealtime(0.6f);
            Capture("vm_tier3");
            for (int i = 0; i < 4; i++) w.UpgradeWeapon();
            yield return new WaitForSecondsRealtime(0.6f);
            Capture("vm_max");
        }

        // breakable props: frame one, shoot it, capture the loot spill
        IEnumerator PropShots()
        {
            var game = NOGame.Instance;
            yield return new WaitForSecondsRealtime(0.5f);
            NOLootProp best = null;
            float bd = 1e9f;
            foreach (var pr in NOLootProp.All)
            {
                if (pr == null || !pr.name.Contains("Vending")) continue;
                float d = (pr.transform.position - game.Player.transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = pr; }
            }
            Log($"props: live={NOLootProp.All.Count} nearest vending={(best != null ? best.transform.position + " box=" + best.GetComponent<BoxCollider>().size : "none")}");
            if (best == null) yield break;
            Vector3 p = best.transform.position, f = best.transform.forward;
            yield return FixedShot(p + f * 3.2f + Vector3.up * 1.6f + best.transform.right * 1.2f, p + Vector3.up * 0.9f, "prop_vending");
            best.Hit(999f, -f);
            yield return FixedShot(p + f * 3.6f + Vector3.up * 1.8f + best.transform.right * 1.4f, p + Vector3.up * 0.5f, "prop_broken");
            NOPickup.Spawn(game.Player.transform.position + game.Player.transform.forward * 3f + Vector3.up, PickupKind.Magnet, 1);
            yield return FixedShot(game.Player.transform.position + game.Player.transform.forward * 5.5f + Vector3.up * 1.6f, game.Player.transform.position + game.Player.transform.forward * 3f + Vector3.up * 0.6f, "magnet_drop");
        }

        // altars: frame both kinds, trigger them, log the outcome
        IEnumerator AltarShots()
        {
            var game = NOGame.Instance;
            while (game.State != GameState.Wave) yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForSecondsRealtime(2f);
            var al = NOAltars.Instance;
            if (al == null) { Log("altars: none"); yield break; }
            foreach (var kind in new[] { NOAltars.Kind.Challenge, NOAltars.Kind.Greed })
            {
                if (!al.DebugFind(kind, out var p, out var f)) { Log("altars: no " + kind); continue; }
                yield return FixedShot(p + new Vector3(5f, 3f, 5f), p + Vector3.up * 1.8f, "altar_" + kind.ToString().ToLower());
                int before = game.Alive.Count;
                al.DebugActivate(kind);
                yield return new WaitForSecondsRealtime(1.5f);
                Capture("altar_" + kind.ToString().ToLower() + "_on");
                Log($"altars: {kind} activated alive {before}->{game.Alive.Count} lootMult={NOAltars.LootMult:0.0} activeChallenges={al.ActiveChallenges}");
            }
        }

        // co-op client: walk up to a replicated chest, hold [E], expect the host to take credits and send a prize
        IEnumerator ClientChestTest()
        {
            var game = NOGame.Instance;
            while (game.State != GameState.Ready || NOExploration.Instance == null || NOExploration.Instance.OpenCaches == 0) yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSecondsRealtime(1f);
            if (!NOExploration.Instance.DebugFirstChest(out var cp)) yield break;
            int chestsBefore = NOExploration.Instance.OpenCaches, crBefore = game.Credits;
            game.Player.Teleport(cp + Vector3.right * 1.2f, Vector3.left);
            bot.holdInteract = true;
            bool reel = false;
            for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime) { reel |= NOChestRoll.Instance != null && NOChestRoll.Instance.Busy; yield return null; }
            bot.holdInteract = false;
            Net.NONetSession.Instance?.SendPing(game.Player.transform.position, (byte)NOPing.Kind.Loot);
            Log($"client chest: chests {chestsBefore}->{NOExploration.Instance.OpenCaches} credits {crBefore}->{game.Credits} reel={reel} perks={NOPerks.Owned.Count}");
        }

        // solo level-up flow: the picker must open by itself, freeze the world, and resume after a pick
        IEnumerator FreezeTest()
        {
            var game = NOGame.Instance;
            int checks = 0;
            while (checks < 3)
            {
                yield return null;
                if (!NOUI.Instance.PerkOpen) continue;
                yield return new WaitForSecondsRealtime(0.6f);
                float frozen = Time.timeScale;
                NOUI.Instance.PickFirstPerk();
                yield return new WaitForSecondsRealtime(0.3f);
                Log($"freeze: open timeScale={frozen:F2} after pick timeScale={Time.timeScale:F2} perkOpen={NOUI.Instance.PerkOpen}");
                checks++;
            }
        }

        static int CountItems() { int n = 0; foreach (var kv in NOPerks.Owned) if (kv.Value.def.cat == PerkCat.Item) n++; return n; }

        // field economy: walk to the black market, buy the level-up chip, check the wallet and the banked level-up
        // deterministic horde benchmark: player parked at the start, god mode, fodder held at fixed counts
        // art audit: every auto skill at MAX around the player, a pack of fodder, the loot on the floor
        IEnumerator VisualAudit()
        {
            var game = NOGame.Instance;
            var p = game.Player;
            benching = true;
            NOInput.Bot = bot;
            game.DebugHoldReady();
            foreach (var id in NOPassives.Ids)
                for (int i = 0; i < NOPassives.MaxLevel; i++) NOPassives.Instance.Add(id);
            Vector3 fwd = p.transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 c = p.transform.position;
            // floor loot in a row in front of the player
            var kinds = new[] { PickupKind.Exp, PickupKind.Credits, PickupKind.Health, PickupKind.Grenade, PickupKind.Magnet };
            for (int i = 0; i < kinds.Length; i++)
                NOPickup.Spawn(c + fwd * 3.2f + p.transform.right * (i - 2) * 0.9f + Vector3.up * 0.6f, kinds[i], kinds[i] == PickupKind.Exp ? 40 : 30);
            yield return new WaitForSecondsRealtime(1.2f);
            Capture("visual_loot_fp");
            if (NOFlowField.Snap(c + fwd * 14f + Vector3.up, out var spot)) game.SpawnPackAt(EnemyKind.Husk, 14, 3f, spot);
            if (NOFlowField.Snap(c + fwd * 12f + p.transform.right * 6f + Vector3.up, out var spot2)) game.SpawnPackAt(EnemyKind.Spider, 8, 3f, spot2);
            for (float t = 0f; t < 4f; t += Time.unscaledDeltaTime) { game.DebugHoldReady(); yield return null; }
            // the loot row's XP levels the player up, which runs the perk / chest capture: let its overlays clear
            while (perkSequence) { game.DebugHoldReady(); yield return null; }
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime) { game.DebugHoldReady(); yield return null; }
            Capture("visual_skills_fp");
            yield return FixedShot(c - fwd * 5.5f + Vector3.up * 3.4f, c + fwd * 2f + Vector3.up * 0.5f, "visual_skills_3p");
            yield return FixedShot(c + p.transform.right * 3.5f + Vector3.up * 1.6f + fwd * 1.5f, c + fwd * 3f + Vector3.up * 0.4f, "visual_loot_3p");
            // world props: one of each loot kind, a supply chest, the merchant booth
            var seen = new System.Collections.Generic.HashSet<NOLootProp.Kind>();
            foreach (var lp in NOLootProp.All.ToArray())
            {
                if (lp == null || !seen.Add(lp.PropKind)) continue;
                Vector3 lpos = lp.transform.position;
                yield return FixedShot(lpos + lp.transform.forward * 2.6f + Vector3.up * 1.6f + lp.transform.right * 0.8f, lpos + Vector3.up * 0.6f, "visual_prop_" + lp.PropKind);
                if (seen.Count >= 4) break;
            }
            var cache = GameObject.Find("Supply Cache");
            if (cache != null) yield return FixedShot(cache.transform.position + new Vector3(2.4f, 1.8f, 2.4f), cache.transform.position + Vector3.up * 0.5f, "visual_chest");
            if (NOMerchant.Instance != null && NOMerchant.Instance.SlotCount > 0)
            {
                Vector3 mp = NOMerchant.Instance.DebugSlotPos(0);
                yield return FixedShot(mp + new Vector3(1.5f, 2.2f, -5.5f), mp + new Vector3(1.5f, 1.2f, 1.5f), "visual_merchant");
            }
            benching = false;
        }

        // movement feel: sprint, slide, roll-jump landing and the class dash, captured mid-motion
        IEnumerator MoveShots()
        {
            var game = NOGame.Instance;
            benching = true;   // keep DriveBot off the controls
            NOInput.Bot = bot;
            game.DebugHoldReady();
            bot.move = new Vector2(0f, 1f);
            bot.sprint = true;
            yield return new WaitForSecondsRealtime(1.3f);
            Capture("move_sprint");
            bot.roll = true;
            yield return new WaitForSecondsRealtime(0.18f);
            Capture("move_slide");
            yield return new WaitForSecondsRealtime(0.15f);
            bot.jump = true;   // roll-jump
            yield return new WaitForSecondsRealtime(0.25f);
            Capture("move_rolljump");
            float until = Time.realtimeSinceStartup + 2f;
            while (!game.Player.Airborne && Time.realtimeSinceStartup < until) yield return null;
            while (game.Player.Airborne && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(0.06f);
            Capture("move_land");
            // the landing ring lives ~0.35 s: a second frame shows whether its glow still covers the view
            yield return new WaitForSecondsRealtime(0.2f);
            Capture("move_land_late");
            game.DebugHoldReady();
            yield return new WaitForSecondsRealtime(0.6f);
            bot.ability = true;   // samurai gale slash / gunslinger bullet dance
            yield return new WaitForSecondsRealtime(0.09f);
            Capture("move_dash");
            yield return new WaitForSecondsRealtime(0.6f);
            bot.move = Vector2.zero;
            bot.sprint = false;
            benching = false;
        }

        // art audit: live renderers still drawn with Unity primitive meshes, grouped by root/object, ranked by surface area
        void PrimitiveCensus()
        {
            var rows = new System.Collections.Generic.Dictionary<string, Vector2>();
            int total = 0;
            foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var m = mf.sharedMesh;
                if (m == null) continue;
                string n = m.name;
                if (n != "Cube" && n != "Cylinder" && n != "Sphere" && n != "Capsule" && n != "Quad" && n != "Plane") continue;
                var r = mf.GetComponent<Renderer>();
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                total++;
                var s3 = r.bounds.size;
                string key = mf.transform.root.name + "/" + mf.name + "(" + n + ")";
                rows.TryGetValue(key, out var v);
                rows[key] = new Vector2(v.x + 1f, v.y + 2f * (s3.x * s3.y + s3.y * s3.z + s3.x * s3.z));
            }
            var list = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, Vector2>>(rows);
            list.Sort((a, b) => b.Value.y.CompareTo(a.Value.y));
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < list.Count && i < 60; i++) sb.Append($"\n    {list[i].Value.y,8:F0} m2 x{list[i].Value.x,-4:F0} {list[i].Key}");
            Log($"primitive census live={total}{sb}");
        }

        bool benching;
        float nextBotSkill = 30f, nextBotAbility = 40f;
        float nextVacuum, nextHitchLog;

        IEnumerator HordeBench()
        {
            benching = true;
            var game = NOGame.Instance;
            var p = game.Player;
            NOInput.Bot = bot;
            bot.move = Vector2.zero; bot.fire = false; bot.look = Vector2.zero;
            {
                // scene census: what the base SetPass count is made of
                var rs = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
                var mats = new System.Collections.Generic.HashSet<Material>();
                var shaders = new System.Collections.Generic.Dictionary<string, int>();
                int on = 0, lights = 0, shadowCasters = 0;
                foreach (var r in rs)
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    on++;
                    if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) shadowCasters++;
                    foreach (var m in r.sharedMaterials)
                        if (m != null && mats.Add(m)) { string sn = m.shader != null ? m.shader.name : "?"; shaders[sn] = shaders.TryGetValue(sn, out int c) ? c + 1 : 1; }
                }
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.gameObject.activeInHierarchy) lights++;
                var sb = new System.Text.StringBuilder();
                foreach (var kv in shaders) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
                Log($"census renderers={on} shadowCasters={shadowCasters} uniqueMaterials={mats.Count} lights={lights} |{sb}");
                var cs = new System.Text.StringBuilder("census cameras:");
                foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                    cs.Append($" [{c.name} on={c.enabled && c.gameObject.activeInHierarchy} mask={c.cullingMask} far={c.farClipPlane:0} depthTex={c.depthTextureMode} rt={(c.targetTexture != null)}]");
                foreach (var rp in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                    cs.Append($" [probe {rp.name} mode={rp.mode} refresh={rp.refreshMode} on={rp.enabled}]");
                Log(cs.ToString());
                int pixelLit = 0;
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.renderMode != LightRenderMode.ForceVertex && l.type != LightType.Directional) pixelLit++;
                Log($"census pixel-capable point/spot lights={pixelLit}");
            }
            int[] counts = { 0, 100, 200, 300, 450, 600 };
            var kinds = new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Bat, EnemyKind.Hound };
            var rng = new System.Random(7);
            foreach (int target in counts)
            {
                float until = Time.realtimeSinceStartup + 25f;
                while (game.FodderAlive < target && Time.realtimeSinceStartup < until)
                {
                    game.DebugHoldReady();
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    Vector3 c = p.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (12f + (float)rng.NextDouble() * 14f);
                    if (NOFlowField.Snap(c + Vector3.up, out var spot) && Mathf.Abs(spot.y - p.transform.position.y) < 3f)
                        game.SpawnPackAt(kinds[rng.Next(kinds.Length)], Mathf.Min(12, target - game.FodderAlive), 1f, spot);
                    yield return null;
                }
                // settle, then measure
                float t = 0f; int frames = 0; float frameMs = 0f, gpu = 0f, main = 0f, rt = 0f, setp = 0f, draws = 0f, en = 0f, hr = 0f;
                while (t < 7f)
                {
                    game.DebugHoldReady();
                    float dt = Time.unscaledDeltaTime;
                    t += dt;
                    if (t > 2f)
                    {
                        frames++; frameMs += dt * 1000f; gpu += NOPerf.Gpu; main += NOPerf.CpuMain; rt += NOPerf.CpuRender; setp += NOPerf.SetPass; draws += NOHordeRenderer.DrawCalls; en += NOPerf.Enemy; hr += NOPerf.Render;
                    }
                    yield return null;
                }
                float k = 1f / Mathf.Max(1, frames);
                Log($"bench fodder={game.FodderAlive} alive={game.Alive.Count} fps={1000f / (frameMs * k):F0} frame={frameMs * k:F1} gpu={gpu * k:F1} main={main * k:F1} rt={rt * k:F1} setpass={setp * k:F0} hordeDraws={draws * k:F0} enemyMs={en * k:F2} hordeMs={hr * k:F2} radarMs={NOPerf.Ui:F2} |{NOPerf.MarkerReport()}");
            }
            foreach (var e in game.Alive.ToArray()) e.Kill(false);
            benching = false;
        }

        IEnumerator MerchantTest()
        {
            var game = NOGame.Instance;
            while (game.State != GameState.Ready || NOMerchant.Instance == null || NOMerchant.Instance.SlotCount == 0) yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSecondsRealtime(1f);
            var m = NOMerchant.Instance;
            int chip = -1;
            for (int i = 0; i < m.SlotCount; i++) { Log("merchant slot " + i + ": " + m.DebugSlot(i)); if (m.DebugSlot(i).StartsWith("LevelChip")) chip = i; }
            if (chip < 0) yield break;
            int cr = game.Credits, pend = game.PendingLevelUps;
            Vector3 mc = m.DebugSlotPos(chip);
            // the UI tour (pause / settings / perk screens) runs concurrently: wait for a clear screen first
            float until = Time.realtimeSinceStartup + 25f;
            while ((game.Paused || NOUI.Instance.PerkOpen) && Time.realtimeSinceStartup < until) yield return new WaitForSecondsRealtime(0.25f);
            game.Player.Teleport(m.DebugSlotPos(chip) + Vector3.back * 2.6f, Vector3.forward);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return FixedShot(mc + new Vector3(-1.2f, 2.2f, -4.6f), mc + new Vector3(-1.2f, 1.5f, 1f), "merchant");
            game.Player.Teleport(m.DebugSlotPos(chip) + Vector3.back * 0.6f, Vector3.forward);
            bot.holdInteract = true;
            yield return new WaitForSecondsRealtime(1.2f);
            bot.holdInteract = false;
            Log($"merchant: credits {cr}->{game.Credits} pendingLevelUps {pend}->{game.PendingLevelUps} {m.DebugSlot(chip)}");
        }

        // grav-lift check: stand on a ring-road lift, capture the arc and verify the player lands on the roof
        IEnumerator LiftShots()
        {
            var game = NOGame.Instance;
            NOJumpPad pad = null;
            foreach (var jp in FindObjectsByType<NOJumpPad>(FindObjectsInactive.Exclude))
                if (jp.transform.parent != null && jp.transform.parent.name.StartsWith("Grav Lift Ring")) { pad = jp; break; }
            if (pad == null) { Log("lift: none found"); yield break; }
            Vector3 p = pad.transform.position;
            Vector3 dir = pad.target - p; dir.y = 0f;
            yield return FixedShot(p - dir.normalized * 9f + Vector3.up * 3.5f + Vector3.Cross(Vector3.up, dir.normalized) * 4f, p + Vector3.up * 3f, "lift_pad");
            bool wasOnDais = botOnDais;
            botOnDais = true;   // keep the wave-start dais warp from interrupting the flight
            game.Player.Teleport(p + Vector3.down * 0.6f, dir.normalized);
            yield return new WaitForSeconds(0.55f);
            Capture("lift_air");
            float peak = 0f;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime) { peak = Mathf.Max(peak, game.Player.transform.position.y); yield return null; }
            Log($"lift: from {p} target {pad.target} landed {game.Player.transform.position} peak {peak:F1}");
            Capture("lift_landed");
            yield return null;
            botOnDais = wasOnDais;
        }

        // -view 3: the over-the-shoulder fight, a slide with its afterimages, the class skill, and the switch back to
        // first person (after HandsAndGrenadeShots has finished with its fixed cameras)
        IEnumerator ThirdPersonShots()
        {
            var game = NOGame.Instance;
            while (game.State != GameState.Wave || game.Alive.Count < 4) yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForSecondsRealtime(16f);
            Capture("tps_combat");
            yield return new WaitForSecondsRealtime(0.6f);
            bot.roll = true;
            yield return new WaitForSecondsRealtime(0.28f);
            Capture("tps_slide");
            yield return new WaitForSecondsRealtime(1.6f);
            bot.ability = true;
            yield return new WaitForSecondsRealtime(0.7f);
            Capture("tps_skill");
            yield return new WaitForSecondsRealtime(0.8f);
            game.Player.SetThirdPerson(false);
            yield return new WaitForSecondsRealtime(0.8f);
            Capture("tps_to_first");
            game.Player.SetThirdPerson(true);
        }

        IEnumerator HandsAndGrenadeShots()
        {
            var game = NOGame.Instance;
            while (game.State != GameState.Wave || game.Alive.Count < 4) yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForSecondsRealtime(2.5f);
            Capture("threat_markers");
            yield return null;
            // loot readability shot
            float oldMagnet = NOPickup.MagnetRadius;
            NOPickup.MagnetRadius = 0f;
            var pp = game.Player.transform.position + game.Player.transform.forward * 3.5f;
            NOPickup.Spawn(pp + Vector3.right * 0.8f + Vector3.up, PickupKind.Credits, 14);
            NOPickup.Spawn(pp - Vector3.right * 0.8f + Vector3.up, PickupKind.Exp, 10);
            NOPickup.Spawn(pp + Vector3.forward * 1.2f + Vector3.up, PickupKind.Health, 25);
            game.Player.Weapons.SetVisible(true);
            yield return new WaitForSecondsRealtime(1.2f);
            var camT = game.Player.Cam.transform;
            yield return FixedShot(pp + Vector3.up * 1.4f - game.Player.transform.forward * 2.2f, pp + Vector3.up * 0.4f, "loot_drops");
            NOPickup.MagnetRadius = oldMagnet;
            game.turretKits[1]++;
            game.Player.DebugEnterBuild(1);
            yield return new WaitForSecondsRealtime(0.8f);
            Capture("build_hologram");
            yield return null;
            game.Player.ExitBuild();
            var w = game.Player.Weapons;
            w.DebugHands(true);
            yield return new WaitForSecondsRealtime(0.8f);
            Capture("hands");
            yield return null;
            yield return null;
            w.DebugGrenade(true);
            yield return new WaitForSecondsRealtime(0.6f);
            w.DebugGrenade(true);
            Capture("grenade_arc");
            yield return new WaitForSecondsRealtime(0.4f);
            w.DebugGrenade(false);
            w.DebugHands(false);
        }

        IEnumerator VacuumShot()
        {
            var game = NOGame.Instance;
            while (game.State != GameState.Cleared) yield return new WaitForSecondsRealtime(0.1f);
            yield return new WaitForSecondsRealtime(0.6f);
            Capture("wave_clear_vacuum");
        }

        IEnumerator GateShot()
        {
            var game = NOGame.Instance;
            while (game.State != GameState.Wave) yield return new WaitForSecondsRealtime(0.2f);
            yield return new WaitForSecondsRealtime(1.6f);
            Vector3 gp = game.Arena.GatePosition(Gate.North);
            yield return FixedShot(new Vector3(-5f, 3.2f, gp.z - 22f), new Vector3(0f, 5f, gp.z + 2f), "gate_opening");
            if (Net.NONetSession.IsHost) StartCoroutine(TeammateShot());
        }

        // host: once a teammate has settled into the fight, frame them from the front
        IEnumerator TeammateShot()
        {
            var game = NOGame.Instance;
            float waited = 0f;
            while (waited < 90f)
            {
                var mate = Net.NONetSession.Instance != null ? Net.NONetSession.Instance.Avatar(1) : null;
                if (mate != null && mate.PosesReceived > 150 && game.State == GameState.Wave && game.StateTimer > 12f)
                {
                    Vector3 m = mate.transform.position;
                    Vector3 f = mate.transform.forward;
                    yield return FixedShot(m + f * 3.4f + Vector3.up * 1.8f + mate.transform.right * 1.4f, m + Vector3.up * 1.1f, "coop_teammate");
                    yield break;
                }
                waited += 0.5f;
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        // top-down raster of the walkable navmesh (colour = height) to spot disconnected areas
        void DumpNavMap(string file, float size, int res)
        {
            var tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
            var px = new Color32[res * res];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(12, 12, 16, 255);
            float half = size * 0.5f, k = res / size;
            var v = tri.vertices;
            var idx = tri.indices;
            for (int t = 0; t < idx.Length; t += 3)
            {
                Vector3 a = v[idx[t]], b = v[idx[t + 1]], c = v[idx[t + 2]];
                float h = (a.y + b.y + c.y) / 3f;
                Color32 col = h < 1.5f ? new Color32(60, 170, 90, 255) : h < 6f ? new Color32(220, 200, 60, 255) : h < 10f ? new Color32(240, 120, 40, 255) : new Color32(90, 150, 255, 255);
                Vector2 pa = new Vector2((a.x + half) * k, (a.z + half) * k), pb = new Vector2((b.x + half) * k, (b.z + half) * k), pc = new Vector2((c.x + half) * k, (c.z + half) * k);
                int x0 = Mathf.Max(0, (int)Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x))), x1 = Mathf.Min(res - 1, (int)Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x)) + 1);
                int y0 = Mathf.Max(0, (int)Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y))), y1 = Mathf.Min(res - 1, (int)Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y)) + 1);
                float area = (pb.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (pb.y - pa.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float qx = x + 0.5f, qy = y + 0.5f;
                        float w0 = ((pb.x - qx) * (pc.y - qy) - (pc.x - qx) * (pb.y - qy)) / area;
                        float w1 = ((pc.x - qx) * (pa.y - qy) - (pa.x - qx) * (pc.y - qy)) / area;
                        float w2 = 1f - w0 - w1;
                        if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                        px[y * res + x] = col;
                    }
            }
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Log("navmap written " + file + " tris=" + idx.Length / 3);
        }

        bool perkSequence;   // the perk / chest / run-sheet overlays are on screen

        public IEnumerator CapturePerks()
        {
            if (balance) yield break;   // no stills, no pause: the run is timed
            if (trailer) { yield return TrailerLevelUp(); yield break; }
            perkSequence = true;
            yield return CapturePerkScreens();
            perkSequence = false;
        }

        IEnumerator CapturePerkScreens()
        {
            yield return new WaitForSecondsRealtime(0.8f);
            Capture("ui_perks");
            yield return new WaitForSecondsRealtime(0.3f);
            // chest reveal (forced epic+ prize so the capture shows the rarity flash)
            var prize = NOPerks.RollItem(new System.Random(7), Rarity.Epic);
            if (prize != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                NOChestRoll.Show(NOUI.Instance.Root, prize, () => NOPerks.Apply(prize));
                yield return new WaitForSecondsRealtime(1.0f);
                Capture("ui_chest_spin");
                yield return new WaitForSecondsRealtime(1.35f);
                Capture("ui_chest_reveal");
                yield return new WaitForSecondsRealtime(1.6f);
                NOUI.ForceStatsPanel = true;
                yield return new WaitForSecondsRealtime(0.7f);
                Capture("ui_stats_panel");
                yield return null;
                NOUI.ForceStatsPanel = false;
                var pl = NOGame.Instance.Player;
                NOExploration.Instance?.DropEliteChest(pl.transform.position + pl.transform.forward * 5f);
                yield return new WaitForSecondsRealtime(0.8f);
                Capture("elite_chest");
            }
        }

        void Update()
        {
            var game = NOGame.Instance;
            if (game == null) return;
            float elapsed = Time.realtimeSinceStartup - startTime;
            if (elapsed > maxTime)
            {
                Log("Max time reached");
                Finish();
                return;
            }
            if (trailer) { TrailerDrive(game); return; }
            if (motion || fx) return;   // these sheets set the controls themselves
            if (NOInput.Bot == null) return;
            if (benching) { bot.move = Vector2.zero; bot.fire = false; bot.look = Vector2.zero; return; }
            if (god && game.Player.Health < game.Player.MaxHealth * 0.5f) game.Player.Heal(1000f);
            if (god && game.Player.Weapons.Current.reserve < 40) game.Player.Weapons.AddAmmoPack();
            // the stationary bot never walks to its loot: sweep the floor now and then like a player would
            if (Time.realtimeSinceStartup > nextVacuum) { nextVacuum = Time.realtimeSinceStartup + 8f; NOPickup.VacuumAll(); }
            // the stationary bot can't reach every corner: clean up long-lived stragglers so the run keeps going
            if (god && !Net.NONetSession.IsClient && game.State == GameState.Wave && game.QueuedEnemies == 0 && game.Alive.Count > 0 && game.Alive.Count <= 3)
            {
                stragglerTime += Time.unscaledDeltaTime;
                if (stragglerTime > 25f)
                {
                    Log("Straggler cleanup: " + game.Alive.Count);
                    foreach (var e in game.Alive.ToArray()) if (e != null) e.TakeDamage(99999f, e.AimPoint, Vector3.up, true, false);
                    stragglerTime = 0f;
                }
            }
            else stragglerTime = 0f;
            if (god && game.Core.Health < game.Core.MaxHealth * 0.3f) game.Core.Repair(0.5f);
            // -autotest-lose: force the defeat path in wave 2 so the result screen gets exercised
            // (survival megacity has no core to lose: end the run directly)
            if (lose && game.WaveIndex >= 1 && game.State == GameState.Wave)
            {
                if (NOArena.IsMegacity) game.OnCoreDestroyed();
                else if (game.Core.Health > 50f) game.Core.TakeDamage(game.Core.Health - 10f, Vector3.zero);
            }
            if (Time.timeScale > 0f && Time.timeScale != speed && game.State != GameState.Victory && game.State != GameState.Defeat && !game.Paused) Time.timeScale = speed;

            // city map: the HQ roof has no line of sight to the core, so the bot takes the dais once the breach starts
            if (NOArena.IsCity && !botOnDais && game.State == GameState.Wave)
            {
                botOnDais = true;
                game.Player.Teleport(game.Arena.CorePosition + new Vector3((Net.NONetSession.Instance != null ? Net.NONetSession.Instance.LocalSlot : 0) * 3f, -3.2f, -8.5f), Vector3.forward);
            }
            // no progress for a long time (bot can't see them): clear the wave so the run keeps going
            if (god && !Net.NONetSession.IsClient && game.State == GameState.Wave && game.QueuedEnemies == 0)
            {
                if (game.kills != lastKills) { lastKills = game.kills; noProgress = 0f; }
                else noProgress += Time.unscaledDeltaTime;
                if (noProgress > 45f)
                {
                    Log("No-progress cleanup: " + game.Alive.Count);
                    foreach (var e in game.Alive.ToArray()) if (e != null) e.TakeDamage(99999f, e.AimPoint, Vector3.up, true, false);
                    noProgress = 0f;
                }
            }
            DriveBot(game);
            // frame hitches during a wave: log what was going on (rate-limited)
            if (game.State == GameState.Wave && Time.unscaledDeltaTime > 0.1f && Time.realtimeSinceStartup > nextHitchLog)
            {
                nextHitchLog = Time.realtimeSinceStartup + 2f;
                Log($"hitch {Time.unscaledDeltaTime * 1000f:F0}ms alive={game.Alive.Count} fodder={game.FodderAlive} chest={(NOChestRoll.Instance != null && NOChestRoll.Instance.Busy)} perk={NOUI.Instance.PerkOpen} gc={System.GC.CollectionCount(0)} pickups={NOPickup.All.Count} debris={NODebrisPool.Live} |{NOPerf.HitchReport()}");
            }

            frames++;
            if (Time.realtimeSinceStartup >= nextLog)
            {
                float avgFps = frames / Mathf.Max(0.01f, Time.realtimeSinceStartup - (nextLog - 5f));
                frames = 0;
                Log($"  avgFps={avgFps:F0}  spawns ring={game.RingSpawns} relaxed={game.RelaxedSpawns} gate={game.GateSpawns}  props live={NOLootProp.All.Count} broken={NOLootProp.Broken} pingsRecv={NOPing.Received}  build skills={NOPerks.SkillsOwned} tomes={NOPerks.TomesOwned} items={CountItems()} lv={game.Level}");
                {
                    var top = NODamage.Top(5, out float totalDmg);
                    var sb = new System.Text.StringBuilder("  dmg");
                    foreach (var kv in top) sb.Append(' ').Append(kv.Key).Append('=').Append((kv.Value / Mathf.Max(1f, totalDmg) * 100f).ToString("F0")).Append('%');
                    Log(sb.ToString());
                }
                LogProfile();
                int gcNow = System.GC.CollectionCount(0);
                if (game.State == GameState.Wave && Time.timeScale > 0f && !clipWindow) { waveFps.Add(avgFps); waveGc.Add(gcNow - lastGc); }
                clipWindow = false;
                Log($"  pool created={NOEnemyPool.Created} reused={NOEnemyPool.Reused} gc={gcNow - lastGc} heapMB={System.GC.GetTotalMemory(false) / 1048576f:F0}");
                if (Net.NONetSession.IsHost && Net.NONetSession.Instance.Avatar(1) != null)
                    Log($"  mate1 poses={Net.NONetSession.Instance.Avatar(1).PosesReceived} pos={Net.NONetSession.Instance.Avatar(1).transform.position}");
                if (Net.NONetSession.Online) Log($"  net {Net.NONetSession.Instance.Status()} replicas={Net.NOEnemyReplicas.Count} hitsRecv={Net.NONetSession.Instance.HitsReceived} grants={Net.NONetSession.Instance.GrantsReceived} turrets={game.Turrets.Count} level={game.Level}");
                lastGc = gcNow;
                nextLog = Time.realtimeSinceStartup + 5f;
                var p = game.Player;
                int stuck = game.Alive.Count(e => e != null && e.transform.position.y < 1.5f && Vector3.Distance(e.transform.position, game.Arena.GatePosition(Gate.North)) > 0f);
                int stuckNow = game.Alive.Count(e => e != null && !e.IsDead && e.LooksStuck);
                if (game.State == GameState.Wave) { stuckSamples++; stuckSum += game.Alive.Count > 0 ? stuckNow / (float)game.Alive.Count : 0f; }
                Log($"  stuck={stuckNow}/{game.Alive.Count}");
                Log($"state={game.State} wave={game.WaveIndex + 1} t={game.StateTimer:F0} alive={game.Alive.Count} remain={game.EnemiesRemaining} core={game.Core.Health:F0}/{game.Core.MaxHealth:F0} hp={p.Health:F0} cr={game.Credits} kills={game.kills} tkills={game.turretKills} fps={1f / Mathf.Max(0.001f, Time.unscaledDeltaTime):F0} floor0={stuck} ammo={p.Weapons.Current.mag}/{p.Weapons.Current.reserve} fodder={game.FodderAlive} swarm={game.SwarmSpawned} ms[enemy={NOPerf.Enemy:F1} horde={NOPerf.Render:F1} flow={NOPerf.Flow:F2} frame={NOPerf.Frame:F1} gpu={NOPerf.Gpu:F1} main={NOPerf.CpuMain:F1} rt={NOPerf.CpuRender:F1}] draws={NOHordeRenderer.DrawCalls} batches={NOPerf.Batches:F0} setpass={NOPerf.SetPass:F0} ktris={NOPerf.Tris:F0} pickups={NOPickup.All.Count} debris={NODebrisPool.Live} lv={game.Level}");
                if (game.Alive.Count > 0)
                {
                    var sample = game.Alive.Take(6).Select(e => $"{e.Kind}@({e.transform.position.x:F0},{e.transform.position.y:F0},{e.transform.position.z:F0})");
                    Log("  enemies: " + string.Join(" ", sample));
                }
            }
            if (Time.realtimeSinceStartup >= nextShot)
            {
                nextShot = Time.realtimeSinceStartup + 20f;
                Capture($"{game.State}_w{game.WaveIndex + 1}");
            }
            // one motion clip per early wave once the fight is busy: stills cannot show hit feel, recoil or effects in motion
            if (game.State == GameState.Wave && game.WaveIndex < 2 && game.StateTimer > 30f && game.Alive.Count + game.FodderAlive >= 12 && clipsTaken.Add(game.WaveIndex))
                StartCoroutine(Clip($"combat_w{game.WaveIndex + 1}"));
        }

        bool clipWindow;   // a clip was recorded in this 5 s sample: its frame cost is capture overhead, not the game's
        readonly HashSet<int> clipsTaken = new HashSet<int>();
        int clipPending;

        // ~3 s of frames into <out>/clips/<label>/; Tools/visual_gallery.py turns them into a gif.
        // GPU downscale + async readback + jpg on a worker thread: a synchronous 1080p encode per frame cost ~130 ms
        // and turned the clip into a 5 fps slideshow
        IEnumerator Clip(string label, int count = 45, float fps = 15f)
        {
            const int W = 960, H = 540;
            string dir = Path.Combine(outDir, "clips", label);
            Directory.CreateDirectory(dir);
            var full = new RenderTexture(Screen.width, Screen.height, 0);
            var small = new RenderTexture(W, H, 0);
            float start = Time.realtimeSinceStartup;
            for (int i = 0; i < count; i++)
            {
                clipWindow = true;
                yield return new WaitForEndOfFrame();
                // a still shot was requested lately: it can land a frame after the request and Unity can't grab the
                // screen twice at once, so step aside until it is surely done
                while (Time.frameCount - lastCaptureFrame <= 2) { yield return null; yield return new WaitForEndOfFrame(); }
                ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
                // the backbuffer copy arrives upside down where UVs start at the top (D3D)
                if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(full, small, new Vector2(1f, -1f), new Vector2(0f, 1f));
                else Graphics.Blit(full, small);
                string path = Path.Combine(dir, $"f_{i:D3}.jpg");
                System.Threading.Interlocked.Increment(ref clipPending);
                UnityEngine.Rendering.AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, req =>
                {
                    if (req.hasError) { System.Threading.Interlocked.Decrement(ref clipPending); return; }
                    byte[] raw = req.GetData<byte>().ToArray();
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(raw, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, W, H, 0, 85));
                        System.Threading.Interlocked.Decrement(ref clipPending);
                    });
                });
                yield return new WaitForSecondsRealtime(1f / fps);
            }
            float elapsed = Time.realtimeSinceStartup - start;
            while (System.Threading.Volatile.Read(ref clipPending) > 0) yield return null;
            full.Release();
            small.Release();
            File.WriteAllText(Path.Combine(dir, "clip.txt"), elapsed.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            Log($"Clip {dir} frames={count} seconds={elapsed:F2}");
        }

        void DriveBot(NOGame game)
        {
            var p = game.Player;
            bot.move = Vector2.zero;
            bot.fire = false;
            bot.look = Vector2.zero;
            bot.aim = scopeTest;
            if (p.IsDead) return;
            if (target == null || target.IsDead || UnityEngine.Random.value < 0.02f)
            {
                target = PickTarget(game);
                headAim = UnityEngine.Random.value < 0.5f;
            }
            if (target == null) return;
            Transform cam = p.Cam.transform;
            Vector3 to = (headAim ? target.HeadPoint : target.AimPoint + Vector3.up * 0.1f) - cam.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float yawErr = Vector3.SignedAngle(new Vector3(cam.forward.x, 0f, cam.forward.z), flat, Vector3.up);
            float desiredPitch = -Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg;
            float curPitch = cam.eulerAngles.x > 180f ? cam.eulerAngles.x - 360f : cam.eulerAngles.x;
            float pitchErr = desiredPitch - curPitch;
            float sens = Mathf.Max(0.01f, NOSettings.Sensitivity);
            bot.look = new Vector2(Mathf.Clamp(yawErr * 0.35f, -12f, 12f) / sens, Mathf.Clamp(-pitchErr * 0.35f, -12f, 12f) / sens);
            bot.fire = Mathf.Abs(yawErr) < 2.5f && Mathf.Abs(pitchErr) < 2.5f;
            // use the kit like a player: weapon skill [F] and class skill [Q] whenever they come up in a fight
            if (bot.fire && Time.realtimeSinceStartup > nextBotSkill) { nextBotSkill = Time.realtimeSinceStartup + 7f; bot.altFire = true; }
            if (bot.fire && Time.realtimeSinceStartup > nextBotAbility) { nextBotAbility = Time.realtimeSinceStartup + 18f; bot.ability = true; }
            bot.aim = scopeTest || to.magnitude > 25f;
            if (p.Weapons.Current.mag == 0) bot.reload = true;
            // class skill whenever it's up and something is in the sights
            var ab = p.GetComponent<NOClassAbility>();
            if (ab != null && ab.Ready && UnityEngine.Random.value < 0.02f) bot.ability = true;
            if (p.Weapons.SkillCooldownLeft <= 0f && UnityEngine.Random.value < 0.02f) bot.altFire = true;
            if (showcase) { bot.ability = false; bot.altFire = false; }   // the firing range shows the plain gun
            if (game.Credits > 1200 && game.WaveIndex >= 1 && UnityEngine.Random.value < 0.01f)
            {
                if (NOArena.IsMegacity && game.CanBuildTurrets && game.Turrets.Count < 10)
                {
                    int kk = UnityEngine.Random.Range(0, 3);
                    float ang = UnityEngine.Random.value * Mathf.PI * 2f;
                    Vector3 spot = game.Arena.CorePosition + new Vector3(Mathf.Cos(ang) * 8f, -3.4f, Mathf.Sin(ang) * 8f);
                    if (game.TrySpend(NOTurretStats.Cost[kk])) { game.turretKits[kk]++; NOPlayer.PlaceTurret((TurretKind)kk, spot); }
                }
                var free = game.Arena.pads.FirstOrDefault(x => x.Turret == null && !x.Placed);
                if (free != null)
                {
                    int k = UnityEngine.Random.Range(0, 3);
                    if (game.TrySpend(NOTurretStats.Cost[k])) { game.turretKits[k]++; free.TryBuild((TurretKind)k); }
                }
            }
        }

        NOEnemy PickTarget(NOGame game)
        {
            Vector3 eye = game.Player.Cam.transform.position;
            NOEnemy best = null;
            float bestD = 70f;
            foreach (var e in game.Alive)
            {
                if (e == null || e.IsDead) continue;
                float d = Vector3.Distance(eye, e.AimPoint);
                if (d > bestD) continue;
                if (Physics.Linecast(eye, e.AimPoint, NOArena.FloorMask & ~NOLayers.EnemyMask & ~(1 << NOLayers.Turret), QueryTriggerInteraction.Ignore)) continue;
                bestD = d;
                best = e;
            }
            return best;
        }

        // -autotest-film: a frame every quarter second from the first wave on, so pacing can be judged in motion
        IEnumerator Film()
        {
            string dir = Path.Combine(outDir, "film");
            Directory.CreateDirectory(dir);
            while (NOGame.Instance == null || NOGame.Instance.State != GameState.Wave) yield return null;
            for (int i = 0; i < 360; i++)
            {
                yield return new WaitForEndOfFrame();
                // Unity cannot grab the screen twice at once: queued next to a still shot, one of the two failed and
                // the failure went into the player's error log. Step aside for stills and grab this frame on the spot.
                while (Time.frameCount - lastCaptureFrame <= 2) { yield return null; yield return new WaitForEndOfFrame(); }
                var frame = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(dir, $"f_{i:D4}.png"), frame.EncodeToPNG());
                Destroy(frame);
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        // -autotest-audio: taps the final mix for the first minute of the first wave and logs its level, so loudness
        // and clipping can be checked without ears
        IEnumerator AudioProbe()
        {
            while (NOGame.Instance == null || NOGame.Instance.State != GameState.Wave) yield return null;
            var listener = NOAudio.LiveListener();
            if (listener == null) { Log("AUDIO no listener"); yield break; }
            Log($"AUDIO master bus on the live listener: {listener.GetComponent<NOMasterBus>() != null}");
            var tap = listener.gameObject.AddComponent<NOAudioTap>();
            // The shipped balance at the default sliders, whatever this PC has saved (nothing is saved here). The
            // listener's volume is applied before its filters, so the tap hears it: the music file's own level
            // (mean -9.1 dB) came back 8.8 times too low at this PC's master of 0.114.
            float master = AudioListener.volume, music = NOSettings.MusicVolume, sfx = NOSettings.SfxVolume;
            AudioListener.volume = 0.8f;
            NOSettings.MusicVolume = 0.6f;
            NOSettings.SfxVolume = 1f;
            yield return new WaitForSecondsRealtime(4f);
            tap.Restart(1f);
            // (taped as well, and the effects on their own below: what the fight sounds like, to listen to)
            tap.tape = new List<float>();
            yield return new WaitForSecondsRealtime(22f);
            Log(tap.Report() + " at the default sliders");
            yield return SaveTape(tap, "mix.wav");
            // then its parts: the music without the effects, the effects without the music, and what is left with both
            // off (the ambience loop), each after a moment for the fades
            var parts = new float[3];
            for (int i = 0; i < 3; i++)
            {
                NOSettings.MusicVolume = i == 0 ? 0.6f : 0f;
                NOSettings.SfxVolume = i == 1 ? 1f : 0f;
                yield return new WaitForSecondsRealtime(2f);
                tap.Restart(1f);
                if (i >= 1) tap.tape = new List<float>();
                if (i == 1) NOAudio.Tally = new Dictionary<string, int>();
                yield return new WaitForSecondsRealtime(i == 2 ? 6f : 12f);
                parts[i] = tap.Rms;
                if (i == 1)
                {
                    // what those twelve seconds were made of: starts per sound, a sound's numbered takes as one
                    var made = NOAudio.Tally.GroupBy(kv => kv.Key.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_', '-')).Select(g => (name: g.Key, n: g.Sum(kv => kv.Value))).OrderByDescending(s => s.n);
                    Log($"AUDIO effects in 12 s: {NOAudio.Tally.Values.Sum()} sounds | " + string.Join(", ", made.Select(s => $"{s.name} {s.n}")));
                    NOAudio.Tally = null;
                    yield return SaveTape(tap, "effects.wav");
                }
                if (i == 2)
                {
                    // and what still sounds with both sliders at nothing: the bed under everything
                    var bed = FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(s => s.isPlaying && s.clip != null && s.volume > 0.005f)
                        .Select(s => $"{s.clip.name} {s.volume:F2}" + (s.spatialBlend > 0.5f ? $" ({Vector3.Distance(s.transform.position, listener.transform.position):F0} of {s.maxDistance:F0} m)" : ""));
                    Log("AUDIO bed: " + string.Join(", ", bed));
                    yield return SaveTape(tap, "bed.wav");
                }
                if (i == 0) Log("AUDIO music " + NOAudio.Instance.MusicState);
            }
            AudioListener.volume = master;
            NOSettings.MusicVolume = music;
            NOSettings.SfxVolume = sfx;
            float Without(float with) => Mathf.Sqrt(Mathf.Max(0f, with * with - parts[2] * parts[2]));
            Log($"AUDIO parts at the default sliders: music={Without(parts[0]):F3} effects={Without(parts[1]):F3} ambience={parts[2]:F3} (rms) | saved on this PC: master={master:F2} music={music:F2} effects={sfx:F2}");
            Destroy(tap);
        }

        // what the tap taped, as a 16-bit WAV beside the screenshots
        IEnumerator SaveTape(NOAudioTap tap, string file)
        {
            var samples = tap.tape;
            tap.tape = null;
            yield return null;   // the audio thread may be in the middle of adding to it
            int bytes = samples.Count * 2, rate = AudioSettings.outputSampleRate, channels = tap.Channels;
            using (var w = new BinaryWriter(File.Create(Path.Combine(outDir, file))))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels);
                w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (float s in samples) w.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32767f));
            }
            Log($"AUDIO taped {samples.Count / (float)(rate * channels):F1} s to {file}");
        }

        // -autotest-briefing: the opening of a run, a screenshot of every line of it and one of the HUD after it
        IEnumerator BriefingShots()
        {
            yield return new WaitForSecondsRealtime(2f);
            var game = NOGame.Instance;
            game.StartGame();
            while (game.State != GameState.Ready) yield return null;
            float[] at = { 2.2f, 5.4f, 8.7f, 12.1f, 15.5f, 18.9f, 22f };
            float t = 0f;
            for (int next = 0; next < at.Length; t += Time.unscaledDeltaTime)
            {
                game.DebugHoldReady();   // the first wave would fold it up
                if (t >= at[next]) { Capture("briefing"); next++; }
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1f);
            Finish();
        }

        int lastCaptureFrame = -1;

        void Capture(string label)
        {
            lastCaptureFrame = Time.frameCount;
            string path = Path.Combine(outDir, $"{shot++:D3}_{label}.png");
            ScreenCapture.CaptureScreenshot(path);
            Log("Screenshot " + path);
        }

        public void OnGameEnded(bool victory)
        {
            var g = NOGame.Instance;
            Log($"GAME ENDED victory={victory} wave={g.WaveIndex + 1} kills={g.kills} turretKills={g.turretKills} core={g.Core.Health:F0} deaths={g.deaths} time={g.playTime:F0} rank={g.Rank()}");
            StartCoroutine(EndCapture());
        }

        IEnumerator EndCapture()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("result");
            yield return new WaitForSecondsRealtime(1.5f);
            Finish();
        }

        // performance budget: -autotest-minfps N  /  -autotest-maxgc N (collections per 5 s during waves)
        readonly List<float> waveFps = new List<float>();
        readonly List<int> waveGc = new List<int>();
        int exceptions, errors;
        int stuckSamples;
        float stuckSum;

        void OnLogMessage(string condition, string stack, LogType type)
        {
            if (type == LogType.Exception) exceptions++;
            else if (type == LogType.Error) errors++;
        }

        void Finish()
        {
            float minFps = float.Parse(Arg("-autotest-minfps", "0"), System.Globalization.CultureInfo.InvariantCulture);
            int maxGc = int.Parse(Arg("-autotest-maxgc", "999"));
            float avg = waveFps.Count > 0 ? waveFps.Average() : 0f;
            float low = waveFps.Count > 0 ? waveFps.Min() : 0f;
            double gc = waveGc.Count > 0 ? waveGc.Average() : 0;
            bool pass = exceptions == 0 && errors <= 5 && (minFps <= 0f || avg >= minFps) && gc <= maxGc;
            Log($"  stuckRatio={(stuckSamples > 0 ? stuckSum / stuckSamples * 100f : 0f):F1}%");
            Log($"VERDICT {(pass ? "PASS" : "FAIL")}  waveAvgFps={avg:F0} waveMinFps={low:F0} gcPer5s={gc:F1} exceptions={exceptions} errors={errors}  budget(minFps={minFps}, maxGc={maxGc})");
            Log("AutoTest finished");
            log?.Close();
            log = null;
            Application.Quit(pass ? 0 : 3);
        }
    }

    // sits on the audio listener and measures everything it is handed (the mix before the device clamps it to +-1)
    public class NOAudioTap : MonoBehaviour
    {
        double sum;
        long count, over;
        float peak, clipAt = 1f;

        public float Peak => peak;
        public float Rms => count == 0 ? 0f : (float)System.Math.Sqrt(sum / count);
        public int Channels { get; private set; } = 2;
        public List<float> tape;   // when set, every sample handed over is kept as well

        // start over, counting every sample above `clipLevel` as clipped
        public void Restart(float clipLevel)
        {
            clipAt = clipLevel;
            sum = 0;
            count = over = 0;
            peak = 0f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i++)
            {
                float a = data[i] < 0f ? -data[i] : data[i];
                sum += a * a;
                if (a > peak) peak = a;
                if (a > clipAt) over++;
            }
            count += data.Length;
            Channels = channels;
            tape?.AddRange(data);
        }

        public string Report() => count == 0 ? "AUDIO no samples"
            : $"AUDIO samples={count} peak={peak:F2} rms={Rms:F3} clipped={over * 100.0 / count:F3}%";
    }
}
