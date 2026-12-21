using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace NightOwl
{
    public class NOHitbox : MonoBehaviour
    {
        public NOEnemy enemy;
        public bool isHead;
    }

    // Route-following infected. Walks its gate route (gate -> ramp -> level 2 -> core platform),
    // diverts to the player or turrets when they are close, attacks with animation-timed hits.
    public class NOEnemy : MonoBehaviour
    {
        public EnemyKind Kind { get; private set; }
        public float MaxHealth { get; private set; }
        public float Health { get; private set; }
        public bool IsDead { get; private set; }
        public int Bounty { get; private set; }
        public int ExpValue { get; private set; }
        public float Health01 => Health / MaxHealth;
        public Vector3 AimPoint => transform.position + Vector3.up * height * 0.6f;
        public Vector3 HeadPoint => headHitbox != null ? headHitbox.position : transform.position + Vector3.up * height * 0.92f;
        Transform headHitbox;

        CharacterController controller;
        Animator animator;
        Transform model;
        Vector3[] route;
        int waypoint;
        float speed;
        float damage;
        float attackInterval;
        float attackRange;
        float height;
        float attackTimer;
        float verticalVelocity;
        float stuckTimer;
        Vector3 lastProgressPos;
        int stuckStrikes;
        float retargetTimer;
        Component target; // NOPlayer, NOTurret or NOCore
        Renderer[] renderers;
        MaterialPropertyBlock mpb;
        float flash;
        float growlTimer;
        float slowTimer;
        Transform healthBar;
        Transform healthFill;
        float lastHitTime = -99f;
        bool attacking;
        Color skinTint;

        // ---- horde layer (instanced body, flow-field steering, no CharacterController / Animator)
        bool lite;
        NOBakedArch arch;
        float animT, groundY, hover, dieT = -1f, lungeT, bobPhase;
        int animClip;
        float bodyRadius = 0.4f;
        public bool Lite => lite;
        // jackpot fodder: gold body, tougher, bursts into a fountain of loot
        public bool Golden { get; private set; }
        public void MakeGolden()
        {
            Golden = true;
            MaxHealth *= 3f;
            Health = MaxHealth;
            speed *= 1.25f;
        }
        public float HeadRadius { get; private set; } = 0.2f;
        float liteAtkT = -1f;
        bool liteAtkHit;
        public bool Fodder { get; private set; }
        static float lastLiteDeathSfx, lastLiteGore, lastLiteRiseFx, lastLiteGrowl;

        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int AttackHash = Animator.StringToHash("Attack");
        static readonly int DieHash = Animator.StringToHash("Die");
        static readonly int AttackVariantHash = Animator.StringToHash("AttackVariant");

        // pooled: re-arms a parked enemy of the same kind, builds a new one only when the pool is empty
        public static NOEnemy Create(EnemyKind kind, Vector3 position, Vector3[] route, float healthScale, int startWaypoint = 1)
        {
            if (!NOEnemyPool.TryTake(kind, out var e)) e = BuildNew(kind, position);
            e.Activate(position, route, healthScale * NOGame.HeatHp, 0);
            e.waypoint = Mathf.Clamp(startWaypoint, 1, route != null ? route.Length : 1);
            return e;
        }

        // ---------------------------------------------------------------- network replica (client side)
        public bool Replica { get; private set; }
        public bool IsAttacking => attacking;
        public ushort NetIdAtDeath { get; private set; }
        Vector3 netPos;
        float netYaw;
        bool netAttack;

        public static NOEnemy CreateReplica(EnemyKind kind, ushort id, Vector3 position, float yaw)
        {
            if (!NOEnemyPool.TryTake(kind, out var e)) e = BuildNew(kind, position);
            e.Activate(position, null, 1f, id);
            e.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            e.netPos = position;
            e.netYaw = yaw;
            NOGame.Instance.RegisterReplica(e);
            return e;
        }

        public void PushReplicaState(Vector3 pos, float yaw, float hp01, byte flags)
        {
            netPos = pos;
            netYaw = yaw;
            float hp = Mathf.Max(0.001f, hp01) * MaxHealth;
            if (hp < Health - 0.5f) { lastHitTime = Time.time; healthBar.gameObject.SetActive(true); }
            Health = hp;
            bool atk = (flags & 1) != 0;
            if (atk && !netAttack && animator != null) { animator.SetInteger(AttackVariantHash, Random.Range(0, 2)); animator.SetTrigger(AttackHash); }
            netAttack = atk;
            var affix = (EnemyAffix)(flags >> 1);
            if (affix != Affix && affix != EnemyAffix.None) MakeElite(affix);
        }

        void TickReplica(float dt)
        {
            Vector3 before = transform.position;
            transform.position = Vector3.Lerp(transform.position, netPos, Mathf.Min(1f, dt * 10f));
            if ((transform.position - netPos).sqrMagnitude > 25f) transform.position = netPos;   // teleport / resync
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, netYaw, 0f), Mathf.Min(1f, dt * 10f));
            float v = (transform.position - before).magnitude / Mathf.Max(0.0001f, dt);
            if (animator != null) animator.SetFloat(SpeedHash, v / Mathf.Max(0.01f, speed) * (Kind == EnemyKind.Runner ? 1.5f : Kind == EnemyKind.Walker ? 0.75f : 0.6f), 0.15f, dt);
        }

        public void ReplicaDie(bool killed)
        {
            if (IsDead) return;
            IsDead = true;
            NOGame.Instance.OnEnemyRemoved(this);
            FinishDeath(transform.forward * -1f, killed);
            if (killed) GameEvents.RaiseEnemyKilled(new EnemyKilledInfo { enemy = this, kind = Kind, position = transform.position, byPlayer = true, bounty = 0, exp = ExpValue });
        }

        // builds a body and parks it straight in the pool (spreads the build cost over the title screen)
        public static void Prewarm(EnemyKind kind)
        {
            var e = BuildNew(kind, new Vector3(0f, -500f, 0f));
            NOEnemyPool.Return(e);
        }

        static NOEnemy BuildNew(EnemyKind kind, Vector3 position)
        {
            var go = new GameObject("Infected " + kind);
            go.layer = NOLayers.Enemy;
            go.transform.position = position;
            var e = go.AddComponent<NOEnemy>();
            e.Build(kind);
            NOEnemyPool.CountCreated();
            return e;
        }

        // network-ready identity: compact id + generation so stale references can be detected
        public ushort NetId { get; private set; }
        public EnemyAffix Affix { get; private set; }
        static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");

        // endless-mode elites: tougher / faster / explosive variants, gold outline
        public void MakeElite(EnemyAffix affix)
        {
            Affix = affix;
            if ((affix & EnemyAffix.Armored) != 0) { MaxHealth *= 1.8f; Health = MaxHealth; }
            if ((affix & EnemyAffix.Frenzied) != 0) speed *= 1.35f;
            Bounty = Mathf.RoundToInt(Bounty * 1.8f);
            ExpValue = Mathf.RoundToInt(ExpValue * 1.8f);
            Color gold = (affix & EnemyAffix.Volatile) != 0 ? new Color(1f, 0.45f, 0.05f) : new Color(1f, 0.85f, 0.15f);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(OutlineColorId, gold);
                r.SetPropertyBlock(mpb);
            }
            healthBar.gameObject.SetActive(true);
        }
        public int Generation { get; private set; }
        public int AliveIndex = -1;
        Transform[] allTransforms;
        int[] baseLayers;
        Renderer[] voxelRenderers;

        // ---- one-time construction (model, voxel body, hitboxes, health bar)
        void Build(EnemyKind kind)
        {
            Kind = kind;
            ref readonly var def = ref EnemyDefs.Get(kind);
            float scale = def.scale;
            Color eyeColor = def.eyeColor;
            skinTint = def.skinTint;
            damage = def.damage * NOGame.HeatDmg;
            attackInterval = def.attackInterval;
            Bounty = def.bounty;
            ExpValue = def.exp;
            scale *= 0.85f;
            height = 1.8f * scale;
            attackRange = 1.5f + 0.5f * scale;
            if (NOHorde.IsHorde(kind)) { BuildHorde(kind, scale, eyeColor); return; }

            controller = gameObject.AddComponent<CharacterController>();
            // collision body never smaller than a crouching human, so small runners can't crawl under ramps
            float bodyH = Mathf.Max(height, 1.5f);
            controller.height = bodyH;
            controller.radius = Mathf.Max(0.35f * scale, 0.3f);
            controller.center = new Vector3(0f, bodyH * 0.5f, 0f);
            controller.stepOffset = 0.45f;
            controller.slopeLimit = 55f;
            controller.skinWidth = 0.05f;
            controller.minMoveDistance = 0f;
            bodyRadius = controller.radius;

            var cfg = NOConfig.Instance;
            bool human = cfg.zombieBodies != null && cfg.zombieBodies.Length > 0 && cfg.zombieController != null && !NOGame.HasArg("-voxel");
            if (human)
            {
                // rigged Quaternius humanoid wearing the zombie clips (retargeted through Mecanim)
                var prefab = PickBody(cfg.zombieBodies, kind);
                var m = Instantiate(prefab, transform);
                m.name = "Model";
                model = m.transform;
                model.localPosition = Vector3.zero;
                model.localRotation = Quaternion.identity;
                model.localScale = Vector3.one;
                var rs = m.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    float h = Mathf.Max(0.1f, b.size.y);
                    model.localScale = Vector3.one * (height / h);
                }
                modelScale = scale;
                animator = m.GetComponent<Animator>();
                if (animator == null) animator = m.AddComponent<Animator>();
                animator.runtimeAnimatorController = kind == EnemyKind.Crawler && cfg.crawlerController != null ? cfg.crawlerController : cfg.zombieController;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                animator.SetFloat("Offset", Random.value);
                foreach (var r in m.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = ZombieMaterial(kind, mats[i], eyeColor);
                    r.sharedMaterials = mats;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
                }
            }
            else if (cfg.enemyModel != null)
            {
                var m = Instantiate(cfg.enemyModel, transform);
                m.name = "Model";
                model = m.transform;
                model.localPosition = Vector3.zero;
                model.localRotation = Quaternion.identity;
                model.localScale = Vector3.one * scale * 0.2f;
                modelScale = scale;
                foreach (var mb in m.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var rb in m.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
                var legacy = m.GetComponent<Animation>();
                if (legacy != null) Destroy(legacy);
                animator = m.GetComponent<Animator>();
                if (animator == null) animator = m.AddComponent<Animator>();
                animator.runtimeAnimatorController = cfg.enemyAnimator;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.SetFloat("Offset", Random.value);
                animator.speed = 1f;
            }
            else
            {
                var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(capsule.GetComponent<Collider>());
                capsule.transform.SetParent(transform, false);
                capsule.transform.localPosition = Vector3.up * height * 0.5f;
                capsule.transform.localScale = new Vector3(0.7f, height * 0.5f, 0.7f) * 1f;
                model = capsule.transform;
            }

            Vector3 voxelHead = Vector3.zero;
            float voxelHeadSize = 0f;
            bool voxel = !human && !NOGame.HasArg("-no-voxel") && NOVoxelBody.Build(animator, kind, eyeColor, out voxelHead, out voxelHeadSize);
            foreach (var t in GetComponentsInChildren<Transform>()) t.gameObject.layer = NOLayers.Enemy;
            renderers = GetComponentsInChildren<Renderer>();
            // hordes are big: only the titan casts shadows (GPU instancing handles the rest)
            if (kind != EnemyKind.Titan)
                foreach (var r in renderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mpb = new MaterialPropertyBlock();
            if (!voxel && !human) foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = SkinMaterial(kind, mats[i], skinTint, eyeColor);
                r.sharedMaterials = mats;
            }

            // Head hitbox + glowing eyes
            Transform head = FindBone(transform, "Character1_Head") ?? FindBone(transform, "Head");
            var headGo = new GameObject("Head Hitbox");
            headGo.layer = NOLayers.Enemy;
            if (head != null) headGo.transform.SetParent(head, false);
            else
            {
                headGo.transform.SetParent(transform, false);
                headGo.transform.localPosition = Vector3.up * height * 0.9f;
            }
            var headCol = headGo.AddComponent<SphereCollider>();
            headCol.isTrigger = true;
            headCol.radius = head != null ? 0.15f / Mathf.Max(0.01f, head.lossyScale.x) : 0.2f;
            if (voxel && head != null)
            {
                headGo.transform.position = voxelHead;
                headCol.radius = voxelHeadSize * 0.6f / Mathf.Max(0.0001f, headGo.transform.lossyScale.x);
            }
            headHitbox = headGo.transform;
            var hb = headGo.AddComponent<NOHitbox>();
            hb.isHead = true;
            foreach (var box in GetComponentsInChildren<NOHitbox>(true)) box.enemy = this;
            // kinematic body so dozens of animated trigger hitboxes move cheaply
            var body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            navPath = new NavMeshPath();
            if (head != null && !voxel && !human) BuildEyes(head, eyeColor, kind);
            if (human)
            {
                // real body hitbox (the character controller alone is a loose pill)
                var bodyGo = new GameObject("Body Hitbox");
                bodyGo.layer = NOLayers.Enemy;
                bodyGo.transform.SetParent(transform, false);
                var cap = bodyGo.AddComponent<CapsuleCollider>();
                cap.isTrigger = true;
                cap.height = height * 0.92f;
                cap.radius = Mathf.Max(0.28f * scale, 0.26f);
                cap.center = new Vector3(0f, height * 0.46f, 0f);
                bodyGo.AddComponent<NOHitbox>().enemy = this;
                if (head != null && (kind == EnemyKind.Titan || kind == EnemyKind.Bruiser))
                {
                    var lightGo = new GameObject("Eye Glow");
                    lightGo.transform.SetParent(head, false);
                    var l = lightGo.AddComponent<Light>();
                    l.color = eyeColor;
                    l.range = kind == EnemyKind.Titan ? 7f : 3.5f;
                    l.intensity = 2.5f;
                    l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForceVertex;
                }
            }
            else if (head != null && (kind == EnemyKind.Titan || kind == EnemyKind.Bruiser))
            {
                var lightGo = new GameObject("Eye Glow");
                lightGo.transform.SetParent(headGo.transform, false);
                var l = lightGo.AddComponent<Light>();
                l.color = eyeColor;
                l.range = kind == EnemyKind.Titan ? 7f : 3.5f;
                l.intensity = 2.5f;
                l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForceVertex;
            }

            BuildHealthBar();
            // cache hierarchy data once: death/respawn never walk the hierarchy again
            allTransforms = GetComponentsInChildren<Transform>(true);
            baseLayers = new int[allTransforms.Length];
            for (int i = 0; i < allTransforms.Length; i++) baseLayers[i] = allTransforms[i].gameObject.layer;
            renderers = GetComponentsInChildren<Renderer>(true);
            var vox = new System.Collections.Generic.List<Renderer>();
            foreach (var r in renderers) if (r.gameObject.name == "Voxel") vox.Add(r);
            voxelRenderers = vox.ToArray();
        }

        // ---- burrow rise + per-kind specials
        float rise = 1f;
        float specialCd;
        bool slamming, enraged, hurried;

        // ---------------------------------------------------------------- status effects (host simulates)
        //  burn  : damage over time            shock : takes extra damage, chains on kill
        //  chill : stacks slow -> 3 stacks freeze (full stop)   bleed : damage over time from crits
        //  stun  : full stop (tesla / shockwave evolutions)
        float burnT, burnDps, shockT, chillT, frozenT, bleedT, bleedDps, stunT, dotTick, statusFx;
        int chill;
        public bool Burning => burnT > 0f;
        public bool Shocked => shockT > 0f;
        public bool Frozen => frozenT > 0f;
        public bool Bleeding => bleedT > 0f;
        public bool Disabled => frozenT > 0f || stunT > 0f;
        public static bool InDot;   // DoT ticks don't proc on-hit effects again

        public void ApplyBurn(float dps, float duration = 3f) { if (IsDead) return; burnDps = Mathf.Max(burnDps, dps); burnT = Mathf.Max(burnT, duration); }
        public void ApplyShock(float duration = 2.5f) { if (IsDead) return; shockT = Mathf.Max(shockT, duration); }
        public void ApplyBleed(float dps, float duration = 3f) { if (IsDead) return; bleedDps = Mathf.Max(bleedDps, dps); bleedT = Mathf.Max(bleedT, duration); }
        public void Stun(float duration) { if (IsDead || Kind == EnemyKind.Titan) return; stunT = Mathf.Max(stunT, duration); }
        public void ApplyChill(int stacks = 1)
        {
            if (IsDead) return;
            chill = Mathf.Min(3, chill + stacks);
            chillT = 3f;
            if (chill >= 3 && frozenT <= 0f)
            {
                frozenT = Kind == EnemyKind.Titan ? 0.6f : 1.6f;
                chill = 0;
                NOFx.Instance.Burst(AimPoint, new Color(0.6f, 0.9f, 1f), 14);
            }
        }

        void ClearStatus() { burnT = shockT = chillT = frozenT = bleedT = stunT = 0f; chill = 0; burnDps = bleedDps = 0f; }

        // returns true when the enemy can't act this tick
        bool TickStatus(float dt)
        {
            burnT -= dt; shockT -= dt; frozenT -= dt; bleedT -= dt; stunT -= dt;
            if (chillT > 0f) { chillT -= dt; if (chillT <= 0f) chill = 0; }
            dotTick -= dt;
            if (dotTick <= 0f && (burnT > 0f || bleedT > 0f))
            {
                dotTick = 0.5f;
                InDot = true;
                try
                {
                    if (burnT > 0f) { NODamage.Source = "화상"; TakeDamage(burnDps * 0.5f, AimPoint, Vector3.up, true, false, false); }
                    if (!IsDead && bleedT > 0f) { NODamage.Source = "출혈"; TakeDamage(bleedDps * 0.5f, AimPoint, Vector3.up, true, false, false); }
                }
                finally { InDot = false; }
            }
            statusFx -= dt;
            if (statusFx <= 0f && !IsDead)
            {
                statusFx = 0.35f;
                if (burnT > 0f) NOFx.Instance.Burst(AimPoint, new Color(1f, 0.45f, 0.1f), 2);
                if (shockT > 0f) NOFx.Instance.Burst(HeadPoint, new Color(0.45f, 0.8f, 1f), 2);
                if (frozenT > 0f || chill > 0) NOFx.Instance.Burst(AimPoint, new Color(0.7f, 0.95f, 1f), frozenT > 0f ? 3 : 1);
                if (bleedT > 0f) NOFx.Instance.Burst(AimPoint, new Color(0.7f, 0.05f, 0.08f), 2);
            }
            return frozenT > 0f || stunT > 0f;
        }
        public bool BroodMother { get; private set; }
        float broodCd;

        // final boss variant of the titan: sickly green rim, tougher, acid barrages and crawler broods
        public void MakeBroodMother()
        {
            BroodMother = true;
            MaxHealth *= 1.35f;
            Health = MaxHealth;
            broodCd = 6f;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_RimColor", new Color(0.55f, 1f, 0.15f));
                mpb.SetFloat("_RimStrength", 3f);
                mpb.SetColor(OutlineColorId, new Color(0.6f, 1f, 0.2f));
                r.SetPropertyBlock(mpb);
            }
            healthBar.gameObject.SetActive(true);
        }

        IEnumerator AcidBarrage()
        {
            slamming = true;
            moveVel = Vector3.zero;
            if (animator != null) { animator.SetInteger(AttackVariantHash, 0); animator.SetTrigger(AttackHash); }
            yield return new WaitForSeconds(0.5f);
            var g = NOGame.Instance;
            for (int i = 0; i < 7 && !IsDead; i++)
            {
                NOPawn tgtPawn = null;
                float best = 1e9f;
                foreach (var pw in g.Pawns) if (pw != null && !pw.IsDead) { float d = (pw.transform.position - transform.position).sqrMagnitude; if (d < best) { best = d; tgtPawn = pw; } }
                if (tgtPawn == null) break;
                Vector3 aim = tgtPawn.transform.position + new Vector3(Random.Range(-4f, 4f), 0.8f, Random.Range(-4f, 4f));
                NOAcid.Launch(HeadPoint + Vector3.up * 0.5f, aim, damage * 0.45f);
                yield return new WaitForSeconds(0.12f);
            }
            yield return new WaitForSeconds(0.4f);
            slamming = false;
        }

        void SpawnBrood()
        {
            var g = NOGame.Instance;
            float hs = g.CurrentWave != null ? g.CurrentWave.healthScale : 1f;
            NOFx.Instance.Shockwave(transform.position, 6f, new Color(0.55f, 1f, 0.2f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f;
                Vector3 p = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 4f;
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas))
                    g.SpawnAt(EnemyKind.Crawler, hit.position, hs, EnemyAffix.None);
            }
        }

        // end-of-wave stragglers come to you instead of wandering (no dead time between waves)
        public void Hurry()
        {
            if (hurried || IsDead) return;
            hurried = true;
            speed *= 1.6f;
        }
        float fuse = -1f;
        bool leaping;
        Vector3 leapFrom, leapTo;
        float leapT;
        public bool Rising => rise < 1f;

        public void BeginRise(bool fx = true)
        {
            rise = 0f;
            if (model != null) model.localPosition = Vector3.down * height * 1.05f;
            if (!fx) return;
            NOFx.Instance.Burst(transform.position + Vector3.up * 0.2f, new Color(0.25f, 0.2f, 0.16f), Kind == EnemyKind.Titan ? 50 : 12);
            NOFx.Instance.Impact(transform.position + Vector3.up * 0.05f, Vector3.up, false);
        }

        // ---- per-spawn state (everything a previous life could have changed)
        void Activate(Vector3 position, Vector3[] routePoints, float healthScale, ushort replicaId)
        {
            ref readonly var def = ref EnemyDefs.Get(Kind);
            gameObject.SetActive(true);
            Replica = replicaId != 0;
            NetId = Replica ? replicaId : NOEnemyPool.AllocId(this);
            NetIdAtDeath = NetId;
            netAttack = false;
            Generation++;
            IsDead = false;
            if (enraged && renderers != null) foreach (var r in renderers) if (r != null) r.SetPropertyBlock(null);
            enraged = false;
            hurried = false;
            ClearStatus();
            if (BroodMother && renderers != null) foreach (var r in renderers) if (r != null) r.SetPropertyBlock(null);
            BroodMother = false;
            route = routePoints;
            waypoint = 1;
            // fodder toughens with the wave like everything else (it took 55% of the scale: a build that stood still
            // still one-shot it in the last wave): a weapon nobody levels needs nearly twice the hits by the end
            MaxHealth = def.maxHealth * healthScale;
            Health = MaxHealth;
            speed = def.speed * EnemyDefs.SpeedMult * NOWaveEvents.EnemySpeedMult * NOGame.HeatSpeed * Random.Range(0.9f, 1.1f) * Random.Range(0.85f, 1.15f);
            attackInterval = def.attackInterval;
            target = null;
            attacking = false;
            attackTimer = 0f;
            retargetTimer = 0f;
            verticalVelocity = 0f;
            stuckTimer = 0f;
            stuckStrikes = 0;
            cornerCount = cornerIndex = 0;
            repathTimer = 0f;
            knock = Vector3.zero;
            slowTimer = 0f;
            flinch = 0f;
            flash = 0f;
            lastHitTime = -99f;
            huntsTurrets = Random.value < 0.35f;
            laneOffset = Random.Range(-2.4f, 2.4f) * NOArena.LaneScale;
            weavePhase = Random.value * 10f;
            weaveFreq = Random.Range(0.6f, 1.6f);
            growlTimer = Random.Range(2f, 8f);
            for (int i = 0; i < allTransforms.Length; i++) allTransforms[i].gameObject.layer = baseLayers[i];
            foreach (var r in renderers) { r.enabled = true; r.SetPropertyBlock(null); }
            Affix = EnemyAffix.None;
            ref readonly var baseDef = ref EnemyDefs.Get(Kind);
            Bounty = baseDef.bounty;
            ExpValue = baseDef.exp;
            ApplyFlash();
            spawnPop = 0f;
            if (model != null)
            {
                model.localRotation = Quaternion.identity;
                model.localScale = Vector3.one * modelScale * 0.2f;
            }
            healthBar.gameObject.SetActive(Kind == EnemyKind.Titan);
            healthFill.localScale = Vector3.one;
            if (controller != null) controller.enabled = false;
            transform.position = position + (lite ? Vector3.up * hover : Vector3.zero);
            if (controller != null) controller.enabled = !Replica;   // replicas are moved by snapshots, not physics
            if (lite)
            {
                if (Fodder || arch == null) arch = NOBaked.Pick(Kind);   // fodder re-rolls its body for variety
                animT = Random.value * 2f;
                animClip = 0;
                groundY = position.y;
                dieT = -1f;
                lungeT = 0f;
                liteAtkT = -1f;
                liteStuckFor = 0f;
                Golden = false;
                bobPhase = Random.value * 10f;
            }
            if (animator != null)
            {
                animator.Rebind();
                animator.SetFloat("Offset", Random.value);
                animator.Update(0f);
            }
            lastProgressPos = position;
            rise = 1f;
            specialCd = Random.Range(1f, 3f);
            fuse = -1f;
            leaping = false;
            if (model != null) model.localPosition = Vector3.zero;
            state = Advance;
            moveVel = Vector3.zero;
            lodAccum = 0f;
            lodStride = 1;
            lodCheck = 0f;
            if (route != null && route.Length > 1)
            {
                Vector3 look = route[1] - position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
            }
        }

        // horde body: two trigger hitboxes + a kinematic rigidbody; the look is drawn by NOHordeRenderer
        void BuildHorde(EnemyKind kind, float scale, Color eyeColor)
        {
            lite = true;
            Fodder = NOHorde.IsFodder(kind);
            arch = NOBaked.Pick(kind);
            modelScale = scale;
            bodyRadius = NOHorde.BodyRadius(kind, scale);
            hover = NOHorde.Hover(kind);
            gameObject.layer = NOLayers.Horde;
            var bodyGo = new GameObject("Body Hitbox");
            bodyGo.layer = NOLayers.Horde;
            bodyGo.transform.SetParent(transform, false);
            var cap = bodyGo.AddComponent<CapsuleCollider>();
            cap.isTrigger = true;
            bool low = kind == EnemyKind.Spider || kind == EnemyKind.Hound;
            cap.direction = low ? 2 : 1;
            cap.height = low ? bodyRadius * 3.2f : Mathf.Max(height * 0.92f, bodyRadius * 2.2f);
            cap.radius = bodyRadius * (low ? 0.85f : 1f);
            cap.center = new Vector3(0f, low ? height * 0.5f : cap.height * 0.5f, 0f);
            bodyGo.AddComponent<NOHitbox>().enemy = this;
            var headGo = new GameObject("Head Hitbox");
            headGo.layer = NOLayers.Horde;
            headGo.transform.SetParent(transform, false);
            headGo.transform.localPosition = low ? new Vector3(0f, height * 0.62f, bodyRadius * 1.2f) : new Vector3(0f, height * 0.86f, 0.05f);
            // no head collider: hitscan calls the top of the body capsule a headshot (half the physics shapes per unit)
            headHitbox = headGo.transform;
            HeadRadius = Mathf.Max(0.14f, 0.13f * scale + 0.06f);
            foreach (var box in GetComponentsInChildren<NOHitbox>(true)) box.enemy = this;
            var body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            navPath = new NavMeshPath();
            mpb = new MaterialPropertyBlock();
            renderers = new Renderer[0];
            BuildHealthBar();
            allTransforms = GetComponentsInChildren<Transform>(true);
            baseLayers = new int[allTransforms.Length];
            for (int i = 0; i < allTransforms.Length; i++) baseLayers[i] = allTransforms[i].gameObject.layer;
            voxelRenderers = new Renderer[0];
            NOHordeRenderer.Register(this);
        }

        // horde straggler: re-emerge at a fresh spot (keeps its health / statuses)
        public void Relocate(Vector3 spot)
        {
            if (!lite || IsDead) return;
            transform.position = spot + Vector3.up * hover;
            groundY = spot.y;
            stuckTimer = 0f;
            liteStuckFor = 0f;
            lastProgressPos = transform.position;
            BeginRise(true);
        }

        public static Material InfectedMaterial(EnemyKind kind, Material source, Color eye) => ZombieMaterial(kind, source, eye);

        const float PopTime = 0.07f;

        // what NOHordeRenderer draws for this unit this frame
        public bool HordeRenderState(out NOBakedArch a, out int clip, out int frame, out Matrix4x4 m, out float fl, out bool elite)
        {
            a = arch; clip = 0; frame = 0; m = Matrix4x4.identity; fl = flash; elite = Affix != EnemyAffix.None || Golden;
            if (!lite || arch == null) return false;
            float s = height / arch.bakedHeight;
            if (spawnPop < 1f)
            {
                float t = spawnPop - 1f;
                s *= Mathf.Max(0.05f, 1f + 2.2f * t * t * t + 1.2f * t * t);
            }
            float sink = 0f;
            if (dieT >= 0f)
            {
                // The dead are not ticked, so their clock runs here, once a frame while the body is still drawn.
                // (It used to stand still: a killed unit stayed a white statue until its body went back to the pool.)
                dieT += Time.deltaTime;
                if (Fodder)
                {
                    // fodder pops: it swells white for a few frames and is gone (the chunks and the ring take over)
                    if (dieT > PopTime) return false;
                    fl = 1.6f;
                    s *= 1f + 0.4f * dieT / PopTime;
                }
                else
                {
                    // the rest: a short white flash, the death clip, then the body slides into the street
                    fl = Mathf.Clamp01(1f - dieT / 0.12f) * 1.6f;
                    float dl = arch.clips.Length > 2 ? arch.clipLen[2] : 0.6f;
                    sink = Mathf.Max(0f, dieT - dl * 0.8f) * 1.6f;
                    if (sink > height * 1.2f) return false;
                }
            }
            Vector3 p = transform.position + Vector3.down * sink;
            // right in the camera's face: no full-screen white flashes
            var view = NOGame.Instance.Player != null ? NOGame.Instance.Player.Cam : null;
            if (view != null)
            {
                float cd = (view.transform.position - (p + Vector3.up * height * 0.6f)).sqrMagnitude;
                if (cd < 9f) fl *= Mathf.Lerp(0.2f, 1f, Mathf.Clamp01((Mathf.Sqrt(cd) - 0.8f) / 2.2f));
            }
            if (rise < 1f) { float k = 1f - (1f - rise) * (1f - rise); p += Vector3.down * height * 1.05f * (1f - k); }
            Quaternion r = transform.rotation;
            Vector3 size = Vector3.one * s;
            if (flinch > 0f && dieT < 0f)
            {
                // a hit rocks the body back and squashes it wide and short for a moment
                r *= Quaternion.Euler(-flinch * 14f, 0f, 0f);
                size = new Vector3(s * (1f + 0.2f * flinch), s * (1f - 0.18f * flinch), s * (1f + 0.2f * flinch));
            }
            if (Kind == EnemyKind.Bat || Kind == EnemyKind.Wraith) p += Vector3.up * Mathf.Sin(Time.time * 6f + bobPhase) * 0.18f;
            m = Matrix4x4.TRS(p, r * arch.yaw, size);
            clip = dieT >= 0f && !Fodder && arch.clips.Length > 2 ? 2 : animClip;
            var frames = arch.clips[clip];
            float len = arch.clipLen[clip];
            if (clip == 2) frame = Mathf.Min(frames.Length - 1, (int)(dieT / Mathf.Max(0.1f, len * 0.8f) * frames.Length));
            else if (clip == 0) frame = (int)(Mathf.Repeat(animT / len, 1f) * frames.Length) % frames.Length;
            else frame = Mathf.Min(frames.Length - 1, (int)(animT / len * frames.Length));
            return true;
        }

        // flow-field step towards the nearest player (straight line when close or off the field)
        Vector3 LiteSteer(Vector3 goal, float flatDist)
        {
            if (flatDist < 4.5f || NOHorde.Flies(Kind)) return goal;
            Vector3 feet = transform.position - Vector3.up * hover;
            if (NOFlowField.Ready && NOFlowField.Next(feet, out var next)) return next + Vector3.up * hover;
            if (!NOFlowField.Ready) return Steer(goal);
            return goal;
        }

        // kinematic move: slide along walls by testing the walkable grid one axis at a time
        void LiteMove(float dt)
        {
            if (lungeT > -2f) lungeT -= dt;
            Vector3 p = transform.position;
            Vector3 v = moveVel + knock;
            Vector3 feet = p - Vector3.up * hover;
            Vector3 np = feet + v * dt;
            bool flies = NOHorde.Flies(Kind);
            if (NOFlowField.Ready)
            {
                if (NOFlowField.Ground(np, groundY, out float gy)) { }
                else if (NOFlowField.Ground(new Vector3(np.x, feet.y, feet.z), groundY, out gy)) np.z = feet.z;
                else if (NOFlowField.Ground(new Vector3(feet.x, feet.y, np.z), groundY, out gy)) np.x = feet.x;
                else if (flies) gy = groundY;   // flyers drift over gaps
                else { np = feet; gy = groundY; }
                groundY = Mathf.MoveTowards(groundY, gy, dt * (Mathf.Abs(gy - groundY) > 2f ? 30f : 9f));
            }
            else if (Physics.Raycast(np + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, NOArena.FloorMask, QueryTriggerInteraction.Ignore)) groundY = hit.point.y;
            // never inside a player: the horde presses up against you, not through you
            foreach (var pw in NOGame.Instance.Pawns)
            {
                if (pw == null || pw.IsDead) continue;
                Vector3 off = np - pw.transform.position; float oy = off.y; off.y = 0f;
                float minD = bodyRadius + 0.55f;
                if (Mathf.Abs(oy) < 2f && off.sqrMagnitude < minD * minD)
                    np += (off.sqrMagnitude > 1e-4f ? off.normalized : -transform.forward) * (minD - off.magnitude);
            }
            // a ledge between it and its prey: scramble up (or drop down) the last couple of metres
            if (target != null && !flies)
            {
                Vector3 tp = TargetPosition(target);
                Vector3 fd = tp - np; float dy = fd.y; fd.y = 0f;
                if (fd.sqrMagnitude < 2.8f * 2.8f && Mathf.Abs(dy) > 0.9f && Mathf.Abs(dy) < 5f)
                {
                    groundY = Mathf.MoveTowards(groundY, tp.y, dt * 7f);
                    np += fd.normalized * Mathf.Min(fd.magnitude, speed * dt);
                }
            }
            np.y = groundY + hover;
            transform.position = np;
        }

        // flow-field stragglers: a unit that makes no progress for a while hops a few metres toward its goal
        float liteStuckFor;
        public bool LiteStuck => liteStuckFor > 6f;

        void LiteUnstick(Vector3 goal, float dt)
        {
            stuckTimer += dt;
            if (stuckTimer <= 3f) return;
            Vector3 gd = goal - transform.position; gd.y *= 0.5f;
            if ((transform.position - lastProgressPos).sqrMagnitude < 1f && gd.sqrMagnitude > 7f * 7f) liteStuckFor += stuckTimer;
            else liteStuckFor = 0f;
            if ((transform.position - lastProgressPos).sqrMagnitude < 1f)
            {
                Vector3 hop = Vector3.MoveTowards(transform.position, goal, 2.5f);
                if (NOFlowField.Snap(hop - Vector3.up * hover, out var s)) { transform.position = s + Vector3.up * hover; groundY = s.y; }
            }
            stuckTimer = 0f;
            lastProgressPos = transform.position;
        }

        static readonly System.Collections.Generic.Dictionary<(EnemyKind, Material), Material> SkinCache = new System.Collections.Generic.Dictionary<(EnemyKind, Material), Material>();

        // body by role: heavies wear armour, runners are lean, the rest is a random crowd of ex-citizens
        static GameObject PickBody(GameObject[] bodies, EnemyKind kind)
        {
            GameObject Named(params string[] names)
            {
                var pool = System.Array.FindAll(bodies, b => b != null && System.Array.IndexOf(names, b.name) >= 0);
                return pool.Length > 0 ? pool[Random.Range(0, pool.Length)] : null;
            }
            GameObject pick = kind switch
            {
                EnemyKind.Titan => Named("King"),
                EnemyKind.Bruiser => Named("Swat", "Worker", "Farmer"),
                EnemyKind.Shielder => Named("Swat"),
                EnemyKind.Runner => Named("Punk", "Beach", "Casual2"),
                EnemyKind.Leaper => Named("Punk", "Adventurer"),
                EnemyKind.Exploder => Named("Worker", "Spacesuit"),
                EnemyKind.Spitter => Named("Farmer", "Suit"),
                _ => Named("Worker", "Casual", "Casual2", "Suit", "Punk", "Farmer", "Beach", "Adventurer"),
            };
            return pick != null ? pick : bodies[Random.Range(0, bodies.Length)];
        }

        static readonly System.Collections.Generic.Dictionary<(EnemyKind, Material), Material> ZombieCache = new System.Collections.Generic.Dictionary<(EnemyKind, Material), Material>();

        // turn a clean character's flat-colour materials into infected ones: sickly skin, faded filthy
        // clothes, glowing eyes, red rim and the red silhouette outline the design calls for
        static Material ZombieMaterial(EnemyKind kind, Material source, Color eye)
        {
            var tmpl = NOConfig.Instance.infectedSkinnedTemplate;
            if (tmpl == null || source == null) return source;
            if (ZombieCache.TryGetValue((kind, source), out var m) && m != null) return m;
            m = new Material(tmpl) { name = "Zombie " + source.name };
            string n = source.name.ToLowerInvariant();
            Color c = source.HasProperty("_Color") ? source.color : Color.grey;
            if (source.mainTexture != null) m.mainTexture = source.mainTexture;
            if (n.StartsWith("skin"))
            {
                c = kind == EnemyKind.Titan ? new Color(0.46f, 0.36f, 0.42f) : kind == EnemyKind.Spitter ? new Color(0.44f, 0.55f, 0.3f) : new Color(0.5f, 0.56f, 0.47f);
                m.SetFloat("_Veins", 0.8f);
            }
            else if (n.StartsWith("eye"))
            {
                c = new Color(0.08f, 0.02f, 0.02f);
                m.SetColor("_Emission", eye * 3.5f);
            }
            else
            {
                // clothes: desaturate, darken, a little blood-brown
                float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                c = Color.Lerp(Color.Lerp(new Color(l, l, l), c, 0.55f), new Color(0.22f, 0.1f, 0.08f), 0.15f) * 0.9f;
            }
            m.SetColor("_Color", c);
            m.SetColor("_RimColor", Color.Lerp(eye, new Color(1f, 0.15f, 0.1f), 0.5f));
            m.SetColor("_VeinColor", eye * 0.8f);
            // 1.4 rim: at 0.9 the dark bodies sank into the night street and a pack 20 m out was just red markers
            m.SetFloat("_RimStrength", kind == EnemyKind.Titan ? 1.6f : 1.4f);
            m.SetColor("_OutlineColor", kind == EnemyKind.Titan ? new Color(1f, 0.15f, 0.8f) : new Color(1f, 0.08f, 0.06f));
            m.enableInstancing = true;
            ZombieCache[(kind, source)] = m;
            return m;
        }

        static Material SkinMaterial(EnemyKind kind, Material source, Color tint, Color rim)
        {
            var tmpl = NOConfig.Instance.infectedTemplate;
            if (tmpl == null || source == null) return source;
            if (SkinCache.TryGetValue((kind, source), out var m) && m != null) return m;
            m = new Material(tmpl);
            if (source.mainTexture != null) m.mainTexture = source.mainTexture;
            m.SetColor("_Color", tint);
            m.SetColor("_RimColor", rim);
            m.SetColor("_VeinColor", rim * 0.8f);
            m.SetFloat("_RimStrength", kind == EnemyKind.Titan ? 2.4f : 1.5f);
            SkinCache[(kind, source)] = m;
            return m;
        }

        static Transform FindBone(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (t.name == name) return t;
            return null;
        }

        void BuildEyes(Transform head, Color color, EnemyKind kind)
        {
            float s = 1f / Mathf.Max(0.001f, head.lossyScale.x);
            var mat = NOMaterials.Emissive(color, 7f);
            for (int i = -1; i <= 1; i += 2)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(eye.GetComponent<Collider>());
                eye.name = "Eye";
                eye.layer = NOLayers.Enemy;
                eye.transform.SetParent(head, false);
                eye.transform.localPosition = new Vector3(0.035f * i, 0.07f, 0.1f) * s;
                eye.transform.localScale = Vector3.one * 0.035f * s;
                var r = eye.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (kind == EnemyKind.Titan || kind == EnemyKind.Bruiser)
            {
                var lightGo = new GameObject("Eye Glow");
                lightGo.transform.SetParent(head, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.08f, 0.2f) * s;
                var l = lightGo.AddComponent<Light>();
                l.color = color;
                l.range = kind == EnemyKind.Titan ? 7f : 3.5f;
                l.intensity = 2.5f;
                l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForceVertex;
            }
        }

        float barWidth;

        void BuildHealthBar()
        {
            healthBar = new GameObject("HealthBar").transform;
            healthBar.SetParent(transform, false);
            healthBar.localPosition = Vector3.up * (height + 0.35f);
            var bg = NOMaterials.Part(PrimitiveType.Quad, healthBar, Vector3.zero, new Vector3(1f, 0.08f, 1f), NOMaterials.Emissive(new Color(0.05f, 0.05f, 0.06f), 1f));
            bg.layer = NOLayers.IgnoreRaycast;
            var fillRoot = new GameObject("FillRoot").transform;
            fillRoot.SetParent(healthBar, false);
            fillRoot.localPosition = new Vector3(-0.5f, 0f, -0.01f);
            var fill = NOMaterials.Part(PrimitiveType.Quad, fillRoot, new Vector3(0.5f, 0f, 0f), new Vector3(1f, 0.06f, 1f),
                NOMaterials.Emissive(Kind == EnemyKind.Titan ? NOMaterials.Magenta : NOMaterials.Red, 2.5f));
            fill.layer = NOLayers.IgnoreRaycast;
            healthFill = fillRoot;
            float w = barWidth = Kind == EnemyKind.Titan ? 2.4f : Kind == EnemyKind.Bruiser ? 1.4f : 0.9f;
            healthBar.localScale = new Vector3(w, w, w);
            foreach (var r in healthBar.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            healthBar.gameObject.SetActive(Kind == EnemyKind.Titan);
        }

        // ================================================================ FSM
        // Behaviour lives in shared, stateless state objects (flyweights); all per-enemy data stays on NOEnemy.
        // Advance: walk the gate route -> Engage: close in on a player / turret / core -> Attack: hit it.
        interface IEnemyState
        {
            void Enter(NOEnemy e);
            void Tick(NOEnemy e, float dt);
        }

        sealed class AdvanceState : IEnemyState
        {
            public void Enter(NOEnemy e) { }

            public void Tick(NOEnemy e, float dt)
            {
                if (e.target != null) { e.ChangeState(Engage); return; }
                if (e.route == null || e.route.Length == 0) { e.moveVel = Vector3.zero; return; }   // nobody alive to hunt
                Vector3 goal = e.waypoint < e.route.Length ? e.LaneGoal(e.waypoint) : NOGame.Instance.Arena.CorePosition;
                Vector3 to = goal - e.transform.position;
                float flat = new Vector2(to.x, to.z).magnitude;
                if (e.waypoint < e.route.Length && flat < 1.4f + (e.waypoint == e.route.Length - 1 ? 1.2f : 0f))
                {
                    e.waypoint++;
                    e.stuckTimer = 0f;
                }
                e.Locomote(goal, to, flat, false, dt);
                e.CheckStuck(goal, false, dt);
            }
        }

        sealed class EngageState : IEnemyState
        {
            public void Enter(NOEnemy e) { }

            public void Tick(NOEnemy e, float dt)
            {
                if (e.target == null) { e.ChangeState(Advance); return; }
                Vector3 goal = TargetPosition(e.target);
                Vector3 to = goal - e.transform.position;
                float flat = new Vector2(to.x, to.z).magnitude;
                if (e.TrySpecial(to, flat, dt)) return;
                if (e.InRange(to, flat)) { e.ChangeState(Attack); return; }
                e.Locomote(goal, to, flat, true, dt);
                e.CheckStuck(goal, true, dt);
            }
        }

        sealed class AttackState : IEnemyState
        {
            public void Enter(NOEnemy e) => e.stuckTimer = 0f;

            public void Tick(NOEnemy e, float dt)
            {
                if (e.target == null)
                {
                    if (!e.attacking) e.ChangeState(Advance);
                    e.moveVel = Vector3.zero;
                    return;
                }
                Vector3 to = TargetPosition(e.target) - e.transform.position;
                Vector3 flatV = new Vector3(to.x, 0f, to.z);
                float flat = flatV.magnitude;
                bool inRange = e.InRange(to, flat);
                if (!inRange && !e.attacking) { e.ChangeState(Engage); return; }
                e.moveVel = Vector3.zero;
                if (flat > 0.05f) e.transform.rotation = Quaternion.Slerp(e.transform.rotation, Quaternion.LookRotation(flatV), dt * 10f);
                if (inRange && e.Kind == EnemyKind.Exploder) { e.StartFuse(); return; }
                if (inRange && e.Kind == EnemyKind.Wraith && !e.Replica) { e.Detonate(0.8f); e.Kill(false); return; }
                if (inRange && e.attackTimer <= 0f && !e.attacking)
                {
                    if (e.lite) e.LiteAttackStart();
                    else e.StartCoroutine(e.AttackRoutine());
                }
            }
        }

        static readonly IEnemyState Advance = new AdvanceState();
        static readonly IEnemyState Engage = new EngageState();
        static readonly IEnemyState Attack = new AttackState();

        IEnemyState state = Advance;
        Vector3 moveVel;
        float lodAccum;
        int lodStride = 1, lodPhase;
        float lodCheck;

        public bool LooksStuck => stuckStrikes >= 1;
        public string StateName => state == Attack ? "Attack" : state == Engage ? "Engage" : "Advance";

        void ChangeState(IEnemyState next)
        {
            if (next == state) return;
            state = next;
            state.Enter(this);
        }

        bool InRange(Vector3 to, float flat)
        {
            float reach = attackRange + TargetRadius(target);
            return flat <= reach && Mathf.Abs(to.y) < 3.5f + (target is NOCore ? 3f : 0f);
        }

        // steering: navmesh corner -> separation -> weave, then face the move direction
        void Locomote(Vector3 goal, Vector3 to, float flatDist, bool chasing, float dt)
        {
            if (attacking) { moveVel = Vector3.zero; return; }
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            Vector3 steer = (lite ? LiteSteer(goal, flatDist) : Steer(goal)) - transform.position;
            steer.y = 0f;
            Vector3 dir = steer.sqrMagnitude > 0.0001f ? steer.normalized : (flatDist > 0.01f ? flat / flatDist : transform.forward);
            dir += Separation() * 1.3f;
            if (!chasing && (lite || controller.isGrounded) && Mathf.Abs(to.y) < 1f) dir += Vector3.Cross(Vector3.up, dir) * Mathf.Sin(Time.time * weaveFreq + weavePhase) * 0.35f;
            dir.y = 0f;
            dir.Normalize();
            float s = speed * (slowTimer > 0f ? 0.45f : 1f) * (1f - 0.18f * chill);
            if (lite)
            {
                // spiders skitter, bats flutter, hounds lunge when close
                if (Kind == EnemyKind.Spider || Kind == EnemyKind.Bat) { dir += Vector3.Cross(Vector3.up, dir) * Mathf.Sin(Time.time * (Kind == EnemyKind.Bat ? 5f : 8f) + bobPhase) * 0.55f; dir.Normalize(); }
                if (Kind == EnemyKind.Hound && chasing && flatDist < 7f && flatDist > 2.5f && lungeT <= -1.5f) lungeT = 0.45f;
                if (lungeT > 0f) s *= 2.4f;
            }
            moveVel = dir * s;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Mathf.Min(1f, dt * 8f));
        }

        // Called by NOEnemySystem (one loop for the whole horde instead of N Update calls).
        // AI LOD: enemies far from every player think and move every 2nd / 4th frame with the accumulated dt.
        public void Tick(float dt, int frame)
        {
            if (IsDead) return;
            // cosmetic per-frame work always runs
            if (spawnPop < 1f && model == null) spawnPop = Mathf.Min(1f, spawnPop + dt * 2.6f);
            if (lite && !Replica)
            {
                // animation clock: the walk cycle follows the actual pace, attacks play once
                float pace = speed > 0.01f ? moveVel.magnitude / speed : 0f;
                bool airy = Kind == EnemyKind.Bat || Kind == EnemyKind.Wraith || Kind == EnemyKind.Drone;
                animT += dt * (animClip == 0 ? (airy ? 1f : Mathf.Lerp(0.35f, 1.15f, pace) * Mathf.Clamp(speed / 3.2f, 0.7f, 1.8f)) : 1f);
                if (animClip == 1 && arch != null && animT >= arch.clipLen[1]) { animClip = 0; animT = 0f; }
            }
            else if (lite) animT += dt;
            if (spawnPop < 1f && model != null)
            {
                // burst out of the breach: overshooting scale pop
                spawnPop = Mathf.Min(1f, spawnPop + dt * 2.6f);
                float t = spawnPop - 1f;
                float ease = 1f + 2.2f * t * t * t + 1.2f * t * t;
                model.localScale = Vector3.one * modelScale * Mathf.Max(0.05f, ease);
            }
            if (flinch > 0f)
            {
                // (horde bodies have no model: theirs is drawn from the same number in HordeRenderState, and it
                // never ran out, so a unit hit once stayed leaning back)
                flinch = Mathf.MoveTowards(flinch, 0f, dt * 5f);
                if (model != null)
                {
                    model.localRotation = Quaternion.Euler(-flinch * 16f, Mathf.Sin(flinch * 20f) * flinch * 6f, 0f);
                    // squashed wide and short while it rocks, back to its own size as the flinch runs out
                    if (spawnPop >= 1f) model.localScale = new Vector3(1f + 0.14f * flinch, 1f - 0.12f * flinch, 1f + 0.14f * flinch) * modelScale;
                }
            }
            if (flash > 0f)
            {
                // above 1 the body stays full white (the shaders clamp it): three frames of it, then a quick fade
                flash = Mathf.MoveTowards(flash, 0f, dt * 10f);
                ApplyFlash();
            }
            if (healthBar.gameObject.activeSelf)
            {
                var cam = NOGame.Instance.Player.Cam.transform;
                healthBar.rotation = Quaternion.LookRotation(healthBar.position - cam.position);
                // full size at range, smaller up close: a titan's bar (2.4 m on an oversized body) hung across the whole view
                healthBar.localScale = Vector3.one * (barWidth * Mathf.Clamp(Vector3.Distance(healthBar.position, cam.position) / 14f, 0.3f, 1f));
                healthFill.localScale = new Vector3(Mathf.Max(0.001f, Health01), 1f, 1f);
                if (Kind != EnemyKind.Titan && Time.time - lastHitTime > 4f) healthBar.gameObject.SetActive(false);
            }

            lodAccum += dt;
            lodCheck -= dt;
            if (lodCheck <= 0f)
            {
                lodCheck = 0.5f;
                NOGame.Instance.NearestPlayer(transform.position, out float pd);
                int stride = Fodder ? (pd < 24f ? 1 : pd < 48f ? 2 : 4) : pd < 40f || Kind == EnemyKind.Titan ? 1 : pd < 75f ? 2 : 4;
                if (stride != lodStride) { lodStride = stride; lodPhase = GetInstanceID() & 3; }
            }
            if (Replica) { TickReplica(dt); return; }
            if (rise < 1f)
            {
                rise = Mathf.Min(1f, rise + dt / (Kind == EnemyKind.Titan ? 1.8f : 0.9f));
                float k = 1f - (1f - rise) * (1f - rise);
                if (model != null) model.localPosition = Vector3.down * height * 1.05f * (1f - k);
                if (!lite || Time.time - lastLiteRiseFx > 0.05f)
                {
                    if (lite) lastLiteRiseFx = Time.time;
                    if (Random.value < 0.25f) NOFx.Instance.Burst(transform.position + Vector3.up * 0.1f, new Color(0.25f, 0.2f, 0.16f), 2);
                }
                return;
            }
            if (leaping) { TickLeap(dt); return; }
            if (fuse >= 0f) { TickFuse(dt); return; }
            if (lodStride > 1 && ((frame + lodPhase) % lodStride) != 0) return;
            float step = Mathf.Min(lodAccum, 0.2f);
            lodAccum = 0f;
            Simulate(step);
        }

        void Simulate(float dt)
        {
            var game = NOGame.Instance;
            slowTimer -= dt;
            attackTimer -= dt;

            retargetTimer -= dt;
            if (retargetTimer <= 0f)
            {
                retargetTimer = 0.35f + Random.value * 0.2f;
                ChooseTarget(game);
            }

            if (TickStatus(dt)) { moveVel = Vector3.zero; if (IsDead) return; }
            else state.Tick(this, dt);

            knock = Vector3.MoveTowards(knock, Vector3.zero, dt * 18f);
            if (lite) { LiteAttackTick(dt); LiteMove(dt); }
            else
            {
                if (controller.isGrounded) verticalVelocity = -2f;
                else verticalVelocity += -20f * dt;
                if (controller.enabled) controller.Move((moveVel + knock + Vector3.up * verticalVelocity) * dt);   // a leap/death this tick may have switched it off
            }

            if (animator != null) animator.SetFloat(SpeedHash, moveVel.magnitude / Mathf.Max(0.01f, speed) * (Kind == EnemyKind.Runner ? 1.5f : Kind == EnemyKind.Walker ? 0.75f : 0.6f), 0.15f, dt);

            if (transform.position.y < -15f) Kill(false);

            growlTimer -= dt;
            // A horde of hundreds: the growls share a budget, about one a second. (At eight a second, half a second
            // each, four were always sounding: a bed of noise under the whole fight.)
            if (growlTimer <= 0f && lite && Time.time - lastLiteGrowl < 0.9f) growlTimer = Random.Range(2f, 6f);
            if (growlTimer <= 0f)
            {
                if (lite) lastLiteGrowl = Time.time;
                growlTimer = Random.Range(5f, 12f);
                var growls = Kind == EnemyKind.Titan && NOConfig.Instance.titanRoars != null && NOConfig.Instance.titanRoars.Length > 0 ? NOConfig.Instance.titanRoars : NOConfig.Instance.enemyGrowls;
                NOAudio.Instance.PlayAt(NOConfig.Pick(growls) ?? NOConfig.Instance.enemyGrowl, transform.position, Kind == EnemyKind.Titan ? 1f : 0.4f, Random.Range(0.92f, 1.08f) / Mathf.Sqrt(height / 1.8f), 1f, 30f);
            }
        }

        // escalating recovery when an enemy makes no progress for 2.5 s
        void CheckStuck(Vector3 goal, bool chasingTarget, float dt)
        {
            if (attacking) return;
            if (lite) { LiteUnstick(goal, dt); return; }
            stuckTimer += dt;
            if (stuckTimer <= 2.5f) return;
            if ((transform.position - lastProgressPos).sqrMagnitude < 1f)
            {
                stuckStrikes++;
                // still stuck: hop to the next corner of the navmesh path
                if (stuckStrikes >= 3 && cornerIndex < cornerCount)
                {
                    controller.enabled = false;
                    transform.position = Vector3.MoveTowards(transform.position, corners[cornerIndex] + Vector3.up * 0.2f, 2.5f);
                    controller.enabled = true;
                    stuckStrikes = 0;
                }
                // snap back onto the walkable navmesh if we slipped somewhere odd
                if (stuckStrikes >= 2 && NavMesh.SamplePosition(transform.position, out var navHit, 4f, NavMesh.AllAreas) && (navHit.position - transform.position).sqrMagnitude > 0.09f)
                {
                    controller.enabled = false;
                    transform.position = navHit.position + Vector3.up * 0.1f;
                    controller.enabled = true;
                    repathTimer = 0f;
                }
                if (stuckStrikes >= 3 && !chasingTarget && waypoint < route.Length)
                {
                    // hard recovery: hop to the next waypoint
                    controller.enabled = false;
                    transform.position = route[waypoint] + Vector3.up * 0.2f;
                    controller.enabled = true;
                    waypoint++;
                    stuckStrikes = 0;
                }
                // nudge towards the goal (ignores collisions briefly)
                controller.enabled = false;
                transform.position = Vector3.MoveTowards(transform.position, goal + Vector3.up * 0.3f, 1.5f);
                controller.enabled = true;
            }
            stuckTimer = 0f;
            lastProgressPos = transform.position;
        }

        // ---------------------------------------------------------------- navigation

        NavMeshPath navPath;
        readonly Vector3[] corners = new Vector3[24];
        int cornerCount, cornerIndex;
        float repathTimer;
        Vector3 pathTarget;
        Vector3 knock;
        bool huntsTurrets;
        float spawnPop, flinch, modelScale = 1f;

        // skip the breach pop (used by the showcase lineup where the AI is frozen)
        public void FinishSpawnPop()
        {
            spawnPop = 1f;
            if (model != null) model.localScale = Vector3.one * modelScale;
        }
        float laneOffset, weavePhase, weaveFreq;

        // route waypoint shifted sideways so the horde spreads across the lane instead of a single file
        Vector3 LaneGoal(int i)
        {
            Vector3 prev = i > 0 ? route[i - 1] : transform.position;
            Vector3 d = route[i] - prev;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return route[i];
            Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
            // narrow the spread on ramps (sloped segments) so nobody walks off the edge
            bool slope = Mathf.Abs(route[i].y - prev.y) > 1f || (i + 1 < route.Length && Mathf.Abs(route[i + 1].y - route[i].y) > 1f);
            float width = i == route.Length - 1 ? 0.6f : slope ? 0.35f : 1f;
            return route[i] + side * laneOffset * width;
        }

        // Next point to walk towards on a navmesh path to `dest` (falls back to a straight line).
        Vector3 Steer(Vector3 dest)
        {
            if (!NOArena.NavReady || navPath == null) return dest;
            repathTimer -= Time.deltaTime;
            if ((repathTimer <= 0f || (dest - pathTarget).sqrMagnitude > 4f) && pathsThisFrame < PathsPerFrame)
            {
                pathsThisFrame++;
                repathTimer = 0.45f + Random.value * 0.25f;
                pathTarget = dest;
                cornerCount = 0;
                if (NavMesh.SamplePosition(transform.position, out var a, 2.5f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(dest, out var b, 4f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, navPath) &&
                    navPath.status != NavMeshPathStatus.PathInvalid)
                {
                    cornerCount = navPath.GetCornersNonAlloc(corners);
                    cornerIndex = 1;
                }
            }
            while (cornerIndex < cornerCount)
            {
                Vector3 c = corners[cornerIndex] - transform.position;
                c.y = 0f;
                if (c.sqrMagnitude > 0.7f) break;
                cornerIndex++;
            }
            return cornerIndex < cornerCount ? corners[cornerIndex] : dest;
        }

        public void Knockback(Vector3 dir, float force)
        {
            if (Kind == EnemyKind.Titan) return;
            dir.y = 0f;
            knock = dir.normalized * force / (Kind == EnemyKind.Bruiser ? 3f : 1f);
        }

        // after chasing the player, resume the lane at the closest remaining waypoint
        void RejoinRoute()
        {
            int best = waypoint;
            float bestD = float.MaxValue;
            for (int i = waypoint; i < route.Length; i++)
            {
                float d = (route[i] - transform.position).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            waypoint = best;
        }

        void ChooseTarget(NOGame game)
        {
            var previous = target;
            target = null;
            Vector3 pos = transform.position;
            NOPawn player = game.NearestPawn(pos, out _);
            if (player == null) player = game.Player;
            // turrets the horde bumps into
            float turretAggro = Kind == EnemyKind.Bruiser || Kind == EnemyKind.Titan || huntsTurrets ? 16f : 8f;
            NOTurret nearTurret = null;
            float nearD = turretAggro;
            foreach (var t in game.Turrets)
            {
                if (t == null || t.IsDestroyed) continue;
                Vector3 d = t.transform.position - pos;
                if (Mathf.Abs(d.y) > 3f) continue;
                if (d.magnitude < nearD)
                {
                    nearD = d.magnitude;
                    nearTurret = t;
                }
            }
            if (nearTurret != null && (Kind == EnemyKind.Bruiser || Kind == EnemyKind.Titan || huntsTurrets || player.IsDead || Vector3.Distance(pos, player.transform.position) > 5f))
            {
                target = nearTurret;
                return;
            }
            // the player is hunted whenever they are closer than the core
            if (!player.IsDead)
            {
                // survival mode: the horde always hunts the nearest standing player
                target = player;
                return;
            }
            if (previous is NOPawn) RejoinRoute();
            float turretAggroDummy = 0f;
            NOTurret best = null;
            float bestD = turretAggro;
            foreach (var t in game.Turrets)
            {
                if (t == null || t.IsDestroyed) continue;
                Vector3 d = t.transform.position - pos;
                if (Mathf.Abs(d.y) > 3f) continue;
                float dist = d.magnitude;
                if (dist < bestD)
                {
                    bestD = dist;
                    best = t;
                }
            }
            if (best != null)
            {
                target = best;
                return;
            }
            if (route != null && route.Length > 0 && waypoint >= route.Length && game.Core != null && !NOArena.IsMegacity) target = game.Core;
        }

        static Vector3 TargetPosition(Component c) => c is NOCore core ? core.AttackPoint : c.transform.position;

        static float TargetRadius(Component c)
        {
            if (c is NOCore) return 3.2f;
            if (c is NOTurret) return 0.9f;
            return 0.3f;
        }

        static readonly NOEnemy[] neighbours = new NOEnemy[24];

        // true nearest neighbours from the spatial grid (was: 14 arbitrary list entries)
        Vector3 Separation()
        {
            Vector3 push = Vector3.zero;
            Vector3 pos = transform.position;
            float r = bodyRadius + 0.5f;
            int n = NOSpatialGrid.Query(pos, r + 0.6f, neighbours);
            for (int i = 0; i < n; i++)
            {
                var o = neighbours[i];
                if (o == this) continue;
                Vector3 d = pos - o.transform.position;
                if (Mathf.Abs(d.y) > 2f) continue;
                d.y = 0f;
                float m = d.magnitude;
                float ro = r + o.bodyRadius * 0.5f;
                if (m < ro && m > 0.001f) push += d / m * (1f - m / ro);
            }
            return push;
        }

        // ---- path request budget: at most N navmesh A* queries per frame across the whole horde
        const int PathsPerFrame = 10;
        static int pathsThisFrame;
        public static void ResetPathBudget() => pathsThisFrame = 0;

        static float lastWindupSfx;
        const float WindupGap = 0.35f;   // a ring of bodies swings many times a second: three snarls of it are heard

        IEnumerator AttackRoutine()
        {
            attacking = true;
            attackTimer = attackInterval;
            // wind-up tell: a sharp positional snarl so a swing from behind is heard before it lands
            var lp = NOGame.Instance.Player;
            if (lp != null && Time.time - lastWindupSfx > WindupGap && (lp.transform.position - transform.position).sqrMagnitude < 12f * 12f)
            {
                lastWindupSfx = Time.time;
                Snarl(HeadPoint, 0.6f, 18f);
            }
            if (animator != null)
            {
                animator.SetInteger(AttackVariantHash, Random.Range(0, 2));
                animator.SetTrigger(AttackHash);
            }
            else if (lite) { animClip = 1; animT = 0f; }
            yield return new WaitForSeconds(0.45f * (Kind == EnemyKind.Runner || Fodder ? 0.7f : 1f));
            if (!IsDead && target != null)
            {
                Vector3 d = TargetPosition(target) - transform.position;
                d.y = 0f;
                if (d.magnitude <= attackRange + TargetRadius(target) + 0.8f)
                {
                    if (target is NOPawn p) p.TakeDamage(damage, transform.position);
                    else if (target is NOTurret t) t.TakeDamage(damage * 2.2f);
                    else if (target is NOCore c) c.TakeDamage(damage, transform.position);
                }
            }
            yield return new WaitForSeconds(0.4f);
            attacking = false;
        }

        // horde melee: same beats as AttackRoutine (snarl, 0.32 s wind-up, hit, recover) without a coroutine per swing
        void LiteAttackStart()
        {
            attacking = true;
            attackTimer = attackInterval;
            liteAtkT = 0f;
            liteAtkHit = false;
            animClip = 1; animT = 0f;
            var lp = NOGame.Instance.Player;
            if (lp != null && Time.time - lastWindupSfx > WindupGap && (lp.transform.position - transform.position).sqrMagnitude < 12f * 12f)
            {
                lastWindupSfx = Time.time;
                Snarl(HeadPoint, 0.5f, 18f);
            }
        }

        void LiteAttackTick(float dt)
        {
            if (liteAtkT < 0f) return;
            liteAtkT += dt;
            if (!liteAtkHit && liteAtkT >= 0.32f)
            {
                liteAtkHit = true;
                if (!IsDead && target != null)
                {
                    Vector3 d = TargetPosition(target) - transform.position;
                    d.y = 0f;
                    if (d.magnitude <= attackRange + TargetRadius(target) + 0.8f)
                    {
                        if (target is NOPawn p) p.TakeDamage(damage, transform.position);
                        else if (target is NOTurret t) t.TakeDamage(damage * 2.2f);
                        else if (target is NOCore c) c.TakeDamage(damage, transform.position);
                    }
                }
            }
            if (liteAtkT >= 0.62f) { liteAtkT = -1f; attacking = false; }
        }

        public void Slow(float duration) => slowTimer = Mathf.Max(slowTimer, duration);

        // ---------------------------------------------------------------- per-kind specials
        bool TrySpecial(Vector3 to, float flat, float dt)
        {
            specialCd -= dt;
            if (slamming) { moveVel = Vector3.zero; return true; }
            if (!(target is NOPawn)) return false;
            switch (Kind)
            {
                case EnemyKind.Titan:
                    if (BroodMother && !Replica)
                    {
                        broodCd -= dt;
                        if (broodCd <= 0f)
                        {
                            broodCd = enraged ? 7f : 10f;
                            SpawnBrood();
                        }
                        if (flat < 26f && flat > 6f && specialCd <= 0f)
                        {
                            specialCd = enraged ? 3.2f : 5f;
                            StartCoroutine(AcidBarrage());
                            return true;
                        }
                    }
                    if (flat < 12f && specialCd <= 0f && !Replica)
                    {
                        specialCd = enraged ? Random.Range(3.8f, 5f) : Random.Range(7f, 9.5f);
                        StartCoroutine(TitanSlam());
                        return true;
                    }
                    return false;
                case EnemyKind.Spitter:
                    // stop at range and lob acid when there is a clear line
                    if (flat < 16f && flat > 3.5f)
                    {
                        moveVel = Vector3.zero;
                        Vector3 fl = new Vector3(to.x, 0f, to.z);
                        if (fl.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fl), dt * 8f);
                        if (specialCd <= 0f)
                        {
                            specialCd = attackInterval * Random.Range(0.9f, 1.2f);
                            if (animator != null) { animator.SetInteger(AttackVariantHash, 0); animator.SetTrigger(AttackHash); }
                            NOAcid.Launch(HeadPoint + transform.forward * 0.4f, target.transform.position + Vector3.up * 0.8f, damage);
                        }
                        return true;
                    }
                    return false;
                case EnemyKind.Leaper:
                    if (flat > 4.5f && flat < 12f && specialCd <= 0f && controller.isGrounded)
                    {
                        specialCd = 4.5f;
                        leaping = true;
                        leapT = 0f;
                        leapFrom = transform.position;
                        Vector3 dir = new Vector3(to.x, 0f, to.z).normalized;
                        leapTo = target.transform.position - dir * 1.2f;
                        if (UnityEngine.AI.NavMesh.SamplePosition(leapTo, out var hit, 2f, UnityEngine.AI.NavMesh.AllAreas)) leapTo = hit.position;
                        controller.enabled = false;
                        Snarl(transform.position, 0.6f, 30f);
                        return true;
                    }
                    return false;
                case EnemyKind.Sentry:
                    // plants itself at range and fires a 2-bolt volley when it has a line of fire
                    if (flat < 19f && flat > 4f && !Replica)
                    {
                        Face(to, dt);
                        if (specialCd <= 0f && ClearShot())
                        {
                            specialCd = attackInterval * Random.Range(0.85f, 1.2f);
                            StartCoroutine(Volley(2, 0.18f, 0.6f, 19f));
                            return true;
                        }
                        // creep closer while reloading so a squad of them pushes forward
                        if (flat > 12f) return false;
                        moveVel = Vector3.zero;
                        return true;
                    }
                    return false;
                case EnemyKind.Drone:
                    // hovers 9-14 m out, strafes around you and shoots from above
                    if (flat < 16f && !Replica)
                    {
                        Vector3 fl = new Vector3(to.x, 0f, to.z).normalized;
                        Vector3 side = Vector3.Cross(Vector3.up, fl) * (Mathf.Sin(Time.time * 0.7f + bobPhase) > 0f ? 1f : -1f);
                        Vector3 want = flat < 9f ? -fl : flat > 13f ? fl : Vector3.zero;
                        moveVel = (want + side * 0.8f).normalized * speed * 0.8f;
                        Face(to, dt);
                        if (specialCd <= 0f && ClearShot())
                        {
                            specialCd = attackInterval * Random.Range(0.8f, 1.25f);
                            StartCoroutine(Volley(3, 0.12f, 1.2f, 17f));
                        }
                        return true;
                    }
                    return false;
                case EnemyKind.Mech:
                    if (flat < 24f && flat > 5f && specialCd <= 0f && !Replica && ClearShot())
                    {
                        specialCd = attackInterval * Random.Range(1f, 1.4f);
                        StartCoroutine(Volley(6, 0.11f, 2.2f, 21f));
                        return true;
                    }
                    return false;
                case EnemyKind.Stalker:
                    // flashes, then dashes the last ten metres
                    if (flat > 4.5f && flat < 13f && specialCd <= 0f && !Replica)
                    {
                        specialCd = Random.Range(4f, 6f);
                        flash = 1f;
                        lungeT = 0.55f;
                        Snarl(transform.position, 0.7f, 30f);
                    }
                    return false;
            }
            return false;
        }

        void Face(Vector3 to, float dt)
        {
            Vector3 fl = new Vector3(to.x, 0f, to.z);
            if (fl.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fl), dt * 8f);
        }

        bool ClearShot()
        {
            if (target == null) return false;
            Vector3 from = AimPoint + transform.forward * 0.4f;
            return !Physics.Linecast(from, target.transform.position + Vector3.up * 1.1f, NOArena.FloorMask, QueryTriggerInteraction.Ignore);
        }

        // ranged robots: a short glowing tell, then a volley of slow, dodgeable bolts
        IEnumerator Volley(int shots, float gap, float spread, float boltSpeed)
        {
            slamming = true;
            moveVel = Vector3.zero;
            flash = 0.7f;
            if (lite) { animClip = 1; animT = 0f; }
            NOAudio.Instance.PlayAt(NOSynth.SteamHiss(), transform.position, 0.45f, 2.4f, 1f, 30f);
            // laser-sight tell: a thin red line to the target during the wind-up (read it, then strafe)
            if (target != null)
            {
                Vector3 from = AimPoint + transform.forward * (bodyRadius + 0.3f) + Vector3.up * 0.2f;
                // drawn from the target's side and stopped 2 m short: ending at the chest right under the eye, the
                // tracer's wide (far-end) tip spread into a huge red wedge across the first-person view
                Vector3 to = target.transform.position + Vector3.up * 1.1f;
                Vector3 near = to + (from - to).normalized * Mathf.Min(2f, Vector3.Distance(from, to) * 0.5f);
                NOFx.Instance.Tracer(near, from, new Color(1f, 0.1f, 0.08f, 0.8f), Kind == EnemyKind.Mech ? 0.05f : 0.025f, 0.42f);
            }
            yield return new WaitForSeconds(0.42f);
            for (int i = 0; i < shots && !IsDead && target != null; i++)
            {
                Vector3 aim = target.transform.position + Vector3.up * 1.1f + Random.insideUnitSphere * spread;
                NOBolt.Fire(AimPoint + transform.forward * (bodyRadius + 0.3f) + Vector3.up * 0.2f, aim, damage, boltSpeed, Kind == EnemyKind.Mech ? 0.4f : 0.28f);
                NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.gatlingShots) ?? NOConfig.Instance.arcZap, transform.position, 0.3f, Kind == EnemyKind.Mech ? 0.7f : 1.4f, 1f, 40f);
                yield return new WaitForSeconds(gap);
            }
            yield return new WaitForSeconds(0.25f);
            slamming = false;
        }

        // titan phase 2: red-hot rim, faster, slams twice as often and calls its brood out of the ground
        void Enrage()
        {
            enraged = true;
            speed *= 1.35f;
            attackInterval *= 0.75f;
            specialCd = Mathf.Min(specialCd, 0.8f);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_RimColor", new Color(1f, 0.12f, 0.05f));
                mpb.SetFloat("_RimStrength", 3.4f);
                r.SetPropertyBlock(mpb);
            }
            var g = NOGame.Instance;
            NOFx.Instance.Shockwave(transform.position, 11f, new Color(1f, 0.15f, 0.1f));
            NOUI.Instance.Banner("타이탄 광폭화", "강타가 잦아지고 하수인이 솟아오른다", new Color(1f, 0.25f, 0.2f));
            var roars = NOConfig.Instance.titanRoars != null && NOConfig.Instance.titanRoars.Length > 0 ? NOConfig.Instance.titanRoars : NOConfig.Instance.enemyGrowls;
            NOAudio.Instance.PlayAt(NOConfig.Pick(roars) ?? NOConfig.Instance.enemyGrowl, transform.position, 1f, 0.7f, 1f, 90f);
            g.Player?.AddShake(0.6f);
            NOGame.AutoShot?.Invoke("boss_enraged");
            float hs = g.CurrentWave != null ? g.CurrentWave.healthScale : 1f;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Vector3 p = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 5f;
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas))
                    g.SpawnAt(i % 2 == 0 ? EnemyKind.Runner : EnemyKind.Leaper, hit.position, hs, EnemyAffix.None);
            }
        }

        public const float SlamRadius = 7.5f;

        IEnumerator TitanSlam()
        {
            slamming = true;
            moveVel = Vector3.zero;
            Vector3 c = transform.position;
            const float windup = 1.25f;
            NOFx.Instance.Telegraph(c, SlamRadius, windup, new Color(1f, 0.12f, 0.3f));
            var roars = NOConfig.Instance.titanRoars != null && NOConfig.Instance.titanRoars.Length > 0 ? NOConfig.Instance.titanRoars : NOConfig.Instance.enemyGrowls;
            NOAudio.Instance.PlayAt(NOConfig.Pick(roars) ?? NOConfig.Instance.enemyGrowl, c, 1f, 0.8f, 1f, 60f);
            NOAudio.Instance.Duck(0.4f, windup + 0.4f);   // the slam roar owns the mix
            if (animator != null) { animator.SetInteger(AttackVariantHash, 1); animator.SetTrigger(AttackHash); }
            yield return new WaitForSeconds(windup * 0.7f);
            NOGame.AutoShot?.Invoke("boss_telegraph");
            yield return new WaitForSeconds(windup * 0.3f);
            if (!IsDead)
            {
                NOFx.Instance.Explosion(c + Vector3.up * 0.3f, 3.5f);
                NOFx.Instance.Shockwave(c, SlamRadius, new Color(1f, 0.25f, 0.4f));
                NOAudio.Instance.PlayAt(NOConfig.Instance.grenadeExplode, c, 1f, 0.55f, 1f, 80f);
                foreach (var pw in NOGame.Instance.Pawns)
                {
                    if (pw == null || pw.IsDead) continue;
                    Vector3 d = pw.transform.position - c;
                    bool airborne = d.y > 0.9f;
                    d.y = 0f;
                    if (d.magnitude < SlamRadius && !airborne) pw.TakeDamage(damage * 1.5f, c);
                }
                var lp = NOGame.Instance.Player;
                if (lp != null)
                {
                    float dist = Vector3.Distance(lp.transform.position, c);
                    lp.AddShake(Mathf.Lerp(0.9f, 0.15f, Mathf.Clamp01(dist / 30f)));
                }
            }
            yield return new WaitForSeconds(0.45f);
            slamming = false;
        }

        void TickLeap(float dt)
        {
            leapT += dt / 0.6f;
            float k = Mathf.Clamp01(leapT);
            Vector3 p = Vector3.Lerp(leapFrom, leapTo, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 2.6f;
            Vector3 dir = leapTo - leapFrom; dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
            transform.position = p;
            if (k >= 1f)
            {
                leaping = false;
                controller.enabled = true;
                NOFx.Instance.Impact(transform.position + Vector3.up * 0.05f, Vector3.up, false);
                foreach (var pw in NOGame.Instance.Pawns)
                    if (pw != null && !pw.IsDead && (pw.transform.position - transform.position).sqrMagnitude < 2.2f * 2.2f)
                        pw.TakeDamage(damage, transform.position);
            }
        }

        void StartFuse()
        {
            if (fuse >= 0f) return;
            fuse = 0.55f;
            moveVel = Vector3.zero;
            NOAudio.Instance.PlayAt(NOSynth.SteamHiss(), transform.position, 0.8f, 1.8f, 1f, 30f);
        }

        void TickFuse(float dt)
        {
            fuse -= dt;
            flash = Mathf.Repeat(fuse * 12f, 1f) > 0.5f ? 1f : 0.2f;
            ApplyFlash();
            if (fuse <= 0f)
            {
                fuse = -1f;
                Detonate(1f);
                Kill(false);
            }
        }

        // exploder blast: hurts pawns + turrets (not other infected)
        void Detonate(float scale)
        {
            Vector3 c = AimPoint;
            float radius = 4.2f;
            NOFx.Instance.Explosion(c, radius);
            NOAudio.Instance.PlayAt(NOConfig.Instance.grenadeExplode, c, 0.9f, 1.2f, 1f, 60f);
            foreach (var pw in NOGame.Instance.Pawns)
            {
                if (pw == null || pw.IsDead) continue;
                float d = Vector3.Distance(pw.transform.position + Vector3.up, c);
                if (d < radius) pw.TakeDamage(damage * scale * Mathf.Lerp(1f, 0.35f, d / radius), c);
            }
            // backwards by index: a turret destroyed here removes itself from the list
            var turrets = NOGame.Instance.Turrets;
            for (int i = turrets.Count - 1; i >= 0; i--)
            {
                if (i >= turrets.Count) continue;
                var t = turrets[i];
                if (t != null && !t.IsDestroyed && Vector3.Distance(t.transform.position, c) < radius) t.TakeDamage(damage * scale * 1.5f);
            }
        }

        // Returns true if this hit killed the enemy
        public bool TakeDamage(float amount, Vector3 point, Vector3 direction, bool byPlayer, bool headshot, bool showNumber = true)
        {
            if (IsDead) return false;
            bool crit = false;
            if (byPlayer)
            {
                var st = NOGame.Instance.Player.Stats;
                if (Random.value < st.critChance) { amount *= st.critMult; crit = true; }
                if (st.chainOnHit > 0f && Random.value < st.chainOnHit) NOPassives.ChainHit(this, amount * 0.45f);
                // skill hits normally stay silent; crits still pop a number now and then
                if (!showNumber && crit && Random.value < 0.3f) showNumber = true;
            }
            if (Replica)
            {
                // client: the host owns health; send the hit and show instant local feedback
                if (byPlayer) { Net.NONetSession.Instance?.SendHit(NetId, amount, headshot, direction); NODamage.Add(amount, true); }
                flash = 1.6f;
                if (Kind != EnemyKind.Titan) flinch = Mathf.Min(1f, flinch + 0.5f);
                lastHitTime = Time.time;
                if (!Fodder) healthBar.gameObject.SetActive(true);
                if (byPlayer && showNumber) NOFx.Instance.DamageNumber(point, amount, headshot || crit);
                return false;
            }
            if (!byPlayer) amount *= NOGame.Instance.turretDamageMult;
            else amount = NOItems.ModifyHit(this, amount, crit, showNumber);
            if (Kind == EnemyKind.Shielder && !headshot && Vector3.Dot(direction, transform.forward) < -0.35f)
            {
                amount *= 0.2f;
                NOFx.Instance.Impact(point, -direction, false);
            }
            NODamage.Add(Mathf.Min(amount, Mathf.Max(0f, Health)), byPlayer);
            Health -= amount;
            if (Kind == EnemyKind.Titan && !enraged && Health > 0f && Health < MaxHealth * 0.5f) Enrage();
            // direct hits flash white; ticking skill damage only tints, so swarms under an aura stay readable
            flash = showNumber ? 1.6f : Mathf.Max(flash, 0.3f);
            if (Kind != EnemyKind.Titan) flinch = Mathf.Min(1f, flinch + (byPlayer ? 0.7f : 0.35f));
            lastHitTime = Time.time;
            if (!Fodder) healthBar.gameObject.SetActive(true);
            NOGame.Instance.damageDealt += amount;
            if (byPlayer && showNumber) NOFx.Instance.DamageNumber(point, amount, headshot || crit);
            if (Health <= 0f)
            {
                Die(byPlayer, headshot, direction);
                return true;
            }
            // every direct hit shoves the body along the blow: harder the bigger the bite it took out of it, a third
            // as far for the heavy ones and the elites, never past a sprint. (It was 4 cm: nothing a player could see.)
            if (byPlayer && showNumber && Kind != EnemyKind.Titan)
            {
                Vector3 along = new Vector3(direction.x, 0f, direction.z).normalized;
                bool heavy = Kind == EnemyKind.Bruiser || Kind == EnemyKind.Mech || Affix != EnemyAffix.None || Golden;
                float push = Mathf.Lerp(3f, 7.5f, Mathf.Clamp01(amount / MaxHealth * 2f)) / (heavy ? 3f : 1f);
                knock = Vector3.ClampMagnitude(knock + along * push, 9f);
            }
            return false;
        }

        void ApplyFlash()
        {
            foreach (var r in renderers)
            {
                if (r == null || r.gameObject.name == "Eye") continue;
                r.GetPropertyBlock(mpb);
                mpb.SetFloat("_Flash", flash);
                r.SetPropertyBlock(mpb);
            }
        }

        void Die(bool byPlayer, bool headshot, Vector3 direction)
        {
            IsDead = true;
            NOGame.Instance.OnEnemyKilled(this, byPlayer, headshot);
            // side effects (loot, future net replication, stats UI) subscribe to the event
            GameEvents.RaiseEnemyKilled(new EnemyKilledInfo
            {
                enemy = this, kind = Kind, position = transform.position, byPlayer = byPlayer, headshot = headshot, bounty = Bounty, exp = ExpValue,
            });
            FinishDeath(direction, true);
        }

        // Instant removal without rewards (victory cleanup / fell out of world)
        public void Kill(bool reward)
        {
            if (IsDead) return;
            IsDead = true;
            if (reward) NOGame.Instance.OnEnemyKilled(this, false, false);
            else NOGame.Instance.OnEnemyRemoved(this);
            FinishDeath(Vector3.zero, false);
        }

        void FinishDeath(Vector3 direction, bool gore)
        {
            StopAllCoroutines();
            int dead = NOLayers.DeadEnemy;
            foreach (var t in allTransforms) t.gameObject.layer = dead;
            if (controller != null) controller.enabled = false;
            if (!Replica) NOEnemyPool.FreeId(NetId);
            NetId = 0;
            healthBar.gameObject.SetActive(false);
            if (animator != null) animator.SetTrigger(DieHash);
            if (lite)
            {
                // mass kills: pooled gore and death cries are rationed so a 30-kill aura tick stays readable and cheap
                if (gore && Time.time - lastLiteGore > 0.025f)
                {
                    lastLiteGore = Time.time;
                    NOFx.Instance.KillPop(AimPoint, direction, Kind == EnemyKind.Mech ? 2.5f : Mathf.Clamp(height / 1.7f, 0.7f, 1.4f), PopColor);
                }
                if (gore) PopSfx();
                if (gore && Time.time - lastLiteDeathSfx > 0.3f)   // (the pop is every kill's sound; a voice with each was a wall of them)
                {
                    lastLiteDeathSfx = Time.time;
                    // (a robot breaks with a clank of metal: the explosion it had was two seconds of rumble for each)
                    var clip = NOHorde.Robot(Kind) ? NOConfig.Pick(NOConfig.Instance.impactWorld) : NOConfig.Pick(NOConfig.Instance.enemyDeaths) ?? NOConfig.Instance.enemyDeath;
                    NOAudio.Instance.PlayAt(clip, transform.position, NOHorde.Robot(Kind) ? 0.45f : 0.4f, Random.Range(0.92f, 1.08f) / Mathf.Sqrt(height / 1.8f), 1f, 35f);
                }
                if (Kind == EnemyKind.Mech && !Replica) NOCombat.Explode(AimPoint, 4f, 0f, true);
                if (Kind == EnemyKind.Wraith && gore && !Replica) Detonate(0.5f);
                if ((Affix & EnemyAffix.Volatile) != 0 && gore && !Replica)
                {
                    NOFx.Instance.Explosion(AimPoint, 3.5f);
                    foreach (var pl in NOGame.Instance.Pawns)
                        if (pl != null && !pl.IsDead && (pl.transform.position - transform.position).sqrMagnitude < 3.5f * 3.5f)
                            pl.TakeDamage(18f, transform.position);
                }
                if (gore && !Fodder) GibBurst(direction);
                dieT = 0f;
                // fodder pops and is gone; the rest play out (death clip + sink) before the body goes back to the pool
                float dl = arch != null && arch.clips.Length > 2 ? arch.clipLen[2] : 0.6f;
                StartCoroutine(ReleaseAfter(Fodder ? PopTime + 0.05f : Mathf.Min(2.2f, dl * 0.8f + height * 0.75f + 0.1f)));
                return;
            }
            if (gore)
            {
                NOFx.Instance.KillPop(AimPoint, direction, Kind == EnemyKind.Titan ? 3f : Kind == EnemyKind.Bruiser ? 1.6f : 1f, PopColor);
                PopSfx();
                NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.enemyDeaths) ?? NOConfig.Instance.enemyDeath, transform.position, 0.55f, Random.Range(0.92f, 1.08f) / Mathf.Sqrt(height / 1.8f), 1f, 40f);
            }
            if (Kind == EnemyKind.Titan)
            {
                if (Replica) NOFx.Instance.Explosion(AimPoint, 5f);
                else NOCombat.Explode(AimPoint, 5f, 0f, true);
            }
            if (Kind == EnemyKind.Exploder && gore)
            {
                if (Replica) NOFx.Instance.Explosion(AimPoint, 3.5f);
                else Detonate(0.55f);
            }
            if ((Affix & EnemyAffix.Volatile) != 0 && gore && !Replica)
            {
                NOFx.Instance.Explosion(AimPoint, 3.5f);
                foreach (var pl in NOGame.Instance.Pawns)
                    if (pl != null && !pl.IsDead && (pl.transform.position - transform.position).sqrMagnitude < 3.5f * 3.5f)
                        pl.TakeDamage(18f, transform.position);
            }
            if (gore && Shatter(direction))
            {
                StartCoroutine(ReleaseAfter(0.1f));
                return;
            }
            if (gore) GibBurst(direction);
            StartCoroutine(SinkRoutine());
        }

        // the colour a body bursts in
        Color PopColor => Golden ? new Color(1f, 0.82f, 0.25f) : NOHorde.Robot(Kind) ? new Color(1f, 0.62f, 0.2f)
            : Kind == EnemyKind.Wraith || Kind == EnemyKind.Stalker ? new Color(0.65f, 0.4f, 1f) : new Color(1f, 0.22f, 0.32f);

        // A short snarl before a swing or a leap, at the voice's own pitch, lower for a bigger body. (A groan wound up
        // half as fast again stood in for it, and read as a squeal.)
        void Snarl(Vector3 at, float volume, float range) =>
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.enemySnarls) ?? NOConfig.Instance.enemyGrowl, at, volume, Random.Range(0.93f, 1.08f) / Mathf.Sqrt(height / 1.8f), 1f, range);

        static float lastPopSfx;

        // the pop of a kill, a step higher with every kill of a running streak (rationed: packs die by the dozen)
        void PopSfx()
        {
            if (Time.time - lastPopSfx < 0.045f) return;
            lastPopSfx = Time.time;
            float streak = 1f + Mathf.Min(NOGame.Instance.Combo, 14) * 0.035f;
            NOAudio.Instance.PlayAt(NOSynth.Pop(), AimPoint, 0.6f, streak * Random.Range(0.96f, 1.04f) / Mathf.Sqrt(Mathf.Max(0.6f, height / 1.8f)), 0.5f, 45f);
        }

        static Material gibMat, gibGlow;

        // skinned (non-voxel) bodies: a pop of flesh chunks + a glowing core fleck so every kill reads
        void GibBurst(Vector3 direction)
        {
            if (gibMat == null)
            {
                gibMat = NOMaterials.Lit(new Color(0.28f, 0.05f, 0.06f), 0.1f, 0.35f);
                gibGlow = NOMaterials.Emissive(new Color(1f, 0.2f, 0.12f), 3f);
            }
            int n = Kind == EnemyKind.Titan ? 18 : Kind == EnemyKind.Bruiser || Kind == EnemyKind.Mech ? 10 : Fodder ? 3 : 6;
            if (NODebrisPool.Live > 180) n = Mathf.Min(n, 2);
            Vector3 c = AimPoint;
            float s = Kind == EnemyKind.Titan ? 0.32f : 0.16f;
            for (int i = 0; i < n; i++)
            {
                var d = NODebrisPool.Take();
                if (d == null) break;
                Vector3 push = Random.insideUnitSphere * 3f + direction * Random.Range(2f, 5f) + Vector3.up * Random.Range(2.5f, 5f);
                d.Launch(c + Random.insideUnitSphere * 0.3f, Random.rotation, Vector3.one * s * Random.Range(0.6f, 1.2f), i % 3 == 0 ? gibGlow : gibMat, push, Random.insideUnitSphere * 14f, Random.Range(0.8f, 1.4f));
            }
        }

        // voxel bodies burst into pooled physics cubes; the body itself is hidden and parked for reuse
        bool Shatter(Vector3 direction)
        {
            if (voxelRenderers == null || voxelRenderers.Length == 0) return false;
            Vector3 center = AimPoint;
            // under heavy load only every 2nd/3rd voxel becomes a physics cube
            int stride = NODebrisPool.Live > 160 ? 3 : NODebrisPool.Live > 80 ? 2 : 1, k = 0;
            foreach (var r in voxelRenderers)
            {
                if (k++ % stride != 0) continue;
                var d = NODebrisPool.Take();
                if (d == null) continue;
                var t = r.transform;
                Vector3 push = (t.position - center).normalized * Random.Range(2f, 5f) + direction * Random.Range(3f, 7f) + Vector3.up * Random.Range(2f, 5f);
                d.Launch(t.position, t.rotation, t.lossyScale, r.sharedMaterial, push, Random.insideUnitSphere * 12f, Random.Range(1.1f, 1.9f));
            }
            foreach (var r in renderers) r.enabled = false;
            return true;
        }

        IEnumerator ReleaseAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            NOEnemyPool.Return(this);
        }

        IEnumerator SinkRoutine()
        {
            yield return new WaitForSeconds(2.2f);
            float t = 0f;
            Vector3 start = transform.position;
            while (t < 1.5f)
            {
                t += Time.deltaTime;
                transform.position = start + Vector3.down * t * 0.8f;
                yield return null;
            }
            NOEnemyPool.Return(this);
        }
    }
}
