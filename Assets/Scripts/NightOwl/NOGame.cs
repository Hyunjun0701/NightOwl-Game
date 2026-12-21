using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightOwl
{
    public enum GameState { Title, Intro, Ready, Wave, Cleared, Victory, Defeat }

    // Central game director: owns the loop (title -> ready -> wave -> perk -> ... -> result),
    // the economy and statistics, and bootstraps every runtime system.
    [DefaultExecutionOrder(-100)]
    public class NOGame : MonoBehaviour
    {
        public static NOGame Instance { get; private set; }

        public const float FirstReadyTime = 40f;
        public const float ReadyTime = 30f;
        public const int StartCredits = 900;

        public GameState State { get; private set; } = GameState.Title;
        public int WaveIndex { get; private set; } = -1;
        public float StateTimer { get; private set; }
        public bool Paused { get; private set; }
        public int Credits { get; private set; }
        public int Level { get; private set; } = 1;
        public float Exp { get; private set; }
        public float ExpToNext => ExpNeeded(Level);
        // Experience for the next level: a slow start, then a fixed step more per level while a wave's horde (and the
        // experience it drops) grows by half every wave, so the cards come faster the further a run goes: 3, 4, 5, 9,
        // 8, 10 in the first six waves of a rifleman's balance run and more again in the last. (Up to r55 it was
        // 24 + 11n + 1.1n²: 8, 9, 4, 4, 4, 4 in the same run.)
        public static float ExpNeeded(int level) => 120f + 26f * (level - 1);
        int pendingLevelUps;
        public int PendingLevelUps => pendingLevelUps;
        List<PerkDef> offeredPerks;
        // Megabonk decision tools on the level-up picker
        public int Rerolls, Banishes;
        bool broodSpawned;
        bool stragglerCall;
        int perkDeferredAt;
        float perkAutoDelay;
        bool perkFrozen;   // kept while the picker is closed so re-opening can't reroll
        bool levelUpBusy, perkCaptured;
        public readonly int[] turretKits = new int[3];
        public const int MaxKitsPerType = 4;
        public GameMode Mode = GameMode.Campaign;

        // threat level (Megabonk difficulty tiers): tougher infected, more elites, bigger shard payout
        public static int HeatOverride = -1;   // co-op client: the host's tier

        public static int Heat
        {
            get
            {
                if (HeatOverride >= 0) return Mathf.Clamp(HeatOverride, 0, MaxHeat);
                // autotests stay reproducible: normal unless -autotest-heat N is passed
                if (AutoTest)
                {
                    var a = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(a, "-autotest-heat");
                    return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out int h) ? Mathf.Clamp(h, 0, MaxHeat) : 0;
                }
                return Mathf.Clamp(NOSave.GetInt("no.heat", 0), 0, HeatUnlocked);
            }
            set { NOSave.SetInt("no.heat", Mathf.Clamp(value, 0, MaxHeat)); NOSave.Flush(); }
        }
        public const int MaxHeat = 5;
        // highest tier the player may pick: clearing the campaign on tier N opens tier N+1
        public static int HeatUnlocked => Mathf.Clamp(NOSave.GetInt("no.heatunlocked", 0), 0, MaxHeat);
        public static void UnlockHeatAbove(int cleared)
        {
            if (cleared + 1 > HeatUnlocked && cleared < MaxHeat) { NOSave.SetInt("no.heatunlocked", cleared + 1); NOSave.Flush(); }
        }
        public static readonly string[] HeatNames = { "일반", "하드", "나이트메어", "헬", "아포칼립스", "종말" };
        public static readonly Color[] HeatColors = { new Color(0.55f, 0.9f, 1f), new Color(1f, 0.6f, 0.2f), new Color(1f, 0.2f, 0.3f), new Color(0.85f, 0.2f, 1f), new Color(1f, 0.85f, 0.2f), new Color(1f, 1f, 1f) };
        // each tier: tougher, harder-hitting, more elites, bigger payout; from Hell up the infected are faster and healing is scarcer
        static readonly float[] heatHp = { 1f, 1.45f, 2f, 2.7f, 3.5f, 4.5f }, heatDmg = { 1f, 1.2f, 1.4f, 1.6f, 1.8f, 2.1f }, heatElite = { 1f, 1.8f, 3f, 3.6f, 4.2f, 5f },
            heatReward = { 1f, 1.35f, 1.8f, 2.3f, 2.9f, 3.6f }, heatSpeed = { 1f, 1f, 1f, 1.08f, 1.14f, 1.2f }, heatHeal = { 1f, 1f, 1f, 0.8f, 0.65f, 0.5f };
        public static float HeatSpeed => heatSpeed[Heat];
        public static float HeatHeal => heatHeal[Heat];
        public static readonly string[] HeatMutators = { "", "", "", "감염체 이동속도 +8% · 회복량 -20%", "감염체 이동속도 +14% · 회복량 -35%", "감염체 이동속도 +20% · 회복량 -50%" };
        public static float HeatHp => heatHp[Heat];
        public static float HeatDmg => heatDmg[Heat];
        public static float HeatElite => heatElite[Heat];
        public static float HeatReward => heatReward[Heat];
        public WaveDef CurrentWave => WaveIndex >= 0 ? NOWaves.Source.Get(WaveIndex) : null;
        public int WaveCount => NOWaves.Source.Count;
        public bool Endless => NOWaves.Source.Infinite;
        public static int BestEndlessWave { get => NOSave.GetInt("no.best.endless", 0); set => NOSave.SetInt("no.best.endless", value); }
        public int EnemiesRemaining => Net.NONetSession.IsClient ? remoteRemaining : spawnQueue.Count + Alive.Count + swarmLeft;
        // horde layer bookkeeping
        public int FodderAlive { get; private set; }
        int swarmLeft;
        float swarmMult = 1f;
        Coroutine swarmRoutine;
        public int SwarmSpawned { get; private set; }
        public int WaveTotal { get; private set; }
        int nextMilestone;
        static readonly int[] Milestones = { 100, 250, 500, 1000, 1500, 2000, 3000, 4000, 5000 };
        float stragglerRelocate;
        int stuckScan;
        // infected still waiting behind the doors (during Ready: the whole next wave)
        public int QueuedEnemies => State == GameState.Wave ? spawnQueue.Count : State == GameState.Ready && NOWaves.Source.Get(WaveIndex + 1) != null ? NOWaves.Source.Get(WaveIndex + 1).Total : 0;
        public bool[] ActiveGates { get; } = new bool[4];

        public readonly List<NOEnemy> Alive = new List<NOEnemy>();
        public readonly List<NOTurret> Turrets = new List<NOTurret>();

        // Stats
        public int kills, headshots, shotsFired, shotsHit, turretKills, creditsEarned, turretsBuilt, deaths;
        public float playTime, damageDealt;

        // Perk modifiers
        // team-wide modifiers (per-player combat stats live in NOPlayer.Stats)
        public float creditMult = 1f, turretDamageMult = 1f, turretRangeMult = 1f;
        // class-driven economy / turret modifiers
        public float turretCostMult = 1f, turretBuildMult = 1f, turretHpMult = 1f;
        public PlayerClass SelectedClass = PlayerClass.Rifleman;
        public bool CanBuildTurrets => SelectedClass == PlayerClass.Engineer;
        // co-op chosen from the lobby: session starts when the class is picked
        public Net.NetRole PendingNet = Net.NetRole.Offline;
        public string PendingAddress = "127.0.0.1";
        public int KitPrice(int k) => Mathf.RoundToInt(NOTurretStats.Cost[k] * turretCostMult / 10f) * 10;

        // engineer turrets are paid for when they are placed: a carried kit first, otherwise straight from the wallet
        public bool CanAffordTurret(int k) => turretKits[k] > 0 || Credits >= KitPrice(k);
        public bool ConsumeTurret(int k)
        {
            if (turretKits[k] > 0) { turretKits[k]--; return true; }
            if (Net.NONetSession.IsClient)
            {
                // co-op client: the wallet lives on the host - buy the kit there, then place again
                Net.NONetSession.Instance.RequestBuy(k, KitPrice(k));
                NOUI.Instance.Toast("키트 구매 요청 — 승인되면 다시 설치", NOTurretStats.Colors[k]);
                return false;
            }
            return TrySpend(KitPrice(k));
        }
        public int magBonus;

        public NOPlayer Player { get; private set; }
        public NOCore Core { get; private set; }
        public NOArena Arena { get; private set; }

        public event Action<GameState> StateChanged;
        public event Action<int> CreditsChanged;

        readonly Queue<EnemyKind> spawnQueue = new Queue<EnemyKind>();
        // every player in the session (index 0 = local); co-op joins append here
        public readonly List<NOPlayer> Players = new List<NOPlayer>();
        // everything the horde can target: local player + (host) networked teammates
        public readonly List<NOPawn> Pawns = new List<NOPawn>();
        int remoteRemaining;
        float lastSpawnFlash;
        public int Combo { get; private set; }
        public float ComboTime { get; private set; }
        public int bestCombo;
        System.Random rng;
        Coroutine spawnRoutine;
        bool shopPausedTimer;

        public static bool AutoTest { get; private set; }
        public static bool Solo => !Net.NONetSession.IsHost && !Net.NONetSession.IsClient;
        public static bool HasArg(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            AutoTest = Array.IndexOf(Environment.GetCommandLineArgs(), "-autotest") >= 0;
            if (HasArg("-no-pixel")) NOPixel.Enabled = false;
            if (HasArg("-no-shadows")) QualitySettings.shadows = ShadowQuality.Disable;
            rng = new System.Random();
            // static state survives scene reloads: reset pools and event subscribers for the new session
            GameEvents.Reset();
            NOEnemyPool.Reset();
            NODebrisPool.Reset();
            NOPickup.ResetPool();
            GameEvents.EnemyKilled += info => NOPickup.DropLoot(info.position + Vector3.up * 0.6f, info.kind, Mathf.RoundToInt(info.bounty * NOAltars.LootMult * NOWaveEvents.CreditMult), Mathf.RoundToInt(info.exp * NOAltars.LootMult * NOWaveEvents.ExpMult));
            NOPerks.Reset();
            NOInput.Bot = null;
            NOInput.Blocked = false;
            AudioListener.pause = false;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int deadLayer = LayerMask.NameToLayer("DeadEnemy");
            Physics.IgnoreLayerCollision(enemyLayer, enemyLayer, true);
            Physics.IgnoreLayerCollision(enemyLayer, deadLayer, true);
            // debris cubes only bounce off the world, never off each other (hundreds of them in a horde wave)
            Physics.IgnoreLayerCollision(deadLayer, deadLayer, true);
            Physics.IgnoreLayerCollision(deadLayer, LayerMask.NameToLayer("Player"), true);
            for (int l = 0; l < 32; l++) Physics.IgnoreLayerCollision(NOLayers.Horde, l, true);
            Application.targetFrameRate = 144;   // NOSettings.Load -> ApplyDisplay replaces this with the player's cap
            QualitySettings.vSyncCount = 0;
            // a PC busy with other programs starved the main thread (the same build ran 26 to 83 fps); the game goes first
            try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.AboveNormal; } catch { }

            Arena = gameObject.AddComponent<NOArena>();
            gameObject.AddComponent<NOAudio>();
            gameObject.AddComponent<NOFx>();
            gameObject.AddComponent<NOAmbience>();
            gameObject.AddComponent<NOEnvironment>();
            gameObject.AddComponent<NOEnemySystem>();
            gameObject.AddComponent<NOPing>();
            if (NOArena.IsMegacity)
            {
                gameObject.AddComponent<NOExploration>();
                gameObject.AddComponent<NOAltars>();
                gameObject.AddComponent<NOMerchant>();
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) { gameObject.AddComponent<NOHoloCrowd>(); gameObject.AddComponent<NOBillboards>(); }
            }

            var coreGo = Arena.core != null ? Arena.core.gameObject : new GameObject("Core Fallback");
            Core = coreGo.GetComponent<NOCore>();
            if (Core == null) Core = coreGo.AddComponent<NOCore>();

            var playerGo = new GameObject("NightOwl Player");
            Player = playerGo.AddComponent<NOPlayer>();
            Player.Spawn(Arena.playerStart, Arena.playerStartForward);
            Players.Add(Player);
            Pawns.Add(Player);
            Net.NOEnemyReplicas.Reset();
            // co-op: -host [-port N]  /  -join <ip> [-port N]
            var argv = Environment.GetCommandLineArgs();
            ushort port = Net.NONetSession.DefaultPort;
            int pi = Array.IndexOf(argv, "-port");
            if (pi >= 0 && pi + 1 < argv.Length) ushort.TryParse(argv[pi + 1], out port);
            int ci0 = Array.IndexOf(argv, "-autotest-class");
            if (ci0 >= 0 && ci0 + 1 < argv.Length) SelectedClass = NOClasses.Parse(argv[ci0 + 1], SelectedClass);   // before the Hello carries it
            if (HasArg("-host")) Net.NONetSession.Create(Net.NetRole.Host).Begin("0.0.0.0", port);
            else
            {
                int ji = Array.IndexOf(argv, "-join");
                if (ji >= 0 && ji + 1 < argv.Length) Net.NONetSession.Create(Net.NetRole.Client).Begin(argv[ji + 1], port);
            }

            gameObject.AddComponent<NOUI>();
            gameObject.AddComponent<NOComms>();
            gameObject.AddComponent<NOPassives>();
            gameObject.AddComponent<NOTitleCamera>();
            if (AutoTest) gameObject.AddComponent<NOAutoTest>();
            Credits = StartCredits;
            // turrets are the Engineer's job: the starter kit comes from NOClasses.Apply
        }

        void Start()
        {
            NOSettings.Load();
            if (NOPixel.Enabled) NOPixel.CrispSceneTextures();
            EnterTitle();
            StartCoroutine(PrewarmPools());
        }

        // build a working set of zombie bodies while the title screen is up (one per frame, no hitch)
        IEnumerator PrewarmPools()
        {
            yield return null;
            var plan = new (EnemyKind kind, int count)[] { (EnemyKind.Walker, 60), (EnemyKind.Crawler, 14), (EnemyKind.Runner, 10), (EnemyKind.Spitter, 6), (EnemyKind.Exploder, 6), (EnemyKind.Leaper, 6), (EnemyKind.Shielder, 4), (EnemyKind.Bruiser, 4), (EnemyKind.Titan, 1) };
            foreach (var (kind, count) in plan)
                for (int i = 0; i < count; i++)
                {
                    NOEnemy.Prewarm(kind);
                    yield return null;
                }
            // horde layer: the walkable grid, the baked bodies, then a stock of light units (10 a frame)
            float waitNav = 0f;
            while (!NOArena.NavReady && waitNav < 20f) { waitNav += NOTime.Delta; yield return null; }
            if (NOArena.NavReady && !NOFlowField.Ready) NOFlowField.Build();
            if (NOArena.NavReady) NOCullTuner.Run();
            yield return null;
            NOBaked.EnsureBaked();
            var horde = new (EnemyKind kind, int count)[] { (EnemyKind.Husk, 160), (EnemyKind.Spider, 50), (EnemyKind.Bat, 40), (EnemyKind.Hound, 30), (EnemyKind.Sentry, 8), (EnemyKind.Drone, 8), (EnemyKind.Mech, 2), (EnemyKind.Stalker, 8), (EnemyKind.Wraith, 10) };
            int made = 0;
            foreach (var (kind, count) in horde)
                for (int i = 0; i < count; i++)
                {
                    NOEnemy.Prewarm(kind);
                    if (++made % 10 == 0) yield return null;
                }
            Debug.Log($"[NightOwl] Enemy pool prewarmed: {NOEnemyPool.Created}");
        }

        void Update()
        {
            NOQuests.Tick(NOTime.Delta);
            NOStages.Tick();
            NOSave.Tick();
            if (NOInput.PausePressed && !NOUI.Instance.CapturingKey && State != GameState.Title && State != GameState.Victory && State != GameState.Defeat)
            {
                if (NOUI.Instance.ShopOpen) NOUI.Instance.CloseShop();
                else if (NOUI.Instance.PerkOpen) { NOUI.Instance.ClosePerks(); perkDeferredAt = pendingLevelUps; }
                else SetPaused(!(Paused || MenuOpen));
            }

            if (Paused) return;
            bool inPlay = State == GameState.Ready || State == GameState.Wave || State == GameState.Cleared;
            // level-ups never pause the game (co-op): the player opens the picker with [T] whenever it's safe
            bool chestSpinning = NOChestRoll.Instance != null && NOChestRoll.Instance.Busy;
            if (inPlay && NOInput.PerkMenuPressed && !NOUI.Instance.ShopOpen && !chestSpinning)
            {
                if (NOUI.Instance.PerkOpen) { NOUI.Instance.ClosePerks(); perkDeferredAt = pendingLevelUps; }
                else if (pendingLevelUps > 0) OpenPerkPicker();
            }
            // solo: Megabonk flow - the picker pops on its own and the world freezes while you choose
            bool solo = !Net.NONetSession.IsHost && !Net.NONetSession.IsClient;
            if (perkFrozen && !NOUI.Instance.PerkOpen)
            {
                perkFrozen = false;
                // back to full speed, not to whatever the clock read when the picker opened: a kill's hit-stop or a
                // skill beat caught mid-way would otherwise become the speed the run continues at
                if (Mathf.Approximately(Time.timeScale, 0f)) Time.timeScale = 1f;
            }
            if (solo && (!AutoTest || HasArg("-autotest-freezetest")) && inPlay && pendingLevelUps > perkDeferredAt && !NOUI.Instance.PerkOpen && !NOUI.Instance.ShopOpen && !chestSpinning && Time.timeScale > 0f && !Player.IsDead)
            {
                perkAutoDelay += NOTime.Delta;
                if (perkAutoDelay > 0.45f)
                {
                    perkAutoDelay = 0f;
                    OpenPerkPicker();
                    Time.timeScale = 0f;
                    perkFrozen = true;
                }
            }
            else perkAutoDelay = 0f;
            if (pendingLevelUps < perkDeferredAt) perkDeferredAt = pendingLevelUps;
            if (AutoTest && !HasArg("-autotest-freezetest") && inPlay && pendingLevelUps > 0 && !levelUpBusy && !NOUI.Instance.ShopOpen && !NOUI.Instance.PerkOpen && !chestSpinning)
                StartCoroutine(LevelUpRoutine());

            if (State == GameState.Ready || State == GameState.Wave || State == GameState.Cleared) playTime += Time.deltaTime;
            if (!Net.NONetSession.IsClient)
            {
                NOFlowField.Tick(Time.deltaTime);
                // horde units wedged somewhere for a while re-emerge on the spawn ring (a few checks per frame)
                if (State == GameState.Wave && Alive.Count > 0)
                {
                    int relocated = 0;
                    for (int k = 0; k < 12 && relocated < 1; k++)
                    {
                        stuckScan = (stuckScan + 1) % Alive.Count;
                        var se = Alive[stuckScan];
                        if (se != null && !se.IsDead && se.LiteStuck && FindSpawnPoint(se.Kind, out var sspot)) { se.Relocate(sspot); relocated++; }
                    }
                }
            }
            if (State == GameState.Wave && !Net.NONetSession.IsClient && spawnQueue.Count == 0 && swarmLeft == 0 && Alive.Count > 0 && Alive.Count <= 4)
            {
                if (!stragglerCall) { stragglerCall = true; stragglerRelocate = 5f; NOUI.Instance.Toast($"잔당 {Alive.Count} — 놈들이 달려온다!", NOUI.Amber); }
                foreach (var e in Alive) if (e != null) e.Hurry();
                // horde units that can't find a way (other street level, dead-end) burst out of the ground near the squad instead
                stragglerRelocate -= Time.deltaTime;
                if (stragglerRelocate <= 0f)
                {
                    stragglerRelocate = 5f;
                    foreach (var e in Alive.ToArray())
                    {
                        if (e == null || e.IsDead || !e.Lite) continue;
                        NearestPlayer(e.transform.position, out float d);
                        if ((d > 16f || e.LiteStuck) && FindSpawnPoint(e.Kind, out var spot)) e.Relocate(spot);
                    }
                }
            }
            else if (State != GameState.Wave) stragglerCall = false;
            // co-op client: the host runs the director; state arrives via ApplyRemoteState
            if (Net.NONetSession.IsClient) return;
            wipeCheck -= Time.deltaTime;
            if (wipeCheck <= 0f && (State == GameState.Wave || State == GameState.Ready || State == GameState.Cleared))
            {
                wipeCheck = 0.5f;
                if (StandingCount == 0) { NOUI.Instance.Banner(Solo ? "작전 실패" : "분대 전멸", Solo ? "요원이 쓰러졌습니다" : "모든 요원이 쓰러졌습니다", NOUI.Red); StartCoroutine(EndRoutine(false)); }
            }

            switch (State)
            {
                case GameState.Ready:
                    if (!NOUI.Instance.ShopOpen) StateTimer -= Time.deltaTime;
                    if (NOInput.SkipReadyPressed && StateTimer > 1f)
                    {
                        int bonus = Mathf.RoundToInt(StateTimer * 4f);
                        AddCredits(bonus, false);
                        NOUI.Instance.Toast($"조기 출격 보너스 +{bonus} CR", NOUI.Cyan);
                        StateTimer = 0f;
                    }
                    if (StateTimer <= 0f) BeginWave();
                    break;
                case GameState.Wave:
                    StateTimer += Time.deltaTime;
                    if (spawnRoutine == null && swarmRoutine == null && spawnQueue.Count == 0 && Alive.Count == 0) WaveCleared();
                    break;
            }
        }

        // ---------------------------------------------------------------- flow

        void EnterTitle()
        {
            SetState(GameState.Title);
            NOInput.Blocked = true;
            Player.SetControlEnabled(false);
            NOTitleCamera.Instance.Begin();
            NOAudio.Instance.PlayMusic(NOConfig.Instance.musicCalm, 0.55f);
            NOUI.Instance.ShowTitle();
        }

        public void StartGame()
        {
            NOWaveEvents.Clear();
            broodSpawned = false;
            nextMilestone = 0;
            NOQuests.ResetRun();
            NODamage.Reset();
            Rerolls = 2;
            Banishes = 1;
            if (AutoTest)
            {
                var args = Environment.GetCommandLineArgs();
                int ci = Array.IndexOf(args, "-autotest-class");
                if (ci >= 0 && ci + 1 < args.Length) SelectedClass = NOClasses.Parse(args[ci + 1], SelectedClass);
            }
            if (AutoTest && HasArg("-autotest-endless")) Mode = GameMode.Endless;
            NOWaves.Source = Mode == GameMode.Endless ? (IWaveSource)new EndlessWaves(UnityEngine.Random.Range(1, 99999)) : new CampaignWaves();
            NOStages.ApplyAtmosphere();
            if (AutoTest)
            {
                var a2 = Environment.GetCommandLineArgs();
                int si = Array.IndexOf(a2, "-autotest-startwave");
                if (si >= 0 && si + 1 < a2.Length && int.TryParse(a2[si + 1], out int sw)) WaveIndex = Mathf.Max(-1, sw - 2);
            }
            NOClasses.Apply(SelectedClass, Player, this);
            NOMeta.ApplyRun(Player, this);
            if (PendingNet != Net.NetRole.Offline && !Net.NONetSession.Online)
                Net.NONetSession.Create(PendingNet).Begin(PendingNet == Net.NetRole.Host ? "0.0.0.0" : PendingAddress, Net.NONetSession.DefaultPort);
            else if (Net.NONetSession.Instance != null && Net.NONetSession.IsHost)
                Net.NONetSession.Instance.SetLocalClass(SelectedClass);
            NOUI.Instance.HideTitle();
            SetState(GameState.Intro);
            StartCoroutine(IntroRoutine());
        }

        IEnumerator IntroRoutine()
        {
            yield return NOTitleCamera.Instance.FlyTo(Player.CameraTransform, AutoTest && !HasArg("-autotest-trailer") ? 0.2f : 2.2f);
            NOTitleCamera.Instance.End();
            NOInput.Blocked = false;
            Player.SetControlEnabled(true);
            NOUI.Instance.ShowHud(true);
            if (NOArena.IsMegacity)
                NOUI.Instance.Banner(NOStages.Current.name, Endless ? $"무한 모드 — 쓰러질 때까지 사냥하라 (최고 기록 WAVE {BestEndlessWave:00})" : "7개 웨이브를 살아남고 빌드를 완성하라", NOStages.Current.accent);
            else
                NOUI.Instance.Banner("방어 개시", Endless ? $"무한 모드 — 코어가 버티는 한 끝없이 (최고 기록 WAVE {BestEndlessWave:00})" : "중앙 코어를 7개 웨이브 동안 지켜내세요", NOUI.Cyan);
            if (Net.NONetSession.IsClient) SetState(GameState.Ready);   // host drives the waves
            else BeginReady(FirstReadyTime);
            NOUI.Instance.PlayBriefing();   // the first radio lines follow it
        }

        void BeginReady(float duration)
        {
            SetState(GameState.Ready);
            StateTimer = AutoTest ? 8f : duration;
            int next = WaveIndex + 1;
            for (int g = 0; g < 4; g++) ActiveGates[g] = false;
            foreach (var gate in NOWaves.Source.Get(next).gates) ActiveGates[(int)gate] = true;
            NOAudio.Instance.PlayMusic(NOConfig.Instance.musicCalm, 0.45f);
        }

        void BeginWave()
        {
            WaveIndex++;
            var wave = CurrentWave;
            SetState(GameState.Wave);
            StateTimer = 0f;
            if (NOUI.Instance.ShopOpen) NOUI.Instance.CloseShop();
            spawnQueue.Clear();
            broodSpawned = false;
            foreach (var k in NOWaves.BuildSpawnList(wave, rng)) spawnQueue.Enqueue(k);
            if (!Net.NONetSession.IsClient)
            {
                var ev = NOWaveEvents.Roll(rng, WaveIndex, wave.boss || NOWaves.Source.IsFinal(WaveIndex));
                swarmMult = ev == NOWaveEvents.Kind.Swarm ? 1.6f : 1f;
                if (ev == NOWaveEvents.Kind.Swarm)
                    for (int i = 0; i < wave.Total * 2 / 5; i++) spawnQueue.Enqueue(i % 2 == 0 ? EnemyKind.Runner : EnemyKind.Crawler);
                if (ev != NOWaveEvents.Kind.None) StartCoroutine(AnnounceEvent(ev));
            }
            for (int g = 0; g < 4; g++) ActiveGates[g] = false;
            foreach (var gate in wave.gates) ActiveGates[(int)gate] = true;
            NOUI.Instance.Banner(wave.title, wave.subtitle, NOUI.Red);
            NOAudio.Instance.PlayUI(NOConfig.Instance.waveStart, 0.9f);
            var cfgM = NOConfig.Instance;
            AudioClip combat = cfgM.musicCombat;
            if ((NOWaves.Source.IsFinal(WaveIndex) || wave.boss) && cfgM.musicBoss != null) combat = cfgM.musicBoss;
            else if (cfgM.musicCombatTracks != null && cfgM.musicCombatTracks.Length > 0) combat = cfgM.musicCombatTracks[(WaveIndex / 2 + NOStages.Current.musicOffset) % cfgM.musicCombatTracks.Length];
            NOAudio.Instance.PlayMusic(combat, 0.5f);
            NOAmbience.Instance.SetGateAlarm(ActiveGates);
            NOComms.Instance.OnWaveStart(wave, WaveIndex);
            NOEnvironment.Instance.OpenGates(ActiveGates);
            spawnRoutine = StartCoroutine(SpawnRoutine(wave));
            if (swarmRoutine != null) StopCoroutine(swarmRoutine);
            swarmRoutine = null;
            swarmLeft = 0;
            if (wave.swarm > 0 && !Net.NONetSession.IsClient)
            {
                // co-op: every unit is replicated, so the host streams a leaner (but still huge) horde
                float coop = Net.NONetSession.IsHost ? 0.5f : 1f;
                swarmLeft = Mathf.RoundToInt(wave.swarm * coop * swarmMult * HeatSwarm);
                swarmRoutine = StartCoroutine(SwarmRoutine(wave, Mathf.RoundToInt(wave.swarmMax * coop)));
            }
            WaveTotal = spawnQueue.Count + swarmLeft;
        }

        // threat level also thickens the horde (+15 % per level)
        public static float HeatSwarm => 1f + 0.15f * Heat;   // up to +75% horde at tier 5

        IEnumerator SwarmRoutine(WaveDef wave, int cap)
        {
            yield return new WaitForSeconds(2f);
            float t0 = Time.time;
            int startLeft = swarmLeft;
            // from wave 2 on: one HORDE SURGE per wave somewhere in the middle third - the street floods for ~10 s
            bool surgeDone = WaveIndex < 1;
            float surgeAt = 0.35f + (float)rng.NextDouble() * 0.3f;
            float surgeUntil = -1f;
            while (swarmLeft > 0 && State == GameState.Wave)
            {
                if (!surgeDone && swarmLeft <= startLeft * (1f - surgeAt))
                {
                    surgeDone = true;
                    surgeUntil = Time.time + 10f;
                    NOUI.Instance.Banner("대규모 습격", "놈들이 쏟아진다 — 범위 스킬을 아끼지 마라!", new Color(1f, 0.25f, 0.15f));
                    NOAudio.Instance.PlayUI(NOConfig.Instance.alarm, 0.7f);
                    Player?.AddShake(0.4f);
                    AutoShot?.Invoke("horde_surge");
                    for (int k = 0; k < 4 && swarmLeft > 0; k++)
                    {
                        int burst = Mathf.Min(swarmLeft, 10 + WaveIndex * 2);
                        swarmLeft -= Mathf.Max(1, SpawnPack(wave.swarmKinds[rng.Next(wave.swarmKinds.Length)], burst, wave.healthScale));
                    }
                    if (swarmLeft < 0) swarmLeft = 0;
                }
                bool surging = Time.time < surgeUntil;
                if (FodderAlive >= cap * (surging ? 1.4f : 1f)) { yield return new WaitForSeconds(0.2f); continue; }
                // the flow ramps up over the first 25 s of a wave
                float ramp = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((Time.time - t0) / 20f));
                int batch = Mathf.Min(swarmLeft, cap - FodderAlive, 5 + rng.Next(4 + Mathf.Min(12, WaveIndex * 2)));
                var kind = wave.swarmKinds[rng.Next(wave.swarmKinds.Length)];
                int made = SpawnPack(kind, batch, wave.healthScale);
                swarmLeft -= Mathf.Max(made, 1);
                if (swarmLeft < 0) swarmLeft = 0;
                yield return new WaitForSeconds(Mathf.Max(0.08f, batch / (wave.swarmRate * ramp * (surging ? 2.5f : 1f))) * ((float)rng.NextDouble() * 0.5f + 0.75f));
            }
            swarmLeft = 0;
            swarmRoutine = null;
        }

        public void DebugHoldReady() => StateTimer = 999f;
        public void DebugHoldReady(float seconds) => StateTimer = seconds;   // autotest: hand back the countdown it paused

        // a pack of horde fodder bursts out of the ground around one ring point
        public int SpawnPack(EnemyKind kind, int count, float healthScale)
        {
            if (!FindSpawnPoint(kind, out Vector3 spot)) return 0;
            return SpawnPackAt(kind, count, healthScale, spot);
        }

        public int SpawnPackAt(EnemyKind kind, int count, float healthScale, Vector3 spot)
        {
            int made = 0;
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.4f + (float)rng.NextDouble();
                float r = 0.6f + 0.55f * Mathf.Sqrt(i) + (float)rng.NextDouble() * 0.6f;
                Vector3 p = spot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (NOFlowField.Ready) { if (!NOFlowField.Snap(p + Vector3.up * 0.5f, out p)) p = spot; }
                var enemy = NOEnemy.Create(kind, p, System.Array.Empty<Vector3>(), healthScale, 1);
                enemy.BeginRise(false);
                if (enemy.Fodder && rng.NextDouble() < 0.008) enemy.MakeGolden();
                RegisterAlive(enemy);
                GameEvents.RaiseEnemySpawned(enemy);
                made++;
            }
            SwarmSpawned += made;
            if (made > 0) IntroduceKind(kind);
            NOFx.Instance.Burst(spot + Vector3.up * 0.2f, new Color(0.25f, 0.2f, 0.16f), 18);
            NOFx.Instance.Impact(spot + Vector3.up * 0.05f, Vector3.up, false);
            if (Time.time - lastSpawnFlash > 0.4f)
            {
                lastSpawnFlash = Time.time;
                NOFx.Instance.FlashLight(spot + Vector3.up * 1f, new Color(1f, 0.25f, 0.1f), 2.5f, 8f, 0.3f);
            }
            return made;
        }

        IEnumerator AnnounceEvent(NOWaveEvents.Kind ev)
        {
            yield return new WaitForSeconds(2.6f);   // after the wave banner
            NOWaveEvents.Announce(ev);
        }

        // pack centres for SpawnSpread.Packs / Mixed (re-rolled per wave)
        readonly List<Vector3> packCentres = new List<Vector3>();
        WaveDef packWave;

        // Megabonk-style spawn ring: enemies rise on a band around a player (never on top of anyone,
        // never right behind the camera). The wave's SpawnSpread only changes the pattern on the ring:
        //   Ring     random angles in front / to the sides
        //   Surround evenly stepped angles all the way round (the circle closes in), a bit further out
        //   Packs    2-3 tight groups on the ring
        //   Far      a wider band, time to line up shots
        public const float SpawnMinDistance = 18f;
        float ringStep;
        public int RingSpawns, RelaxedSpawns, GateSpawns;

        bool FindSpawnPoint(EnemyKind kind, out Vector3 spot)
        {
            spot = Vector3.zero;
            var w = CurrentWave;
            var anchors = new List<NOPawn>();
            foreach (var p in Pawns) if (p != null && !p.IsDead) anchors.Add(p);
            if (anchors.Count == 0 || w == null) return false;
            if (packWave != w)
            {
                packWave = w;
                packCentres.Clear();
            }
            var spread = w.spread == SpawnSpread.Mixed ? (SpawnSpread)rng.Next(4) : w.spread;
            float rMin, rMax;
            switch (spread)
            {
                case SpawnSpread.Surround: rMin = 26f; rMax = 31f; break;
                case SpawnSpread.Far: rMin = 32f; rMax = 42f; break;
                default: rMin = 22f; rMax = 30f; break;
            }
            if (kind == EnemyKind.Titan) { rMin = 38f; rMax = 46f; }
            // 24 strict tries, then 16 relaxed ones (any angle, wider band, bigger navmesh search):
            // dense blocks can swallow most ring points, and a gate spawn 170 m away stalls the wave
            for (int attempt = 0; attempt < 40; attempt++)
            {
                bool relaxed = attempt >= 24;
                if (relaxed) { rMin = SpawnMinDistance + 2f; rMax = 40f; }
                var pawn = anchors[rng.Next(anchors.Count)];
                Vector3 anchor = pawn.transform.position;
                Vector3 fwd = pawn.transform.forward; fwd.y = 0f;
                float baseYaw = fwd.sqrMagnitude > 0.01f ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg : 0f;
                float rel;   // degrees from the pawn's facing
                if (spread == SpawnSpread.Surround)
                {
                    ringStep += 137.5f;   // golden-angle steps spread the circle evenly
                    rel = Mathf.Repeat(ringStep, 360f) - 180f;
                }
                else if (spread == SpawnSpread.Packs)
                {
                    if (packCentres.Count < 3 || rng.NextDouble() < 0.03)
                    {
                        if (packCentres.Count >= 3) packCentres.RemoveAt(0);
                        packCentres.Add(new Vector3((float)(rng.NextDouble() * 140.0 - 70.0), 0f, 0f));   // x = angle
                    }
                    rel = packCentres[rng.Next(packCentres.Count)].x + (float)(rng.NextDouble() * 24.0 - 12.0);
                }
                else rel = (float)(rng.NextDouble() * 140.0 - 70.0);
                // FPS fairness: spawns sit in the forward 140 degrees; only Surround waves (and relaxed retries) use the flanks,
                // and anything outside the view cone is pushed further out so you hear / see it coming
                if (relaxed) rel = (float)(rng.NextDouble() * 260.0 - 130.0);
                bool offView = Mathf.Abs(Mathf.DeltaAngle(0f, rel)) > 60f;
                float a = (baseYaw + rel) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(rMin, rMax, (float)rng.NextDouble()) + (offView ? 10f : 0f);
                Vector3 cand = anchor + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                if (Mathf.Abs(cand.x) > NOArena.MapHalf - 6f || Mathf.Abs(cand.z) > NOArena.MapHalf - 6f) continue;
                if (!UnityEngine.AI.NavMesh.SamplePosition(cand + Vector3.up * 2f, out var hit, relaxed ? 9f : 5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (Mathf.Abs(hit.position.y - anchor.y) > (relaxed ? 14f : 10f)) continue;
                bool tooClose = false;
                foreach (var p in anchors) if ((p.transform.position - hit.position).sqrMagnitude < SpawnMinDistance * SpawnMinDistance) { tooClose = true; break; }
                if (tooClose) continue;
                spot = hit.position + Vector3.up * 0.1f;
                if (relaxed) RelaxedSpawns++; else RingSpawns++;
                return true;
            }
            GateSpawns++;
            return false;
        }

        IEnumerator SpawnRoutine(WaveDef wave)
        {
            yield return new WaitForSeconds(1.5f);
            int gateCursor = 0;
            while (spawnQueue.Count > 0)
            {
                if (State != GameState.Wave) break;
                if (Alive.Count - FodderAlive >= wave.maxAlive)
                {
                    yield return new WaitForSeconds(0.25f);
                    continue;
                }
                var kind = spawnQueue.Dequeue();
                Gate gate = wave.gates[gateCursor % wave.gates.Length];
                gateCursor += 1 + (rng.Next(3) == 0 ? 1 : 0);
                var spawned = SpawnEnemy(kind, gate, wave.healthScale);
                bool broodWave = NOWaves.Source.IsFinal(WaveIndex) || (Endless && (WaveIndex + 1) % 10 == 0);
                if (kind == EnemyKind.Titan && broodWave && !broodSpawned && spawned != null)
                {
                    // the campaign finale gets its own boss: the Brood Mother
                    broodSpawned = true;
                    spawned.MakeBroodMother();
                    NOUI.Instance.Banner("브루드 마더", "최종 개체 출현 — 산성 탄막과 새끼를 피하라", new Color(0.6f, 1f, 0.25f));
                    NOAudio.Instance.PlayUI(NOConfig.Instance.alarm, 1f);
                    NOComms.Instance.Say(Speaker.Raven, "저게 이 구역 감염의 근원이다. 브루드 마더… 저것만 쓰러뜨리면 끝난다!", 3);
                }
                else if (kind == EnemyKind.Mech && spawned != null)
                {
                    NOUI.Instance.Toast("경고 — 중장갑 메크 출현: 포격을 피하며 다리를 노려라", NOUI.Red);
                    NOAudio.Instance.PlayUI(NOConfig.Instance.alarm, 0.6f);
                }
                else if (kind == EnemyKind.Titan)
                {
                    NOUI.Instance.Banner("경고", "타이탄급 감염체가 " + GateKorean(gate) + " 게이트에서 접근 중", NOUI.Red);
                    NOAudio.Instance.PlayUI(NOConfig.Instance.alarm, 0.9f);
                    NOComms.Instance.OnTitan(gate);
                }
                float jitter = (float)rng.NextDouble() * 0.4f + 0.8f;
                yield return new WaitForSeconds(wave.spawnInterval * jitter);
            }
            spawnRoutine = null;
        }

        // scripted spawn at a point (altars): rises out of the ground, optional elite affix
        public NOEnemy SpawnAt(EnemyKind kind, Vector3 pos, float healthScale, EnemyAffix affix)
        {
            var enemy = NOEnemy.Create(kind, pos, System.Array.Empty<Vector3>(), healthScale, 1);
            enemy.BeginRise();
            if (affix != EnemyAffix.None) enemy.MakeElite(affix);
            RegisterAlive(enemy);
            GameEvents.RaiseEnemySpawned(enemy);
            IntroduceKind(kind);
            return enemy;
        }

        // first sighting of each new monster: one radio line that teaches how to read / beat it
        void IntroduceKind(EnemyKind kind)
        {
            var c = NOComms.Instance;
            if (c == null) return;
            switch (kind)
            {
                case EnemyKind.Spider: c.SayOnce("intro_spider", Speaker.Mina, "변이 거미 떼야! 낮게 깔려서 빨라. 범위 스킬로 쓸어버려!"); break;
                case EnemyKind.Bat: c.SayOnce("intro_bat", Speaker.Mina, "박쥐 떼가 건물 위로 날아와. 벽 뒤에 숨어도 소용없어!"); break;
                case EnemyKind.Hound: c.SayOnce("intro_hound", Speaker.Raven, "감염견이다. 가까워지면 달려든다 — 거리를 유지해!"); break;
                case EnemyKind.Sentry: c.SayOnce("intro_sentry", Speaker.Raven, "보안 로봇이 탄을 쏜다. 빨간 조준선이 보이면 옆으로 피해!"); break;
                case EnemyKind.Drone: c.SayOnce("intro_drone", Speaker.Mina, "공격 드론 접근! 위에서 돌면서 쏴. 먼저 떨어뜨려!"); break;
                case EnemyKind.Mech: c.SayOnce("intro_mech", Speaker.Raven, "중장갑 메크다. 연속 포격 전에 조준선이 뜬다 — 엄폐하고 측면을 쳐!"); break;
                case EnemyKind.Stalker: c.SayOnce("intro_stalker", Speaker.Mina, "스토커가 번쩍이면 돌진해 와! 그 순간 옆으로 빠져!"); break;
                case EnemyKind.Wraith: c.SayOnce("intro_wraith", Speaker.Mina, "글리치 해골이 날아와서 터져! 닿기 전에 쏴 버려!"); break;
            }
        }

        public NOEnemy SpawnEnemy(EnemyKind kind, Gate gate, float healthScale)
        {
            var route = Arena.routes[(int)gate];
            NOEnemy enemy;
            if (FindSpawnPoint(kind, out Vector3 spot))
            {
                // survival: the infected claw their way up out of the ground around the squad
                enemy = NOEnemy.Create(kind, spot, System.Array.Empty<Vector3>(), healthScale, 1);
                enemy.BeginRise();
            }
            else
            {
                Vector3 origin = route[0];
                Vector3 outward = new Vector3(origin.x, 0f, origin.z).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, outward);
                Vector3 pos = origin + side * UnityEngine.Random.Range(-4.5f, 4.5f) + Vector3.up * 0.2f;
                enemy = NOEnemy.Create(kind, pos, route, healthScale, 1);
            }
            Vector3 pos2 = enemy.transform.position;
            var wdef = CurrentWave;
            if (wdef != null && wdef.eliteChance > 0f && kind != EnemyKind.Titan && rng.NextDouble() < wdef.eliteChance * HeatElite * NOWaveEvents.EliteMult)
                enemy.MakeElite((EnemyAffix)(1 << rng.Next(3)));
            if (Time.time - lastSpawnFlash > 0.4f)
            {
                lastSpawnFlash = Time.time;
                NOFx.Instance.FlashLight(pos2 + Vector3.up * 1f, new Color(1f, 0.25f, 0.1f), 2.5f, 8f, 0.3f);
            }
            RegisterAlive(enemy);
            GameEvents.RaiseEnemySpawned(enemy);
            return enemy;
        }

        void WaveCleared()
        {
            NOWaveEvents.Clear();
            int bonus = 250 + 100 * (WaveIndex + 1);
            AddCredits(bonus, false);
            NOAudio.Instance.PlayUI(NOConfig.Instance.waveClear, 0.9f);
            NOAmbience.Instance.SetGateAlarm(new bool[4]);
            foreach (var t in Turrets) t.RepairFull();
            Player.RespawnIfOut();
            Player.Weapons.RefillOnRespawn();
            NOPickup.VacuumAll();
            NOEnvironment.Instance.CloseGates();
            if (NOWaves.Source.IsFinal(WaveIndex))
            {
                StartCoroutine(EndRoutine(true));
                return;
            }
            if (Endless && WaveIndex + 1 > BestEndlessWave) BestEndlessWave = WaveIndex + 1;
            SetState(GameState.Cleared);
            NOComms.Instance.OnWaveClear(WaveIndex);
            NOUI.Instance.Banner($"{CurrentWave.title} CLEAR", $"웨이브 보상 +{bonus} CR", NOUI.Green);
            StartCoroutine(PerkRoutine());
        }

        IEnumerator PerkRoutine()
        {
            // perks now come from levelling up (collect the EXP shards dropped by the infected)
            yield return new WaitForSeconds(AutoTest ? 0.5f : 3f);
            if (AutoTest) while (levelUpBusy || pendingLevelUps > 0) yield return null;
            BeginReady(ReadyTime);
        }

        // squad wipe check (host / single player): everybody downed or bled out -> game over
        public void OnPlayerDowned(NOPlayer p)
        {
            if (Net.NONetSession.IsClient) return;
            StartCoroutine(CheckWipe());
        }

        float wipeCheck;
        public int StandingCount
        {
            get { int n = 0; foreach (var pw in Pawns) if (pw != null && !pw.IsDead) n++; return n; }
        }

        IEnumerator CheckWipe()
        {
            yield return new WaitForSeconds(0.6f);
            if (State == GameState.Defeat || State == GameState.Victory) yield break;
            if (StandingCount == 0)
            {
                NOUI.Instance.Banner(Solo ? "작전 실패" : "분대 전멸", Solo ? "요원이 쓰러졌습니다" : "모든 요원이 쓰러졌습니다", NOUI.Red);
                StartCoroutine(EndRoutine(false));
            }
        }

        public void OnCoreDestroyed()
        {
            if (State == GameState.Defeat || State == GameState.Victory) return;
            StartCoroutine(EndRoutine(false));
        }

        IEnumerator EndRoutine(bool victory)
        {
            NOSave.Flush();
            SetState(victory ? GameState.Victory : GameState.Defeat);
            NOComms.Instance.OnEnd(victory);
            if (spawnRoutine != null) StopCoroutine(spawnRoutine);
            spawnRoutine = null;
            spawnQueue.Clear();
            if (swarmRoutine != null) StopCoroutine(swarmRoutine);
            swarmRoutine = null;
            swarmLeft = 0;
            if (NOUI.Instance.ShopOpen) NOUI.Instance.CloseShop();
            if (victory)
            {
                NOUI.Instance.Banner("방어 성공", "모든 웨이브를 막아냈습니다", NOUI.Cyan);
                foreach (var e in Alive.ToArray()) e.Kill(false);
            }
            else
            {
                if (NOArena.IsMegacity) NOUI.Instance.Banner(Solo ? "작전 실패" : "분대 전멸", Solo ? "요원이 쓰러졌습니다" : "분대가 전멸했습니다", NOUI.Red);
                else NOUI.Instance.Banner("코어 파괴", "스팀 아크 코어가 파괴되었습니다", NOUI.Red);
                NOAudio.Instance.PlayUI(NOConfig.Instance.alarm, 1f);
            }
            NOAudio.Instance.PlayMusic(victory ? (NOConfig.Instance.musicVictory ?? NOConfig.Instance.musicCalm) : NOConfig.Instance.musicDefeat, 0.55f);
            float t = 0f;
            while (t < 2.5f)
            {
                t += NOTime.Delta;
                Time.timeScale = Mathf.Lerp(1f, 0.25f, t / 2.5f);
                yield return null;
            }
            Time.timeScale = 0f;
            Player.SetControlEnabled(false);
            NOUI.Instance.ClosePerks();
            NOInput.Blocked = true;
            SetCursor(true);
            NOMeta.GrantRun(this, victory);
            NOQuests.EndRun();
            NOUI.Instance.ShowResult(victory);
            if (AutoTest) NOAutoTest.Instance?.OnGameEnded(victory);
        }

        // ---------------------------------------------------------------- economy

        public void AddExp(float amount)
        {
            Exp += amount * Player.Stats.xpMult;
            bool leveled = false;
            while (Exp >= ExpToNext)
            {
                leveled = true;
                Exp -= ExpToNext;
                Level++;
                pendingLevelUps++;
                if (!AutoTest) NOUI.Instance.Toast("LEVEL UP!  [T] 강화 선택", new Color(0.45f, 1f, 0.85f));
            }
            if (leveled) LevelUpShockwave();
        }

        // Megabonk-style level-up pop: a ring that shoves the crowd back and stings them
        static readonly NOEnemy[] lvlBuf = new NOEnemy[128];
        void LevelUpShockwave()
        {
            if (Player == null || Player.IsDead) return;
            Vector3 c = Player.transform.position;
            int n = NOSpatialGrid.Query(c, 8f, lvlBuf);
            for (int i = 0; i < n; i++)
            {
                var e = lvlBuf[i];
                if (e == null || e.IsDead) continue;
                e.Knockback(e.transform.position - c, 14f);
                NODamage.Source = "레벨업 충격파";
                e.TakeDamage(30f * Player.Stats.damageMult, e.AimPoint, (e.transform.position - c).normalized, true, false, false);
            }
            NOFx.Instance.LevelUpRing(c);
            NOAudio.Instance.PlayUIPitched(NOSynth.LevelUpArp(), 0.55f, 1f);
        }

        int explodesFrame, explodesCount;

        // shrines / events: bank a free upgrade (opened with [T] like a normal level-up)
        public void GrantLevelUp()
        {
            pendingLevelUps++;
        }

        void OpenPerkPicker()
        {
            NOComms.Instance?.SayOnce("reroll", Speaker.Mina, "카드가 별로면 R로 리롤, Shift+숫자로 아예 제외해버려.", 1);
            if (offeredPerks == null) offeredPerks = NOPerks.Roll(3, rng);
            // -autotest-build: the bot takes the first card, so the card a player after damage would take goes first
            if (AutoTest && HasArg("-autotest-build"))
            {
                int Rank(PerkDef p) => p.cat == PerkCat.Weapon ? 0 : p.id == "t_dmg" ? 1 : p.cat == PerkCat.Skill ? 2 : 3;
                offeredPerks.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            }
            NOUI.Instance.ShowPerks(offeredPerks, OnPerkPicked, $"남은 선택 {pendingLevelUps}");
        }

        public void RerollPerks()
        {
            if (Rerolls <= 0 || offeredPerks == null) { NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.6f); return; }
            Rerolls--;
            offeredPerks = NOPerks.Roll(3, rng);
            NOAudio.Instance.PlayUIPitched(NOSynth.Tick(), 0.8f, 0.8f);
            OpenPerkPicker();
        }

        public void BanishPerk(PerkDef p)
        {
            if (Banishes <= 0 || offeredPerks == null || p == null) { NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.6f); return; }
            Banishes--;
            NOPerks.Banished.Add(p.id);
            NOUI.Instance.Toast($"제외: {p.title} — 이번 판에 다시 나오지 않습니다", new Color(1f, 0.45f, 0.45f));
            offeredPerks = NOPerks.Roll(3, rng);
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.7f);
            OpenPerkPicker();
        }

        void OnPerkPicked(PerkDef p)
        {
            NOPerks.Apply(p);
            offeredPerks = null;
            pendingLevelUps = Mathf.Max(0, pendingLevelUps - 1);
            // more banked level-ups: roll the next set straight away
            if (pendingLevelUps > 0 && !AutoTest) OpenPerkPicker();
        }

        // autotest bot: open the picker, capture it once, take the first card
        IEnumerator LevelUpRoutine()
        {
            levelUpBusy = true;
            yield return new WaitForSeconds(0.25f);
            OpenPerkPicker();
            if (!perkCaptured && NOAutoTest.Instance != null)
            {
                perkCaptured = true;
                yield return NOAutoTest.Instance.CapturePerks();
            }
            NOUI.Instance.PickFirstPerk();
            levelUpBusy = false;
        }

        public void AddCredits(int amount, bool applyMult = true)
        {
            if (applyMult) amount = Mathf.RoundToInt(amount * creditMult);
            Credits += amount;
            creditsEarned += Mathf.Max(0, amount);
            CreditsChanged?.Invoke(Credits);
        }

        public bool TrySpend(int amount)
        {
            if (Credits < amount)
            {
                NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.7f);
                NOUI.Instance.Toast("크레딧이 부족합니다", NOUI.Red);
                return false;
            }
            Credits -= amount;
            CreditsChanged?.Invoke(Credits);
            return true;
        }

        // ---------------------------------------------------------------- alive registry (O(1) add / remove)
        void RegisterAlive(NOEnemy e)
        {
            e.AliveIndex = Alive.Count;
            Alive.Add(e);
            if (e.Fodder) FodderAlive++;
        }

        void UnregisterAlive(NOEnemy e)
        {
            int i = e.AliveIndex;
            if (i < 0 || i >= Alive.Count || Alive[i] != e)
            {
                i = Alive.IndexOf(e);
                if (i < 0) return;
            }
            int last = Alive.Count - 1;
            var moved = Alive[last];
            Alive[i] = moved;
            if (moved != null) moved.AliveIndex = i;
            Alive.RemoveAt(last);
            e.AliveIndex = -1;
            if (e.Fodder) FodderAlive = Mathf.Max(0, FodderAlive - 1);
        }

        public void RegisterReplica(NOEnemy e) => RegisterAlive(e);

        public NOPawn NearestPawn(Vector3 pos, out float distance)
        {
            NOPawn best = null;
            distance = float.MaxValue;
            foreach (var p in Pawns)
            {
                if (p == null || p.IsDead) continue;
                float d = (p.transform.position - pos).sqrMagnitude;
                if (d < distance) { distance = d; best = p; }
            }
            distance = best != null ? Mathf.Sqrt(distance) : float.MaxValue;
            return best;
        }

        // co-op client: mirror the host's director state (waves, timer, core, shared credits)
        public void ApplyRemoteState(GameState state, int wave, float timer, float core01, int credits, int remaining)
        {
            if (State == GameState.Title || State == GameState.Intro || State == GameState.Victory || State == GameState.Defeat) return;
            if (state == GameState.Title || state == GameState.Intro) return;   // host not in the match yet
            remoteRemaining = remaining;
            StateTimer = timer;
            if (Credits != credits) { Credits = credits; CreditsChanged?.Invoke(Credits); }
            if (Core != null) Core.SetHealth01(core01);
            if (state == State && wave == WaveIndex) return;
            WaveIndex = wave;
            SetState(state);
            switch (state)
            {
                case GameState.Wave:
                    var w = CurrentWave;
                    if (w == null) break;
                    for (int g = 0; g < 4; g++) ActiveGates[g] = false;
                    foreach (var gate in w.gates) ActiveGates[(int)gate] = true;
                    NOUI.Instance.Banner(w.title, w.subtitle, NOUI.Red);
                    NOAudio.Instance.PlayUI(NOConfig.Instance.waveStart, 0.9f);
                    NOAudio.Instance.PlayMusic(NOConfig.Instance.musicCombat, 0.5f);
                    NOAmbience.Instance.SetGateAlarm(ActiveGates);
                    NOEnvironment.Instance.OpenGates(ActiveGates);
                    break;
                case GameState.Cleared:
                    Player.RespawnIfOut();
                    NOUI.Instance.Banner($"WAVE {wave + 1:00} CLEAR", "", NOUI.Green);
                    NOAmbience.Instance.SetGateAlarm(new bool[4]);
                    NOEnvironment.Instance.CloseGates();
                    NOPickup.VacuumAll();
                    break;
                case GameState.Ready:
                    NOAudio.Instance.PlayMusic(NOConfig.Instance.musicCalm, 0.45f);
                    break;
                case GameState.Victory:
                case GameState.Defeat:
                    StartCoroutine(EndRoutine(state == GameState.Victory));
                    break;
            }
        }

        // nearest living player (enemy targeting / loot magnet in co-op)
        public NOPlayer NearestPlayer(Vector3 pos, out float distance)
        {
            NOPlayer best = null;
            distance = float.MaxValue;
            foreach (var p in Players)
            {
                if (p == null || p.IsDead) continue;
                float d = (p.transform.position - pos).sqrMagnitude;
                if (d < distance) { distance = d; best = p; }
            }
            distance = best != null ? Mathf.Sqrt(distance) : float.MaxValue;
            return best;
        }

        // Hit stop: a blow that matters (a blade biting, a heavy round, a blast, a kill of note) holds the world for a
        // few frames. Solo only, never sooner than `gap` after the last one, and never on top of a pause, a frozen
        // reward screen or a skill's slow motion (those own the clock).
        float nextHitStop;

        public void HitStop(float seconds, float gap = 0.3f)
        {
            if (!Solo || Paused || NOTime.Now < nextHitStop || !Mathf.Approximately(Time.timeScale, 1f)) return;
            nextHitStop = NOTime.Now + seconds + gap;
            StartCoroutine(HitStopRoutine(seconds));
        }

        IEnumerator HitStopRoutine(float seconds)
        {
            Time.timeScale = 0.05f;
            yield return NOTime.Wait(seconds);
            if (Mathf.Approximately(Time.timeScale, 0.05f)) Time.timeScale = 1f;
        }

        public void OnEnemyKilled(NOEnemy e, bool byPlayer, bool headshot)
        {
            UnregisterAlive(e);
            if (State == GameState.Victory) return;
            kills++;
            if (headshot) headshots++;
            if (!byPlayer) turretKills++;
            if (byPlayer && Player.Stats.lifeOnKill > 0f) Player.Heal(Player.Stats.lifeOnKill);
            if (e.Affix != EnemyAffix.None && !Net.NONetSession.IsClient && !NOAltars.IsChallengeEnemy(e)) NOExploration.Instance?.DropEliteChest(e.transform.position);
            if (e.Kind == EnemyKind.Titan) StartCoroutine(BossPayoff(e.transform.position));
            if (e.Golden && !Net.NONetSession.IsClient) GoldenPayoff(e.transform.position);
            if (byPlayer && (e.Affix != EnemyAffix.None || e.Golden || !e.Fodder && (headshot || e.Kind == EnemyKind.Bruiser || e.Kind == EnemyKind.Mech))) HitStop(0.07f);
            if (byPlayer && nextMilestone < Milestones.Length && kills >= Milestones[nextMilestone])
            {
                int m = Milestones[nextMilestone++];
                int bonus = 40 + m / 10;
                AddCredits(bonus, false);
                NOUI.Instance.Milestone($"{m:N0} KILLS", $"학살 보너스 +{bonus} CR");
                AutoShot?.Invoke("milestone_" + m);
                NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(m >= 1000 ? Rarity.Legendary : Rarity.Epic), 0.7f, 1f);
                NOAudio.Instance.Duck(0.25f, 0.8f);
            }
            if (byPlayer && !Net.NONetSession.IsClient) NOItems.OnKill(e);
            // explosions don't chain off their own kills (a packed horde would detonate end to end)
            if (byPlayer && Player.Stats.explodeOnKill > 0f && NODamage.Source != "처치 폭발" && UnityEngine.Random.value < Player.Stats.explodeOnKill)
            {
                if (explodesFrame != Time.frameCount) { explodesFrame = Time.frameCount; explodesCount = 0; }
                if (explodesCount++ < 5) { var prevSrc = NODamage.Source; NODamage.Source = "처치 폭발"; NOCombat.Explode(e.AimPoint, 3.4f, 36f * Player.Stats.damageMult, true, true); NODamage.Source = prevSrc; }
            }
            if (byPlayer)
            {
                Combo = Time.time - ComboTime < 2.2f ? Combo + 1 : 1;
                ComboTime = Time.time;
                bestCombo = Mathf.Max(bestCombo, Combo);
                if (Combo >= 2) NOUI.Instance.ShowCombo(Combo);
                if (Combo >= 25 && Combo % 25 == 0)
                {
                    // linear, capped: horde streaks run into the hundreds, so milestones pay small and rarely
                    int bonus = Mathf.Min(120, 25 + Combo / 5);
                    AddCredits(bonus, false);
                    // the combo counter already shows the streak: only milestones get a toast
                    if (Combo % 25 == 0) NOUI.Instance.Toast($"{Combo} 연속 처치  +{bonus} CR", NOUI.Amber);
                }
            }
        }

        public void OnEnemyRemoved(NOEnemy e) => UnregisterAlive(e);

        // skill evolution: the screen-shaking moment of a run - shockwave that clears the street, slow-mo, chord
        public void EvolutionMoment(string name, string desc, Color c)
        {
            NOUI.Instance.Banner(name, "스킬 진화 — " + desc, c);
            NOAudio.Instance.Duck(0.35f, 1.2f);
            NOQuests.RunEvolutions++;
            if (Player == null) return;
            Vector3 p = Player.transform.position;
            NOFx.Instance.Shockwave(p, 14f, c);
            NOFx.Instance.Burst(p + Vector3.up, c, 60);
            NOFx.Instance.FlashLight(p + Vector3.up * 1.5f, c, 6f, 14f, 0.6f);
            Player.AddShake(0.7f);
            NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(Rarity.Legendary), 0.9f, 0.85f);
            NOAudio.Instance.PlayUI(NOConfig.Instance.waveClear, 0.6f);
            if (Net.NONetSession.IsClient) return;
            // the new power announces itself: everything nearby takes a hit and is thrown back
            var prev = NODamage.Source;
            NODamage.Source = "진화 충격파";
            foreach (var e in Alive.ToArray())
            {
                if (e == null || e.IsDead) continue;
                Vector3 d = e.transform.position - p;
                if (d.sqrMagnitude > 14f * 14f) continue;
                e.TakeDamage(120f * Player.Stats.damageMult, e.AimPoint, d.normalized, true, false, false);
                e.Knockback(d, 12f);
            }
            NODamage.Source = prev;
            NOGame.AutoShot?.Invoke("evolution");
        }

        // golden husk: a burst of credits and XP gems, a gold flash and a jackpot chime
        void GoldenPayoff(Vector3 pos)
        {
            NOQuests.RunGolden++;
            NOFx.Instance.Burst(pos + Vector3.up, new Color(1f, 0.8f, 0.2f), 40);
            NOFx.Instance.Shockwave(pos, 5f, new Color(1f, 0.8f, 0.25f));
            NOFx.Instance.FlashLight(pos + Vector3.up, new Color(1f, 0.8f, 0.3f), 4f, 10f, 0.4f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = pos + new Vector3(Mathf.Cos(i * 1.05f), 0.6f, Mathf.Sin(i * 1.05f)) * 1.2f;
                NOPickup.Spawn(p, i % 2 == 0 ? PickupKind.Credits : PickupKind.Exp, i % 2 == 0 ? 20 + WaveIndex * 6 : 18 + WaveIndex * 5);
            }
            NOUI.Instance.Toast("JACKPOT — 황금 허스크 처치!", new Color(1f, 0.8f, 0.2f));
            AutoShot?.Invoke("golden_husk");
            NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(Rarity.Legendary), 0.6f, 1.2f);
        }

        public int bossesSlain;
        // autotest hook: moments worth a screenshot (boss telegraph / payoff)
        public static System.Action<string> AutoShot;

        // Megabonk-style boss payoff: freeze-frame slow-mo, gold banner, a fountain of loot and a guaranteed chest
        System.Collections.IEnumerator BossPayoff(Vector3 pos)
        {
            bossesSlain++;
            NOUI.Instance.Banner("타이탄 처치", "보스 처치 — 전리품 폭발!", NORarity.ColorOf(Rarity.Legendary));
            NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(Rarity.Legendary), 0.9f, 1f);
            NOAudio.Instance.PlayUIPitched(NOSynth.LevelUpArp(), 0.6f, 0.8f);
            NOFx.Instance.Shockwave(pos, 14f, NORarity.ColorOf(Rarity.Legendary));
            Player?.AddShake(0.8f);
            bool solo = !Net.NONetSession.IsHost && !Net.NONetSession.IsClient;
            float before = Time.timeScale;
            if (solo && before > 0f) Time.timeScale = before * 0.25f;
            yield return NOTime.Wait(0.45f);
            AutoShot?.Invoke("boss_slain");
            yield return NOTime.Wait(0.45f);
            if (solo && Mathf.Approximately(Time.timeScale, before * 0.25f)) Time.timeScale = before;
            if (Net.NONetSession.IsClient) yield break;
            if (!UnityEngine.AI.NavMesh.SamplePosition(pos, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) hit.position = pos;
            NOExploration.Instance?.DropEliteChest(hit.position + Vector3.right * 1.5f, true);
            int wave = Mathf.Max(1, WaveIndex + 1);
            for (int i = 0; i < 30; i++)
            {
                float a = i * 2.39996f;
                float r = 1.5f + (i % 10) * 0.35f;
                Vector3 p = hit.position + new Vector3(Mathf.Cos(a) * r, 1f, Mathf.Sin(a) * r);
                if (i % 3 == 2) NOPickup.Spawn(p, PickupKind.Credits, 30 + wave * 8);
                else NOPickup.Spawn(p, PickupKind.Exp, 20 + wave * 6);
                if (i % 3 == 0) NOAudio.Instance.PlayUIPitched(NOConfig.Instance.uiHover, 0.35f, 1f + i * 0.03f);
                yield return NOTime.Wait(0.035f);
            }
            yield return NOTime.Wait(0.3f);
            AutoShot?.Invoke("boss_loot");
        }

        // ---------------------------------------------------------------- misc

        public bool CanUseShop => State == GameState.Ready || State == GameState.Cleared;

        // co-op: the menu opens but the world keeps running for everyone
        public bool MenuOpen { get; private set; }

        public void SetPaused(bool paused)
        {
            if (Net.NONetSession.Online)
            {
                MenuOpen = paused;
                Paused = false;
            }
            else
            {
                MenuOpen = false;
                Paused = paused;
                Time.timeScale = paused || NOChestRoll.Freezing || perkFrozen ? 0f : 1f;
            }
            NOInput.Blocked = paused || NOUI.Instance.ShopOpen;
            SetCursor(paused || NOUI.Instance.ShopOpen);
            NOUI.Instance.ShowPause(paused);
            NOAudio.Instance.SetPausedMix(paused);
        }

        public static void SetCursor(bool free)
        {
            if (AutoTest) free = false;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        void SetState(GameState s)
        {
            State = s;
            StateChanged?.Invoke(s);
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            NOInput.Blocked = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void OnApplicationQuit() => NOSave.Flush();

        public void Quit()
        {
            NOSave.Flush();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public static string GateKorean(Gate g)
        {
            switch (g)
            {
                case Gate.North: return "북쪽";
                case Gate.East: return "동쪽";
                case Gate.South: return "남쪽";
                default: return "서쪽";
            }
        }

        public string Rank()
        {
            float score = kills * 4 + headshots * 3 + (State == GameState.Victory ? 1500 : WaveIndex * 180) - deaths * 150;
            if (score > 3600) return "S";
            if (score > 2800) return "A";
            if (score > 1900) return "B";
            if (score > 1000) return "C";
            return "D";
        }
    }

    // The clock that ignores timeScale. Unity's own stays on the wall clock while a video is rendered offline
    // (Time.captureFramerate), which would run every menu and effect timing at whatever speed the capture managed;
    // this one steps with the video's frames then.
    public static class NOTime
    {
        static int baseFrame = -1;
        static float baseTime;

        public static float Delta => Time.captureFramerate > 0 ? 1f / Time.captureFramerate : Time.unscaledDeltaTime;

        public static float Now
        {
            get
            {
                if (Time.captureFramerate <= 0) return Time.unscaledTime;
                if (baseFrame < 0) { baseFrame = Time.frameCount; baseTime = Time.unscaledTime; }
                return baseTime + (Time.frameCount - baseFrame) / (float)Time.captureFramerate;
            }
        }

        public static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Delta) yield return null;
        }
    }

    public static class NOSettings
    {
        public static float Sensitivity = 2f;
        public static float MasterVolume = 0.8f;
        public static float MusicVolume = 0.6f;
        public static float SfxVolume = 1f;
        public static float Fov = 75f;
        public static int PixelLevel = 2;
        public static float Shake = 1f;        // screen-shake scale (comfort option)
        public static bool WorldFx = true;   // SSAO + wet reflections + height fog (graphics option)
        public static bool InvertY;
        public static bool ThirdPerson = true;   // over-the-shoulder camera; V switches to first person and back
        public static float SpeedLines = 1f;
        public static bool DamageNumbers = true;
        public static int ColorAssist;        // 0 off, 1 protan, 2 deutan, 3 tritan (daltonisation in the post pass)
        public static float SubtitleScale = 1f;
        public static readonly string[] ColorAssistNames = { "끔", "적색약 보정", "녹색약 보정", "청색약 보정" };

        static int cbCached = -1;
        static Matrix4x4 cbMatrix = Matrix4x4.identity;
        // daltonisation: C = I + Shift * (I - Simulate), Machado et al. 2009 full-severity simulation matrices
        public static Matrix4x4 ColorAssistMatrix
        {
            get
            {
                if (cbCached == ColorAssist) return cbMatrix;
                cbCached = ColorAssist;
                float[][] sim =
                {
                    null,
                    new[] { 0.152286f, 1.052583f, -0.204868f, 0.114503f, 0.786281f, 0.099216f, -0.003882f, -0.048116f, 1.051998f },
                    new[] { 0.367322f, 0.860646f, -0.227968f, 0.280085f, 0.672501f, 0.047413f, -0.011820f, 0.042940f, 0.968881f },
                    new[] { 1.255528f, -0.076749f, -0.178779f, -0.078411f, 0.930809f, 0.147602f, 0.004733f, 0.691367f, 0.303900f },
                };
                cbMatrix = Matrix4x4.identity;
                if (ColorAssist <= 0 || ColorAssist > 3) return cbMatrix;
                var m = sim[ColorAssist];
                var S = Matrix4x4.identity;
                for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) S[r, c] = m[r * 3 + c];
                var err = Matrix4x4.identity;
                for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) err[r, c] = (r == c ? 1f : 0f) - S[r, c];
                var shift = Matrix4x4.zero;
                shift[1, 0] = 0.7f; shift[1, 1] = 1f; shift[2, 0] = 0.7f; shift[2, 2] = 1f;
                var corr = shift * err;
                for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) cbMatrix[r, c] = (r == c ? 1f : 0f) + corr[r, c];
                cbMatrix[3, 3] = 1f;
                return cbMatrix;
            }
        }
        public static int Quality = 2;        // 0 low, 1 medium, 2 high, 3 ultra
        public static int FpsCap = 3;         // index into FpsCaps
        public static bool VSync;
        public static int ScreenMode;         // 0 borderless, 1 windowed, 2 exclusive
        public static int ResolutionIndex = -1;
        public static readonly int[] FpsCaps = { 30, 60, 120, 144, 165, 240, -1 };
        public static readonly string[] QualityNames = { "낮음", "중간", "높음", "최고" };
        public static readonly string[] ScreenModeNames = { "전체 창", "창 모드", "전체 화면" };

        public static void ApplyPixel()
        {
            NOPixel.Enabled = PixelLevel > 0;
            // -look pixh=1080: the poster key art is shot on a finer grid than the 540p the settings offer
            NOPixel.TargetHeight = (int)NOLook.Get("pixh", PixelLevel == 1 ? 270 : PixelLevel == 2 ? 360 : PixelLevel == 3 ? 450 : 540);
        }

        // unique resolutions (largest refresh per size), smallest first
        public static Resolution[] Resolutions
        {
            get
            {
                var list = new System.Collections.Generic.List<Resolution>();
                foreach (var r in UnityEngine.Screen.resolutions)
                {
                    if (r.width < 1024) continue;
                    int i = list.FindIndex(x => x.width == r.width && x.height == r.height);
                    if (i < 0) list.Add(r);
                }
                if (list.Count == 0) list.Add(UnityEngine.Screen.currentResolution);
                return list.ToArray();
            }
        }

        // shadows, per-pixel lights and the screen-space extras; gameplay never changes with the preset
        public static void ApplyQuality()
        {
            switch (Quality)
            {
                case 0:
                    QualitySettings.shadows = ShadowQuality.Disable;
                    QualitySettings.pixelLightCount = 0;
                    QualitySettings.shadowDistance = 0f;
                    QualitySettings.antiAliasing = 0;
                    break;
                case 1:
                    QualitySettings.shadows = ShadowQuality.HardOnly;
                    QualitySettings.pixelLightCount = 1;
                    QualitySettings.shadowDistance = 30f;
                    QualitySettings.shadowCascades = 1;
                    QualitySettings.antiAliasing = 0;
                    break;
                case 2:
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.pixelLightCount = 3;
                    QualitySettings.shadowDistance = 50f;
                    QualitySettings.shadowCascades = 2;
                    break;
                default:
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.pixelLightCount = 3;
                    QualitySettings.shadowDistance = 75f;
                    QualitySettings.shadowCascades = 4;
                    break;
            }
            if (NOGame.HasArg("-no-shadows")) QualitySettings.shadows = ShadowQuality.Disable;
            NOCullTuner.Apply();
        }

        public static void ApplyDisplay(bool resolutionToo)
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            int cap = FpsCaps[Mathf.Clamp(FpsCap, 0, FpsCaps.Length - 1)];
            Application.targetFrameRate = VSync ? -1 : cap;
            if (!resolutionToo || NOGame.HasArg("-screen-width") || Application.isBatchMode) return;
            var mode = ScreenMode == 1 ? FullScreenMode.Windowed : ScreenMode == 2 ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.FullScreenWindow;
            var res = Resolutions;
            var r = ResolutionIndex >= 0 && ResolutionIndex < res.Length ? res[ResolutionIndex] : UnityEngine.Screen.currentResolution;
            if (UnityEngine.Screen.width != r.width || UnityEngine.Screen.height != r.height || UnityEngine.Screen.fullScreenMode != mode)
                UnityEngine.Screen.SetResolution(r.width, r.height, mode);
        }

        public static void Load()
        {
            Sensitivity = PlayerPrefs.GetFloat("no.sens", 2f);
            MasterVolume = PlayerPrefs.GetFloat("no.vol", 0.8f);
            MusicVolume = PlayerPrefs.GetFloat("no.music", 0.6f);
            SfxVolume = PlayerPrefs.GetFloat("no.sfx", 1f);
            // The music was remixed in r56 (see NOAudio.MusicGain): the music and effects sliders saved against the
            // old mix start over from the default once. (r56 reset the music slider alone: an effects slider left at
            // 0.49 then sat at half the level of the music, and shots and hits were lost under it.)
            int mix = PlayerPrefs.GetInt("no.mix", 1);
            if (mix < 3)
            {
                if (mix < 2) MusicVolume = 0.6f;
                SfxVolume = 1f;
                PlayerPrefs.SetFloat("no.music", MusicVolume);
                PlayerPrefs.SetFloat("no.sfx", SfxVolume);
                PlayerPrefs.SetInt("no.mix", 3);
            }
            Fov = PlayerPrefs.GetFloat("no.fov", 75f);
            PixelLevel = PlayerPrefs.GetInt("no.pixel3", 2);
            WorldFx = PlayerPrefs.GetInt("no.worldfx", 1) == 1;
            Shake = PlayerPrefs.GetFloat("no.shake", 1f);
            InvertY = PlayerPrefs.GetInt("no.inverty", 0) == 1;
            ThirdPerson = PlayerPrefs.GetInt("no.view3", 1) == 1;
            SpeedLines = PlayerPrefs.GetFloat("no.speedlines", 1f);
            DamageNumbers = PlayerPrefs.GetInt("no.dmgnum", 1) == 1;
            ColorAssist = PlayerPrefs.GetInt("no.colorassist", 0);
            SubtitleScale = PlayerPrefs.GetFloat("no.subscale", 1f);
            Quality = PlayerPrefs.GetInt("no.quality", 2);
            FpsCap = PlayerPrefs.GetInt("no.fpscap", 3);
            VSync = PlayerPrefs.GetInt("no.vsync", 0) == 1;
            ScreenMode = PlayerPrefs.GetInt("no.screenmode", 0);
            ResolutionIndex = PlayerPrefs.GetInt("no.res", -1);
            // test / support overrides: -quality 0..3, -pixel 0..4 (not saved)
            var qa = System.Environment.GetCommandLineArgs();
            int qi = System.Array.IndexOf(qa, "-quality");
            if (qi >= 0 && qi + 1 < qa.Length && int.TryParse(qa[qi + 1], out int qv)) Quality = Mathf.Clamp(qv, 0, 3);
            int pi = System.Array.IndexOf(qa, "-pixel");
            if (pi >= 0 && pi + 1 < qa.Length && int.TryParse(qa[pi + 1], out int pv)) PixelLevel = Mathf.Clamp(pv, 0, 4);
            // -view 1|3 picks the camera; the capture bot stays first person without it (its shot list frames the hands)
            int vi = System.Array.IndexOf(qa, "-view");
            if (vi >= 0 && vi + 1 < qa.Length) ThirdPerson = qa[vi + 1] == "3";
            else if (NOGame.HasArg("-autotest")) ThirdPerson = false;
            if (!NOGame.HasArg("-no-pixel")) ApplyPixel();
            AudioListener.volume = MasterVolume;
            ApplyDisplay(false);
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("no.sens", Sensitivity);
            PlayerPrefs.SetFloat("no.vol", MasterVolume);
            PlayerPrefs.SetFloat("no.music", MusicVolume);
            PlayerPrefs.SetFloat("no.sfx", SfxVolume);
            PlayerPrefs.SetFloat("no.fov", Fov);
            PlayerPrefs.SetInt("no.worldfx", WorldFx ? 1 : 0);
            PlayerPrefs.SetFloat("no.shake", Shake);
            PlayerPrefs.SetInt("no.pixel3", PixelLevel);
            PlayerPrefs.SetInt("no.inverty", InvertY ? 1 : 0);
            PlayerPrefs.SetInt("no.view3", ThirdPerson ? 1 : 0);
            PlayerPrefs.SetFloat("no.speedlines", SpeedLines);
            PlayerPrefs.SetInt("no.dmgnum", DamageNumbers ? 1 : 0);
            PlayerPrefs.SetInt("no.colorassist", ColorAssist);
            PlayerPrefs.SetFloat("no.subscale", SubtitleScale);
            PlayerPrefs.SetInt("no.quality", Quality);
            PlayerPrefs.SetInt("no.fpscap", FpsCap);
            PlayerPrefs.SetInt("no.vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt("no.screenmode", ScreenMode);
            PlayerPrefs.SetInt("no.res", ResolutionIndex);
            PlayerPrefs.Save();
            AudioListener.volume = MasterVolume;
        }
    }
}
