using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Megabonk / Vampire-Survivors style auto skills picked on level-up. 12 skills x 7 levels;
    // reaching MAX (Lv.7) evolves the skill into something new.
    public class NOPassives : MonoBehaviour
    {
        public static NOPassives Instance { get; private set; }
        public const int MaxLevel = 7;
        static readonly NOEnemy[] gridBuf = new NOEnemy[256];

        public static readonly string[] Ids = { "aura", "orbit", "surge", "missile", "mine", "magnet", "saw", "flame", "tesla", "shock", "drone", "frost" };
        public static readonly string[] Names = { "스팀 오라", "위성 드론", "아크 서지", "마이크로 미사일", "네온 지뢰", "자력 코일", "회전 톱날", "화염 분사기", "테슬라 코일", "충격파 발생기", "지원 드론", "냉각 필드" };
        public static readonly string[] MaxNames = { "증기 태풍", "궤도 요새", "천벌의 뇌운", "미사일 폭풍", "집속 지뢰밭", "블랙홀 코일", "톱날 소용돌이", "지옥불 궤적", "연쇄 방전탑", "지진파", "드론 편대", "절대영도" };
        public static readonly Color[] Colors =
        {
            new Color(1f, 0.55f, 0.2f), new Color(0.3f, 0.95f, 1f), new Color(0.75f, 0.5f, 1f),
            new Color(1f, 0.3f, 0.5f), new Color(1f, 0.85f, 0.2f), new Color(0.45f, 1f, 0.7f),
            new Color(0.85f, 0.85f, 0.9f), new Color(1f, 0.4f, 0.1f), new Color(0.4f, 0.75f, 1f),
            new Color(0.95f, 0.95f, 0.6f), new Color(0.5f, 1f, 0.4f), new Color(0.6f, 0.9f, 1f),
        };

        static int Idx(string id) => System.Array.IndexOf(Ids, id);

        public static string Describe(string id, int nextLevel)
        {
            if (nextLevel >= MaxLevel)
                return $"<color=#FF7AD9>MAX 진화 → {MaxNames[Idx(id)]}</color>\n" + MaxDescribe(id);
            switch (id)
            {
                case "aura": return nextLevel == 1 ? "주변 적에게 지속 증기 피해" : "오라 범위 · 피해 증가";
                case "orbit": return nextLevel == 1 ? "몸 주위를 도는 칼날 드론" : "드론 +1, 피해 증가";
                case "surge": return nextLevel == 1 ? "주기적으로 적에게 낙뢰 · 감전 부여" : "낙뢰 대상 +1, 더 자주";
                case "missile": return nextLevel == 1 ? "가까운 적에게 자동 유도탄" : "발사 속도 · 피해 증가";
                case "mine": return nextLevel == 1 ? "이동 경로에 지뢰 자동 설치 · 폭발 시 화상" : "폭발 범위 · 피해 증가";
                case "magnet": return nextLevel == 1 ? "아이템 흡수 범위 증가" : "흡수 범위 추가 증가";
                case "saw": return nextLevel == 1 ? "적을 관통하고 되돌아오는 톱날 투척" : "톱날 +1 · 피해 증가";
                case "flame": return nextLevel == 1 ? "바라보는 방향으로 화염 분사 · 화상 부여" : "사거리 · 피해 · 화상 증가";
                case "tesla": return nextLevel == 1 ? "가까운 적을 자동 감전 (감전: 연쇄·추가 피해 아이템과 시너지)" : "감전 연쇄 +1 · 더 자주";
                case "shock": return nextLevel == 1 ? "주기적인 충격파로 적을 밀쳐냄" : "범위 · 피해 증가";
                case "drone": return nextLevel == 1 ? "따라다니며 사격하는 지원 드론" : "연사 · 피해 증가";
                default: return nextLevel == 1 ? "주변 적에게 냉각 중첩 (3중첩 = 빙결)" : "범위 · 냉각 강화, 냉기 피해";
            }
        }

        static string MaxDescribe(string id)
        {
            switch (id)
            {
                case "aura": return "오라가 2배로 커지고 적을 중심으로 빨아들임";
                case "orbit": return "드론 6기 + 드론이 주변 적에게 레이저 발사";
                case "surge": return "낙뢰가 주변 적 3명에게 연쇄";
                case "missile": return "한 번에 유도탄 4발 · 착탄 폭발";
                case "mine": return "지뢰가 3번 연쇄 폭발";
                case "magnet": return "8초마다 맵 전체의 드랍을 끌어당김";
                case "saw": return "톱날 6개가 몸 주위를 소용돌이치며 확장";
                case "flame": return "지나간 자리에 불타는 궤적이 남음";
                case "tesla": return "감전이 6명까지 연쇄 · 피격 적 0.6초 기절";
                case "shock": return "충격파가 적을 1.2초 기절시키고 피해 3배";
                case "drone": return "드론 3기 · 폭발탄";
                default: return "냉각이 2배로 쌓여 빠르게 빙결 · 냉기 피해 2배";
            }
        }

        readonly Dictionary<string, int> levels = new Dictionary<string, int>();
        public int Level(string id) => levels.TryGetValue(id, out int l) ? l : 0;
        public bool IsMax(string id) => Level(id) >= MaxLevel;
        public IEnumerable<KeyValuePair<string, int>> Owned => levels;

        NOPlayer player;
        float auraTick, surgeTimer, missileTimer, mineTimer, sawTimer, flameTimer, teslaTimer, shockTimer, frostTick, magnetTimer, orbitLaser;
        Transform auraRing, frostRing;
        readonly List<Transform> orbiters = new List<Transform>();
        readonly List<Transform> drones = new List<Transform>();
        readonly List<float> droneCd = new List<float>();
        readonly Dictionary<NOEnemy, float> orbitHit = new Dictionary<NOEnemy, float>();
        float orbitAngle;

        void Awake() => Instance = this;

        // tomes changed (area / extra projectiles): rebuild the visible drone counts and magnet reach
        public void RefreshCounts()
        {
            if (Level("orbit") > 0) RebuildOrbiters();
            if (Level("drone") > 0) RebuildDrones();
            if (Level("magnet") > 0) NOPickup.MagnetRadius = Mathf.Max(NOPickup.MagnetRadius, (5.5f + 1.6f * Level("magnet")) * Mathf.Sqrt(player != null ? player.Stats.areaMult : 1f));
        }

        public static void ChainFrom(NOEnemy from, int jumps, float dmg) => Chain(from, jumps, dmg, Colors[8], false);

        public void Add(string id)
        {
            levels[id] = Mathf.Min(MaxLevel, Level(id) + 1);
            if (id == "orbit") RebuildOrbiters();
            if (id == "drone") RebuildDrones();
            if (id == "magnet") NOPickup.MagnetRadius = Mathf.Max(NOPickup.MagnetRadius, 5.5f + 1.6f * Level("magnet"));
            if (id == "aura" && auraRing == null) auraRing = BuildRing("Steam Aura", Colors[0]);
            if (id == "frost" && frostRing == null) frostRing = BuildRing("Frost Field", Colors[11]);
            if (IsMax(id)) NOGame.Instance.EvolutionMoment(MaxNames[Idx(id)], MaxDescribe(id), Colors[Idx(id)]);
        }

        static float Dmg(float v) => v * NOGame.Instance.Player.Stats.damageMult;

        void Update()
        {
            var game = NOGame.Instance;
            if (game == null || game.Paused) return;
            if (player == null) player = game.Player;
            if (player == null || player.IsDead) return;
            if (game.State != GameState.Wave && game.State != GameState.Ready && game.State != GameState.Cleared) return;
            float dt = Time.deltaTime;
            NOItems.Tick(player, dt);
            float haste = player.Stats.skillHaste;
            float A = player.Stats.areaMult;
            int P = player.Stats.projBonus;
            Vector3 feet = player.transform.position;
            Vector3 center = feet + Vector3.up * 0.9f;
            Vector3 look = player.CameraTransform.forward; look.y = 0f; look = look.sqrMagnitude > 0.01f ? look.normalized : player.transform.forward;

            // ---- steam aura (garlic) -> MAX: vortex that pulls
            int aura = Level("aura");
            if (aura > 0)
            {
                bool max = aura >= MaxLevel;
                float radius = (2.6f + 0.45f * aura) * (max ? 2f : 1f) * A;
                auraRing.position = feet + Vector3.up * 0.05f;
                // flat scale: a uniform one grew the ring band as tall as it is wide (chunky orange blocks round the gun)
                auraRing.localScale = new Vector3(radius, 1f, radius);
                auraRing.Rotate(0f, (max ? 180f : 60f) * dt, 0f);
                auraTick -= dt * haste;
                if (auraTick <= 0f)
                {
                    auraTick = 0.55f;
                    int n = NOSpatialGrid.Query(feet, radius, gridBuf);
                    for (int i = 0; i < n; i++)
                    {
                        var e = gridBuf[i];
                        if (e.IsDead) continue;
                        NODamage.Source = "스팀 오라";
                        e.TakeDamage(Dmg(4f + 2.5f * aura), e.AimPoint, (e.transform.position - center).normalized, true, false, false);
                        if (max) e.Knockback(center - e.transform.position, 3.5f);
                        else e.Knockback(e.transform.position - center, 2.5f);
                    }
                }
            }

            // ---- orbiting blade drones -> MAX: 6 drones that also shoot lasers
            if (orbiters.Count > 0)
            {
                int orbit = Level("orbit");
                bool max = orbit >= MaxLevel;
                orbitAngle += dt * (160f + 20f * orbit);
                float r = max ? 3.2f : 2.3f;
                orbitLaser -= dt * haste;
                for (int i = 0; i < orbiters.Count; i++)
                {
                    float a = (orbitAngle + i * 360f / orbiters.Count) * Mathf.Deg2Rad;
                    var t = orbiters[i];
                    t.position = center + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(Time.time * 3f + i) * 0.25f, Mathf.Sin(a) * r);
                    t.Rotate(0f, 720f * dt, 0f);
                    int n = NOSpatialGrid.Query(t.position, 1.6f, gridBuf);
                    for (int j = 0; j < n; j++)
                    {
                        var e = gridBuf[j];
                        if ((e.AimPoint - t.position).sqrMagnitude > 1.1f * 1.1f) continue;
                        if (orbitHit.TryGetValue(e, out float next) && Time.time < next) continue;
                        orbitHit[e] = Time.time + 0.5f;
                        NODamage.Source = "위성 드론";
                        e.TakeDamage(Dmg(8f + 4f * orbit), t.position, (e.transform.position - center).normalized, true, false);
                        NOFx.Instance.Burst(t.position, Colors[1], 5);
                        break;
                    }
                    if (max && orbitLaser <= 0f)
                    {
                        var tgt = Nearest(t.position, 14f);
                        if (tgt != null)
                        {
                            NOFx.Instance.Tracer(t.position, tgt.AimPoint, Colors[1], 0.04f, 0.1f);
                            NODamage.Source = "위성 드론";
                            tgt.TakeDamage(Dmg(12f), tgt.AimPoint, (tgt.AimPoint - t.position).normalized, true, false, false);
                        }
                    }
                }
                if (max && orbitLaser <= 0f) orbitLaser = 0.6f;
            }

            // ---- arc surge -> MAX: every bolt chains to 3 more
            int surge = Level("surge");
            if (surge > 0)
            {
                surgeTimer -= dt * haste;
                if (surgeTimer <= 0f)
                {
                    surgeTimer = Mathf.Max(1.6f, 4.5f - 0.4f * surge);
                    int count = NOSpatialGrid.Query(center, 28f, gridBuf);
                    var struck = new List<NOEnemy>();
                    for (int i = 0; i < surge + 1 + P && count > 0; i++)
                    {
                        int k = Random.Range(0, count);
                        var e = gridBuf[k];
                        gridBuf[k] = gridBuf[--count];
                        if (e.IsDead) { i--; continue; }
                        NOFx.Instance.Lightning(e.AimPoint + Vector3.up * 14f + Random.insideUnitSphere * 2f, e.AimPoint, Colors[2]);
                        NODamage.Source = "아크 서지";
                        e.TakeDamage(Dmg(20f + 9f * surge), e.AimPoint, Vector3.down, true, false);
                        e.Slow(0.8f);
                        e.ApplyShock();
                        struck.Add(e);
                    }
                    if (surge >= MaxLevel)
                        foreach (var s in struck) Chain(s, 3, Dmg(24f), Colors[2], false);
                    NOAudio.Instance.PlayAt(NOConfig.Instance.arcZap, center, 0.35f, 0.8f, 0f);
                }
            }

            // ---- homing micro missiles -> MAX: volleys of 4 with splash
            int missile = Level("missile");
            if (missile > 0)
            {
                missileTimer -= dt * haste;
                if (missileTimer <= 0f)
                {
                    bool max = missile >= MaxLevel;
                    missileTimer = Mathf.Max(0.6f, 1.6f - 0.16f * missile);
                    int volley = (max ? 4 : 1) + P;
                    int n = NOSpatialGrid.Query(center, 30f, gridBuf);
                    for (int v = 0; v < volley && n > 0; v++)
                    {
                        var best = gridBuf[Random.Range(0, n)];
                        if (v == 0) best = Nearest(center, 30f) ?? best;
                        NOMissile.Fire(center + Vector3.up * 0.9f, best, Dmg(14f + 5f * missile), (max || missile >= 4 ? 1.8f : 0f) * A);
                    }
                }
            }

            // ---- neon mines -> MAX: cluster (3 blasts)
            int mine = Level("mine");
            if (mine > 0)
            {
                mineTimer -= dt * haste;
                if (mineTimer <= 0f && player.Grounded)
                {
                    mineTimer = Mathf.Max(1.2f, 3.4f - 0.35f * mine);
                    NOMine.Drop(feet + Vector3.up * 0.05f, Dmg(38f + 16f * mine), (3f + 0.35f * mine) * A, (mine >= MaxLevel ? 3 : 1) + P);
                }
            }

            // ---- magnet -> MAX: pulls every drop on the map every 8 s
            if (Level("magnet") >= MaxLevel)
            {
                magnetTimer -= dt * haste;
                if (magnetTimer <= 0f) { magnetTimer = 8f; NOPickup.VacuumAll(); }
            }

            // ---- saw blades: thrown out and back through the crowd -> MAX: 6-blade expanding vortex
            int saw = Level("saw");
            if (saw > 0)
            {
                sawTimer -= dt * haste;
                if (sawTimer <= 0f)
                {
                    bool max = saw >= MaxLevel;
                    sawTimer = max ? 3.2f : Mathf.Max(1.2f, 2.8f - 0.2f * saw);
                    int blades = (max ? 6 : 1 + saw / 2) + P;
                    for (int i = 0; i < blades; i++)
                    {
                        float ang = i * Mathf.PI * 2f / blades + Random.value * 0.5f;
                        Vector3 dir = max ? new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) : Quaternion.Euler(0f, (i - (blades - 1) * 0.5f) * 18f, 0f) * look;
                        NOSaw.Throw(center, dir, Dmg(16f + 6f * saw), (max ? 11f : 9f + saw) * A, max);
                    }
                }
            }

            // ---- flamethrower cone in the look direction -> MAX: burning trail
            int flame = Level("flame");
            if (flame > 0)
            {
                flameTimer -= dt * haste;
                if (flameTimer <= 0f)
                {
                    flameTimer = 0.25f;
                    float range = (4.5f + 0.5f * flame) * A;
                    NOFx.Instance.Burst(center + look * 1.2f, Colors[7], 6);
                    NOFx.Instance.Tracer(center + look * 0.6f, center + look * range, Colors[7], 0.25f, 0.12f);
                    int n = NOSpatialGrid.Query(feet + look * range * 0.5f, range * 0.6f, gridBuf);
                    for (int i = 0; i < n; i++)
                    {
                        var e = gridBuf[i];
                        Vector3 to = e.transform.position - feet; to.y = 0f;
                        if (to.magnitude > range || Vector3.Angle(look, to) > 32f) continue;
                        NODamage.Source = "화염 분사기";
                        e.TakeDamage(Dmg(3.5f + 1.6f * flame), e.AimPoint, look, true, false, false);
                        e.ApplyBurn(Dmg(6f + 2f * flame));
                    }
                    if (flame >= MaxLevel && player.Speed01 > 0.2f) NOFireTrail.Drop(feet, Dmg(6f));
                }
            }

            // ---- tesla coil -> MAX: 6-long chains that stun
            int tesla = Level("tesla");
            if (tesla > 0)
            {
                teslaTimer -= dt * haste;
                if (teslaTimer <= 0f)
                {
                    bool max = tesla >= MaxLevel;
                    teslaTimer = Mathf.Max(0.45f, 1.3f - 0.12f * tesla);
                    var first = Nearest(center, 12f);
                    if (first != null)
                    {
                        NOFx.Instance.Lightning(center + Vector3.up * 0.6f, first.AimPoint, Colors[8]);
                        NODamage.Source = "테슬라 코일";
                        first.TakeDamage(Dmg(12f + 4f * tesla), first.AimPoint, Vector3.down, true, false, false);
                        first.ApplyShock();
                        if (max) first.Stun(0.6f);
                        Chain(first, (max ? 6 : 1 + tesla / 2) + P, Dmg(10f + 3f * tesla), Colors[8], max);
                    }
                }
            }

            // ---- shockwave ring -> MAX: stuns + triple damage
            int shock = Level("shock");
            if (shock > 0)
            {
                shockTimer -= dt * haste;
                if (shockTimer <= 0f)
                {
                    bool max = shock >= MaxLevel;
                    shockTimer = Mathf.Max(2.5f, 5.5f - 0.4f * shock);
                    float radius = (5f + 0.7f * shock) * A;
                    // a ground ring, not a fire blast: an explosion at the player's own feet left orange smudges under the gun
                    NOFx.Instance.GroundPulse(feet, Colors[9], radius);
                    int n = NOSpatialGrid.Query(feet, radius, gridBuf);
                    for (int i = 0; i < n; i++)
                    {
                        var e = gridBuf[i];
                        NODamage.Source = "충격파 발생기";
                        e.TakeDamage(Dmg((10f + 5f * shock) * (max ? 3f : 1f)), e.AimPoint, (e.transform.position - feet).normalized, true, false, false);
                        e.Knockback(e.transform.position - feet, 10f);
                        if (max) e.Stun(1.2f);
                    }
                }
            }

            // ---- support drones -> MAX: three with explosive rounds
            if (drones.Count > 0)
            {
                int dl = Level("drone");
                bool max = dl >= MaxLevel;
                for (int i = 0; i < drones.Count; i++)
                {
                    var d = drones[i];
                    // hover well overhead: at 1.6 m out and just above eye level each drone swung through the view as a
                    // giant outlined gun; 2.2 m out and 1.7 m over the eye they sit above the frame unless you look up
                    Vector3 home = center + Quaternion.Euler(0f, i * 120f + Time.time * 20f, 0f) * new Vector3(2f, 2.4f, -0.9f);
                    d.position = Vector3.Lerp(d.position, home, dt * 5f);
                    droneCd[i] -= dt * haste;
                    if (droneCd[i] > 0f) continue;
                    var tgt = Nearest(d.position, 22f);
                    if (tgt == null) continue;
                    droneCd[i] = Mathf.Max(0.18f, 0.55f - 0.05f * dl);
                    d.rotation = Quaternion.LookRotation(tgt.AimPoint - d.position);
                    NOFx.Instance.Tracer(d.position, tgt.AimPoint, Colors[10], 0.03f, 0.06f);
                    NODamage.Source = "지원 드론";
                    if (max) NOCombat.Explode(tgt.AimPoint, 1.8f, Dmg(10f + 3f * dl), true, true);
                    else tgt.TakeDamage(Dmg(7f + 3f * dl), tgt.AimPoint, (tgt.AimPoint - d.position).normalized, true, false, false);
                }
            }

            // ---- frost field -> MAX: freeze (full stop) + shatter damage
            int frost = Level("frost");
            if (frost > 0)
            {
                bool max = frost >= MaxLevel;
                float radius = (4f + 0.6f * frost) * A;
                frostRing.position = feet + Vector3.up * 0.04f;
                frostRing.localScale = new Vector3(radius, 1f, radius);
                frostRing.Rotate(0f, -30f * dt, 0f);
                frostTick -= dt * haste;
                if (frostTick <= 0f)
                {
                    frostTick = 0.5f;
                    int n = NOSpatialGrid.Query(feet, radius, gridBuf);
                    for (int i = 0; i < n; i++)
                    {
                        var e = gridBuf[i];
                        e.Slow(0.7f);
                        e.ApplyChill(max ? 2 : 1);
                        NODamage.Source = "냉각 필드";
                        e.TakeDamage(Dmg((1.5f + 1f * frost) * (max ? 2f : 1f)), e.AimPoint, Vector3.down, true, false, false);
                    }
                }
            }
        }

        static NOEnemy Nearest(Vector3 p, float range)
        {
            int n = NOSpatialGrid.Query(p, range, gridBuf);
            NOEnemy best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var e = gridBuf[i];
                if (e.IsDead) continue;
                float d = (e.AimPoint - p).sqrMagnitude;
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        static readonly NOEnemy[] chainBuf = new NOEnemy[48];
        // item hook: "전격 코일" arcs to nearby enemies on hit (guarded against re-entry)
        static int chainDepth;
        public static void ChainHit(NOEnemy from, float dmg)
        {
            if (chainDepth > 0 || from == null) return;
            chainDepth++;
            var prevSrc = NODamage.Source;
            NODamage.Source = "전격 코일";
            from.ApplyShock();
            try { Chain(from, 3, dmg, new Color(0.5f, 0.75f, 1f), false); }
            finally { chainDepth--; NODamage.Source = prevSrc; }
        }

        static void Chain(NOEnemy from, int jumps, float dmg, Color c, bool stun)
        {
            var done = NOScratch.RentSet();
            done.Add(from);
            var cur = from;
            for (int j = 0; j < jumps && cur != null; j++)
            {
                int n = NOSpatialGrid.Query(cur.transform.position, 7f, chainBuf);
                NOEnemy next = null;
                float bd = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var e = chainBuf[i];
                    if (e.IsDead || done.Contains(e)) continue;
                    float d = (e.transform.position - cur.transform.position).sqrMagnitude;
                    if (d < bd) { bd = d; next = e; }
                }
                if (next == null) break;
                NOFx.Instance.Lightning(cur.AimPoint, next.AimPoint, c);
                next.TakeDamage(dmg, next.AimPoint, (next.AimPoint - cur.AimPoint).normalized, true, false, false);
                next.ApplyShock();
                if (stun) next.Stun(0.6f);
                done.Add(next);
                cur = next;
            }
            NOScratch.Return(done);
        }

        Transform BuildRing(string name, Color c)
        {
            var root = new GameObject(name).transform;
            // the ring is scaled out to the aura radius (3-10 m), so its unit-size band must stay hair-thin to read as a line;
            // no ground fill: seen from eye height even a faint disc dithered into an orange puck around the gun
            NOMaterials.Ring(root, Vector3.zero, 1f, 0.012f, NOMaterials.Emissive(c, 1.3f), 64, 0.5f);
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = NOLayers.IgnoreRaycast;
            return root;
        }

        // the Quaternius gun drone (same model the enemy drones use), outlined in the skill colour
        static bool DroneBody(Transform t, float size, Color c)
        {
            var mesh = NOBaked.FriendlyMesh(EnemyKind.Drone, c, out var mat);
            if (mesh == null) return false;
            var go = new GameObject("Body");
            go.transform.SetParent(t, false);
            float s = size / Mathf.Max(0.01f, Mathf.Max(mesh.bounds.size.x, Mathf.Max(mesh.bounds.size.y, mesh.bounds.size.z)));
            go.transform.localScale = Vector3.one * s;
            go.transform.localPosition = -mesh.bounds.center * s;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return true;
        }

        void RebuildOrbiters()
        {
            int want = Mathf.Min(10, (Level("orbit") >= MaxLevel ? 6 : Mathf.Min(5, Level("orbit") + 1)) + (player != null ? player.Stats.projBonus : 0));
            var mat = NOMaterials.Emissive(Colors[1], 3f);
            var dark = NOMaterials.Lit(NOMaterials.Gunmetal, 0.8f, 0.6f);
            while (orbiters.Count < want)
            {
                var t = new GameObject("Orbit Drone").transform;
                if (!DroneBody(t, 0.5f, Colors[1]))
                {
                    NOMaterials.Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.28f, 0.08f, 0.28f), dark);
                    NOMaterials.Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.5f, 0.03f, 0.06f), mat);
                    NOMaterials.Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.06f, 0.03f, 0.5f), mat);
                }
                var trail = t.gameObject.AddComponent<TrailRenderer>();
                trail.time = 0.25f;
                trail.startWidth = 0.12f;
                trail.endWidth = 0f;
                trail.sharedMaterial = NOMaterials.AdditiveInstance(new Color(0.3f, 0.95f, 1f, 0.35f));
                foreach (var r in t.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.gameObject.layer = NOLayers.IgnoreRaycast; }
                orbiters.Add(t);
            }
        }

        void RebuildDrones()
        {
            int want = Mathf.Min(6, (Level("drone") >= MaxLevel ? 3 : 1) + (player != null ? player.Stats.projBonus : 0));
            var body = NOMaterials.Lit(new Color(0.12f, 0.14f, 0.12f), 0.7f, 0.6f);
            var eye = NOMaterials.Emissive(Colors[10], 2.5f);
            while (drones.Count < want)
            {
                var t = new GameObject("Support Drone").transform;
                t.position = player != null ? player.transform.position + Vector3.up * 2f : Vector3.zero;
                if (!DroneBody(t, 0.85f, Colors[10]))
                {
                    NOMaterials.Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.36f, 0.16f, 0.46f), body);
                    NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0f, 0f, 0.24f), new Vector3(0.14f, 0.07f, 0.08f), eye);
                    NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.12f, 0f), new Vector3(0.7f, 0.02f, 0.08f), body);
                }
                foreach (var r in t.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.gameObject.layer = NOLayers.IgnoreRaycast; }
                drones.Add(t);
                droneCd.Add(0f);
            }
        }
    }

    // thrown saw blade: flies out, returns to the player; MAX blades spiral outwards instead
    public class NOSaw : MonoBehaviour
    {
        Vector3 origin, dir;
        float damage, range, t;
        bool spiral;
        TrailRenderer trail;
        readonly Dictionary<NOEnemy, float> hitAt = new Dictionary<NOEnemy, float>();
        static readonly NOEnemy[] buf = new NOEnemy[32];
        static Material mat;

        static Material sawMat, trailMat;
        // steel with a hot edge glow
        static Material SawMat
        {
            get
            {
                if (sawMat != null) return sawMat;
                // darker steel: the near-white blade read as a blank white cut-out against the night street
                sawMat = new Material(NOMaterials.Lit(new Color(0.6f, 0.62f, 0.68f), 0.95f, 0.85f)) { name = "Saw Steel" };
                sawMat.EnableKeyword("_EMISSION");
                sawMat.SetColor("_EmissionColor", new Color(0.18f, 0.18f, 0.22f));
                sawMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                return sawMat;
            }
        }

        public static void Throw(Vector3 from, Vector3 direction, float damage, float range, bool spiral)
        {
            if (mat == null) mat = NOMaterials.Lit(new Color(0.8f, 0.82f, 0.88f), 0.9f, 0.8f);
            var go = new GameObject("Saw Blade");
            go.layer = NOLayers.IgnoreRaycast;
            go.transform.position = from;
            var blade = NOModels.Spawn("SawBlade", go.transform, 0.85f, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), false, m => SawMat);
            if (blade == null)
            {
                NOMaterials.Part(PrimitiveType.Cylinder, go.transform, Vector3.zero, new Vector3(0.7f, 0.02f, 0.7f), mat);
                NOMaterials.Part(PrimitiveType.Cylinder, go.transform, Vector3.zero, new Vector3(0.74f, 0.01f, 0.74f), NOMaterials.Emissive(NOPassives.Colors[6], 1.5f));
            }
            else
            {
                var trail = go.AddComponent<TrailRenderer>();
                trail.time = 0.12f; trail.startWidth = 0.5f; trail.endWidth = 0f;
                if (trailMat == null) trailMat = NOMaterials.AdditiveInstance(new Color(0.85f, 0.9f, 1f, 0.3f));
                trail.sharedMaterial = trailMat;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.gameObject.layer = NOLayers.IgnoreRaycast; }
            var s = go.AddComponent<NOSaw>();
            s.origin = from; s.dir = direction.normalized; s.damage = damage; s.range = range; s.spiral = spiral;
            s.trail = go.GetComponent<TrailRenderer>();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            transform.Rotate(0f, 1440f * dt, 0f, Space.World);   // the blade screams round
            var player = NOGame.Instance.Player;
            Vector3 anchor = player != null ? player.transform.position + Vector3.up * 0.9f : origin;
            if (spiral)
            {
                float r = Mathf.Min(range, 1.5f + t * 4f);
                float a = Mathf.Atan2(dir.z, dir.x) + t * 4f;
                transform.position = anchor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (t > 3f) { Destroy(gameObject); return; }
            }
            else
            {
                // out-and-back arc (sin curve)
                float k = t / 1.4f;
                if (k >= 1f) { Destroy(gameObject); return; }
                float dist = Mathf.Sin(k * Mathf.PI) * range;
                transform.position = Vector3.Lerp(origin, anchor, k) + dir * dist;
            }
            transform.Rotate(0f, 1400f * dt, 0f);
            // thrown from and caught at chest height: full size, the blade swept across the lens as a white disc
            if (player != null)
            {
                float fit = Mathf.Clamp01((Vector3.Distance(player.Cam.transform.position, transform.position) - 0.8f) / 1.7f);
                transform.localScale = Vector3.one * fit;
                if (trail != null) trail.widthMultiplier = fit;
            }
            int n = NOSpatialGrid.Query(transform.position, 1.2f, buf);
            for (int i = 0; i < n; i++)
            {
                var e = buf[i];
                if (e.IsDead || Mathf.Abs(e.AimPoint.y - transform.position.y) > 1.6f) continue;
                if (hitAt.TryGetValue(e, out float last) && Time.time - last < 0.35f) continue;
                hitAt[e] = Time.time;
                NODamage.Source = "회전 톱날";
                e.TakeDamage(damage, transform.position, (e.transform.position - transform.position).normalized, true, false, false);
            }
        }
    }

    // flamethrower MAX: a patch of burning ground
    public class NOFireTrail : MonoBehaviour
    {
        float damage, life = 2.5f, tick;
        static readonly NOEnemy[] buf = new NOEnemy[32];
        static Material mat;
        static float lastDrop;
        static Vector3 lastPos;

        public static void Drop(Vector3 pos, float damage)
        {
            if (Time.time - lastDrop < 0.25f || (pos - lastPos).sqrMagnitude < 1.2f) return;
            lastDrop = Time.time;
            lastPos = pos;
            if (mat == null) mat = NOMaterials.GroundGlow(new Color(1f, 0.35f, 0.05f, 0.45f));
            var go = new GameObject("Fire Trail");
            go.transform.position = pos + Vector3.up * 0.05f;
            NOMaterials.GroundDisc(go.transform, Vector3.zero, 0.85f, mat);
            go.AddComponent<NOFireTrail>().damage = damage;
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) { Destroy(gameObject); return; }
            tick -= Time.deltaTime;
            if (tick > 0f) return;
            tick = 0.4f;
            if (Random.value < 0.5f) NOFx.Instance.Burst(transform.position + Vector3.up * 0.2f, new Color(1f, 0.45f, 0.1f), 2);
            int n = NOSpatialGrid.Query(transform.position, 0.9f, buf);
            NODamage.Source = "화염 분사기";
            for (int i = 0; i < n; i++) buf[i].TakeDamage(damage, buf[i].AimPoint, Vector3.up, true, false, false);
        }
    }

    public class NOMissile : MonoBehaviour
    {
        NOEnemy target;
        float damage, splash, life = 3f;
        Vector3 vel;

        static Material trailMat;

        public static void Fire(Vector3 from, NOEnemy target, float damage, float splash)
        {
            var go = new GameObject("Micro Missile");
            go.transform.position = from;
            NOMaterials.Part(PrimitiveType.Cube, go.transform, Vector3.zero, new Vector3(0.08f, 0.08f, 0.3f), NOMaterials.Emissive(NOPassives.Colors[3], 6f));
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.3f;
            trail.startWidth = 0.1f;
            trail.endWidth = 0f;
            if (trailMat == null) trailMat = NOMaterials.AdditiveInstance(new Color(1f, 0.4f, 0.5f, 0.6f));
            trail.sharedMaterial = trailMat;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.gameObject.layer = NOLayers.IgnoreRaycast; }
            var m = go.AddComponent<NOMissile>();
            m.target = target;
            m.damage = damage;
            m.splash = splash;
            m.vel = (Vector3.up + Random.insideUnitSphere * 0.6f) * 8f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            if (target == null || target.IsDead)
            {
                if (life < 2.2f || target == null) { Destroy(gameObject); return; }
            }
            Vector3 aim = target != null ? target.AimPoint : transform.position + vel;
            Vector3 desired = (aim - transform.position).normalized * 26f;
            vel = Vector3.MoveTowards(vel, desired, dt * 70f);
            transform.position += vel * dt;
            if (vel.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(vel);
            if (target != null && (aim - transform.position).sqrMagnitude < 0.6f * 0.6f)
            {
                NODamage.Source = "마이크로 미사일";
                if (splash > 0f) NOCombat.Explode(transform.position, splash, damage, true, true);
                else target.TakeDamage(damage, transform.position, vel.normalized, true, false);
                NOFx.Instance.Burst(transform.position, NOPassives.Colors[3], 10);
                Destroy(gameObject);
            }
            else if (life <= 0f) Destroy(gameObject);
        }
    }

    public class NOMine : MonoBehaviour
    {
        static readonly NOEnemy[] mineBuf = new NOEnemy[16];
        float damage, radius, arm = 0.6f, life = 18f;
        int blasts = 1;
        Renderer light;

        public static void Drop(Vector3 pos, float damage, float radius, int blasts = 1)
        {
            var go = new GameObject("Neon Mine");
            go.transform.position = pos;
            var mineModel = NOModels.Spawn("Landmine", go.transform, 0.55f, Vector3.zero, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), true,
                m => m != null && m.HasProperty("_Color") && m.color.r > 0.5f && m.color.g < 0.35f ? NOMaterials.Emissive(NOPassives.Colors[4], 6f) : m);
            if (mineModel == null) NOMaterials.Part(PrimitiveType.Cylinder, go.transform, Vector3.up * 0.04f, new Vector3(0.45f, 0.04f, 0.45f), NOMaterials.Lit(NOMaterials.Gunmetal, 0.8f, 0.6f));
            var l = NOMaterials.Part(PrimitiveType.Cylinder, go.transform, Vector3.up * 0.09f, new Vector3(0.2f, 0.02f, 0.2f), NOMaterials.Emissive(NOPassives.Colors[4], 8f));
            if (mineModel != null) l.transform.localScale = new Vector3(0.12f, 0.01f, 0.12f);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.gameObject.layer = NOLayers.IgnoreRaycast; }
            var m = go.AddComponent<NOMine>();
            m.damage = damage;
            m.radius = radius;
            m.blasts = blasts;
            m.light = l.GetComponent<Renderer>();
        }

        void Update()
        {
            arm -= Time.deltaTime;
            life -= Time.deltaTime;
            light.enabled = arm > 0f || Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
            if (life <= 0f) { Destroy(gameObject); return; }
            if (arm > 0f) return;
            int n = NOSpatialGrid.Query(transform.position, 1.8f, mineBuf);
            for (int i = 0; i < n; i++)
            {
                var e = mineBuf[i];
                if ((e.transform.position - transform.position).sqrMagnitude < 1.8f * 1.8f)
                {
                    NODamage.Source = "네온 지뢰";
                    NOCombat.Explode(transform.position + Vector3.up * 0.5f, radius, damage, true, true);
                    for (int b = 1; b < blasts; b++)
                        NOCombat.Explode(transform.position + Vector3.up * 0.5f + Random.insideUnitSphere * radius * 0.8f, radius * 0.7f, damage * 0.6f, true, true);
                    // incendiary charge: everything caught in the blast keeps burning
                    int burnN = NOSpatialGrid.Query(transform.position, radius, mineBuf);
                    for (int k = 0; k < burnN; k++) mineBuf[k].ApplyBurn(damage * 0.15f);
                    Destroy(gameObject);
                    return;
                }
            }
        }
    }
}
