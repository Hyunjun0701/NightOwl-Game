using UnityEngine;

namespace NightOwl
{
    // Thin input facade so gameplay code can be driven either by the keyboard/mouse
    // or by the automated test bot (NOAutoTest).
    public static class NOInput
    {
        public class BotState
        {
            public Vector2 move;
            public Vector2 look;
            public bool fire;
            public bool aim;
            public bool jump;
            public bool sprint;
            public bool reload;
            public bool interact;
            public bool grenade;
            public int weaponSlot = -1;
            public int buildChoice = -1;
            public bool ability;
            public bool altFire;
            public bool holdInteract;
            public bool roll;
        }

        public static BotState Bot;

        // ---- gamepad (Xbox layout on the legacy input manager: "Pad *" axes + joystick buttons)
        //  LS move / RS look / RT fire / LT aim / A jump / B slide / X reload (hold: interact)
        //  Y weapon skill / LB class skill / RB grenade / L3 sprint / View: upgrades / Menu: pause / D-pad up: build sheet
        static bool padRT, padLT, padRTPrev, padLTPrev;
        static int padFrame = -1;
        // only real gamepads drive the analog axes (a wheel or HOTAS resting at +1 must not hold the trigger)
        static float padCheck = -99f;
        static bool padPresent;
        static bool PadPresent
        {
            get
            {
                if (NOTime.Now - padCheck > 2f)
                {
                    padCheck = NOTime.Now;
                    padPresent = false;
                    foreach (var n in Input.GetJoystickNames())
                    {
                        if (string.IsNullOrEmpty(n)) continue;
                        string l = n.ToLowerInvariant();
                        if (l.Contains("xbox") || l.Contains("xinput") || l.Contains("controller") || l.Contains("gamepad") || l.Contains("dualsense") || l.Contains("wireless")) { padPresent = true; break; }
                    }
                }
                return padPresent;
            }
        }
        static float Axis(string a) { if (!PadPresent) return 0f; try { return Input.GetAxisRaw(a); } catch { return 0f; } }
        static bool Btn(int b) => Input.GetKey(KeyCode.JoystickButton0 + b);
        static bool BtnDown(int b) => Input.GetKeyDown(KeyCode.JoystickButton0 + b);
        static void PadTick()
        {
            if (padFrame == Time.frameCount) return;
            padFrame = Time.frameCount;
            padRTPrev = padRT; padLTPrev = padLT;
            padRT = Axis("Pad RT") > 0.35f;
            padLT = Axis("Pad LT") > 0.35f;
        }
        public static bool PadActive { get; private set; }
        static bool Pad(bool v) { if (v) PadActive = true; return v; }
        static bool PadRT { get { PadTick(); return padRT; } }
        static bool PadRTDown { get { PadTick(); return padRT && !padRTPrev; } }
        static bool PadLT { get { PadTick(); return padLT; } }
        // perk picker / class select shortcuts on the face buttons
        public static int PadCardPressed => BtnDown(2) ? 0 : BtnDown(3) ? 1 : BtnDown(1) ? 2 : BtnDown(0) ? 3 : -1;
        public static bool PadRerollPressed => BtnDown(5);
        public static bool Blocked; // true while a menu has focus
        public static bool PointerMode; // non-pausing overlay (perk menu): movement stays live, aiming / shooting / slots are off
        public static bool Combat => !Blocked && !PointerMode;

        public static Vector2 Move
        {
            get
            {
                if (Bot != null) return Bot.move;
                if (Blocked) return Vector2.zero;
                float x = (NOKeys.Held(NOKeys.Action.Right) ? 1f : 0f) - (NOKeys.Held(NOKeys.Action.Left) ? 1f : 0f);
                float y = (NOKeys.Held(NOKeys.Action.Forward) ? 1f : 0f) - (NOKeys.Held(NOKeys.Action.Back) ? 1f : 0f);
                var pad = new Vector2(Axis("Pad LX"), Axis("Pad LY"));
                if (pad.sqrMagnitude > 0.04f) { x += pad.x; y += pad.y; PadActive = true; }
                var v = new Vector2(x, y);
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }

        public static Vector2 Look
        {
            get
            {
                if (Bot != null) return Bot.look;
                if (!Combat) return Vector2.zero;
                var m = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
                var rs = new Vector2(Axis("Pad RX"), Axis("Pad RY"));
                if (rs.sqrMagnitude > 0.02f)
                {
                    // squared response for fine aim, scaled to frame time (~240 deg/s at full tilt, sensitivity 2)
                    rs *= rs.magnitude;
                    m += rs * 2f * (NOTime.Delta * 60f) * (Aim ? 0.55f : 1f);
                    PadActive = true;
                }
                return m;
            }
        }

        public static bool Fire => Bot != null ? Bot.fire : Combat && (Input.GetMouseButton(0) || Pad(PadRT));
        public static bool FireDown => Bot != null ? Bot.fire : Combat && (Input.GetMouseButtonDown(0) || Pad(PadRTDown));
        public static bool Aim => Bot != null ? Bot.aim : Combat && (Input.GetMouseButton(1) || Pad(PadLT));
        public static bool Jump => Bot != null ? Consume(ref Bot.jump) : !Blocked && (NOKeys.Down(NOKeys.Action.Jump) || Pad(BtnDown(0)));
        public static bool Sprint => Bot != null ? Bot.sprint : !Blocked && (NOKeys.Held(NOKeys.Action.Sprint) || Btn(8));
        public static bool Reload => Bot != null ? Consume(ref Bot.reload) : Combat && (NOKeys.Down(NOKeys.Action.Reload) || Pad(BtnDown(2)));
        public static bool Interact => Bot != null ? Consume(ref Bot.interact) : Combat && (NOKeys.Down(NOKeys.Action.Interact) || BtnDown(2));
        public static bool Sell => Bot == null && Combat && NOKeys.Down(NOKeys.Action.Holster);
        public static bool Grenade => Bot != null ? Consume(ref Bot.grenade) : Combat && (NOKeys.Down(NOKeys.Action.Grenade) || Pad(BtnDown(5)));
        public static float Scroll => Bot != null || !Combat ? 0f : Input.GetAxisRaw("Mouse ScrollWheel");

        public static int WeaponSlot
        {
            get
            {
                if (Bot != null)
                {
                    int s = Bot.weaponSlot;
                    Bot.weaponSlot = -1;
                    return s;
                }
                // one weapon per class: no number-key switching any more (G = grenade, X = hands)
                return -1;
            }
        }

        // Turret build choice while looking at an empty pad (Z / C / V)
        public static int BuildChoice
        {
            get
            {
                if (Bot != null)
                {
                    int s = Bot.buildChoice;
                    Bot.buildChoice = -1;
                    return s;
                }
                if (!Combat) return -1;
                if (Input.GetKeyDown(KeyCode.Z)) return -2; // cycle through owned kits
                if (Input.GetKeyDown(KeyCode.Alpha5)) return 0;
                if (Input.GetKeyDown(KeyCode.Alpha6)) return 1;
                if (Input.GetKeyDown(KeyCode.Alpha7)) return 2;
                return -1;
            }
        }

        // Z / C / V held (hold-to-install) and E held (hold-to-upgrade)
        public static int BuildHeld
        {
            get
            {
                if (Bot != null) return Bot.buildChoice;
                if (Blocked) return -1;
                if (Input.GetKey(KeyCode.Z)) return 0;
                if (Input.GetKey(KeyCode.C)) return 1;
                if (Input.GetKey(KeyCode.V)) return 2;
                return -1;
            }
        }

        public static bool InteractHeld => Bot != null ? Bot.holdInteract : !Blocked && (NOKeys.Held(NOKeys.Action.Interact) || Btn(2));

        static float xDown = -99f;

        // tap X: holster to bare hands / draw weapon again
        public static bool HandsToggle
        {
            get
            {
                if (Bot != null || Blocked) return false;
                if (NOKeys.Down(NOKeys.Action.Holster)) xDown = NOTime.Now;
                return NOKeys.Up(NOKeys.Action.Holster) && NOTime.Now - xDown < 0.3f;
            }
        }

        // hold X on a turret: sell
        public static bool SellHeld => Bot == null && !Blocked && NOKeys.Held(NOKeys.Action.Holster) && NOTime.Now - xDown > 0.3f;

        public static bool ViewToggle => Bot == null && !Blocked && NOKeys.Down(NOKeys.Action.View);
        public static bool Roll => Bot != null ? Consume(ref Bot.roll) : !Blocked && (NOKeys.Down(NOKeys.Action.Slide) || (Input.GetKeyDown(KeyCode.LeftControl) && NOKeys.Get(NOKeys.Action.Slide) == KeyCode.C) || BtnDown(1));

        public static bool PausePressed => Input.GetKeyDown(KeyCode.Escape) || BtnDown(7);
        public static bool ShopPressed => Bot == null && NOKeys.Down(NOKeys.Action.Shop);
        public static bool SkipReadyPressed => Bot == null && !Blocked && Input.GetKeyDown(KeyCode.Return);
        public static bool MapHeld => Bot == null && !Blocked && (NOKeys.Held(NOKeys.Action.Stats) || Axis("Pad DY") > 0.5f);
        // right mouse: weapon skill (press) - the railgun keeps it as the scope (hold)
        public static bool AltFireDown => Bot != null ? Consume(ref Bot.altFire) : Combat && Input.GetMouseButtonDown(1);
        // Q: class ability
        // weapon skill: F for every weapon (RMB stays aim-down-sights on guns; the katana also accepts RMB)
        public static bool SkillPressed => Bot != null ? Consume(ref Bot.altFire) : Combat && (NOKeys.Down(NOKeys.Action.WeaponSkill) || Pad(BtnDown(3)));
        public static bool AbilityPressed => Bot != null ? Consume(ref Bot.ability) : Combat && (NOKeys.Down(NOKeys.Action.ClassSkill) || Pad(BtnDown(4)));
        // T: open / close the upgrade picker (non-pausing, co-op friendly)
        public static bool PerkMenuPressed => Bot == null && !Blocked && (NOKeys.Down(NOKeys.Action.LevelUp) || BtnDown(6));

        static bool Consume(ref bool flag)
        {
            bool v = flag;
            flag = false;
            return v;
        }
    }
}
