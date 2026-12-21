using System.Collections.Generic;

namespace NightOwl
{
    public enum EnemyKind { Walker, Runner, Bruiser, Titan, Crawler, Spitter, Exploder, Shielder, Leaper,
        // horde layer (instanced, flow-field steered): fodder first, then the new specials
        Husk, Spider, Bat, Hound, Sentry, Drone, Mech, Stalker, Wraith }

    // how a wave is spread around the squad
    public enum SpawnSpread { Ring, Packs, Surround, Far, Mixed }

    public enum Gate { North = 0, East = 1, South = 2, West = 3 }

    public enum GameMode { Campaign, Endless }

    // Where waves come from: the fixed 7-wave campaign or the procedural endless generator.
    public interface IWaveSource
    {
        bool Infinite { get; }
        int Count { get; }                 // campaign length (int.MaxValue when infinite)
        WaveDef Get(int index);
        bool IsFinal(int index);
    }

    public class CampaignWaves : IWaveSource
    {
        public bool Infinite => false;
        static WaveDef[] Table => NOStages.Current.waves;
        public int Count => Table.Length;
        public WaveDef Get(int index)
        {
            if (index < 0 || index >= Table.Length) return null;
            var w = Table[index];
            // the tough ones: elites (gold, armoured, explosive) show up from the first wave and drop gold chests
            w.eliteChance = System.Math.Max(w.eliteChance, 0.04f + 0.012f * index);
            return w;
        }
        public bool IsFinal(int index) => index >= Table.Length - 1;
    }

    // Endless: a point budget grows every wave and buys a mix of infected; the mix shifts toward
    // runners/bruisers, every 5th wave is a titan boss wave, elites appear from wave 5.
    // Deterministic per (seed, wave) so every co-op client can regenerate the same wave.
    public class EndlessWaves : IWaveSource
    {
        readonly int seed;
        readonly Dictionary<int, WaveDef> cache = new Dictionary<int, WaveDef>();
        static readonly string[] Flavour = { "끝없는 파도", "감염 밀도 상승", "측면 압박", "러너 떼 접근", "중장갑 돌파", "도시가 무너진다", "신호 폭주" };

        public EndlessWaves(int seed) { this.seed = seed; }
        public bool Infinite => true;
        public int Count => int.MaxValue;
        public bool IsFinal(int index) => false;

        public WaveDef Get(int n)
        {
            if (n < 0) return null;
            if (cache.TryGetValue(n, out var w)) return w;
            var rng = new System.Random(seed * 7919 + n * 104729);
            float budget = 70f + 34f * n + 1.6f * (float)System.Math.Pow(n, 1.6);
            bool boss = (n + 1) % 5 == 0;
            int titans = boss ? 1 + n / 10 : 0;
            budget = System.Math.Max(20f, budget - titans * 45f);
            float runnerShare = n >= 1 ? System.Math.Min(0.35f, 0.08f + 0.025f * n) : 0f;
            float bruiserShare = n >= 3 ? System.Math.Min(0.2f, 0.04f + 0.012f * n) : 0f;
            int bruisers = (int)(budget * bruiserShare / 7f);
            int runners = (int)(budget * runnerShare / 1.3f);
            int crawlers = n >= 1 ? (int)(budget * 0.08f) : 0;
            int spitters = n >= 2 ? (int)(budget * System.Math.Min(0.1f, 0.03f + 0.01f * n) / 1.5f) : 0;
            int exploders = n >= 3 ? (int)(budget * System.Math.Min(0.08f, 0.02f + 0.008f * n) / 1.4f) : 0;
            int shielders = n >= 4 ? (int)(budget * System.Math.Min(0.08f, 0.02f + 0.007f * n) / 4f) : 0;
            int leapers = n >= 3 ? (int)(budget * System.Math.Min(0.1f, 0.02f + 0.01f * n) / 1.6f) : 0;
            int walkers = System.Math.Max(20, (int)(budget - bruisers * 7f - runners * 1.3f - crawlers - spitters * 1.5f - exploders * 1.4f - shielders * 4f - leapers * 1.6f));
            walkers = System.Math.Max(10, walkers / 3);   // the horde layer carries the bulk now
            int sentries = n >= 1 ? 2 + n : 0, drones = n >= 3 ? 1 + n / 2 : 0, stalkers = n >= 2 ? 1 + n / 2 : 0, wraiths = n >= 4 ? 2 + n / 2 : 0;
            int mechs = n >= 3 ? 1 + (n - 3) / 4 : 0;
            var kindsPool = n < 1 ? new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider }
                : n < 2 ? new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Bat }
                : new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Bat, EnemyKind.Hound };
            Gate[] gates = n == 0 ? new[] { Gate.North } : n == 1 ? new[] { Gate.North, Gate.South } : n == 2 ? new[] { Gate.East, Gate.West } : All;
            w = new WaveDef
            {
                title = $"WAVE {n + 1:00}",
                subtitle = boss ? $"보스 웨이브 — 타이탄 {titans}체 접근" : Flavour[rng.Next(Flavour.Length)],
                gates = gates,
                walkers = walkers,
                runners = runners,
                bruisers = bruisers,
                titans = titans,
                spawnInterval = System.Math.Max(0.12f, 0.5f - 0.018f * n),
                maxAlive = System.Math.Min(70, 18 + 4 * n),
                crawlers = crawlers, spitters = spitters, exploders = exploders, shielders = shielders, leapers = leapers,
                spread = (SpawnSpread)(n % 5),
                sentries = sentries, drones = drones, stalkers = stalkers, wraiths = wraiths, mechs = mechs,
                swarm = (int)System.Math.Min(2400.0, 130 * System.Math.Pow(1.5, n)),   // by half every wave, like the campaign's
                swarmRate = System.Math.Min(28f, 5f + 1.9f * n),
                swarmMax = System.Math.Min(450, 45 + 34 * n),
                swarmKinds = kindsPool,
                healthScale = 1f + 0.1f * n + 0.004f * n * n,
                eliteChance = n >= 4 ? System.Math.Min(0.3f, 0.015f * (n - 3)) : 0f,
                boss = boss,
            };
            cache[n] = w;
            return w;
        }

        static readonly Gate[] All = { Gate.North, Gate.East, Gate.South, Gate.West };
    }

    public class WaveDef
    {
        public string title;
        public string subtitle;
        public Gate[] gates;
        public int walkers;
        public int runners;
        public int bruisers;
        public int titans;
        public float spawnInterval;
        public int maxAlive;
        public float healthScale = 1f;
        public float eliteChance;
        public bool boss;
        public int crawlers, spitters, exploders, shielders, leapers;
        public int sentries, drones, mechs, stalkers, wraiths;
        public SpawnSpread spread = SpawnSpread.Ring;
        // horde layer: fodder streams in as packs on its own clock and its own alive budget
        public int swarm;                       // fodder units this wave
        public float swarmRate = 3f;            // units per second at full flow
        public int swarmMax = 80;               // fodder alive at once
        public EnemyKind[] swarmKinds = { EnemyKind.Husk };

        public int Total => walkers + runners + bruisers + titans + crawlers + spitters + exploders + shielders + leapers
            + sentries + drones + mechs + stalkers + wraiths;
    }

    public static class NOWaves
    {
        public static IWaveSource Source = new CampaignWaves();
        static readonly Gate[] All = { Gate.North, Gate.East, Gate.South, Gate.West };

        public static readonly WaveDef[] Waves =
        {
            // Megabonk pacing: a stream of horde fodder that swells every wave (hundreds -> a thousand+),
            // with the "real" infected and the new specials threaded through it.
            // The first three waves carry enough fodder that the street is never empty: at 24 alive (r41) a wave
            // showed three to five bodies at a time and there was nothing to mow down.
            // The horde grows by half every wave (130 -> 1485): the early waves are thinner than they were (160, 300,
            // 460) for an operative who starts weak, and the experience pours in faster the further the run goes.
            new WaveDef { title = "WAVE 01", subtitle = "땅 밑에서 솟아오른다 — 무리를 쓸어버려라", gates = All, walkers = 10, crawlers = 6, spawnInterval = 0.9f, maxAlive = 16, healthScale = 1f, spread = SpawnSpread.Ring,
                swarm = 130, swarmRate = 3.8f, swarmMax = 38, swarmKinds = new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider } },
            new WaveDef { title = "WAVE 02", subtitle = "박쥐 떼와 보안 로봇 — 산성 토사체 출현", gates = All, walkers = 14, runners = 8, spitters = 5, sentries = 4, spawnInterval = 0.7f, maxAlive = 24, healthScale = 1.1f, spread = SpawnSpread.Packs,
                swarm = 195, swarmRate = 5.2f, swarmMax = 60, swarmKinds = new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Bat } },
            new WaveDef { title = "WAVE 03", subtitle = "감염견 사냥 — 스토커가 돌진한다", gates = All, walkers = 14, runners = 12, exploders = 8, leapers = 6, stalkers = 4, sentries = 5, spawnInterval = 0.55f, maxAlive = 32, healthScale = 1.25f, spread = SpawnSpread.Ring,
                swarm = 295, swarmRate = 7f, swarmMax = 95, swarmKinds = new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Bat, EnemyKind.Hound } },
            new WaveDef { title = "WAVE 04", subtitle = "중간 보스 — 타이탄과 중장갑 메크", gates = All, walkers = 12, runners = 12, bruisers = 6, titans = 1, shielders = 6, spitters = 6, drones = 6, mechs = 1, spawnInterval = 0.45f, maxAlive = 40, healthScale = 1.4f, spread = SpawnSpread.Far, boss = true,
                swarm = 440, swarmRate = 9.5f, swarmMax = 140, swarmKinds = new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Bat, EnemyKind.Hound } },
            new WaveDef { title = "WAVE 05", subtitle = "포위 — 사방에서 물량이 조여온다", gates = All, walkers = 14, runners = 20, leapers = 10, crawlers = 10, exploders = 8, stalkers = 8, wraiths = 10, drones = 6, spawnInterval = 0.38f, maxAlive = 46, healthScale = 1.6f, spread = SpawnSpread.Surround,
                swarm = 660, swarmRate = 13f, swarmMax = 210, swarmKinds = new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Spider, EnemyKind.Bat, EnemyKind.Hound, EnemyKind.Hound } },
            new WaveDef { title = "WAVE 06", subtitle = "기계 군단 대공세", gates = All, walkers = 14, runners = 16, bruisers = 10, shielders = 10, spitters = 10, exploders = 10, sentries = 12, drones = 10, mechs = 2, wraiths = 12, spawnInterval = 0.32f, maxAlive = 52, healthScale = 1.8f, spread = SpawnSpread.Packs,
                swarm = 990, swarmRate = 16f, swarmMax = 290, swarmKinds = new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Bat, EnemyKind.Bat, EnemyKind.Hound } },
            new WaveDef { title = "FINAL WAVE", subtitle = "브루드 마더 강림 — 도시가 무너진다", gates = All, walkers = 16, runners = 24, bruisers = 12, titans = 2, crawlers = 12, spitters = 12, exploders = 12, shielders = 12, leapers = 14, sentries = 10, drones = 10, mechs = 3, stalkers = 12, wraiths = 16, spawnInterval = 0.26f, maxAlive = 60, healthScale = 2f, spread = SpawnSpread.Mixed, boss = true,
                swarm = 1485, swarmRate = 21f, swarmMax = 360, swarmKinds = new[] { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Spider, EnemyKind.Spider, EnemyKind.Bat, EnemyKind.Bat, EnemyKind.Hound, EnemyKind.Hound } },
        };

        public static List<EnemyKind> BuildSpawnList(WaveDef w, System.Random rng)
        {
            var list = new List<EnemyKind>();
            for (int i = 0; i < w.walkers; i++) list.Add(EnemyKind.Walker);
            for (int i = 0; i < w.runners; i++) list.Add(EnemyKind.Runner);
            for (int i = 0; i < w.bruisers; i++) list.Add(EnemyKind.Bruiser);
            for (int i = 0; i < w.crawlers; i++) list.Add(EnemyKind.Crawler);
            for (int i = 0; i < w.spitters; i++) list.Add(EnemyKind.Spitter);
            for (int i = 0; i < w.exploders; i++) list.Add(EnemyKind.Exploder);
            for (int i = 0; i < w.shielders; i++) list.Add(EnemyKind.Shielder);
            for (int i = 0; i < w.leapers; i++) list.Add(EnemyKind.Leaper);
            for (int i = 0; i < w.sentries; i++) list.Add(EnemyKind.Sentry);
            for (int i = 0; i < w.drones; i++) list.Add(EnemyKind.Drone);
            for (int i = 0; i < w.stalkers; i++) list.Add(EnemyKind.Stalker);
            for (int i = 0; i < w.wraiths; i++) list.Add(EnemyKind.Wraith);
            // shuffle but keep the first few as walkers so the wave ramps up
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            int lead = System.Math.Min(4, list.Count);
            for (int i = 0; i < lead; i++)
            {
                if (list[i] == EnemyKind.Walker) continue;
                int swap = list.FindIndex(lead, k => k == EnemyKind.Walker);
                if (swap >= 0) (list[i], list[swap]) = (list[swap], list[i]);
            }
            // titans arrive two thirds into the wave, mechs from the halfway mark
            for (int i = 0; i < w.mechs; i++) list.Insert(list.Count / 2 + i * list.Count / (3 * System.Math.Max(1, w.mechs)), EnemyKind.Mech);
            for (int i = 0; i < w.titans; i++) list.Insert(list.Count * 2 / 3, EnemyKind.Titan);
            return list;
        }

        public static string GateName(Gate g)
        {
            switch (g)
            {
                case Gate.North: return "N";
                case Gate.East: return "E";
                case Gate.South: return "S";
                default: return "W";
            }
        }
    }
}
