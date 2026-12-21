using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace NightOwl
{
    // Wandering black-market kiosk (replaces the shop menu): appears somewhere nearby every prep phase with
    // three rolled items, a level-up data chip and (solo) an emergency revive. Hold [E] at a pedestal to buy.
    // Host / single player own the stock; co-op clients mirror it and send buy requests.
    public class NOMerchant : MonoBehaviour
    {
        public static NOMerchant Instance { get; private set; }

        public enum Offer : byte { Item, LevelChip, Revive }

        class Slot
        {
            public Offer kind;
            public PerkDef item;
            public int price;
            public bool sold;
            public Vector3 pos;
            public Transform root;
            public TMPro.TextMeshPro glyph, label;
            public float hold;
        }

        readonly List<Slot> slots = new List<Slot>();
        Transform root;
        Vector3 center;
        int chipsBought, revivesBought;
        const float Reach = 1.6f, HoldTime = 0.5f;
        static readonly Color Neon = new Color(1f, 0.35f, 0.75f);
        static bool Headless => SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;

        void Awake() => Instance = this;

        // network token for "this client bought a level-up chip"
        public static readonly PerkDef LevelChipDef = new PerkDef { id = "__levelchip", title = "레벨업 칩" };

        void Start()
        {
            NOGame.Instance.StateChanged += s =>
            {
                if (s == GameState.Ready && !Net.NONetSession.IsClient) Restock();
            };
        }

        static int ItemPrice(Rarity r, int wave) => Mathf.RoundToInt(new[] { 250, 300, 550, 900, 1500 }[(int)r] * (1f + 0.12f * wave) / 10f) * 10;
        int ChipPrice => Mathf.RoundToInt(400f * Mathf.Pow(1.45f, chipsBought) / 10f) * 10;
        int RevivePrice => 1500 * (1 << revivesBought);
        static bool Solo => !Net.NONetSession.IsHost && !Net.NONetSession.IsClient;

        // ------------------------------------------------------------------ host: move + restock
        void Restock()
        {
            var g = NOGame.Instance;
            if (g.Player == null) return;
            Vector3 anchor = g.Player.transform.position;
            Vector3 spot = anchor;
            for (int i = 0; i < 40; i++)
            {
                float a = Random.value * Mathf.PI * 2f, r = Random.Range(14f, 32f);
                var probe = anchor + new Vector3(Mathf.Cos(a) * r, 0.5f, Mathf.Sin(a) * r);
                if (!NavMesh.SamplePosition(probe, out var hit, 3f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(hit.position.y - anchor.y) > 2f) continue;
                if (NavMesh.FindClosestEdge(hit.position, out var edge, NavMesh.AllAreas) && edge.distance < 2.5f) continue;
                spot = hit.position;
                break;
            }
            var rng = new System.Random(Random.Range(1, 1 << 30));
            int wave = Mathf.Max(0, g.WaveIndex + 1);
            var offers = new List<(Offer, PerkDef, int)>();
            for (int i = 0; i < 3; i++)
            {
                var it = NOPerks.RollItem(rng, Rarity.Uncommon);
                if (it != null) offers.Add((Offer.Item, it, ItemPrice(it.rarity, wave)));
            }
            offers.Add((Offer.LevelChip, null, ChipPrice));
            if (Solo) offers.Add((Offer.Revive, null, RevivePrice));
            Build(spot, offers);
            NOUI.Instance.Toast("떠돌이 상인이 근처에 나타났다 — 아이템 · 레벨업 칩", Neon);
            if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastWorld(Net.NONetSession.WorldMerchant);
        }

        void Build(Vector3 spot, List<(Offer kind, PerkDef item, int price)> offers)
        {
            if (root != null) Destroy(root.gameObject);
            slots.Clear();
            center = spot;
            root = new GameObject("Merchant").transform;
            root.position = spot;
            var dark = NOMaterials.Lit(new Color(0.06f, 0.06f, 0.09f), 0.7f, 0.6f);
            var glow = NOMaterials.Emissive(Neon, 2.4f);
            // kiosk booth behind the pedestals
            // kiosk: two of the kit's terminals back to back with a neon canopy (fallback: blocks)
            var t1 = NOModels.Spawn("Prop_Computer", root, 2.2f, new Vector3(-0.9f, 0f, 2.2f), Quaternion.Euler(0f, 180f, 0f), true);
            if (t1 != null)
            {
                NOModels.Spawn("Prop_Computer", root, 2.2f, new Vector3(0.9f, 0f, 2.2f), Quaternion.Euler(0f, 180f, 0f), true);
                var col = root.gameObject.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 1.2f, 2.2f);
                col.size = new Vector3(3.6f, 2.4f, 0.8f);
                NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 2.9f, 1.9f), new Vector3(3.8f, 0.08f, 0.9f), glow);
            }
            else
            {
                NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 1.4f, 2.2f), new Vector3(3.6f, 2.8f, 0.4f), dark).name = "Booth";
                NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 2.9f, 2.0f), new Vector3(3.8f, 0.12f, 0.8f), glow);
                NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 1.6f, 1.98f), new Vector3(2.8f, 0.9f, 0.02f), NOMaterials.Emissive(new Color(0.35f, 0.9f, 1f), 1.2f));
            }
            if (!Headless) { var t = Label(root, new Vector3(0f, 3.35f, 1.95f), "BLACK MARKET", 5f, Neon, 4.2f); t.enableWordWrapping = false; }
            var l = new GameObject("Merchant Light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(0f, 2.6f, 0.5f);
            l.color = Neon; l.range = 9f; l.intensity = 1.6f; l.renderMode = LightRenderMode.ForceVertex;
            for (int i = 0; i < offers.Count; i++)
            {
                float x = (i - (offers.Count - 1) * 0.5f) * 1.6f;
                var o = offers[i];
                var slot = new Slot { kind = o.kind, item = o.item, price = o.price, pos = spot + new Vector3(x, 0f, 0.4f) };
                slot.root = new GameObject("Pedestal").transform;
                slot.root.SetParent(root, false);
                slot.root.localPosition = new Vector3(x, 0f, 0.4f);
                Color c = o.kind == Offer.Item ? NORarity.ColorOf(o.item.rarity) : o.kind == Offer.LevelChip ? new Color(0.45f, 1f, 0.85f) : new Color(0.4f, 1f, 0.6f);
                if (NOModels.Spawn("Prop_ItemHolder", slot.root, 1.0f, Vector3.zero, Quaternion.identity, true) == null)
                    NOMaterials.Part(PrimitiveType.Cylinder, slot.root, new Vector3(0f, 0.45f, 0f), new Vector3(0.7f, 0.45f, 0.7f), dark);
                NOMaterials.Part(PrimitiveType.Cylinder, slot.root, new Vector3(0f, 0.92f, 0f), new Vector3(0.5f, 0.015f, 0.5f), NOMaterials.Emissive(c, 2.5f));
                if (!Headless)
                {
                    string g = o.kind == Offer.Item ? NOPerks.GlyphOf(o.item) : o.kind == Offer.LevelChip ? NOPerks.Icon("levelchip") : NOPerks.Icon("revive");
                    slot.glyph = Label(slot.root, new Vector3(0f, 1.45f, 0f), g, 6f, c, 1.5f);
                    string name = o.kind == Offer.Item ? o.item.title : o.kind == Offer.LevelChip ? "레벨업 칩" : "긴급 재가동";
                    slot.label = Label(slot.root, new Vector3(0f, 2.05f, 0f), $"{name}\n<color=#FFD45A>{o.price:N0} CR</color>", 2.2f, Color.white, 1.45f);
                }
                slots.Add(slot);
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var col = r.GetComponent<Collider>();
                if (col != null && r.name != "Booth") Destroy(col);
            }
        }

        static TMPro.TextMeshPro Label(Transform parent, Vector3 local, string text, float size, Color c, float width = 4f)
        {
            var t = new GameObject("Label").AddComponent<TMPro.TextMeshPro>();
            t.transform.SetParent(parent, false);
            t.transform.localPosition = local;
            t.font = NOUI.Font;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = TMPro.TextAlignmentOptions.Center;
            t.rectTransform.sizeDelta = new Vector2(width, 2f);
            // pedestals sit 1.6 m apart: shrink long names to their own column instead of overlapping
            t.enableAutoSizing = true;
            t.fontSizeMin = size * 0.5f;
            t.fontSizeMax = size;
            t.enableWordWrapping = true;
            return t;
        }

        // ------------------------------------------------------------------ update: face labels, hold-to-buy
        void Update()
        {
            var g = NOGame.Instance;
            if (g == null || g.Paused || root == null || g.Player == null) return;
            var cam = g.Player.Cam.transform;
            float dt = Time.deltaTime;
            Vector3 pp = g.Player.transform.position;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.glyph != null)
                {
                    s.glyph.transform.position = s.root.position + Vector3.up * (1.55f + Mathf.Sin(Time.time * 2f + i) * 0.08f);
                    // screen-aligned billboards: every label reads straight on, never mirrored
                    Vector3 f = cam.forward; f.y = 0f;
                    if (f.sqrMagnitude > 0.001f) s.glyph.transform.rotation = s.label.transform.rotation = Quaternion.LookRotation(f);
                    // at arm's length the HUD prompt carries the info: floating labels would fill the screen
                    bool far = (s.pos - pp).sqrMagnitude > 2.6f * 2.6f;
                    if (s.label.gameObject.activeSelf != far) { s.label.gameObject.SetActive(far); s.glyph.gameObject.SetActive(far); }
                }
                bool near = !s.sold && !g.Player.IsDead && (s.pos - pp).sqrMagnitude < Reach * Reach;
                if (near && NOInput.InteractHeld)
                {
                    s.hold += dt;
                    if (s.hold >= HoldTime) { s.hold = -1.5f; TryBuy(i); }
                }
                else if (s.hold > 0f) s.hold = 0f;
                else s.hold = Mathf.Min(0f, s.hold + dt);
            }
        }

        void TryBuy(int i)
        {
            var g = NOGame.Instance;
            var s = slots[i];
            if (Net.NONetSession.IsClient)
            {
                if (g.Credits < s.price) { NOUI.Instance.Toast("크레딧 부족", NOUI.Red); return; }
                Net.NONetSession.Instance?.SendInteract(3, (ushort)i);
                return;
            }
            if (!g.TrySpend(s.price)) return;
            Deliver(i, -1);
        }

        // host: hand over the goods (to the host itself or to a client connection)
        void Deliver(int i, int clientConn)
        {
            var s = slots[i];
            s.sold = true;
            if (s.glyph != null) { s.glyph.text = "SOLD"; s.glyph.fontSizeMax = 3.5f; s.glyph.color = new Color(0.5f, 0.5f, 0.55f); }
            NOAudio.Instance.PlayUIPitched(NOConfig.Instance.uiBuy, 0.8f, 1.1f);
            NOFx.Instance.Burst(s.pos + Vector3.up * 1.4f, Neon, 24);
            switch (s.kind)
            {
                case Offer.Item:
                    if (clientConn >= 0) Net.NONetSession.Instance?.SendChestPrize(clientConn, s.item);
                    else NOChestRoll.Show(NOUI.Instance.Root, s.item, () => NOPerks.Apply(s.item));
                    break;
                case Offer.LevelChip:
                    chipsBought++;
                    if (clientConn >= 0) Net.NONetSession.Instance?.SendChestPrize(clientConn, LevelChipDef);
                    else { NOGame.Instance.GrantLevelUp(); NOUI.Instance.Toast("레벨업 칩 — 강화 1회 획득  [T]", new Color(0.45f, 1f, 0.85f)); }
                    break;
                case Offer.Revive:
                    revivesBought++;
                    NOGame.Instance.Player.SecondWinds++;
                    NOUI.Instance.Toast($"긴급 재가동 +1 (보유 {NOGame.Instance.Player.SecondWinds})", new Color(0.4f, 1f, 0.6f));
                    break;
            }
            if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastWorld(Net.NONetSession.WorldMerchant);
        }

        // host: a client held [E] on pedestal i (the shared wallet pays)
        public void HostBuyFor(ushort i, int conn)
        {
            if (i >= slots.Count || slots[i].sold) return;
            if (!NOGame.Instance.TrySpend(slots[i].price)) return;
            Deliver(i, conn);
        }

        // autotest: where pedestal i stands and how many there are
        public int SlotCount => slots.Count;
        public Vector3 DebugSlotPos(int i) => slots[i].pos;
        public string DebugSlot(int i) => $"{slots[i].kind} {(slots[i].item != null ? slots[i].item.id : "-")} {slots[i].price} sold={slots[i].sold}";

        // ------------------------------------------------------------------ HUD + network mirror
        public string PromptNear(Vector3 p)
        {
            foreach (var s in slots)
            {
                if (s.sold || (s.pos - p).sqrMagnitude > Reach * Reach) continue;
                string what = s.kind == Offer.Item ? $"<color=#{NORarity.Hex(s.item.rarity)}>[{NORarity.Names[(int)s.item.rarity]}] {s.item.title}</color> <color=#8C95A6>{s.item.tag}</color> — {s.item.Desc}"
                    : s.kind == Offer.LevelChip ? "<color=#73FFD9>레벨업 칩</color> — 강화 카드 1회" : "<color=#66FF99>긴급 재가동</color> — 쓰러지는 순간 1회 부활";
                bool afford = NOGame.Instance.Credits >= s.price;
                return $"<color=#FF5ABF>[E] 길게 · 구매</color>  {what}   <color={(afford ? "#FFE0A0" : "#FF6060")}>{s.price:N0} CR</color>";
            }
            return null;
        }

        public void CollectPois(List<(Vector3 pos, string label, Color color)> into)
        {
            if (root == null) return;
            bool any = false;
            foreach (var s in slots) if (!s.sold) any = true;
            if (any) into.Add((center + Vector3.up * 3.8f, "BLACK MARKET", Neon));
        }

        public void WriteNet(Net.NetWriter w)
        {
            w.Pos(center);
            w.Byte((byte)slots.Count);
            foreach (var s in slots)
            {
                w.Byte((byte)s.kind);
                w.String(s.item != null ? s.item.id : "");
                w.Byte(s.item != null ? (byte)s.item.rarity : (byte)0);
                w.Int(s.price);
                w.Bool(s.sold);
            }
        }

        public static void ReadNet(ref Net.NetReader r)
        {
            Vector3 c = r.Pos();
            int n = r.Byte();
            var offers = new List<(Offer, PerkDef, int)>();
            var sold = new List<bool>();
            for (int i = 0; i < n; i++)
            {
                var kind = (Offer)r.Byte();
                string id = r.String();
                var rar = (Rarity)r.Byte();
                int price = r.Int();
                sold.Add(r.Bool());
                PerkDef def = null;
                if (kind == Offer.Item) foreach (var p in NOPerks.Everything) if (p.id == id) { def = p.WithRarity(rar); break; }
                offers.Add((kind, def, price));
            }
            var inst = Instance;
            if (inst == null) return;
            bool same = inst.root != null && (inst.center - c).sqrMagnitude < 0.01f && inst.slots.Count == n;
            if (!same) inst.Build(c, offers);
            for (int i = 0; i < n && i < inst.slots.Count; i++)
                if (sold[i] && !inst.slots[i].sold)
                {
                    inst.slots[i].sold = true;
                    if (inst.slots[i].glyph != null) { inst.slots[i].glyph.text = "SOLD"; inst.slots[i].glyph.fontSize = 4f; inst.slots[i].glyph.color = new Color(0.5f, 0.5f, 0.55f); }
                }
        }
    }
}
