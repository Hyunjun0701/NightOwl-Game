using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Anything the infected can chase and hurt: the local player or a networked teammate.
    public abstract class NOPawn : MonoBehaviour
    {
        // IsDead = out of the fight (downed or bled out); Downed = can still be revived
        public bool IsDead { get; protected set; }
        public bool Downed { get; protected set; }
        public abstract void TakeDamage(float amount, Vector3 source);
    }
}

namespace NightOwl.Net
{
    // A teammate on another machine: voxel soldier in class colours, interpolated from pose packets.
    // On the host it is also a pawn the horde targets; damage is forwarded to the owning client.
    public class NORemotePlayer : NOPawn
    {
        public byte Slot { get; private set; }
        public string DisplayName { get; private set; } = "팀원";
        struct Sample { public float time; public RemotePose pose; }
        readonly Queue<Sample> buffer = new Queue<Sample>();
        Sample from, to;
        bool hasPose;
        Transform body, head, gun;
        TMPro.TextMeshPro tag;
        const float InterpDelay = 0.1f;

        public static NORemotePlayer Create(byte slot, string name, PlayerClass cls)
        {
            var go = new GameObject($"Remote Player {slot}");
            go.layer = NOLayers.Player;
            var r = go.AddComponent<NORemotePlayer>();
            r.Slot = slot;
            r.DisplayName = name;
            r.Build(name, cls);
            return r;
        }

        Animator anim;
        Vector3 lastPos;
        float shootTimer;
        bool wasDead;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int ShootId = Animator.StringToHash("Shoot");
        static readonly int MeleeId = Animator.StringToHash("Melee");
        static readonly int DeadId = Animator.StringToHash("Dead");
        PlayerClass cls;

        // weapon in the hands: katana for the samurai, rifle-type blaster for everyone else (also used by the menu portraits).
        // Rigged bodies: guns follow the right hand (NOWeaponGrip keeps them pointing along the aim); the sword is the
        // pack's own skinned model on the body's bones (SkinSword).
        static GameObject KitGun(PlayerClass c)
        {
            var cfg = NOConfig.Instance;
            var m = c == PlayerClass.Sniper ? cfg.railModel : c == PlayerClass.Engineer ? cfg.shotgunModel : c == PlayerClass.Gunslinger && cfg.pistolModel != null ? cfg.pistolModel : cfg.rifleModel;
            return m != null && m.name.StartsWith("Scifi") ? m : null;
        }

        // The pack's sword is a skinned mesh on the pack's skeleton: bound to this body's bones of the same names it
        // sits in the fist the way the sword clips were animated (a blade on the wrist joint at a fixed tilt stood
        // beside the hand). False when the body is not on that skeleton.
        static bool SkinSword(Transform model, GameObject swordModel, Material dark)
        {
            var src = swordModel != null ? swordModel.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (src == null) return false;
            var all = model.GetComponentsInChildren<Transform>(true);
            Transform Bone(Transform b) => b == null ? null : System.Array.Find(all, t => t.name == b.name);
            var bones = System.Array.ConvertAll(src.bones, Bone);
            if (bones.Length == 0 || System.Array.IndexOf(bones, null) >= 0) return false;
            var go = new GameObject("Katana") { layer = model.gameObject.layer };
            go.transform.SetParent(model, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = src.sharedMesh;
            smr.bones = bones;
            smr.rootBone = Bone(src.rootBone);
            smr.updateWhenOffscreen = true;   // bounds from the skinned blade: the source bounds belong to another hierarchy
            // the pack's materials by part: Brown = grip, Metal_Dark = the blade's flats, Metal = its edges, guard and
            // pommel. Steel flats with a glowing red edge, as the box katana had.
            var steel = NOMaterials.Lit(new Color(0.75f, 0.78f, 0.84f), 0.6f, 0.8f);
            var edge = NOMaterials.Emissive(new Color(1f, 0.15f, 0.2f), 4f);
            var mats = src.sharedMaterials;
            for (int k = 0; k < mats.Length; k++)
            {
                string n = mats[k] != null ? mats[k].name : "";
                mats[k] = n.Contains("Brown") ? dark : n.Contains("Dark") ? steel : edge;
            }
            smr.sharedMaterials = mats;
            return true;
        }

        // A blade mount in a humanoid body's right fist: along the knuckle line, out past the index finger, edge away
        // from the wrist. Measured on the body's own bones in the rest pose it is spawned in, so it holds on any
        // skeleton, and it rides the hand bone, so slashes swing it. Null when the body has no humanoid hand.
        static Transform FistMount(Animator a)
        {
            if (a == null || !a.isHuman) return null;
            Transform hand = a.GetBoneTransform(HumanBodyBones.RightHand), mid = a.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
                index = a.GetBoneTransform(HumanBodyBones.RightIndexProximal), little = a.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            if (hand == null || mid == null || index == null || little == null) return null;
            FistGrip(hand.position, mid.position, index.position, little.position, out var at, out var rot);
            var t = new GameObject("Katana").transform;
            t.SetParent(hand, false);
            t.rotation = rot;
            t.localScale = Vector3.one / Mathf.Max(0.0001f, hand.lossyScale.x);
            t.position = at;
            return t;
        }

        // Where a blade sits in a right fist, from the wrist and three knuckles of the open hand: +Z runs across the
        // knuckles out past the index finger (the blade), -Y points from the wrist to the knuckles (its cutting edge).
        // The mount is 15 cm down the grip from the fist, which closes just under the guard.
        public static void FistGrip(Vector3 hand, Vector3 mid, Vector3 index, Vector3 little, out Vector3 at, out Quaternion rot)
        {
            Vector3 palm = mid - hand;
            Vector3 along = (index - little).normalized;
            Vector3 inward = Vector3.Cross(palm.normalized, along);   // out of the palm, where the fingers curl to
            rot = Quaternion.LookRotation(along, -palm.normalized);
            at = hand + palm * 0.8f + inward * (palm.magnitude * 0.3f) - along * 0.15f;
        }

        public static Transform AttachWeapon(Transform model, PlayerClass c, Transform fallbackParent)
        {
            var def = NOClasses.Get(c);
            var animator = model.GetComponent<Animator>();
            Transform hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (hand == null)
                foreach (var t in model.GetComponentsInChildren<Transform>())
                    if (t.name == "Hand.R" || (hand == null && t.name == "Wrist.R")) { hand = t; if (t.name == "Hand.R") break; }
            var gun = new GameObject("Weapon").transform;
            if (hand != null)
            {
                gun.SetParent(model, true);
                var grip = gun.gameObject.AddComponent<NOWeaponGrip>();
                grip.hand = hand;
                grip.body = model;
                grip.sword = c == PlayerClass.Samurai;
            }
            else
            {
                // non-humanoid fallback (Kenney blocky): chest height where both hands meet
                gun.SetParent(model, false);
                float inv0 = 1f / Mathf.Max(0.0001f, model.lossyScale.x);
                gun.localPosition = new Vector3(0.06f, 1.02f, 0.36f) * inv0;
            }
            float inv = 1f / Mathf.Max(0.0001f, model.lossyScale.x);
            gun.localScale = Vector3.one * inv;
            var armor = NOMaterials.Lit(new Color(0.1f, 0.11f, 0.14f), 0.6f, 0.5f);
            var glow = NOMaterials.Emissive(def.color, 3f);
            if (c == PlayerClass.Samurai && SkinSword(model, NOConfig.Instance.swordModel, armor))
            {
                // the blade is on the bones; `gun` stays as the empty hand anchor
            }
            else if (c == PlayerClass.Samurai)
            {
                // bodies off the pack's skeleton: a box katana, in the fist of a humanoid body, else on the wrist
                var blade = FistMount(animator) ?? gun;
                var steel = NOMaterials.Lit(new Color(0.75f, 0.78f, 0.84f), 0.6f, 0.8f);
                // katana proportions: a 25 cm grip, a square guard, a 74 cm blade 3 cm deep with the red edge on its
                // cutting side (the first version, 6 cm deep and 1.5 cm thick, read as a plank next to a drawn face)
                NOMaterials.Part(PrimitiveType.Cube, blade, new Vector3(0f, 0f, 0.1f), new Vector3(0.026f, 0.032f, 0.25f), armor);
                NOMaterials.Part(PrimitiveType.Cube, blade, new Vector3(0f, 0f, 0.232f), new Vector3(0.07f, 0.075f, 0.012f), steel);
                NOMaterials.Part(PrimitiveType.Cube, blade, new Vector3(0f, 0.003f, 0.61f), new Vector3(0.007f, 0.026f, 0.74f), steel);
                NOMaterials.Part(PrimitiveType.Cube, blade, new Vector3(0f, -0.013f, 0.61f), new Vector3(0.009f, 0.008f, 0.74f), NOMaterials.Emissive(new Color(1f, 0.15f, 0.2f), 4f));
                foreach (var t in blade.GetComponentsInChildren<Transform>()) t.gameObject.layer = model.gameObject.layer;
            }
            else if (KitGun(c) != null)
            {
                var vm = NOViewmodels.FromModel(gun, KitGun(c), NOBodyRig.GunLength[(int)c], def.color, def.color, out _, out _);
                vm.transform.localPosition = new Vector3(0f, 0.02f, 0.02f);
                foreach (var r in vm.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                foreach (var t in vm.GetComponentsInChildren<Transform>()) t.gameObject.layer = model.gameObject.layer;
            }
            else
            {
                // body sits forward of the grip so the stock rests against the shoulder
                float len = c == PlayerClass.Sniper ? 0.95f : 0.62f;
                NOMaterials.Part(PrimitiveType.Cube, gun, new Vector3(0f, 0.02f, len * 0.3f), new Vector3(0.07f, 0.11f, len), armor);
                NOMaterials.Part(PrimitiveType.Cube, gun, new Vector3(0f, -0.07f, 0.02f), new Vector3(0.05f, 0.12f, 0.06f), armor);
                NOMaterials.Part(PrimitiveType.Cube, gun, new Vector3(0f, 0.085f, len * 0.35f), new Vector3(0.025f, 0.018f, len * 0.7f), glow);
                if (c == PlayerClass.Sniper) NOMaterials.Part(PrimitiveType.Cube, gun, new Vector3(0f, 0.12f, len * 0.2f), new Vector3(0.05f, 0.05f, 0.24f), armor);
                if (c == PlayerClass.Engineer) NOMaterials.Part(PrimitiveType.Cube, gun, new Vector3(0f, -0.06f, len * 0.4f), new Vector3(0.06f, 0.05f, len * 0.5f), NOMaterials.Lit(new Color(0.45f, 0.3f, 0.12f), 0.7f, 0.5f));
            }
            return gun;
        }

        // animated blocky soldier (Kenney Blocky Characters) in class colours; voxel fallback if the asset is missing
        bool BuildAnimated(string name, PlayerClass c)
        {
            var cfg = NOConfig.Instance;
            var models = cfg.teammateModels;
            if (models == null || (int)c >= models.Length || models[(int)c] == null || cfg.teammateController == null) return false;
            var def = NOClasses.Get(c);
            var m = Instantiate(models[(int)c], transform);
            m.name = "Model";
            NOClasses.TintBody(m, c);
            body = m.transform;
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.identity;
            // normalise to 1.8 m regardless of the source scale
            var rs = m.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                float h = Mathf.Max(0.1f, b.size.y);
                body.localScale = Vector3.one * (1.8f / h);
                body.localPosition = new Vector3(0f, -(b.min.y - transform.position.y) * (1.8f / h), 0f);
            }
            baseY = body.localPosition.y;
            anim = m.GetComponent<Animator>();
            if (anim == null) anim = m.AddComponent<Animator>();
            anim.runtimeAnimatorController = c == PlayerClass.Samurai && cfg.teammateMeleeController != null ? cfg.teammateMeleeController : cfg.teammateController;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var r in m.GetComponentsInChildren<Renderer>()) r.gameObject.layer = NOLayers.Player;
            gun = AttachWeapon(m.transform, c, transform);
            rig = NOBodyRig.Attach(m, c);
            if (rig != null) rig.owned = true;
            head = new GameObject("Aim").transform;
            head.SetParent(transform, false);
            head.localPosition = Vector3.up * 1.5f;
            // team ring at the feet: readable teammate colour even in the neon glare
            NOMaterials.Ring(transform, Vector3.up * 0.04f, 0.55f, 0.05f, NOMaterials.Emissive(def.color, 4f), 20, 0.7f);
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r.transform.IsChildOf(gun) || r.name == "Seg") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return true;
        }

        void Build(string name, PlayerClass c)
        {
            cls = c;
            BuildTag(name, c);
            if (BuildAnimated(name, c)) return;
            var def = NOClasses.Get(c);
            var armor = NOMaterials.Lit(new Color(0.12f, 0.13f, 0.16f), 0.7f, 0.5f);
            var trim = NOMaterials.Lit(def.color * 0.8f, 0.4f, 0.6f);
            var glow = NOMaterials.Emissive(def.color, 3f);
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            // voxel soldier: legs, torso, pack, head + visor, shoulder pads
            NOMaterials.Part(PrimitiveType.Cube, body, new Vector3(-0.15f, 0.42f, 0f), new Vector3(0.22f, 0.84f, 0.26f), armor);
            NOMaterials.Part(PrimitiveType.Cube, body, new Vector3(0.15f, 0.42f, 0f), new Vector3(0.22f, 0.84f, 0.26f), armor);
            NOMaterials.Part(PrimitiveType.Cube, body, new Vector3(0f, 1.18f, 0f), new Vector3(0.62f, 0.7f, 0.34f), trim);
            NOMaterials.Part(PrimitiveType.Cube, body, new Vector3(0f, 1.2f, -0.24f), new Vector3(0.44f, 0.5f, 0.16f), armor);
            NOMaterials.Part(PrimitiveType.Cube, body, new Vector3(-0.4f, 1.42f, 0f), new Vector3(0.2f, 0.16f, 0.36f), armor);
            NOMaterials.Part(PrimitiveType.Cube, body, new Vector3(0.4f, 1.42f, 0f), new Vector3(0.2f, 0.16f, 0.36f), armor);
            head = new GameObject("Head").transform;
            head.SetParent(body, false);
            head.localPosition = new Vector3(0f, 1.72f, 0f);
            NOMaterials.Part(PrimitiveType.Cube, head, Vector3.zero, new Vector3(0.34f, 0.34f, 0.34f), armor);
            NOMaterials.Part(PrimitiveType.Cube, head, new Vector3(0f, 0.02f, 0.17f), new Vector3(0.28f, 0.08f, 0.02f), glow);
            gun = new GameObject("Gun").transform;
            gun.SetParent(body, false);
            gun.localPosition = new Vector3(0.28f, 1.25f, 0.35f);
            NOMaterials.Part(PrimitiveType.Cube, gun, Vector3.zero, new Vector3(0.08f, 0.12f, 0.6f), armor);
            NOMaterials.Part(PrimitiveType.Cube, gun, new Vector3(0f, 0.07f, 0.1f), new Vector3(0.03f, 0.02f, 0.4f), glow);
            foreach (var rr in GetComponentsInChildren<Renderer>()) rr.gameObject.layer = NOLayers.Player;
        }

        public int PosesReceived { get; private set; }

        void BuildTag(string name, PlayerClass c)
        {
            var def = NOClasses.Get(c);
            // name tag
            var tgo = new GameObject("Name Tag");
            tgo.transform.SetParent(transform, false);
            tgo.transform.localPosition = Vector3.up * 2.3f;
            tag = tgo.AddComponent<TMPro.TextMeshPro>();
            tag.font = NOUI.Font;
            tag.text = $"{name}  <size=70%>{def.nameKr}</size>";
            tag.fontSize = 2.4f;
            tag.alignment = TMPro.TextAlignmentOptions.Center;
            tag.color = def.color;
            tag.outlineWidth = 0.25f;
            tag.outlineColor = new Color32(0, 0, 0, 220);
            tag.rectTransform.sizeDelta = new Vector2(6f, 1f);
        }

        public void Push(RemotePose pose)
        {
            PosesReceived++;
            buffer.Enqueue(new Sample { time = Time.time, pose = pose });
            while (buffer.Count > 8) buffer.Dequeue();
            IsDead = (pose.flags & 1) != 0;
            Downed = (pose.flags & 8) != 0;
        }

        void Update()
        {
            // render slightly in the past and interpolate between the two bracketing samples
            float renderTime = Time.time - InterpDelay;
            while (buffer.Count > 0 && buffer.Peek().time <= renderTime)
            {
                from = to;
                to = buffer.Dequeue();
                if (!hasPose) { from = to; hasPose = true; }
            }
            if (!hasPose) return;
            float span = Mathf.Max(0.001f, to.time - from.time);
            float k = Mathf.Clamp01((renderTime - from.time) / span);
            transform.position = Vector3.Lerp(from.pose.pos, to.pose.pos, k);
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(from.pose.yaw, to.pose.yaw, k), 0f);
            float pitch = Mathf.LerpAngle(from.pose.pitch, to.pose.pitch, k);
            bool firing = (to.pose.flags & 2) != 0;
            var def = NOClasses.Get(cls);
            if (rig != null)
            {
                // the pose packets carry where the teammate is and whether they fire: the rest is read off the motion
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                Vector3 v = (transform.position - lastPos) / dt;
                lastPos = transform.position;
                rig.velocity = v;
                airborne = Mathf.Abs(v.y) > 1.5f ? airborne + dt : 0f;
                rig.grounded = airborne < 0.1f;
                rig.sprinting = new Vector2(v.x, v.z).sqrMagnitude > 7f * 7f;
                rig.dead = IsDead || Downed;
                rig.aim = Quaternion.Euler(pitch, transform.eulerAngles.y, 0f);
                if (flinch > 0.5f) rig.Hurt();
                flinch = 0f;
                shootTimer -= dt;
                if (firing && !IsDead && shootTimer <= 0f)
                {
                    shootTimer = cls == PlayerClass.Samurai ? 0.4f : cls == PlayerClass.Sniper ? 0.9f : cls == PlayerClass.Engineer ? 0.7f : 0.12f;
                    if (cls == PlayerClass.Samurai) rig.Slash(); else rig.Fire();
                }
                head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            else if (anim != null)
            {
                // locomotion from the interpolated velocity, one-shot attack clips while firing
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                Vector3 v = transform.position - lastPos;
                v.y = 0f;
                anim.SetFloat(SpeedId, v.magnitude / dt, 0.12f, dt);
                lastPos = transform.position;
                // body language on top of the clips: lean into sprints / strafes, collapse when downed, flinch on hits
                Vector3 local = Quaternion.Inverse(transform.rotation) * (v / dt);
                float fwdLean = Mathf.Clamp(local.z * 1.6f, -6f, 16f);
                float sideLean = Mathf.Clamp(-local.x * 2.2f, -14f, 14f);
                flinch = Mathf.MoveTowards(flinch, 0f, dt * 4f);
                var want = Downed && !IsDead ? Quaternion.Euler(68f, 0f, 8f) : Quaternion.Euler(fwdLean + flinch * -14f, 0f, sideLean);
                body.localRotation = Quaternion.Slerp(body.localRotation, want, 1f - Mathf.Exp(-dt * (Downed ? 4f : 9f)));
                if (body.localScale.y > 0f)
                {
                    float drop = Downed && !IsDead ? 0.35f : 0f;
                    downedDrop = Mathf.MoveTowards(downedDrop, drop, dt * 1.2f);
                    body.localPosition = new Vector3(body.localPosition.x, baseY + downedDrop * 0.4f, body.localPosition.z);
                }
                if (IsDead != wasDead) { anim.SetBool(DeadId, IsDead); wasDead = IsDead; }
                shootTimer -= dt;
                if (firing && !IsDead && shootTimer <= 0f)
                {
                    shootTimer = cls == PlayerClass.Samurai ? 0.4f : cls == PlayerClass.Sniper ? 0.9f : 0.3f;
                    anim.SetTrigger(cls == PlayerClass.Samurai ? MeleeId : ShootId);
                }
                head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            else
            {
                head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                gun.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                body.localRotation = IsDead ? Quaternion.Euler(0f, 0f, 80f) : Quaternion.identity;
            }
            if (firing && cls != PlayerClass.Samurai && Random.value < 0.35f)
            {
                Vector3 dir = Quaternion.Euler(pitch, transform.eulerAngles.y, 0f) * Vector3.forward;
                Vector3 muzzle = transform.position + Vector3.up * 1.3f + transform.right * 0.25f + dir * 0.6f;
                NOFx.Instance.Tracer(muzzle, muzzle + dir * 40f, def.color, 0.025f, 0.05f);
            }
            var cam = NOGame.Instance.Player.Cam.transform;
            tag.transform.rotation = Quaternion.LookRotation(tag.transform.position - cam.position);
        }

        float flinch, downedDrop, baseY, airborne;
        NOBodyRig rig;

        // host side: the horde hit this teammate -> tell their machine
        public override void TakeDamage(float amount, Vector3 source)
        {
            flinch = 1f;
            if (IsDead) return;
            NONetSession.Instance?.SendDamage(Slot, amount, source);
        }
    }

    // Client side: replicated enemies keyed by network id (id -> pooled replica body).
    public static class NOEnemyReplicas
    {
        static readonly Dictionary<ushort, NOEnemy> map = new Dictionary<ushort, NOEnemy>();
        public static int Count => map.Count;

        public static void Reset() => map.Clear();

        public static void Apply(ushort id, EnemyKind kind, Vector3 pos, float yaw, float hp01, byte flags)
        {
            if (!map.TryGetValue(id, out var e) || e == null || e.IsDead || e.Kind != kind)
            {
                e = NOEnemy.CreateReplica(kind, id, pos, yaw);
                map[id] = e;
            }
            e.PushReplicaState(pos, yaw, hp01, flags);
        }

        public static void Remove(ushort id, bool killed)
        {
            if (!map.TryGetValue(id, out var e)) return;
            map.Remove(id);
            if (e != null && !e.IsDead) e.ReplicaDie(killed);
        }
    }

    // keeps a held gun in the right hand but pointed along the body's facing (clip-independent aim)
    public class NOWeaponGrip : MonoBehaviour
    {
        public Transform hand, body;
        public bool sword;
        // the local player's third-person body: the gun points along the real shot line, not just the body's facing
        public bool useAim;
        public Quaternion aim;

        void LateUpdate()
        {
            if (hand == null || body == null) return;
            transform.position = hand.position;
            // blades ride the wrist (so slashes swing), angled up-forward; guns stay on the aim line
            transform.rotation = sword
                ? Quaternion.LookRotation(Vector3.Slerp(body.forward, hand.up, 0.35f) + body.up * 0.9f, -body.forward)
                : useAim ? aim : Quaternion.LookRotation(body.forward, body.up);
        }
    }
}
