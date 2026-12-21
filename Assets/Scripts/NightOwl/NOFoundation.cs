using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // ======================================================================
    // Data: enemy definitions (enum = key, numbers live in one table).
    // Kept as a plain table so a ScriptableObject / network-synced config can replace it later.
    // ======================================================================
    // Per-player combat modifiers (perks, class passives). Team-wide economy/turret modifiers stay on NOGame.
    public class PlayerStats
    {
        public float damageMult = 1f, fireRateMult = 1f, reloadMult = 1f, moveMult = 1f, headshotMult = 2f;
        public float lifeOnKill;
        public float abilityCooldownRate = 1f;
        // Megabonk-style item stats
        public float critChance = 0.05f, critMult = 2f, luck, xpMult = 1f, skillHaste = 1f, armor, explodeOnKill, chainOnHit;
        public int extraJumps;
        public float jumpMult = 1f;
        // tomes: shared axes every auto skill reads
        public float areaMult = 1f;          // radius / range of auto skills
        public int projBonus;                // extra drones, blades, missiles, bolts, chain jumps
        // items: status inflictors (chance on a weapon hit) and skill igniter
        public float burnOnHit, shockOnHit, chillOnHit, skillBurn, bleedOnCrit;
        // items: status payoffs
        public float vsShocked, vsFrozen, vsBurning, burnKillBlast, shockKillChain, bleedKillHeal, burnSpread;
        // items: procs and conditionals
        public float execute, berserk, airborne, eliteHunter, closeRange, adrenaline, soulHarvest;
        public float thorns, shieldEvery, regen;
    }

    [System.Flags]
    public enum EnemyAffix { None = 0, Armored = 1, Frenzied = 2, Volatile = 4 }

    public struct EnemyDef
    {
        public float maxHealth, speed, damage, attackInterval, scale;
        public int bounty, exp;
        public Color skinTint, eyeColor;
    }

    public static class EnemyDefs
    {
        // indexed by (int)EnemyKind: Walker, Runner, Bruiser, Titan
        static readonly EnemyDef[] Table =
        {
            new EnemyDef { maxHealth = 88f, speed = 3.4f, damage = 12f, attackInterval = 1.2f, scale = 1f, bounty = 22, exp = 10,
                skinTint = new Color(0.8f, 0.8f, 0.8f), eyeColor = new Color(1f, 0.08f, 0.05f) },
            new EnemyDef { maxHealth = 52f, speed = 6.6f, damage = 9f, attackInterval = 0.85f, scale = 0.9f, bounty = 26, exp = 12,
                skinTint = new Color(0.55f, 0.75f, 0.85f), eyeColor = new Color(0.1f, 1f, 1f) },
            new EnemyDef { maxHealth = 560f, speed = 2.6f, damage = 26f, attackInterval = 1.6f, scale = 1.45f, bounty = 80, exp = 35,
                skinTint = new Color(0.9f, 0.55f, 0.35f), eyeColor = new Color(1f, 0.55f, 0.05f) },
            new EnemyDef { maxHealth = 4800f, speed = 2.1f, damage = 55f, attackInterval = 2.0f, scale = 2.3f, bounty = 600, exp = 150,
                skinTint = new Color(0.7f, 0.35f, 0.8f), eyeColor = new Color(1f, 0.1f, 0.9f) },
            // Crawler: low, fast skittering husk
            new EnemyDef { maxHealth = 44f, speed = 5.4f, damage = 8f, attackInterval = 0.7f, scale = 0.62f, bounty = 18, exp = 9,
                skinTint = new Color(0.6f, 0.65f, 0.5f), eyeColor = new Color(1f, 0.9f, 0.1f) },
            // Spitter: keeps its distance and lobs acid
            new EnemyDef { maxHealth = 78f, speed = 3.0f, damage = 11f, attackInterval = 2.4f, scale = 1.0f, bounty = 30, exp = 14,
                skinTint = new Color(0.45f, 0.7f, 0.35f), eyeColor = new Color(0.4f, 1f, 0.2f) },
            // Exploder: swollen, runs at you and bursts
            new EnemyDef { maxHealth = 60f, speed = 4.4f, damage = 40f, attackInterval = 1f, scale = 1.12f, bounty = 28, exp = 14,
                skinTint = new Color(0.9f, 0.55f, 0.3f), eyeColor = new Color(1f, 0.5f, 0.05f) },
            // Shielder: riot slab in front, shoot it from the side / head
            new EnemyDef { maxHealth = 300f, speed = 2.9f, damage = 20f, attackInterval = 1.4f, scale = 1.25f, bounty = 55, exp = 24,
                skinTint = new Color(0.5f, 0.6f, 0.75f), eyeColor = new Color(0.3f, 0.7f, 1f) },
            // Leaper: pounces from ~10 m
            new EnemyDef { maxHealth = 82f, speed = 4.2f, damage = 16f, attackInterval = 1.0f, scale = 0.9f, bounty = 32, exp = 15,
                skinTint = new Color(0.6f, 0.45f, 0.8f), eyeColor = new Color(0.8f, 0.3f, 1f) },
            // ---- horde layer -------------------------------------------------------------
            // Husk: shambling fodder, the bulk of every wave
            new EnemyDef { maxHealth = 70f, speed = 3.0f, damage = 6f, attackInterval = 1.3f, scale = 0.98f, bounty = 2, exp = 3,
                skinTint = new Color(0.7f, 0.7f, 0.7f), eyeColor = new Color(1f, 0.1f, 0.06f) },
            // Spider: low, fast skitterer
            new EnemyDef { maxHealth = 42f, speed = 4.9f, damage = 4f, attackInterval = 0.9f, scale = 0.5f, bounty = 1, exp = 2,
                skinTint = new Color(0.5f, 0.4f, 0.4f), eyeColor = new Color(1f, 0.25f, 0.1f) },
            // Bat: erratic flyer, flies over everything
            new EnemyDef { maxHealth = 30f, speed = 5.4f, damage = 4f, attackInterval = 1.0f, scale = 0.42f, bounty = 1, exp = 2,
                skinTint = new Color(0.4f, 0.3f, 0.45f), eyeColor = new Color(1f, 0.2f, 0.5f) },
            // Hound: infected dog, sprints and lunges
            new EnemyDef { maxHealth = 80f, speed = 6.2f, damage = 7f, attackInterval = 0.9f, scale = 0.6f, bounty = 2, exp = 3,
                skinTint = new Color(0.5f, 0.45f, 0.42f), eyeColor = new Color(1f, 0.3f, 0.05f) },
            // Sentry: security robot, stops at range and fires bolts
            new EnemyDef { maxHealth = 280f, speed = 2.6f, damage = 10f, attackInterval = 2.1f, scale = 0.95f, bounty = 30, exp = 16,
                skinTint = new Color(0.6f, 0.6f, 0.65f), eyeColor = new Color(1f, 0.15f, 0.1f) },
            // Drone: hovering gun drone, strafes and shoots from above
            new EnemyDef { maxHealth = 150f, speed = 3.8f, damage = 8f, attackInterval = 1.8f, scale = 0.62f, bounty = 30, exp = 15,
                skinTint = new Color(0.6f, 0.6f, 0.65f), eyeColor = new Color(1f, 0.15f, 0.1f) },
            // Mech: walking tank, bolt bursts + stomp (mini-boss)
            new EnemyDef { maxHealth = 2600f, speed = 2.1f, damage = 14f, attackInterval = 2.4f, scale = 1.75f, bounty = 180, exp = 60,
                skinTint = new Color(0.6f, 0.5f, 0.45f), eyeColor = new Color(1f, 0.2f, 0.05f) },
            // Stalker: tall mutant, dashes in for heavy hits
            new EnemyDef { maxHealth = 320f, speed = 4.6f, damage = 16f, attackInterval = 0.9f, scale = 1.15f, bounty = 36, exp = 18,
                skinTint = new Color(0.4f, 0.55f, 0.55f), eyeColor = new Color(0.3f, 1f, 0.8f) },
            // Wraith: glitching skull, dives at you and bursts
            new EnemyDef { maxHealth = 95f, speed = 6.4f, damage = 22f, attackInterval = 1f, scale = 0.75f, bounty = 20, exp = 12,
                skinTint = new Color(0.7f, 0.9f, 1f), eyeColor = new Color(0.3f, 1f, 0.9f) },
        };

        public static int Count => Table.Length;
        public static ref readonly EnemyDef Get(EnemyKind kind) => ref Table[(int)kind];
        public const float SpeedMult = 1.1f;   // global pace (user: "a little faster")
    }

    // ======================================================================
    // Event bus: gameplay raises facts, presentation / economy / net layers subscribe.
    // (In multiplayer the host raises these and replicates them to clients.)
    // ======================================================================
    public struct EnemyKilledInfo
    {
        public NOEnemy enemy;
        public EnemyKind kind;
        public Vector3 position;
        public bool byPlayer, headshot;
        public int bounty, exp;
    }

    public static class GameEvents
    {
        public static event Action<NOEnemy> EnemySpawned;
        public static event Action<EnemyKilledInfo> EnemyKilled;

        public static void RaiseEnemySpawned(NOEnemy e) => EnemySpawned?.Invoke(e);
        public static void RaiseEnemyKilled(in EnemyKilledInfo info) => EnemyKilled?.Invoke(info);

        // static events outlive a scene reload: drop every subscriber when a new game boots
        public static void Reset()
        {
            EnemySpawned = null;
            EnemyKilled = null;
        }
    }

    // ======================================================================
    // Pools
    // ======================================================================

    // Reusable enemies per kind: building a voxel zombie (model + ~40 cubes + colliders) is the most
    // expensive thing the game does, so dead ones are parked and re-armed instead of destroyed.
    public static class NOEnemyPool
    {
        static readonly Dictionary<EnemyKind, Stack<NOEnemy>> free = new Dictionary<EnemyKind, Stack<NOEnemy>>();
        static readonly Stack<ushort> freeIds = new Stack<ushort>();
        static readonly Dictionary<ushort, NOEnemy> live = new Dictionary<ushort, NOEnemy>();   // net id -> enemy (host)
        static ushort nextId = 1;
        static Transform root;

        public static int Created { get; private set; }
        public static int Reused { get; private set; }

        public static void Reset()
        {
            free.Clear();
            freeIds.Clear();
            live.Clear();
            nextId = 1;
            root = null;
            Created = Reused = 0;
        }

        static Stack<NOEnemy> StackFor(EnemyKind kind)
        {
            if (!free.TryGetValue(kind, out var s)) free[kind] = s = new Stack<NOEnemy>();
            return s;
        }

        public static Transform Root
        {
            get
            {
                if (root == null) root = new GameObject("Enemy Pool").transform;
                return root;
            }
        }

        public static bool TryTake(EnemyKind kind, out NOEnemy e)
        {
            var s = StackFor(kind);
            while (s.Count > 0)
            {
                e = s.Pop();
                if (e != null) { Reused++; return true; }
            }
            e = null;
            return false;
        }

        public static void Return(NOEnemy e)
        {
            if (e == null) return;
            e.gameObject.SetActive(false);
            StackFor(e.Kind).Push(e);
        }

        public static void CountCreated() => Created++;

        // compact ids for network replication (ushort fits 65k live objects)
        public static ushort AllocId(NOEnemy owner)
        {
            ushort id = freeIds.Count > 0 ? freeIds.Pop() : nextId++;
            live[id] = owner;
            return id;
        }

        public static void FreeId(ushort id)
        {
            if (id == 0) return;
            live.Remove(id);
            freeIds.Push(id);
        }

        public static NOEnemy Find(ushort id) => live.TryGetValue(id, out var e) ? e : null;

        public static int FreeCount(EnemyKind kind) => StackFor(kind).Count;
    }

    // Physics cubes for shattered voxel bodies (reused, capped).
    public static class NODebrisPool
    {
        const int Max = 260;
        static readonly Stack<NODebris> free = new Stack<NODebris>();
        static int live;
        public static int Live => live;
        static Mesh[] chunks;
        static int created;

        // gore / rubble pieces: jagged, flat-shaded lumps (distorted icosahedra) instead of unit cubes
        static Mesh[] BuildChunks()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var baseV = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] tris = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                           3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var rng = new System.Random(5);
            var meshes = new Mesh[6];
            for (int m = 0; m < meshes.Length; m++)
            {
                var v = new Vector3[baseV.Length];
                Vector3 squash = new Vector3(0.7f + (float)rng.NextDouble() * 0.6f, 0.55f + (float)rng.NextDouble() * 0.5f, 0.7f + (float)rng.NextDouble() * 0.6f);
                for (int i = 0; i < v.Length; i++)
                    v[i] = Vector3.Scale(baseV[i].normalized * (0.35f + (float)rng.NextDouble() * 0.2f), squash);
                var fv = new Vector3[tris.Length];
                var ft = new int[tris.Length];
                for (int i = 0; i < tris.Length; i++) { fv[i] = v[tris[i]]; ft[i] = i; }
                var mesh = new Mesh { name = "Chunk " + m, vertices = fv, triangles = ft };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                meshes[m] = mesh;
            }
            return meshes;
        }
        static Transform root;

        public static void Reset()
        {
            free.Clear();
            live = 0;
            root = null;
        }

        public static NODebris Take()
        {
            while (free.Count > 0)
            {
                var d = free.Pop();
                if (d == null) continue;
                live++;
                d.gameObject.SetActive(true);
                return d;
            }
            if (live >= Max) return null;
            if (chunks == null) chunks = BuildChunks();
            if (root == null) root = new GameObject("Debris Pool").transform;
            var go = new GameObject("Debris");
            go.transform.SetParent(root, false);
            go.layer = NOLayers.DeadEnemy;
            go.AddComponent<MeshFilter>().sharedMesh = chunks[created++ % chunks.Length];
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<SphereCollider>().radius = 0.45f;
            var rb = go.AddComponent<Rigidbody>();
            rb.solverIterations = 2;
            rb.solverVelocityIterations = 1;
            rb.mass = 0.3f;
            rb.linearDamping = 0.4f;
            live++;
            return go.AddComponent<NODebris>();
        }

        public static void Return(NODebris d)
        {
            live--;
            d.gameObject.SetActive(false);
            free.Push(d);
        }
    }

    // Rent/return scratch sets so hitscan, explosions and chain lightning don't allocate per shot
    // (a stack, not a single set, because an explosion can kill a titan whose death explodes again).
    public static class NOScratch
    {
        static readonly Stack<HashSet<NOEnemy>> sets = new Stack<HashSet<NOEnemy>>();

        public static HashSet<NOEnemy> RentSet() => sets.Count > 0 ? sets.Pop() : new HashSet<NOEnemy>();

        public static void Return(HashSet<NOEnemy> s)
        {
            if (s == null) return;
            s.Clear();
            sets.Push(s);
        }
    }
}

namespace NightOwl
{
    // One loop drives the whole horde (instead of N MonoBehaviour.Update calls). Iterates backwards so an
    // enemy removed during its own tick (fell out of the world) doesn't skip another one.
    public class NOEnemySystem : MonoBehaviour
    {
        int frame;

        void Update()
        {
            var game = NOGame.Instance;
            if (game == null) return;
            var alive = game.Alive;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            frame++;
            long t0 = NOPerf.Now;
            NOSpatialGrid.Rebuild(alive, NOArena.MapHalf);
            NOEnemy.ResetPathBudget();
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                if (i >= alive.Count) continue;
                var e = alive[i];
                if (e != null && !e.IsDead) e.Tick(dt, frame);
            }
            NOPerf.Add(ref NOPerf.Enemy, NOPerf.Ms(t0));
        }
    }
}

namespace NightOwl
{
    // Uniform grid over the map rebuilt once per frame with a counting sort (CSR layout):
    //   cellStart[c] .. cellStart[c+1] indexes a flat item array sorted by cell.
    // O(n) rebuild, zero allocations, neighbour queries only touch the few cells under the radius.
    public static class NOSpatialGrid
    {
        const float Cell = 4f;
        static float originX, originZ;
        static int w, h;
        static int[] cellStart = new int[1];
        static int[] cursor = new int[1];
        static NOEnemy[] items = new NOEnemy[256];
        static NOEnemy[] sorted = new NOEnemy[256];
        static int[] itemCell = new int[256];
        static int itemCount;

        public static int Count => itemCount;

        public static void Rebuild(List<NOEnemy> alive, float mapHalf)
        {
            float extent = mapHalf + 12f;
            int size = Mathf.CeilToInt(extent * 2f / Cell);
            if (size != w)
            {
                w = h = size;
                cellStart = new int[w * h + 1];
                cursor = new int[w * h];
            }
            originX = originZ = -extent;
            if (items.Length < alive.Count)
            {
                int cap = Mathf.NextPowerOfTwo(alive.Count);
                items = new NOEnemy[cap];
                sorted = new NOEnemy[cap];
                itemCell = new int[cap];
            }
            System.Array.Clear(cellStart, 0, cellStart.Length);
            // pass 1: bucket index per enemy + counts
            int n = 0;
            for (int i = 0; i < alive.Count; i++)
            {
                var e = alive[i];
                if (e == null || e.IsDead) continue;
                int c = CellOf(e.transform.position);
                itemCell[n] = c;
                items[n] = e;
                cellStart[c + 1]++;
                n++;
            }
            // pass 2: prefix sum -> start offset of every cell
            for (int c = 0; c < w * h; c++) cellStart[c + 1] += cellStart[c];
            System.Array.Copy(cellStart, cursor, w * h);
            // pass 3: scatter into cell order
            for (int i = 0; i < n; i++) sorted[cursor[itemCell[i]]++] = items[i];
            var tmp = items;
            items = sorted;
            sorted = tmp;
            itemCount = n;
        }

        static int CellOf(Vector3 p)
        {
            int x = Mathf.Clamp((int)((p.x - originX) / Cell), 0, w - 1);
            int z = Mathf.Clamp((int)((p.z - originZ) / Cell), 0, h - 1);
            return x + z * w;
        }

        // enemies whose XZ position lies within `radius` of `p` (callers apply their own 3D / LOS checks)
        public static int Query(Vector3 p, float radius, NOEnemy[] results)
        {
            if (w == 0 || itemCount == 0) return 0;
            int x0 = Mathf.Clamp((int)((p.x - radius - originX) / Cell), 0, w - 1);
            int x1 = Mathf.Clamp((int)((p.x + radius - originX) / Cell), 0, w - 1);
            int z0 = Mathf.Clamp((int)((p.z - radius - originZ) / Cell), 0, h - 1);
            int z1 = Mathf.Clamp((int)((p.z + radius - originZ) / Cell), 0, h - 1);
            float r2 = radius * radius;
            int found = 0;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = x + z * w;
                    for (int k = cellStart[c]; k < cellStart[c + 1]; k++)
                    {
                        var e = items[k];
                        if (e == null || e.IsDead) continue;
                        Vector3 d = e.transform.position - p;
                        if (d.x * d.x + d.z * d.z > r2) continue;
                        results[found++] = e;
                        if (found >= results.Length) return found;
                    }
                }
            return found;
        }
    }
}

namespace NightOwl
{
    // Spitter acid glob: ballistic arc, splashes on impact, hurts pawns (host / single player only)
    public class NOAcid : MonoBehaviour
    {
        Vector3 vel;
        float damage, life = 3f;
        static Material mat;

        public static void Launch(Vector3 from, Vector3 target, float damage)
        {
            if (mat == null) mat = NOMaterials.Emissive(new Color(0.4f, 1f, 0.2f), 3f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "Acid Glob";
            go.layer = NOLayers.IgnoreRaycast;
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 0.35f;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var a = go.AddComponent<NOAcid>();
            a.damage = damage;
            // flight time grows with distance; solve for the launch velocity under gravity
            Vector3 d = target - from;
            float t = Mathf.Clamp(d.magnitude / 14f, 0.45f, 1.3f);
            a.vel = d / t - 0.5f * Physics.gravity * t;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            Vector3 p = transform.position;
            vel += Physics.gravity * dt;
            Vector3 next = p + vel * dt;
            bool hit = Physics.Linecast(p, next, out var h, NOArena.FloorMask, QueryTriggerInteraction.Ignore);
            foreach (var pw in NOGame.Instance.Pawns)
                if (pw != null && !pw.IsDead && (pw.transform.position + Vector3.up - next).sqrMagnitude < 0.9f * 0.9f) { hit = true; break; }
            transform.position = next;
            if (hit || life <= 0f)
            {
                Vector3 c = hit ? next : p;
                NOFx.Instance.Burst(c, new Color(0.4f, 1f, 0.2f), 14);
                foreach (var pw in NOGame.Instance.Pawns)
                    if (pw != null && !pw.IsDead && (pw.transform.position + Vector3.up - c).sqrMagnitude < 2f * 2f) pw.TakeDamage(damage, c);
                Destroy(gameObject);
            }
        }
    }
}
