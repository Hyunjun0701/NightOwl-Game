using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Chest-only ITEMS (Megabonk-style): stacking procs, status effects and conditionals that combine into builds.
    // Level-ups never offer these - level-ups grow the arsenal (weapon / auto skills / tomes), chests grow the build.
    public static class NOItems
    {
        static NOGame G => NOGame.Instance;
        static PlayerStats S => NOGame.Instance.Player.Stats;

        // item tags (shown on the card) - the synergy language of the run
        public const string TagBurn = "화상", TagShock = "감전", TagFrost = "빙결", TagBleed = "출혈", TagKill = "처치", TagCrit = "치명", TagGuard = "생존", TagUtil = "유틸";

        static PerkDef I(string id, string title, string tag, Color c, int max, System.Func<float, string> desc, System.Action<float> apply, PlayerClass? only = null, bool notMelee = false)
            => new PerkDef { id = id, title = title, color = c, maxStacks = max, descR = desc, applyR = apply, item = true, cat = PerkCat.Item, tag = tag, onlyClass = only, notMelee = notMelee };

        static readonly Color Fire = new Color(1f, 0.45f, 0.12f), Volt = new Color(0.45f, 0.75f, 1f), Ice = new Color(0.6f, 0.92f, 1f), Blood = new Color(0.95f, 0.2f, 0.3f),
            Gold = new Color(1f, 0.8f, 0.25f), Steel = new Color(0.65f, 0.7f, 0.8f), Mint = new Color(0.4f, 1f, 0.7f), Violet = new Color(0.8f, 0.5f, 1f);

        public static readonly PerkDef[] All =
        {
            // ---- inflictors
            I("i_burn", "소이탄", TagBurn, Fire, 99, m => $"무기 적중 시 {10f * m:0}% 확률로 화상", m => S.burnOnHit += 0.10f * m),
            I("i_shock", "과전류 탄창", TagShock, Volt, 99, m => $"무기 적중 시 {10f * m:0}% 확률로 감전", m => S.shockOnHit += 0.10f * m),
            I("i_chill", "극저온 탄두", TagFrost, Ice, 99, m => $"무기 적중 시 {12f * m:0}% 확률로 냉각 (3중첩 = 빙결)", m => S.chillOnHit += 0.12f * m),
            I("i_bleed", "톱니 탄심", TagBleed, Blood, 99, m => $"치명타 시 {40f * m:0}% 확률로 출혈", m => S.bleedOnCrit += 0.4f * m),
            I("i_ignite", "네온 점화기", TagBurn, Fire, 99, m => $"자동 스킬 피해가 {8f * m:0}% 확률로 화상", m => S.skillBurn += 0.08f * m),
            // ---- payoffs
            I("i_conduct", "도체 코팅", TagShock, Volt, 99, m => $"감전된 적에게 피해 +{25f * m:0}%", m => S.vsShocked += 0.25f * m),
            I("i_brittle", "취성 파쇄기", TagFrost, Ice, 99, m => $"빙결된 적에게 피해 +{50f * m:0}%", m => S.vsFrozen += 0.5f * m),
            I("i_kindle", "연소 촉진제", TagBurn, Fire, 99, m => $"화상 입은 적에게 피해 +{20f * m:0}%", m => S.vsBurning += 0.2f * m),
            I("i_flashpoint", "발화점", TagBurn, Fire, 99, m => $"화상 입은 적 처치 시 {35f * m:0}% 확률로 폭발", m => S.burnKillBlast += 0.35f * m),
            I("i_arc", "연쇄 방전기", TagShock, Volt, 99, m => $"감전된 적 처치 시 {40f * m:0}% 확률로 번개 3연쇄", m => S.shockKillChain += 0.4f * m),
            I("i_spread", "화염 전파", TagBurn, Fire, 99, m => $"화상 입은 적 처치 시 {50f * m:0}% 확률로 주변에 불이 옮겨붙음", m => S.burnSpread += 0.5f * m),
            I("i_vamp", "혈액 순환기", TagBleed, Blood, 99, m => $"출혈 중인 적 처치 시 체력 +{3f * m:0}", m => S.bleedKillHeal += 3f * m),
            // ---- on kill / procs
            I("boom", "폭발 잔해", TagKill, new Color(1f, 0.45f, 0.15f), 5, m => $"처치 시 {8f * m:0}% 확률로 폭발", m => S.explodeOnKill += 0.08f * m),
            I("zap", "전격 코일", TagShock, Volt, 99, m => $"적중 시 {6f * m:0}% 확률로 연쇄 번개 (감전 부여)", m => S.chainOnHit += 0.06f * m),
            I("leech", "생체 흡수", TagKill, Blood, 99, m => $"처치 시 체력 +{3f * m:0}", m => S.lifeOnKill += 3f * m),
            I("i_adren", "아드레날린 주입기", TagKill, Mint, 99, m => $"처치 시 3초간 이동·연사 +{12f * m:0}%", m => S.adrenaline += 0.12f * m),
            I("i_soul", "영혼 수확기", TagKill, Violet, 99, m => $"처치할 때마다 영혼 축적 → 경험치 구슬 (스택당 +{30f * m:0}% 빠르게)", m => S.soulHarvest += 0.3f * m),
            I("i_exec", "처형 프로토콜", TagKill, Blood, 4, m => $"체력 {8f * m:0}% 이하 일반 적을 즉시 처치", m => S.execute = Mathf.Min(0.3f, S.execute + 0.08f * m)),
            // ---- crit
            I("crit", "치명 조준경", TagCrit, Gold, 99, m => $"치명타 확률 +{5f * m:0}%", m => S.critChance += 0.05f * m),
            I("critdmg", "과부하 탄심", TagCrit, new Color(1f, 0.55f, 0.1f), 99, m => $"치명타 피해 +{30f * m:0}%", m => S.critMult += 0.3f * m),
            I("head", "정밀 조준 칩", TagCrit, NOMaterials.Red, 99, m => $"헤드샷 배율 +{0.6f * m:0.0}", m => S.headshotMult += 0.6f * m, notMelee: true),
            // ---- conditionals
            I("i_berserk", "광전사 칩", TagGuard, Blood, 99, m => $"체력 50% 이하일 때 피해 +{30f * m:0}%", m => S.berserk += 0.3f * m),
            I("i_air", "공중 사격 모듈", TagUtil, new Color(0.45f, 0.9f, 1f), 99, m => $"공중에 있을 때 피해 +{25f * m:0}%", m => S.airborne += 0.25f * m),
            I("i_elite", "엘리트 사냥꾼", TagKill, Gold, 99, m => $"엘리트·보스에게 피해 +{25f * m:0}%", m => S.eliteHunter += 0.25f * m),
            I("i_close", "근접 증폭기", TagUtil, new Color(1f, 0.6f, 0.3f), 99, m => $"8m 이내 적에게 피해 +{20f * m:0}%", m => S.closeRange += 0.2f * m),
            // ---- survival
            I("armor", "복합 장갑판", TagGuard, Steel, 99, m => $"받는 피해 -{5f * m:0}%  (최대 60%)", m => S.armor = Mathf.Min(0.6f, S.armor + 0.05f * m)),
            I("i_thorns", "반응 장갑", TagGuard, Steel, 99, m => $"피격 시 충격파 (피해 {40f * m:0}, 6초마다)", m => S.thorns += 40f * m),
            I("i_shield", "보호막 발생기", TagGuard, Ice, 5, m => $"{Mathf.Max(4f, 14f - 2f * m):0}초마다 피해 1회 무효", m => S.shieldEvery = Mathf.Max(4f, (S.shieldEvery > 0f ? S.shieldEvery : 16f) - 2f * m)),
            I("i_regen", "재생 나노봇", TagGuard, Mint, 99, m => $"초당 체력 +{1f * m:0.0}", m => S.regen += 1f * m),
            // ---- utility
            I("jump", "추진 부츠", TagUtil, new Color(0.45f, 0.9f, 1f), 2, m => $"공중 점프 +1, 점프 높이 +{10f * m:0}%", m => { S.extraJumps++; S.jumpMult += 0.1f * m; }),
            I("credit", "암시장 계약", TagUtil, NOMaterials.Amber, 99, m => $"처치 보상 +{20f * m:0}%", m => G.creditMult *= 1f + 0.2f * m),
            I("mag", "확장 탄창", TagUtil, NOMaterials.Cyan, 6, m => $"탄창 용량 +{25f * m:0}%", m => { for (int i = 0; i < Mathf.RoundToInt(m); i++) G.Player.Weapons.OnMagPerk(); }, notMelee: true),
            I("reload", "자동 장전기", TagUtil, NOMaterials.Cyan, 8, m => $"재장전 속도 +{30f * m:0}%", m => S.reloadMult /= 1f + 0.3f * m, notMelee: true),
            I("tdmg", "터렛 오버클럭", TagUtil, NOMaterials.Magenta, 99, m => $"터렛 피해 +{25f * m:0}%", m => G.turretDamageMult *= 1f + 0.25f * m, PlayerClass.Engineer),
            I("trange", "광역 센서망", TagUtil, NOMaterials.Magenta, 3, m => $"터렛 사거리 +{12f * m:0}%", m => G.turretRangeMult *= 1f + 0.12f * m, PlayerClass.Engineer),
        };

        // evolution recipes: an auto skill only reaches MAX while you own its catalyst item
        public static readonly Dictionary<string, string> Catalyst = new Dictionary<string, string>
        {
            { "aura", "i_kindle" }, { "orbit", "i_close" }, { "surge", "i_shock" }, { "missile", "boom" }, { "mine", "i_flashpoint" }, { "magnet", "i_soul" },
            { "saw", "i_bleed" }, { "flame", "i_spread" }, { "tesla", "i_conduct" }, { "shock", "i_thorns" }, { "drone", "crit" }, { "frost", "i_chill" },
        };

        public static bool Owns(string id) => NOPerks.StackOf(id) > 0;
        public static string TitleOf(string id) { foreach (var p in All) if (p.id == id) return p.title; return id; }

        // ------------------------------------------------------------------ runtime hooks
        static float adrenalineT, shieldT, thornsCd, soulMeter;
        public static bool ShieldReady => S.shieldEvery > 0f && shieldT <= 0f;
        public static float AdrenalineBoost => adrenalineT > 0f ? S.adrenaline : 0f;

        public static void ResetRun() { adrenalineT = shieldT = thornsCd = soulMeter = 0f; }

        public static void Tick(NOPlayer p, float dt)
        {
            adrenalineT -= dt;
            if (shieldT > 0f) shieldT -= dt;
            thornsCd -= dt;
            if (p.Stats.regen > 0f && !p.IsDead) p.Heal(p.Stats.regen * dt);
        }

        // weapon / skill hit on an enemy (host, byPlayer): amplifiers, procs, execute. Returns the final damage.
        public static float ModifyHit(NOEnemy e, float amount, bool crit, bool direct)
        {
            var g = G;
            if (g == null || g.Player == null) return amount;
            var s = g.Player.Stats;
            float mult = 1f;
            if (e.Shocked) mult += s.vsShocked;
            if (e.Frozen) mult += s.vsFrozen;
            if (e.Burning) mult += s.vsBurning;
            if (e.Affix != EnemyAffix.None || e.Kind == EnemyKind.Titan) mult += s.eliteHunter;
            var pl = g.Player;
            if (s.berserk > 0f && pl.Health < pl.MaxHealth * 0.5f) mult += s.berserk;
            if (s.airborne > 0f && !pl.Grounded) mult += s.airborne;
            if (s.closeRange > 0f && (e.transform.position - pl.transform.position).sqrMagnitude < 64f) mult += s.closeRange;
            amount *= mult;
            if (!NOEnemy.InDot)
            {
                if (direct)
                {
                    if (s.burnOnHit > 0f && Random.value < s.burnOnHit) e.ApplyBurn(8f + 4f * g.WaveIndex);
                    if (s.shockOnHit > 0f && Random.value < s.shockOnHit) e.ApplyShock();
                    if (s.chillOnHit > 0f && Random.value < s.chillOnHit) e.ApplyChill();
                }
                else if (s.skillBurn > 0f && Random.value < s.skillBurn) e.ApplyBurn(6f + 3f * g.WaveIndex);
                if (crit && s.bleedOnCrit > 0f && Random.value < s.bleedOnCrit) e.ApplyBleed(amount * 0.4f + 6f);
                // execute: finish off a weakened regular infected outright
                if (s.execute > 0f && e.Affix == EnemyAffix.None && e.Kind != EnemyKind.Titan && e.Health - amount < e.MaxHealth * s.execute && e.Health - amount > 0f)
                {
                    NOFx.Instance.Burst(e.AimPoint, new Color(1f, 0.2f, 0.25f), 8);
                    return e.Health + 1f;
                }
            }
            return amount;
        }

        // kill by a player (host): status payoffs and on-kill procs
        public static void OnKill(NOEnemy e)
        {
            var g = G;
            var s = g.Player.Stats;
            string prev = NODamage.Source;
            try
            {
                if (e.Burning && s.burnKillBlast > 0f && Random.value < s.burnKillBlast)
                {
                    NODamage.Source = "발화점";
                    NOCombat.Explode(e.AimPoint, 3.2f, 40f * s.damageMult, true, true);
                }
                if (e.Burning && s.burnSpread > 0f && Random.value < s.burnSpread)
                {
                    int spread = 0;
                    foreach (var o in g.Alive)
                    {
                        if (o == null || o.IsDead || o == e || o.Burning) continue;
                        if ((o.transform.position - e.transform.position).sqrMagnitude > 25f) continue;
                        o.ApplyBurn(8f + 4f * g.WaveIndex);
                        NOFx.Instance.Tracer(e.AimPoint, o.AimPoint, new Color(1f, 0.5f, 0.1f), 0.05f, 0.15f);
                        if (++spread >= 3) break;
                    }
                }
                if (e.Shocked && s.shockKillChain > 0f && Random.value < s.shockKillChain)
                {
                    NODamage.Source = "연쇄 방전기";
                    NOPassives.ChainFrom(e, 3, 20f * s.damageMult);
                }
                if (e.Bleeding && s.bleedKillHeal > 0f) g.Player.Heal(s.bleedKillHeal);
                if (s.adrenaline > 0f) adrenalineT = 3f;
                if (s.soulHarvest > 0f)
                {
                    soulMeter += 1f + s.soulHarvest;
                    if (soulMeter >= 14f)
                    {
                        soulMeter = 0f;
                        NOPickup.Spawn(e.AimPoint, PickupKind.Exp, 20 + g.WaveIndex * 8);
                    }
                }
            }
            finally { NODamage.Source = prev; }
        }

        // the local player is about to take damage: shield / reactive armour. Returns true when the hit is negated.
        public static bool OnPlayerHurt(NOPlayer p)
        {
            var s = p.Stats;
            if (s.thorns > 0f && thornsCd <= 0f)
            {
                thornsCd = 6f;
                string prev = NODamage.Source;
                NODamage.Source = "반응 장갑";
                NOFx.Instance.Shockwave(p.transform.position, 5f, new Color(0.65f, 0.7f, 0.8f));
                foreach (var e in G.Alive)
                {
                    if (e == null || e.IsDead) continue;
                    Vector3 d = e.transform.position - p.transform.position;
                    if (d.sqrMagnitude > 25f) continue;
                    e.TakeDamage(s.thorns * s.damageMult, e.AimPoint, d.normalized, true, false, false);
                    e.Knockback(d, 9f);
                }
                NODamage.Source = prev;
            }
            if (ShieldReady)
            {
                shieldT = s.shieldEvery;
                NOFx.Instance.Burst(p.transform.position + Vector3.up, new Color(0.6f, 0.92f, 1f), 20);
                NOAudio.Instance.PlayUIPitched(NOSynth.CritTing(), 0.5f, 0.6f);
                return true;
            }
            return false;
        }
    }
}
