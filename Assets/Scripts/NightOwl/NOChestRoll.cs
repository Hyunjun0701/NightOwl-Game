using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightOwl
{
    // Slot-machine reveal for chest loot (freezes the world in solo): a reel of item emblems spins and decelerates
    // with ticking sounds, lands on the prize, flashes its rarity colour and applies it.
    public class NOChestRoll : MonoBehaviour
    {
        public static NOChestRoll Instance { get; private set; }
        RectTransform panel, reel;
        CanvasGroup group;
        TextMeshProUGUI title, rarityText, desc;
        Image flash, frameLine, rays;
        readonly List<(RectTransform rt, TextMeshProUGUI glyph, TextMeshProUGUI name, Image ring)> cells = new List<(RectTransform, TextMeshProUGUI, TextMeshProUGUI, Image)>();
        const float CellW = 150f;
        bool busy;
        readonly Queue<(PerkDef, Action)> queue = new Queue<(PerkDef, Action)>();

        public bool Busy => busy;

        // run over: drop any reel still on screen (the result screen owns the stage)
        public static void Dismiss()
        {
            if (Instance == null) return;
            Instance.StopAllCoroutines();
            Instance.queue.Clear();
            Instance.busy = false;
            Freezing = false;
            if (Instance.panel != null) Instance.panel.gameObject.SetActive(false);
        }

        // the pause menu takes the stage: the reel keeps its place but is not drawn through it
        public static void Cover(bool covered)
        {
            if (Instance != null && Instance.panel != null) Instance.panel.localScale = covered ? Vector3.zero : Vector3.one;
        }

        public static void Show(Transform uiRoot, PerkDef prize, Action onDone)
        {
            // headless (tests / dedicated): no glyph atlas for the CJK reel cells - just grant the prize
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { onDone?.Invoke(); return; }
            // one big moment at a time: the level-up picker steps aside (its level-up stays banked)
            if (NOUI.Instance != null && NOUI.Instance.PerkOpen) NOUI.Instance.ClosePerks();
            if (Instance == null)
            {
                var go = new GameObject("Chest Roll");
                Instance = go.AddComponent<NOChestRoll>();
                Instance.Build(uiRoot);
            }
            Instance.queue.Enqueue((prize, onDone));
            if (!Instance.busy) Instance.StartCoroutine(Instance.Run());
        }

        void Build(Transform uiRoot)
        {
            panel = NOUIKit.Rect(uiRoot, "Chest Roll", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(760, 330));
            group = panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            NOUIKit.Frame(panel, NOUIKit.AccentGold, 0.9f);
            frameLine = panel.Find("Frame Line")?.GetComponent<Image>();
            // rays fan out from behind the box once the prize lands, in its tier colour
            rays = NOUIKit.Panel(panel, "Rays", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 1700), Color.clear);
            rays.sprite = NOUIKit.Sunburst;
            rays.gameObject.AddComponent<NOSpin>().speed = 22f;
            rays.transform.SetAsFirstSibling();
            title = NOUI.Inked(NOUIKit.Text(panel, "Title", "보급 상자", 26, NOUIKit.AccentGold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -14), new Vector2(700, 34)));
            title.characterSpacing = 8f;
            var window = NOUIKit.Rect(panel, "Window", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 22), new Vector2(700, 160));
            window.gameObject.AddComponent<RectMask2D>();
            reel = NOUIKit.Rect(window, "Reel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CellW, 150));
            for (int i = 0; i < 40; i++)
            {
                var c = NOUIKit.Rect(reel, "Cell", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(i * CellW, 8), new Vector2(CellW - 26, 120));
                var ring = c.gameObject.AddComponent<Image>();
                ring.sprite = NOUIKit.RingSprite;
                ring.preserveAspect = true;
                ring.color = NOUIKit.Hair;
                var glyph = NOUIKit.Text(c, "Glyph", "", 50, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(CellW, 80));
                var nm = NOUIKit.Text(c, "Name", "", 16, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, -8), new Vector2(CellW, 22));
                cells.Add((c, glyph, nm, ring));
            }
            // centre marker
            NOUIKit.Panel(window, "Marker Top", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(3, 18), NOUIKit.AccentGold);
            NOUIKit.Panel(window, "Marker Bottom", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(3, 18), NOUIKit.AccentGold);
            rarityText = NOUI.Inked(NOUIKit.Text(panel, "Rarity", "", 26, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(700, 32)));
            rarityText.characterSpacing = 12f;
            desc = NOUIKit.Text(panel, "Desc", "", 20, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(700, 28));
            flash = NOUIKit.Stretch(panel, "Flash").gameObject.AddComponent<Image>();
            flash.sprite = NOUIKit.GlowTop;
            flash.raycastTarget = false;
            flash.color = new Color(1f, 1f, 1f, 0f);
            panel.gameObject.SetActive(false);
        }

        // solo: the world holds still while the reel spins (Megabonk-style reward moment)
        public static bool Freezing { get; private set; }

        IEnumerator Run()
        {
            busy = true;
            bool solo = !Net.NONetSession.IsHost && !Net.NONetSession.IsClient;
            if (solo && Time.timeScale > 0f)
            {
                Freezing = true;
                Time.timeScale = 0f;
            }
            while (queue.Count > 0)
            {
                var (prize, done) = queue.Dequeue();
                yield return Spin(prize);
                done?.Invoke();
                yield return NOTime.Wait(1.1f);
                // fade out
                for (float t = 0f; t < 0.25f; t += NOTime.Delta) { group.alpha = 1f - t / 0.25f; yield return null; }
                panel.gameObject.SetActive(false);
            }
            busy = false;
            if (Freezing)
            {
                Freezing = false;
                // full speed, not the reading at the moment the chest opened (that may have been a hit-stop or a skill beat)
                if (NOGame.Instance != null && !NOGame.Instance.Paused && Mathf.Approximately(Time.timeScale, 0f)) Time.timeScale = 1f;
            }
        }

        IEnumerator Spin(PerkDef prize)
        {
            var pool = NOPerks.ItemReel();
            var rng = new System.Random();
            int landing = 32;
            for (int i = 0; i < cells.Count; i++)
            {
                var def = i == landing ? prize : pool[rng.Next(pool.Count)];
                var r = i == landing ? prize.rarity : (Rarity)Mathf.Min(4, rng.Next(0, 100) < 55 ? 0 : rng.Next(1, 5));
                var col = NORarity.ColorOf(r);
                cells[i].glyph.text = NOPerks.GlyphOf(def);
                cells[i].glyph.color = col;
                cells[i].name.text = def.title;
                cells[i].ring.color = new Color(col.r, col.g, col.b, 0.55f);
                cells[i].rt.localScale = Vector3.one;
            }
            panel.gameObject.SetActive(true);
            group.alpha = 1f;
            rarityText.text = "";
            desc.text = "";
            title.text = "보급 상자";
            if (frameLine != null) frameLine.color = NOUIKit.Hair;
            rays.color = Color.clear;
            float from = 0f, to = -landing * CellW + (float)(rng.NextDouble() - 0.5) * 40f;
            float dur = 1.9f, t = 0f;
            int lastCell = -1;
            var tick = NOConfig.Instance.uiHover;
            while (t < dur)
            {
                t += NOTime.Delta;
                float k = Mathf.Clamp01(t / dur);
                float e = 1f - Mathf.Pow(1f - k, 3.2f);   // ease-out
                float x = Mathf.Lerp(from, to, e);
                reel.anchoredPosition = new Vector2(x, 0f);
                int cell = Mathf.RoundToInt(-x / CellW);
                if (cell != lastCell)
                {
                    lastCell = cell;
                    NOAudio.Instance?.PlayUIPitched(tick, 0.35f, 0.9f + k * 0.8f);
                }
                yield return null;
            }
            // settle exactly on the prize
            for (float s = 0f; s < 0.18f; s += NOTime.Delta)
            {
                reel.anchoredPosition = new Vector2(Mathf.Lerp(reel.anchoredPosition.x, -landing * CellW, s / 0.18f), 0f);
                yield return null;
            }
            reel.anchoredPosition = new Vector2(-landing * CellW, 0f);
            var rc = NORarity.ColorOf(prize.rarity);
            rarityText.text = NORarity.Names[(int)prize.rarity];
            rarityText.color = rc;
            desc.text = $"<color=#{NORarity.Hex(prize.rarity)}>{prize.title}</color>   {prize.Desc}";
            if (frameLine != null) frameLine.color = new Color(rc.r, rc.g, rc.b, 0.9f);
            rays.color = new Color(rc.r, rc.g, rc.b, prize.rarity >= Rarity.Epic ? 0.3f : prize.rarity >= Rarity.Uncommon ? 0.2f : 0.12f);
            NOAudio.Instance?.PlayUIPitched(NOSynth.RarityChord(prize.rarity), 0.8f, 1f);
            if (prize.rarity >= Rarity.Epic) NOAudio.Instance?.PlayUIPitched(NOConfig.Instance.waveClear, 0.6f, 1.3f);
            // flash + pop the winning cell
            var win = cells[landing];
            for (float s = 0f; s < 0.5f; s += NOTime.Delta)
            {
                float k = s / 0.5f;
                flash.color = new Color(rc.r, rc.g, rc.b, (1f - k) * (prize.rarity >= Rarity.Epic ? 0.6f : 0.35f));
                win.rt.localScale = Vector3.one * (1f + Mathf.Sin(k * Mathf.PI) * 0.25f);
                yield return null;
            }
            flash.color = new Color(1f, 1f, 1f, 0f);
            win.rt.localScale = Vector3.one * 1.08f;
        }
    }
}
