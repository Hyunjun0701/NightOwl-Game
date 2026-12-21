using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Campaign stages: three districts of the megacity fought in different conditions.
    // Each stage has its own 7-wave table (roster, toughness, horde size), atmosphere (fog, ambient,
    // grading, rain, light state) and music offset. Clearing a stage's campaign opens the next one.
    public static class NOStages
    {
        public class Stage
        {
            public string name, nameEn, blurb;
            public WaveDef[] waves;
            // atmosphere
            public Color fog, ambSky, ambEquator, ambGround;
            public float fogDensityMul = 1f;
            public Color lift, gain;
            public float saturation = 0.94f;
            public float rainMul = 1f;
            public float lightMul = 1f;          // scales every scene light (blackout)
            public Color lightTint = Color.white;
            public float flickerShare;           // fraction of lights that stutter
            public float exposure = 1f, vignette = 1f, bloom = 1f;   // post multipliers
            public int musicOffset;
            public Color accent;
        }

        public static int Count => All.Length;

        public static int NetOverride = -1;   // co-op client: the host's stage

        public static int Selected
        {
            get
            {
                if (NetOverride >= 0) return Mathf.Clamp(NetOverride, 0, All.Length - 1);
                if (NOGame.AutoTest)
                {
                    var a = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(a, "-autotest-stage");
                    return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out int s) ? Mathf.Clamp(s, 0, All.Length - 1) : 0;
                }
                return Mathf.Clamp(NOSave.GetInt("no.stage", 0), 0, Unlocked);
            }
            set { NOSave.SetInt("no.stage", Mathf.Clamp(value, 0, All.Length - 1)); NOSave.Flush(); }
        }

        public static int Unlocked => Mathf.Clamp(NOSave.GetInt("no.stageunlocked", 0), 0, All.Length - 1);

        public static void Cleared(int stage)
        {
            if (NOGame.AutoTest || stage + 1 >= All.Length || stage + 1 <= Unlocked) return;
            NOSave.SetInt("no.stageunlocked", stage + 1);
            NOSave.Flush();
            NOUI.Instance.Toast($"새 스테이지 해금: {All[stage + 1].name}", All[stage + 1].accent);
        }

        public static Stage Current => All[Selected];

        // "섹터 9" out of "섹터 9 · 산성비 조차장", for radio lines that name the district
        public static string Sector => Current.name.Substring(0, Current.name.IndexOf(" · "));
        // sector plus the Korean particle its number takes: 2/4/5/9 are read ending on a vowel (섹터 9가, 섹터 7이)
        public static string SectorWith(string afterConsonant, string afterVowel)
        {
            string s = Sector;
            return s + ("2459".IndexOf(s[s.Length - 1]) >= 0 ? afterVowel : afterConsonant);
        }

        static readonly Gate[] AllGates = { Gate.North, Gate.East, Gate.South, Gate.West };

        // derive a stage table from the base campaign: tougher, bigger hordes, a different roster mix
        static WaveDef[] Variant(float hp, float swarm, Func<int, WaveDef, WaveDef> tweak, string[] subtitles)
        {
            var src = NOWaves.Waves;
            var list = new WaveDef[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var b = src[i];
                var w = new WaveDef
                {
                    title = b.title, subtitle = subtitles != null && i < subtitles.Length ? subtitles[i] : b.subtitle, gates = b.gates,
                    walkers = b.walkers, runners = b.runners, bruisers = b.bruisers, titans = b.titans, spawnInterval = b.spawnInterval,
                    maxAlive = b.maxAlive, healthScale = b.healthScale * hp, eliteChance = b.eliteChance, boss = b.boss,
                    crawlers = b.crawlers, spitters = b.spitters, exploders = b.exploders, shielders = b.shielders, leapers = b.leapers,
                    sentries = b.sentries, drones = b.drones, mechs = b.mechs, stalkers = b.stalkers, wraiths = b.wraiths,
                    spread = b.spread, swarm = Mathf.RoundToInt(b.swarm * swarm), swarmRate = b.swarmRate * Mathf.Sqrt(swarm),
                    swarmMax = Mathf.RoundToInt(b.swarmMax * Mathf.Sqrt(swarm)), swarmKinds = b.swarmKinds,
                };
                list[i] = tweak != null ? tweak(i, w) : w;
            }
            return list;
        }

        static Stage[] all;
        public static Stage[] All => all ?? (all = Build());

        static Stage[] Build()
        {
            var s0 = new Stage
            {
                name = "섹터 7 · 네온 시장", nameEn = "SECTOR 7 // NEON MARKET", blurb = "밤시장 한복판의 방어선. 감염이 막 시작된 거리.",
                waves = NOWaves.Waves,
                fog = new Color(0.1f, 0.07f, 0.095f), ambSky = new Color(0.17f, 0.17f, 0.23f), ambEquator = new Color(0.12f, 0.1f, 0.11f), ambGround = new Color(0.05f, 0.04f, 0.04f),
                lift = new Color(0.01f, 0.011f, 0.016f), gain = new Color(1.03f, 0.99f, 0.95f), accent = new Color(0.25f, 0.9f, 1f),
            };
            var s1 = new Stage
            {
                name = "섹터 9 · 산성비 조차장", nameEn = "SECTOR 9 // ACID RAIL YARD", blurb = "독성 비가 쏟아지는 조차장. 거미와 산성 토사체, 스토커가 들끓는다.",
                waves = Variant(1.18f, 1.2f, (i, w) =>
                {
                    // acid roster: spiders and spitters, stalkers hunting from the rail cars
                    w.spitters += 4 + i * 2; w.stalkers += 2 + i; w.crawlers += 3 + i;
                    if (i >= 2) w.drones += 2 + i;
                    w.swarmKinds = i < 1 ? new[] { EnemyKind.Spider, EnemyKind.Spider, EnemyKind.Husk }
                        : new[] { EnemyKind.Spider, EnemyKind.Spider, EnemyKind.Husk, EnemyKind.Bat, EnemyKind.Hound };
                    if (i == 6) { w.titans = 3; w.mechs += 1; }
                    return w;
                }, new[]
                {
                    "산성비가 내린다 — 거미 떼가 레일을 타고 온다",
                    "녹슨 화물칸에서 산성 토사체가 깨어난다",
                    "스토커 사냥 — 열차 지붕을 조심해",
                    "중간 보스 — 타이탄이 조차장을 가로지른다",
                    "독성 안개 포위망",
                    "보안 드론 편대가 신호를 잃었다",
                    "타이탄 셋 — 조차장이 무너진다",
                }),
                fog = new Color(0.07f, 0.11f, 0.06f), ambSky = new Color(0.13f, 0.2f, 0.13f), ambEquator = new Color(0.09f, 0.12f, 0.07f), ambGround = new Color(0.04f, 0.05f, 0.03f),
                fogDensityMul = 1.6f, rainMul = 2.4f, lightMul = 0.9f, lightTint = new Color(0.85f, 1f, 0.8f), exposure = 0.92f,
                lift = new Color(0.008f, 0.02f, 0.008f), gain = new Color(0.96f, 1.05f, 0.9f), saturation = 0.88f, musicOffset = 1, accent = new Color(0.55f, 1f, 0.35f),
            };
            var s2 = new Stage
            {
                name = "섹터 0 · 블랙아웃 코어", nameEn = "SECTOR 0 // BLACKOUT CORE", blurb = "전력이 끊긴 도심. 비상등 아래 망령과 기계 군단이 몰려온다.",
                waves = Variant(1.38f, 1.35f, (i, w) =>
                {
                    // blackout roster: wraiths and bats in the dark, the machine legion
                    w.wraiths += 4 + i * 3; w.mechs += i >= 3 ? 1 + i / 3 : 0; w.sentries += 2 + i; w.shielders += 2 + i;
                    w.swarmKinds = i < 1 ? new[] { EnemyKind.Bat, EnemyKind.Husk, EnemyKind.Husk }
                        : new[] { EnemyKind.Bat, EnemyKind.Bat, EnemyKind.Husk, EnemyKind.Hound, EnemyKind.Hound, EnemyKind.Spider };
                    if (i == 3) w.titans = 2;
                    if (i == 6) { w.titans = 4; w.mechs += 2; }
                    return w;
                }, new[]
                {
                    "정전 — 비상등만 남았다. 박쥐 떼가 쏟아진다",
                    "어둠 속의 망령 — 폭발 전에 쓸어버려",
                    "감염견 무리가 불 꺼진 거리를 달린다",
                    "중간 보스 — 타이탄 둘, 메크 호위",
                    "망령 대행진",
                    "기계 군단 총공세 — 전력망을 노린다",
                    "블랙아웃 — 브루드 마더와 타이탄 넷",
                }),
                fog = new Color(0.09f, 0.03f, 0.04f), ambSky = new Color(0.08f, 0.06f, 0.1f), ambEquator = new Color(0.1f, 0.03f, 0.04f), ambGround = new Color(0.03f, 0.01f, 0.015f),
                fogDensityMul = 1.25f, rainMul = 0.6f, lightMul = 0.55f, lightTint = new Color(1f, 0.42f, 0.38f), flickerShare = 0.18f,
                exposure = 0.74f, vignette = 1.5f, bloom = 1.25f,
                lift = new Color(0.02f, 0.004f, 0.008f), gain = new Color(1.06f, 0.94f, 0.96f), saturation = 0.9f, musicOffset = 2, accent = new Color(1f, 0.3f, 0.3f),
            };
            return new[] { s0, s1, s2 };
        }

        // ---- atmosphere (applied when a run starts)
        static readonly List<(Light l, float baseI, float seed)> flicker = new List<(Light, float, float)>();

        public static void ApplyAtmosphere()
        {
            var s = Current;
            flicker.Clear();
            if (Selected == 0 || !NOArena.IsCity) return;
            RenderSettings.fogColor = s.fog;
            RenderSettings.fogDensity *= s.fogDensityMul;
            RenderSettings.ambientSkyColor = s.ambSky;
            RenderSettings.ambientEquatorColor = s.ambEquator;
            RenderSettings.ambientGroundColor = s.ambGround;
            var fx = NOPostFx.Instance;
            if (fx != null)
            {
                fx.lift = s.lift;
                fx.gain = s.gain;
                fx.saturation = s.saturation;
                fx.exposure *= s.exposure;
                fx.vignette *= s.vignette;
                fx.bloomIntensity *= s.bloom;
                fx.fogColor = new Color(s.fog.r * 2f, s.fog.g * 2f, s.fog.b * 2f, fx.fogColor.a);
            }
            var rng = new System.Random(Selected * 31 + 7);
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional || l.GetComponentInParent<NOPlayer>() != null) continue;
                l.intensity *= s.lightMul;
                l.color = new Color(l.color.r * s.lightTint.r, l.color.g * s.lightTint.g, l.color.b * s.lightTint.b);
                if (s.flickerShare > 0f && rng.NextDouble() < s.flickerShare) flicker.Add((l, l.intensity, (float)rng.NextDouble() * 100f));
            }
            NOAmbience.Instance?.SetRainMultiplier(s.rainMul);
        }

        // emergency lights stutter during the blackout (called every frame by NOGame)
        public static void Tick()
        {
            if (flicker.Count == 0) return;
            float t = Time.time;
            foreach (var f in flicker)
            {
                if (f.l == null) continue;
                float n = Mathf.PerlinNoise(f.seed, t * 3.1f);
                f.l.intensity = n < 0.33f ? f.baseI * 0.08f : f.baseI * (0.7f + 0.3f * n);
            }
        }
    }
}
