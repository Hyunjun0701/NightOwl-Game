using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightOwl
{
    // Meta progression (Megabonk-style): every run pays out Neon Shards that buy permanent lab upgrades.
    public static class NOMeta
    {
        public class Upgrade
        {
            public string id, glyph, name;
            public int max, baseCost;
            public Color color;
            public Func<int, string> effect;           // description at a given level
            public Action<NOPlayer, NOGame, int> apply; // applied once at run start
        }

        public const string Currency = "네온 샤드";

        public static readonly Upgrade[] All =
        {
            new Upgrade { id = "vital", glyph = "体", name = "강화 골격", max = 5, baseCost = 40, color = new Color(0.35f, 1f, 0.55f),
                effect = l => $"최대 체력 +{l * 8}", apply = (p, g, l) => p.AddMaxHealth(8f * l) },
            new Upgrade { id = "power", glyph = "力", name = "신경 가속", max = 5, baseCost = 50, color = new Color(1f, 0.45f, 0.35f),
                effect = l => $"피해 +{l * 5}%", apply = (p, g, l) => p.Stats.damageMult *= 1f + 0.05f * l },
            new Upgrade { id = "stride", glyph = "脚", name = "합성 근육", max = 5, baseCost = 40, color = new Color(0.4f, 0.85f, 1f),
                effect = l => $"이동 속도 +{l * 3}%", apply = (p, g, l) => p.Stats.moveMult *= 1f + 0.03f * l },
            new Upgrade { id = "crit", glyph = "急", name = "조준 보정 칩", max = 5, baseCost = 60, color = new Color(1f, 0.8f, 0.2f),
                effect = l => $"치명타 확률 +{l * 2}%", apply = (p, g, l) => p.Stats.critChance += 0.02f * l },
            new Upgrade { id = "fortune", glyph = "運", name = "행운 회로", max = 5, baseCost = 60, color = new Color(0.8f, 0.5f, 1f),
                effect = l => $"행운 +{l * 6}", apply = (p, g, l) => p.Stats.luck += 0.06f * l },
            new Upgrade { id = "scholar", glyph = "学", name = "학습 코어", max = 5, baseCost = 50, color = new Color(0.45f, 1f, 0.8f),
                effect = l => $"경험치 +{l * 6}%", apply = (p, g, l) => p.Stats.xpMult *= 1f + 0.06f * l },
            new Upgrade { id = "funds", glyph = "金", name = "비상 자금", max = 5, baseCost = 30, color = new Color(1f, 0.72f, 0.3f),
                effect = l => $"시작 크레딧 +{l * 150}", apply = (p, g, l) => { if (!Net.NONetSession.IsClient) g.AddCredits(150 * l, false); } },
            new Upgrade { id = "reroll", glyph = "替", name = "확률 조작기", max = 3, baseCost = 45, color = new Color(0.55f, 0.9f, 1f),
                effect = l => $"리롤 +{l}", apply = (p, g, l) => g.Rerolls += l },
            new Upgrade { id = "banish", glyph = "禁", name = "블랙리스트", max = 2, baseCost = 70, color = new Color(1f, 0.45f, 0.45f),
                effect = l => $"제외 +{l}", apply = (p, g, l) => g.Banishes += l },
            new Upgrade { id = "bargain", glyph = "箱", name = "암시장 연줄", max = 4, baseCost = 60, color = new Color(1f, 0.6f, 0.8f),
                effect = l => $"상자 가격 -{l * 6}%", apply = (p, g, l) => ChestPriceMult = 1f - 0.06f * l },
        };

        public static float ChestPriceMult = 1f;
        public static int LastReward { get; private set; }

        public static int Shards
        {
            get => NOSave.GetInt("no.meta.shards", 0);
            set { NOSave.SetInt("no.meta.shards", Mathf.Max(0, value)); NOSave.Flush(); }
        }

        public static int Level(Upgrade u) => NOSave.GetInt("no.meta." + u.id, 0);
        public static int Cost(Upgrade u) => Mathf.RoundToInt(u.baseCost * Mathf.Pow(1.6f, Level(u))) / 5 * 5;

        public static bool TryBuy(Upgrade u)
        {
            int lv = Level(u);
            if (lv >= u.max || Shards < Cost(u)) return false;
            Shards -= Cost(u);
            NOSave.SetInt("no.meta." + u.id, lv + 1);
            NOSave.Flush();
            return true;
        }

        public static void ApplyRun(NOPlayer p, NOGame g)
        {
            ChestPriceMult = 1f;
            foreach (var u in All)
            {
                int lv = Level(u);
                if (lv > 0) u.apply(p, g, lv);
            }
        }

        // payout: waves survived, kills, bosses, player level, victory bonus
        public static int GrantRun(NOGame g, bool victory)
        {
            int waves = Mathf.Max(0, g.WaveIndex + (victory ? 1 : 0));
            int reward = Mathf.RoundToInt((waves * 6 + g.kills / 40 + g.bossesSlain * 25 + g.Level * 2 + (victory ? 60 : 0)) * NOGame.HeatReward);
            LastReward = reward;
            if (victory && g.Mode == GameMode.Campaign)
            {
                NOQuests.CampaignCleared(NOGame.Heat);
                NOStages.Cleared(NOStages.Selected);
                if (NOStages.Selected >= 1) NOQuests.CompleteNow("stage2");
                if (NOStages.Selected >= 2) NOQuests.CompleteNow("stage3");
            }
            if (!NOGame.AutoTest) Shards += reward;   // test bots never touch the player's save
            return reward;
        }
    }

    // ---- title screen lab: permanent upgrades bought with Neon Shards
    public partial class NOUI
    {
        RectTransform lab;
        TextMeshProUGUI labShards;
        readonly List<(NOMeta.Upgrade u, TextMeshProUGUI lvl, TextMeshProUGUI eff, Button buy, TextMeshProUGUI buyLabel)> labRows = new List<(NOMeta.Upgrade, TextMeshProUGUI, TextMeshProUGUI, Button, TextMeshProUGUI)>();

        void BuildLab(RectTransform parent)
        {
            lab = NOUIKit.Rect(parent, "Lab Panel", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-90, -20), new Vector2(760, 800));
            NOUIKit.Frame(lab, NOUIKit.AccentIce, 0.9f);
            var t = NOUIKit.Text(lab, "T", "연구소", 36, NOUIKit.Ivory, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36, -28), new Vector2(400, 50));
            t.characterSpacing = 6f;
            labShards = NOUIKit.Text(lab, "Shards", "", 28, NOUIKit.AccentGold, TextAlignmentOptions.TopRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36, -32), new Vector2(400, 40));
            NOUIKit.Text(lab, "Hint", "매 출격마다 웨이브·처치·보스·레벨에 따라 네온 샤드를 얻습니다. 강화는 모든 직업에 영구 적용됩니다.", 14, NOUIKit.Muted, TextAlignmentOptions.BottomLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36, 18), new Vector2(690, 40)).textWrappingMode = TextWrappingModes.Normal;
            for (int i = 0; i < NOMeta.All.Length; i++)
            {
                var u = NOMeta.All[i];
                float y = -108f - i * 62f;
                var row = NOUIKit.Rect(lab, "Row " + u.id, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24, y), new Vector2(712, 58));
                NOUIKit.Panel(row, "Line", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(712, 1), NOUIKit.Hair);
                var g = NOUIKit.Text(row, "Glyph", u.glyph, 34, u.color, TextAlignmentOptions.Center, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8, 0), new Vector2(56, 56));
                NOUIKit.Text(row, "Name", u.name, 22, NOUIKit.Ivory, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(76, 12), new Vector2(260, 30));
                var eff = NOUIKit.Text(row, "Effect", "", 15, NOUIKit.Muted, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(76, -14), new Vector2(300, 24));
                var lvl = NOUIKit.Text(row, "Level", "", 18, u.color, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(360, 0), new Vector2(160, 30));
                var cu = u;
                var buy = NOUIKit.Button(row, "Buy", "", new Vector2(1f, 0.5f), new Vector2(-86, 0), new Vector2(160, 44), NOUIKit.AccentGold, () => BuyLab(cu), 18);
                labRows.Add((u, lvl, eff, buy, buy.GetComponentInChildren<TextMeshProUGUI>()));
                labRowObjects.Add(row.gameObject);
            }
            BuildQuestColumn(lab);
            lab.gameObject.SetActive(false);
        }

        void ToggleLab()
        {
            if (howTo != null) howTo.gameObject.SetActive(false);
            if (credits != null) credits.gameObject.SetActive(false);
            lab.gameObject.SetActive(!lab.gameObject.activeSelf);
            RefreshLab();
        }

        void BuyLab(NOMeta.Upgrade u)
        {
            if (NOMeta.TryBuy(u))
            {
                NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(Rarity.Epic), 0.7f, 1f + NOMeta.Level(u) * 0.06f);
                Toast($"{u.name} Lv{NOMeta.Level(u)} — {u.effect(NOMeta.Level(u))}", u.color);
            }
            else NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.6f);
            RefreshLab();
            UpdateLabBadge();
        }

        void RefreshLab()
        {
            if (lab == null) return;
            labShards.text = $"◆ {NOMeta.Shards:N0}  <size=60%><color=#8C95A6>{NOMeta.Currency}</color></size>";
            RefreshQuests();
            foreach (var r in labRows)
            {
                int lv = NOMeta.Level(r.u);
                var pips = new System.Text.StringBuilder();
                for (int k = 0; k < r.u.max; k++) pips.Append(k < lv ? "■" : "<color=#3A4050>■</color>");
                r.lvl.text = pips.ToString();
                r.eff.text = lv > 0 ? $"현재 {r.u.effect(lv)}" + (lv < r.u.max ? $"  →  {r.u.effect(lv + 1)}" : "") : $"다음  {r.u.effect(1)}";
                bool maxed = lv >= r.u.max;
                int cost = NOMeta.Cost(r.u);
                r.buyLabel.text = maxed ? "MAX" : $"◆ {cost}";
                r.buy.interactable = !maxed && NOMeta.Shards >= cost;
            }
        }
    }
}
