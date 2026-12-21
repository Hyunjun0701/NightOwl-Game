using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Megabonk-style reasons to leave the core: supply caches scattered through the outer districts and
    // charge shrines that grant a free level-up if you hold them during a wave. Host / single player only
    // (caches drop normal pickups, which the net layer already replicates).
    public class NOExploration : MonoBehaviour
    {
        public static NOExploration Instance { get; private set; }

        class Cache
        {
            public Transform t;
            public Vector3 pos;
            public float hold;
            public int spot;
            public bool free;
            public ushort id;
        }

        class Shrine
        {
            public Transform t;
            public Vector3 pos;
            public float charge;
            public bool used;
            public Transform fill;
            public Renderer beam;
            public float lastToast;
        }

        readonly List<Vector3> cacheSpots = new List<Vector3>();
        readonly List<Cache> caches = new List<Cache>();
        readonly List<Cache> nearBuf = new List<Cache>();
        ushort nextCacheId = 1;
        ushort NewId() { ushort id = nextCacheId++; if (nextCacheId == 0) nextCacheId = 1; return id; }
        readonly List<Shrine> shrines = new List<Shrine>();
        readonly HashSet<int> usedSpots = new HashSet<int>();
        const float CacheRadius = 2.6f, ShrineRadius = 4.2f, ShrineTime = 8f, OpenTime = 0.8f;
        Material crateMat, seamMat, beamMat, shrineMat, fillMat;
        System.Random rng = new System.Random();

        public int OpenCaches => caches.Count;
        public bool DebugFirstChest(out Vector3 pos) { pos = caches.Count > 0 ? caches[0].pos : Vector3.zero; return caches.Count > 0; }
        // chests cost credits and get pricier with every one opened (Megabonk economy sink)
        int chestsOpened;
        float lastDenyToast;
        public int ChestPrice => Net.NONetSession.IsClient && remotePrice > 0 ? remotePrice : Mathf.RoundToInt(120f * Mathf.Pow(1.32f, chestsOpened) * NOMeta.ChestPriceMult / 10f) * 10;
        int remotePrice;   // co-op client: the host's current chest price

        void Awake()
        {
            Instance = this;
            crateMat = NOMaterials.Lit(new Color(0.1f, 0.09f, 0.08f), 0.6f, 0.5f);
            seamMat = NOMaterials.Emissive(NOMaterials.Amber, 4f);
            beamMat = NOMaterials.AdditiveInstance(new Color(1f, 0.6f, 0.15f, 0.22f));
            shrineMat = NOMaterials.Lit(new Color(0.08f, 0.09f, 0.12f), 0.7f, 0.6f);
            fillMat = NOMaterials.AdditiveInstance(new Color(0.4f, 1f, 0.85f, 0.45f));
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t.name.StartsWith("Cache Spot")) cacheSpots.Add(t.position);
                else if (t.name.StartsWith("Shrine Spot")) BuildShrine(t.position);
            }
        }

        void Start()
        {
            NOLootProp.ResetAll();
            NOGame.Instance.StateChanged += OnState;
        }

        void OnState(GameState s)
        {
            if (Net.NONetSession.IsClient) return;
            if (s == GameState.Ready)
            {
                SpawnCaches(6);
                NOLootProp.Populate(NOLootProp.Target);
                if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastWorld(Net.NONetSession.WorldAltars | Net.NONetSession.WorldProps | Net.NONetSession.WorldChests);
            }
            if (s == GameState.Wave)
                foreach (var sh in shrines) { sh.used = false; sh.charge = 0f; }
        }

        // ------------------------------------------------------------------ caches

        void SpawnCaches(int count)
        {
            int paid = 0;
            foreach (var c in caches) if (!c.free) paid++;
            count = Mathf.Min(count, 12 - paid);   // the map never turns into a chest field
            for (int n = 0; n < count && usedSpots.Count < cacheSpots.Count; n++)
            {
                int spot;
                int guard = 0;
                do spot = rng.Next(cacheSpots.Count); while (usedSpots.Contains(spot) && ++guard < 50);
                if (usedSpots.Contains(spot)) break;
                usedSpots.Add(spot);
                caches.Add(new Cache { t = BuildCrate(cacheSpots[spot]), pos = cacheSpots[spot], spot = spot, id = NewId() });
            }
        }

        // elites drop a free golden chest (rare or better)
        public void DropEliteChest(Vector3 pos, bool force = false)
        {
            // at most a handful of golden chests on the map: past that, elites burst into loot instead
            int free = 0;
            foreach (var c in caches) if (c.free) free++;
            if (free >= 5 && !force)
            {
                int wave = Mathf.Max(1, NOGame.Instance.WaveIndex + 1);
                for (int i = 0; i < 4; i++) NOPickup.Spawn(pos + Vector3.up, PickupKind.Exp, 12 + wave * 4);
                NOPickup.Spawn(pos + Vector3.up, PickupKind.Credits, 40 + wave * 10);
                return;
            }
            if (!UnityEngine.AI.NavMesh.SamplePosition(pos, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) hit.position = pos;
            var t = BuildCrate(hit.position, true);
            caches.Add(new Cache { t = t, pos = hit.position, spot = -1, free = true, id = NewId() });
            if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastWorld(Net.NONetSession.WorldChests);
            NOUI.Instance.Toast("엘리트 처치 — 황금 상자 출현!", NORarity.ColorOf(Rarity.Legendary));
            NOAudio.Instance.PlayUIPitched(NOConfig.Instance.uiBuy, 0.8f, 1.25f);
        }

        static Material goldBeamMat, goldPlate, goldFrame;

        // gold-plate the painted panels (keeps the kit's panel texture), blacken the frame so the chest keeps its shape
        static Material GoldOf(Material src)
        {
            bool frame = src != null && src.name.Contains("Trim_01");
            if (frame)
            {
                if (goldFrame == null)
                {
                    goldFrame = src != null ? new Material(src) : new Material(NOMaterials.Lit(NOMaterials.Gunmetal, 0.85f, 0.6f));
                    goldFrame.name = "Gold Chest Frame";
                    goldFrame.color = new Color(0.16f, 0.13f, 0.1f);
                    goldFrame.EnableKeyword("_EMISSION");
                    // light strips glow gold only where the kit has an emission mask; otherwise just a warm sheen
                    bool mask = goldFrame.HasProperty("_EmissionMap") && goldFrame.GetTexture("_EmissionMap") != null;
                    goldFrame.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.12f) * (mask ? 1.4f : 0.05f));
                    goldFrame.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                return goldFrame;
            }
            if (src != null && goldPlate == null)
            {
                goldPlate = new Material(src) { name = "Gold Plate" };
                goldPlate.color = new Color(1f, 0.72f, 0.2f);
                if (goldPlate.HasProperty("_Metallic")) goldPlate.SetFloat("_Metallic", 0.95f);
                if (goldPlate.HasProperty("_Glossiness")) goldPlate.SetFloat("_Glossiness", 0.78f);
                goldPlate.EnableKeyword("_EMISSION");
                goldPlate.SetColor("_EmissionColor", new Color(0.22f, 0.13f, 0.02f));
                goldPlate.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return GoldPlate;
        }
        static Material GoldPlate
        {
            get
            {
                if (goldPlate != null) return goldPlate;
                goldPlate = new Material(NOMaterials.Lit(new Color(0.95f, 0.7f, 0.22f), 0.95f, 0.75f)) { name = "Gold Plate" };
                goldPlate.EnableKeyword("_EMISSION");
                goldPlate.SetColor("_EmissionColor", new Color(0.3f, 0.18f, 0.02f));
                goldPlate.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                return goldPlate;
            }
        }

        Transform BuildCrate(Vector3 pos, bool gold = false)
        {
            var root = new GameObject(gold ? "Elite Chest" : "Supply Cache").transform;
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            var seam = gold ? NOMaterials.Emissive(NORarity.ColorOf(Rarity.Legendary), 2.4f) : seamMat;
            // child 0: the Quaternius sci-fi chest (gold-plated for elites); child 1: a holo ring that bobs above it
            var model = NOModels.Spawn("Prop_Chest", root, 1.45f, Vector3.zero, Quaternion.identity, true,
                gold ? (System.Func<Material, Material>)GoldOf : null);
            if (model == null)
            {
                NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.45f, 0f), new Vector3(1.4f, 0.9f, 0.9f), gold ? NOMaterials.Lit(new Color(0.22f, 0.16f, 0.05f), 0.8f, 0.45f) : crateMat);
                NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.92f, 0f), new Vector3(1.46f, 0.08f, 0.96f), seam);
                NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.45f, -0.46f), new Vector3(0.3f, 0.3f, 0.04f), seam);
            }
            else
            {
                var halo = new GameObject("Halo").transform;
                halo.SetParent(root, false);
                halo.SetSiblingIndex(1);
                NOMaterials.Ring(halo, Vector3.zero, 0.8f, 0.04f, seam, 36, 0.55f);
            }
            // the beam starts above head height so standing at the chest never fills the screen with glow
            var beam = NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 14f, 0f), new Vector3(gold ? 0.42f : 0.5f, 11f, gold ? 0.42f : 0.5f), gold ? (goldBeamMat ??= NOMaterials.AdditiveInstance(new Color(1f, 0.75f, 0.2f, 0.13f))) : beamMat);
            beam.layer = NOLayers.IgnoreRaycast;
            var l = new GameObject("Cache Light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = Vector3.up * 1.6f;
            l.color = NOMaterials.Amber;
            l.range = 7f;
            l.intensity = gold ? 0.9f : 1.3f;
            l.transform.localPosition = Vector3.up * 2.4f;
            l.renderMode = LightRenderMode.ForceVertex;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        bool TryOpenCache(Cache c, int clientConn = -1)
        {
            var game = NOGame.Instance;
            int price = c.free ? 0 : ChestPrice;
            if (price > 0 && !game.TrySpend(price))
            {
                if (Time.time - lastDenyToast > 1.5f)
                {
                    lastDenyToast = Time.time;
                    NOUI.Instance.Toast($"크레딧 부족 — 상자 {price:N0} CR", NOUI.Red);
                    NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.6f);
                }
                return false;
            }
            if (!c.free) chestsOpened++;
            NOQuests.RunChests++;
            int wave = Mathf.Max(1, game.WaveIndex + 1);
            Vector3 p = c.pos + Vector3.up * 1f;
            NOPickup.Spawn(p, PickupKind.Exp, 30 + wave * 10 + rng.Next(30));
            var prize = NOPerks.RollItem(rng, c.free ? Rarity.Rare : Rarity.Uncommon);
            NOFx.Instance.Burst(p, prize != null ? NORarity.ColorOf(prize.rarity) : NOMaterials.Amber, 60);
            NOFx.Instance.Explosion(p, 1.2f);
            NOAudio.Instance.PlayAt(NOConfig.Instance.waveClear, p, 0.8f, 1.3f, 1f, 40f);
            if (prize != null)
            {
                if (clientConn >= 0) Net.NONetSession.Instance?.SendChestPrize(clientConn, prize);   // the client spins its own reel
                else NOChestRoll.Show(NOUI.Instance.Root, prize, () => NOPerks.Apply(prize));
            }
            usedSpots.Remove(c.spot);
            Destroy(c.t.gameObject);
            return true;
        }

        // ------------------------------------------------------------------ shrines

        void BuildShrine(Vector3 pos)
        {
            var root = new GameObject("Charge Shrine").transform;
            root.position = pos;
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.06f, 0f), new Vector3(ShrineRadius * 2f, 0.06f, ShrineRadius * 2f), shrineMat);
            NOMaterials.Ring(root, new Vector3(0f, 0.14f, 0f), ShrineRadius, 0.12f, NOMaterials.Emissive(new Color(0.4f, 1f, 0.85f), 4f), 32, 0.7f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                var p = new Vector3(Mathf.Cos(a) * ShrineRadius, 1.2f, Mathf.Sin(a) * ShrineRadius);
                // pylons: the kit's light posts (fallback: plain blocks)
                if (NOModels.Spawn("Prop_Light_Floor", root, 2.4f, p - Vector3.up * 1.2f, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), true) == null)
                    NOMaterials.Part(PrimitiveType.Cube, root, p, new Vector3(0.4f, 2.4f, 0.4f), shrineMat);
                NOMaterials.Part(PrimitiveType.Sphere, root, p + Vector3.up * 1.4f, Vector3.one * 0.3f, NOMaterials.Emissive(new Color(0.4f, 1f, 0.85f), 5f));
            }
            var fill = NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.16f, 0f), new Vector3(0.01f, 0.01f, 0.01f), fillMat).transform;
            var beam = NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 16f, 0f), new Vector3(0.9f, 16f, 0.9f), NOMaterials.AdditiveInstance(new Color(0.4f, 1f, 0.85f, 0.18f)));
            beam.layer = NOLayers.IgnoreRaycast;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r.GetComponent<Collider>() != null) Destroy(r.GetComponent<Collider>());
            }
            shrines.Add(new Shrine { t = root, pos = pos, fill = fill, beam = beam.GetComponent<Renderer>() });
        }

        // ------------------------------------------------------------------ update

        // ---- co-op replication
        public void WriteNet(Net.NetWriter w)
        {
            w.Int(ChestPrice);
            w.Byte((byte)Mathf.Min(255, caches.Count));
            for (int i = 0; i < caches.Count && i < 255; i++)
            {
                w.UShort(caches[i].id);
                w.Pos(caches[i].pos);
                w.Bool(caches[i].free);
            }
        }

        public static void ReadNet(ref Net.NetReader r)
        {
            int price = r.Int();
            int n = r.Byte();
            if (Instance != null) Instance.remotePrice = price;
            var ids = new HashSet<ushort>();
            var incoming = new List<(ushort id, Vector3 pos, bool free)>();
            for (int i = 0; i < n; i++) { var e = (r.UShort(), r.Pos(), r.Bool()); incoming.Add(e); ids.Add(e.Item1); }
            var ex = Instance;
            if (ex == null) return;
            for (int i = ex.caches.Count - 1; i >= 0; i--)
                if (!ids.Contains(ex.caches[i].id)) { Destroy(ex.caches[i].t.gameObject); ex.caches.RemoveAt(i); }
            foreach (var e in incoming)
            {
                bool have = false;
                foreach (var c in ex.caches) if (c.id == e.id) { have = true; break; }
                if (!have) ex.caches.Add(new Cache { t = ex.BuildCrate(e.pos, e.free), pos = e.pos, free = e.free, spot = -1, id = e.id });
            }
        }

        // host: a client held [E] on a chest (credits come out of the shared wallet)
        public void HostOpenFor(ushort id, int conn)
        {
            for (int i = 0; i < caches.Count; i++)
            {
                if (caches[i].id != id) continue;
                if (TryOpenCache(caches[i], conn))
                {
                    caches.RemoveAt(i);
                    Net.NONetSession.Instance?.BroadcastWorld(Net.NONetSession.WorldChests);
                }
                return;
            }
        }

        void UpdateClient(NOGame game)
        {
            var player = game.Player;
            if (player == null || player.IsDead) return;
            Vector3 pp = player.transform.position;
            float dt = Time.deltaTime;
            foreach (var c in caches)
            {
                bool near = (c.pos - pp).sqrMagnitude < CacheRadius * CacheRadius;
                if (near && NOInput.InteractHeld)
                {
                    c.hold += dt;
                    if (c.hold >= OpenTime)
                    {
                        int price = c.free ? 0 : ChestPrice;
                        if (game.Credits < price) { NOUI.Instance.Toast($"크레딧 부족 — 상자 {price:N0} CR", NOUI.Red); c.hold = -1.5f; }
                        else { Net.NONetSession.Instance?.SendInteract(2, c.id); c.hold = -2f; }
                    }
                }
                else if (c.hold > 0f) c.hold = 0f;
                else c.hold = Mathf.Min(0f, c.hold + dt);
            }
        }

        void Update()
        {
            var game = NOGame.Instance;
            if (game == null || game.Paused) return;
            if (Net.NONetSession.IsClient) { UpdateClient(game); return; }
            var player = game.Player;
            if (player == null || player.IsDead) return;
            float dt = Time.deltaTime;
            Vector3 pp = player.transform.position;

            // caches: hold [E] next to one
            for (int i = caches.Count - 1; i >= 0; i--)
            {
                var c = caches[i];
                c.t.GetChild(1).localPosition = new Vector3(0f, 0.92f + Mathf.Sin(Time.time * 3f + i) * 0.03f, 0f);
                bool near = (c.pos - pp).sqrMagnitude < CacheRadius * CacheRadius;
                if (near && NOInput.InteractHeld)
                {
                    c.hold += dt;
                    if (c.hold >= OpenTime)
                    {
                        if (TryOpenCache(c))
                        {
                            caches.RemoveAt(i);
                            if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastWorld(Net.NONetSession.WorldChests);
                        }
                        else c.hold = -0.6f;
                    }
                }
                else c.hold = 0f;
            }

            // shrines: charge while standing inside during a wave
            bool wave = game.State == GameState.Wave;
            foreach (var s in shrines)
            {
                // any squad member standing in the ring charges it
                bool inside = false;
                if (!s.used && wave)
                    foreach (var pw in game.Pawns)
                    {
                        if (pw == null || pw.IsDead) continue;
                        Vector3 q = pw.transform.position;
                        if ((new Vector2(s.pos.x - q.x, s.pos.z - q.z)).sqrMagnitude < ShrineRadius * ShrineRadius && Mathf.Abs(s.pos.y - q.y) < 3f) { inside = true; break; }
                    }
                bool meInside = inside && (new Vector2(s.pos.x - pp.x, s.pos.z - pp.z)).sqrMagnitude < ShrineRadius * ShrineRadius;
                s.charge = Mathf.Clamp01(s.charge + (inside ? dt / ShrineTime : -dt / (ShrineTime * 2f)));
                float r = ShrineRadius * 2f * s.charge;
                s.fill.localScale = new Vector3(r, 0.01f, r);
                s.beam.enabled = !s.used;
                if (meInside && Time.time - s.lastToast > 2.5f)
                {
                    s.lastToast = Time.time;
                    NOUI.Instance.Toast($"충전 제단 {Mathf.RoundToInt(s.charge * 100f)}% — 버티세요!", new Color(0.4f, 1f, 0.85f));
                }
                if (s.charge >= 1f && !s.used)
                {
                    s.used = true;
                    s.charge = 0f;
                    game.GrantLevelUp();
                    if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastFx(5, s.pos, 0f, 0f, new Color(0.4f, 1f, 0.85f));
                    NOFx.Instance.Burst(s.pos + Vector3.up, new Color(0.4f, 1f, 0.85f), 60);
                    NOAudio.Instance.PlayUI(NOConfig.Instance.waveClear, 0.9f);
                    NOUI.Instance.Toast("제단 충전 완료 — 무료 강화!  [T]", new Color(0.4f, 1f, 0.85f));
                }
            }
        }

        public bool NearChest(Vector3 p) => NearChestPrice(p) >= 0;

        // -1 = none in reach, 0 = free (elite), otherwise the credit price
        public int NearChestPrice(Vector3 p)
        {
            foreach (var c in caches) if ((c.pos - p).sqrMagnitude < CacheRadius * CacheRadius) return c.free ? 0 : ChestPrice;
            return -1;
        }

        // points of interest for the HUD (position, label, colour)
        public int CollectPois(List<(Vector3 pos, string label, Color color)> into)
        {
            into.Clear();
            string chest = $"CHEST {ChestPrice:N0}";
            // marker budget: every golden chest, but only the three nearest paid chests (the rest is noise)
            var pl = NOGame.Instance.Player;
            Vector3 pp = pl != null ? pl.transform.position : Vector3.zero;
            nearBuf.Clear();
            foreach (var c in caches)
            {
                if (c.free) into.Add((c.pos + Vector3.up * 1.4f, "ELITE CHEST", NORarity.ColorOf(Rarity.Legendary)));
                else nearBuf.Add(c);
            }
            nearBuf.Sort((a, b) => (a.pos - pp).sqrMagnitude.CompareTo((b.pos - pp).sqrMagnitude));
            for (int i = 0; i < nearBuf.Count && i < 3; i++) into.Add((nearBuf[i].pos + Vector3.up * 1.4f, chest, NOMaterials.Amber));
            if (NOGame.Instance.State == GameState.Wave)
                foreach (var s in shrines) if (!s.used) into.Add((s.pos + Vector3.up * 2f, "SHRINE", new Color(0.4f, 1f, 0.85f)));
            return into.Count;
        }
    }
}
