using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // three separate growth tracks (Megabonk structure):
    //   level-up -> WEAPON upgrades, auto SKILLS (3 slots) and TOMES (4 slots, shared stat axes)
    //   chests   -> ITEMS (unlimited stacking procs / statuses / conditionals, see NOItems)
    public enum PerkCat { Weapon, Skill, Tome, Item, Misc }

    public class PerkDef
    {
        public string id;
        public string title;
        public string description;
        public Color color;
        public System.Action apply;
        public int maxStacks = 3;
        public string passiveId;
        public System.Func<string> titleFn, descFn;
        // rarity-scaled card: applyR(mult) / descR(mult); a rolled offer is a clone carrying its tier
        public System.Action<float> applyR;
        public System.Func<float, string> descR;
        public Rarity rarity;
        public bool item;          // chest item
        public PerkCat cat = PerkCat.Misc;
        public string tag;         // item synergy tag
        public PlayerClass? onlyClass;
        public bool notMelee;
        public PerkDef WithRarity(Rarity r) { var c = (PerkDef)MemberwiseClone(); c.rarity = r; return c; }
        public string Title => titleFn != null ? titleFn() : passiveId != null ? $"{title}  Lv.{NOPassives.Instance.Level(passiveId) + 1}" : cat == PerkCat.Tome ? $"{title}  Lv.{NOPerks.StackOf(id) + 1}" : title;
        public string Desc => descR != null ? descR(NORarity.Multiplier(rarity)) : descFn != null ? descFn() : passiveId != null ? NOPerks.SkillDesc(this) : description;
    }

    public static class NOPerks
    {
        public const int SkillSlots = 3, TomeSlots = 4, TomeMax = 5;
        static readonly Dictionary<string, int> Stacks = new Dictionary<string, int>();

        static NOGame G => NOGame.Instance;
        static PlayerStats S => NOGame.Instance.Player.Stats;

        static PerkDef Tome(string id, string title, Color c, System.Func<float, string> desc, System.Action<float> apply)
            => new PerkDef { id = id, title = title, color = c, maxStacks = TomeMax, descR = desc, applyR = apply, cat = PerkCat.Tome };

        static PerkDef Skill(string id, int i) => new PerkDef { id = id, passiveId = id, title = NOPassives.Names[i], color = NOPassives.Colors[i], maxStacks = NOPassives.MaxLevel, apply = () => { }, cat = PerkCat.Skill };

        // level-up cards: weapon, skills, tomes (+ fallback misc when everything is full)
        public static readonly PerkDef[] All =
        {
            new PerkDef { id = "weapon", title = "무기 강화", color = new Color(1f, 0.75f, 0.2f), maxStacks = NOWeaponController.MaxWeaponLevel - 1, cat = PerkCat.Weapon,
                titleFn = () => G.Player.Weapons.UpgradeTitle, descFn = () => G.Player.Weapons.DescribeLevel(G.Player.Weapons.WeaponLevel + 1),
                apply = () => G.Player.Weapons.UpgradeWeapon() },
            Skill("aura", 0), Skill("orbit", 1), Skill("surge", 2), Skill("missile", 3), Skill("mine", 4), Skill("magnet", 5),
            Skill("saw", 6), Skill("flame", 7), Skill("tesla", 8), Skill("shock", 9), Skill("drone", 10), Skill("frost", 11),
            Tome("t_dmg", "화력 토메", NOMaterials.Red, m => $"모든 피해 +{15f * m:0}%", m => S.damageMult *= 1f + 0.15f * m),
            Tome("t_rof", "연사 토메", NOMaterials.Amber, m => $"무기 연사 속도 +{10f * m:0}%", m => S.fireRateMult *= 1f + 0.10f * m),
            Tome("t_area", "범위 토메", new Color(0.7f, 0.5f, 1f), m => $"자동 스킬 범위 +{12f * m:0}%", m => { S.areaMult += 0.12f * m; NOPassives.Instance.RefreshCounts(); }),
            Tome("t_proj", "증식 토메", new Color(0.4f, 0.95f, 1f), m => $"자동 스킬 투사체·대상 +{(m >= 2.5f ? 2 : 1)}", m => { S.projBonus += m >= 2.5f ? 2 : 1; NOPassives.Instance.RefreshCounts(); }),
            Tome("t_cd", "가속 토메", new Color(0.55f, 0.85f, 1f), m => $"자동 스킬 속도 +{10f * m:0}%", m => S.skillHaste += 0.10f * m),
            Tome("t_hp", "체력 토메", new Color(0.3f, 1f, 0.5f), m => $"최대 체력 +{20f * m:0}", m => G.Player.AddMaxHealth(20f * m)),
            Tome("t_move", "기동 토메", new Color(0.3f, 1f, 0.5f), m => $"이동 속도 +{6f * m:0}%", m => S.moveMult *= 1f + 0.06f * m),
            Tome("t_luck", "행운 토메", new Color(0.4f, 1f, 0.5f), m => $"행운 +{8f * m:0}  (상자·카드 등급 상승)", m => S.luck += 0.08f * m),
            Tome("t_xp", "학습 토메", new Color(0.45f, 1f, 0.85f), m => $"경험치 획득 +{12f * m:0}%", m => S.xpMult += 0.12f * m),
            Tome("t_crit", "정밀 토메", new Color(1f, 0.85f, 0.2f), m => $"치명타 확률 +{4f * m:0}%, 치명타 피해 +{10f * m:0}%", m => { S.critChance += 0.04f * m; S.critMult += 0.1f * m; }),
            new PerkDef { id = "cash", title = "긴급 자금", color = NOMaterials.Amber, maxStacks = 999, descR = m => $"즉시 +{300f * m:0} CR", applyR = m => G.AddCredits(Mathf.RoundToInt(300f * m), false) },
            new PerkDef { id = "patch", title = "응급 수리", color = new Color(0.3f, 1f, 0.5f), maxStacks = 999, descR = m => $"체력 {40f * m:0}% 회복", applyR = m => G.Player.Heal(G.Player.MaxHealth * 0.4f * m) },
            new PerkDef { id = "nade", title = "폭약 보급", description = "수류탄 +3, 최대치 +2", color = NOMaterials.Amber, maxStacks = 5, apply = () => { G.Player.Weapons.MaxGrenades += 2; G.Player.Weapons.Grenades = Mathf.Min(G.Player.Weapons.MaxGrenades, G.Player.Weapons.Grenades + 3); } },
        };

        // every card id known to the game (level-up + chest items) - network prize lookup, glyphs
        public static IEnumerable<PerkDef> Everything
        {
            get { foreach (var p in All) yield return p; foreach (var p in NOItems.All) yield return p; }
        }

        public static int StackOf(string id) => Stacks.TryGetValue(id, out int n) ? n : 0;

        public static int SkillsOwned { get { int n = 0; foreach (var kv in NOPassives.Instance.Owned) if (kv.Value > 0) n++; return n; } }
        public static int TomesOwned { get { int n = 0; foreach (var p in All) if (p.cat == PerkCat.Tome && StackOf(p.id) > 0) n++; return n; } }

        // a skill's evolution needs its catalyst item; without it the skill tops out one level short
        public static int SkillCap(string id) => NOItems.Catalyst.TryGetValue(id, out var cat) && !NOItems.Owns(cat) ? NOPassives.MaxLevel - 1 : NOPassives.MaxLevel;

        public static string SkillDesc(PerkDef p)
        {
            int lv = NOPassives.Instance.Level(p.passiveId);
            string d = (lv == 0 ? "<color=#FFE066>NEW!</color> " : "") + NOPassives.Describe(p.passiveId, lv + 1);
            if (NOItems.Catalyst.TryGetValue(p.passiveId, out var c) && lv + 1 < NOPassives.MaxLevel)
                d += $"\n<color=#8C95A6>진화 조건: Lv.{NOPassives.MaxLevel} + 아이템 [{NOItems.TitleOf(c)}]{(NOItems.Owns(c) ? " <color=#7CFFB0>보유</color>" : "")}</color>";
            return d;
        }

        static bool ClassOk(PerkDef p)
        {
            var cls = G.SelectedClass;
            if (p.onlyClass.HasValue && p.onlyClass.Value != cls) return false;
            if (p.notMelee && G.Player.Weapons.Melee) return false;
            return true;
        }

        // one CJK glyph per card: the same visual language as the class cards (銃 狙 侍 工)
        static readonly Dictionary<string, string> Glyphs = new Dictionary<string, string>
        {
            { "aura", "蒸" }, { "orbit", "衛" }, { "surge", "雷" }, { "missile", "弾" }, { "mine", "地" }, { "magnet", "磁" },
            { "saw", "鋸" }, { "flame", "炎" }, { "tesla", "電" }, { "shock", "震" }, { "drone", "機" }, { "frost", "氷" },
            { "weapon", "武" }, { "t_dmg", "力" }, { "t_rof", "速" }, { "t_area", "域" }, { "t_proj", "増" }, { "t_cd", "冷" }, { "t_hp", "体" },
            { "t_move", "脚" }, { "t_luck", "運" }, { "t_xp", "学" }, { "t_crit", "急" }, { "cash", "財" }, { "patch", "治" }, { "nade", "爆" },
            { "i_burn", "焼" }, { "i_shock", "感" }, { "i_chill", "凍" }, { "i_bleed", "血" }, { "i_ignite", "火" }, { "i_conduct", "導" },
            { "i_brittle", "砕" }, { "i_kindle", "燃" }, { "i_flashpoint", "爆" }, { "i_arc", "鎖" }, { "i_spread", "延" }, { "i_vamp", "吸" },
            { "boom", "炸" }, { "zap", "閃" }, { "leech", "命" }, { "i_adren", "奮" }, { "i_soul", "魂" }, { "i_exec", "斬" },
            { "crit", "急" }, { "critdmg", "撃" }, { "head", "眼" }, { "i_berserk", "狂" }, { "i_air", "翼" }, { "i_elite", "狩" },
            { "i_close", "近" }, { "armor", "甲" }, { "i_thorns", "棘" }, { "i_shield", "盾" }, { "i_regen", "再" }, { "jump", "翔" },
            { "credit", "金" }, { "mag", "倉" }, { "reload", "装" }, { "tdmg", "塔" }, { "trange", "網" },
        };
        // inline icon (game-icons.net art in the NightOwlIcons sprite asset), tinted by the surrounding text colour
        public static string Icon(string name) => $"<sprite=\"NightOwlIcons\" name=\"{name}\" tint=1>";
        static readonly HashSet<string> IconNames = new HashSet<string>
        {
            "aura","orbit","surge","missile","mine","magnet","saw","flame","tesla","shock","drone","frost","weapon","t_dmg","t_rof","t_area","t_proj","t_cd",
            "t_hp","t_move","t_luck","t_xp","t_crit","cash","patch","nade","i_burn","i_shock","i_chill","i_bleed","i_ignite","i_conduct","i_brittle","i_kindle",
            "i_flashpoint","i_arc","i_spread","i_vamp","boom","zap","leech","i_adren","i_soul","i_exec","crit","critdmg","head","i_berserk","i_air","i_elite",
            "i_close","armor","i_thorns","i_shield","i_regen","jump","credit","mag","reload","tdmg","trange",
        };
        public static string GlyphOf(PerkDef p) => IconNames.Contains(p.id) ? Icon(p.id) : Glyphs.TryGetValue(p.id, out var g) ? g : Icon("fallback");

        // level-up offer: never the same category three times, respecting slots, caps and class
        public static List<PerkDef> Roll(int count, System.Random rng)
        {
            int skillsOwned = SkillsOwned, tomesOwned = TomesOwned;
            var weapon = new List<PerkDef>();
            var skills = new List<PerkDef>();
            var tomes = new List<PerkDef>();
            foreach (var p in All)
            {
                if (Banished.Contains(p.id) || !ClassOk(p)) continue;
                if (p.passiveId != null && !NOQuests.SkillUnlocked(p.passiveId)) continue;   // earned through quests
                switch (p.cat)
                {
                    case PerkCat.Weapon:
                        if (StackOf(p.id) < p.maxStacks) weapon.Add(p);
                        break;
                    case PerkCat.Skill:
                        int lv = NOPassives.Instance.Level(p.passiveId);
                        if (lv > 0 ? lv < SkillCap(p.passiveId) : skillsOwned < SkillSlots) skills.Add(p);
                        break;
                    case PerkCat.Tome:
                        int st = StackOf(p.id);
                        if (st > 0 ? st < TomeMax : tomesOwned < TomeSlots) tomes.Add(p);
                        break;
                }
            }
            var result = new List<PerkDef>();
            void Take(List<PerkDef> from)
            {
                if (from.Count == 0) return;
                int i = rng.Next(from.Count);
                result.Add(from[i]);
                from.RemoveAt(i);
            }
            if (weapon.Count > 0 && rng.NextDouble() < 0.4) Take(weapon);
            // early on, at least one skill so the arsenal starts growing immediately
            if (skills.Count > 0 && (skillsOwned < SkillSlots || rng.NextDouble() < 0.6)) Take(skills);
            if (tomes.Count > 0) Take(tomes);
            var rest = new List<PerkDef>();
            rest.AddRange(skills); rest.AddRange(tomes); rest.AddRange(weapon);
            while (result.Count < count && rest.Count > 0) Take(rest);
            // everything maxed / full: fall back to money, a patch-up or grenades
            var misc = new List<PerkDef>();
            foreach (var p in All) if (p.cat == PerkCat.Misc && StackOf(p.id) < p.maxStacks) misc.Add(p);
            while (result.Count < count && misc.Count > 0) Take(misc);
            for (int i = result.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = result[i]; result[i] = result[j]; result[j] = t; }
            for (int i = 0; i < result.Count; i++) result[i] = result[i].WithRarity(NORarity.Roll(rng, S.luck));
            return result;
        }

        // chest loot: items only, at least uncommon, luck-scaled
        public static PerkDef RollItem(System.Random rng, Rarity floor = Rarity.Uncommon)
        {
            var pool = new List<PerkDef>();
            foreach (var p in NOItems.All)
                if (StackOf(p.id) < p.maxStacks && ClassOk(p)) pool.Add(p);
            if (pool.Count == 0) return null;
            return pool[rng.Next(pool.Count)].WithRarity(NORarity.Roll(rng, S.luck + 0.15f, floor));
        }

        public static List<PerkDef> ItemReel()
        {
            var l = new List<PerkDef>();
            foreach (var p in NOItems.All) if (ClassOk(p)) l.Add(p);
            return l;
        }

        public static void Apply(PerkDef p)
        {
            if (p.rarity == Rarity.Legendary) NOQuests.RunLegendary++;
            Stacks.TryGetValue(p.id, out int s);
            Stacks[p.id] = s + 1;
            float m = NORarity.Multiplier(p.rarity);
            int levels = 1 + NORarity.ExtraLevels(p.rarity);
            if (p.passiveId != null)
            {
                int cap = SkillCap(p.passiveId);
                for (int i = 0; i < levels && NOPassives.Instance.Level(p.passiveId) < cap; i++) NOPassives.Instance.Add(p.passiveId);
            }
            else if (p.id == "weapon")
            {
                for (int i = 0; i < levels && G.Player.Weapons.WeaponLevel < NOWeaponController.MaxWeaponLevel; i++) p.apply();
            }
            else if (p.applyR != null)
            {
                p.applyR(m);
                if (p.cat == PerkCat.Item || p.cat == PerkCat.Tome)
                {
                    Owned.TryGetValue(p.id, out var o);
                    Owned[p.id] = (o.count + 1, o.def == null || p.rarity > o.best ? p.rarity : o.best, p);
                }
            }
            else p.apply?.Invoke();
            // an item can complete an evolution recipe for a skill that was waiting at the cap
            if (p.cat == PerkCat.Item)
                foreach (var kv in NOItems.Catalyst)
                    if (kv.Value == p.id && NOPassives.Instance.Level(kv.Key) == NOPassives.MaxLevel - 1)
                        NOUI.Instance.Toast($"진화 준비 완료: {NOPassives.Names[System.Array.IndexOf(NOPassives.Ids, kv.Key)]} — 다음 레벨업에서 진화!", new Color(1f, 0.48f, 0.85f));
            string tier = p.rarity > Rarity.Common ? $"<color=#{NORarity.Hex(p.rarity)}>[{NORarity.Names[(int)p.rarity]}]</color> " : "";
            NOUI.Instance.Toast($"획득: {tier}{p.title}", p.rarity > Rarity.Common ? NORarity.ColorOf(p.rarity) : p.color);
        }

        // tomes + items owned this run: id -> (count, best rarity) for the HUD rows / stats panel / result
        public static readonly Dictionary<string, (int count, Rarity best, PerkDef def)> Owned = new Dictionary<string, (int, Rarity, PerkDef)>();

        // cards banished this run never show up again
        public static readonly HashSet<string> Banished = new HashSet<string>();

        public static void Reset() { Stacks.Clear(); Owned.Clear(); Banished.Clear(); NOItems.ResetRun(); }
    }
}
