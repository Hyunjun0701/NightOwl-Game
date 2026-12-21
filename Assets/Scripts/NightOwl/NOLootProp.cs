using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace NightOwl
{
    // Megabonk "pots": breakable street props that spill loot. Vending machines hug the walls, barrels and
    // neon crates sit along the kerbs, red barrels blow up (environmental kills). Host / single player only.
    public class NOLootProp : MonoBehaviour
    {
        public enum Kind { Vending, Barrel, RedBarrel, NeonCrate }
        public Kind PropKind => kind;

        public static readonly List<NOLootProp> All = new List<NOLootProp>();
        public static int Broken { get; private set; }
        public const int Target = 64;

        Kind kind;
        float hp;
        public ushort Id { get; private set; }
        static ushort nextId = 1;
        Renderer[] parts;
        float flash;
        Material[][] baseMats;
        static readonly Dictionary<int, Material[]> flashArrays = new Dictionary<int, Material[]>();
        Color tint;

        static readonly Color[] Neon = { new Color(0.1f, 0.9f, 1f), new Color(1f, 0.2f, 0.7f), new Color(1f, 0.62f, 0.15f), new Color(0.4f, 1f, 0.55f) };
        static Material body, dark, steel, redPaint, hazard, white;
        static readonly Dictionary<Color, Material> glow = new Dictionary<Color, Material>();

        static Material Glow(Color c, float i = 2.4f)
        {
            if (!glow.TryGetValue(c, out var m)) glow[c] = m = NOMaterials.Emissive(c, i);
            return m;
        }

        public static void ResetAll()
        {
            All.Clear();
            Broken = 0;
        }

        // ------------------------------------------------------------------ placement
        public static void Populate(int target)
        {
            if (Net.NONetSession.IsClient) return;
            var game = NOGame.Instance;
            Vector3 core = game.Arena != null ? game.Arena.CorePosition : Vector3.zero;
            All.RemoveAll(p => p == null);
            int guard = 0;
            var batchRoot = new GameObject("Loot Props").transform;
            int blockMask = Physics.DefaultRaycastLayers & ~(1 << NOLayers.Player) & ~NOLayers.EnemyMask & ~(1 << NOLayers.IgnoreRaycast);
            while (All.Count < target && guard++ < target * 30)
            {
                bool roof = Random.value < 0.22f;
                var probe = new Vector3(Random.Range(-92f, 92f), roof ? 12.5f : 0.5f, Random.Range(-92f, 92f));
                if (!NavMesh.SamplePosition(probe, out var hit, 3f, NavMesh.AllAreas)) continue;
                Vector3 q = hit.position;
                if ((q - core).sqrMagnitude < 16f * 16f) continue;
                if (!NavMesh.FindClosestEdge(q, out var edge, NavMesh.AllAreas) || edge.distance > 2.5f) continue;
                Vector3 n = edge.normal; n.y = 0f;
                if (n.sqrMagnitude < 0.01f) continue;
                n.Normalize();
                var kind = PickKind();
                Vector3 pos = edge.position + n * (kind == Kind.Vending ? 0.45f : 0.6f);
                bool crowded = false;
                foreach (var o in All) if (o != null && (o.transform.position - pos).sqrMagnitude < 5.5f * 5.5f) { crowded = true; break; }
                if (crowded) continue;
                if (Physics.CheckCapsule(pos + Vector3.up * 0.5f, pos + Vector3.up * 1.7f, 0.42f, blockMask, QueryTriggerInteraction.Ignore)) continue;
                Spawn(kind, pos, Quaternion.LookRotation(n) * Quaternion.Euler(0f, kind == Kind.Vending ? 0f : Random.Range(0f, 360f), 0f)).transform.SetParent(batchRoot, true);
            }
            // one draw per material for the whole batch (props only get hidden / destroyed, never moved)
            if (batchRoot.childCount > 0) StaticBatchingUtility.Combine(batchRoot.gameObject);
            else Destroy(batchRoot.gameObject);
        }

        static Kind PickKind()
        {
            float r = Random.value;
            return r < 0.3f ? Kind.Vending : r < 0.6f ? Kind.Barrel : r < 0.75f ? Kind.RedBarrel : Kind.NeonCrate;
        }

        static void EnsureMats()
        {
            if (body != null) return;
            body = NOMaterials.Lit(new Color(0.12f, 0.13f, 0.17f), 0.55f, 0.55f);
            dark = NOMaterials.Lit(new Color(0.04f, 0.045f, 0.06f), 0.4f, 0.4f);
            steel = NOMaterials.Lit(new Color(0.32f, 0.34f, 0.38f), 0.85f, 0.6f);
            redPaint = NOMaterials.Lit(new Color(0.55f, 0.07f, 0.06f), 0.4f, 0.55f);
            hazard = NOMaterials.Lit(new Color(0.85f, 0.65f, 0.1f), 0.3f, 0.5f);
            white = NOMaterials.Lit(new Color(0.8f, 0.82f, 0.86f), 0.2f, 0.6f);
        }

        public static NOLootProp Spawn(Kind kind, Vector3 pos, Quaternion rot, ushort id = 0)
        {
            EnsureMats();
            var go = new GameObject("Loot Prop " + kind);
            go.transform.SetPositionAndRotation(pos, rot);
            var p = go.AddComponent<NOLootProp>();
            p.kind = kind;
            if (id == 0) { id = nextId++; if (nextId == 0) nextId = 1; }
            p.Id = id;
            var t = go.transform;
            var bc = go.AddComponent<BoxCollider>();
            Color c = Neon[Random.Range(0, Neon.Length)];
            p.tint = kind == Kind.RedBarrel ? new Color(1f, 0.3f, 0.1f) : c;
            // real models (Quaternius CC0 kits + a CC-BY vending machine); primitives only if a model is missing
            Transform model = null;
            switch (kind)
            {
                // the cube-modelled machine (2.22 m with its antenna) faces -Z; turn it to face out of the wall
                case Kind.Vending: model = NOModels.Spawn("VendingMachine", t, 2.22f, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), true); break;
                case Kind.Barrel: model = NOModels.Spawn("Prop_Barrel_Large", t, 1.05f, Vector3.zero, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), true); break;
                case Kind.RedBarrel: model = NOModels.Spawn("ExplosiveBarrel", t, 1.1f, Vector3.zero, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), true); break;
                default: model = NOModels.Spawn(Random.value < 0.5f ? "Prop_Crate3" : "Prop_Crate4", t, 0.85f, Vector3.zero, Quaternion.Euler(0f, Random.Range(0, 4) * 90f, 0f), true); break;
            }
            if (model != null)
            {
                p.hp = kind == Kind.Vending ? 55f : kind == Kind.RedBarrel ? 12f : kind == Kind.Barrel ? 22f : 18f;
                var bounds = new Bounds(t.position + Vector3.up * 0.5f, Vector3.zero);
                bool first = true;
                foreach (var r in model.GetComponentsInChildren<Renderer>()) { if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds); }
                bc.center = t.InverseTransformPoint(bounds.center);
                bc.size = bounds.size;
            }
            else switch (kind)
            {
                case Kind.Vending:
                    p.hp = 55f;
                    bc.center = new Vector3(0f, 0.95f, 0f); bc.size = new Vector3(0.95f, 1.9f, 0.75f);
                    NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.95f, 0f), new Vector3(0.95f, 1.9f, 0.75f), body);
                    NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(-0.1f, 1.12f, 0.36f), new Vector3(0.62f, 1.2f, 0.04f), Glow(c, 1.6f));
                    for (int row = 0; row < 3; row++)
                        for (int col = 0; col < 3; col++)
                            NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(-0.3f + col * 0.2f, 0.75f + row * 0.36f, 0.39f), new Vector3(0.12f, 0.2f, 0.04f), Glow(Neon[(row + col) % Neon.Length], 1.2f));
                    NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0.33f, 1.15f, 0.38f), new Vector3(0.16f, 0.5f, 0.03f), dark);
                    NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.25f, 0.38f), new Vector3(0.7f, 0.18f, 0.04f), dark);
                    NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0f, 1.86f, 0.36f), new Vector3(0.9f, 0.1f, 0.06f), Glow(c, 3f));
                    break;
                case Kind.Barrel:
                case Kind.RedBarrel:
                    bool red = kind == Kind.RedBarrel;
                    p.hp = red ? 12f : 22f;
                    bc.center = new Vector3(0f, 0.5f, 0f); bc.size = new Vector3(0.62f, 1f, 0.62f);
                    NOMaterials.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 0.5f, 0.6f), red ? redPaint : steel);
                    NOMaterials.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.3f, 0f), new Vector3(0.62f, 0.03f, 0.62f), red ? hazard : dark);
                    NOMaterials.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.72f, 0f), new Vector3(0.62f, 0.03f, 0.62f), red ? Glow(new Color(1f, 0.25f, 0.1f), 3f) : Glow(c, 2f));
                    NOMaterials.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.0f, 0f), new Vector3(0.5f, 0.01f, 0.5f), dark);
                    if (red) NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.52f, 0.3f), new Vector3(0.22f, 0.22f, 0.02f), hazard, new Vector3(0f, 0f, 45f));
                    break;
                default:
                    p.hp = 18f;
                    bc.center = new Vector3(0f, 0.32f, 0f); bc.size = new Vector3(0.7f, 0.64f, 0.7f);
                    NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.32f, 0f), new Vector3(0.7f, 0.64f, 0.7f), dark);
                    foreach (var e in new[] { -1f, 1f })
                    {
                        NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.32f, 0.36f * e), new Vector3(0.5f, 0.06f, 0.02f), Glow(c, 2.6f));
                        NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0.36f * e, 0.32f, 0f), new Vector3(0.02f, 0.06f, 0.5f), Glow(c, 2.6f));
                    }
                    NOMaterials.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.66f, 0f), new Vector3(0.74f, 0.05f, 0.74f), white);
                    break;
            }
            p.parts = go.GetComponentsInChildren<Renderer>();
            foreach (var r in p.parts)
            {
                var col = r.GetComponent<Collider>();
                if (col != null) Destroy(col);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            p.baseMats = new Material[p.parts.Length][];
            for (int i = 0; i < p.parts.Length; i++) p.baseMats[i] = p.parts[i].sharedMaterials;
            All.Add(p);
            return p;
        }

        // ------------------------------------------------------------------ damage
        static Material flashMat;

        public void Hit(float damage, Vector3 dir)
        {
            if (hp <= 0f) return;
            hp -= damage;
            if (hp <= 0f)
            {
                // co-op client: break it locally right away, the host spills the loot
                if (Net.NONetSession.IsClient) { Break(dir, false); Net.NONetSession.Instance?.SendInteract(0, Id); }
                else Break(dir, true);
                return;
            }
            flash = 0.08f;
            if (flashMat == null) flashMat = NOMaterials.Emissive(Color.white, 1.5f);
            foreach (var r in parts)
            {
                int n = r.sharedMaterials.Length;
                if (!flashArrays.TryGetValue(n, out var fa)) { fa = new Material[n]; for (int k = 0; k < n; k++) fa[k] = flashMat; flashArrays[n] = fa; }
                r.sharedMaterials = fa;
            }
        }

        void Update()
        {
            if (flash <= 0f) return;
            flash -= Time.deltaTime;
            if (flash <= 0f)
                for (int i = 0; i < parts.Length; i++) parts[i].sharedMaterials = baseMats[i];
        }

        public static void DamageRadius(Vector3 center, float radius, float damage)
        {
            float r2 = radius * radius;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var p = All[i];
                if (p == null) continue;
                Vector3 d = p.transform.position + Vector3.up * 0.5f - center;
                if (d.sqrMagnitude < r2) p.Hit(damage, d.normalized);
            }
        }

        static float lastBreakSfx;

        // ---- co-op replication
        public static void WriteNet(Net.NetWriter w)
        {
            All.RemoveAll(p => p == null);
            w.UShort((ushort)All.Count);
            foreach (var p in All)
            {
                w.UShort(p.Id);
                w.Byte((byte)p.kind);
                w.Pos(p.transform.position);
                w.Angle(p.transform.eulerAngles.y);
            }
        }

        public static void ReadNet(ref Net.NetReader r)
        {
            foreach (var p in All) if (p != null) Destroy(p.gameObject);
            All.Clear();
            int n = r.UShort();
            var batchRoot = new GameObject("Loot Props").transform;
            for (int i = 0; i < n; i++)
            {
                ushort id = r.UShort();
                var kind = (Kind)r.Byte();
                Vector3 pos = r.Pos();
                float yaw = r.Angle();
                Spawn(kind, pos, Quaternion.Euler(0f, yaw, 0f), id).transform.SetParent(batchRoot, true);
            }
            if (batchRoot.childCount > 0) StaticBatchingUtility.Combine(batchRoot.gameObject);
        }

        static NOLootProp Find(ushort id)
        {
            foreach (var p in All) if (p != null && p.Id == id) return p;
            return null;
        }

        // host: a client broke one
        public static void HostBreak(ushort id)
        {
            var p = Find(id);
            if (p != null && p.hp > 0f) { p.hp = 0f; p.Break(Vector3.up, true); }
        }

        // client: the host broke one
        public static void RemoteBroken(ushort id)
        {
            var p = Find(id);
            if (p != null) { p.hp = 0f; p.Break(Vector3.up, false); }
        }

        void Break(Vector3 dir, bool authoritative)
        {
            Broken++;
            All.Remove(this);
            if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastFx(3, transform.position, Id, 0f, tint);
            Vector3 c = transform.position + Vector3.up * 0.6f;
            // shrapnel: jagged chunks in the prop's own materials burst out of its volume
            var box = GetComponent<BoxCollider>();
            Vector3 size = box != null ? box.size : Vector3.one * 0.8f;
            int pieces = kind == Kind.Vending ? 12 : 8;
            for (int i = 0; i < pieces; i++)
            {
                var d = NODebrisPool.Take();
                if (d == null) break;
                var mats = baseMats[i % baseMats.Length];
                var m = mats.Length > 0 ? mats[Random.Range(0, mats.Length)] : null;
                Vector3 local = (box != null ? box.center : Vector3.up * 0.5f) + Vector3.Scale(Random.insideUnitSphere * 0.5f, size);
                Vector3 wp = transform.TransformPoint(local);
                Vector3 push = (wp - transform.position).normalized * Random.Range(2f, 4f) + dir * Random.Range(2f, 5f) + Vector3.up * Random.Range(2f, 4.5f);
                d.Launch(wp, Random.rotation, Vector3.one * Random.Range(0.18f, 0.34f) * (kind == Kind.Vending ? 1.4f : 1f), m, push, Random.insideUnitSphere * 10f, Random.Range(1f, 1.6f));
            }
            NOFx.Instance.Burst(c, tint, 24);
            NOFx.Instance.Impact(c, -dir, false);
            if (Time.time - lastBreakSfx > 0.05f)
            {
                lastBreakSfx = Time.time;
                NOAudio.Instance.PlayAt(NOSynth.Shatter(), c, 0.75f, Random.Range(0.85f, 1.15f), 1f, 40f);
            }
            if (!authoritative)
            {
                if (kind == Kind.RedBarrel) NOFx.Instance.Explosion(c, 4.5f);
                Destroy(gameObject);
                return;
            }
            int wave = Mathf.Max(1, NOGame.Instance.WaveIndex + 1);
            switch (kind)
            {
                case Kind.Vending:
                    for (int i = 0; i < 3; i++) NOPickup.Spawn(c, PickupKind.Credits, 6 + wave * 3);
                    for (int i = 0; i < 2; i++) NOPickup.Spawn(c, PickupKind.Exp, 6 + wave * 2);
                    Bonus(c, 0.06f, 0.08f);
                    break;
                case Kind.Barrel:
                    NOPickup.Spawn(c, PickupKind.Exp, 8 + wave * 3);
                    NOPickup.Spawn(c, PickupKind.Credits, 5 + wave * 2);
                    Bonus(c, 0.03f, 0.05f);
                    break;
                case Kind.RedBarrel:
                    NODamage.Source = "폭발 드럼통";
                    NOCombat.Explode(c, 4.5f, 90f + wave * 15f, true);
                    NOPickup.Spawn(c, PickupKind.Exp, 6 + wave * 2);
                    break;
                default:
                    for (int i = 0; i < 4; i++) NOPickup.Spawn(c, PickupKind.Credits, 5 + wave * 2);
                    Bonus(c, 0.05f, 0.04f);
                    break;
            }
            Destroy(gameObject);
        }

        static void Bonus(Vector3 c, float magnet, float health)
        {
            float r = Random.value;
            if (r < magnet) NOPickup.Spawn(c, PickupKind.Magnet, 1);
            else if (r < magnet + health) NOPickup.Spawn(c, PickupKind.Health, 20);
            else if (r < magnet + health + 0.04f) NOPickup.Spawn(c, PickupKind.Grenade, 1);
        }
    }
}
