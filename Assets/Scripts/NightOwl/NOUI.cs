using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NightOwl
{
    // All screens and the HUD, built in code.
    public partial class NOUI : MonoBehaviour
    {
        public static NOUI Instance { get; private set; }

        public static readonly Color Cyan = new Color(0.2f, 0.95f, 1f);
        public static readonly Color Magenta = new Color(1f, 0.25f, 0.8f);
        public static readonly Color Red = new Color(1f, 0.22f, 0.2f);
        public static readonly Color Amber = new Color(1f, 0.7f, 0.2f);
        public static readonly Color Green = new Color(0.3f, 1f, 0.55f);
        public static readonly Color Dim = new Color(0.55f, 0.65f, 0.75f);
        static readonly Color PanelBg = new Color(0.015f, 0.025f, 0.04f, 0.78f);

        static TMP_FontAsset font, display, mono;

        static TMP_FontAsset Dynamic(Font src)
        {
            if (src == null) return null;
            var fa = TMP_FontAsset.CreateFontAsset(src, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (fa != null) fa.fallbackFontAssetTable = new List<TMP_FontAsset>();
            return fa;
        }

        static TMP_FontAsset Build(Font latin, Font korean, Font koreanAlt)
        {
            var cfg = NOConfig.Instance;
            TMP_FontAsset primary = Dynamic(latin);
            if (primary == null && cfg.latinFont != null)
            {
                primary = Instantiate(cfg.latinFont);
                primary.fallbackFontAssetTable = new List<TMP_FontAsset>();
            }
            foreach (var k in new[] { korean, koreanAlt, cfg.koreanFontSource })
            {
                var kr = Dynamic(k);
                if (kr == null) continue;
                if (primary == null) primary = kr;
                else primary.fallbackFontAssetTable.Add(kr);
                break;
            }
            // Japanese fallback (the bold Korean face has no kana/kanji)
            var jp = Dynamic(cfg.jpFallbackSource);
            if (jp != null && primary != null && primary != jp) primary.fallbackFontAssetTable.Add(jp);
            return primary != null ? primary : TMP_Settings.defaultFontAsset;
        }

        // Body text (Rajdhani + Korean body)
        public static TMP_FontAsset Font
        {
            get
            {
                if (font == null)
                {
                    var c = NOConfig.Instance;
                    font = Build(c.bodyFontSource, c.koreanBodySource, c.koreanDisplaySource);
                }
                return font;
            }
        }

        // Headings / numbers (Orbitron + Korean display)
        public static TMP_FontAsset Display
        {
            get
            {
                if (display == null)
                {
                    var c = NOConfig.Instance;
                    display = c.displayFontSource != null ? Build(c.displayFontSource, c.koreanDisplaySource, c.koreanBodySource) : Font;
                }
                return display;
            }
        }

        public static TMP_FontAsset Mono
        {
            get
            {
                if (mono == null)
                {
                    var c = NOConfig.Instance;
                    mono = c.monoFontSource != null ? Build(c.monoFontSource, c.koreanBodySource, c.koreanDisplaySource) : Font;
                }
                return mono;
            }
        }

        public bool ShopOpen { get; private set; }

        // ---------------------------------------------------------------- live 3D turret previews
        public static readonly RenderTexture[] TurretIcons = new RenderTexture[3];
        readonly List<Camera> turretPreviewCams = new List<Camera>();
        float turretPreviewTimer;

        void RefreshTurretPreviews()
        {
            if (turretPreviewCams.Count == 0) return;
            var g = NOGame.Instance;
            bool shown = ShopOpen || (g != null && g.SelectedClass == PlayerClass.Engineer && g.State != GameState.Title);
            if (!shown) return;
            turretPreviewTimer -= NOTime.Delta;
            if (turretPreviewTimer > 0f) return;
            turretPreviewTimer = 0.25f;
            foreach (var c in turretPreviewCams) if (c != null) c.Render();
        }

        void LateUpdate() => RefreshTurretPreviews();

        void BuildTurretPreviews()
        {
            for (int k = 0; k < 3; k++)
            {
                Vector3 pos = new Vector3(2000f + k * 60f, -400f, 0f);
                NOTurret.CreatePreview((TurretKind)k, pos);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(floor.GetComponent<Collider>());
                floor.transform.position = pos + Vector3.down * 0.05f;
                floor.transform.localScale = new Vector3(3.2f, 0.05f, 3.2f);
                floor.GetComponent<Renderer>().sharedMaterial = NOMaterials.Lit(new Color(0.05f, 0.06f, 0.08f), 0.6f, 0.7f);
                var camGo = new GameObject("Turret Preview Cam " + k);
                camGo.transform.position = pos + new Vector3(2.4f, 2.3f, -3.1f);
                camGo.transform.LookAt(pos + Vector3.up * 1.05f);
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 1f);
                cam.fieldOfView = 34f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 14f;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                var rt = new RenderTexture(144, 144, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "Turret Icon " + k };
                cam.targetTexture = rt;
                TurretIcons[k] = rt;
                // drawn on demand (a few times a second while an icon is on screen), never every frame
                cam.enabled = false;
                turretPreviewCams.Add(cam);
                cam.Render();
                var key = new GameObject("Key").AddComponent<Light>();
                key.transform.position = pos + new Vector3(-1.5f, 3.5f, -2.5f);
                key.type = LightType.Point;
                key.range = 9f;
                key.intensity = 3.4f;
                key.color = Color.white;
                var rim = new GameObject("Rim").AddComponent<Light>();
                rim.transform.position = pos + new Vector3(1.5f, 2f, 2.5f);
                rim.type = LightType.Point;
                rim.range = 8f;
                rim.intensity = 2.5f;
                rim.color = NOTurretStats.Colors[k];
            }
        }
        public bool PerkOpen { get; private set; }

        // ---------------------------------------------------------------- class selection (before deploying)
        RectTransform classSelect;
        TextMeshProUGUI roomStatus;
        public bool ClassSelectOpen => classSelect != null && classSelect.gameObject.activeSelf;

        void BuildClassSelect()
        {
            classSelect = Screen("Class Select", true);
            var head = NOUIKit.Text(classSelect, "T", "요원 선택", 46, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 408), new Vector2(1400, 60));
            head.characterSpacing = 8f;
            roomStatus = NOUIKit.Text(classSelect, "Room", "", 18, NOUIKit.AccentIce, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 470), new Vector2(1500, 30));
            // the how-to line lives in a bottom prompt bar; the header keeps only the title and the stage blurb
            NOUIKit.Text(classSelect, "Prompt", "카드를 클릭하거나  [1] – [5]  키로 출격", 15, NOUIKit.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(1400, 22)).characterSpacing = 3f;
            BuildClassPreviews();
            var all = NOClasses.All;
            for (int i = 0; i < all.Count; i++)
            {
                var def = all[i];
                Color acc = NOUIKit.Tame(def.color, 0.75f);
                string accHex = ColorUtility.ToHtmlStringRGB(acc);
                float x = (i - (all.Count - 1) * 0.5f) * 344f;
                // raised 24 px (the header lost two hint lines) so the unlock line under the cards has clear space
                var card = NOUIKit.Rect(classSelect, "Class " + def.nameEn, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -20), new Vector2(326, 640));
                var bg = card.gameObject.AddComponent<Image>();
                bg.sprite = NOUIKit.ChamferFill;
                bg.type = Image.Type.Sliced;
                bg.color = new Color(0.03f, 0.05f, 0.08f, 0.01f);
                NOUIKit.Frame(card, def.color, 0.9f);
                // live 3D portrait of the operative, fading into the card
                if (i < ClassPreviewRT.Length && ClassPreviewRT[i] != null)
                {
                    var pr = NOUIKit.Rect(card, "Portrait", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -6), new Vector2(314, 400));
                    var raw = pr.gameObject.AddComponent<RawImage>();
                    raw.texture = ClassPreviewRT[i];
                    raw.raycastTarget = false;
                    var fade = NOUIKit.Rect(card, "Portrait Fade", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -316), new Vector2(314, 90)).gameObject.AddComponent<Image>();
                    fade.sprite = NOUIKit.GlowTop;
                    fade.color = new Color(NOUIKit.Ink.r, NOUIKit.Ink.g, NOUIKit.Ink.b, 1f);
                    fade.rectTransform.localScale = new Vector3(1f, -1f, 1f);
                    fade.raycastTarget = false;
                }
                var key = NOUIKit.Text(card, "Key", $"0{i + 1}", 15, acc, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22, -18), new Vector2(80, 22));
                key.characterSpacing = 4f;
                var nm = NOUIKit.Text(card, "Name", def.nameKr, 32, NOUIKit.Ivory, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24, -410), new Vector2(290, 44));
                nm.characterSpacing = 2f;
                NOUIKit.Text(card, "HP", $"{def.maxHealth:0}", 22, NOUIKit.Ivory, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-24, -430), new Vector2(60, 26));
                NOUIKit.Text(card, "HPL", "HP", 12, NOUIKit.Muted, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-24, -452), new Vector2(60, 16)).characterSpacing = 6f;
                NOUIKit.Text(card, "Role", def.role, 15, NOUIKit.Muted, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26, -458), new Vector2(290, 22));
                NOUIKit.Panel(card, "Rule", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(28, -492), new Vector2(304, 1), NOUIKit.Hair);
                var passive = NOUIKit.Text(card, "Passive", def.passive, 14.5f, new Color(0.8f, 0.81f, 0.8f), TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28, -502), new Vector2(306, 56));
                passive.textWrappingMode = TextWrappingModes.Normal;
                passive.lineSpacing = 4f;
                var ability = def.makeAbility();
                var ab = NOUIKit.Text(card, "Ability", $"<color=#{accHex}>Q  {ability.Name}</color>\n<color=#8C95A6>{ability.Description}</color>", 14.5f, NOUIKit.Ivory, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28, -562), new Vector2(306, 72));
                ab.textWrappingMode = TextWrappingModes.Normal;
                ab.lineSpacing = 4f;
                if (!NOQuests.ClassUnlocked(def.id))
                {
                    // locked: dim veil + padlock + the quest that opens it
                    var veil = NOUIKit.Panel(card, "Locked", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(326, 640), new Color(0.01f, 0.015f, 0.03f, 0.78f));
                    veil.raycastTarget = false;
                    var q = NOQuests.UnlockQuestOf("class:" + def.id);
                    NOUIKit.Text(card, "Lock", "잠김", 30, new Color(1f, 0.75f, 0.45f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 196), new Vector2(300, 44));
                    var cond = NOUIKit.Text(card, "LockCond", q != null ? $"퀘스트\n<color=#FFC873>{q.title}</color>\n완료 시 해금" : "", 18, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 118), new Vector2(290, 90));
                    cond.textWrappingMode = TextWrappingModes.Normal;
                }
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                var id = def.id;
                btn.onClick.AddListener(() => PickClass(id));
                card.gameObject.AddComponent<NOCardHover>().accent = def.color;
            }
            modeButton = NOUIKit.Button(classSelect, "Mode", "", new Vector2(0.5f, 0f), new Vector2(-560, 118), new Vector2(460, 50), NOUIKit.AccentGold, ToggleMode, 20);
            var stageButton = NOUIKit.Button(classSelect, "Stage", "", new Vector2(0.5f, 0f), new Vector2(-30, 118), new Vector2(560, 50), NOUIKit.AccentIce, ToggleStage, 20);
            stageLabel = stageButton.GetComponentInChildren<TextMeshProUGUI>();
            modeLabel = modeButton.GetComponentInChildren<TextMeshProUGUI>();
            var heatButton = NOUIKit.Button(classSelect, "Heat", "", new Vector2(0.5f, 0f), new Vector2(510, 118), new Vector2(440, 50), NOUIKit.AccentGold, ToggleHeat, 20);
            heatLabel = heatButton.GetComponentInChildren<TextMeshProUGUI>();
            heatHint = NOUIKit.Text(classSelect, "HeatHint", "", 16, new Color(1f, 0.7f, 0.45f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 334), new Vector2(1500, 26));
            heatHint.enableAutoSizing = true;
            heatHint.fontSizeMin = 11f;
            heatHint.fontSizeMax = 16f;
            // unlock rules sit with the mode / stage / threat buttons they explain
            unlockHint = NOUIKit.Text(classSelect, "UnlockHint", "", 14, NOUIKit.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 160), new Vector2(1500, 22));
            RefreshModeLabel();
            NOUIKit.Button(classSelect, "Back", "뒤로", new Vector2(0.5f, 0f), new Vector2(0, 56), new Vector2(240, 46), Dim, () =>
            {
                classSelect.gameObject.SetActive(false);
                title.gameObject.SetActive(true);
            }, 26);
        }

        // ---------------------------------------------------------------- live 3D class portraits
        public static readonly RenderTexture[] ClassPreviewRT = new RenderTexture[5];
        readonly List<Camera> classPreviewCams = new List<Camera>();
        readonly List<Transform> classPreviewModels = new List<Transform>();

        void BuildClassPreviews()
        {
            var cfg = NOConfig.Instance;
            if (cfg.teammateModels == null || cfg.teammateController == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            for (int k = 0; k < NOClasses.All.Count && k < ClassPreviewRT.Length && k < cfg.teammateModels.Length; k++)
            {
                if (cfg.teammateModels[k] == null) continue;
                var def = NOClasses.Get((PlayerClass)k);
                Vector3 pos = new Vector3(2600f + k * 40f, -400f, 0f);
                var m = NOClasses.SpawnBody((PlayerClass)k, pos);
                if (m == null) continue;
                m.name = "Class Preview " + k;
                classPreviewModels.Add(m.transform);
                // plinth
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(disc.GetComponent<Collider>());
                disc.transform.position = pos + Vector3.down * 0.04f;
                disc.transform.localScale = new Vector3(1.6f, 0.04f, 1.6f);
                disc.GetComponent<Renderer>().sharedMaterial = NOMaterials.Lit(new Color(0.04f, 0.045f, 0.06f), 0.7f, 0.8f);
                var ringRoot = new GameObject("Preview Ring").transform;
                ringRoot.position = pos + Vector3.up * 0.005f;
                NOMaterials.Ring(ringRoot, Vector3.zero, 0.82f, 0.03f, NOMaterials.Emissive(NOUIKit.Tame(def.color, 0.8f), 2.2f), 40, 0.8f);
                // key + rim light in the class colour
                var key = new GameObject("Preview Key").AddComponent<Light>();
                key.type = LightType.Spot;
                key.spotAngle = 50f;
                key.range = 9f;
                key.intensity = 3.4f;
                key.renderMode = LightRenderMode.ForcePixel;   // the city's lights would otherwise push these to vertex lighting
                key.color = new Color(1f, 0.93f, 0.85f);
                key.transform.position = pos + new Vector3(1.6f, 3.2f, -2.4f);
                key.transform.LookAt(pos + Vector3.up * 1f);
                var rim = new GameObject("Preview Rim").AddComponent<Light>();
                rim.type = LightType.Spot;
                rim.spotAngle = 60f;
                rim.range = 9f;
                rim.intensity = 6f;
                rim.renderMode = LightRenderMode.ForcePixel;
                rim.color = NOUIKit.Tame(def.color, 0.9f);
                rim.transform.position = pos + new Vector3(-1.4f, 2.2f, 2.2f);
                rim.transform.LookAt(pos + Vector3.up * 1.1f);
                var fill = new GameObject("Preview Fill").AddComponent<Light>();
                fill.type = LightType.Point;
                fill.range = 6f;
                fill.intensity = 2.2f;
                fill.renderMode = LightRenderMode.ForcePixel;
                fill.color = new Color(0.55f, 0.65f, 0.9f);
                fill.transform.position = pos + new Vector3(-1.8f, 1.2f, -1.6f);
                // rendered small and point-sampled so the operatives read as pixel sprites like the world
                var rt = new RenderTexture(118, 150, 24, RenderTextureFormat.ARGB32) { name = "Class Preview " + k, antiAliasing = 1, filterMode = FilterMode.Point };
                rt.Create();
                ClassPreviewRT[k] = rt;
                var camGo = new GameObject("Class Preview Cam " + k);
                // framed head to plinth: the operative fills the taller portrait
                camGo.transform.position = pos + new Vector3(0.8f, 1.3f, -3.7f);
                camGo.transform.LookAt(pos + Vector3.up * 0.95f);
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.fieldOfView = 30f;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 12f;
                cam.targetTexture = rt;
                cam.enabled = false;
                classPreviewCams.Add(cam);
            }
        }

        void UpdateClassPreviews()
        {
            bool on = ClassSelectOpen;
            for (int i = 0; i < classPreviewCams.Count; i++) if (classPreviewCams[i].enabled != on) classPreviewCams[i].enabled = on;
            if (!on) return;
            float t = NOTime.Now;
            for (int i = 0; i < classPreviewModels.Count; i++)
                classPreviewModels[i].rotation = Quaternion.Euler(0f, 200f + Mathf.Sin(t * 0.5f + i) * 28f, 0f);
        }

        Button modeButton;
        TextMeshProUGUI modeLabel;

        void ToggleMode()
        {
            var g = NOGame.Instance;
            g.Mode = g.Mode == GameMode.Campaign ? GameMode.Endless : GameMode.Campaign;
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiClick, 0.6f);
            RefreshModeLabel();
        }

        TextMeshProUGUI heatLabel;

        TextMeshProUGUI heatHint, unlockHint, stageLabel;

        void ToggleStage()
        {
            NOStages.Selected = (NOStages.Selected + 1) % (NOStages.Unlocked + 1);
            NOAudio.Instance.PlayUIPitched(NOConfig.Instance.uiClick, 0.7f, 0.95f + NOStages.Selected * 0.12f);
            RefreshModeLabel();
        }

        void ToggleHeat()
        {
            NOGame.Heat = (NOGame.Heat + 1) % (NOGame.HeatUnlocked + 1);
            NOAudio.Instance.PlayUIPitched(NOConfig.Instance.uiClick, 0.7f, 0.9f + NOGame.Heat * 0.15f);
            RefreshModeLabel();
        }

        void RefreshModeLabel()
        {
            if (stageLabel != null)
            {
                var st = NOStages.Current;
                stageLabel.text = $"스테이지 {NOStages.Selected + 1}/{NOStages.Unlocked + 1}: <color=#{ColorUtility.ToHtmlStringRGB(st.accent)}>{st.name}</color>   [S]";
            }
            if (heatLabel != null)
            {
                int h = NOGame.Heat;
                heatLabel.text = $"위협 {h + 1}/{NOGame.HeatUnlocked + 1}: <color=#{ColorUtility.ToHtmlStringRGB(NOGame.HeatColors[h])}>{NOGame.HeatNames[h]}</color>" + (h > 0 ? $"  <size=75%>샤드 ×{NOGame.HeatReward:0.00}</size>" : "") + "   [H]";
                if (heatHint != null)
                {
                    var st = NOStages.Current;
                    string mut = NOGame.HeatMutators[h];
                    string next = NOGame.HeatUnlocked < NOGame.MaxHeat ? $"<color=#8FA6BF>'{NOGame.HeatNames[NOGame.HeatUnlocked]}' 위협으로 캠페인 클리어 시 다음 위협 해금</color>" : "";
                    string nextStage = NOStages.Unlocked < NOStages.Count - 1 ? "<color=#8FA6BF>이 스테이지를 클리어하면 다음 스테이지 해금</color>" : "";
                    heatHint.text = $"<color=#{ColorUtility.ToHtmlStringRGB(st.accent)}>{st.blurb}</color>" + (mut.Length > 0 ? $"   ·   {mut}" : "");
                    unlockHint.text = next + (next.Length > 0 && nextStage.Length > 0 ? "   ·   " : "") + nextStage;
                }
            }
            if (modeLabel == null) return;
            modeLabel.text = NOGame.Instance.Mode == GameMode.Campaign
                ? "모드: 캠페인 (7 웨이브)   [M] 변경"
                : $"모드: 무한 스테이지 · 최고 WAVE {NOGame.BestEndlessWave:00}   [M] 변경";
        }

        // ---------------------------------------------------------------- co-op lobby (LAN / direct IP now, Steam lobby later)
        RectTransform coop;
        TMP_InputField coopAddress;
        TextMeshProUGUI coopStatus;

        void BuildCoop()
        {
            coop = Screen("Coop", true);
            var panel = NOUIKit.Rect(coop, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 560));
            NOUIKit.Frame(panel, Green, 0.9f);
            NOUIKit.Text(panel, "T", "협동 플레이  (최대 4인)", 40, Green, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(760, 56)).fontStyle = FontStyles.Bold;
            NOUIKit.Text(panel, "H", "호스트가 방을 열면 친구가 IP로 참가합니다.\n웨이브·코어·크레딧·EXP는 팀 전원이 공유합니다  (Steam 초대는 출시 버전)", 18, Dim, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -100), new Vector2(760, 60)).textWrappingMode = TextWrappingModes.Normal;
            NOUIKit.Button(panel, "Host", "방 만들기", new Vector2(0.5f, 1f), new Vector2(0, -210), new Vector2(520, 64), Green, () => StartCoop(Net.NetRole.Host), 28);
            NOUIKit.Text(panel, "IPL", "호스트 주소", 20, Dim, TextAlignmentOptions.Left, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-130, -290), new Vector2(260, 30));
            var box = NOUIKit.Panel(panel, "Address", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-40, -330), new Vector2(440, 54), new Color(0.02f, 0.04f, 0.06f, 0.95f));
            NOUIKit.Outline(box.gameObject, new Color(Green.r, Green.g, Green.b, 0.7f), 2f);
            var area = NOUIKit.Stretch(box.transform, "Text Area");
            area.offsetMin = new Vector2(14, 6);
            area.offsetMax = new Vector2(-14, -6);
            area.gameObject.AddComponent<RectMask2D>();
            var txt = NOUIKit.Text(area, "Text", "", 26, Color.white, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 40));
            coopAddress = box.gameObject.AddComponent<TMP_InputField>();
            coopAddress.textViewport = area;
            coopAddress.textComponent = txt;
            coopAddress.text = PlayerPrefs.GetString("no.lastjoin", "127.0.0.1");
            NOUIKit.Button(panel, "Join", "참가", new Vector2(0.5f, 1f), new Vector2(260, -330), new Vector2(160, 54), Cyan, () => StartCoop(Net.NetRole.Client), 26);
            coopStatus = NOUIKit.Text(panel, "Status", "", 18, Amber, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -420), new Vector2(760, 80));
            coopStatus.textWrappingMode = TextWrappingModes.Normal;
            NOUIKit.Button(panel, "Back", "뒤로", new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(260, 54), Dim, () =>
            {
                coop.gameObject.SetActive(false);
                title.gameObject.SetActive(true);
            }, 24);
        }

        public void ShowCoop()
        {
            if (coopStatus != null) coopStatus.text = "방장이 되면 친구에게 알려줄 내 주소:  " + Net.NONetSession.LocalAddresses().Replace("\n", "   ");
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiClick, 0.6f);
            title.gameObject.SetActive(false);
            coop.gameObject.SetActive(true);
        }

        void StartCoop(Net.NetRole role)
        {
            string addr = coopAddress != null ? coopAddress.text.Trim() : "127.0.0.1";
            if (role == Net.NetRole.Client) PlayerPrefs.SetString("no.lastjoin", addr);
            NOGame.Instance.PendingNet = role;
            NOGame.Instance.PendingAddress = addr;
            // the host opens the room right away so friends can connect while everyone picks a class
            if (role == Net.NetRole.Host && !Net.NONetSession.Online)
                Net.NONetSession.Create(role).Begin("0.0.0.0", Net.NONetSession.DefaultPort);
            coop.gameObject.SetActive(false);
            title.gameObject.SetActive(false);
            classSelect.gameObject.SetActive(true);
            Toast(role == Net.NetRole.Host ? "방 열림! 친구가 참가하면 위에 표시됩니다 · 직업을 고르면 출격" : $"{addr} 에 참가: 직업을 고르면 접속합니다", Green);
        }

        // autotest: return to the title from the lobby / class screens
        public void DebugCloseMenus()
        {
            coop.gameObject.SetActive(false);
            classSelect.gameObject.SetActive(false);
            title.gameObject.SetActive(true);
        }

        public void ShowClassSelect()
        {
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiClick, 0.6f);
            title.gameObject.SetActive(false);
            classSelect.gameObject.SetActive(true);
        }

        // autotest: deploy from the operative select the way a click does
        public void DebugPickClass(PlayerClass c) => PickClass(c);

        void PickClass(PlayerClass c)
        {
            if (!ClassSelectOpen) return;
            if (!NOQuests.ClassUnlocked(c))
            {
                var q = NOQuests.UnlockQuestOf("class:" + c);
                Toast($"잠긴 요원 — 퀘스트 '{q?.title}' 완료 시 해금", new Color(1f, 0.55f, 0.35f));
                NOAudio.Instance.PlayUIPitched(NOConfig.Instance.uiClick, 0.6f, 0.6f);
                return;
            }
            classSelect.gameObject.SetActive(false);
            title.gameObject.SetActive(true);
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiBuy, 0.8f);
            NOGame.Instance.SelectedClass = c;
            NOGame.Instance.StartGame();
        }

        // engineer discount etc: kit cards read the class-adjusted price
        public void RefreshKitPrices()
        {
            for (int k = 0; k < 3 && k < shopItems.Count; k++) shopItems[k].price = NOGame.Instance.KitPrice(k);
        }

        // ---------------------------------------------------------------- static 3D item icons for the shop
        public static readonly RenderTexture[] ItemIcons = new RenderTexture[6];
        static readonly Color[] ItemAccents = { NOMaterials.Cyan, NOMaterials.Amber, new Color(0.3f, 1f, 0.5f), NOMaterials.Cyan, NOMaterials.Amber, NOMaterials.Magenta };

        void BuildItemIcons()
        {
            var cfg = NOConfig.Instance;
            var dark = NOMaterials.Lit(NOMaterials.Gunmetal, 0.8f, 0.6f);
            var steel = NOMaterials.Lit(NOMaterials.DarkSteel, 0.9f, 0.7f);
            var brass = NOMaterials.Lit(NOMaterials.Brass, 0.95f, 0.7f);
            for (int k = 0; k < ItemIcons.Length; k++)
            {
                Vector3 pos = new Vector3(2000f + (k + 3) * 60f, -400f, 0f);
                var root = new GameObject("Item Icon " + k).transform;
                root.position = pos;
                Color acc = ItemAccents[k];
                var glow = NOMaterials.Emissive(acc, 2.2f);
                bool gun = false;
                switch (k)
                {
                    case 0: // ammo crate with rounds on top
                        NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.22f, 0f), new Vector3(0.9f, 0.44f, 0.55f), dark);
                        NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.3f, -0.28f), new Vector3(0.7f, 0.08f, 0.02f), glow);
                        NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.45f, 0f), new Vector3(0.92f, 0.04f, 0.57f), steel);
                        for (int i = 0; i < 5; i++)
                        {
                            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(-0.3f + i * 0.15f, 0.62f, 0.05f), new Vector3(0.07f, 0.13f, 0.07f), brass);
                            NOMaterials.Part(PrimitiveType.Sphere, root, new Vector3(-0.3f + i * 0.15f, 0.76f, 0.05f), Vector3.one * 0.07f, NOMaterials.Lit(NOMaterials.Copper, 0.9f, 0.6f));
                        }
                        break;
                    case 1: // two steam grenades
                        for (int i = 0; i < 2; i++)
                        {
                            Vector3 c = new Vector3(-0.22f + i * 0.44f, 0.26f, i * 0.1f);
                            NOMaterials.Part(PrimitiveType.Sphere, root, c, new Vector3(0.36f, 0.42f, 0.36f), dark);
                            NOMaterials.Part(PrimitiveType.Cylinder, root, c, new Vector3(0.38f, 0.03f, 0.38f), glow);
                            NOMaterials.Part(PrimitiveType.Cylinder, root, c + Vector3.up * 0.24f, new Vector3(0.12f, 0.05f, 0.12f), brass);
                            NOMaterials.Part(PrimitiveType.Cube, root, c + new Vector3(0.08f, 0.24f, 0f), new Vector3(0.14f, 0.03f, 0.05f), steel, new Vector3(0f, 0f, -25f));
                        }
                        break;
                    case 2: // nano medkit
                        NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.25f, 0f), new Vector3(0.8f, 0.5f, 0.35f), NOMaterials.Lit(new Color(0.75f, 0.78f, 0.8f), 0.3f, 0.6f));
                        NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.25f, -0.18f), new Vector3(0.36f, 0.11f, 0.02f), glow);
                        NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.25f, -0.18f), new Vector3(0.11f, 0.36f, 0.02f), glow);
                        NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.53f, 0f), new Vector3(0.3f, 0.06f, 0.08f), dark);
                        break;
                    case 3: // mini arc core
                        NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.08f, 0f), new Vector3(0.6f, 0.08f, 0.6f), dark);
                        NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.45f, 0f), new Vector3(0.28f, 0.3f, 0.28f), glow);
                        NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.82f, 0f), new Vector3(0.5f, 0.06f, 0.5f), brass);
                        for (int i = 0; i < 4; i++)
                        {
                            float a = i * Mathf.PI * 0.5f + 0.4f;
                            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(Mathf.Cos(a) * 0.22f, 0.45f, Mathf.Sin(a) * 0.22f), new Vector3(0.04f, 0.7f, 0.04f), steel);
                        }
                        NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0.28f, 0.5f, -0.1f), new Vector3(0.06f, 0.2f, 0.06f), NOMaterials.Emissive(new Color(0.3f, 1f, 0.5f), 3f), new Vector3(0f, 0f, 20f));
                        break;
                    default: // shotgun / railgun from the real weapon models
                        gun = true;
                        var model = k == 4 ? cfg.shotgunModel : cfg.railModel;
                        var go = NOViewmodels.FromModel(root, model, k == 4 ? 0.55f : 0.8f, k == 4 ? NOMaterials.Amber : NOMaterials.Magenta, k == 4 ? NOMaterials.Red : NOMaterials.Cyan, out _, out _);
                        if (go == null) go = k == 4 ? NOViewmodels.BuildShotgun(root, out _) : NOViewmodels.BuildRailgun(root, out _);
                        go.transform.localPosition = Vector3.zero;
                        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
                        break;
                }
                // frame the camera on the rendered bounds
                var rs = root.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(floor.GetComponent<Collider>());
                floor.transform.position = new Vector3(b.center.x, b.min.y - 0.02f, b.center.z);
                floor.transform.localScale = new Vector3(b.extents.magnitude * 3f, 0.01f, b.extents.magnitude * 3f);
                floor.GetComponent<Renderer>().sharedMaterial = NOMaterials.Lit(new Color(0.05f, 0.06f, 0.08f), 0.6f, 0.7f);
                Vector3 dir = gun ? new Vector3(1f, 0.45f, -0.35f).normalized : new Vector3(0.9f, 0.75f, -1.2f).normalized;
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad) * 1.05f;
                var camGo = new GameObject("Item Icon Cam " + k);
                camGo.transform.position = b.center + dir * dist;
                camGo.transform.LookAt(b.center);
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 1f);
                cam.fieldOfView = 32f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = dist * 3f;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                var rt = new RenderTexture(144, 144, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "Item Icon " + k };
                cam.targetTexture = rt;
                ItemIcons[k] = rt;
                var key = new GameObject("Key").AddComponent<Light>();
                key.transform.position = b.center + new Vector3(-1f, 2f, -1.6f) * Mathf.Max(0.6f, dist * 0.5f);
                key.type = LightType.Point;
                key.range = dist * 4f;
                key.intensity = 2f;
                var rim = new GameObject("Rim").AddComponent<Light>();
                rim.transform.position = b.center + new Vector3(1f, 1.2f, 1.6f) * Mathf.Max(0.6f, dist * 0.5f);
                rim.type = LightType.Point;
                rim.range = dist * 4f;
                rim.intensity = 2.4f;
                rim.color = acc;
                // static icons: render a few frames, then stop the camera
                StartCoroutine(StopIconCam(cam));
            }
        }

        System.Collections.IEnumerator StopIconCam(Camera cam)
        {
            for (int i = 0; i < 3; i++) yield return null;
            cam.enabled = false;
        }

        Canvas canvas;
        RectTransform root, hud, title, pause, settings, shop, perks, result, death;

        void Awake()
        {
            Instance = this;
            BuildTurretPreviews();
            BuildItemIcons();
            BuildCanvas();
            BuildHud();
            BuildTitle();
            BuildPause();
            BuildSettings();
            BuildShop();
            BuildPerks();
            BuildClassSelect();
            BuildResult();
            BuildDeath();
            BuildBriefing();
            ShowHud(false);
        }

        void BuildCanvas()
        {
            var go = new GameObject("NightOwl UI");
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            root = (RectTransform)go.transform;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
        }

        public RectTransform Root => root;

        RectTransform Screen(string name, bool dim)
        {
            var rt = NOUIKit.Stretch(root, name);
            if (dim)
            {
                var bg = rt.gameObject.AddComponent<Image>();
                bg.sprite = NOUIKit.White;
                bg.color = new Color(0.005f, 0.01f, 0.02f, 0.72f);
                bg.raycastTarget = true;
            }
            rt.gameObject.SetActive(false);
            return rt;
        }

        // ================================================================= TITLE

        TextMeshProUGUI titleLogo, titleGlitch;
        RectTransform howTo;

        RectTransform credits;

        const string CreditsText =
            "<color=#33F2FF>NIGHT OWL</color> - 섹터 7 언더그리드 서바이벌\n\n" +
            "<color=#FFB333>음악</color>\n" +
            "'Victory Party' - Of Far Different Nature (CC-BY 4.0)\n  opengameart.org/users/of-far-different-nature\n" +
            "메뉴/전투 트랙 - OpenGameArt.org 기여자 (CC0)\n\n" +
            "<color=#FFB333>효과음</color>\n" +
            "Kenney.nl Sci-fi / Interface / Impact / Digital Audio (CC0)\n" +
            "'Chaingun, pistol, rifle, shotgun shots' - Michel Baradari (CC-BY 3.0)\n  opengameart.org/content/chaingun-pistol-rifle-shotgun-shots\n" +
            "Creature / zombie / sci-fi packs - OpenGameArt.org (CC0)\n\n" +
            "<color=#FFB333>그래픽</color>\n" +
            "Quaternius Modular Sci-Fi MegaKit / Ultimate Modular Characters / Animated Zombie /\n  Downtown City MegaKit / Sci-Fi Guns / Monsters & Robots via poly.pizza (CC0)\n" +
            "Kenney Blaster / Space Station / Modular Space / Space Kit (CC0)\n" +
            "Operatives - VRoid Studio sample avatars, VRoid project / pixiv (CC0)\n" +
            "Operative motion - Unity Standard Assets Characters, Copyright Unity Technologies\n  (Unity Companion License) / Quaternius Universal Animation Library (CC0)\n" +
            "Icons - Lorc, Delapouite, Sbed, Carl Olsen, Skoll, Zeromancer,\n  Caro Asercion, Willdabeast, John Colburn - game-icons.net (CC-BY 3.0)\n" +
            "ambientCG PBR textures (CC0)\n\n" +
            "<color=#FFB333>폰트</color>\n" +
            "Galmuri - quiple (OFL) / Silkscreen, Orbitron, Rajdhani (OFL)\n\n" +
            "<color=#8FA6BF>전체 목록: 게임 폴더의 CREDITS.txt</color>";

        CanvasGroup titleGroup;
        RectTransform boot;
        TextMeshProUGUI bootText;
        bool booted;

        void BuildTitle()
        {
            title = Screen("Title", false);
            titleGroup = title.gameObject.AddComponent<CanvasGroup>();
            // no painted key art: the title camera's live orbit of the city shows through on the right
            var shade = NOUIKit.Stretch(title, "Shade").gameObject.AddComponent<Image>();
            shade.sprite = NOUIKit.HorizontalGradient;
            shade.color = new Color(0.008f, 0.01f, 0.022f, 0.97f);
            shade.raycastTarget = false;
            var shadeRt = shade.rectTransform;
            shadeRt.anchorMax = new Vector2(0.62f, 1f);

            // logo as on the poster: yellow type with a pink and a cyan copy slipped out from under it
            var titlePink = NOUIKit.Text(title, "Logo Pink", "NIGHT OWL", 132, HudRed, TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(129, 236), new Vector2(1100, 170));
            titlePink.characterSpacing = 10f;
            titleGlitch = NOUIKit.Text(title, "Logo Glitch", "NIGHT OWL", 132, HudCyan, TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(115, 247), new Vector2(1100, 170));
            titleGlitch.characterSpacing = 10f;
            titleLogo = NOUIKit.Text(title, "Logo", "NIGHT OWL", 132, HudYellow, TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(122, 242), new Vector2(1100, 170));
            titleLogo.characterSpacing = 10f;
            var sub = NOUIKit.Text(title, "Sub", "섹터 7   ·   언더그리드 서바이벌", 22, NOUIKit.AccentIce, TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(130, 142), new Vector2(1000, 32));
            sub.characterSpacing = 12f;
            NOUIKit.Text(title, "Tagline", "밤의 도시가 무너진다. 등을 맡길 동료와 함께, 끝까지 살아남아라.", 19, NOUIKit.Muted, TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(130, 108), new Vector2(1000, 30));
            NOUIKit.Panel(title, "Rule", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(130, 80), new Vector2(420, 1), NOUIKit.Hair);
            NOUIKit.Panel(title, "Rule Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(130, 80), new Vector2(56, 2), NOUIKit.AccentIce);

            // menu: one neutral style, the primary action slightly larger
            float y = 0f, bx = 130 + 190;
            var bs = new Vector2(380, 54);
            NOUIKit.Button(title, "Start", "출격", new Vector2(0f, 0.5f), new Vector2(bx, y), new Vector2(380, 62), NOUIKit.AccentGold, () => ShowClassSelect(), 30);
            NOUIKit.Button(title, "Coop", "협동", new Vector2(0f, 0.5f), new Vector2(bx, y - 74), bs, NOUIKit.AccentIce, () => ShowCoop(), 26);
            labButtonLabel = NOUIKit.Button(title, "Lab", "연구소", new Vector2(0f, 0.5f), new Vector2(bx, y - 138), bs, NOUIKit.AccentGold, () => ToggleLab(), 26).GetComponentInChildren<TextMeshProUGUI>();
            NOUIKit.Button(title, "HowTo", "브리핑", new Vector2(0f, 0.5f), new Vector2(bx, y - 202), bs, NOUIKit.AccentIce, () => { if (lab != null) lab.gameObject.SetActive(false); howTo.gameObject.SetActive(!howTo.gameObject.activeSelf); }, 26);
            NOUIKit.Button(title, "Settings", "설정", new Vector2(0f, 0.5f), new Vector2(bx, y - 266), bs, NOUIKit.AccentIce, () => OpenSettings(title), 26);
            NOUIKit.Button(title, "Credits", "크레딧", new Vector2(0f, 0.5f), new Vector2(bx, y - 330), bs, NOUIKit.AccentIce, () => { howTo.gameObject.SetActive(false); if (lab != null) lab.gameObject.SetActive(false); credits.gameObject.SetActive(!credits.gameObject.activeSelf); }, 26);
            NOUIKit.Button(title, "Quit", "종료", new Vector2(0f, 0.5f), new Vector2(bx, y - 394), bs, Red, () => NOGame.Instance.Quit(), 26);
            BuildLab(title);
            BuildCoop();
            credits = NOUIKit.Rect(title, "Credits Panel", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-90, -40), new Vector2(700, 760));
            NOUIKit.Frame(credits, Cyan, 0.88f);
            NOUIKit.Text(credits, "T", "크레딧", 36, Cyan, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36, -30), new Vector2(600, 50));
            var ct = NOUIKit.Text(credits, "B", CreditsText, 18, new Color(0.85f, 0.92f, 1f), TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36, -90), new Vector2(630, 650));
            ct.textWrappingMode = TextWrappingModes.Normal;
            ct.lineSpacing = 6f;
            ct.enableAutoSizing = true;   // the list grows with every credited asset: shrink rather than overflow the frame
            ct.fontSizeMin = 12f;
            ct.fontSizeMax = 18f;
            credits.gameObject.SetActive(false);

            var footer = NOUIKit.Text(title, "Footer", $"v{Application.version}   ·   최대 4인 협동   ·   캠페인 / 무한   ·   연구소 · 퀘스트", 15, new Color(NOUIKit.Muted.r, NOUIKit.Muted.g, NOUIKit.Muted.b, 0.8f), TextAlignmentOptions.Left,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(130, 40), new Vector2(1200, 30));
            footer.characterSpacing = 6f;
            if (NOCrashLog.PreviousSessionHadErrors)
                NOUIKit.Text(title, "ErrorHint", "지난 실행에서 오류가 기록되었습니다  ·  설정 › 오류 로그 폴더의 errors.txt 를 보내주시면 수정에 큰 도움이 됩니다", 15, new Color(1f, 0.62f, 0.3f, 0.9f), TextAlignmentOptions.Left,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(130, 70), new Vector2(1400, 30));

            howTo = NOUIKit.Rect(title, "HowTo Panel", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-90, -40), new Vector2(640, 700));
            NOUIKit.Frame(howTo, Magenta, 0.85f);
            NOUIKit.Text(howTo, "T", "작전 브리핑", 36, Magenta, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36, -30), new Vector2(560, 50));
            var body = NOUIKit.Text(howTo, "B", HowToText, 23, new Color(0.85f, 0.92f, 1f), TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36, -96), new Vector2(570, 590));
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 12f;
            howTo.gameObject.SetActive(false);
        }

        const string HowToText =
            "<color=#33F2FF>목표</color>  분대가 전멸하기 전에 7 웨이브를 버티세요. 좀비는 주변 땅에서 솟아오릅니다.\n" +
            "<color=#33F2FF>WASD</color> 이동   <color=#33F2FF>Shift</color> 달리기   <color=#33F2FF>Space</color> 점프 (벽 앞에서: 오르기)   <color=#33F2FF>C</color> 슬라이딩 (+Space 슬라이드 점프)\n" +
            "<color=#33F2FF>좌클릭</color> 사격   <color=#33F2FF>우클릭</color> 조준   <color=#33F2FF>F</color> 무기 스킬   <color=#33F2FF>Q</color> 직업 스킬   <color=#33F2FF>R</color> 재장전\n" +
            "<color=#33F2FF>G</color> 수류탄 들기 → 좌클릭 투척   <color=#33F2FF>X</color> 맨손   <color=#33F2FF>T</color> 레벨업 강화 선택   <color=#33F2FF>V</color> 1인칭 / 3인칭\n" +
            "<color=#44FFCC>처치 보상</color>  크레딧 칩과 EXP 조각이 떨어집니다 — 사라지지 않으니 직접 주우세요!\n" +
            "<color=#FFB333>터렛 (엔지니어 전용)</color>  <color=#FFB333>Z</color> 홀로그램 (다시 누르면 종류 전환) → 바닥을 보고 <color=#FFB333>좌클릭</color>\n" +
            "   <color=#FFB333>E 길게</color> 업그레이드 / 수리   <color=#FFB333>X 길게</color> 판매\n" +
            "<color=#FF5060>제단</color>  鬼 도전 (엘리트 소환 → 황금 상자)   貪 탐욕 (전리품 ×1.6, 적 증가)   자판기·드럼통은 부숴서 전리품, 빨간 통은 폭발\n" +
            "<color=#66FF99>그로기</color>  쓰러진 동료 곁에서 <color=#66FF99>E 길게</color> 눌러 부활 — 전원이 쓰러지면 패배\n" +
            "<color=#FF40CC>Enter</color> 조기 출격 보너스   <color=#FF40CC>Esc</color> 일시정지   <color=#FF40CC>휠 클릭</color> 핑\n" +
            "<color=#8C95A6>게임패드</color>  LS 이동 · RS 시점 · RT 사격 · LT 조준 · A 점프 · B 슬라이드 · X 재장전/상호작용 · Y 무기 스킬 · LB 직업 스킬 · RB 수류탄 · View 강화";

        // autotest: open the lab with a few shards so the screenshot shows live rows
        public void DebugLab() => ToggleLab();

        TextMeshProUGUI labButtonLabel;

        // spendable shards show up right on the menu
        void UpdateLabBadge()
        {
            if (labButtonLabel == null) return;
            int sh = NOMeta.Shards, cheapest = int.MaxValue;
            foreach (var u in NOMeta.All) if (NOMeta.Level(u) < u.max) cheapest = Mathf.Min(cheapest, NOMeta.Cost(u));
            labButtonLabel.text = sh > 0 ? $"연구소   <color={(sh >= cheapest ? "#FFC873" : "#8C95A6")}>◆{sh}</color>" : "연구소";
        }

        public void ShowTitle()
        {
            UpdateLabBadge();
            title.gameObject.SetActive(true);
            titleGroup.alpha = 1f;
            titleGroup.interactable = true;
            NOGame.SetCursor(true);
            if (!booted && !NOGame.AutoTest) StartCoroutine(BootSequence());
            booted = true;
        }

        public void HideTitle()
        {
            titleGroup.interactable = false;
            StartCoroutine(FadeOutTitle());
        }

        IEnumerator FadeOutTitle()
        {
            float t = 0f;
            while (t < 0.9f)
            {
                t += NOTime.Delta;
                titleGroup.alpha = 1f - t / 0.9f;
                yield return null;
            }
            title.gameObject.SetActive(false);
        }

        static readonly string[] BootLines =
        {
            "NIGHT OWL DEFENSE OS  v7.3.1  //  SECTOR 7 UNDERGRID",
            "> mounting steam-arc core ................ <color=#33F2FF>OK</color>",
            "> pressure lines  [######------]  62%  ... <color=#FFB333>STABLE</color>",
            "> blast gates N / E / S / W ................ <color=#FF4040>BREACH RISK</color>",
            "> infected signatures detected ........... <color=#FF4040>214</color>",
            "> turret sockets online ..................... <color=#33F2FF>12</color>",
            "> tactical HUD ready. good hunting, owl.",
        };

        IEnumerator BootSequence()
        {
            boot = NOUIKit.Stretch(root, "Boot");
            var bg = boot.gameObject.AddComponent<Image>();
            bg.sprite = NOUIKit.White;
            bg.color = new Color(0.005f, 0.008f, 0.012f, 1f);
            var group = boot.gameObject.AddComponent<CanvasGroup>();
            bootText = NOUIKit.Text(boot, "Log", "", 26, new Color(0.6f, 0.95f, 0.9f), TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(120, -120), new Vector2(1600, 700));
            bootText.font = Mono;
            bootText.lineSpacing = 20f;
            var sb = new System.Text.StringBuilder();
            bool skip = false;
            foreach (var line in BootLines)
            {
                sb.AppendLine(line);
                bootText.text = sb + (Mathf.Repeat(NOTime.Now * 3f, 1f) > 0.5f ? "_" : "");
                NOAudio.Instance.PlayUI(NOConfig.Instance.uiHover, 0.15f);
                float wait = 0.28f;
                while (wait > 0f && !skip)
                {
                    wait -= NOTime.Delta;
                    if (Input.anyKeyDown) skip = true;
                    yield return null;
                }
            }
            float h = 0.5f;
            while (h > 0f && !skip)
            {
                h -= NOTime.Delta;
                yield return null;
            }
            NOAudio.Instance.PlayUI(NOConfig.Instance.waveStart, 0.5f);
            float t = 0f;
            while (t < 0.7f)
            {
                t += NOTime.Delta;
                group.alpha = 1f - t / 0.7f;
                yield return null;
            }
            Destroy(boot.gameObject);
        }

        // ================================================================= PAUSE / SETTINGS

        RectTransform settingsReturn;

        TextMeshProUGUI pauseStats;

        void BuildPause()
        {
            pause = Screen("Pause", true);
            // framed console behind the menu, with the run so far on one line
            var panel = NOUIKit.Rect(pause, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(640, 620));
            NOUIKit.Frame(panel, Cyan, 0.9f);
            NOUIKit.Text(pause, "T", "일시정지", 96, new Color(0.85f, 1f, 1f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(900, 140)).fontStyle = FontStyles.Bold;
            pauseStats = NOUIKit.Text(pause, "Stats", "", 22, NOUIKit.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(600, 30));
            NOUIKit.Button(pause, "Resume", "계속하기", new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(460, 64), Cyan, () => NOGame.Instance.SetPaused(false));
            NOUIKit.Button(pause, "Settings", "설정", new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(460, 64), Amber, () => OpenSettings(pause));
            NOUIKit.Button(pause, "Restart", "재시작", new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(460, 64), Magenta, () => NOGame.Instance.Restart());
            NOUIKit.Button(pause, "Quit", "게임 종료", new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(460, 64), Red, () => NOGame.Instance.Quit());
        }

        public void ShowPause(bool show)
        {
            var g = NOGame.Instance;
            // the wave banner sits above every screen; left up it printed straight across the PAUSED title
            if (show) HideBanner();
            if (show && g != null)
            {
                int secs = Mathf.FloorToInt(g.playTime);
                pauseStats.text = $"WAVE {Mathf.Max(1, g.WaveIndex + 1):00}  ·  처치 {g.kills:N0}  ·  LV {g.Level}  ·  {secs / 60:00}:{secs % 60:00}";
            }
            pause.gameObject.SetActive(show);
            NOChestRoll.Cover(show);
            if (!show) settings.gameObject.SetActive(false);
        }

        void BuildSettings()
        {
            settings = Screen("Settings", true);
            var panel = NOUIKit.Rect(settings, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1660, 900));
            NOUIKit.Frame(panel, NOUIKit.AccentIce, 0.9f);
            NOUIKit.Text(panel, "T", "설정", 38, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -26), new Vector2(800, 50)).characterSpacing = 8f;
            const float L = -400f, R = 400f;
            NOUIKit.Text(panel, "GH", "그래픽 · 화면", 20, NOUIKit.AccentIce, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(L, 330), new Vector2(760, 30));
            NOUIKit.Text(panel, "PH", "플레이 · 사운드", 20, NOUIKit.AccentIce, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(R, 330), new Vector2(760, 30));
            var res = NOSettings.Resolutions;
            int curRes = NOSettings.ResolutionIndex >= 0 && NOSettings.ResolutionIndex < res.Length ? NOSettings.ResolutionIndex
                : System.Array.FindIndex(res, r => r.width == UnityEngine.Screen.width && r.height == UnityEngine.Screen.height);
            if (curRes < 0) curRes = res.Length - 1;
            float y = 270f;
            NOUIKit.Slider(panel, "화면 모드", new Vector2(L, y), 0f, 2f, NOSettings.ScreenMode, v => { NOSettings.ScreenMode = Mathf.RoundToInt(v); NOSettings.ApplyDisplay(true); },
                v => NOSettings.ScreenModeNames[Mathf.RoundToInt(v)]).wholeNumbers = true;
            y -= 66f;
            NOUIKit.Slider(panel, "해상도", new Vector2(L, y), 0f, res.Length - 1, curRes, v => { NOSettings.ResolutionIndex = Mathf.RoundToInt(v); NOSettings.ApplyDisplay(true); },
                v => { var r = res[Mathf.Clamp(Mathf.RoundToInt(v), 0, res.Length - 1)]; return r.width + "x" + r.height; }).wholeNumbers = true;
            y -= 66f;
            NOUIKit.Slider(panel, "그래픽 품질 *", new Vector2(L, y), 0f, 3f, NOSettings.Quality, v =>
            {
                int q = Mathf.RoundToInt(v);
                if (q != NOSettings.Quality) NOSettings.WorldFx = q >= 2;   // the preset also decides the screen-space extras
                NOSettings.Quality = q;
                NOSettings.ApplyQuality();
            }, v => NOSettings.QualityNames[Mathf.RoundToInt(v)]).wholeNumbers = true;
            y -= 66f;
            NOUIKit.Slider(panel, "프레임 제한", new Vector2(L, y), 0f, NOSettings.FpsCaps.Length - 1, NOSettings.FpsCap, v => { NOSettings.FpsCap = Mathf.RoundToInt(v); NOSettings.ApplyDisplay(false); },
                v => { int c = NOSettings.FpsCaps[Mathf.RoundToInt(v)]; return c < 0 ? "무제한" : c.ToString(); }).wholeNumbers = true;
            y -= 66f;
            NOUIKit.Slider(panel, "수직 동기화", new Vector2(L, y), 0f, 1f, NOSettings.VSync ? 1f : 0f, v => { NOSettings.VSync = v > 0.5f; NOSettings.ApplyDisplay(false); },
                v => v > 0.5f ? "켬" : "끔").wholeNumbers = true;
            y -= 66f;
            NOUIKit.Slider(panel, "반사 · AO · 안개", new Vector2(L, y), 0f, 1f, NOSettings.WorldFx ? 1f : 0f, v => NOSettings.WorldFx = v > 0.5f,
                v => v > 0.5f ? "켬" : "끔").wholeNumbers = true;
            y -= 66f;
            NOUIKit.Slider(panel, "픽셀 해상도", new Vector2(L, y), 0f, 4f, NOSettings.PixelLevel, v => { NOSettings.PixelLevel = Mathf.RoundToInt(v); NOSettings.ApplyPixel(); },
                v => { int i = Mathf.RoundToInt(v); return i == 0 ? "끔" : new[] { "", "270p", "360p", "450p", "540p" }[i]; }).wholeNumbers = true;
            y -= 66f;
            NOUIKit.Slider(panel, "시야각 (FOV)", new Vector2(L, y), 60f, 110f, NOSettings.Fov, v => NOSettings.Fov = v, v => Mathf.RoundToInt(v).ToString());
            y -= 66f;
            NOUIKit.Slider(panel, "색약 보정", new Vector2(L, y), 0f, 3f, NOSettings.ColorAssist, v => NOSettings.ColorAssist = Mathf.RoundToInt(v),
                v => NOSettings.ColorAssistNames[Mathf.RoundToInt(v)]).wholeNumbers = true;

            y = 270f;
            NOUIKit.Slider(panel, "마우스 감도", new Vector2(R, y), 0.2f, 6f, NOSettings.Sensitivity, v => NOSettings.Sensitivity = v, v => v.ToString("F1"));
            y -= 66f;
            NOUIKit.Slider(panel, "Y축 반전", new Vector2(R, y), 0f, 1f, NOSettings.InvertY ? 1f : 0f, v => NOSettings.InvertY = v > 0.5f, v => v > 0.5f ? "켬" : "끔").wholeNumbers = true;
            y -= 66f;
            NOUIKit.Slider(panel, "화면 흔들림", new Vector2(R, y), 0f, 1f, NOSettings.Shake, v => NOSettings.Shake = v, v => Mathf.RoundToInt(v * 100) + "%");
            y -= 66f;
            NOUIKit.Slider(panel, "속도선 효과", new Vector2(R, y), 0f, 1f, NOSettings.SpeedLines, v => NOSettings.SpeedLines = v, v => Mathf.RoundToInt(v * 100) + "%");
            y -= 66f;
            NOUIKit.Slider(panel, "피해 숫자", new Vector2(R, y), 0f, 1f, NOSettings.DamageNumbers ? 1f : 0f, v => NOSettings.DamageNumbers = v > 0.5f, v => v > 0.5f ? "표시" : "숨김").wholeNumbers = true;
            y -= 66f;
            NOUIKit.Slider(panel, "전체 음량", new Vector2(R, y), 0f, 1f, NOSettings.MasterVolume, v => { NOSettings.MasterVolume = v; AudioListener.volume = v; }, v => Mathf.RoundToInt(v * 100) + "%");
            y -= 66f;
            NOUIKit.Slider(panel, "음악 음량", new Vector2(R, y), 0f, 1f, NOSettings.MusicVolume, v => NOSettings.MusicVolume = v, v => Mathf.RoundToInt(v * 100) + "%");
            y -= 66f;
            NOUIKit.Slider(panel, "효과음 음량", new Vector2(R, y), 0f, 1f, NOSettings.SfxVolume, v => NOSettings.SfxVolume = v, v => Mathf.RoundToInt(v * 100) + "%");
            y -= 66f;
            NOUIKit.Slider(panel, "자막 크기", new Vector2(R, y), 0.8f, 1.6f, NOSettings.SubtitleScale, v => NOSettings.SubtitleScale = v, v => Mathf.RoundToInt(v * 100) + "%");

            BuildControlsGuide(panel);
            BuildKeyBinds(panel);
            NOUIKit.Button(panel, "Logs", "오류 로그 폴더", new Vector2(0.5f, 0f), new Vector2(-570, 64), new Vector2(320, 60), Dim, NOCrashLog.OpenFolder, 24);
            NOUIKit.Button(panel, "Controls", "조작 안내", new Vector2(0.5f, 0f), new Vector2(-190, 64), new Vector2(320, 60), Cyan, () =>
            {
                if (keyPanel != null) keyPanel.gameObject.SetActive(false);
                RefreshControlsGuide();
                controlsGuide.gameObject.SetActive(!controlsGuide.gameObject.activeSelf);
                controlsGuide.SetAsLastSibling();
            });
            NOUIKit.Button(panel, "Keys", "키 설정", new Vector2(0.5f, 0f), new Vector2(570, 64), new Vector2(320, 60), NOUIKit.AccentGold, () =>
            {
                controlsGuide.gameObject.SetActive(false);
                ToggleKeyBinds();
            });
            NOUIKit.Button(panel, "Back", "확인", new Vector2(0.5f, 0f), new Vector2(190, 64), new Vector2(320, 60), Amber, () =>
            {
                NOSettings.Save();
                controlsGuide.gameObject.SetActive(false);
                if (keyPanel != null) keyPanel.gameObject.SetActive(false);
                settings.gameObject.SetActive(false);
                if (settingsReturn != null) settingsReturn.gameObject.SetActive(true);
            });
        }

        RectTransform controlsGuide;
        System.Func<string>[] guideKeys;
        readonly List<TextMeshProUGUI> guideKeyTexts = new List<TextMeshProUGUI>();

        void RefreshControlsGuide()
        {
            if (guideKeys == null) return;
            for (int i = 0; i < guideKeyTexts.Count && i < guideKeys.Length; i++) guideKeyTexts[i].text = guideKeys[i]();
        }

        // the full key map in one place (keyboard + gamepad)
        void BuildControlsGuide(RectTransform panel)
        {
            // covers every settings row (the panel is 1660 wide): a narrower sheet let the row labels show at its sides
            controlsGuide = NOUIKit.Rect(panel, "Controls Guide", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1620, 720));
            var bg = controlsGuide.gameObject.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.03f, 0.05f, 0.97f);
            NOUIKit.Frame(controlsGuide, Cyan, 0.9f);
            NOUIKit.Text(controlsGuide, "T", "조작 안내", 30, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(800, 40));
            string L(NOKeys.Action a) => NOKeys.Label(a);
            guideKeys = new System.Func<string>[]
            {
                () => $"{L(NOKeys.Action.Forward)} {L(NOKeys.Action.Left)} {L(NOKeys.Action.Back)} {L(NOKeys.Action.Right)}",
                () => L(NOKeys.Action.Sprint),
                () => L(NOKeys.Action.Jump),
                () => L(NOKeys.Action.Slide) + (NOKeys.Get(NOKeys.Action.Slide) == KeyCode.C ? " / Ctrl" : ""),
                () => "마우스 왼쪽",
                () => "마우스 오른쪽",
                () => L(NOKeys.Action.Reload),
                () => L(NOKeys.Action.WeaponSkill),
                () => L(NOKeys.Action.ClassSkill),
                () => L(NOKeys.Action.Grenade),
                () => L(NOKeys.Action.Interact) + " (길게)",
                () => $"{L(NOKeys.Action.Holster)} (짧게 / 길게)",
                () => L(NOKeys.Action.LevelUp),
                () => L(NOKeys.Action.Reload) + " / Shift+1~3",
                () => L(NOKeys.Action.Stats),
                () => "마우스 휠 클릭",
                () => "Esc",
            };
            string[,] keys =
            {
                { "", "이동", "왼쪽 스틱" },
                { "", "질주", "왼쪽 스틱 누름" },
                { "", "점프 (공중에서 추가 점프 아이템)", "A" },
                { "", "슬라이딩 (중 점프 = 롤 점프)", "B" },
                { "", "사격 / 베기", "RT" },
                { "", "조준 (사무라이: 참격파)", "LT" },
                { "", "재장전", "X" },
                { "", "무기 스킬", "Y" },
                { "", "직업 스킬", "LB" },
                { "", "수류탄 들기 - 왼쪽 클릭 투척", "RB" },
                { "", "상호작용 · 상자 · 상인 · 동료 부활", "X 길게" },
                { "", "맨손 전환 / 포탑 판매", "-" },
                { "", "레벨업 강화 선택 (코옵)", "Back" },
                { "", "강화 카드 리롤 / 제외", "RB" },
                { "", "빌드 · 스탯 패널", "D-pad 위" },
                { "", "핑 표시", "-" },
                { "", "일시정지", "Start" },
            };
            guideKeyTexts.Clear();
            int n = keys.GetLength(0);
            for (int i = 0; i < n; i++)
            {
                int col = i < 9 ? 0 : 1;
                int row = col == 0 ? i : i - 9;
                float x = col == 0 ? -370f : 370f;
                float yy = 230f - row * 54f;
                guideKeyTexts.Add(NOUIKit.Text(controlsGuide, "K", guideKeys[i](), 20, HudYellow, TextAlignmentOptions.Right, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x - 210f, yy), new Vector2(200, 30)));
                NOUIKit.Text(controlsGuide, "D", keys[i, 1], 20, NOUIKit.Ivory, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x + 90f, yy), new Vector2(380, 30));
                NOUIKit.Text(controlsGuide, "P", keys[i, 2], 16, NOUIKit.Muted, TextAlignmentOptions.Right, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x + 330f, yy), new Vector2(120, 30));
            }
            controlsGuide.gameObject.SetActive(false);
        }

        public void DebugControls(bool open)
        {
            if (controlsGuide == null) return;
            controlsGuide.gameObject.SetActive(open);
            controlsGuide.SetAsLastSibling();
        }

        public void DebugSettings(bool open)
        {
            if (open) OpenSettings(pause);
            else { settings.gameObject.SetActive(false); pause.gameObject.SetActive(true); }
        }

        void OpenSettings(RectTransform from)
        {
            settingsReturn = from;
            from.gameObject.SetActive(false);
            settings.gameObject.SetActive(true);
            settings.SetAsLastSibling();
        }

        // ================================================================= SHOP

        class ShopItem
        {
            public string name, desc;
            public string fullLabel = "최대치";
            public Func<string> countLabel;
            public Texture preview;
            public float[] stats;
            public Color accent = Color.white;
            public TextMeshProUGUI countText;
            public int price;
            public Func<bool> available;
            public bool hostSide;
            public Action buy;
            public TextMeshProUGUI priceText;
            public Button button;
            public CanvasGroup group;
            public bool kit;
        }

        readonly List<ShopItem> shopItems = new List<ShopItem>();
        TextMeshProUGUI shopCredits;

        void BuildShop()
        {
            shop = Screen("Shop", true);
            var panel = NOUIKit.Rect(shop, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560, 600));
            NOUIKit.Frame(panel, NOUIKit.AccentIce, 0.9f);
            var shopTitle = NOUIKit.Text(panel, "T", "정비 콘솔", 38, NOUIKit.Ivory, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(46, -30), new Vector2(700, 50));
            shopTitle.characterSpacing = 6f;
            shopCredits = NOUIKit.Text(panel, "Credits", "0 CR", 34, NOUIKit.AccentGold, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-46, -34), new Vector2(400, 50));
            NOUIKit.Text(panel, "Hint", "[B] / [Esc] 닫기   ·   준비 단계에만 이용 가능   ·   터렛 키트는 엔지니어 전용 (Z 로 어디든 설치)", 15, NOUIKit.Muted, TextAlignmentOptions.Left, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(46, 22), new Vector2(1200, 26)).characterSpacing = 2f;

            var w = NOGame.Instance.Player.Weapons;
            var g = NOGame.Instance;
            for (int k = 0; k < 3; k++)
            {
                int kk = k;
                string[] kitDesc = { "빠른 연사 단일 표적", "강한 범위 포격 · 중장갑 대응", "체인 번개 + 감속 · 떼거리 대응" };
                shopItems.Add(new ShopItem
                {
                    name = $"{NOTurretStats.Names[k]} 키트",
                    desc = NOTurretStats.Roles[k] + $"\n[{NOTurretStats.Keys[k]}] 선택 후 바닥에 설치",
                    fullLabel = "엔지니어 전용",
                    price = NOTurretStats.Cost[k],
                    available = () => g.CanBuildTurrets && g.turretKits[kk] < NOGame.MaxKitsPerType,
                    buy = () => g.turretKits[kk]++,
                    countLabel = () => $"보유 {g.turretKits[kk]}  [{NOTurretStats.Keys[kk]}]",
                    preview = TurretIcons[k],
                    accent = NOTurretStats.Colors[k],
                    stats = new[] { NOTurretStats.Dps(k) / 40f, NOTurretStats.Range[k] / 22f, NOTurretStats.MaxHp[k] / 420f },
                });
            }
            shopItems.Add(new ShopItem { name = "탄약 보급 팩", desc = "모든 무기의 예비 탄약을 최대치의 50% 보충", price = 120, available = () => true, buy = () => w.AddAmmoPack(), preview = ItemIcons[0], accent = ItemAccents[0], countLabel = () => $"예비 {w.weapons[w.CurrentIndex].reserve}" });
            shopItems.Add(new ShopItem { name = "수류탄 x2", desc = "고폭 증기 수류탄 2개\n[G] 로 꺼내서 투척", price = 150, available = () => w.Grenades < w.MaxGrenades, buy = () => w.Grenades = Mathf.Min(w.MaxGrenades, w.Grenades + 2), preview = ItemIcons[1], accent = ItemAccents[1], countLabel = () => $"보유 {w.Grenades}/{w.MaxGrenades}" });
            shopItems.Add(new ShopItem { name = "나노 메디킷", desc = "체력을 즉시\n최대치로 회복", fullLabel = "최대", price = 100, available = () => g.Player.Health < g.Player.MaxHealth, buy = () => g.Player.Heal(9999f), preview = ItemIcons[2], accent = ItemAccents[2], countLabel = () => $"HP {Mathf.CeilToInt(g.Player.Health)}/{Mathf.CeilToInt(g.Player.MaxHealth)}" });

            for (int i = 0; i < shopItems.Count; i++)
            {
                var item = shopItems[i];
                int col = i % 3, row = i / 3;
                var card = NOUIKit.Rect(panel, "Item " + i, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((col - 1) * 500, -118 - row * 206), new Vector2(480, 186));
                bool kit = item.preview != null;
                NOUIKit.Frame(card, kit ? item.accent : NOUIKit.AccentIce, 0.8f, false);
                item.kit = i < 3;
                item.group = card.gameObject.AddComponent<CanvasGroup>();
                float ox = 22f;
                if (kit)
                {
                    var pv = NOUIKit.Rect(card, "Preview", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12, -12), new Vector2(150, 150));
                    var raw = pv.gameObject.AddComponent<RawImage>();
                    raw.texture = item.preview;
                    raw.raycastTarget = false;

                    ox = 176f;
                }
                var nameText = NOUIKit.Text(card, "Name", item.name, 28, Color.white, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ox, -12), new Vector2(480, 36));
                nameText.fontStyle = FontStyles.Bold;
                var desc = NOUIKit.Text(card, "Desc", item.desc, item.stats != null ? 15 : 18, item.stats != null ? NOUIKit.Muted : NOUIKit.Ivory, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ox, item.stats != null ? -48 : -52), new Vector2(item.stats != null ? 190 : 290, 60));
                if (item.stats != null)
                {
                    string[] labels = i < 3 ? new[] { "화력", "사거리", "내구도" } : new[] { "화력", "사거리", "연사" };
                    for (int st = 0; st < item.stats.Length; st++)
                    {
                        float y = -102f - st * 16f;
                        NOUIKit.Text(card, "Stat", labels[st], 15, Dim, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ox, y), new Vector2(70, 18));
                        NOUIKit.Panel(card, "StatBack", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ox + 58f, y), new Vector2(60, 2), NOUIKit.Hair);
                        NOUIKit.Panel(card, "StatBar", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ox + 58f, y), new Vector2(60 * Mathf.Clamp01(item.stats[st]), 2), NOUIKit.Tame(item.accent, 0.8f));
                    }
                }
                desc.textWrappingMode = TextWrappingModes.Normal;
                if (item.countLabel != null) item.countText = NOUIKit.Text(card, "Count", "", 15, NOUIKit.AccentIce, TextAlignmentOptions.Left, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(kit ? 176 : 22, 10), new Vector2(300, 26));
                item.priceText = NOUIKit.Text(card, "Price", item.price + " CR", 26, NOUIKit.AccentGold, TextAlignmentOptions.Right, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20, 68), new Vector2(220, 32));
                item.priceText.fontStyle = FontStyles.Bold;
                var captured = item;
                item.button = NOUIKit.Button(card, "Buy", "구매", new Vector2(1f, 0f), new Vector2(-86, 36), new Vector2(136, 42), NOUIKit.AccentGold, () => Buy(captured), 22);
            }
        }

        // ---- co-op: the shared wallet is on the host
        public bool HostApproveBuy(int index, int price)
        {
            if (index < 0 || index >= shopItems.Count) return false;
            var item = shopItems[index];
            if (!NOGame.Instance.TrySpend(Mathf.Max(price, 0))) return false;
            if (item.hostSide) item.buy();   // e.g. core repair happens in the host's world
            return true;
        }

        public void ClientBuyResult(int index, bool ok)
        {
            if (index < 0 || index >= shopItems.Count) return;
            var item = shopItems[index];
            if (!ok)
            {
                Toast("구매 실패 — 크레딧 부족", Red);
                NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.6f);
                return;
            }
            if (!item.hostSide) item.buy();
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiBuy, 0.8f);
            Toast($"구매: {item.name}", Cyan);
        }

        void Buy(ShopItem item)
        {
            var g = NOGame.Instance;
            if (!item.available()) return;
            if (Net.NONetSession.IsClient)
            {
                if (g.Credits < item.price) { Toast("크레딧이 부족합니다", Red); return; }
                Net.NONetSession.Instance.RequestBuy(shopItems.IndexOf(item), item.price);
                return;
            }
            if (!g.TrySpend(item.price)) return;
            item.buy();
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiBuy, 0.8f);
            Toast($"구매: {item.name}", Cyan);
            RefreshShop();
        }

        void RefreshShop()
        {
            var g = NOGame.Instance;
            shopCredits.text = $"{g.Credits:N0} CR";
            // turret kits are the engineer's shelf: every other class sees one row of supplies, centred
            bool kits = g.CanBuildTurrets;
            foreach (var item in shopItems)
            {
                var card = (RectTransform)item.group.transform;
                if (item.kit)
                {
                    if (card.gameObject.activeSelf != kits) card.gameObject.SetActive(kits);
                    if (!kits) continue;
                }
                else card.anchoredPosition = new Vector2(card.anchoredPosition.x, kits ? -324f : -207f);
                bool ok = item.available();
                bool afford = g.Credits >= item.price;
                item.button.interactable = ok && afford;
                item.priceText.color = !ok ? NOUIKit.Muted : afford ? NOUIKit.AccentGold : Red;
                item.priceText.text = ok ? item.price + " CR" : (item.kit ? "최대 보유" : item.fullLabel);
                if (item.countText != null) item.countText.text = item.countLabel();
            }
        }

        public void ToggleShop()
        {
            if (ShopOpen) CloseShop();
            else OpenShop();
        }

        void OpenShop()
        {
            var g = NOGame.Instance;
            if (!g.CanUseShop)
            {
                Toast("상점은 준비 단계에만 열립니다", Red);
                NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.6f);
                return;
            }
            if (g.Paused || PerkOpen) return;
            ShopOpen = true;
            shop.gameObject.SetActive(true);
            NOInput.Blocked = true;
            NOGame.SetCursor(true);
            RefreshShop();
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiClick, 0.6f);
        }

        public void CloseShop()
        {
            ShopOpen = false;
            shop.gameObject.SetActive(false);
            NOInput.Blocked = false;
            NOGame.SetCursor(false);
        }

        // ================================================================= PERKS

        Action<PerkDef> perkCallback;
        List<PerkDef> perkChoices;
        RectTransform perkRow;

        void BuildPerks()
        {
            perks = Screen("Perks", true);
            // the reward moment owns the screen: a deep veil, and rays turning behind the cards in the best card's colour
            perks.GetComponent<Image>().color = new Color(0.03f, 0.025f, 0.08f, 0.8f);
            perkRays = NOUIKit.Panel(perks, "Rays", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(2600, 2600), Color.white);
            perkRays.sprite = NOUIKit.Sunburst;
            perkRays.gameObject.AddComponent<NOSpin>();
            Inked(NOUIKit.Text(perks, "T2", "LEVEL UP", 72, HudYellow, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 84))).characterSpacing = 10f;
            perkSub = Inked(NOUIKit.Text(perks, "S", "[1] [2] [3] 선택   ·   [T] 닫기", 20, HudIvory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -320), new Vector2(1500, 30)));
            perkRow = NOUIKit.Rect(perks, "Row", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1300, 460));
        }

        TextMeshProUGUI perkSub;
        Image perkRays;

        public void ShowPerks(List<PerkDef> choices, Action<PerkDef> onPick, string header)
        {
            var g = NOGame.Instance;
            if (perkSub != null) perkSub.text = $"{header}   ·   [1] [2] [3] 선택   ·   <color=#8CE6FF>[R] 리롤 ×{g.Rerolls}</color>   ·   <color=#FF8080>[Shift+숫자] 제외 ×{g.Banishes}</color>   ·   [T] 닫기";
            ShowPerks(choices, onPick);
        }

        public void ShowPerks(List<PerkDef> choices, Action<PerkDef> onPick)
        {
            PerkOpen = true;
            HideBanner();
            perkChoices = choices;
            perkCallback = onPick;
            for (int i = perkRow.childCount - 1; i >= 0; i--) Destroy(perkRow.GetChild(i).gameObject);
            for (int i = 0; i < choices.Count; i++)
            {
                var p = choices[i];
                float x = (i - (choices.Count - 1) * 0.5f) * 430f;
                var card = NOUIKit.Rect(perkRow, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 20), new Vector2(390, 480));
                var bg = card.gameObject.AddComponent<Image>();
                bg.sprite = NOUIKit.ChamferFill;
                bg.type = Image.Type.Sliced;
                bg.color = new Color(0.03f, 0.05f, 0.08f, 0.01f);
                bg.raycastTarget = true;
                // what kind of card, how far along, and is this the evolution
                bool passive = p.passiveId != null, weapon = p.id == "weapon";
                int have = passive ? NOPassives.Instance.Level(p.passiveId) : weapon ? NOGame.Instance.Player.Weapons.WeaponLevel - 1 : NOPerks.StackOf(p.id);
                int cap = passive ? NOPassives.MaxLevel : weapon ? NOWeaponController.MaxWeaponLevel - 1 : p.maxStacks;
                bool evolve = (passive || weapon) && have + 1 >= cap;
                var rar = p.rarity;
                Color rc = NORarity.ColorOf(rar);
                // category + slot usage: the player always sees which track a card grows
                string slot = p.cat == PerkCat.Skill && have == 0 ? $"  ·  슬롯 {NOPerks.SkillsOwned + 1}/{NOPerks.SkillSlots}"
                    : p.cat == PerkCat.Tome && have == 0 ? $"  ·  슬롯 {NOPerks.TomesOwned + 1}/{NOPerks.TomeSlots}" : "";
                string kind = (rar > Rarity.Common ? NORarity.Names[(int)rar] + "  ·  " : "") + (p.cat == PerkCat.Skill ? "스킬" : weapon ? "무기" : p.cat == PerkCat.Tome ? "토메" : p.cat == PerkCat.Item ? $"아이템 · {p.tag}" : "보급") + slot;
                // the card is its tier's colour: a tinted body, a solid header band, a solid icon plate
                Color tier = evolve ? NORarity.ColorOf(Rarity.Legendary) : rc;
                NOUIKit.Frame(card, tier, 0.97f, false);
                var wash = NOUIKit.Stretch(card, "Tier Wash").gameObject.AddComponent<Image>();
                wash.sprite = NOUIKit.ChamferFill;
                wash.type = Image.Type.Sliced;
                wash.color = new Color(tier.r, tier.g, tier.b, rar >= Rarity.Epic || evolve ? 0.42f : rar > Rarity.Common ? 0.32f : 0.14f);
                wash.raycastTarget = false;
                if (rar >= Rarity.Epic || evolve) wash.gameObject.AddComponent<NOPulse>();
                var head = NOUIKit.Panel(card, "Header", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(366, 44), tier);
                var kt = NOUIKit.Text(head.transform, "Kind", evolve ? "진화" : have == 0 && passive ? (rar > Rarity.Common ? NORarity.Names[(int)rar] + "  ·  " : "") + "새 스킬" : kind, 19, HudInk, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14, 0), new Vector2(300, 30));
                kt.fontStyle = FontStyles.Bold;
                var keyChip = NOUIKit.Panel(head.transform, "Key", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6, 0), new Vector2(34, 32), HudInk);
                NOUIKit.Text(keyChip.transform, "K", $"{i + 1}", 22, tier, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 32)).fontStyle = FontStyles.Bold;
                // emblem: solid tier plate, ink glyph
                var em = NOUIKit.Rect(card, "Emblem", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -74), new Vector2(132, 132));
                var plate = em.gameObject.AddComponent<Image>();
                plate.sprite = NOUIKit.ChamferFill;
                plate.type = Image.Type.Sliced;
                plate.color = tier;
                plate.raycastTarget = false;
                // CJK glyph comes from a fallback font whose material can't be built without a GPU (headless tests)
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                NOUIKit.Text(em, "Glyph", NOPerks.GlyphOf(p), 84, HudInk, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(132, 132));
                string name = passive ? (evolve ? NOPassives.MaxNames[System.Array.IndexOf(NOPassives.Ids, p.passiveId)] : p.title) : p.Title;
                var t = Inked(NOUIKit.Text(card, "Title", name, 32, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -222), new Vector2(360, 46)));
                t.enableAutoSizing = true;
                t.fontSizeMin = 18f;
                t.fontSizeMax = 32f;
                // level pips: filled = owned, pulsing = the level this card grants
                if (cap > 1)
                {
                    float pw = Mathf.Min(30f, 260f / cap), gap = 6f, total = cap * pw + (cap - 1) * gap;
                    for (int k = 0; k < cap; k++)
                    {
                        bool owned = k < have, next = k == have;
                        var pip = NOUIKit.Panel(card, next ? "Pip Next" : "Pip", new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(-total * 0.5f + k * (pw + gap), -286), new Vector2(pw, next ? 12f : 8f),
                            owned ? tier : next ? Color.white : new Color(1f, 1f, 1f, 0.16f));
                        if (next) pip.gameObject.AddComponent<NOPulse>();
                    }
                    NOUIKit.Text(card, "Lv", evolve ? "MAX" : $"LV {have + (weapon ? 2 : 1)}", 18, tier, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -300), new Vector2(200, 24)).fontStyle = FontStyles.Bold;
                }
                NOUIKit.Panel(card, "Rule", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, -336), new Vector2(330, 3), new Color(tier.r, tier.g, tier.b, 0.5f));
                string desc = passive ? NOPassives.Describe(p.passiveId, have + 1) : p.Desc;
                int extra = (passive || weapon) ? Mathf.Min(NORarity.ExtraLevels(rar), cap - have - 1) : 0;
                if (extra > 0) desc += $"\n<color=#{NORarity.Hex(rar)}>+{extra} 레벨 추가 상승</color>";
                var d = NOUIKit.Text(card, "Desc", desc, 20, Color.white, TextAlignmentOptions.Top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -350), new Vector2(346, 120));
                d.textWrappingMode = TextWrappingModes.Normal;
                d.lineSpacing = 6f;
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                var captured = p;
                btn.onClick.AddListener(() => PickPerk(captured));
                var hover = card.gameObject.AddComponent<NOCardHover>();
                hover.accent = tier;
                hover.popDelay = i * 0.07f;
            }
            perks.gameObject.SetActive(true);
            Rarity best = Rarity.Common;
            foreach (var c in choices) if (c.rarity > best) best = c.rarity;
            Color rayColor = NORarity.ColorOf(best);
            perkRays.color = new Color(rayColor.r, rayColor.g, rayColor.b, best >= Rarity.Epic ? 0.2f : 0.11f);
            if (best >= Rarity.Epic) NOAudio.Instance.PlayUIPitched(NOConfig.Instance.uiBuy, 0.8f, best >= Rarity.Legendary ? 1.45f : 1.2f);
            // non-pausing: the world keeps running, WASD still moves, mouse picks a card
            NOInput.PointerMode = true;
            NOGame.SetCursor(true);
        }

        // close without choosing (the level-up stays banked, same cards next time)
        public void ClosePerks()
        {
            if (!PerkOpen) return;
            PerkOpen = false;
            perks.gameObject.SetActive(false);
            NOInput.PointerMode = false;
            NOGame.SetCursor(false);
        }

        public void PickFirstPerk()
        {
            if (perkChoices != null && perkChoices.Count > 0) PickPerk(perkChoices[0]);
        }

        void PickPerk(PerkDef p)
        {
            if (!PerkOpen) return;
            PerkOpen = false;
            perks.gameObject.SetActive(false);
            NOInput.PointerMode = false;
            NOGame.SetCursor(false);
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiBuy, 0.8f);
            perkCallback?.Invoke(p);
        }

        // ================================================================= RESULT

        TextMeshProUGUI resultTitle, resultSub, resultRank, resultRankNote, resultStats, resultBuild, resultDamage;

        void BuildResult()
        {
            result = Screen("Result", true);
            resultTitle = NOUIKit.Text(result, "T", "", 120, Cyan, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1600, 150));
            resultTitle.fontStyle = FontStyles.Bold;
            resultSub = NOUIKit.Text(result, "S", "", 30, Dim, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 245), new Vector2(1200, 40));
            var panel = NOUIKit.Rect(result, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1000, 400));
            NOUIKit.Frame(panel, Cyan, 0.9f);
            NOUIKit.Text(panel, "RankLabel", "등급", 28, Dim, TextAlignmentOptions.Center, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190, 120), new Vector2(300, 40));
            resultRank = NOUIKit.Text(panel, "Rank", "S", 220, Amber, TextAlignmentOptions.Center, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190, -20), new Vector2(300, 260));
            resultRank.fontStyle = FontStyles.Bold;
            // one-line verdict under the letter: the pixel D reads like a 0 on its own
            resultRankNote = NOUIKit.Text(panel, "RankNote", "", 22, Dim, TextAlignmentOptions.Center, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190, -168), new Vector2(320, 30));
            resultStats = NOUIKit.Text(panel, "Stats", "", 28, new Color(0.9f, 0.95f, 1f), TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(400, -44), new Vector2(560, 330));
            resultStats.lineSpacing = 18f;
            resultBuild = NOUIKit.Text(result, "Build", "", 20, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -244), new Vector2(1500, 60));
            resultBuild.textWrappingMode = TextWrappingModes.Normal;
            resultDamage = NOUIKit.Text(result, "Damage", "", 19, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -300), new Vector2(1500, 40));
            NOUIKit.Button(result, "Again", "타이틀 · 연구소", new Vector2(0.5f, 0.5f), new Vector2(-250, -375), new Vector2(440, 64), Cyan, () => NOGame.Instance.Restart(), 30);
            NOUIKit.Button(result, "Quit", "게임 종료", new Vector2(0.5f, 0.5f), new Vector2(250, -375), new Vector2(440, 64), Red, () => NOGame.Instance.Quit(), 30);
        }

        public void ShowResult(bool victory)
        {
            var g = NOGame.Instance;
            ShowHud(false);
            HideBanner();
            NOChestRoll.Dismiss();
            result.gameObject.SetActive(true);
            bool survival = NOArena.IsMegacity;
            if (death != null) death.gameObject.SetActive(false);
            // a solo run has no squad to lose
            resultTitle.text = victory ? "방어 성공" : survival ? (NOGame.Solo ? "작전 실패" : "분대 전멸") : "코어 파괴";
            resultTitle.color = victory ? Cyan : Red;
            string fell = NOGame.Solo ? "쓰러졌습니다" : "분대 전원이 쓰러졌습니다";
            resultSub.text = victory ? "7개 웨이브를 모두 막아냈습니다. 지하 구역은 오늘 밤도 안전합니다."
                : g.Endless ? $"무한 모드 — WAVE {g.WaveIndex + 1:00}에서 {(survival ? fell : "코어가 파괴되었습니다")}.  최고 기록 WAVE {NOGame.BestEndlessWave:00}"
                : survival ? $"WAVE {g.WaveIndex + 1:00}에서 {fell}."
                : $"WAVE {g.WaveIndex + 1:00}에서 코어가 파괴되었습니다.";
            // final build recap: weapon level, skills with levels, modules tinted by best rarity
            var bsb = new System.Text.StringBuilder("<color=#8C95A6>BUILD</color>   ");
            bool cjk = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;   // headless: no CJK fallback atlas
            var wpn = g.Player != null ? g.Player.Weapons : null;
            if (wpn != null) bsb.Append($"<color=#FFC873>{(cjk ? "武" : "무기")} Lv{wpn.WeaponLevel}</color>   ");
            if (NOPassives.Instance != null)
                foreach (var kv in NOPassives.Instance.Owned)
                {
                    int idx = System.Array.IndexOf(NOPassives.Ids, kv.Key);
                    if (idx >= 0) bsb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(NOPassives.Colors[idx])}>{NOPassives.Names[idx]} {kv.Value}</color>   ");
                }
            foreach (var kv in NOPerks.Owned)
                bsb.Append($"<color=#{NORarity.Hex(kv.Value.best)}>{(cjk ? NOPerks.GlyphOf(kv.Value.def) : kv.Value.def.title)}<size=70%>×{kv.Value.count}</size></color> ");
            if (resultBuild != null) resultBuild.text = bsb.ToString();
            // damage share per source: what actually carried the run
            if (resultDamage != null)
            {
                var top = NODamage.Top(5, out float tot);
                var dsb = new System.Text.StringBuilder("<color=#8C95A6>피해 기여</color>   ");
                foreach (var kv in top)
                    dsb.Append($"{kv.Key} <color=#FFC873>{kv.Value / Mathf.Max(1f, tot) * 100f:0}%</color>    ");
                resultDamage.text = top.Count > 0 ? dsb.ToString() : "";
            }
            string rank = g.Rank();
            resultRank.text = rank;
            resultRank.color = rank == "S" ? Amber : rank == "A" ? Cyan : rank == "B" ? Green : Dim;
            resultRankNote.text = rank == "S" ? "S 등급 · 전설적인 방어" : rank == "A" ? "A 등급 · 훌륭한 작전" : rank == "B" ? "B 등급 · 임무 완수"
                : rank == "C" ? "C 등급 · 간신히 버텼다" : $"{rank} 등급 · 재정비가 필요하다";
            resultRankNote.color = resultRank.color;
            float acc = g.shotsFired > 0 ? g.shotsHit * 100f / g.shotsFired : 0f;
            int min = Mathf.FloorToInt(g.playTime / 60f), sec = Mathf.FloorToInt(g.playTime % 60f);
            const string P = "<pos=46%>";
            resultStats.text =
                (g.Endless ? $"<color=#8FA6BF>도달 웨이브</color>{P}{g.WaveIndex + 1}  (최고 {NOGame.BestEndlessWave})\n" : $"<color=#8FA6BF>도달 웨이브</color>{P}{Mathf.Min(g.WaveIndex + 1, g.WaveCount)} / {g.WaveCount}\n") +
                $"<color=#8FA6BF>처치</color>{P}{g.kills}  <color=#8FA6BF>(터렛 {g.turretKills})</color>\n" +
                $"<color=#8FA6BF>헤드샷 · 명중률</color>{P}{g.headshots}  <color=#8FA6BF>·</color>  {acc:F0}%\n" +
                (survival ? $"<color=#8FA6BF>도달 레벨</color>{P}LV {g.Level}\n" : $"<color=#8FA6BF>코어 내구도</color>{P}{g.Core.Health01 * 100f:F0}%\n") +
                $"<color=#8FA6BF>획득 크레딧</color>{P}{g.creditsEarned:N0}  <color=#8FA6BF>· {min:00}:{sec:00}</color>\n" +
                $"<color=#8FA6BF>작전</color>{P}<size=85%><color=#{ColorUtility.ToHtmlStringRGB(NOStages.Current.accent)}>{NOStages.Current.name}</color>  <color=#{ColorUtility.ToHtmlStringRGB(NOGame.HeatColors[NOGame.Heat])}>· {NOGame.HeatNames[NOGame.Heat]}</color></size>\n" +
                $"<color=#FFC873>{NOMeta.Currency}</color>{P}<color=#FFC873>◆ +{NOMeta.LastReward}</color>  <size=70%><color=#8FA6BF>보유 {NOMeta.Shards:N0} · 타이틀 [연구소]</color></size>";
        }

        // ================================================================= DEATH / HELP

        TextMeshProUGUI deathCountdown, deathPenalty, deathTitle;

        void BuildDeath()
        {
            death = Screen("Death", false);
            var tint = NOUIKit.Fill(death, "Tint", new Color(0.35f, 0f, 0.02f, 0.45f));
            deathTitle = NOUIKit.Text(death, "T", "신호 소실", 90, Red, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(1200, 120));
            deathTitle.fontStyle = FontStyles.Bold;
            deathPenalty = NOUIKit.Text(death, "P", "", 28, Amber, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1200, 40));
            deathCountdown = NOUIKit.Text(death, "C", "", 36, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1200, 50));
        }

        public void ShowDeath(bool show, int penalty)
        {
            death.gameObject.SetActive(show);
            if (show) deathPenalty.text = penalty > 0 ? $"긴급 재배치 비용 -{penalty} CR" : "";
        }

        public void SetDeathCountdown(float t) => deathCountdown.text = $"지휘 덱 재배치까지 {Mathf.CeilToInt(t)}초";

        // downed: same overlay, revive wording
        public void ShowDowned(bool show)
        {
            ShowDeath(show, 0);
            if (show && deathCountdown != null) deathCountdown.text = "그로기 — 동료가 [E]를 눌러 부활시켜야 합니다";
            if (show && deathTitle != null) deathTitle.text = "DOWNED  //  그로기";
        }

        public void SetDownedCountdown(float t)
        {
            if (deathCountdown != null) deathCountdown.text = $"그로기 — 동료가 [E] 길게 눌러 부활  ·  출혈 {Mathf.CeilToInt(t)}초";
        }

        public void ShowBledOut()
        {
            if (deathTitle != null) deathTitle.text = "K.I.A.  //  전사";
            if (deathCountdown != null) deathCountdown.text = "웨이브가 끝나면 복귀합니다 — 동료를 믿으세요";
        }

        // ================================================================= briefing
        // A run opens like the first minute of a film: black bars close in, the situation is typed out a line at a
        // time and the controls follow on key caps, three to a line, while the player already has the stick. The
        // first wave does not wait for it: it folds up when the fight starts.
        const float BriefTop = 140f, BriefBottom = 140f;   // the top one down past the wave clock: half of it showing read as a glitch
        RectTransform briefing, briefTop, briefBottom, briefKeys;
        CanvasGroup briefKeysGroup;
        TextMeshProUGUI briefLine;

        void BuildBriefing()
        {
            briefing = NOUIKit.Stretch(root, "Briefing");
            briefing.SetSiblingIndex(hud.GetSiblingIndex() + 1);   // over the HUD, under every menu
            briefTop = NOUIKit.Rect(briefing, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, BriefTop), new Vector2(0f, BriefTop));
            briefBottom = NOUIKit.Rect(briefing, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -BriefBottom), new Vector2(0f, BriefBottom));
            NOUIKit.Fill(briefTop, "Ink", Color.black);
            NOUIKit.Fill(briefBottom, "Ink", Color.black);
            briefLine = NOUIKit.Text(briefBottom, "Line", "", 30, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 50));
            briefLine.characterSpacing = 5f;
            briefKeys = NOUIKit.Rect(briefBottom, "Keys", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            briefKeysGroup = briefKeys.gameObject.AddComponent<CanvasGroup>();
            briefing.gameObject.SetActive(false);
        }

        // key caps and what each does (`pairs`: key, action, key, action...), laid out by the measured width of
        // every label and centred on the bar
        void BriefKeys(string[] pairs)
        {
            for (int i = briefKeys.childCount - 1; i >= 0; i--) Destroy(briefKeys.GetChild(i).gameObject);
            Vector2 mid = new Vector2(0.5f, 0.5f), left = new Vector2(0f, 0.5f);
            const float CapHeight = 46f, Gap = 56f;
            float x = 0f;
            for (int i = 0; i < pairs.Length; i += 2)
            {
                var cap = NOUIKit.Panel(briefKeys, "Cap", mid, left, new Vector2(x, 0f), Vector2.zero, NOUIKit.Ivory);
                var key = NOUIKit.Text(cap.transform, "K", pairs[i], 24, HudInk, TextAlignmentOptions.Center, mid, mid, new Vector2(0f, 2f), Vector2.zero);
                key.fontStyle = FontStyles.Bold;
                float w = Mathf.Max(CapHeight, key.GetPreferredValues(pairs[i]).x + 30f);
                cap.rectTransform.sizeDelta = new Vector2(w, CapHeight);
                key.rectTransform.sizeDelta = new Vector2(w, CapHeight);
                // the key's own shadowed front edge
                NOUIKit.Panel(cap.transform, "Edge", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(w, 5f), new Color(0.56f, 0.57f, 0.62f));
                x += w + 14f;
                var what = NOUIKit.Text(briefKeys, "A", pairs[i + 1], 26, NOUIKit.Ivory, TextAlignmentOptions.Left, mid, left, new Vector2(x, 0f), Vector2.zero);
                float aw = what.GetPreferredValues(pairs[i + 1]).x;
                what.rectTransform.sizeDelta = new Vector2(aw, CapHeight);
                x += aw + Gap;
            }
            briefKeys.anchoredPosition = new Vector2(-(x - Gap) * 0.5f, 0f);
        }

        // (the capture bot plays without it unless asked: -autotest-briefing)
        public void PlayBriefing()
        {
            if (NOGame.AutoTest && !NOGame.HasArg("-autotest-briefing")) NOComms.Instance.OnIntro();
            else StartCoroutine(BriefingRoutine());
        }

        IEnumerator BriefingRoutine()
        {
            var g = NOGame.Instance;
            string K(NOKeys.Action a) => NOKeys.Label(a);
            string[] story =
            {
                "네온 도시의 밤. 감염체 무리가 거리로 쏟아진다.",
                NOArena.IsMegacity ? "나이트오울 요원의 임무는 하나. 끝까지 살아남는 것." : "나이트오울 요원의 임무는 하나. 코어를 지켜내는 것.",
            };
            string[][] keys =
            {
                new[] { $"{K(NOKeys.Action.Forward)} {K(NOKeys.Action.Left)} {K(NOKeys.Action.Back)} {K(NOKeys.Action.Right)}", "이동", K(NOKeys.Action.Sprint), "질주", K(NOKeys.Action.Jump), "점프 · 벽 오르기" },
                g.Player.Weapons.Melee ? new[] { "좌클릭", "베기", K(NOKeys.Action.ClassSkill), "직업 스킬", K(NOKeys.Action.WeaponSkill), "무기 스킬" }
                    : new[] { "좌클릭", "사격", "우클릭", "조준", K(NOKeys.Action.Reload), "재장전" },
                g.Player.Weapons.Melee ? new[] { K(NOKeys.Action.Grenade), "수류탄", K(NOKeys.Action.Slide), "슬라이딩" }
                    : new[] { K(NOKeys.Action.ClassSkill), "직업 스킬", K(NOKeys.Action.WeaponSkill), "무기 스킬", K(NOKeys.Action.Grenade), "수류탄" },
                g.Player.Weapons.Melee ? new[] { K(NOKeys.Action.LevelUp), "레벨업 강화", K(NOKeys.Action.View), "시점 전환" }
                    : new[] { K(NOKeys.Action.Slide), "슬라이딩", K(NOKeys.Action.LevelUp), "레벨업 강화", K(NOKeys.Action.View), "시점 전환" },
            };
            briefing.gameObject.SetActive(true);
            briefLine.text = "";
            briefKeysGroup.alpha = 0f;
            // each step waits out a pause, and all of them stop once the fight has started
            bool Over() => g.State != GameState.Ready;
            IEnumerator Bars(float from, float to)
            {
                for (float t = 0f; t < 1f; t += g.Paused ? 0f : NOTime.Delta / 0.45f)
                {
                    float k = Mathf.SmoothStep(from, to, t);
                    briefTop.anchoredPosition = new Vector2(0f, BriefTop * (1f - k));
                    briefBottom.anchoredPosition = new Vector2(0f, -BriefBottom * (1f - k));
                    yield return null;
                }
                briefTop.anchoredPosition = new Vector2(0f, BriefTop * (1f - to));
                briefBottom.anchoredPosition = new Vector2(0f, -BriefBottom * (1f - to));
            }
            yield return Bars(0f, 1f);
            foreach (string line in story)
            {
                NOAudio.Instance.PlayUI(NOConfig.Instance.uiHover, 0.3f);
                for (float t = 0f; t < 3.2f && !Over(); t += g.Paused ? 0f : NOTime.Delta)
                {
                    briefLine.text = line;
                    briefLine.maxVisibleCharacters = Mathf.FloorToInt(t * 26f);
                    briefLine.alpha = Mathf.Clamp01((3.2f - t) / 0.3f);
                    yield return null;
                }
            }
            briefLine.text = "";
            foreach (string[] row in keys)
            {
                if (Over()) break;
                BriefKeys(row);
                NOAudio.Instance.PlayUI(NOConfig.Instance.uiHover, 0.3f);
                for (float t = 0f; t < 3.4f && !Over(); t += g.Paused ? 0f : NOTime.Delta)
                {
                    briefKeysGroup.alpha = Mathf.Min(Mathf.Clamp01(t / 0.2f), Mathf.Clamp01((3.4f - t) / 0.25f));
                    yield return null;
                }
            }
            briefKeysGroup.alpha = 0f;
            yield return Bars(1f, 0f);
            briefing.gameObject.SetActive(false);
            NOComms.Instance.OnIntro();
        }

        // ================================================================= update

        void Update()
        {
            var g = NOGame.Instance;
            if (g == null) return;
            UpdateKeyCapture();
            if (CapturingKey) return;   // the rebinding prompt owns the keyboard
            if (ClassSelectOpen && Input.GetKeyDown(KeyCode.M)) ToggleMode();
            if (ClassSelectOpen && Input.GetKeyDown(KeyCode.H)) ToggleHeat();
            if (ClassSelectOpen && Input.GetKeyDown(KeyCode.S)) ToggleStage();
            UpdateClassPreviews();
            if (ClassSelectOpen && roomStatus != null)
            {
                var ns = Net.NONetSession.Instance;
                roomStatus.text = ns != null && Net.NONetSession.IsHost
                    ? $"● 방 열림 · 친구 대기 중  ({ns.PresentCount}/4)    내 주소: {Net.NONetSession.LocalAddresses().Replace("\n", "   ")}"
                    : g.PendingNet == Net.NetRole.Client ? $"참가 대기: {g.PendingAddress}  — 직업을 고르면 접속합니다" : "";
            }
            // gamepad: A on the title opens the operative select, Menu on the result screen restarts
            if (title != null && title.gameObject.activeSelf && !ClassSelectOpen && (coop == null || !coop.gameObject.activeSelf) && Input.GetKeyDown(KeyCode.JoystickButton0)) ShowClassSelect();
            if (result != null && result.gameObject.activeSelf && Input.GetKeyDown(KeyCode.JoystickButton7)) NOGame.Instance.Restart();
            if (ClassSelectOpen)
            {
                for (int i = 0; i < NOClasses.All.Count; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) PickClass(NOClasses.All[i].id);
                int padClass = NOInput.PadCardPressed;
                if (padClass >= 0 && padClass < NOClasses.All.Count) PickClass(NOClasses.All[padClass].id);
            }
            if (PerkOpen && perkChoices != null)
            {
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                for (int i = 0; i < perkChoices.Count; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                    {
                        if (shift) { NOGame.Instance.BanishPerk(perkChoices[i]); break; }
                        PickPerk(perkChoices[i]);
                        break;
                    }
                if (PerkOpen && (NOKeys.Down(NOKeys.Action.Reload) || NOInput.PadRerollPressed)) NOGame.Instance.RerollPerks();
                int padCard = NOInput.PadCardPressed;
                if (PerkOpen && padCard >= 0 && padCard < perkChoices.Count) PickPerk(perkChoices[padCard]);
            }
            if (ShopOpen)
            {
                if (NOKeys.Down(NOKeys.Action.Shop)) CloseShop();
                else RefreshShop();
                if (!g.CanUseShop) CloseShop();
            }
            if (title.gameObject.activeSelf) AnimateTitle();
            UpdateHud(g);
        }

        void AnimateTitle()
        {
            float t = NOTime.Now;
            // the cyan copy drifts a pixel or two under the logo; a rare, short, small glitch (no strobing)
            bool glitch = Mathf.Repeat(t * 0.23f, 1f) > 0.985f;
            titleGlitch.rectTransform.anchoredPosition = new Vector2(115 + (glitch ? UnityEngine.Random.Range(-8f, 8f) : Mathf.Sin(t * 0.8f) * 2f), 247 + Mathf.Cos(t * 0.6f) * 1.5f);
        }
    }

    public class NOCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Color accent;
        bool hover;
        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            NOAudio.Instance?.PlayUI(NOConfig.Instance.uiHover, 0.3f);
        }
        public void OnPointerExit(PointerEventData e) => hover = false;
        public float popDelay;   // staggered entrance, in menu-clock seconds
        float lift, age;
        Image frameLine;

        void Update()
        {
            // entrance: the card punches in past full size and settles
            age += NOTime.Delta;
            float a = Mathf.Clamp01((age - popDelay) / 0.22f) - 1f;
            float pop = age < popDelay ? 0f : 1f + 2.2f * a * a * a + 1.2f * a * a;
            // eased lift + scale; the frame turns white on hover
            float k = 1f - Mathf.Exp(-NOTime.Delta * 12f);
            float target = hover ? 1f : 0f;
            float prev = lift;
            lift = Mathf.Lerp(lift, target, k);
            transform.localScale = Vector3.one * (pop * (1f + 0.05f * lift));
            var rt = (RectTransform)transform;
            rt.anchoredPosition += new Vector2(0f, (lift - prev) * 10f);
            if (frameLine == null)
            {
                var t = transform.Find("Frame Line");
                if (t != null) frameLine = t.GetComponent<Image>();
            }
            if (frameLine != null) frameLine.color = Color.Lerp(accent, Color.white, lift);
        }
    }
}
