using UnityEngine;

namespace NightOwl
{
    // The local operative's own body for the third-person view: the class model, colours and weapon teammates see
    // (NOClasses.SpawnBody), driven by the local player's motion. Slides, dashes, lift flights and class skills
    // leave a trail of frozen, hue-shifted copies of the pose behind it.
    [DefaultExecutionOrder(-50)]   // before NOWeaponGrip: the gun follows the hand after the chest has pitched
    public class NOPlayerBody : MonoBehaviour
    {
        public Transform Muzzle { get; private set; }

        NOPlayer player;
        NOClassAbility ability;
        Animator anim;
        NOBodyRig rig;   // null on a body the operative controllers cannot drive: the pack clips and the lean below move it
        Transform chest;
        Net.NOWeaponGrip grip;
        Renderer[] renderers;
        SkinnedMeshRenderer[] skins;
        bool shown = true, wasDead, wasDashing, wasClimbing;
        float lastFire = -99f, lastThrow = -99f, lastHurt = -99f, nextShoot;
        Vector3 lastPos;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int ShootId = Animator.StringToHash("Shoot");
        static readonly int MeleeId = Animator.StringToHash("Melee");
        static readonly int DeadId = Animator.StringToHash("Dead");

        public static NOPlayerBody Create(NOPlayer p, PlayerClass c)
        {
            var m = NOClasses.SpawnBody(c, p.transform.position);
            if (m == null) return null;
            m.name = "Body";
            float y = m.transform.position.y - p.transform.position.y;
            m.transform.SetParent(p.transform, false);
            m.transform.localPosition = new Vector3(0f, y, 0f);
            m.transform.localRotation = Quaternion.identity;
            var b = m.AddComponent<NOPlayerBody>();
            b.Init(p);
            return b;
        }

        void Init(NOPlayer p)
        {
            player = p;
            ability = p.GetComponent<NOClassAbility>();
            anim = GetComponent<Animator>();
            anim.updateMode = AnimatorUpdateMode.Normal;   // SpawnBody animates menu portraits on unscaled time
            anim.applyRootMotion = false;
            rig = GetComponent<NOBodyRig>();
            if (rig != null) rig.owned = true;
            chest = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Chest) : null;
            if (chest == null)
                foreach (var t in GetComponentsInChildren<Transform>())
                    if (t.name == "Chest") { chest = t; break; }
            grip = GetComponentInChildren<Net.NOWeaponGrip>();
            Transform gun = rig != null ? rig.Gun : grip != null ? grip.transform : null;
            if (gun != null)
            {
                Muzzle = new GameObject("Muzzle").transform;
                Muzzle.SetParent(gun, false);
                Muzzle.localPosition = new Vector3(0f, 0.03f, 0.7f);
            }
            renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers) r.gameObject.layer = NOLayers.Player;
            skins = GetComponentsInChildren<SkinnedMeshRenderer>();
            lastPos = p.transform.position;
            // alpha-blended flat colour: additive copies over a lit street all bleached to the same pale lavender
            ghostMat = NOMaterials.SmokeInstance(Color.white);
            ghostMat.mainTexture = Texture2D.whiteTexture;
            block = new MaterialPropertyBlock();
            SetShown(false);
        }

        public void SetShown(bool on)
        {
            if (shown == on) return;
            shown = on;
            foreach (var r in renderers) if (r != null) r.forceRenderingOff = !on;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 v = (player.transform.position - lastPos) / dt;
            lastPos = player.transform.position;
            var w = player.Weapons;
            if (rig != null)
            {
                Report(v, w);
                if (shown) UpdateGhosts();
                return;
            }
            anim.SetFloat(SpeedId, player.Grounded ? new Vector2(v.x, v.z).magnitude : 0f, 0.1f, dt);
            if (player.IsDead != wasDead) { wasDead = player.IsDead; anim.SetBool(DeadId, wasDead); }
            if (w.LastFireTime != lastFire)
            {
                lastFire = w.LastFireTime;
                if (Time.time >= nextShoot)
                {
                    nextShoot = Time.time + 0.25f;
                    anim.SetTrigger(w.Melee || w.Unarmed ? MeleeId : ShootId);
                }
            }
            // body language on top of the clips: lie back into a slide, lunge into a dash, lean into runs and strafes
            Vector3 local = Quaternion.Inverse(player.transform.rotation) * v;
            Quaternion want = player.IsDead ? Quaternion.identity
                : player.Rolling ? Quaternion.Euler(-52f, 0f, 14f)
                : player.Dashing ? Quaternion.Euler(26f, 0f, 0f)
                : Quaternion.Euler(Mathf.Clamp(local.z * 1.4f, -6f, 14f), 0f, Mathf.Clamp(-local.x * 2f, -12f, 12f));
            transform.localRotation = Quaternion.Slerp(transform.localRotation, want, 1f - Mathf.Exp(-dt * 10f));
            if (!shown) return;
            // the chest follows the look pitch and the gun points along the real shot line
            if (chest != null && !player.IsDead) chest.rotation = Quaternion.AngleAxis(player.Pitch * 0.5f, player.transform.right) * chest.rotation;
            if (grip != null)
            {
                grip.useAim = !player.IsDead;
                grip.aim = player.AimRotation;
            }
            UpdateGhosts();
        }

        // what the player is doing this frame, for NOBodyRig to act out
        void Report(Vector3 v, NOWeaponController w)
        {
            rig.velocity = v;
            rig.grounded = player.Grounded || player.Climbing;
            rig.sliding = player.Rolling;
            rig.sprinting = player.Sprinting;
            rig.sighted = w.Aiming;
            rig.dead = player.IsDead;
            rig.reload = w.ReloadProgress;
            rig.aim = player.AimRotation;
            if (player.Rolling || player.Dashing) rig.travel = player.TravelDirection;
            if (player.Dashing && !wasDashing) rig.Dash(player.TravelDirection);
            wasDashing = player.Dashing;
            if (player.Climbing && !wasClimbing) rig.Climb(player.ClimbDirection);
            wasClimbing = player.Climbing;
            if (w.LastFireTime != lastFire)
            {
                lastFire = w.LastFireTime;
                if (!(w.Melee || w.Unarmed)) rig.Fire();
                else if (!player.Dashing) rig.Slash();   // the dash's own cut is in its lunge
            }
            if (w.LastThrowTime != lastThrow)
            {
                lastThrow = w.LastThrowTime;
                rig.Throw();
            }
            if (player.LastDamageTime != lastHurt)
            {
                lastHurt = player.LastDamageTime;
                rig.Hurt();
            }
        }

        // ---------------------------------------------------------------- afterimages
        const int MaxGhosts = 6;
        const float GhostLife = 0.42f;
        const float GhostDelay = 0.07f;   // a copy shows once the body has moved off it (drawn on top it bleached the body)
        const float GhostStep = 0.85f;    // metres between copies: one every few frames piled into a single muddy smear

        class Ghost
        {
            public Mesh[] mesh;
            public Matrix4x4[] mtx;
            public float born = -99f;
            public Vector3 at;
        }

        readonly Ghost[] ghosts = new Ghost[MaxGhosts];
        int ghostNext;
        Vector3 ghostAt;
        Material ghostMat;
        MaterialPropertyBlock block;
        static readonly int TintId = Shader.PropertyToID("_TintColor");
        // a copy ages cyan, violet, pink: neighbours on the colour wheel, so overlapping copies stay clean
        // (one hue per copy with yellow in the set mixed to olive and brown)
        static readonly Color[] GhostHues = { new Color(0.02f, 0.85f, 0.91f), new Color(0.54f, 0.35f, 0.84f), new Color(1f, 0.16f, 0.43f) };

        void UpdateGhosts()
        {
            bool trail = !player.IsDead && (player.Blurring || (ability != null && ability.ActiveLeft > 0f && player.HorizontalSpeed > 2f));
            Vector3 here = player.transform.position;
            if (trail && (here - ghostAt).sqrMagnitude >= GhostStep * GhostStep)
            {
                ghostAt = here;
                var g = ghosts[ghostNext];
                if (g == null)
                {
                    g = ghosts[ghostNext] = new Ghost { mesh = new Mesh[skins.Length], mtx = new Matrix4x4[skins.Length] };
                    for (int i = 0; i < skins.Length; i++) g.mesh[i] = new Mesh { name = "Afterimage" };
                }
                for (int i = 0; i < skins.Length; i++)
                {
                    // useScale: the copy stays in the renderer's own space, so its full matrix (FBX scale included) places it
                    skins[i].BakeMesh(g.mesh[i], true);
                    g.mtx[i] = skins[i].transform.localToWorldMatrix;
                }
                g.born = Time.time;
                g.at = here + Vector3.up;
                ghostNext = (ghostNext + 1) % MaxGhosts;
            }
            Vector3 eye = player.Cam.transform.position;
            foreach (var g in ghosts)
            {
                if (g == null) continue;
                float age = Time.time - g.born;
                if (age >= GhostLife || age < GhostDelay) continue;
                // a copy the camera is passing through would wash the whole view
                if ((g.at - eye).sqrMagnitude < 1.6f * 1.6f) continue;
                int step = Mathf.Min((int)(age / GhostLife * GhostHues.Length), GhostHues.Length - 1);
                Color c = GhostHues[step];
                // stepped like the palette, not a smooth fade; the particle shader doubles tint and alpha (80, 58, 36 % cover)
                block.SetColor(TintId, new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, 0.4f - step * 0.11f));
                for (int i = 0; i < g.mesh.Length; i++)
                    for (int s = 0; s < g.mesh[i].subMeshCount; s++)
                        Graphics.DrawMesh(g.mesh[i], g.mtx[i], ghostMat, NOLayers.IgnoreRaycast, null, s, block, false, false);
            }
        }

        void OnDestroy()
        {
            foreach (var g in ghosts)
                if (g != null)
                    foreach (var m in g.mesh) Destroy(m);
            if (ghostMat != null) Destroy(ghostMat);
        }
    }
}
