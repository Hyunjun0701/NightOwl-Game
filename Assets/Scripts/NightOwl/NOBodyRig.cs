using UnityEngine;

namespace NightOwl
{
    // An operative's body in motion, on the controllers NightOwlMotion builds: legs that follow the direction of
    // travel, hands that hold the weapon on the real shot line, a torso that leans into the aim, recoil, a landing
    // dip, closed fists and blinking eyes. Whoever owns the body (the local player's NOPlayerBody, a remote
    // teammate) reports what it is doing each frame; an unowned body (class cards, showcase shots) stands at the ready.
    [DefaultExecutionOrder(-40)]   // after the owner's report (NOPlayerBody, -50), before the hair sways (NOSpringBones, -30)
    public class NOBodyRig : MonoBehaviour
    {
        // ---- the owner's report
        [System.NonSerialized] public bool owned;
        [System.NonSerialized] public Vector3 velocity;     // world, m/s
        [System.NonSerialized] public bool grounded = true, sliding, sprinting, sighted, dead;
        [System.NonSerialized] public Vector3 travel;       // where a slide or dash is going (world)
        [System.NonSerialized] public float reload;         // 0, or how far through a reload (0..1)
        [System.NonSerialized] public Quaternion aim = Quaternion.identity;   // the shot line

        public Transform Gun => gunR;

        enum Style { Long, Twin, Blade }

        struct Arm
        {
            public Transform upper, lower, hand;
            public Quaternion frame;        // hand space: +Z along the fingers, +Y out of the back of the hand
            public Vector3 curl;            // hand space: the axis the fingers close around
            public float palm;              // wrist to knuckles
            public Transform[] fingers;     // index, middle, ring, little: three joints each
            public Quaternion[] open;
        }

        Animator anim;
        Style style;
        Vector4 stride;
        Transform hips, spine, chest, upperChest, neck, head;
        Transform thighL, shinL, footL, thighR, shinR, footR;
        Arm armL, armR;
        Transform gunR, gunL;
        float gunLength, kick;
        SkinnedMeshRenderer face;
        int blinkShape = -1;
        float clock, lastFire = -99f, hold = 1f, rest, go, lean = 1f, recoilR, recoilL, flinch, dip, dipWant, ready, guard, stretch = 1f, strideGone, bodyGone, gaitFix = 1f, curl, blink = 2f, fallSpeed;
        Transform torso;       // the highest chest bone the skeleton has
        Quaternion headRest, chestRest;   // the head and the chest facing straight ahead, in the body's own axes
        const float MaxStride = 1.15f;    // how much longer than the captured stride the legs reach (at 1.22 a sprint's feet slid)
        const int GuardLayer = 1, ArmsLayer = 2;   // over the legs (0), as NightOwlMotion stacks them
        bool wasGrounded = true, wasSliding, leftNext;
        int cut;

        static readonly int MoveX = Animator.StringToHash("MoveX"), MoveZ = Animator.StringToHash("MoveZ"), Rate = Animator.StringToHash("Rate"),
            VSpeed = Animator.StringToHash("VSpeed"), Grounded = Animator.StringToHash("Grounded"), Slide = Animator.StringToHash("Slide"),
            Dead = Animator.StringToHash("Dead"), SlideIn = Animator.StringToHash("SlideIn"), Roll = Animator.StringToHash("Roll"),
            Lunge = Animator.StringToHash("Lunge"), Land = Animator.StringToHash("Land"), SlashId = Animator.StringToHash("Slash"),
            ThrowId = Animator.StringToHash("Throw"), Cut = Animator.StringToHash("Cut"), ClimbId = Animator.StringToHash("Climb"),
            StanceId = Animator.StringToHash("Stance");

        // metres along the barrel, by PlayerClass (the samurai carries no gun)
        public static readonly float[] GunLength = { 0.78f, 1f, 0f, 0.72f, 0.34f };
        static readonly float[] Kick = { 1f, 2.4f, 0f, 2f, 1.3f };

        // Puts a freshly spawned, armed body (still in its rest pose) on the operative controllers. Null when the
        // body is not humanoid or the motion packs were never built: it keeps the controller it has.
        public static NOBodyRig Attach(GameObject body, PlayerClass c)
        {
            var cfg = NOConfig.Instance;
            int k = (int)c;
            var anim = body.GetComponent<Animator>();
            // (-motion-off: the pack controller stays, for a motion sheet of what the body did before this)
            if (anim == null || !anim.isHuman || cfg.operativeControllers == null || k >= cfg.operativeControllers.Length || cfg.operativeControllers[k] == null || NOGame.HasArg("-motion-off")) return null;
            anim.runtimeAnimatorController = cfg.operativeControllers[k];
            // The pose below is added onto the clip's every frame: an animator culled off screen (a teammate behind
            // the camera) stops rewriting the bones, and the offsets would pile up on last frame's until the body
            // had sunk out of sight for good.
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var rig = body.AddComponent<NOBodyRig>();
            rig.Init(anim, c, cfg.operativeStride[k]);
            return rig;
        }

        void Init(Animator a, PlayerClass c, Vector4 reach)
        {
            anim = a;
            stride = reach;
            style = c == PlayerClass.Samurai ? Style.Blade : c == PlayerClass.Gunslinger ? Style.Twin : Style.Long;
            gunLength = GunLength[(int)c];
            kick = Kick[(int)c];
            Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
            hips = B(HumanBodyBones.Hips);
            spine = B(HumanBodyBones.Spine);
            chest = B(HumanBodyBones.Chest);
            upperChest = B(HumanBodyBones.UpperChest);
            neck = B(HumanBodyBones.Neck);
            head = B(HumanBodyBones.Head);
            headRest = Quaternion.Inverse(transform.rotation) * head.rotation;
            torso = upperChest != null ? upperChest : chest != null ? chest : spine;
            chestRest = Quaternion.Inverse(transform.rotation) * torso.rotation;
            thighL =B(HumanBodyBones.LeftUpperLeg); shinL = B(HumanBodyBones.LeftLowerLeg); footL = B(HumanBodyBones.LeftFoot);
            thighR = B(HumanBodyBones.RightUpperLeg); shinR = B(HumanBodyBones.RightLowerLeg); footR = B(HumanBodyBones.RightFoot);
            armL = MakeArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftIndexProximal);
            armR = MakeArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightIndexProximal);
            var grip = GetComponentInChildren<Net.NOWeaponGrip>();
            if (grip != null && style != Style.Blade)
            {
                // the hands follow the weapon here, not the weapon a hand
                gunR = grip.transform;
                DestroyImmediate(grip);
                if (style == Style.Twin)
                {
                    gunL = Instantiate(gunR.gameObject, gunR.parent).transform;
                    gunL.name = "Weapon L";
                }
            }
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
                for (int i = 0; i < smr.sharedMesh.blendShapeCount && blinkShape < 0; i++)
                    if (smr.sharedMesh.GetBlendShapeName(i).EndsWith("EYE_Close")) { face = smr; blinkShape = i; }
        }

        // The hand's own axes, measured on the open hand of the rest pose (palms down): they hold on any skeleton.
        Arm MakeArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, HumanBodyBones firstFinger)
        {
            var a = new Arm { upper = anim.GetBoneTransform(upper), lower = anim.GetBoneTransform(lower), hand = anim.GetBoneTransform(hand) };
            // Unity lists a hand's finger bones thumb first, three each: index, middle, ring and little follow in order
            a.fingers = new Transform[12];
            a.open = new Quaternion[12];
            for (int i = 0; i < 12; i++)
            {
                a.fingers[i] = anim.GetBoneTransform(firstFinger + i);
                if (a.fingers[i] != null) a.open[i] = a.fingers[i].localRotation;
            }
            Transform index = a.fingers[0], middle = a.fingers[3], little = a.fingers[9];
            Vector3 along = middle.position - a.hand.position, across = (index.position - little.position).normalized;
            Vector3 palm = Vector3.Cross(along.normalized, across);
            if (Vector3.Dot(palm, transform.up) > 0f) palm = -palm;   // out of the palm: down, in the rest pose
            a.palm = along.magnitude;
            a.frame = Quaternion.Inverse(a.hand.rotation) * Quaternion.LookRotation(along, -palm);
            a.curl = Quaternion.Inverse(a.hand.rotation) * Vector3.Cross(along.normalized, palm);
            return a;
        }

        public void Fire()
        {
            lastFire = clock;
            if (style == Style.Twin && leftNext) recoilL = 1f; else recoilR = 1f;
            leftNext = !leftNext;
        }

        public void Slash()
        {
            lastFire = clock;
            anim.SetInteger(Cut, cut);
            anim.SetTrigger(SlashId);
            cut = 1 - cut;
        }

        // a class dash: the samurai lunges behind the blade, everyone else rolls
        public void Dash(Vector3 direction)
        {
            travel = direction;
            anim.SetTrigger(style == Style.Blade ? Lunge : Roll);
        }

        // up and over a ledge, facing it (the owner carries the body along the clip's own travel)
        // shortcut: only the local player's body plays it, a teammate's climb shows as a jump; to upgrade, send it over the net
        public void Climb(Vector3 direction)
        {
            travel = direction;
            anim.SetTrigger(ClimbId);
        }

        public void Throw() => anim.SetTrigger(ThrowId);
        public void Hurt()
        {
            flinch = 1f;
            dipWant = Mathf.Max(dipWant, 0.05f);
        }

        void LateUpdate()
        {
            float dt = anim.updateMode == AnimatorUpdateMode.UnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (dt <= 0f) return;
            clock += dt;
            if (!owned) aim = transform.rotation;
            var state = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0) : anim.GetCurrentAnimatorStateInfo(0);
            bool dashing = state.IsTag("Dash"), down = state.IsTag("Down") || dead;
            Drive(dt, dashing, state.IsName("Move"));
            var arms = anim.IsInTransition(ArmsLayer) ? anim.GetNextAnimatorStateInfo(ArmsLayer) : anim.GetCurrentAnimatorStateInfo(ArmsLayer);
            bool swinging = arms.IsTag("Arms"), throwing = arms.IsTag("Left");
            float pace = new Vector2(velocity.x, velocity.z).magnitude;
            bool taken = dashing || down || swinging, running = !taken && sprinting && !sighted && clock - lastFire > 0.4f;
            // with nothing shot at for a moment (at once on a sprint) the weapon comes down off the shot line to a
            // carry, and is back up at once (a body nobody owns, on a class card, keeps it up)
            bool easy = !taken && !sighted && (running || owned && reload <= 0f && clock - lastFire > 1.6f);
            rest = Mathf.MoveTowards(rest, easy ? 1f : 0f, dt * (easy ? (running ? 6f : 3f) : 10f));
            go = Mathf.MoveTowards(go, Mathf.Clamp01(pace / 3f), dt * 5f);
            // The arms leave the weapon for anything that takes them. Carried on the move, pistols go with the
            // clip's own swinging arms; a long gun stays in both hands (in one pumping fist it swung round like a club).
            hold = Mathf.MoveTowards(hold, taken || style != Style.Long && easy && pace > 2f ? 0f : 1f, dt * 7f);
            lean = Mathf.MoveTowards(lean, dashing || down ? 0f : 1f, dt * 6f);
            recoilR *= Mathf.Exp(-dt * 13f);
            recoilL *= Mathf.Exp(-dt * 13f);
            flinch *= Mathf.Exp(-dt * 8f);
            // the body settles into its stance as it slows to a stand (the sword guard, or a shooter's feet apart),
            // and is out of it at once to act
            float settle = grounded && !sliding && !down && !dashing ? Mathf.Clamp01(1f - pace / 2.5f) : 0f;
            guard = Mathf.MoveTowards(guard, settle, dt * (settle < guard ? 10f : 4f));
            anim.SetLayerWeight(GuardLayer, guard);
            curl = Mathf.MoveTowards(curl, sliding && !down ? 1f : 0f, dt * 6f);
            Stance(dt, pace);
            Lean();
            Face();
            if (style != Style.Blade && gunR != null) Weapons(throwing);
            if (style == Style.Blade) Close(armR, 78f);
            Blink(dt);
        }

        // Root motion is "handled" here by dropping it: the owner moves the body. Declaring this is also what keeps
        // the animator working the clips' own travel out (Animator.velocity), which Drive paces the stride by.
        void OnAnimatorMove() { }

        // ---------------------------------------------------------------- the animator
        void Drive(float dt, bool dashing, bool striding)
        {
            // a slide or a dash turns the whole body the way it goes; otherwise it faces where its owner faces
            if (transform.parent != null)
            {
                bool turned = (sliding || dashing) && !dead && new Vector2(travel.x, travel.z).sqrMagnitude > 0.01f;
                Quaternion want = turned ? Quaternion.LookRotation(new Vector3(travel.x, 0f, travel.z)) : transform.parent.rotation;
                transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-dt * 16f));
            }
            // the velocity in the body's own axes, in the clips' own metres
            Vector3 local = Quaternion.Inverse(transform.rotation) * new Vector3(velocity.x, 0f, velocity.z) / (anim.humanScale * transform.lossyScale.y);
            Vector2 want2 = new Vector2(local.x, local.z);
            float speed = want2.magnitude, rate = 1f;
            if (speed > 0.01f)
            {
                // the clips reach only so far each way (an ellipse through the fastest of each)
                float ahead = want2.y >= 0f ? (sprinting ? stride.w : stride.z) : stride.y;
                float reach = 1f / Mathf.Sqrt(Sq(want2.x / speed / stride.x) + Sq(want2.y / speed / ahead));
                if (speed > reach) want2 *= reach / speed;
            }
            // The stride plays as fast as it takes to keep the planted foot still: the speed the body has against
            // the speed its clips are placed at in the blend. The blend does not go quite as its clips are placed
            // (straight back is two diagonals, a fifth slower), so `gaitFix` leans the rate until the ground the
            // stride has covered the body's way over the last half second matches the ground the body has (within
            // one stride the clips' travel surges and sags: a rate that chased it ran fast). A body faster than its
            // clips reaches longer and steps quicker by equal parts (legs wound up to 1.6 times the captured pace
            // read as a film run fast): the reach up to `MaxStride`, the rate up to 1.6, more for the short steps
            // of a run backwards, never a crawl.
            Vector3 gait = anim.velocity;
            float body = new Vector2(velocity.x, velocity.z).magnitude, longer = 1f;
            float placed = want2.magnitude * anim.humanScale * transform.lossyScale.y;
            if (striding && grounded && guard < 0.05f && body > 1f && placed > 0.5f)
            {
                float k = 1f - Mathf.Exp(-dt * 2.5f), top = Mathf.Lerp(1.6f, 1.85f, Mathf.Clamp01(-want2.y / 2f));
                strideGone = Mathf.Lerp(strideGone, (gait.x * velocity.x + gait.z * velocity.z) / body * stretch, k);
                bodyGone = Mathf.Lerp(bodyGone, body, k);
                // (no further than the rate and the reach can follow: it would only have to come back)
                if (strideGone > 0.5f) gaitFix = Mathf.Clamp(gaitFix * Mathf.Pow(bodyGone / strideGone, dt * 2f), 0.7f, Mathf.Clamp(top * MaxStride * placed / body, 1f, 1.5f));
                float need = body / placed * gaitFix;
                longer = Mathf.Clamp(Mathf.Sqrt(need), 0.85f, MaxStride);
                rate = Mathf.Clamp(need / longer, 0.75f, top);
            }
            else strideGone = bodyGone = 0f;
            stretch = Mathf.Lerp(stretch, longer, 1f - Mathf.Exp(-dt * 10f));
            anim.SetFloat(MoveX, want2.x, 0.09f, dt);
            anim.SetFloat(MoveZ, want2.y, 0.09f, dt);
            anim.SetFloat(Rate, rate, 0.12f, dt);
            anim.SetFloat(VSpeed, Mathf.Clamp(velocity.y / 7.5f, -1f, 1f), 0.05f, dt);
            anim.SetFloat(StanceId, style == Style.Blade ? 0f : 1f);   // (every frame: an animator switched off and on forgets it)
            anim.SetBool(Grounded, grounded);
            anim.SetBool(Dead, dead);
            anim.SetBool(Slide, sliding);
            if (sliding && !wasSliding) anim.SetTrigger(SlideIn);
            wasSliding = sliding;
            if (!grounded) fallSpeed = -velocity.y;
            else if (!wasGrounded)
            {
                // touchdown: the knees give, and a real drop lands in a crouch
                dipWant = Mathf.Clamp(fallSpeed * 0.014f, 0f, 0.2f);
                if (fallSpeed > 13f && !dead) anim.SetTrigger(Land);
            }
            wasGrounded = grounded;
        }

        static float Sq(float v) => v * v;

        // ---------------------------------------------------------------- the pose, over the clips
        // The body from the hips up tips forward into a ready stance (the captured stand rests back on its heels,
        // which reads as leaning away from the fight) and drops on a landing; the feet stay where the clip put them.
        void Stance(float dt, float pace)
        {
            dipWant *= Mathf.Exp(-dt * 7f);
            dip = Mathf.Lerp(dip, dipWant, 1f - Mathf.Exp(-dt * 28f));
            // a little at a stand and running forwards or backwards (the captured runner leans well away from the way
            // she faces going backwards: this takes some of it back), none in the air or in the sword stance,
            // which has its own
            float ahead = Vector3.Dot(velocity, transform.forward);
            float stand = 6f * Mathf.Clamp01(1f - pace / 3f), run = 4f * Mathf.Clamp01(ahead / 5f) + 6f * Mathf.Clamp01(-ahead / 4f);
            // A gun carrier stands upright with the weapon down, and leans well into a run with it carried: upright
            // over running legs, arms still, she read as a doll being carried (the sprint clip leans on its own).
            float want = !grounded || sliding ? 0f : style == Style.Blade ? (stand + run) * lean * (1f - guard)
                : (stand * (1f - rest) + run + (sprinting ? 3f : 8f) * rest * Mathf.Clamp01(ahead / 5f)) * lean;
            ready = Mathf.Lerp(ready, want, 1f - Mathf.Exp(-dt * 8f));
            float longer = grounded && !sliding && pace > 0.5f ? stretch - 1f : 0f;
            if (dip < 0.002f && ready < 0.05f && Mathf.Abs(longer) < 0.01f) return;
            Vector3 l = footL.position, r = footR.position;
            Quaternion lr = footL.rotation, rr = footR.rotation;
            if (longer != 0f)
            {
                // a longer stride: each foot that much farther from under the hips along the way the body goes
                Vector3 way = new Vector3(velocity.x, 0f, velocity.z) / pace;
                l += way * (Vector3.Dot(l - hips.position, way) * longer);
                r += way * (Vector3.Dot(r - hips.position, way) * longer);
            }
            hips.position -= transform.up * (dip + Mathf.Max(0f, longer) * 0.35f);   // lower, to reach that far with a bent knee
            hips.rotation = Quaternion.AngleAxis(ready, transform.right) * hips.rotation;
            Reach(thighL, shinL, footL, l, thighL.position + transform.forward);
            Reach(thighR, shinR, footR, r, thighR.position + transform.forward);
            footL.rotation = lr;
            footR.rotation = rr;
        }

        // the torso bends into the aim a bone at a time and the head finishes it; hits hunch it, shots rock it back
        void Lean()
        {
            Vector3 f = aim * Vector3.forward;
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, -60f, 60f) * lean;
            float jolt = Mathf.Max(recoilR, recoilL) * kick;
            Vector3 right = transform.right, up = transform.up;
            // a long gun is shot from a bladed stance: left shoulder forward, face still on the target
            float blade = style == Style.Long ? 20f * hold * lean * (1f - 0.6f * rest) : 0f;
            // in a slide the clip lies flat on its back: the torso sits up out of it (`curl`)
            Turn(spine, pitch * 0.2f + flinch * 12f + curl * 20f, right);
            Turn(spine, blade, up);
            Turn(chest, pitch * 0.25f - jolt * 2.2f + curl * 16f, right);
            Turn(upperChest, pitch * 0.25f, right);
            Turn(neck, pitch * 0.12f, right);
            Turn(neck, -blade * 0.5f, up);
            Turn(head, pitch * 0.12f - flinch * 5f, right);
            Turn(head, -blade * 0.5f, up);
        }

        // The face stays on the target whatever the clip under it does with the head (a run bobs it, a stance bows
        // it): most of the way to the aim, less as the body turns away from it (a slide sideways, a dash).
        void Face()
        {
            Quaternion want = aim * headRest;
            float w = 0.65f * lean * Mathf.InverseLerp(110f, 60f, Quaternion.Angle(transform.rotation * headRest, want));
            head.rotation = Quaternion.Slerp(head.rotation, want, w);
        }

        static void Turn(Transform bone, float degrees, Vector3 axis)
        {
            if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        // gun space: where a right hand closes on the grip and a left hand cups the fore-end
        static readonly Quaternion GripR = Quaternion.LookRotation(new Vector3(0f, 0.05f, 1f), Vector3.right);
        static readonly Quaternion GripL = Quaternion.LookRotation(new Vector3(0f, 0.05f, 1f), Vector3.left);
        static readonly Quaternion Cup = Quaternion.LookRotation(new Vector3(0.6f, 0.1f, 0.75f), new Vector3(-0.2f, -1f, 0.1f));
        static readonly Vector3 GripAt = new Vector3(0f, -0.07f, -0.03f);

        void Weapons(bool throwing)
        {
            float t = Mathf.SmoothStep(0f, 1f, hold);
            if (style == Style.Long)
            {
                // the butt in the shoulder pocket: the grip that far ahead of the joint, a little in and below it
                Quaternion rot = aim * Quaternion.Euler(-recoilR * kick * 4.5f, 0f, 0f);
                Vector3 at = armR.upper.position + aim * new Vector3(-0.05f, sighted ? -0.075f : -0.11f, gunLength * 0.38f + 0.03f - recoilR * kick * 0.05f);
                if (rest > 0f)
                {
                    // The carry. At a stand: the muzzle down and across the body, the grip in by the ribs. On the
                    // move: across the chest, both elbows bent, the muzzle out past the left shoulder and a little
                    // down, riding on the chest so the gun rocks with the run.
                    float r = Mathf.SmoothStep(0f, 1f, rest);
                    Quaternion level = Quaternion.Euler(0f, aim.eulerAngles.y, 0f), body = torso.rotation * Quaternion.Inverse(chestRest);
                    rot = Quaternion.Slerp(rot, Quaternion.Slerp(level * Quaternion.Euler(24f, -22f, 0f), body * Quaternion.Euler(15f, -55f, 0f), go), r);
                    at = Vector3.Lerp(at, armR.upper.position + Vector3.Lerp(level * new Vector3(-0.12f, -0.22f, 0.12f), body * new Vector3(-0.14f, -0.1f, 0.24f), go), r);
                }
                // reloading: the muzzle comes up and the gun rolls its magazine well towards the free hand
                float work = Mathf.Sin(Mathf.Clamp01(reload * 1.25f) * Mathf.PI);
                rot *= Quaternion.Euler(-14f * work, 0f, 24f * work);
                Grip(armR, gunR, at, rot, GripR, 1f, t);
                Vector3 fore = new Vector3(0f, -0.035f, gunLength * 0.3f);
                if (reload > 0f)
                {
                    // the free hand: off the fore-end, down to the belt for a magazine, up into the well, back
                    Vector3 well = new Vector3(0f, -0.16f, 0.07f), belt = gunR.InverseTransformPoint(hips.position - transform.right * 0.17f + transform.forward * 0.1f);
                    fore = reload < 0.15f ? Vector3.Lerp(fore, well, reload / 0.15f) : reload < 0.4f ? Vector3.Lerp(well, belt, (reload - 0.15f) / 0.25f)
                        : reload < 0.7f ? Vector3.Lerp(belt, well, (reload - 0.4f) / 0.3f) : Vector3.Lerp(well, fore, (reload - 0.7f) / 0.3f);
                }
                Support(armL, gunR, fore, throwing ? 0f : t);
            }
            else
            {
                // a pistol out in front of each shoulder; a reload tips both muzzles up
                float tip = Mathf.Sin(Mathf.Clamp01(reload) * Mathf.PI);
                Pistol(armR, gunR, GripR, 1f, recoilR, tip, t);
                Pistol(armL, gunL, GripL, -1f, recoilL, tip, throwing ? 0f : t);
            }
        }

        void Pistol(Arm arm, Transform gun, Quaternion grip, float side, float recoil, float tip, float t)
        {
            // arms out but not locked, the left gun a little lower and nearer than the right: two straight arms side
            // by side read as one stiff pose, and guns drawn in to the chest as carrying a tray
            Quaternion rot = aim * Quaternion.Euler(-recoil * kick * 9f - tip * 58f, 0f, 0f);
            Vector3 at = arm.upper.position + aim * new Vector3(-0.05f * side, (side > 0f ? -0.04f : -0.09f) + tip * 0.1f, (side > 0f ? 0.45f : 0.39f) - recoil * kick * 0.04f - tip * 0.12f);
            if (rest > 0f)
            {
                // the carry: both muzzles down, the hands in front of the hips
                float r = Mathf.SmoothStep(0f, 1f, rest);
                Quaternion level = Quaternion.Euler(0f, aim.eulerAngles.y, 0f);
                rot = Quaternion.Slerp(rot, level * Quaternion.Euler(50f, 6f * side, 0f), r);
                at = Vector3.Lerp(at, arm.upper.position + level * new Vector3(0.03f * side, -0.3f, 0.2f), r);
            }
            Grip(arm, gun, at, rot, grip, side, t);
        }

        // One hand (`side` 1 right, -1 left) takes a weapon's grip with the weapon at `at`/`rot`, as far as `t`
        // says: at 0 the arm keeps the clip's pose. The weapon then sits in that hand wherever the arm ended up,
        // so it never floats off it.
        void Grip(Arm arm, Transform gun, Vector3 at, Quaternion rot, Quaternion grip, float side, float t)
        {
            // wrist: behind the grip by most of a palm, off to the back of the hand by half its thickness
            Vector3 wrist = GripAt - grip * Vector3.forward * (arm.palm * 0.75f) + grip * Vector3.up * 0.025f;
            Quaternion fk0 = arm.upper.rotation, fk1 = arm.lower.rotation, fk2 = arm.hand.rotation;
            Vector3 elbow = arm.upper.position + aim * new Vector3(0.35f * side, -0.9f, -0.1f);
            Reach(arm.upper, arm.lower, arm.hand, at + rot * wrist, elbow);
            Twist(arm, rot * grip * Quaternion.Inverse(arm.frame));
            if (t < 1f)
            {
                arm.upper.rotation = Quaternion.Slerp(fk0, arm.upper.rotation, t);
                arm.lower.rotation = Quaternion.Slerp(fk1, arm.lower.rotation, t);
                arm.hand.rotation = Quaternion.Slerp(fk2, arm.hand.rotation, t);
            }
            Quaternion held = arm.hand.rotation * arm.frame * Quaternion.Inverse(grip);
            gun.SetPositionAndRotation(arm.hand.position - held * wrist, held);
            Close(arm, 70f);
        }

        // the other hand under a long gun's fore-end (`fore`, gun space), palm up
        void Support(Arm arm, Transform gun, Vector3 fore, float t)
        {
            if (t <= 0f) return;
            Quaternion fk0 = arm.upper.rotation, fk1 = arm.lower.rotation, fk2 = arm.hand.rotation;
            Vector3 wrist = fore - Cup * Vector3.forward * (arm.palm * 0.7f) + Cup * Vector3.up * 0.03f;
            Reach(arm.upper, arm.lower, arm.hand, gun.TransformPoint(wrist), arm.upper.position + aim * new Vector3(-0.3f, -1f, 0.1f));
            Twist(arm, gun.rotation * Cup * Quaternion.Inverse(arm.frame));
            if (t < 1f)
            {
                arm.upper.rotation = Quaternion.Slerp(fk0, arm.upper.rotation, t);
                arm.lower.rotation = Quaternion.Slerp(fk1, arm.lower.rotation, t);
                arm.hand.rotation = Quaternion.Slerp(fk2, arm.hand.rotation, t);
            }
            else Close(arm, 48f);
        }

        // Two bones reach for a point: the end of `lower` goes to `target` (as near as the limb's length allows),
        // the joint between them bending towards `pole`.
        static void Reach(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
        {
            Vector3 root = upper.position;
            float a = Vector3.Distance(root, lower.position), b = Vector3.Distance(lower.position, end.position);
            Vector3 to = target - root;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.001f, (a + b) * 0.999f);
            Vector3 dir = to.normalized;
            float along = (d * d + a * a - b * b) / (2f * d);
            Vector3 side = Vector3.ProjectOnPlane(pole - root, dir).normalized;
            Vector3 joint = root + dir * along + side * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(lower.position - root, joint - root) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, root + dir * d - lower.position) * lower.rotation;
        }

        // The hand turns to `rot`; the forearm takes half of the roll about its own length, as a real one does
        // (all of it in the wrist pinches the skin there).
        static void Twist(Arm arm, Quaternion rot)
        {
            Vector3 axis = (arm.hand.position - arm.lower.position).normalized;
            Quaternion delta = rot * Quaternion.Inverse(arm.hand.rotation);
            Vector3 v = Vector3.Project(new Vector3(delta.x, delta.y, delta.z), axis);
            var roll = new Quaternion(v.x, v.y, v.z, delta.w);
            float n = Mathf.Sqrt(Quaternion.Dot(roll, roll));
            if (n > 1e-5f)
            {
                roll = new Quaternion(roll.x / n, roll.y / n, roll.z / n, roll.w / n);
                arm.lower.rotation = Quaternion.Slerp(Quaternion.identity, roll, 0.5f) * arm.lower.rotation;
            }
            arm.hand.rotation = rot;
        }

        // four fingers close by `degrees` at the first two joints (less at the tip) around whatever the hand holds
        static void Close(Arm arm, float degrees)
        {
            Vector3 axis = arm.hand.rotation * arm.curl;
            for (int i = 0; i < arm.fingers.Length; i++)
            {
                var f = arm.fingers[i];
                if (f == null) continue;
                f.localRotation = arm.open[i];
                f.rotation = Quaternion.AngleAxis(i % 3 == 2 ? degrees * 0.7f : degrees, axis) * f.rotation;
            }
        }

        void Blink(float dt)
        {
            if (face == null) return;
            blink -= dt;
            if (blink < -0.14f) blink = Random.Range(2.2f, 5f);
            face.SetBlendShapeWeight(blinkShape, dead ? 100f : blink < 0f ? 100f * Mathf.Sin(-blink / 0.14f * Mathf.PI) : 0f);
        }
    }
}
