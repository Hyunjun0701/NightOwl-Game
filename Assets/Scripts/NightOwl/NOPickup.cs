using UnityEngine;

namespace NightOwl
{
    public enum PickupKind { Health, Ammo, Credits, Grenade, Exp, Magnet }

    // Floating loot dropped by the infected. Magnetizes toward a nearby player.
    public class NOPickup : MonoBehaviour
    {
        PickupKind kind;
        int amount;
        float life = float.PositiveInfinity;   // loot stays until collected
        public static float MagnetRadius = 5.5f;   // FPS: gems behind you must still come in
        public static readonly System.Collections.Generic.List<NOPickup> All = new System.Collections.Generic.List<NOPickup>();
        bool vacuum;
        float vacuumDelay, vacuumT;
        Vector3 vacuumStart;
        static float lastPickupSfx;
        static int pickupStreak;

        // wave cleared: every drop on the map lifts off and streams into the player
        public static void VacuumAll()
        {
            int i = 0;
            foreach (var p in All.ToArray())
            {
                if (p == null || p.vacuum || p.kind == PickupKind.Magnet) continue;
                p.vacuum = true;
                p.vacuumDelay = 0.25f + i * 0.035f;
                p.life = 999f;
                i++;
            }
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        Vector3 velocity;
        bool grounded;
        Transform visual;
        float bobSeed;

        // Every kill leaves its bounty and experience on the floor - the player has to go and get it.
        public static void DropLoot(Vector3 pos, EnemyKind from, int credits, int exp)
        {
            if (credits > 0) Spawn(pos, PickupKind.Credits, credits);
            if (exp > 0) Spawn(pos, PickupKind.Exp, exp);
            MaybeDrop(pos, from);
        }

        public static void MaybeDrop(Vector3 pos, EnemyKind from)
        {
            float roll = Random.value;
            float bonus = from == EnemyKind.Bruiser || from == EnemyKind.Shielder || from == EnemyKind.Mech ? 2f : from == EnemyKind.Titan ? 10f : 1f;
            if (NOHorde.IsFodder(from)) bonus = 0.12f;   // thousands of fodder kills: keep supply drops special
            if (roll < 0.025f * bonus) Spawn(pos, PickupKind.Health, 20);
            else if (roll < 0.055f * bonus) Spawn(pos, PickupKind.Grenade, 1);
            else if (roll < 0.057f * bonus) Spawn(pos, PickupKind.Magnet, 1);

        }

        // pooled per kind: collected / expired drops are parked and re-armed (hundreds per session in endless mode)
        static readonly System.Collections.Generic.Dictionary<PickupKind, System.Collections.Generic.Stack<NOPickup>> Pool =
            new System.Collections.Generic.Dictionary<PickupKind, System.Collections.Generic.Stack<NOPickup>>();

        public static void ResetPool()
        {
            Pool.Clear();
            byId.Clear();
            nextNetId = 1;
            Spawned = null;
        }

        const int MaxLive = 260;

        void RefreshLabel()
        {
            if (kind == PickupKind.Credits) label.text = "+" + amount + " CR";
            else if (kind == PickupKind.Exp) label.text = "+" + amount + " XP";
            ApplyTier();
        }

        // Megabonk gems: no text on small drops; value reads from colour + size (green, blue, purple, gold)
        static readonly Color[] GemTiers = { new Color(0.45f, 1f, 0.6f), new Color(0.35f, 0.7f, 1f), new Color(0.8f, 0.45f, 1f), new Color(1f, 0.75f, 0.2f) };
        static Material[] gemGlow, gemBody, gemCrystal;
        static Material coinMat;
        // polished gold with a faint glow so coins read at night
        static Material CoinMat
        {
            get
            {
                if (coinMat != null) return coinMat;
                coinMat = new Material(NOMaterials.Lit(new Color(1f, 0.74f, 0.22f), 0.95f, 0.8f)) { name = "Coin Gold" };
                coinMat.EnableKeyword("_EMISSION");
                coinMat.SetColor("_EmissionColor", new Color(0.55f, 0.36f, 0.06f));
                coinMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                return coinMat;
            }
        }
        Renderer[] gemRenderers;
        Light pickupLight;

        void ApplyTier()
        {
            bool big = kind == PickupKind.Exp ? amount >= 60 : kind == PickupKind.Credits ? amount >= 150 : true;
            if (kind == PickupKind.Magnet && pickupLight != null) { pickupLight.range = 5f; pickupLight.intensity = 3f; }
            if (label != null) label.gameObject.SetActive(big);
            if (pickupLight != null) pickupLight.enabled = big;
            if (kind != PickupKind.Exp || gemRenderers == null) return;
            int tier = amount < 20 ? 0 : amount < 60 ? 1 : amount < 200 ? 2 : 3;
            if (gemGlow == null)
            {
                gemGlow = new Material[4];
                gemBody = new Material[4];
                gemCrystal = new Material[4];
                for (int i = 0; i < 4; i++)
                {
                    gemGlow[i] = NOMaterials.Emissive(GemTiers[i], 1.9f);
                    gemBody[i] = NOMaterials.Lit(GemTiers[i] * 0.35f, 0.2f, 0.95f);
                    var m = new Material(NOMaterials.Lit(GemTiers[i] * 0.6f, 0.1f, 0.95f)) { name = "Gem " + i };
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", GemTiers[i] * 1.1f);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    gemCrystal[i] = m;
                }
            }
            if (gemRenderers.Length >= 4)
            {
                gemRenderers[0].sharedMaterial = gemBody[tier];
                gemRenderers[1].sharedMaterial = gemGlow[tier];
                gemRenderers[3].sharedMaterial = gemGlow[tier];
            }
            else foreach (var r in gemRenderers) r.sharedMaterial = gemCrystal[tier];   // model gem: one glassy, glowing crystal
            visual.localScale = Vector3.one * (0.8f + tier * 0.3f);
            if (label != null) label.color = GemTiers[tier];
            if (pickupLight != null) pickupLight.color = GemTiers[tier];
        }

        // ---- network identity (host assigns ids; clients mirror)
        public ushort NetId { get; private set; }
        public PickupKind Kind => kind;
        public int Amount => amount;
        static ushort nextNetId = 1;
        static readonly System.Collections.Generic.Dictionary<ushort, NOPickup> byId = new System.Collections.Generic.Dictionary<ushort, NOPickup>();
        public static event System.Action<NOPickup> Spawned;
        public static NOPickup Find(ushort id) => byId.TryGetValue(id, out var p) && p != null && p.gameObject.activeSelf ? p : null;

        // client: a drop the host announced
        public static void SpawnRemote(ushort id, Vector3 pos, PickupKind kind, int amount)
        {
            var p = Take(kind);
            p.Activate(pos, amount);
            p.NetId = id;
            byId[id] = p;
        }

        public static void RemoveRemote(ushort id)
        {
            var p = Find(id);
            if (p != null) p.Release();
        }

        // host: a client touched this drop
        public void CollectedRemotely(byte slot, Net.NONetSession net)
        {
            net.Loot.Grant(kind, amount, slot, net);
            net.BroadcastLootGone(NetId);
            Release();
        }

        public static void Spawn(Vector3 pos, PickupKind kind, int amount)
        {
            // endless runs: never let uncollected loot pile up without bound (oldest drop expires)
            // co-op clients never roll loot themselves: every drop comes from the host
            if (Net.NONetSession.IsClient) return;
            if (kind == PickupKind.Credits || kind == PickupKind.Exp)
            {
                // horde kills: drops landing on an existing pile merge into one bigger gem / coin stack
                bool full = All.Count >= MaxLive;
                NOPickup best = null;
                float bd = full ? 36f : 2.4f * 2.4f;
                foreach (var o in All)
                {
                    if (o == null || o.kind != kind || o.vacuum) continue;
                    float d = (o.transform.position - pos).sqrMagnitude;
                    if (d < bd) { bd = d; best = o; }
                }
                if (best != null)
                {
                    best.amount += amount;
                    best.RefreshLabel();
                    if (best.visual != null) best.visual.localScale = Vector3.one * Mathf.Min(1.5f, 1f + Mathf.Sqrt(best.amount) * 0.06f);
                    return;
                }
            }
            var p = Take(kind);
            p.Activate(pos, amount);
            p.NetId = 0;
            if (Net.NONetSession.IsHost)
            {
                p.NetId = nextNetId++;
                if (nextNetId == 0) nextNetId = 1;
                byId[p.NetId] = p;
                Spawned?.Invoke(p);
            }
        }

        static NOPickup Take(PickupKind kind)
        {
            NOPickup p = null;
            if (Pool.TryGetValue(kind, out var stack))
                while (stack.Count > 0 && p == null) p = stack.Pop();
            if (p == null)
            {
                var go = new GameObject("Pickup " + kind);
                go.layer = NOLayers.IgnoreRaycast;
                p = go.AddComponent<NOPickup>();
                p.kind = kind;
                p.Build();
            }
            return p;
        }

        void Activate(Vector3 pos, int value)
        {
            transform.position = pos;
            if (visual != null) visual.localScale = Vector3.one;
            amount = value;
            life = float.PositiveInfinity;
            vacuum = false;
            vacuumDelay = vacuumT = 0f;
            grounded = false;
            velocity = new Vector3(Random.Range(-1.6f, 1.6f), 3.5f, Random.Range(-1.6f, 1.6f));
            bobSeed = Random.value * 10f;
            visual.localPosition = Vector3.zero;
            visual.gameObject.SetActive(true);
            if (trail != null) trail.enabled = false;
            if (kind == PickupKind.Credits) label.text = "+" + value + " CR";
            else if (kind == PickupKind.Exp) label.text = "+" + value + " XP";
            ApplyTier();
            gameObject.SetActive(true);
        }

        void Release()
        {
            if (NetId != 0)
            {
                byId.Remove(NetId);
                // host: expiry also removes the client copies
                if (Net.NONetSession.IsHost && gameObject.activeSelf && life <= 0f) Net.NONetSession.Instance?.BroadcastLootGone(NetId);
                NetId = 0;
            }
            gameObject.SetActive(false);
            if (!Pool.TryGetValue(kind, out var stack)) Pool[kind] = stack = new System.Collections.Generic.Stack<NOPickup>();
            stack.Push(this);
        }

        TrailRenderer trail;

        TMPro.TextMeshPro label;

        void Build()
        {
            var lgo = new GameObject("Label");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = Vector3.up * 0.45f;
            label = lgo.AddComponent<TMPro.TextMeshPro>();
            label.font = NOUI.Font;
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.fontSize = 2.2f;
            label.outlineWidth = 0.3f;
            label.outlineColor = new Color32(0, 0, 0, 230);
            label.rectTransform.sizeDelta = new Vector2(3f, 1f);
            label.text = kind == PickupKind.Credits ? $"+{amount} CR" : kind == PickupKind.Exp ? $"+{amount} XP" : kind == PickupKind.Health ? "HP" : kind == PickupKind.Ammo ? "AMMO" : kind == PickupKind.Magnet ? "MAGNET" : "GRENADE";
            label.color = kind == PickupKind.Credits ? new Color(1f, 0.85f, 0.25f) : kind == PickupKind.Exp ? new Color(0.45f, 1f, 0.85f) : kind == PickupKind.Health ? new Color(0.3f, 1f, 0.5f) : kind == PickupKind.Ammo ? NOMaterials.Cyan : kind == PickupKind.Magnet ? new Color(1f, 0.3f, 0.35f) : NOMaterials.Amber;
            label.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (kind == PickupKind.Exp) lgo.transform.localPosition = Vector3.up * 0.75f; // stack XP label above CR
            Color c = kind == PickupKind.Health ? new Color(0.2f, 1f, 0.45f) : kind == PickupKind.Ammo ? NOMaterials.Cyan : kind == PickupKind.Grenade ? NOMaterials.Amber : kind == PickupKind.Exp ? new Color(0.45f, 1f, 0.85f) : kind == PickupKind.Magnet ? new Color(1f, 0.25f, 0.3f) : new Color(1f, 0.85f, 0.2f);
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var glow = NOMaterials.Emissive(c, 1.7f);
            var dark = NOMaterials.Lit(NOMaterials.Gunmetal, 0.8f, 0.6f);
            // real prop models where the library has them (falls back to the old primitive builds below)
            Transform model = null;
            switch (kind)
            {
                case PickupKind.Health: model = NOModels.Spawn("Medkit", visual, 0.55f, Vector3.zero, Quaternion.Euler(0f, 25f, 0f)); break;
                case PickupKind.Grenade: model = NOModels.Spawn("Grenade", visual, 0.42f, Vector3.zero, Quaternion.Euler(0f, 0f, 20f)); break;
                case PickupKind.Exp: model = NOModels.Spawn("GemGreen", visual, 0.5f, Vector3.up * 0.3f, Quaternion.identity); break;
                case PickupKind.Credits:
                    // 0.30 m: at 0.42 (and up to 0.8 m once piles merged) a coin by the feet filled a corner of the screen
                    model = NOModels.Spawn("Coin", visual, 0.3f, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), false, m => CoinMat);
                    break;
            }
            if (model != null)
            {
                if (kind == PickupKind.Exp) gemRenderers = model.GetComponentsInChildren<Renderer>();
                foreach (var t in GetComponentsInChildren<Transform>()) t.gameObject.layer = NOLayers.IgnoreRaycast;
            }
            else switch (kind)
            {
                case PickupKind.Health:
                    NOMaterials.Part(PrimitiveType.Cube, visual, Vector3.zero, new Vector3(0.5f, 0.5f, 0.08f), dark);
                    NOMaterials.Part(PrimitiveType.Cube, visual, Vector3.zero, new Vector3(0.36f, 0.11f, 0.12f), glow);
                    NOMaterials.Part(PrimitiveType.Cube, visual, Vector3.zero, new Vector3(0.11f, 0.36f, 0.12f), glow);
                    break;
                case PickupKind.Ammo:
                    NOMaterials.Part(PrimitiveType.Cube, visual, Vector3.zero, new Vector3(0.4f, 0.26f, 0.26f), dark);
                    NOMaterials.Part(PrimitiveType.Cube, visual, new Vector3(0f, 0.14f, 0f), new Vector3(0.42f, 0.03f, 0.28f), glow);
                    break;
                case PickupKind.Grenade:
                    NOMaterials.Part(PrimitiveType.Sphere, visual, Vector3.zero, Vector3.one * 0.3f, dark);
                    NOMaterials.Part(PrimitiveType.Cylinder, visual, Vector3.zero, new Vector3(0.32f, 0.02f, 0.32f), glow);
                    break;
                case PickupKind.Magnet:
                    // red horseshoe magnet with silver tips, slowly spinning
                    var red = NOMaterials.Lit(new Color(0.85f, 0.08f, 0.1f), 0.5f, 0.7f);
                    var tip = NOMaterials.Lit(new Color(0.85f, 0.88f, 0.92f), 0.95f, 0.85f);
                    NOMaterials.Part(PrimitiveType.Cube, visual, new Vector3(0f, -0.14f, 0f), new Vector3(0.42f, 0.12f, 0.12f), red);
                    NOMaterials.Part(PrimitiveType.Cube, visual, new Vector3(-0.15f, 0.04f, 0f), new Vector3(0.12f, 0.3f, 0.12f), red);
                    NOMaterials.Part(PrimitiveType.Cube, visual, new Vector3(0.15f, 0.04f, 0f), new Vector3(0.12f, 0.3f, 0.12f), red);
                    NOMaterials.Part(PrimitiveType.Cube, visual, new Vector3(-0.15f, 0.24f, 0f), new Vector3(0.125f, 0.1f, 0.125f), tip);
                    NOMaterials.Part(PrimitiveType.Cube, visual, new Vector3(0.15f, 0.24f, 0f), new Vector3(0.125f, 0.1f, 0.125f), tip);
                    NOMaterials.Part(PrimitiveType.Cylinder, visual, Vector3.up * -0.3f, new Vector3(0.6f, 0.01f, 0.6f), glow);
                    visual.localScale = Vector3.one * 1.3f;
                    break;
                case PickupKind.Exp:
                    // green-cyan crystal shard
                    NOMaterials.Part(PrimitiveType.Cube, visual, Vector3.up * 0.3f, new Vector3(0.16f, 0.34f, 0.16f), NOMaterials.Lit(new Color(0.1f, 0.5f, 0.45f), 0.2f, 0.95f), new Vector3(0f, 45f, 0f));
                    NOMaterials.Part(PrimitiveType.Cube, visual, Vector3.up * 0.3f, new Vector3(0.1f, 0.4f, 0.1f), glow, new Vector3(0f, 45f, 0f));
                    NOMaterials.Part(PrimitiveType.Cube, visual, Vector3.up * 0.3f, new Vector3(0.07f, 0.07f, 0.07f), NOMaterials.Emissive(new Color(0.8f, 1f, 0.95f), 2f), new Vector3(45f, 45f, 0f));
                    NOMaterials.Part(PrimitiveType.Cylinder, visual, Vector3.up * 0.02f, new Vector3(0.24f, 0.01f, 0.24f), NOMaterials.Emissive(c, 0.5f));
                    break;
                default:
                    // gold credit coin standing on its edge
                    NOMaterials.Part(PrimitiveType.Cylinder, visual, Vector3.zero, new Vector3(0.36f, 0.035f, 0.36f), NOMaterials.Lit(new Color(1f, 0.72f, 0.2f), 0.95f, 0.75f), new Vector3(90f, 0f, 0f));
                    NOMaterials.Part(PrimitiveType.Cylinder, visual, Vector3.zero, new Vector3(0.4f, 0.02f, 0.4f), glow, new Vector3(90f, 0f, 0f));
                    NOMaterials.Part(PrimitiveType.Cube, visual, new Vector3(0f, 0f, 0.04f), new Vector3(0.08f, 0.2f, 0.02f), NOMaterials.Lit(new Color(0.3f, 0.2f, 0.02f), 0.9f, 0.6f));
                    break;
            }
            if (kind == PickupKind.Exp && gemRenderers == null) gemRenderers = visual.GetComponentsInChildren<Renderer>();
            // XP / credits drop by the hundred in a horde: their glow comes from the emissive material, no light each
            if (kind != PickupKind.Exp && kind != PickupKind.Credits)
            {
                var l = pickupLight = gameObject.AddComponent<Light>();
                l.color = c;
                l.range = 2.5f;
                l.intensity = 1.5f;
                l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForceVertex;
            }
            foreach (var t in GetComponentsInChildren<Transform>()) t.gameObject.layer = NOLayers.IgnoreRaycast;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f)
            {
                Release();
                return;
            }
            // co-op: drops fly to the nearest living player; the label always faces the local camera
            var game = NOGame.Instance;
            var local = game.Player;
            var player = game.NearestPlayer(transform.position, out _) ?? local;
            // drops fly into the hip, not the chest: a chest target brought every arc down through eye level
            Vector3 target = player.transform.position + Vector3.up * 0.6f;
            // drops flying in to be collected pass right under the eye: shrink them out there, otherwise a coin filled
            // the screen as a flat orange disc, a gem's bloom washed the whole view green and their trails drew
            // bright wedges. Shrinking starts 2.5 m out because merged gems and coins still covered a quarter of
            // the view at 1.4 m. Drops already flying in shrink from 4 m out: vacuum arcs come down from above
            // and still showed a coin the size of a hubcap at 2 m.
            // The downed camera lies at floor level, so floor loot gets the wide range too (it loomed behind the result screen).
            float dist = Vector3.Distance(transform.position, target);
            bool wide = vacuum || local.IsDead || (!player.IsDead && dist < MagnetRadius);
            float fit = Mathf.Clamp01((Vector3.Distance(local.Cam.transform.position, transform.position) - 0.9f) / (wide ? 3.1f : 1.6f));
            float cur = transform.localScale.x;
            if (fit < 1f || cur < 1f)
            {
                // shrinking follows at once (an eased shrink lagged a 16 m/s drop right into the lens);
                // only regrowing is eased, so leaving the wide range never pops
                float s = fit < cur ? fit : Mathf.MoveTowards(cur, fit, dt * 5f);
                transform.localScale = Vector3.one * s;
                if (trail != null) trail.widthMultiplier = s;
            }
            if (vacuum)
            {
                if (vacuumDelay > 0f)
                {
                    vacuumDelay -= dt;
                    // little hop in place before taking off
                    visual.localPosition = Vector3.up * Mathf.Abs(Mathf.Sin(vacuumDelay * 12f)) * 0.25f;
                    if (vacuumDelay <= 0f)
                    {
                        vacuumStart = transform.position;
                        if (trail == null)
                        {
                            trail = gameObject.AddComponent<TrailRenderer>();
                            // thin streaks: at 0.18 m a jackpot's coins drew solid orange columns like flames
                            trail.time = 0.2f;
                            trail.startWidth = 0.08f;
                            trail.endWidth = 0f;
                            var c = label != null ? label.color : Color.white;
                            trail.sharedMaterial = NOMaterials.AdditiveInstance(new Color(c.r, c.g, c.b, 0.7f));
                            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                        trail.Clear();
                        trail.enabled = true;
                    }
                    return;
                }
                vacuumT += dt * Mathf.Lerp(0.9f, 2.2f, vacuumT);
                float k = Mathf.Clamp01(vacuumT);
                float ease = k * k * (3f - 2f * k);
                Vector3 mid = Vector3.Lerp(vacuumStart, target, 0.5f) + Vector3.up * (3f + Vector3.Distance(vacuumStart, target) * 0.15f);
                // quadratic bezier arc toward the (moving) player
                Vector3 a = Vector3.Lerp(vacuumStart, mid, ease), b = Vector3.Lerp(mid, target, ease);
                transform.position = Vector3.Lerp(a, b, ease);
                visual.Rotate(0f, 900f * dt, 0f, Space.World);
                if (k >= 1f) Collect(player);
                return;
            }
            if (!player.IsDead && dist < MagnetRadius)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, dt * Mathf.Lerp(16f, 6f, dist / MagnetRadius));
                if (dist < 1.1f) Collect(player);
                return;
            }
            if (!grounded)
            {
                velocity.y -= 18f * dt;
                Vector3 step = velocity * dt;
                if (Physics.Raycast(transform.position, step.normalized, out var hit, step.magnitude + 0.25f, NOArena.FloorMask, QueryTriggerInteraction.Ignore))
                {
                    transform.position = hit.point + Vector3.up * 0.45f;
                    grounded = true;
                }
                else transform.position += step;
            }
            visual.localPosition = Vector3.up * Mathf.Sin(Time.time * 3f + bobSeed) * 0.1f;
            if (label != null)
            {
                var cam = local.Cam.transform;
                float d = Vector3.Distance(cam.position, transform.position);
                label.enabled = d < 16f && !local.IsDead;   // no loot callouts over the death / result view
                if (label.enabled)
                {
                    label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.position);
                    label.transform.localScale = Vector3.one * Mathf.Clamp(d * 0.09f, 0.5f, 1.6f);
                }
            }
            visual.Rotate(0f, 90f * dt, 0f, Space.World);

        }

        // apply a reward to a local player (single player, host, or a Grant message on a client)
        public static void GrantLocal(PickupKind kind, int amount, NOPlayer player)
        {
            var game = NOGame.Instance;
            switch (kind)
            {
                case PickupKind.Health:
                    player.Heal(amount);
                    NOUI.Instance.Toast($"+{amount} HP", new Color(0.3f, 1f, 0.5f));
                    break;
                case PickupKind.Ammo:
                    player.Weapons.AddAmmoPack();
                    NOUI.Instance.Toast("탄약 보급", NOMaterials.Cyan);
                    break;
                case PickupKind.Grenade:
                    player.Weapons.Grenades = Mathf.Min(player.Weapons.MaxGrenades, player.Weapons.Grenades + amount);
                    NOUI.Instance.Toast("+1 수류탄", NOMaterials.Amber);
                    break;
                case PickupKind.Exp:
                    game.AddExp(amount);
                    break;
                case PickupKind.Magnet:
                    VacuumAll();
                    NOUI.Instance.Toast("자석 — 주변 전리품 전부 흡수!", new Color(1f, 0.35f, 0.4f));
                    NOComms.Instance?.SayOnce("magnet", Speaker.Mina, "자석이다! 떨어진 경험치랑 크레딧이 전부 너한테 빨려가.", 1);
                    NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(Rarity.Rare), 0.7f, 1.2f);
                    break;
                default:
                    game.AddCredits(amount);
                    NOUI.Instance.CreditPopup(amount);
                    break;
            }
        }

        void Collect(NOPlayer player)
        {
            var net = Net.NONetSession.Instance;
            if (Net.NONetSession.IsClient)
            {
                // ask the host; the reward arrives as a Grant message
                if (NetId != 0) net.RequestLoot(NetId);
            }
            else if (Net.NONetSession.IsHost && NetId != 0)
            {
                net.Loot.Grant(kind, amount, net.LocalSlot, net);
                net.BroadcastLootGone(NetId);
            }
            else GrantLocal(kind, amount, player);
            if (NOTime.Now - lastPickupSfx > 0.045f)
            {
                // consecutive pickups climb a scale (resets after a short gap) - the Megabonk gem hoover
                pickupStreak = NOTime.Now - lastPickupSfx < 0.6f ? Mathf.Min(pickupStreak + 1, 24) : 0;
                lastPickupSfx = NOTime.Now;
                float pitch = 1f + pickupStreak * 0.045f;
                NOAudio.Instance.PlayUIPitched(NOConfig.Instance.pickup, kind == PickupKind.Exp ? 0.28f : 0.5f, pitch);
            }
            Release();
        }
    }
}
