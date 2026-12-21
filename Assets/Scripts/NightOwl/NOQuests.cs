using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NightOwl
{
    // Persistent quests (Megabonk unlock goals): mid-run "QUEST COMPLETE" pops that pay Neon Shards.
    public static class NOQuests
    {
        public class Quest
        {
            public string id, title;
            public int reward, goal;
            public Func<int> progress;   // current value (run or lifetime counter)
            public string unlock;        // "class:Sniper" / "skill:drone" - what completing it opens up
        }

        // ---- unlocks (Megabonk-style): two operatives and most skills are open from the start, the rest are earned
        public static bool ClassUnlocked(PlayerClass c)
        {
            if (NOGame.AutoTest && !NOGame.HasArg("-autotest-locks")) return true;   // the lock screen itself is checked with -autotest-locks
            var q = Array.Find(All, x => x.unlock == "class:" + c);
            return q == null || Done(q);
        }

        public static bool SkillUnlocked(string id)
        {
            if (NOGame.AutoTest) return true;
            var q = Array.Find(All, x => x.unlock == "skill:" + id);
            return q == null || Done(q);
        }

        public static Quest UnlockQuestOf(string unlock) => Array.Find(All, x => x.unlock == unlock);

        public static string UnlockLabel(Quest q)
        {
            if (q.unlock == null) return null;
            string[] parts = q.unlock.Split(':');
            if (parts[0] == "class" && Enum.TryParse(parts[1], out PlayerClass c)) return "요원 해금: " + NOClasses.Get(c).nameKr;
            if (parts[0] == "skill")
            {
                int i = Array.IndexOf(NOPassives.Ids, parts[1]);
                if (i >= 0) return "스킬 해금: " + NOPassives.Names[i];
            }
            return null;
        }

        // run-end goals (the per-tick check stops once the run is over)
        public static void CompleteNow(string id)
        {
            var q = Array.Find(All, x => x.id == id);
            if (q == null || Done(q) || doneThisRun.Contains(q.id)) return;
            Award(q);
        }

        static void Award(Quest q)
        {
            doneThisRun.Add(q.id);
            if (!NOGame.AutoTest)
            {
                NOSave.SetInt("no.quest." + q.id, 1);
                NOMeta.Shards += q.reward;
            }
            string un = UnlockLabel(q);
            NOUI.Instance.Banner("퀘스트 완료", $"{q.title}   ◆ +{q.reward} {NOMeta.Currency}" + (un != null ? $"   ·   <color=#7CFFB0>{un}</color>" : ""), new Color(1f, 0.78f, 0.45f));
            NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(un != null ? Rarity.Legendary : Rarity.Epic), 0.75f, 1.1f);
            NOAudio.Instance.Duck(0.3f, 1f);
        }

        // run counters (reset at run start) + lifetime counters (PlayerPrefs)
        public static int RunChests, RunLegendary, RunChallenges, RunGreed, RunGolden, RunEvolutions;
        public static int Life(string key) => NOSave.GetInt("no.stat." + key, 0);
        public static void AddLife(string key, int n = 1) { if (!NOGame.AutoTest) NOSave.SetInt("no.stat." + key, Life(key) + n); }

        static NOGame G => NOGame.Instance;

        public static readonly Quest[] All =
        {
            new Quest { id = "wave3", title = "웨이브 3 도달", reward = 25, goal = 3, progress = () => G.WaveIndex + 1 },
            new Quest { id = "wave6", title = "웨이브 6 도달", reward = 50, goal = 6, progress = () => G.WaveIndex + 1, unlock = "class:Engineer" },
            new Quest { id = "titan", title = "타이탄 처치", reward = 40, goal = 1, progress = () => G.bossesSlain, unlock = "class:Sniper" },
            new Quest { id = "kills1000", title = "한 판에 1,000 처치", reward = 60, goal = 1000, progress = () => G.kills, unlock = "skill:saw" },
            new Quest { id = "level20", title = "한 판에 레벨 20", reward = 50, goal = 20, progress = () => G.Level, unlock = "skill:tesla" },
            new Quest { id = "chests8", title = "한 판에 상자 8개 열기", reward = 40, goal = 8, progress = () => RunChests, unlock = "skill:drone" },
            new Quest { id = "legend", title = "전설 등급 획득", reward = 50, goal = 1, progress = () => RunLegendary },
            new Quest { id = "challenge", title = "도전 제단 클리어", reward = 40, goal = 1, progress = () => RunChallenges, unlock = "skill:frost" },
            new Quest { id = "greed", title = "탐욕 제단 2회 (한 판)", reward = 30, goal = 2, progress = () => RunGreed },
            new Quest { id = "props", title = "전리품 오브젝트 100개 파괴 (누적)", reward = 40, goal = 100, progress = () => Life("props") + NOLootProp.Broken },
            new Quest { id = "lifts", title = "그래브 리프트 15회 (누적)", reward = 20, goal = 15, progress = () => Life("lifts") },
            new Quest { id = "endless15", title = "무한 모드 웨이브 15", reward = 80, goal = 15, progress = () => G.Endless ? G.WaveIndex + 1 : 0 },
            new Quest { id = "campaign", title = "캠페인 클리어", reward = 100, goal = int.MaxValue, progress = () => 0, unlock = "class:Gunslinger" },
            new Quest { id = "hard", title = "캠페인 클리어 (위협: 하드 이상)", reward = 120, goal = int.MaxValue, progress = () => 0 },
            new Quest { id = "nightmare", title = "캠페인 클리어 (위협: 나이트메어 이상)", reward = 160, goal = int.MaxValue, progress = () => 0 },
            new Quest { id = "doom", title = "캠페인 클리어 (위협: 종말)", reward = 300, goal = int.MaxValue, progress = () => 0 },
            new Quest { id = "stage2", title = "스테이지 2 '산성비 조차장' 클리어", reward = 150, goal = int.MaxValue, progress = () => 0 },
            new Quest { id = "stage3", title = "스테이지 3 '블랙아웃 코어' 클리어", reward = 250, goal = int.MaxValue, progress = () => 0 },
            new Quest { id = "kills2500", title = "한 판에 2,500 처치", reward = 80, goal = 2500, progress = () => G.kills },
            new Quest { id = "golden", title = "황금 감염체 3마리 처치 (한 판)", reward = 40, goal = 3, progress = () => RunGolden },
            new Quest { id = "evolve", title = "스킬 진화", reward = 50, goal = 1, progress = () => RunEvolutions },
            new Quest { id = "evolve3", title = "한 판에 스킬 3개 진화", reward = 90, goal = 3, progress = () => RunEvolutions },
            new Quest { id = "turrets4", title = "포탑 4기 동시 운용 (엔지니어)", reward = 40, goal = 4, progress = () => G.Turrets.Count },
            new Quest { id = "endless25", title = "무한 모드 웨이브 25", reward = 150, goal = 25, progress = () => G.Endless ? G.WaveIndex + 1 : 0 },
        };

        public static bool Done(Quest q) => NOSave.GetInt("no.quest." + q.id, 0) == 1;
        static readonly HashSet<string> doneThisRun = new HashSet<string>();

        public static void ResetRun()
        {
            RunChests = RunLegendary = RunChallenges = RunGreed = RunGolden = RunEvolutions = 0;
            doneThisRun.Clear();
        }

        static float tick;

        public static void Tick(float dt)
        {
            tick -= dt;
            if (tick > 0f || G == null || G.State == GameState.Title || G.State == GameState.Victory || G.State == GameState.Defeat) return;
            tick = 0.5f;
            foreach (var q in All)
            {
                if (doneThisRun.Contains(q.id) || Done(q)) continue;
                int v;
                try { v = q.progress(); } catch { continue; }
                if (v < q.goal) continue;
                Award(q);
            }
        }

        // run end: fold run counters into lifetime stats
        public static void EndRun()
        {
            AddLife("props", NOLootProp.Broken);
        }

        // campaign clear: quests per threat tier + the next tier opens
        public static void CampaignCleared(int heat)
        {
            CompleteNow("campaign");
            if (heat >= 1) CompleteNow("hard");
            if (heat >= 2) CompleteNow("nightmare");
            if (heat >= NOGame.MaxHeat) CompleteNow("doom");
            if (!NOGame.AutoTest)
            {
                int before = NOGame.HeatUnlocked;
                NOGame.UnlockHeatAbove(heat);
                if (NOGame.HeatUnlocked > before)
                    NOUI.Instance.Toast($"새 위협 단계 해금: {NOGame.HeatNames[NOGame.HeatUnlocked]}", NOGame.HeatColors[NOGame.HeatUnlocked]);
            }
        }
    }

    // ---- lab: quest column
    public partial class NOUI
    {
        TextMeshProUGUI questList;

        RectTransform questPane;
        readonly List<GameObject> labRowObjects = new List<GameObject>();
        bool questTab;

        // the lab panel's second tab: quest list in place of the upgrade rows
        void BuildQuestColumn(RectTransform parent)
        {
            questPane = NOUIKit.Rect(parent, "Quest Pane", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36, -112), new Vector2(690, 620));
            questList = NOUIKit.Text(questPane, "List", "", 19, NOUIKit.Ivory, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(690, 620));
            questList.lineSpacing = 10f;
            questList.enableAutoSizing = true;   // 22 quests: shrink to fit the pane
            questList.fontSizeMin = 13f;
            questList.fontSizeMax = 19f;
            questList.textWrappingMode = TextWrappingModes.Normal;
            questPane.gameObject.SetActive(false);
            NOUIKit.Button(parent, "Tab", "퀘스트", new Vector2(0f, 1f), new Vector2(300, -52), new Vector2(150, 40), NOUIKit.AccentGold, ToggleQuestTab, 18);
        }

        void ToggleQuestTab()
        {
            questTab = !questTab;
            questPane.gameObject.SetActive(questTab);
            foreach (var r in labRowObjects) r.SetActive(!questTab);
            var tab = lab.Find("Tab");
            if (tab != null) tab.GetComponentInChildren<TextMeshProUGUI>().text = questTab ? "강화" : "퀘스트";
            RefreshQuests();
        }

        void RefreshQuests()
        {
            if (questList == null) return;
            var sb = new System.Text.StringBuilder();
            int done = 0;
            foreach (var q in NOQuests.All)
            {
                bool d = NOQuests.Done(q);
                if (d) done++;
                sb.Append(d ? "<color=#7CFFB0>●</color> <color=#8C95A6>" : "<color=#FFC873>◆</color> ");
                sb.Append(q.title);
                sb.Append(d ? "</color>" : "");
                string un = NOQuests.UnlockLabel(q);
                if (un != null) sb.Append($"  <size=80%><color={(d ? "#5A7A66" : "#7CFFB0")}>[{un}]</color></size>");
                sb.Append($"<pos=82%><color={(d ? "#5A6270" : "#FFC873")}>+{q.reward}</color>\n");
            }
            sb.Insert(0, $"<color=#8C95A6>완료 {done} / {NOQuests.All.Length}</color>\n\n");
            questList.text = sb.ToString();
        }
    }
}
