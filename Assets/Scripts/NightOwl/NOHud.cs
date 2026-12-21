using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightOwl
{
    // In-game HUD, kept to what a fight needs at a glance:
    // experience along the top edge, top-left vitals (level, health, credits, kills, build icons),
    // top-centre wave number + one bar (wave / core / boss), top-right minimap,
    // bottom-centre subtitles, bottom-left turret kits, bottom-right skill slots + ammo.
    public partial class NOUI
    {
        // headless test runs have no CJK fallback atlas (TMP throws): plain markers instead of glyphs
        static bool headlessHud => SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        // the poster's signal colours on ink: pink = danger / health, cyan = progress, yellow = reward
        static readonly Color HudRed = new Color(1f, 0.24f, 0.5f);
        static readonly Color HudCyan = new Color(0.16f, 0.95f, 1f);
        static readonly Color HudYellow = new Color(1f, 0.9f, 0.12f);
        static readonly Color HudIvory = new Color(0.97f, 0.97f, 1f);
        static readonly Color HudMuted = new Color(0.7f, 0.72f, 0.86f);
        static readonly Color HudInk = new Color(0.045f, 0.04f, 0.11f);

        static readonly Dictionary<TMP_FontAsset, Material> inkMats = new Dictionary<TMP_FontAsset, Material>();

        // HUD type sits on a neon city: every label carries the same thick ink outline
        // (one shared material per font, so the labels still batch)
        public static TextMeshProUGUI Inked(TextMeshProUGUI t)
        {
            t.fontStyle = FontStyles.Bold;
            if (headlessHud || t.fontSharedMaterial == null) return t;
            if (!inkMats.TryGetValue(t.font, out var m) || m == null)
            {
                m = new Material(t.fontSharedMaterial) { name = "HUD Ink" };
                m.EnableKeyword(ShaderUtilities.Keyword_Outline);
                m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.26f);
                m.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(10, 8, 26, 255));
                inkMats[t.font] = m;
            }
            t.fontSharedMaterial = m;
            return t;
        }

        static string HudIcon(string name, string plain) => headlessHud ? plain : NOPerks.Icon(name);

        // vitals
        Image hpFill, hpGhost, expFill, levelChip;
        TextMeshProUGUI itemsText, killText;
        float itemsTick;
        float levelFlash;
        int shownLevel = 1, shownKills = -1;
        TextMeshProUGUI hpText, creditText;
        float hpGhostValue = 1f;
        int shownCredits;
        // objective bar (wave progress, core or boss)
        Image coreFill, coreBack;
        TextMeshProUGUI coreName, coreText, coreAlert;
        float coreAlertTimer;
        // tracker
        TextMeshProUGUI trackerTitle, trackerSub, trackerHint, phaseText, timerText;
        Image[] gateChips = new Image[4];
        TextMeshProUGUI[] gateLabels = new TextMeshProUGUI[4];
        // weapon + skill slots
        TextMeshProUGUI weaponName, ammoText;
        Image reloadFill;
        struct SkillSlot { public Image border, cool; public TextMeshProUGUI icon, num; }
        SkillSlot slotClass, slotWeapon, slotGrenade;
        float weaponSkillMax;
        int shownGrenades = -1;
        string grenadeLabel = "";
        // quickslots
        TextMeshProUGUI[] quickCost = new TextMeshProUGUI[3];
        TextMeshProUGUI quickHint;
        readonly GameObject[] quickTurretSlots = new GameObject[3];
        bool quickEngineer = true;
        float hintAge;
        // center
        RectTransform crosshair;
        RectTransform[] crossLines = new RectTransform[4];
        Image[] hitLines = new Image[4];
        float hitTimer;
        bool hitKill;
        TextMeshProUGUI prompt;
        Image promptBg;
        RectTransform damageRing;
        readonly List<(Image img, float time, Vector3 src)> damageArrows = new List<(Image, float, Vector3)>();
        // feed
        RectTransform toastRoot;
        readonly List<(TextMeshProUGUI text, float time)> toasts = new List<(TextMeshProUGUI, float)>();
        readonly Stack<TextMeshProUGUI> toastPool = new Stack<TextMeshProUGUI>();
        Material toastMat;
        // banner
        RectTransform banner;
        TextMeshProUGUI bannerTitle, bannerSub;
        Image bannerBar;
        Coroutine bannerRoutine;
        // comms (radio lines are a subtitle only: the speaker's name carries who is talking)
        TextMeshProUGUI subtitle;
        CanvasGroup subtitleGroup;
        Coroutine commsRoutine;
        // scope
        RectTransform scope;
        CanvasGroup scopeGroup, scopeMaskGroup;
        Image scopeTint;
        RectTransform reticle;
        TextMeshProUGUI scopeRange;

        // ================================================================= build

        void BuildHud()
        {
            hud = NOUIKit.Stretch(root, "HUD");
            NOSpeedLines.Create(hud);

            BuildVitals();
            BuildObjectiveBar();
            BuildRadar();
            BuildWeaponPanel();
            BuildQuickslots();
            BuildCenter();
            BuildComms();
            BuildScope();
            BuildGateMarkers();
            BuildStatsPanel();
            if (!NOGame.HasArg("-no-markers")) NOThreatMarkers.Create(hud);

            toastRoot = NOUIKit.Rect(hud, "Toasts", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40, -70), new Vector2(600, 300));

            banner = NOUIKit.Rect(root, "Banner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(1600, 190));
            bannerBar = NOUIKit.Fill(banner, "Band", new Color(0f, 0f, 0f, 0.55f));
            bannerTitle = NOUIKit.Text(banner, "Title", "", 80, HudIvory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(1600, 110));
            bannerTitle.fontStyle = FontStyles.Bold;
            bannerSub = NOUIKit.Text(banner, "Sub", "", 30, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(1600, 40));
            banner.gameObject.SetActive(false);
        }

        // ---- [Tab] build overview: stats + modules (Megabonk-style run sheet)
        RectTransform statsPanel;
        public static bool ForceStatsPanel;   // autotest capture
        TextMeshProUGUI statsBody;

        void BuildStatsPanel()
        {
            statsPanel = NOUIKit.Rect(hud, "Stats Panel", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34, -20), new Vector2(420, 480));
            NOUIKit.Frame(statsPanel, NOUIKit.AccentIce, 0.88f);
            var t = NOUIKit.Text(statsPanel, "T", "빌드 현황", 26, NOUIKit.Ivory, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24, -18), new Vector2(360, 34));
            t.characterSpacing = 6f;
            NOUIKit.Text(statsPanel, "TE", "RUN SHEET  ·  [TAB]", 12, NOUIKit.AccentIce, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26, -52), new Vector2(360, 18)).characterSpacing = 8f;
            statsBody = NOUIKit.Text(statsPanel, "Body", "", 16, NOUIKit.Ivory, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26, -84), new Vector2(372, 380));
            statsBody.textWrappingMode = TextWrappingModes.Normal;
            statsBody.lineSpacing = 8f;
            statsPanel.gameObject.SetActive(false);
        }

        void UpdateStatsPanel(NOGame g)
        {
            if (statsPanel == null || g.Player == null) return;
            var s = g.Player.Stats;
            const string P = "<pos=58%>";
            var sb = new System.Text.StringBuilder();
            sb.Append($"<color=#8C95A6>피해</color>{P}×{s.damageMult:0.00}\n");
            sb.Append($"<color=#8C95A6>연사</color>{P}×{s.fireRateMult:0.00}\n");
            sb.Append($"<color=#8C95A6>치명타 확률</color>{P}{s.critChance * 100f:0}%\n");
            sb.Append($"<color=#8C95A6>치명타 피해</color>{P}×{s.critMult:0.0}\n");
            sb.Append($"<color=#8C95A6>행운</color>{P}{s.luck * 100f:0}\n");
            sb.Append($"<color=#8C95A6>경험치</color>{P}×{s.xpMult:0.00}\n");
            sb.Append($"<color=#8C95A6>스킬 속도</color>{P}×{s.skillHaste:0.00}\n");
            sb.Append($"<color=#8C95A6>받는 피해 감소</color>{P}{s.armor * 100f:0}%\n");
            sb.Append($"<color=#8C95A6>이동 속도</color>{P}×{s.moveMult:0.00}\n");
            if (true) sb.Append($"<color=#8C95A6>범위</color>{P}×{s.areaMult:0.00}\n");
            if (s.projBonus > 0) sb.Append($"<color=#8C95A6>투사체·대상</color>{P}+{s.projBonus}\n");
            if (s.burnOnHit > 0f) sb.Append($"<color=#8C95A6>화상 확률</color>{P}{s.burnOnHit * 100f:0}%\n");
            if (s.shockOnHit > 0f) sb.Append($"<color=#8C95A6>감전 확률</color>{P}{s.shockOnHit * 100f:0}%\n");
            if (s.chillOnHit > 0f) sb.Append($"<color=#8C95A6>냉각 확률</color>{P}{s.chillOnHit * 100f:0}%\n");
            if (s.vsShocked + s.vsFrozen + s.vsBurning > 0f) sb.Append($"<color=#8C95A6>상태이상 추가 피해</color>{P}+{(s.vsShocked + s.vsFrozen + s.vsBurning) * 100f:0}%\n");
            if (s.execute > 0f) sb.Append($"<color=#8C95A6>처형 기준</color>{P}{s.execute * 100f:0}%\n");
            if (s.regen > 0f) sb.Append($"<color=#8C95A6>초당 회복</color>{P}{s.regen:0.0}\n");
            if (s.explodeOnKill > 0f) sb.Append($"<color=#8C95A6>처치 폭발</color>{P}{s.explodeOnKill * 100f:0}%\n");
            if (s.chainOnHit > 0f) sb.Append($"<color=#8C95A6>연쇄 번개</color>{P}{s.chainOnHit * 100f:0}%\n");
            if (NOPerks.Owned.Count > 0)
            {
                sb.Append("\n");
                foreach (var kv in NOPerks.Owned)
                    sb.Append($"<color=#{NORarity.Hex(kv.Value.best)}>{kv.Value.def.title} ×{kv.Value.count}</color>\n");
            }
            statsBody.text = sb.ToString();
        }

        void BuildVitals()
        {
            // experience runs along the very top edge; the level sits on a yellow chip under its left end
            var strip = NOUIKit.Rect(hud, "XP Strip", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0, 12));
            var stripBack = strip.gameObject.AddComponent<Image>();
            stripBack.sprite = NOUIKit.White;
            stripBack.color = new Color(HudInk.r, HudInk.g, HudInk.b, 0.9f);
            stripBack.raycastTarget = false;
            expFill = NOUIKit.Fill(strip, "Exp", HudCyan);
            expFill.type = Image.Type.Filled;
            expFill.fillMethod = Image.FillMethod.Horizontal;

            var v = NOUIKit.Rect(hud, "Vitals", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24, -26), new Vector2(560, 200));
            levelChip = NOUIKit.Panel(v, "Level", new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(104, 40), HudYellow);
            levelChip.sprite = NOUIKit.ChamferFill;
            levelChip.type = Image.Type.Sliced;
            phaseText = NOUIKit.Text(levelChip.transform, "Text", "LV 1", 24, HudInk, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104, 40));
            phaseText.fontStyle = FontStyles.Bold;
            hpFill = NOUIKit.Bar(v, "HP", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(114, -4), new Vector2(400, 32), HudRed, out var hpBack);
            hpBack.color = new Color(HudInk.r, HudInk.g, HudInk.b, 0.9f);
            hpGhost = NOUIKit.Fill(hpBack.transform, "Ghost", new Color(1f, 1f, 1f, 0.8f));
            hpGhost.type = Image.Type.Filled;
            hpGhost.fillMethod = Image.FillMethod.Horizontal;
            hpGhost.rectTransform.offsetMin = new Vector2(3, 3);
            hpGhost.rectTransform.offsetMax = new Vector2(-3, -3);
            hpGhost.transform.SetSiblingIndex(0);
            hpText = Inked(NOUIKit.Text(hpBack.transform, "HPText", "100", 22, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 32)));
            creditText = Inked(NOUIKit.Text(v, "Credits", "0", 28, HudYellow, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0, -52), new Vector2(300, 36)));
            killText = Inked(NOUIKit.Text(v, "Kills", "0", 28, HudIvory, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(300, -52), new Vector2(240, 36)));
            itemsText = Inked(NOUIKit.Text(v, "Items", "", 18, Dim, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0, -98), new Vector2(560, 90)));
            itemsText.textWrappingMode = TextWrappingModes.Normal;
        }

        void BuildObjectiveBar()
        {
            // top centre: the wave label, the one big number of the moment (enemies left / countdown) and a single bar under it
            var t = NOUIKit.Rect(hud, "Objective", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(700, 200));
            Vector2 top = new Vector2(0.5f, 1f);
            trackerTitle = Inked(NOUIKit.Text(t, "Title", "", 22, HudYellow, TextAlignmentOptions.Center, top, top, Vector2.zero, new Vector2(700, 28)));
            trackerTitle.characterSpacing = 6f;
            timerText = Inked(NOUIKit.Text(t, "Timer", "", 64, HudIvory, TextAlignmentOptions.Center, top, top, new Vector2(0, -24), new Vector2(700, 72)));
            coreFill = NOUIKit.Bar(t, "Bar", top, top, new Vector2(0, -100), new Vector2(460, 14), HudCyan, out coreBack);
            coreBack.color = new Color(HudInk.r, HudInk.g, HudInk.b, 0.88f);
            coreName = Inked(NOUIKit.Text(t, "Name", "", 18, HudRed, TextAlignmentOptions.Left, top, new Vector2(0f, 1f), new Vector2(-230, -118), new Vector2(360, 24)));
            coreText = Inked(NOUIKit.Text(t, "Pct", "", 18, HudRed, TextAlignmentOptions.Right, top, new Vector2(1f, 1f), new Vector2(230, -118), new Vector2(100, 24)));
            trackerSub = Inked(NOUIKit.Text(t, "Sub", "", 18, HudMuted, TextAlignmentOptions.Center, top, top, new Vector2(0, -142), new Vector2(700, 24)));
            trackerHint = Inked(NOUIKit.Text(t, "Hint", "", 16, HudMuted, TextAlignmentOptions.Center, top, top, new Vector2(0, -166), new Vector2(700, 22)));
            string[] gateNames = { "N", "E", "S", "W" };
            for (int i = 0; i < 4; i++)
            {
                var chip = NOUIKit.Panel(t, "Gate " + gateNames[i], top, top, new Vector2((i - 1.5f) * 66, -166), new Vector2(60, 26), new Color(HudInk.r, HudInk.g, HudInk.b, 0.8f));
                chip.sprite = NOUIKit.ChamferFill;
                chip.type = Image.Type.Sliced;
                gateChips[i] = chip;
                if (NOArena.IsMegacity) chip.gameObject.SetActive(false);
                gateLabels[i] = NOUIKit.Text(chip.transform, "L", "GATE " + gateNames[i], 14, Dim, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 26));
            }
            coreAlert = Inked(NOUIKit.Text(hud, "CoreAlert", "!! 코어가 공격받고 있습니다 !!", 24, HudRed, TextAlignmentOptions.Center, top, top, new Vector2(0, -226), new Vector2(1000, 32)));
            coreAlert.gameObject.SetActive(false);
        }

        void BuildWeaponPanel()
        {
            // bottom right: three skill slots (class / weapon / grenade) and the magazine as the one big number
            var w = NOUIKit.Rect(hud, "Weapon", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24, 24), new Vector2(640, 140));
            Vector2 br = new Vector2(1f, 0f);
            ammoText = Inked(NOUIKit.Text(w, "Ammo", "", 84, HudIvory, TextAlignmentOptions.BottomRight, br, br, new Vector2(0, 6), new Vector2(240, 90)));
            weaponName = Inked(NOUIKit.Text(w, "Name", "", 18, HudIvory, TextAlignmentOptions.Right, br, br, new Vector2(0, 104), new Vector2(620, 24)));
            var reloadBack = NOUIKit.Panel(w, "Reload", br, br, Vector2.zero, new Vector2(240, 6), new Color(HudInk.r, HudInk.g, HudInk.b, 0.8f));
            reloadFill = NOUIKit.Fill(reloadBack.transform, "Fill", HudCyan);
            reloadFill.type = Image.Type.Filled;
            reloadFill.fillMethod = Image.FillMethod.Horizontal;
            slotGrenade = BuildSkillSlot(w, -264, NOKeys.Label(NOKeys.Action.Grenade));
            slotWeapon = BuildSkillSlot(w, -350, NOKeys.Label(NOKeys.Action.WeaponSkill));
            slotClass = BuildSkillSlot(w, -436, NOKeys.Label(NOKeys.Action.ClassSkill));
            slotGrenade.icon.text = HudIcon("nade", "G");
            // the grenade slot counts instead of cooling down: its number sits on the bottom edge
            slotGrenade.num.rectTransform.anchoredPosition = new Vector2(0, -28);
            slotGrenade.num.fontSize = 20;
        }

        // a square skill slot: icon in the skill's colour, a shutter that drains as the cooldown runs out, the key on a chip
        SkillSlot BuildSkillSlot(Transform parent, float x, string key)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            var rt = NOUIKit.Rect(parent, "Slot " + key, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(x, 12), new Vector2(76, 76));
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = NOUIKit.ChamferFill;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(HudInk.r, HudInk.g, HudInk.b, 0.88f);
            bg.raycastTarget = false;
            SkillSlot s;
            s.icon = NOUIKit.Text(rt, "Icon", "", 46, Color.white, TextAlignmentOptions.Center, mid, mid, new Vector2(0, 2), new Vector2(76, 76));
            s.cool = NOUIKit.Fill(rt, "Cool", new Color(HudInk.r, HudInk.g, HudInk.b, 0.8f));
            s.cool.type = Image.Type.Filled;
            s.cool.fillMethod = Image.FillMethod.Vertical;
            s.cool.fillOrigin = (int)Image.OriginVertical.Top;
            s.border = NOUIKit.Stretch(rt, "Border").gameObject.AddComponent<Image>();
            s.border.sprite = NOUIKit.ChamferLine;
            s.border.type = Image.Type.Sliced;
            s.border.raycastTarget = false;
            s.num = Inked(NOUIKit.Text(rt, "Num", "", 26, Color.white, TextAlignmentOptions.Center, mid, mid, Vector2.zero, new Vector2(120, 40)));
            float kw = Mathf.Max(26f, 12f + key.Length * 13f);
            var chip = NOUIKit.Panel(rt, "Key", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-6, 8), new Vector2(kw, 24), HudYellow);
            NOUIKit.Text(chip.transform, "K", key, 16, HudInk, TextAlignmentOptions.Center, mid, mid, Vector2.zero, new Vector2(kw, 24)).fontStyle = FontStyles.Bold;
            return s;
        }

        // cooling01: 1 = just used, 0 = ready; live = the skill is running right now
        static void SetSkillSlot(SkillSlot s, Color c, float cooling01, string num, bool live)
        {
            bool cooling = cooling01 > 0f;
            s.cool.fillAmount = cooling01;
            // a running skill counts down over its icon, so the icon steps back there too
            s.icon.color = cooling || live ? new Color(c.r, c.g, c.b, 0.35f) : c;
            s.border.color = live ? Color.white : cooling ? new Color(c.r, c.g, c.b, 0.4f) : new Color(c.r, c.g, c.b, 0.75f + 0.25f * Mathf.Sin(NOTime.Now * 5f));
            if (s.num.text != num) s.num.text = num;
        }

        void BuildQuickslots()
        {
            var q = NOUIKit.Rect(hud, "Quickslots", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24, 24), new Vector2(420, 70));
            string[] keys = { "5", "6", "7" };
            for (int i = 0; i < 3; i++)
            {
                Color c = NOTurretStats.Colors[i];
                var slot = NOUIKit.Rect(q, "Slot", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 84, 0), new Vector2(76, 76));
                NOUIKit.Frame(slot, c, 0.8f, false);
                NOUIKit.Text(slot, "Key", keys[i], 16, c, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6, -4), new Vector2(30, 20));
                if (TurretIcons[i] != null)
                {
                    var raw = NOUIKit.Rect(slot, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(58, 58)).gameObject.AddComponent<RawImage>();
                    raw.texture = TurretIcons[i];
                    raw.raycastTarget = false;
                }
                else NOUIKit.Panel(slot, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(16, 16), c);
                quickCost[i] = Inked(NOUIKit.Text(slot, "Cost", "", 16, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 2), new Vector2(76, 20)));
                quickTurretSlots[i] = slot.gameObject;
            }
            quickHint = Inked(NOUIKit.Text(q, "Hint", "", 16, HudMuted, TextAlignmentOptions.BottomLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0, 86), new Vector2(900, 22)));
        }

        void BuildCenter()
        {
            crosshair = NOUIKit.Rect(hud, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
            NOUIKit.Panel(crosshair, "Dot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4, 4), new Color(1f, 0.9f, 0.9f, 0.95f));
            for (int i = 0; i < 4; i++)
            {
                bool vertical = i % 2 == 1;
                var line = NOUIKit.Panel(crosshair, "Line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, vertical ? new Vector2(3, 14) : new Vector2(14, 3), new Color(1f, 0.85f, 0.85f, 0.9f));
                NOUIKit.Outline(line.gameObject, new Color(0f, 0f, 0f, 0.6f), 1f);
                crossLines[i] = line.rectTransform;
                var hl = NOUIKit.Panel(crosshair, "Hit", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3, 16), Color.white);
                float ang = 45f + i * 90f;
                hl.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ang);
                hl.enabled = false;
                hitLines[i] = hl;
            }
            damageRing = NOUIKit.Rect(hud, "DamageRing", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
            damageRing.gameObject.AddComponent<Canvas>();
            promptBg = NOUIKit.Panel(hud, "Prompt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -120), new Vector2(760, 96), new Color(0.01f, 0.02f, 0.04f, 0f));
            NOUIKit.Frame(promptBg.rectTransform, HudYellow, 0.7f);
            prompt = NOUIKit.Text(promptBg.transform, "Text", "", 22, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740, 90));
            promptBg.gameObject.SetActive(false);
            perkPrompt = NOUIKit.Text(hud, "PerkPrompt", "", 22, new Color(0.45f, 1f, 0.85f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -250), new Vector2(700, 30));
            perkPrompt.fontStyle = FontStyles.Bold;
        }

        void BuildComms()
        {
            var sub = NOUIKit.Rect(hud, "Subtitle", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 150), new Vector2(1300, 80));
            subtitleGroup = sub.gameObject.AddComponent<CanvasGroup>();
            subtitle = Inked(NOUIKit.Text(sub, "Text", "", 26, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 80)));
            subtitle.textWrappingMode = TextWrappingModes.Normal;
            sub.gameObject.SetActive(false);
        }

        void BuildScope()
        {
            scope = NOUIKit.Stretch(root, "Scope Overlay");
            scope.SetSiblingIndex(0);
            scopeGroup = scope.gameObject.AddComponent<CanvasGroup>();
            scopeGroup.blocksRaycasts = false;
            scopeTint = NOUIKit.Fill(scope, "NightVision", new Color(0.1f, 1f, 0.35f, 0.26f));
            // vignette mask: dark frame with a wide rounded window
            var maskRt = NOUIKit.Stretch(scope, "Mask");
            scopeMaskGroup = maskRt.gameObject.AddComponent<CanvasGroup>();
            var mask = maskRt.gameObject.AddComponent<RawImage>();
            mask.texture = ScopeMask();
            mask.color = new Color(0.01f, 0.03f, 0.02f, 1f);
            mask.raycastTarget = false;
            // holographic centre reticle
            Color holo = new Color(0.45f, 1f, 0.6f, 0.95f);
            reticle = NOUIKit.Rect(scope, "Reticle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120));
            var ring = NOUIKit.Stretch(reticle, "Ring").gameObject.AddComponent<Image>();
            ring.sprite = HoloRing();
            ring.color = holo;
            ring.raycastTarget = false;
            NOUIKit.Panel(reticle, "Dot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5, 5), new Color(1f, 0.35f, 0.3f, 1f));
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = i == 0 ? Vector2.up : i == 1 ? Vector2.right : i == 2 ? Vector2.down : Vector2.left;
                var tick = NOUIKit.Panel(reticle, "Tick", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), d * 44f, d.x != 0 ? new Vector2(20, 3) : new Vector2(3, 20), holo);
            }
            var chev = NOUIKit.Text(reticle, "Chevron", "^", 26, holo, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(40, 30));
            scopeRange = NOUIKit.Text(maskRt, "Range", "", 18, holo, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(76, -34), new Vector2(200, 24));
            NOUIKit.Panel(maskRt, "H", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 1), new Color(0.6f, 1f, 0.7f, 0.5f));
            NOUIKit.Panel(maskRt, "V", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1, 500), new Color(0.6f, 1f, 0.7f, 0.5f));
            for (int i = -3; i <= 3; i++)
            {
                if (i == 0) continue;
                NOUIKit.Panel(maskRt, "Tick", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(i * 60, 0), new Vector2(2, 14), new Color(0.6f, 1f, 0.7f, 0.6f));
                NOUIKit.Panel(maskRt, "TickV", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, i * 50), new Vector2(14, 2), new Color(0.6f, 1f, 0.7f, 0.6f));
            }
            NOUIKit.Text(maskRt, "Lock", "LOCK", 18, new Color(0.7f, 1f, 0.75f), TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-60, 120), new Vector2(100, 24));
            NOUIKit.Text(maskRt, "Unlock", "UNLOCK", 18, new Color(0.7f, 1f, 0.75f, 0.5f), TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(60, 120), new Vector2(100, 24));
            scopeGroup.alpha = 0f;
            scopeMaskGroup.alpha = 0f;
        }

        static Sprite holoRing;

        static Sprite HoloRing()
        {
            if (holoRing != null) return holoRing;
            const int S = 64;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f));
                float ang = Mathf.Atan2(y - S / 2f, x - S / 2f) * Mathf.Rad2Deg;
                bool gap = Mathf.Abs(Mathf.DeltaAngle(ang, 0f)) < 12f || Mathf.Abs(Mathf.DeltaAngle(ang, 90f)) < 12f || Mathf.Abs(Mathf.DeltaAngle(ang, 180f)) < 12f || Mathf.Abs(Mathf.DeltaAngle(ang, -90f)) < 12f;
                bool on = Mathf.Abs(d - 26f) < 1.3f && !gap;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, on ? 1f : 0f));
            }
            t.Apply();
            holoRing = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
            return holoRing;
        }

        static Texture2D ScopeMask()
        {
            const int W = 256, H = 144;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                // superellipse window, wider than tall, like a sniper scope housing
                float nx = (x + 0.5f) / W * 2f - 1f, ny = (y + 0.5f) / H * 2f - 1f;
                float d = Mathf.Pow(Mathf.Abs(nx / 0.78f), 4f) + Mathf.Pow(Mathf.Abs(ny / 0.72f), 4f);
                float a = Mathf.Clamp01((d - 0.85f) * 6f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            t.Apply();
            return t;
        }

        public void ShowHud(bool show) => hud.gameObject.SetActive(show);

        // ================================================================= gate markers

        readonly RectTransform[] gateMarkers = new RectTransform[4];
        readonly TextMeshProUGUI[] gateMarkerText = new TextMeshProUGUI[4];
        readonly Image[] gateMarkerIcon = new Image[4];

        // ---- points of interest (supply caches, shrines) from NOExploration
        readonly List<(Vector3 pos, string label, Color color)> pois = new List<(Vector3, string, Color)>();
        readonly List<TextMeshProUGUI> poiLabels = new List<TextMeshProUGUI>();
        readonly List<(Vector2 p, float dist, string label, Color color)> poiCand = new List<(Vector2, float, string, Color)>();
        readonly List<Vector2> poiPlaced = new List<Vector2>();
        static readonly System.Comparison<(Vector2 p, float dist, string label, Color color)> ByDistance = (a, b) => a.dist.CompareTo(b.dist);
        const int MaxPoiLabels = 5;
        float poiTick;

        // the fixed readouts on the 1920 x 1080 canvas, centre origin, with the label's own half size (80 x 20) added:
        // wave clock, level / health / credits, minimap, skills and ammo
        static readonly Rect[] HudBlocks =
        {
            Rect.MinMaxRect(-340f, 370f, 340f, 540f),
            Rect.MinMaxRect(-960f, 320f, -380f, 540f),
            Rect.MinMaxRect(640f, 260f, 960f, 540f),
            Rect.MinMaxRect(340f, -540f, 960f, -360f),
        };

        public static bool InHudBlock(Vector2 p)
        {
            foreach (var r in HudBlocks) if (r.Contains(p)) return true;
            return false;
        }

        void UpdatePois(NOGame g)
        {
            var ex = NOExploration.Instance;
            int n = 0;
            if (ex != null && g.Player != null && g.Player.Cam != null)
            {
                poiTick -= NOTime.Delta;
                if (poiTick <= 0f) { poiTick = 0.25f; ex.CollectPois(pois); NOAltars.Instance?.CollectPois(pois); NOMerchant.Instance?.CollectPois(pois); NOPing.Instance?.CollectPois(pois); }
                var cam = g.Player.Cam;
                var canvasRt = (RectTransform)hud;
                poiCand.Clear();
                foreach (var (pos, label, color) in pois)
                {
                    Vector3 sp = cam.WorldToViewportPoint(pos);
                    if (sp.z <= 0.5f || sp.x < 0.02f || sp.x > 0.98f || sp.y < 0.05f || sp.y > 0.95f) continue;
                    float dist = Vector3.Distance(cam.transform.position, pos);
                    if (dist > 220f) continue;
                    var at = new Vector2((sp.x - 0.5f) * canvasRt.rect.width, (sp.y - 0.5f) * canvasRt.rect.height);
                    // not across the fixed readouts: a chest tag sat on top of the wave clock whenever the chest lay ahead
                    if (InHudBlock(at)) continue;
                    poiCand.Add((at, dist, label, color));
                }
                // nearest first; a label that would land on a nearer one is dropped and only a handful show at once,
                // far ones shrink to a dim distance tag unless the player is looking right at them
                poiCand.Sort(ByDistance);
                poiPlaced.Clear();
                foreach (var c in poiCand)
                {
                    if (poiPlaced.Count >= MaxPoiLabels) break;
                    bool clash = false;
                    foreach (var q in poiPlaced)
                        if (Mathf.Abs(q.x - c.p.x) < 150f && Mathf.Abs(q.y - c.p.y) < 44f) { clash = true; break; }
                    if (clash) continue;
                    poiPlaced.Add(c.p);
                    if (n >= poiLabels.Count)
                    {
                        var t = NOUIKit.Text(hud, "POI", "", 16, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160, 40));
                        t.fontStyle = FontStyles.Bold;
                        t.raycastTarget = false;
                        poiLabels.Add(t);
                    }
                    var lbl = poiLabels[n++];
                    lbl.gameObject.SetActive(true);
                    bool focus = c.dist < 70f || c.p.sqrMagnitude < 260f * 260f;
                    lbl.text = focus ? $"◆ {c.label}\n<size=80%>{c.dist:0}m</size>" : $"◆\n<size=80%>{c.dist:0}m</size>";
                    var col = c.color;
                    col.a = focus ? 1f : 0.55f;
                    lbl.color = col;
                    lbl.rectTransform.anchoredPosition = c.p;
                }
            }
            for (int i = n; i < poiLabels.Count; i++) poiLabels[i].gameObject.SetActive(false);
        }

        void BuildGateMarkers()
        {
            for (int i = 0; i < 4; i++)
            {
                var m = NOUIKit.Rect(hud, "Gate Marker " + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160, 70));
                var icon = NOUIKit.Panel(m, "Diamond", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(22, 22), HudRed);
                icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                NOUIKit.Outline(icon.gameObject, new Color(0f, 0f, 0f, 0.7f), 2f);
                gateMarkerIcon[i] = icon;
                var t = NOUIKit.Text(m, "Label", "", 18, HudRed, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -16), new Vector2(200, 22));
                t.fontStyle = FontStyles.Bold;
                t.outlineWidth = 0.25f;
                t.outlineColor = new Color32(0, 0, 0, 220);
                gateMarkerText[i] = t;
                gateMarkers[i] = m;
                m.gameObject.SetActive(false);
            }
        }

        void UpdateGateMarkers(NOGame g)
        {
            var cam = g.Player.Cam;
            Vector2 size = root.rect.size;
            string[] names = { "N", "E", "S", "W" };
            bool live = g.State == GameState.Wave;
            bool ready = g.State == GameState.Ready;
            for (int i = 0; i < 4; i++)
            {
                bool show = (live || ready) && g.ActiveGates[i] && !NOArena.IsMegacity;
                gateMarkers[i].gameObject.SetActive(show);
                if (!show) continue;
                Vector3 world = g.Arena.GatePosition((Gate)i) + Vector3.up * 5f;
                Vector3 vp = cam.WorldToViewportPoint(world);
                Vector2 p = new Vector2((vp.x - 0.5f) * size.x, (vp.y - 0.5f) * size.y);
                if (vp.z < 0f) p = -p;
                Vector2 half = size * 0.5f - new Vector2(90f, 120f);
                bool off = vp.z < 0f || Mathf.Abs(p.x) > half.x || Mathf.Abs(p.y) > half.y;
                if (off)
                {
                    if (p.sqrMagnitude < 1f) p = Vector2.down;
                    float k = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(p.x)), half.y / Mathf.Max(0.001f, Mathf.Abs(p.y)));
                    p *= k;
                }
                gateMarkers[i].anchoredPosition = p;
                float dist = Vector3.Distance(g.Player.transform.position, world);
                Color c = live ? HudRed : HudYellow;
                float pulse = live ? 0.55f + 0.45f * Mathf.Sin(Time.time * 7f) : 1f;
                gateMarkerIcon[i].color = new Color(c.r, c.g, c.b, pulse);
                gateMarkerText[i].color = c;
                gateMarkerText[i].text = live ? $"BREACH {names[i]}  {dist:0}m" : $"NEXT {names[i]}  {dist:0}m";
            }
        }

        public void CreditPopup(int amount)
        {
            creditPop += amount;
            creditPopTime = NOTime.Now;
        }

        int creditPop;
        float creditPopTime;

        // ================================================================= update

        TextMeshProUGUI coopText;
        Image coopBack;
        float coopTick;

        void UpdateCoopPanel()
        {
            var net = Net.NONetSession.Instance;
            bool on = Net.NONetSession.Online && net != null;
            if (coopBack == null)
            {
                if (!on) return;
                coopBack = NOUIKit.Panel(hud, "Coop Panel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24, -230), new Vector2(360, 150), new Color(0.02f, 0.04f, 0.06f, 0.72f));
                coopBack.raycastTarget = false;
                NOUIKit.Panel(coopBack.transform, "Accent", new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(4, 150), Green);
                coopText = NOUIKit.Text(coopBack.transform, "Text", "", 17, Color.white, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14, -8), new Vector2(340, 140));
                coopText.textWrappingMode = TextWrappingModes.Normal;
                coopText.richText = true;
            }
            coopBack.gameObject.SetActive(on);
            if (!on) return;
            coopTick -= NOTime.Delta;
            if (coopTick > 0f) return;
            coopTick = 0.5f;
            string head;
            if (Net.NONetSession.IsHost)
                head = $"<color=#44FFAA><b>CO-OP 방장</b></color>  {net.PresentCount}/{Net.NONetSession.MaxPlayers}명\n<size=85%><color=#8FA6BF>친구에게 알려줄 주소:</color></size>\n{Net.NONetSession.LocalAddresses()}\n";
            else if (net.Welcomed)
                head = $"<color=#44FFAA><b>CO-OP 접속됨</b></color>  {net.PresentCount}/{Net.NONetSession.MaxPlayers}명\n";
            else
                head = net.SinceStart < 10f
                    ? $"<color=#FFE066><b>호스트에 접속 중...</b></color>\n"
                    : $"<color=#FF5050><b>접속 실패</b></color>\n<size=85%>IP·방화벽·Tailscale 연결을 확인하세요</size>\n";
            coopText.text = head + net.RosterText();
            coopBack.rectTransform.sizeDelta = new Vector2(360, Mathf.Max(70f, coopText.preferredHeight + 18f));
        }

        TextMeshProUGUI perkPrompt;
        int lastPerkPending = -1;

        void UpdateHud(NOGame g)
        {
            UpdateCoopPanel();
            int pending = NOUI.Instance != null && NOUI.Instance.PerkOpen ? 0 : g.PendingLevelUps;
            if (pending != lastPerkPending)
            {
                lastPerkPending = pending;
                perkPrompt.text = pending > 0 ? $"▲ LEVEL UP ×{pending}   [T] 강화 선택" : "";
            }
            if (pending > 0) perkPrompt.alpha = 0.65f + 0.35f * Mathf.Sin(NOTime.Now * 6f);
            var wsc = g.Player != null ? g.Player.Weapons : null;
            bool scoped = wsc != null && wsc.Aiming && hud.gameObject.activeSelf && !g.Player.IsDead;
            bool rail = wsc != null && wsc.CurrentIndex == 2;
            scopeGroup.alpha = Mathf.MoveTowards(scopeGroup.alpha, scoped ? 1f : 0f, NOTime.Delta * 7f);
            if (scoped)
            {
                // rail = full night-vision scope, others = light holographic sight
                scopeMaskGroup.alpha = rail ? Mathf.MoveTowards(scopeMaskGroup.alpha, 1f, NOTime.Delta * 5f) : 0f;
                scopeTint.color = new Color(0.1f, 1f, 0.35f, rail ? 0.26f : 0f);
                reticle.localScale = Vector3.one * (rail ? 1f : 0.42f) * (1f + wsc.Spread01 * 0.6f);
                var camT = g.Player.Cam.transform;
                scopeRange.text = Physics.Raycast(camT.position, camT.forward, out var rh, 300f, NOLayers.ShotMask, QueryTriggerInteraction.Ignore) ? $"{rh.distance:0.0} M" : "--- M";
            }
            if (!hud.gameObject.activeSelf) return;
            var p = g.Player;
            float dt = NOTime.Delta;

            // ------- tracker / objective
            expFill.fillAmount = g.Exp / g.ExpToNext;
            if (g.Level != shownLevel)
            {
                shownLevel = g.Level;
                levelFlash = 1.5f;
                phaseText.text = "LV " + g.Level;
                Toast($"LEVEL UP!  LV {g.Level}", new Color(0.45f, 1f, 0.85f));
            }
            levelFlash -= dt;
            bool flash = levelFlash > 0f && Mathf.Repeat(NOTime.Now * 6f, 1f) > 0.5f;
            levelChip.color = flash ? Color.white : HudYellow;
            expFill.color = flash ? Color.white : HudCyan;
            if (g.kills != shownKills)
            {
                shownKills = g.kills;
                killText.text = $"{HudIcon("skull", "K")} {shownKills:N0}";
            }
            UpdateGateMarkers(g);
            itemsTick -= dt;
            if (statsPanel != null && statsPanel.gameObject.activeSelf != (NOInput.MapHeld || ForceStatsPanel)) { statsPanel.gameObject.SetActive(NOInput.MapHeld || ForceStatsPanel); itemsTick = 0f; }
            if (itemsTick <= 0f && NOPassives.Instance != null)
            {
                itemsTick = 0.5f;
                // three rows, one per growth track (Megabonk HUD): skills (3 slots) / tomes (4 slots) / items (unlimited)
                var sb = new System.Text.StringBuilder("<color=#8C95A6>스킬</color>  ");
                int skills = 0;
                foreach (var kv in NOPassives.Instance.Owned)
                {
                    if (kv.Value <= 0) continue;
                    int idx = System.Array.IndexOf(NOPassives.Ids, kv.Key);
                    bool mx = kv.Value >= NOPassives.MaxLevel;
                    // icon + level (MAX in gold): compact like Megabonk, names live in the Tab panel
                    string body = headlessHud ? NOPassives.Names[idx] : NOPerks.Icon(kv.Key);
                    sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(NOPassives.Colors[idx])}><size=135%>{body}</size></color><size=80%>{(mx ? "<color=#FFD45A>MAX</color>" : "<color=#C8D2E0>" + kv.Value + "</color>")}</size>  ");
                    skills++;
                }
                for (int i = skills; i < NOPerks.SkillSlots; i++) sb.Append("<color=#3A4050><size=135%>□</size></color>   ");
                sb.Append("\n<color=#8C95A6>토메</color>  ");
                int tomes = 0;
                foreach (var kv in NOPerks.Owned)
                {
                    if (kv.Value.def.cat != PerkCat.Tome) continue;
                    sb.Append($"<color=#{NORarity.Hex(kv.Value.best)}><size=120%>{(headlessHud ? kv.Value.def.title : NOPerks.GlyphOf(kv.Value.def))}</size><size=70%>{kv.Value.count}</size></color>  ");
                    tomes++;
                }
                for (int i = tomes; i < NOPerks.TomeSlots; i++) sb.Append("<color=#3A4050>□</color>  ");
                int items = 0;
                foreach (var kv in NOPerks.Owned) if (kv.Value.def.cat == PerkCat.Item) items++;
                if (items > 0)
                {
                    sb.Append("\n<color=#8C95A6>아이템</color>  ");
                    foreach (var kv in NOPerks.Owned)
                        if (kv.Value.def.cat == PerkCat.Item)
                            sb.Append($"<color=#{NORarity.Hex(kv.Value.best)}>{(headlessHud ? "■" : NOPerks.GlyphOf(kv.Value.def))}<size=70%>×{kv.Value.count}</size></color> ");
                }
                itemsText.text = sb.ToString();
                UpdateStatsPanel(g);
            }
            switch (g.State)
            {
                case GameState.Ready:
                    trackerTitle.text = $"NEXT // WAVE {g.WaveIndex + 2:00}";
                    trackerTitle.color = HudCyan;
                    timerText.text = FormatTime(g.StateTimer);
                    timerText.color = g.StateTimer < 6f ? Color.Lerp(HudIvory, HudRed, 0.5f + 0.5f * Mathf.Sin(Time.time * 5f)) : HudIvory;
                    trackerSub.text = "[Enter] 바로 출격 · 보너스";
                    trackerHint.text = "";
                    break;
                case GameState.Wave:
                    var w = g.CurrentWave;
                    trackerTitle.text = w.title;
                    trackerTitle.color = HudYellow;
                    timerText.text = g.EnemiesRemaining.ToString("000");
                    timerText.color = HudIvory;
                    // the wave's flavour line is the banner's job; up here only what changes the fight (event, heat tier)
                    trackerSub.text = NOWaveEvents.Current != NOWaveEvents.Kind.None ? NOWaveEvents.Tag : "";
                    trackerHint.text = NOGame.Heat > 0 && NOArena.IsMegacity ? $"<color=#{ColorUtility.ToHtmlStringRGB(NOGame.HeatColors[NOGame.Heat])}>{NOGame.HeatNames[NOGame.Heat]}</color>" : "";
                    break;
                case GameState.Cleared:
                    trackerTitle.text = "WAVE CLEAR";
                    trackerTitle.color = Green;
                    timerText.text = "OK";
                    trackerSub.text = "강화 모듈을 선택하십시오";
                    trackerHint.text = "";
                    break;
            }
            for (int i = 0; i < 4; i++)
            {
                bool active = g.ActiveGates[i];
                bool live = g.State == GameState.Wave && active;
                float pulse = live ? 0.6f + 0.4f * Mathf.Sin(Time.time * 6f) : 1f;
                gateChips[i].color = active ? (live ? new Color(0.65f * pulse, 0.05f, 0.06f, 0.9f) : new Color(0.45f, 0.32f, 0.02f, 0.9f)) : new Color(0.05f, 0.07f, 0.1f, 0.7f);
                gateLabels[i].color = active ? Color.white : Dim;
            }

            // ------- objective bar: boss if a titan is alive, else the core
            NOEnemy boss = null;
            foreach (var e in g.Alive) if (e != null && e.Kind == EnemyKind.Titan && !e.IsDead && (boss == null || e.BroodMother)) boss = e;
            float target01;
            if (boss != null)
            {
                coreName.text = boss.BroodMother ? "브루드 마더 // 최종 개체" : "타이탄 // 감염 거수";
                coreName.color = HudRed;
                target01 = boss.Health01;
                coreText.text = $"{Mathf.CeilToInt(boss.Health01 * 100f)}%";
                coreFill.color = HudRed;
            }
            else if (NOArena.IsMegacity)
            {
                // survival: squad status + wave progress
                int total = g.Pawns.Count, up = g.StandingCount;
                var w = g.CurrentWave;
                float prog = g.State == GameState.Wave && w != null ? 1f - g.EnemiesRemaining / (float)Mathf.Max(1, Mathf.Max(w.Total, g.EnemiesRemaining)) : 1f;
                coreName.text = total > 1 ? $"SQUAD  {up}/{total} 생존" : "";
                coreName.color = up < total ? HudRed : HudIvory;
                target01 = prog;
                coreText.text = "";
                coreFill.color = HudCyan;
            }
            else
            {
                float c01 = g.Core.Health01;
                coreName.text = "STEAM ARC CORE";
                coreName.color = c01 < 0.35f ? HudRed : HudCyan;
                target01 = c01;
                coreText.text = $"{Mathf.CeilToInt(c01 * 100f)}%";
                coreText.color = coreName.color;
                coreFill.color = Color.Lerp(HudRed, HudCyan, Mathf.InverseLerp(0.2f, 0.6f, c01));
            }
            coreFill.fillAmount = Mathf.MoveTowards(coreFill.fillAmount, target01, dt * 0.8f);
            coreAlertTimer -= dt;
            coreAlert.gameObject.SetActive(!NOArena.IsMegacity && (coreAlertTimer > 0f || (Time.time - g.Core.LastHitTime < 1.5f && g.Core.Health01 < 0.35f)));
            if (coreAlert.gameObject.activeSelf) coreAlert.alpha = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);

            // ------- vitals
            float h01 = p.Health / p.MaxHealth;
            hpFill.fillAmount = h01;
            hpFill.color = h01 < 0.3f ? Color.Lerp(HudRed, Color.white, 0.35f + 0.35f * Mathf.Sin(Time.time * 8f)) : HudRed;
            hpGhostValue = Mathf.MoveTowards(hpGhostValue, h01, dt * 0.5f);
            if (hpGhostValue < h01) hpGhostValue = h01;
            hpGhost.fillAmount = hpGhostValue;
            hpText.text = $"{Mathf.CeilToInt(p.Health)} / {Mathf.CeilToInt(p.MaxHealth)}";
            shownCredits = (int)Mathf.MoveTowards(shownCredits, g.Credits, Mathf.Max(1f, Mathf.Abs(g.Credits - shownCredits) * dt * 8f));
            creditText.text = $"{HudIcon("credit", "CR")} {shownCredits:N0}" + (NOTime.Now - creditPopTime < 1.2f && creditPop > 0 ? $"  <size=20><color=#FFFFFF>+{creditPop}</color></size>" : "");
            if (NOTime.Now - creditPopTime >= 1.2f) creditPop = 0;
            if (NOPostFx.Instance != null && h01 < 0.3f && !p.IsDead) NOPostFx.Instance.damagePulse = Mathf.Max(NOPostFx.Instance.damagePulse, 0.25f + 0.15f * Mathf.Sin(Time.time * 5f));

            // ------- weapon
            var ws = p.Weapons;
            var cur = ws.Current;
            weaponName.text = ws.GrenadeReady ? "STEAM GRENADE  //  좌클릭 투척" : ws.Unarmed ? "BARE HANDS  //  이동 +30%" : $"{cur.def.name}  <color=#FFE61F>Lv.{ws.WeaponLevel}</color>";
            ammoText.text = ws.GrenadeReady ? ws.Grenades.ToString() : ws.Unarmed || cur.def.melee ? "" : cur.mag.ToString();
            ammoText.color = cur.def.melee ? HudIvory : cur.mag == 0 ? HudRed : cur.mag <= cur.def.magSize / 4 ? HudYellow : HudIvory;
            reloadFill.fillAmount = ws.Reloading ? ws.ReloadProgress : 0f;
            reloadFill.transform.parent.gameObject.SetActive(ws.Reloading);
            // skill slots: class skill, weapon skill, grenades
            Color classColor = NOClasses.Get(g.SelectedClass).color;
            var ab = p.GetComponent<NOClassAbility>();
            if (ab != null && ab.Ability != null)
            {
                if (slotClass.icon.text.Length == 0) slotClass.icon.text = HudIcon(g.SelectedClass.ToString().ToLowerInvariant(), "Q");
                SetSkillSlot(slotClass, classColor, ab.ActiveLeft > 0f ? 0f : ab.Cooldown01, ab.ActiveLeft > 0f ? ab.ActiveLeft.ToString("0.0") : ab.Ready ? "" : Mathf.CeilToInt(ab.CooldownLeft).ToString(), ab.ActiveLeft > 0f);
            }
            float wsLeft = ws.SkillCooldownLeft;
            weaponSkillMax = wsLeft <= 0f ? 0f : Mathf.Max(weaponSkillMax, wsLeft);
            if (slotWeapon.icon.text.Length == 0) slotWeapon.icon.text = HudIcon("weapon", "F");
            SetSkillSlot(slotWeapon, HudCyan, wsLeft > 0f ? wsLeft / weaponSkillMax : 0f, wsLeft > 0f ? Mathf.CeilToInt(wsLeft).ToString() : "", false);
            if (shownGrenades != ws.Grenades)
            {
                shownGrenades = ws.Grenades;
                grenadeLabel = "x" + shownGrenades;
            }
            SetSkillSlot(slotGrenade, HudYellow, ws.Grenades > 0 ? 0f : 1f, grenadeLabel, false);
            for (int i = 0; i < 3; i++)
            {
                int have = g.turretKits[i];
                if (quickTurretSlots[i] != null && quickTurretSlots[i].activeSelf != NOGame.Instance.CanBuildTurrets) quickTurretSlots[i].SetActive(NOGame.Instance.CanBuildTurrets);
                quickCost[i].text = have > 0 ? $"x{have}" : $"{g.KitPrice(i)}";
                quickCost[i].color = g.CanAffordTurret(i) ? (have > 0 ? Color.white : HudYellow) : new Color(0.45f, 0.45f, 0.5f);
            }
            if (quickEngineer != g.CanBuildTurrets || string.IsNullOrEmpty(quickHint.text))
            {
                quickEngineer = g.CanBuildTurrets;
                quickHint.text = quickEngineer
                    ? "Z 터렛 설치 → 바닥에 좌클릭   우클릭 조준   C 슬라이딩   V 시점 전환"
                    : "우클릭 조준   C 슬라이딩   E 동료 부활   V 시점 전환";
                quickHint.rectTransform.anchoredPosition = new Vector2(0, quickEngineer ? 86 : 0);
            }
            // the key strip teaches the first minute of a run, then gets out of the way (the pause menu keeps the full list)
            hintAge = g.State == GameState.Title || g.State == GameState.Intro ? 0f : hintAge + dt;
            quickHint.alpha = Mathf.Clamp01((60f - hintAge) / 2f);

            // ------- crosshair
            float gap = 8f + ws.Spread01 * 34f;
            crossLines[0].anchoredPosition = new Vector2(-gap - 7f, 0f);
            crossLines[2].anchoredPosition = new Vector2(gap + 7f, 0f);
            crossLines[1].anchoredPosition = new Vector2(0f, gap + 7f);
            crossLines[3].anchoredPosition = new Vector2(0f, -gap - 7f);
            crosshair.gameObject.SetActive(!ws.Aiming);
            hitTimer -= dt;
            for (int i = 0; i < 4; i++)
            {
                hitLines[i].enabled = hitTimer > 0f;
                hitLines[i].color = hitKill ? HudRed : Color.white;
                float ang = 45f + i * 90f;
                float dist = 14f + (0.25f - Mathf.Max(0f, hitTimer)) * 30f;
                hitLines[i].rectTransform.anchoredPosition = Quaternion.Euler(0f, 0f, ang) * new Vector2(0f, dist);
            }

            UpdatePrompt(g, p);

            for (int i = damageArrows.Count - 1; i >= 0; i--)
            {
                var (img, time, src) = damageArrows[i];
                float age = Time.time - time;
                if (age > 1.4f)
                {
                    Destroy(img.gameObject);
                    damageArrows.RemoveAt(i);
                    continue;
                }
                Vector3 to = src - p.transform.position;
                Vector3 local = p.CameraTransform.InverseTransformDirection(to);
                float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                var rt = img.rectTransform;
                rt.localRotation = Quaternion.Euler(0f, 0f, -angle);
                rt.anchoredPosition = Quaternion.Euler(0f, 0f, -angle) * new Vector2(0f, 180f);
                img.color = new Color(1f, 0.15f, 0.1f, 0.85f * (1f - age / 1.4f));
            }

            UpdateRadar(g);
            UpdatePois(g);
            UpdateCombo(dt);

            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                var (t, time) = toasts[i];
                float age = NOTime.Now - time;
                if (age > 2.8f)
                {
                    t.gameObject.SetActive(false);
                    toastPool.Push(t);
                    toasts.RemoveAt(i);
                    continue;
                }
                t.alpha = age < 0.15f ? age / 0.15f : age > 2.2f ? 1f - (age - 2.2f) / 0.6f : 1f;
                var rt = t.rectTransform;
                int slot = toasts.Count - 1 - i;
                // stack slots snap immediately (bursts of toasts never overlap); only the slide-in is animated
                rt.anchoredPosition = new Vector2(age < 0.15f ? (1f - age / 0.15f) * 60f : 0f, -slot * 34f);
            }
        }

        void UpdatePrompt(NOGame g, NOPlayer p)
        {
            string text = null;
            var pad = p.FocusedPad;
            if (!p.IsDead && p.ReviveTarget != null)
            {
                float k = p.ReviveProgress / 4f;
                int filled = Mathf.RoundToInt(k * 20f);
                string bar = new string('|', filled) + "<color=#333844>" + new string('|', 20 - filled) + "</color>";
                text = k > 0f
                    ? $"<color=#66FF99>{p.ReviveTarget} 부활 중...</color>  {Mathf.RoundToInt(k * 100f)}%\n<color=#66FF99>{bar}</color>  <color=#FF6060>무방비 상태!</color>"
                    : $"<color=#66FF99>[E] 길게 눌러 {p.ReviveTarget} 부활</color>";
                promptBg.gameObject.SetActive(true);
                prompt.text = text;
                return;
            }
            string altarPrompt = !p.IsDead && NOAltars.Instance != null ? NOAltars.Instance.PromptNear(p.transform.position) : null;
            if (altarPrompt == null && !p.IsDead && NOMerchant.Instance != null) altarPrompt = NOMerchant.Instance.PromptNear(p.transform.position);
            if (altarPrompt != null)
            {
                promptBg.gameObject.SetActive(true);
                prompt.text = altarPrompt;
                return;
            }
            if (!p.IsDead && NOExploration.Instance != null && NOExploration.Instance.NearChest(p.transform.position))
            {
                int price = NOExploration.Instance.NearChestPrice(p.transform.position);
                bool afford = g.Credits >= price;
                promptBg.gameObject.SetActive(true);
                prompt.text = price == 0 ? "<color=#FFBD33>[E] 길게 · 황금 상자 열기</color>   <color=#FFE0A0>무료 · 희귀 이상 보장</color>"
                    : $"<color=#FFC873>[E] 길게 · 보급 상자 열기</color>   <color={(afford ? "#FFE0A0" : "#FF6060")}>{price:N0} CR</color>";
                return;
            }
            if (!NOInput.Blocked && !p.IsDead && p.BuildKind >= 0)
            {
                int k = p.BuildKind;
                string col = ColorUtility.ToHtmlStringRGB(NOTurretStats.Colors[k]);
                string head = $"<color=#{col}>{NOTurretStats.Names[k]} 홀로그램</color>  <color=#8FA6BF>{(g.turretKits[k] > 0 ? $"키트 x{g.turretKits[k]}" : $"{g.KitPrice(k)} CR")}</color>\n";
                if (p.BuildValid) text = head + $"<color=#44FFCC>[좌클릭]</color> 설치 (자동 건설 {NOTurretPad.ConstructTime:0.#}초)     <color=#8FA6BF>[Z] 종류 전환  [우클릭] 취소</color>";
                else text = head + $"<color=#FF6060>{p.BuildBlockReason ?? "설치할 바닥을 조준하세요"}</color>     <color=#8FA6BF>[우클릭] 취소</color>";
            }
            else if (!NOInput.Blocked && !p.IsDead && pad != null)
            {
                if (p.Installing)
                {
                    float k = p.HoldProgress / p.HoldDuration;
                    int filled = Mathf.RoundToInt(k * 20f);
                    string bar = new string('|', filled) + "<color=#333844>" + new string('|', 20 - filled) + "</color>";
                    text = $"<color=#FFB333>{(pad.Turret == null ? "설치 중" : "작업 중")}...</color>  {Mathf.RoundToInt(k * 100f)}%\n<color=#FFD24D>{bar}</color>  <color=#FF6060>무방비 상태!</color>";
                }
                else if (pad.Turret == null)
                {
                    var sb = new System.Text.StringBuilder();
                    sb.Append("<color=#8FA6BF>터렛 설치 포트 — 키를 눌러 홀로그램을 꺼내고 좌클릭</color>\n");
                    bool any = false;
                    for (int i = 0; i < 3; i++)
                    {
                        int have = g.turretKits[i];
                        bool ok = g.CanAffordTurret(i);
                        any |= ok;
                        string col = ok ? ColorUtility.ToHtmlStringRGB(NOTurretStats.Colors[i]) : "555A66";
                        sb.Append($"<color=#{col}>[{NOTurretStats.Keys[i]}] {NOTurretStats.Names[i]} {(have > 0 ? $"x{have}" : $"{g.KitPrice(i)} CR")}</color>   ");
                    }
                    if (!any) sb.Append("\n<color=#FF6060>크레딧 부족</color>");
                    text = sb.ToString();
                }
                else if (pad.Turret.Constructing)
                {
                    var t = pad.Turret;
                    int filled = Mathf.RoundToInt(t.BuildProgress * 20f);
                    text = $"<color=#{ColorUtility.ToHtmlStringRGB(NOTurretStats.Colors[(int)t.Kind])}>{NOTurretStats.Names[(int)t.Kind]}</color> 건설 중  {Mathf.RoundToInt(t.BuildProgress * 100f)}%\n<color=#44FFCC>{new string('|', filled)}</color><color=#333844>{new string('|', 20 - filled)}</color>";
                }
                else
                {
                    var t = pad.Turret;
                    string name = NOTurretStats.Names[(int)t.Kind];
                    string up = t.Level < NOTurretStats.MaxLevel
                        ? $"[E 길게] 업그레이드 Lv.{t.Level + 1}  {NOTurretStats.UpgradeCost(t.Kind, t.Level)} CR"
                        : t.Health < t.MaxHealth ? "[E 길게] 수리 60 CR" : "최대 레벨";
                    text = $"<color=#{ColorUtility.ToHtmlStringRGB(NOTurretStats.Colors[(int)t.Kind])}>{name}  Lv.{t.Level}</color>   <color=#8FA6BF>HP {Mathf.CeilToInt(t.Health)}/{Mathf.CeilToInt(t.MaxHealth)}</color>\n{up}     <color=#FF8060>[X 길게] 판매 +{t.SellValue}</color>";
                }
            }
            else if (!NOInput.Blocked && p.NearShop && g.CanUseShop)
            {
                text = "<color=#33F2FF>[E]</color> 정비 콘솔 이용";
            }
            promptBg.gameObject.SetActive(text != null);
            if (text != null) prompt.text = text;
        }

        static string FormatTime(float t)
        {
            t = Mathf.Max(0f, t);
            return $"{Mathf.FloorToInt(t / 60f):00}:{Mathf.FloorToInt(t % 60f):00}";
        }

        // ================================================================= radar (minimap)

        RectTransform radar, radarDots;
        readonly List<Image> radarPool = new List<Image>();
        Image radarPlayer;
        const float RadarRadius = 100f;

        void BuildRadar()
        {
            radar = NOUIKit.Rect(hud, "Minimap", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34, -26), new Vector2(230, 230));
            NOUIKit.Frame(radar, HudRed, 0.7f, false);
            var grid = NOUIKit.Stretch(radar, "Grid");
            for (int i = 1; i < 6; i++)
            {
                NOUIKit.Panel(grid, "GH", new Vector2(0.5f, i / 6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210, 1), new Color(HudRed.r, HudRed.g, HudRed.b, 0.12f));
                NOUIKit.Panel(grid, "GV", new Vector2(i / 6f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1, 210), new Color(HudRed.r, HudRed.g, HudRed.b, 0.12f));
            }
            // arena outline + gallery ring
            float mapScale = RadarScale;
            Transform mapParent = radar;
            if (NOArena.IsMegacity)
            {
                // the map layer slides under a fixed window centred on the player
                radar.gameObject.AddComponent<RectMask2D>();
                radarMap = NOUIKit.Rect(radar, "Map Layer", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 10f);
                mapParent = radarMap;
            }
            if (NOArena.IsCity)
            {
                var blockCol = new Color(HudCyan.r, HudCyan.g, HudCyan.b, 0.16f);
                var blockEdge = new Color(HudCyan.r, HudCyan.g, HudCyan.b, 0.38f);
                foreach (var b in NOGame.Instance.Arena.buildings)
                {
                    var blk = NOUIKit.Panel(mapParent, "Block", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), b.center * mapScale, b.size * mapScale, blockCol);
                    blk.raycastTarget = false;
                    NOUIKit.Panel(blk.rectTransform, "E", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(b.size.x * mapScale, 1), blockEdge);
                    NOUIKit.Panel(blk.rectTransform, "E", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(b.size.x * mapScale, 1), blockEdge);
                    NOUIKit.Panel(blk.rectTransform, "E", new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1, b.size.y * mapScale), blockEdge);
                    NOUIKit.Panel(blk.rectTransform, "E", new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1, b.size.y * mapScale), blockEdge);
                }
                NOUIKit.Panel(mapParent, "Dais", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 24f * mapScale, new Color(HudCyan.r, HudCyan.g, HudCyan.b, 0.3f));
            }
            float half = NOArena.MapHalf * mapScale;
            var edge = new Color(HudRed.r, HudRed.g, HudRed.b, 0.55f);
            NOUIKit.Panel(mapParent, "ArenaT", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, half), new Vector2(half * 2f, 2), edge);
            NOUIKit.Panel(mapParent, "ArenaB", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -half), new Vector2(half * 2f, 2), edge);
            NOUIKit.Panel(mapParent, "ArenaL", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-half, 0), new Vector2(2, half * 2f), edge);
            NOUIKit.Panel(mapParent, "ArenaR", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(half, 0), new Vector2(2, half * 2f), edge);
            // gallery ring + core platform
            float g1 = RadarRadius * 26f / 42f;
            var ring = new Color(HudCyan.r, HudCyan.g, HudCyan.b, NOArena.IsCity ? 0f : 0.25f);
            NOUIKit.Panel(radar, "GalT", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, g1), new Vector2(g1 * 2f, 1), ring);
            NOUIKit.Panel(radar, "GalB", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -g1), new Vector2(g1 * 2f, 1), ring);
            NOUIKit.Panel(radar, "GalL", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-g1, 0), new Vector2(1, g1 * 2f), ring);
            NOUIKit.Panel(radar, "GalR", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(g1, 0), new Vector2(1, g1 * 2f), ring);
            string[] labels = { "N", "E", "S", "W" };
            Vector2[] dirs = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
            for (int i = 0; i < 4; i++)
                NOUIKit.Text(radar, "Gate", labels[i], 14, HudRed, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dirs[i] * (RadarRadius + 4f), new Vector2(20, 18));
            NOUIKit.Panel(mapParent, "Core", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), HudCyan);
            radarDots = NOUIKit.Stretch(radar, "Dots");
            radarDots.gameObject.AddComponent<Canvas>();   // blips rebuild every frame: keep that off the HUD canvas
            radarBatch = NOQuadBatch.Create(radarDots, "Blips", null, new Vector2(0.5f, 0.5f));   // every blip is a quad in one mesh
            radarPlayer = NOUIKit.Panel(radar, "Player", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 14), HudYellow);
        }

        RectTransform radarMap;
        NOQuadBatch radarBatch;
        // megacity: 120 m around the player; smaller maps: the whole arena
        static float RadarScale => NOArena.IsMegacity ? RadarRadius / 120f : RadarRadius / (NOArena.MapHalf + 2f);

        static readonly bool noRadar = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autotest-noradar") >= 0;

        void UpdateRadar(NOGame g)
        {
            if (noRadar) return;
            long t0 = NOPerf.Now;
            UpdateRadarInner(g);
            NOPerf.Add(ref NOPerf.Ui, NOPerf.Ms(t0));
        }

        void UpdateRadarInner(NOGame g)
        {
            float scale = RadarScale;
            var pp0 = g.Player.transform.position;
            Vector2 offset = radarMap != null ? new Vector2(pp0.x, pp0.z) * scale : Vector2.zero;
            if (radarMap != null) radarMap.anchoredPosition = -offset;
            radarBatch.Begin();
            void Dot(Vector3 world, Color c, float size)
            {
                Vector2 pp = new Vector2(world.x, world.z) * scale - offset;
                pp.x = Mathf.Clamp(pp.x, -RadarRadius, RadarRadius);
                pp.y = Mathf.Clamp(pp.y, -RadarRadius, RadarRadius);
                radarBatch.Add(pp, size, 0f, c);
            }
            foreach (var t in g.Turrets) if (t != null) Dot(t.transform.position, NOTurretStats.Colors[(int)t.Kind], 7f);
            float blink = 0.6f + 0.4f * Mathf.Sin(Time.time * 8f);
            // horde fodder: only what is on the radar disc, and at most 140 dots (the swarm reads as a red cloud)
            float range = RadarRadius / Mathf.Max(0.0001f, scale);
            float range2 = range * range;
            int fodderDots = 0;
            foreach (var e in g.Alive)
            {
                if (e == null) continue;
                if (e.Fodder)
                {
                    Vector3 d = e.transform.position - pp0;
                    if (d.x * d.x + d.z * d.z > range2 || ++fodderDots > 140) continue;
                }
                float size = e.Kind == EnemyKind.Titan ? 12f : e.Kind == EnemyKind.Bruiser || e.Kind == EnemyKind.Mech ? 8f : e.Fodder ? 4f : 5f;
                Dot(e.transform.position, new Color(1f, 0.2f, 0.15f, e.transform.position.y > 11f ? blink : 0.9f), size);
            }
            radarBatch.End();
            var p0 = g.Player.transform;
            radarPlayer.rectTransform.anchoredPosition = new Vector2(p0.position.x, p0.position.z) * scale - offset;
            radarPlayer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -p0.eulerAngles.y);
        }

        // ================================================================= comms

        public void ShowComms(int portrait, string name, string text, Color color, float duration)
        {
            if (commsRoutine != null) StopCoroutine(commsRoutine);
            commsRoutine = StartCoroutine(CommsRoutine(portrait, name, text, color, duration));
        }

        IEnumerator CommsRoutine(int portrait, string name, string text, Color color, float duration)
        {
            subtitle.transform.parent.gameObject.SetActive(true);
            string hex = ColorUtility.ToHtmlStringRGB(color);
            string speaker = name.Split('/')[0].Trim();
            float t = 0f;
            while (t < 0.25f)
            {
                t += NOTime.Delta;
                subtitleGroup.alpha = t / 0.25f;
                yield return null;
            }
            // typewriter subtitle
            float typed = 0f;
            float life = 0f;
            while (life < duration)
            {
                life += NOTime.Delta;
                typed += NOTime.Delta * 32f;
                int n = Mathf.Min(text.Length, Mathf.FloorToInt(typed));
                subtitle.fontSize = 26f * NOSettings.SubtitleScale;   // accessibility: subtitle size
                subtitle.text = $"<color=#{hex}>{speaker}:</color> {text.Substring(0, n)}";
                yield return null;
            }
            NOAudio.Instance.PlayUI(NOAudio.Instance.RadioClose, 0.35f);
            t = 0f;
            while (t < 0.3f)
            {
                t += NOTime.Delta;
                subtitleGroup.alpha = 1f - t / 0.3f;
                yield return null;
            }
            subtitle.transform.parent.gameObject.SetActive(false);
            commsRoutine = null;
        }

        // ================================================================= feedback API

        float lastToastTime;

        public void Toast(string message, Color color)
        {
            if (hud == null) return;
            // restraint: identical lines within a second merge, and at most three lines are on screen
            if (toasts.Count > 0 && toasts[toasts.Count - 1].text.text == message && NOTime.Now - lastToastTime < 1f) return;
            lastToastTime = NOTime.Now;
            // pooled toast labels (no per-message object churn)
            if (toasts.Count >= 3)
            {
                var old = toasts[0].text;
                old.gameObject.SetActive(false);
                toastPool.Push(old);
                toasts.RemoveAt(0);
            }
            TextMeshProUGUI t;
            if (toastPool.Count > 0)
            {
                t = toastPool.Pop();
                t.gameObject.SetActive(true);
                t.text = message;
                t.color = color;
                t.rectTransform.anchoredPosition = new Vector2(60f, 0f);
            }
            else
            {
                t = NOUIKit.Text(toastRoot, "Toast", message, 22, color, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(60f, 0f), new Vector2(600, 32));
                t.fontStyle = FontStyles.Bold;
                // one shared outlined material for every toast (setting outlineWidth on an inactive label throws,
                // and per-label material instances would break batching)
                if (toastMat == null && t.fontSharedMaterial != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    toastMat = new Material(t.fontSharedMaterial) { name = "Toast Outline" };
                    toastMat.EnableKeyword(ShaderUtilities.Keyword_Outline);
                    toastMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
                    toastMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(0, 0, 0, 180));
                }
                if (toastMat != null) t.fontSharedMaterial = toastMat;
            }
            toasts.Add((t, NOTime.Now));
            // a toast raised after this frame's HUD update must not be drawn on top of the line it pushes down
            for (int i = 0; i < toasts.Count; i++)
            {
                var rt = toasts[i].text.rectTransform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -(toasts.Count - 1 - i) * 34f);
            }
        }

        public void HideBanner()
        {
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = null;
            banner.gameObject.SetActive(false);
        }

        public void Banner(string titleText, string sub, Color color)
        {
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = StartCoroutine(BannerRoutine(titleText, sub, color));
        }

        IEnumerator BannerRoutine(string titleText, string sub, Color color)
        {
            banner.gameObject.SetActive(true);
            banner.SetAsLastSibling();
            bannerTitle.text = titleText;
            bannerTitle.color = color;
            bannerSub.text = sub;
            float t = 0f;
            while (t < 3.4f)
            {
                t += NOTime.Delta;
                float a = t < 0.25f ? t / 0.25f : t > 2.8f ? 1f - (t - 2.8f) / 0.6f : 1f;
                bannerTitle.alpha = a;
                bannerSub.alpha = a;
                bannerBar.color = new Color(0f, 0f, 0f, 0.55f * a);
                bannerTitle.characterSpacing = Mathf.Lerp(40f, 6f, Mathf.Clamp01(t * 3f));
                banner.localScale = new Vector3(1f, Mathf.Clamp01(t * 6f), 1f);
                yield return null;
            }
            banner.gameObject.SetActive(false);
        }

        TextMeshProUGUI comboText;
        float comboShow;
        TextMeshProUGUI milestoneTitle, milestoneSub;
        Coroutine milestoneRoutine;

        // kill milestones: a big gold count that punches in under the crosshair area, then fades
        public void Milestone(string title, string sub)
        {
            if (milestoneTitle == null)
            {
                milestoneTitle = NOUIKit.Text(hud, "Milestone", "", 58, HudYellow, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(900, 70));
                milestoneTitle.fontStyle = FontStyles.Bold;
                milestoneTitle.outlineWidth = 0.25f;
                milestoneTitle.outlineColor = new Color32(0, 0, 0, 220);
                milestoneSub = NOUIKit.Text(hud, "MilestoneSub", "", 20, HudIvory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 205), new Vector2(900, 30));
            }
            if (milestoneRoutine != null) StopCoroutine(milestoneRoutine);
            milestoneRoutine = StartCoroutine(MilestoneRoutine(title, sub));
        }

        IEnumerator MilestoneRoutine(string title, string sub)
        {
            milestoneTitle.gameObject.SetActive(true);
            milestoneSub.gameObject.SetActive(true);
            milestoneTitle.text = title;
            milestoneSub.text = sub;
            for (float t = 0f; t < 1.8f; t += NOTime.Delta)
            {
                float a = t < 0.12f ? t / 0.12f : t > 1.4f ? 1f - (t - 1.4f) / 0.4f : 1f;
                float s = t < 0.18f ? Mathf.Lerp(1.8f, 1f, t / 0.18f) : 1f;
                milestoneTitle.alpha = a;
                milestoneSub.alpha = a;
                milestoneTitle.rectTransform.localScale = Vector3.one * s;
                yield return null;
            }
            milestoneTitle.gameObject.SetActive(false);
            milestoneSub.gameObject.SetActive(false);
        }

        public void ShowCombo(int combo)
        {
            if (comboText == null)
            {
                comboText = Inked(NOUIKit.Text(hud, "Combo", "", 40, HudYellow, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(90, -60), new Vector2(700, 56)));
            }
            string label = combo >= 10 ? "RAMPAGE" : combo >= 6 ? "UNSTOPPABLE" : combo >= 4 ? "MULTI KILL" : combo == 3 ? "TRIPLE KILL" : "DOUBLE KILL";
            comboText.text = $"x{combo}  {label}";
            comboText.color = combo >= 6 ? Magenta : combo >= 4 ? HudRed : HudYellow;
            comboShow = 1.4f;
            NOComms.Instance?.OnCombo(combo);
        }

        void UpdateCombo(float dt)
        {
            if (comboText == null) return;
            comboShow -= dt;
            comboText.gameObject.SetActive(comboShow > 0f);
            if (comboShow > 0f)
            {
                float s = 1f + Mathf.Max(0f, comboShow - 1.2f) * 2.5f;
                comboText.rectTransform.localScale = Vector3.one * s;
                comboText.alpha = Mathf.Clamp01(comboShow * 2f);
            }
        }

        public void HitMarker(bool kill, bool head)
        {
            hitTimer = 0.25f;
            hitKill = kill;
            var cfg = NOConfig.Instance;
            NOAudio.Instance.PlayUI(kill ? cfg.killConfirm : cfg.hitMarker, kill ? 0.55f : head ? 0.5f : 0.3f);
            // the blow landing, in the hand as well as on the crosshair: a knock on the frame it lands and a small
            // jolt of the view, both harder for a kill
            NOAudio.Instance.PlayUIPitched(NOConfig.Pick(cfg.smacks), kill ? 0.6f : 0.4f, head ? 1.3f : Random.Range(0.95f, 1.12f));
            var p = NOGame.Instance.Player;
            if (p == null) return;
            p.AddShake(kill ? 0.3f : 0.14f);
            if (kill) p.FovPunch(1.2f);
        }

        public void OnPlayerDamaged(float amount, Vector3 source)
        {
            if (NOPostFx.Instance != null)
            {
                // diminishing: a stream of small hits keeps a readable edge glow instead of painting the whole screen red
                float dp = NOPostFx.Instance.damagePulse;
                NOPostFx.Instance.damagePulse = Mathf.Min(0.7f, dp + (0.22f + amount * 0.012f) * (1f - dp));
            }
            // a swarm lands dozens of hits a second: refresh the arrow already pointing that way instead of stacking new ones
            var pl = NOGame.Instance.Player;
            Vector3 dir = source - pl.transform.position; dir.y = 0f;
            for (int i = 0; i < damageArrows.Count; i++)
            {
                Vector3 od = damageArrows[i].src - pl.transform.position; od.y = 0f;
                if (Vector3.Angle(dir, od) < 30f) { damageArrows[i] = (damageArrows[i].img, Time.time, source); return; }
            }
            if (damageArrows.Count >= 8) { Destroy(damageArrows[0].img.gameObject); damageArrows.RemoveAt(0); }
            var img = NOUIKit.Panel(damageRing, "DamageArrow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 14), Red);
            damageArrows.Add((img, Time.time, source));
        }

        public void CoreAlert()
        {
            coreAlertTimer = 3f;
            NOAudio.Instance.PlayUI(NOConfig.Instance.alarm, 0.18f);
            NOComms.Instance?.OnCoreHit();
        }
    }
}
