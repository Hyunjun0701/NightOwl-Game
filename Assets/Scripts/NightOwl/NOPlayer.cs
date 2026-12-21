using System.Collections;
using UnityEngine;

namespace NightOwl
{
    // The player: CharacterController movement, mouse look, health/regen, interaction with turret pads and the shop
    // console. The camera sits either at the eye (first person) or on a boom over the right shoulder (third person).
    public class NOPlayer : NOPawn
    {
        public const float BaseMaxHealth = 100f;

        public float MaxHealth { get; private set; } = BaseMaxHealth;
        public readonly PlayerStats Stats = new PlayerStats();
        public float Health { get; private set; } = BaseMaxHealth;
        public Transform CameraTransform => cameraRig;
        public Camera Cam { get; private set; }
        public NOWeaponController Weapons { get; private set; }
        public bool Grounded => controller != null && controller.isGrounded;
        public float Speed01 { get; private set; }
        public NOTurretPad FocusedPad { get; private set; }
        public bool NearShop { get; private set; }
        public float LastDamageTime { get; private set; } = -99f;
        public Vector3 LastDamageSource { get; private set; }

        CharacterController controller;
        Transform cameraRig;
        Transform cameraHolder;   // the eye: every weapon, interaction and build ray starts here
        Transform viewT;          // the camera itself: on the eye in first person, on the shoulder boom in third
        float yaw, pitch;
        public float Pitch => pitch;
        public Quaternion AimRotation => cameraHolder.rotation;
        Vector3 velocity;
        bool controlEnabled;
        float bobTime;
        float landKick;
        public float LandKick => landKick;
        float shake;
        float recoilPitch, recoilYaw;
        float stepTimer;
        bool wasGrounded;
        Vector3 spawnPoint;
        Vector3 spawnForward;

        const float WalkSpeed = 5.6f;
        const float SprintSpeed = 8.6f;
        const float JumpHeight = 1.25f;
        const float Gravity = -24f;

        public void Spawn(Vector3 position, Vector3 forward)
        {
            spawnPoint = position;
            spawnForward = forward;
            gameObject.layer = NOLayers.Player;
            gameObject.tag = "Untagged";

            controller = gameObject.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.38f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.slopeLimit = 50f;
            controller.stepOffset = 0.45f;
            controller.skinWidth = 0.04f;

            cameraRig = new GameObject("Camera Rig").transform;
            cameraRig.SetParent(transform, false);
            cameraRig.localPosition = new Vector3(0f, 1.62f, 0f);
            cameraHolder = new GameObject("Eye").transform;
            cameraHolder.SetParent(cameraRig, false);
            viewT = new GameObject("Main Camera").transform;
            viewT.SetParent(cameraHolder, false);
            viewT.gameObject.tag = "MainCamera";
            Cam = viewT.gameObject.AddComponent<Camera>();
            Cam.nearClipPlane = 0.02f;
            Cam.farClipPlane = NOArena.IsMegacity ? 760f : 400f;
            Cam.fieldOfView = NOSettings.Fov;
            Cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
            Cam.allowHDR = true;
            viewT.gameObject.AddComponent<AudioListener>();
            NOPostFx.Attach(Cam);
            NOPixel.Attach(Cam);

            Weapons = gameObject.AddComponent<NOWeaponController>();
            Weapons.Init(this, cameraHolder);

            // third person: a lamp over the shoulder, so the body's back and the ground around it read on a dark street
            heroLight = new GameObject("Hero Light").AddComponent<Light>();
            heroLight.transform.SetParent(transform, false);
            heroLight.transform.localPosition = new Vector3(0.5f, 2.4f, -1.3f);
            heroLight.type = LightType.Point;
            heroLight.range = 5.5f;
            heroLight.shadows = LightShadows.None;
            heroLight.enabled = false;

            Teleport(position, forward);
        }

        public void Teleport(Vector3 position, Vector3 forward)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
            yaw = Quaternion.LookRotation(forward).eulerAngles.y;
            pitch = 4f;
            velocity = Vector3.zero;
            climbTimer = 0f;
            ApplyLook();
        }

        public void SetControlEnabled(bool enabled)
        {
            controlEnabled = enabled;
            Cam.enabled = enabled || NOGame.Instance == null || NOGame.Instance.State != GameState.Title;
            if (Weapons != null) Weapons.SetVisible(enabled);
            if (enabled) NOGame.SetCursor(false);
        }

        public void SetCameraActive(bool active)
        {
            Cam.enabled = active;
            var listener = Cam.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = active;
        }

        void Update()
        {
            if (NOGame.Instance.Paused) return;
            float dt = Time.deltaTime;

            if (controlEnabled && NOInput.ViewToggle) SetThirdPerson(!ThirdPerson);
            if (IsDead && climbTimer > 0f)
            {
                climbTimer = 0f;
                controller.enabled = true;
            }
            if (controlEnabled && !IsDead)
            {
                Look(dt);
                Move(dt);
                UpdateInteraction();
            }
            else if (Downed && controller.enabled)
            {
                // crawl
                Look(dt);
                Vector2 mv = NOInput.Move;
                Vector3 wish = (transform.right * mv.x + transform.forward * mv.y) * 1.1f;
                velocity.y = controller.isGrounded ? -2f : velocity.y + Gravity * dt;
                controller.Move((wish + Vector3.up * velocity.y) * dt);
            }
            else if (!IsDead && controller.enabled)
            {
                velocity.y += Gravity * dt;
                controller.Move(new Vector3(0f, velocity.y, 0f) * dt);
                if (controller.isGrounded) velocity.y = -2f;
            }

            if (!IsDead && Time.time - LastDamageTime > 5f && Health < MaxHealth)
            {
                Health = Mathf.Min(MaxHealth, Health + (3f + MaxHealth * 0.02f) * dt);
            }

            if (transform.position.y < -12f && !IsDead)
            {
                Teleport(spawnPoint, spawnForward);
                NOUI.Instance.Toast("추락 — 지휘 덱으로 복귀", NOUI.Amber);
            }

            UpdateCameraEffects(dt);
        }

        void Look(float dt)
        {
            Vector2 look = NOInput.Look * NOSettings.Sensitivity;
            if (NOSettings.InvertY) look.y = -look.y;
            float aimScale = Weapons != null && Weapons.Aiming ? 0.55f : 1f;
            yaw += look.x * aimScale;
            pitch -= look.y * aimScale;
            pitch = Mathf.Clamp(pitch, -85f, 85f);
            ApplyLook();
        }

        void ApplyLook()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cameraRig.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        // ---------------------------------------------------------------- climbing
        // A jump at a wall with a ledge in reach goes over it: the body is carried up the face until the ledge is
        // where the climb clip takes it, then goes the clip's own way up and on to it. That way (ClimbUp_1m_RM on
        // these bodies, as -autotest-motion logs it frame by frame) is a straight line at a steady pace, 1.02 m up and
        // 1.72 m on: a hand on the edge 0.33 m ahead of where it starts, a foot on top by the middle. The line goes
        // through the corner of the wall, so the controller is off for it.
        public const float ClimbTime = 0.7f;   // the climb clip, as fast as NightOwlMotion plays it
        const float ClimbRise = 1.02f, ClimbAdvance = 1.72f, ClimbStand = 0.33f;
        const float ClimbReach = 2.5f;         // the highest ledge above the feet a run up the wall makes
        static readonly float[] LedgeDepth = { 0.4f, 0.14f };   // a ledge to stand on, then the top of a thin wall
        float climbTimer, wallKick;
        Vector3 climbFrom, climbStart, climbTo;
        public bool Climbing => climbTimer > 0f;
        public Vector3 ClimbDirection { get; private set; }

        // Where the body would stand on the ledge `ahead` of it, `depth` in from its edge. False without a wall at
        // the chest, a top within reach of the feet or room to stand up there.
        bool Ledge(Vector3 ahead, out Vector3 stand, out float depth)
        {
            stand = default;
            depth = 0f;
            Vector3 feet = transform.position;
            int mask = NOArena.FloorMask;
            if (!Physics.SphereCast(feet + Vector3.up * 0.9f, 0.25f, ahead, out var wall, 0.6f, mask, QueryTriggerInteraction.Ignore) || Mathf.Abs(wall.normal.y) > 0.35f) return false;
            Vector3 into = -new Vector3(wall.normal.x, 0f, wall.normal.z).normalized;
            float r = controller.radius * 0.9f;
            foreach (float d in LedgeDepth)
            {
                Vector3 over = new Vector3(wall.point.x, feet.y + ClimbReach + 0.3f, wall.point.z) + into * d;
                if (!Physics.Raycast(over, Vector3.down, out var top, ClimbReach - 0.2f, mask, QueryTriggerInteraction.Ignore) || top.normal.y < 0.7f) continue;
                Vector3 at = top.point + Vector3.up * 0.06f;
                if (at.y - feet.y > ClimbReach) continue;
                if (Physics.CheckCapsule(at + Vector3.up * r, at + Vector3.up * (controller.height - r), r, mask, QueryTriggerInteraction.Ignore)) continue;
                // nothing over the head on the way up, and nothing between here and there above the ledge (a
                // taller wall with a floor inside it passes the tests before this one)
                Vector3 above = new Vector3(feet.x, at.y + 0.5f, feet.z);
                if (above.y > feet.y + 1.7f && Physics.Linecast(feet + Vector3.up * 1.7f, above + Vector3.up * 1.2f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Linecast(above, at + Vector3.up * 0.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                stand = at;
                depth = d;
                ClimbDirection = into;
                return true;
            }
            return false;
        }

        // takes hold of the ledge the body would stand on at `stand`
        void BeginClimb(Vector3 stand, float depth)
        {
            Vector3 into = ClimbDirection, edge = stand - into * depth;
            // as far on to the ledge as the clip goes, or as there is room for up there (past the far side of a thin
            // wall is room: the body comes down behind it)
            float r = controller.radius * 0.9f, on = ClimbAdvance - ClimbStand - depth;
            if (Physics.CapsuleCast(stand + Vector3.up * r, stand + Vector3.up * (controller.height - r), r, into, out var stop, on, NOArena.FloorMask, QueryTriggerInteraction.Ignore))
                on = Mathf.Max(0f, stop.distance - 0.05f);
            climbTimer = ClimbTime;
            climbFrom = transform.position;
            climbStart = new Vector3(edge.x, climbFrom.y, edge.z) - into * ClimbStand;
            climbTo = stand + into * on;
            controller.enabled = false;
            rollJumpFx = 0f;
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.footsteps), transform.position, 0.6f, 0.7f, 0f);
            Climb(0f);
        }

        void Climb(float dt)
        {
            climbTimer -= dt;
            float u = 1f - Mathf.Clamp01(climbTimer / ClimbTime);
            // (its first moments also take the body from where it was to where the clip starts)
            transform.position = Vector3.Lerp(climbStart, climbTo, u) + (climbFrom - climbStart) * (1f - Mathf.SmoothStep(0f, 1f, u / 0.2f));
            velocity = new Vector3(0f, -2f, 0f);
            Speed01 = 0f;
            Sprinting = false;
            wasGrounded = true;   // stepping off the climb is no landing
            airTime = 0f;
            if (climbTimer > 0f) return;
            controller.enabled = true;
            NOAudio.Instance.PlayFootstep(transform.position);
        }

        void Move(float dt)
        {
            if (climbTimer > 0f) { Climb(dt); return; }
            Vector2 input = NOInput.Move;
            bool sprinting = NOInput.Sprint && input.y > 0.1f && !(Weapons != null && Weapons.Aiming);
            float speed = (sprinting ? SprintSpeed : WalkSpeed) * Stats.moveMult * (1f + NOItems.AdrenalineBoost);
            if (Weapons != null && Weapons.Aiming) speed *= 0.6f;
            if (Installing) speed *= 0.15f;
            if (Weapons != null && Weapons.Unarmed) speed *= 1.3f;

            Vector3 wish = transform.right * input.x + transform.forward * input.y;
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            launched -= dt;
            launchFlight -= dt;
            if (controller.isGrounded && launched <= 0f) launchFlight = 0f;
            // grav-lift flight keeps its momentum (steer gently with input); normal air control otherwise
            float accel = controller.isGrounded && launched <= 0f ? 14f
                : launchFlight > 0f ? (wish.sqrMagnitude > 0.01f ? 0.35f : 0f)
                : (launched > -1.2f ? 0.6f : 4f);
            horizontal = Vector3.MoveTowards(horizontal, wish * speed, accel * speed * dt);

            // ---- roll (Ctrl / Q) and Bubble-Fighter style roll-jump (Space while rolling)
            rollCooldown -= dt;
            if (NOInput.Roll && controller.isGrounded && rollCooldown <= 0f && !Installing)
            {
                // forward roll: along the movement direction, but never backwards/sideways-only without input
                rollDir = input.y >= -0.1f && wish.sqrMagnitude > 0.01f ? wish.normalized : transform.forward;
                if (input.y < -0.1f) rollDir = wish.normalized;
                rollTimer = RollTime;
                rollCooldown = 0.85f;
                rollSide = Vector3.Dot(rollDir, transform.right);
                NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.fistSwings), transform.position, 0.45f, 0.6f, 0f);
                NOFx.Instance.Burst(transform.position + Vector3.up * 0.1f - rollDir * 0.3f, new Color(0.35f, 0.33f, 0.32f), 14);
                NOSpeedLines.Punch(0.7f);
                NOAudio.Instance.PlayFootstep(transform.position);
            }
            if (rollTimer > 0f)
            {
                rollTimer -= dt;
                float k = 1f - rollTimer / RollTime;
                // downhill: keep sliding, pick up speed and follow the slope
                slideStick = 0f;
                if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var slopeHit, 1.3f, NOArena.FloorMask, QueryTriggerInteraction.Ignore) && slopeHit.normal.y < 0.985f && slopeHit.normal.y > 0.5f)
                {
                    Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, slopeHit.normal);
                    downhill.y = 0f;
                    downhill.Normalize();
                    if (Vector3.Dot(rollDir, downhill) > 0.25f)
                    {
                        slideBoost = Mathf.Min(slideBoost + dt * 10f, 7f);
                        rollTimer = Mathf.Max(rollTimer, RollTime * 0.45f);
                        rollDir = Vector3.Slerp(rollDir, downhill, dt * 1.5f).normalized;
                        float ny = slopeHit.normal.y;
                        slideStick = (Mathf.Sqrt(1f - ny * ny) / ny) * (10f + slideBoost) + 2f;
                    }
                }
                else slideBoost = Mathf.MoveTowards(slideBoost, 0f, dt * 8f);
                if (wish.sqrMagnitude > 0.01f) rollDir = Vector3.Slerp(rollDir, wish.normalized, dt * 2.5f).normalized;
                horizontal = rollDir * (Mathf.Lerp(12.5f, 5.5f, k * k) + slideBoost) * Stats.moveMult;
                slideSpark -= dt;
                if (slideSpark <= 0f)
                {
                    slideSpark = 0.05f;
                    NOFx.Instance.Impact(transform.position + rollDir * 0.6f + Vector3.up * 0.05f, -rollDir + Vector3.up * 0.4f, false);
                    NOFx.Instance.Burst(transform.position + Vector3.up * 0.08f, new Color(0.3f, 0.29f, 0.28f), 3);
                    if (Random.value < 0.35f) NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.footsteps), transform.position, 0.22f, Random.Range(0.55f, 0.7f), 0f);
                }
                if (NOInput.Jump && controller.isGrounded)
                {
                    // roll-jump: long, low, fast leap carrying the roll momentum
                    velocity.y = Mathf.Sqrt(JumpHeight * 1.25f * -2f * Gravity);
                    horizontal = rollDir * 12.5f * Stats.moveMult;
                    rollTimer = 0f;
                    launched = 0.9f;
                    rollJumpFx = 0.6f;
                    NOSpeedLines.Punch(0.9f);
                    NOAudio.Instance.PlayAt(NOConfig.Instance.jumpPad, transform.position, 0.4f, 1.3f, 0f);
                }
                velocity.x = horizontal.x;
                velocity.z = horizontal.z;
            }
            if (dashTimer > 0f)
            {
                dashTimer -= dt;
                horizontal = dashVel;
                velocity.y = Mathf.Max(velocity.y, 0f);
                // afterimage: class-coloured streaks left in the air behind the body
                Color dc = NOClasses.Get(NOGame.Instance.SelectedClass).color;
                Vector3 back = -dashVel.normalized;
                for (int s = 0; s < 1; s++)
                {
                    Vector3 o = transform.position + Vector3.up * (0.5f + s * 0.45f) + transform.right * Random.Range(-0.35f, 0.35f);
                    NOFx.Instance.Tracer(o, o + back * Random.Range(1.8f, 3.2f), new Color(dc.r, dc.g, dc.b, 0.8f), 0.05f, 0.22f);
                }
            }
            velocity.x = horizontal.x;
            velocity.z = horizontal.z;

            if (controller.isGrounded && launched <= 0f)
            {
                airJumpsLeft = Stats.extraJumps;
                if (velocity.y < 0f) velocity.y = -2f;
                if (NOInput.Jump)
                {
                    velocity.y = Mathf.Sqrt(JumpHeight * Stats.jumpMult * -2f * Gravity);
                    NOFx.Instance.Burst(transform.position + Vector3.up * 0.05f, new Color(0.32f, 0.3f, 0.29f), 8);
                    NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.footsteps), transform.position, 0.45f, 0.8f, 0f);
                }
            }
            else if (airJumpsLeft > 0 && launchFlight <= 0f && NOInput.Jump)
            {
                // thruster boots: a crisp mid-air kick with a ring of sparks under the feet
                airJumpsLeft--;
                velocity.y = Mathf.Sqrt(JumpHeight * Stats.jumpMult * 1.1f * -2f * Gravity);
                if (wish.sqrMagnitude > 0.01f) { velocity.x = wish.x * speed * 1.15f; velocity.z = wish.z * speed * 1.15f; }
                NOFx.Instance.Burst(transform.position + Vector3.up * 0.1f, new Color(0.45f, 0.9f, 1f), 16);
                NOAudio.Instance.PlayUIPitched(NOConfig.Instance.jumpPad != null ? NOConfig.Instance.jumpPad : NOConfig.Instance.uiHover, 0.35f, 1.6f);
                rollJumpFx = Mathf.Max(rollJumpFx, 0.5f);
            }
            if (slideStick > 0f && rollTimer > 0f && controller.isGrounded) velocity.y = Mathf.Min(velocity.y, -slideStick);
            if (rollTimer <= 0f) slideStick = 0f;
            wallKick -= dt;
            if (!controller.isGrounded && rollTimer <= 0f && dashTimer <= 0f && launchFlight <= 0f && !Installing && input.y > 0.1f && velocity.y > -14f && Ledge(wish.normalized, out Vector3 ledge, out float ledgeDepth))
            {
                float up = ledge.y - transform.position.y;
                if (up > ClimbRise)
                {
                    // too high to take hold of yet: a run up the face of the wall, as far as it takes
                    velocity.y = Mathf.Max(velocity.y, Mathf.Sqrt(2f * -Gravity * (up - ClimbRise + 0.12f)));
                    if (wallKick <= 0f)
                    {
                        wallKick = 0.25f;
                        NOFx.Instance.Burst(transform.position + ClimbDirection * 0.35f + Vector3.up * 0.1f, new Color(0.34f, 0.32f, 0.3f), 6);
                        NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.footsteps), transform.position, 0.5f, 1.25f, 0f);
                    }
                }
                else
                {
                    BeginClimb(ledge, ledgeDepth);
                    return;
                }
            }
            velocity.y += Gravity * dt;

            var flags = controller.Move(velocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;

            bool grounded = controller.isGrounded;
            if (grounded && !wasGrounded)
            {
                landKick = Mathf.Clamp(-velocity.y * 0.08f, 0f, 1.2f);
                if (airTime > 0.35f)
                {
                    // touchdown: a dust ring and a thud that grow with the drop
                    float hard = Mathf.Clamp01(-velocity.y / 22f);
                    NOFx.Instance.Burst(transform.position + Vector3.up * 0.05f, new Color(0.34f, 0.32f, 0.3f), Mathf.RoundToInt(10 + 26 * hard));
                    if (hard > 0.45f) NOFx.Instance.Shockwave(transform.position + Vector3.up * 0.05f, 2.5f + 3f * hard, new Color(0.7f, 0.85f, 1f));
                    NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.footsteps), transform.position, 0.5f + 0.4f * hard, 0.65f - 0.15f * hard, 0f);
                    if (hard > 0.45f) AddShake(0.25f + 0.35f * hard);
                }
            }
            airTime = grounded ? 0f : airTime + dt;
            wasGrounded = grounded;

            Speed01 = Mathf.Clamp01(horizontal.magnitude / SprintSpeed);
            Sprinting = sprinting && horizontal.magnitude > 1f;

            if (grounded && horizontal.magnitude > 1f)
            {
                bobTime += dt * (sprinting ? 13f : 9f);
                stepTimer -= dt * (sprinting ? 1.5f : 1f);
                if (stepTimer <= 0f)
                {
                    stepTimer = 0.42f;
                    NOAudio.Instance.PlayFootstep(transform.position);
                }
            }
        }

        public bool Sprinting { get; private set; }
        public float HorizontalSpeed => new Vector2(velocity.x, velocity.z).magnitude;
        public float VerticalSpeed => velocity.y;
        public bool Airborne => !controller.isGrounded;
        public bool Launched => launchFlight > 0f;
        float strafeTilt, dashFx, airTime;

        // ---------------------------------------------------------------- turret build mode
        public int BuildKind { get; private set; } = -1;
        public NOTurretPad BuildPad { get; private set; }
        public bool BuildValid { get; private set; }
        public bool BuildTooFar { get; private set; }
        public string BuildBlockReason { get; private set; }

        // host / solo: anchor + build; client: the anchor is created when the host confirms
        public static void PlaceTurret(TurretKind kind, Vector3 point)
        {
            var game = NOGame.Instance;
            if (!game.CanAffordTurret((int)kind)) return;
            if (Net.NONetSession.IsClient)
            {
                if (!game.ConsumeTurret((int)kind)) return;
                Net.NONetSession.Instance.RequestTurret(0, Net.TurretOp.Build, kind, game.turretBuildMult, point);
                NOUI.Instance.Toast($"{NOTurretStats.Names[(int)kind]} 건설 요청", NOTurretStats.Colors[(int)kind]);
                return;
            }
            NOTurretPad.CreateAt(point).TryBuild(kind);
        }
        NOTurret ghost;
        Material ghostMat;

        public void DebugEnterBuild(int kind) => EnterBuild(kind);

        void EnterBuild(int kind)
        {
            ExitBuild();
            BuildKind = kind;
            ghost = NOTurret.CreatePreview((TurretKind)kind, transform.position);
            ghostMat = NOMaterials.AdditiveInstance(new Color(0.2f, 0.9f, 1f, 0.5f));
            foreach (var r in ghost.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = ghostMat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.gameObject.layer = NOLayers.IgnoreRaycast;
            }
            foreach (var l in ghost.GetComponentsInChildren<Light>()) l.enabled = false;
            Weapons.SetVisible(false);
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiClick, 0.5f);
        }

        public void ExitBuild()
        {
            if (BuildKind < 0) return;
            BuildKind = -1;
            BuildPad = null;
            if (ghost != null) Destroy(ghost.gameObject);
            ghost = null;
            ResetHold();
            if (!IsDead) Weapons.SetVisible(true);
        }

        void UpdateBuild(NOGame game)
        {
            if (!game.CanAffordTurret(BuildKind) || NOInput.Aim || IsDead)
            {
                ExitBuild();
                return;
            }
            // free placement: any flat, clear floor spot within reach (no pads)
            Vector3 eye = cameraHolder.position, fwd = cameraHolder.forward;
            bool onFloor = Physics.Raycast(eye, fwd, out var hit, 14f, NOArena.FloorMask, QueryTriggerInteraction.Ignore);
            Vector3 point = onFloor ? hit.point : eye + fwd * 6f;
            BuildPad = null;
            BuildTooFar = onFloor && Vector3.Distance(transform.position, point) > 8f;
            bool flat = onFloor && hit.normal.y > 0.86f;
            bool clear = flat && !Physics.CheckCapsule(point + Vector3.up * 0.75f, point + Vector3.up * 2f, 0.55f, NOArena.FloorMask & ~NOLayers.EnemyMask, QueryTriggerInteraction.Ignore);
            bool spaced = true;
            foreach (var t in game.Turrets) if (t != null && (t.transform.position - point).sqrMagnitude < 2.4f * 2.4f) { spaced = false; break; }
            BuildValid = flat && clear && spaced && !BuildTooFar;
            BuildBlockReason = !onFloor ? "바닥을 조준하세요" : BuildTooFar ? "더 가까이 가세요" : !flat ? "평평한 곳에만 설치할 수 있습니다" : !spaced ? "다른 터렛과 너무 가깝습니다" : !clear ? "공간이 부족합니다" : null;
            FocusedPad = null;
            ghost.transform.position = Vector3.Lerp(ghost.transform.position, point, Time.deltaTime * 18f);
            float pulse = 0.35f + 0.15f * Mathf.Sin(Time.time * 6f);
            ghostMat.SetColor("_TintColor", BuildValid ? new Color(0.2f, 0.95f, 1f, pulse) : new Color(1f, 0.15f, 0.1f, pulse));
            if (BuildValid && NOInput.FireDown)
            {
                PlaceTurret((TurretKind)BuildKind, point);
                ExitBuild();
                Weapons.BlockFire(0.3f);
            }
        }

        public const float InstallRange = 3.6f;
        public const float InstallTime = 2.2f;
        public const float UpgradeTime = 1.2f;
        public float HoldProgress { get; private set; }
        public float HoldDuration { get; private set; } = 1f;
        public bool Installing => HoldProgress > 0f;
        int holdAction = -1;
        NOTurretPad holdPad;
        float installSfx;

        void TickHold(bool held, int action, float duration, System.Action complete)
        {
            if (!held || (holdAction >= 0 && (action != holdAction || holdPad != FocusedPad)))
            {
                if (!held) ResetHold();
                else { holdAction = action; holdPad = FocusedPad; HoldProgress = 0f; }
                return;
            }
            holdAction = action;
            holdPad = FocusedPad;
            HoldDuration = duration;
            HoldProgress += Time.deltaTime;
            installSfx -= Time.deltaTime;
            if (installSfx <= 0f)
            {
                installSfx = 0.35f;
                NOAudio.Instance.PlayAt(NOConfig.Instance.uiHover, FocusedPad.Top, 0.35f, 1f + HoldProgress / duration, 0f);
                NOFx.Instance.Burst(FocusedPad.Top + Vector3.up * 0.5f, NOMaterials.Amber, 4);
            }
            if (HoldProgress >= duration)
            {
                complete();
                ResetHold();
            }
        }

        void ResetHold()
        {
            HoldProgress = 0f;
            holdAction = -1;
            holdPad = null;
        }

        public float ReviveProgress { get; private set; }
        public string ReviveTarget { get; private set; }

        bool UpdateRevive()
        {
            var net = Net.NONetSession.Instance;
            ReviveTarget = null;
            if (net == null) { ReviveProgress = 0f; return false; }
            Net.NORemotePlayer mate = null;
            for (int s = 0; s < Net.NONetSession.MaxPlayers; s++)
            {
                var a = net.Avatar(s);
                if (a != null && a.Downed && (a.transform.position - transform.position).sqrMagnitude < 2.6f * 2.6f) { mate = a; break; }
            }
            if (mate == null) { ReviveProgress = 0f; return false; }
            ReviveTarget = mate.DisplayName;
            if (NOInput.InteractHeld)
            {
                ReviveProgress += Time.deltaTime;
                if (ReviveProgress >= 4f)
                {
                    ReviveProgress = 0f;
                    net.SendRevive(mate.Slot);
                    NOUI.Instance.Toast($"{mate.DisplayName} 부활!", new Color(0.4f, 1f, 0.6f));
                }
            }
            else ReviveProgress = 0f;
            return true;
        }

        void UpdateInteraction()
        {
            var game = NOGame.Instance;
            var arena = game.Arena;
            if (UpdateRevive()) return;
            FocusedPad = null;
            float best = 0.72f;
            Vector3 eye = cameraHolder.position;
            Vector3 fwd = cameraHolder.forward;
            foreach (var pad in arena.pads)
            {
                Vector3 to = pad.transform.position + Vector3.up * 0.6f - eye;
                float dist = to.magnitude;
                if (dist > InstallRange) continue;
                float dot = Vector3.Dot(fwd, to / dist);
                float score = dot - dist * 0.01f;
                if (score > best)
                {
                    best = score;
                    FocusedPad = pad;
                }
            }

            NearShop = Vector3.Distance(transform.position, arena.shopPosition) < 4.2f;

            int choice = NOInput.BuildChoice;
            if (choice != -1 && !game.CanBuildTurrets)
            {
                choice = -1;
                NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.7f);
                NOUI.Instance.Toast("포탑 설치는 엔지니어 전용입니다", NOUI.Red);
            }
            if (choice == -2)
            {
                // Z: open the hologram / cycle to the next kit type you own
                choice = -1;
                for (int step = 1; step <= 3; step++)
                {
                    int k = ((BuildKind < 0 ? -1 : BuildKind) + step + 3) % 3;
                    if (game.CanAffordTurret(k)) { choice = k; break; }
                }
                if (choice < 0)
                {
                    NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.7f);
                    NOUI.Instance.Toast($"크레딧 부족 — 개틀링 {game.KitPrice(0)} CR 필요", NOUI.Red);
                }
                else if (choice == BuildKind) choice = -1;
            }
            if (choice >= 0)
            {
                if (BuildKind == choice) ExitBuild();
                else if (!game.CanAffordTurret(choice))
                {
                    NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.7f);
                    NOUI.Instance.Toast($"크레딧 부족 — {NOTurretStats.Names[choice]} {game.KitPrice(choice)} CR", NOUI.Red);
                }
                else EnterBuild(choice);
            }
            if (BuildKind >= 0)
            {
                UpdateBuild(game);
                return;
            }

            if (FocusedPad != null)
            {
                if (FocusedPad.Turret == null)
                {
                    ResetHold();
                }
                else
                {
                    if (NOInput.InteractHeld) TickHold(true, 10, UpgradeTime, () => FocusedPad.TryUpgrade());
                    else if (NOInput.SellHeld) TickHold(true, 20, 1f, () => FocusedPad.Sell());
                    else ResetHold();
                }
            }
            else
            {
                ResetHold();
                if (NearShop && NOInput.Interact) NOUI.Instance.ToggleShop();
            }

            // the shop menu is gone: everything is bought in the field
        }

        void UpdateCameraEffects(float dt)
        {
            float bobAmount = controller.isGrounded ? Speed01 : 0f;
            float bobY = Mathf.Sin(bobTime) * (Sprinting ? 0.06f : 0.045f) * bobAmount;
            float bobX = Mathf.Cos(bobTime * 0.5f) * (Sprinting ? 0.04f : 0.03f) * bobAmount;
            landKick = Mathf.MoveTowards(landKick, 0f, dt * 4f);
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.5f);
            // A shake shifts and tilts the view along smooth noise (random steps every frame read as a buzz, and a
            // shift alone is lost four metres behind the body). It runs on the real clock: it carries on through a
            // hit stop, which holds its strength.
            float st = NOTime.Now * 26f;
            Vector3 jolt = shake > 0f ? new Vector3(Mathf.PerlinNoise(st, 3.1f) - 0.5f, Mathf.PerlinNoise(st, 17.7f) - 0.5f, Mathf.PerlinNoise(st, 41.3f) - 0.5f) * (2f * shake) : Vector3.zero;
            Vector3 shakeOffset = jolt * 0.08f;
            // the view is thrown back by a shot (forward by a blade biting) and springs home
            viewKick = Mathf.Lerp(viewKick, 0f, dt * 13f);
            viewShake = shakeOffset + Vector3.down * (landKick * 0.12f) + Vector3.back * viewKick;

            recoilPitch = Mathf.Lerp(recoilPitch, 0f, dt * 9f);
            recoilYaw = Mathf.Lerp(recoilYaw, 0f, dt * 9f);
            cameraHolder.localPosition = new Vector3(bobX, bobY - landKick * 0.12f, -viewKick * (1f - ThirdBlend)) + shakeOffset;
            // roll: camera dips and banks toward the roll direction
            // slide: drop low quickly, hold, rise back at the end
            float sk = rollTimer > 0f ? 1f - rollTimer / RollTime : 0f;
            float rk = rollTimer > 0f ? (sk < 0.15f ? sk / 0.15f : sk > 0.8f ? (1f - sk) / 0.2f : 1f) : 0f;
            slideLow = Mathf.MoveTowards(slideLow, rk, dt * 8f);
            rk = slideLow;
            rollJumpFx = Mathf.MoveTowards(rollJumpFx, 0f, dt);
            cameraHolder.localPosition += new Vector3(0f, -rk * 0.85f, 0f);
            // lean into strafes, bank into slides; a dash punches the FOV wide and snaps back
            float strafe = controller.isGrounded ? NOInput.Move.x * Speed01 : 0f;
            strafeTilt = Mathf.Lerp(strafeTilt, -strafe * 1.8f, dt * 8f);
            dashFx = Mathf.MoveTowards(dashFx, 0f, dt * 3f);
            cameraHolder.localRotation = Quaternion.Euler(-recoilPitch - rk * 3f - rollJumpFx * 6f + jolt.y * 1.4f, recoilYaw + jolt.x * 1.4f, rk * 5f + strafeTilt + jolt.z * 2.2f);

            float targetFov = NOSettings.Fov * (Weapons != null && Weapons.Aiming ? Weapons.AimFovScale : 1f) + (Sprinting ? 9f : 0f) + rk * 12f + rollJumpFx * 14f + (launchFlight > 0f ? 10f : 0f) + dashFx * 22f;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, targetFov, dt * (dashFx > 0.5f ? 22f : 12f));
            UpdateView(dt);
        }

        // ---------------------------------------------------------------- first / third person
        public bool ThirdPerson => NOSettings.ThirdPerson;
        // 0 = camera at the eye, 1 = fully out on the boom
        public float ThirdBlend { get; private set; }
        // sliding, dashing and the roll-jump: the body draws afterimages while this is set
        public bool Blurring => rollTimer > 0f || dashTimer > 0f || rollJumpFx > 0.05f || launchFlight > 0f;
        // a horde game is read by the ground around the body: at 2.9 m the body filled a third of the height and
        // hid the pack in front of it, so the boom sits further back and a little higher; aiming still closes in
        static readonly Vector3 HipBoom = new Vector3(0.85f, 0.5f, -4f);
        static readonly Vector3 AimBoom = new Vector3(0.62f, 0.15f, -1.8f);
        Vector3 boom = HipBoom;
        Vector3 viewShake;
        float camDist;
        bool viewHidden;
        NOPlayerBody body;
        Light heroLight;

        public void SetThirdPerson(bool on)
        {
            NOSettings.ThirdPerson = on;
            if (!NOGame.AutoTest) PlayerPrefs.SetInt("no.view3", on ? 1 : 0);   // the capture bot never touches the player's choice
            NOUI.Instance.Toast(on ? "3인칭 시점" : "1인칭 시점", NOUI.Cyan);
        }

        // the class body seen in third person (NOClasses.Apply, once the run's class is known)
        public void SetBody(PlayerClass c)
        {
            if (body != null) Destroy(body.gameObject);
            body = NOPlayerBody.Create(this, c);
            Weapons.WorldMuzzle = body != null ? body.Muzzle : null;
            heroLight.color = Color.Lerp(new Color(0.85f, 0.88f, 1f), NOClasses.Get(c).color, 0.3f);
        }

        // Third person: the camera leaves the eye for a boom over the right shoulder. The eye stays the aim origin
        // of every weapon, so it turns to face whatever the screen centre points at and shots land on the crosshair.
        void UpdateView(float dt)
        {
            bool scoped = Weapons != null && Weapons.Aiming && Weapons.Scoped;   // the railgun scope is a first-person view
            ThirdBlend = Mathf.MoveTowards(ThirdBlend, ThirdPerson && !scoped ? 1f : 0f, dt * 6f);
            bool third = ThirdBlend > 0.02f;
            if (third != viewHidden)
            {
                viewHidden = third;
                Weapons.SetViewHidden(third);
            }
            if (!third)
            {
                viewT.localPosition = Vector3.zero;
                viewT.localRotation = Quaternion.identity;
                camDist = 0f;
                if (body != null) body.SetShown(false);
                heroLight.enabled = false;
                return;
            }
            Quaternion look = cameraHolder.rotation;
            Vector3 eye = cameraHolder.position;
            boom = Vector3.Lerp(boom, Weapons != null && Weapons.Aiming ? AimBoom : HipBoom, dt * 10f);
            Vector3 pivot = cameraRig.position + Vector3.down * (slideLow * 0.45f);
            Vector3 off = look * boom * ThirdBlend;
            float len = off.magnitude;
            Vector3 dir = off / len;
            // walls pull the camera in at once; it eases back out when they clear. A cast that starts inside a collider
            // reports nothing, so a head already in one (standing in a turret) keeps the camera at the head.
            if (Physics.CheckSphere(pivot, 0.2f, NOArena.FloorMask, QueryTriggerInteraction.Ignore)) len = 0.1f;
            else if (Physics.SphereCast(pivot, 0.22f, dir, out var wall, len, NOArena.FloorMask, QueryTriggerInteraction.Ignore)) len = Mathf.Max(0.1f, wall.distance - 0.05f);
            camDist = Mathf.Min(len, camDist + dt * 8f);
            Vector3 camPos = pivot + dir * camDist + look * viewShake;
            Vector3 fwd = look * Vector3.forward;
            // the aim ray starts level with the eye: nothing between the camera and the player can catch the crosshair
            Vector3 start = camPos + fwd * (Mathf.Max(0f, Vector3.Dot(eye - camPos, fwd)) + 0.5f);
            Vector3 aim = NOCombat.AimPoint(start, fwd, 220f);
            Vector3 toAim = aim - eye;
            if (toAim.sqrMagnitude < 4f) toAim = fwd;   // something right at the muzzle: shoot straight ahead
            cameraHolder.rotation = Quaternion.LookRotation(toAim, look * Vector3.up);
            viewT.SetPositionAndRotation(camPos, look);
            if (body != null) body.SetShown(ThirdBlend > 0.5f && camDist > 0.8f && Cam.enabled);
            heroLight.enabled = true;
            heroLight.intensity = 1.5f * ThirdBlend;
        }

        public void AddRecoil(float pitchKick, float yawKick)
        {
            // Half of the kick is permanent (moves aim), half is visual and recovers.
            pitch -= pitchKick * 0.5f;
            yaw += yawKick * 0.5f;
            recoilPitch += pitchKick * 0.5f;
            recoilYaw += yawKick * 0.5f;
        }

        public void Launch(Vector3 v)
        {
            velocity = v;
            launched = 0.4f;
            launchFlight = 2f * Mathf.Max(0f, v.y) / -Gravity + 0.5f;
        }

        float launched, launchFlight;
        int airJumpsLeft;

        public void AddShake(float amount) => shake = Mathf.Max(shake, amount * NOSettings.Shake);

        float viewKick;

        // metres the view jumps back (negative: in) before it springs home
        public void AddKick(float metres) => viewKick = Mathf.Clamp(viewKick + metres * NOSettings.Shake, -0.35f, 0.45f);

        // degrees the view widens for a moment (it eases back to its own on the next frames)
        public void FovPunch(float degrees) => Cam.fieldOfView = Mathf.Min(Cam.fieldOfView + degrees * NOSettings.Shake, NOSettings.Fov + 24f);

        const float RollTime = 0.75f;
        float rollTimer, rollCooldown, rollSide, rollJumpFx, slideSpark, slideBoost, slideStick;
        Vector3 rollDir;
        public bool Rolling => rollTimer > 0f;
        // where the slide or the class dash under way is going
        public Vector3 TravelDirection => dashTimer > 0f ? dashVel.normalized : rollDir;
        float slideLow;
        public float RollCooldown01 => Mathf.Clamp01(rollCooldown / 0.85f);

        public override void TakeDamage(float amount, Vector3 source)
        {
            if (IsDead || NOGame.Instance.State == GameState.Victory || NOGame.Instance.State == GameState.Title) return;
            if (dashTimer > 0f) return; // i-frames while dashing
            if (NOGame.Instance.State == GameState.Wave && NOItems.OnPlayerHurt(this)) return;   // shield item / reactive armour
            if (rollTimer > RollTime * 0.67f) return;   // the first third of a slide is a true dodge (i-frames)
            if (Time.time < secondWindUntil) return;
            amount *= 1f - Stats.armor;
            Health -= amount;
            LastDamageTime = Time.time;
            LastDamageSource = source;
            AddShake(0.6f + amount * 0.02f);
            if (Time.time - lastHurtSfx > 0.09f) { lastHurtSfx = Time.time; NOAudio.Instance.PlayUI(NOConfig.Instance.playerHurt, 0.5f); }
            NOUI.Instance.OnPlayerDamaged(amount, source);
            if (Health <= 0f && TestInvulnerable) Health = 1f;
            if (Health <= 0f && SecondWinds > 0 && !Net.NONetSession.IsHost && !Net.NONetSession.IsClient)
            {
                // solo: one emergency revive per run (more from the lab / field) instead of an instant game over
                SecondWinds--;
                Health = MaxHealth * 0.6f;
                secondWindUntil = Time.time + 2.5f;
                NOFx.Instance.Shockwave(transform.position, 10f, new Color(0.4f, 1f, 0.85f));
                foreach (var e in NOGame.Instance.Alive)
                    if (e != null && !e.IsDead && (e.transform.position - transform.position).sqrMagnitude < 100f)
                        e.Knockback(e.transform.position - transform.position, 14f);
                NOUI.Instance.Banner("긴급 재가동", $"남은 횟수 {SecondWinds}", new Color(0.4f, 1f, 0.85f));
                NOGame.AutoShot?.Invoke("second_wind");
                NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(Rarity.Epic), 0.8f, 0.9f);
                return;
            }
            if (Health <= 0f) GoDown();
        }

        public int SecondWinds = 1;
        float lastHurtSfx;
        float secondWindUntil;

        // autotest god mode: never go down (burst damage can outrun the periodic heal at low fps)
        public static bool TestInvulnerable;

        public void Heal(float amount)
        {
            if (IsDead) return;
            Health = Mathf.Min(MaxHealth, Health + amount * NOGame.HeatHeal);
        }

        public void SetBaseMaxHealth(float hp)
        {
            MaxHealth = hp;
            Health = hp;
        }

        // class dash (samurai): fixed-velocity burst with invulnerability
        float dashTimer;
        Vector3 dashVel;
        public bool Dashing => dashTimer > 0f;

        public void Dash(Vector3 dir, float distance, float duration)
        {
            dashTimer = duration;
            dashVel = dir * (distance / Mathf.Max(0.05f, duration));
            rollTimer = 0f;
            dashFx = 1f;
            NOSpeedLines.Punch(1f);
            AddShake(0.25f);
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.fistSwings), transform.position, 0.6f, 0.7f, 0f);
        }

        public void AddMaxHealth(float amount)
        {
            MaxHealth += amount;
            Health += amount;
        }

        // ---------------------------------------------------------------- downed / revive (PUBG style)
        public const float BleedOutTime = 35f;
        public float BleedLeft { get; private set; }
        public bool BledOut { get; private set; }

        void GoDown()
        {
            if (IsDead) return;
            ExitBuild();
            IsDead = true;
            Downed = true;
            BledOut = false;
            Health = 0f;
            BleedLeft = BleedOutTime;
            NOGame.Instance.deaths++;
            Weapons.SetVisible(false);
            NOUI.Instance.ShowDowned(true);
            StartCoroutine(DownedRoutine());
            NOGame.Instance.OnPlayerDowned(this);
        }

        IEnumerator DownedRoutine()
        {
            float t = 0f;
            Vector3 start = cameraRig.localPosition;
            while (t < 1f && Downed)
            {
                t += Time.deltaTime * 2f;
                cameraRig.localPosition = Vector3.Lerp(start, new Vector3(0f, 0.45f, 0f), t);
                cameraRig.localRotation = Quaternion.Euler(pitch, 0f, Mathf.Lerp(0f, 18f, t));
                yield return null;
            }
            while (Downed)
            {
                BleedLeft -= Time.deltaTime;
                NOUI.Instance.SetDownedCountdown(BleedLeft);
                if (BleedLeft <= 0f)
                {
                    // bled out: spectate until the wave is cleared
                    Downed = false;
                    BledOut = true;
                    NOUI.Instance.ShowBledOut();
                    NOGame.Instance.OnPlayerDowned(this);
                    yield break;
                }
                yield return null;
            }
        }

        public void Revive(float healthFraction)
        {
            if (!IsDead) return;
            StopAllCoroutines();
            IsDead = false;
            Downed = false;
            BledOut = false;
            Health = MaxHealth * healthFraction;
            cameraRig.localPosition = new Vector3(0f, 1.62f, 0f);
            cameraRig.localRotation = Quaternion.identity;
            Weapons.SetVisible(true);
            NOUI.Instance.ShowDowned(false);
            NOFx.Instance.Burst(transform.position + Vector3.up, new Color(0.4f, 1f, 0.6f), 30);
            NOUI.Instance.Toast("부활!", new Color(0.4f, 1f, 0.6f));
        }

        // wave cleared: fallen squad members come back at the start point
        public void RespawnIfOut()
        {
            if (!IsDead) return;
            if (BledOut) Teleport(spawnPoint, spawnForward);
            Revive(0.5f);
            Weapons.RefillOnRespawn();
        }

        // downed players can crawl very slowly
        public bool CanCrawl => Downed;

        IEnumerator DeathRoutine()
        {
            ExitBuild();
            IsDead = true;
            Health = 0f;
            var game = NOGame.Instance;
            game.deaths++;
            int penalty = Mathf.RoundToInt(game.Credits * 0.1f);
            if (penalty > 0) game.TrySpend(penalty);
            Weapons.SetVisible(false);
            NOUI.Instance.ShowDeath(true, penalty);
            float t = 0f;
            Vector3 start = cameraRig.localPosition;
            while (t < 1f)
            {
                t += Time.deltaTime * 1.5f;
                cameraRig.localPosition = Vector3.Lerp(start, new Vector3(0f, 0.35f, 0f), t);
                cameraRig.localRotation = Quaternion.Euler(pitch, 0f, Mathf.Lerp(0f, 35f, t));
                yield return null;
            }
            float wait = 5f;
            while (wait > 0f)
            {
                wait -= Time.deltaTime;
                NOUI.Instance.SetDeathCountdown(wait);
                yield return null;
            }
            if (game.State == GameState.Defeat || game.State == GameState.Victory) yield break;
            cameraRig.localPosition = new Vector3(0f, 1.62f, 0f);
            Teleport(spawnPoint, spawnForward);
            Health = MaxHealth;
            IsDead = false;
            Weapons.SetVisible(true);
            Weapons.RefillOnRespawn();
            NOUI.Instance.ShowDeath(false, 0);
        }
    }
}
