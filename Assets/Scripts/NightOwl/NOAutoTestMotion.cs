using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace NightOwl
{
    // -autotest-motion: a motion sheet of the operative in play (-autotest-class picks it). On an open stretch of
    // street the body goes through every move it has, filmed with no HUD and no pixel filter from the side (left
    // half of the frame) and from the front quarter (right half), the clock stepping 1/60 s a frame however long a
    // frame takes. Tools/motion_sheet.py lays the frames out. Each move is also measured: how fast the planted foot
    // slides over the ground, which is what makes legs look wrong.
    public partial class NOAutoTest
    {
        const int MotionFps = 60, MotionEvery = 3;
        bool motion;
        string motionDir;
        StreamWriter motionLog;
        RenderTexture motionFull, motionSmall;
        Camera motionSide, motionFront;
        Vector3 motionHome, motionForward, motionCamAt;
        bool motionCamFixed;
        Animator motionBody;
        SkinnedMeshRenderer motionFace;   // the eyelids: the shape NOBodyRig blinks with, and the most it closed
        int motionLid = -1;
        float motionBlink;

        IEnumerator Motion()
        {
            motion = true;
            motionDir = Path.Combine(outDir, "motion");
            Directory.CreateDirectory(motionDir);
            motionLog = new StreamWriter(Path.Combine(motionDir, "motion.txt"), false) { AutoFlush = true };
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureFramerate = MotionFps;
            NOSettings.MusicVolume = 0f;
            var game = NOGame.Instance;
            yield return MotionWait(1f);
            game.StartGame();
            while (game.State != GameState.Ready) yield return null;
            NOInput.Bot = bot;
            var p = game.Player;
            p.SetThirdPerson(true);
            // a studio floor high over the city: flat, nothing between the cameras and the body, a line every metre
            // to read the feet against
            motionHome = new Vector3(0f, 180f, 0f);
            motionForward = Vector3.forward;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Motion Studio";
            floor.transform.position = motionHome + Vector3.down * 0.5f;
            floor.transform.localScale = new Vector3(120f, 1f, 120f);
            if (Physics.Raycast(p.transform.position + Vector3.up, Vector3.down, out var ground, 6f, NOArena.FloorMask, QueryTriggerInteraction.Ignore)) floor.layer = ground.collider.gameObject.layer;
            floor.GetComponent<Renderer>().sharedMaterial = NOMaterials.Lit(new Color(0.16f, 0.17f, 0.2f), 0f, 0.15f);
            var line = NOMaterials.Emissive(new Color(0.35f, 0.75f, 0.85f), 0.6f);
            for (int i = -60; i <= 60; i++)
            {
                NOMaterials.Part(PrimitiveType.Cube, floor.transform, new Vector3(i / 120f, 0.5f, 0f), new Vector3(0.02f / 120f, 0.004f, 1f), line);
                NOMaterials.Part(PrimitiveType.Cube, floor.transform, new Vector3(0f, 0.5f, i / 120f), new Vector3(1f, 0.004f, 0.02f / 120f), line);
            }
            motionLog.WriteLine($"# class={game.SelectedClass}");
            foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.renderMode != RenderMode.WorldSpace) cv.enabled = false;
            motionSide = MotionCamera(new Rect(0f, 0f, 0.5f, 1f));
            motionFront = MotionCamera(new Rect(0.5f, 0f, 0.5f, 1f));
            // a key light that rides with the side camera, a little above it
            var key = new GameObject("Motion Key").AddComponent<Light>();
            key.type = LightType.Point;
            key.range = 30f;
            key.intensity = 2.2f;
            key.color = new Color(0.9f, 0.93f, 1f);
            key.transform.SetParent(motionSide.transform, false);
            key.transform.localPosition = new Vector3(-3f, 3f, 2f);
            motionFull = new RenderTexture(Screen.width, Screen.height, 0);
            motionSmall = new RenderTexture(1280, 720, 0);
            motionBody = p.GetComponentInChildren<NOPlayerBody>().GetComponent<Animator>();
            foreach (var smr in motionBody.GetComponentsInChildren<SkinnedMeshRenderer>())
                for (int i = 0; i < smr.sharedMesh.blendShapeCount && motionLid < 0; i++)
                    if (smr.sharedMesh.GetBlendShapeName(i).EndsWith("EYE_Close")) { motionFace = smr; motionLid = i; }
            var w = p.Weapons;
            bool blade = w.Melee;

            yield return MotionMove("idle", 1.4f);
            // (the sniper's sights are a scope, which hides the body: she walks at the same pace without them)
            bool scope = game.SelectedClass == PlayerClass.Sniper;
            yield return MotionMove("walk_sights", 1.3f, () => { bot.move = scope ? Vector2.up * 0.6f : Vector2.up; bot.aim = !scope; });
            yield return MotionMove("run_forward", 1.3f, () => bot.move = Vector2.up);
            yield return MotionMove("sprint", 1.3f, () => { bot.move = Vector2.up; bot.sprint = true; });
            yield return MotionMove("run_back", 1.3f, () => bot.move = Vector2.down);
            yield return MotionMove("run_left", 1.3f, () => bot.move = Vector2.left);
            yield return MotionMove("run_right", 1.3f, () => bot.move = Vector2.right);
            yield return MotionMove("run_diagonal", 1.3f, () => bot.move = new Vector2(0.71f, 0.71f));
            yield return MotionMove(blade ? "cut_standing" : "fire_standing", 1.3f, () => bot.fire = true);
            yield return MotionMove(blade ? "cut_running" : "fire_strafing", 1.3f, () => { bot.move = blade ? Vector2.up : Vector2.right; bot.fire = true; });
            yield return MotionMove("look_up", 1f, () => bot.fire = !blade, pitch: -32f);
            yield return MotionMove("look_down", 1f, () => bot.fire = !blade, pitch: 30f);
            if (!blade) yield return MotionMove("reload", 1.8f, null, once: () => { w.Current.mag = 2; w.DebugReload(); });
            yield return MotionMove("jump", 1.1f, null, once: () => bot.jump = true);
            yield return MotionMove("jump_running", 1.1f, () => bot.move = Vector2.up, once: () => bot.jump = true, lead: 0.5f);
            yield return MotionMove("slide", 1.3f, () => bot.move = Vector2.up, once: () => bot.roll = true, lead: 0.5f);
            yield return MotionMove("slide_sideways", 1.3f, () => bot.move = Vector2.right, once: () => bot.roll = true, lead: 0.5f);
            yield return MotionMove("class_dash", 1.3f, null, once: () => bot.ability = true);
            // the trigger is a held control, laid down afresh every frame: `once` only marks the frame, and the hold
            // pulls it for the frame after
            int pull = int.MaxValue;
            w.DebugGrenade(true);
            yield return MotionMove("grenade", 1.2f, () => bot.fire = Time.frameCount >= pull && Time.frameCount <= pull + 1, once: () => pull = Time.frameCount, lead: 0.3f);
            w.DebugGrenade(false);
            yield return MotionMove("hit", 0.8f, null, once: () => p.TakeDamage(6f, p.transform.position + p.transform.forward * 2f));
            yield return MotionMove("fall", 1.6f, null, once: () => p.Launch(Vector3.up * 16f));
            // a wall higher than a jump, a step ahead: run at it and jump
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Motion Wall";
            wall.transform.position = motionHome + motionForward * 2.6f + Vector3.up * 0.95f;
            wall.transform.localScale = new Vector3(1.6f, 1.9f, 2f);
            wall.layer = floor.layer;
            wall.GetComponent<Renderer>().sharedMaterial = floor.GetComponent<Renderer>().sharedMaterial;
            // (the cameras stand still for this one, and the body is logged frame by frame: where the feet stand,
            // then hips, hands and feet from there, up and ahead)
            motionCamAt = motionHome + motionForward * 1.4f + Vector3.up * 0.9f;
            motionCamFixed = true;
            Quaternion toBody = Quaternion.Inverse(Quaternion.LookRotation(motionForward));
            string At(Vector3 world, Vector3 from) { Vector3 l = toBody * (world - from); return $"{l.y:F3}\t{l.z:F3}"; }
            HumanBodyBones[] parts = { HumanBodyBones.Hips, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
            float climbed = 0f;
            yield return MotionMove("climb", 1.5f, () => bot.move = Vector2.up, once: () => bot.jump = true, lead: 0.2f, each: i =>
            {
                climbed = Mathf.Max(climbed, p.transform.position.y - motionHome.y);
                string line = $"climbpose\t{i}\t{(p.Climbing ? 1 : 0)}\t{At(p.transform.position, motionHome)}";
                foreach (var part in parts) line += "\t" + At(motionBody.GetBoneTransform(part).position, p.transform.position);
                motionLog.WriteLine(line);
            });
            motionCamFixed = false;
            Log($"motion climb: {climbed:F2} m up a 1.90 m wall");
            if (climbed < 1.9f) throw new System.Exception($"the climb stopped {climbed:F2} m up a 1.90 m wall");   // the run's verdict fails on it
            Destroy(wall);
            // going down and getting up, on the body alone: a solo player going down ends the run
            var rig = motionBody.GetComponent<NOBodyRig>();
            if (rig != null)
            {
                motionBody.GetComponent<NOPlayerBody>().enabled = false;
                rig.velocity = Vector3.zero;
                yield return MotionMove("down", 2.2f, null, once: () => rig.dead = true);
                yield return MotionMove("get_up", 1.6f, null, once: () => rig.dead = false, settle: false);
            }
            motionLog.Close();
            Time.captureFramerate = 0;
            Log(motionLid < 0 ? "motion eyes: no blink shape on the face" : $"motion eyes: {motionFace.sharedMesh.GetBlendShapeName(motionLid)} closed as far as {motionBlink:F0} % in a blink");
            Log("motion sheet done");
            Finish();
        }

        IEnumerator MotionWait(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds * MotionFps); i > 0; i--) yield return null;
        }

        Camera MotionCamera(Rect rect)
        {
            var cam = new GameObject("Motion Cam").AddComponent<Camera>();
            cam.depth = 70;
            cam.fieldOfView = 26f;
            cam.farClipPlane = 600f;
            cam.rect = rect;
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
            cam.allowHDR = true;
            return cam;
        }

        // the two cameras ride along with the body, after it has moved this frame
        void LateUpdate()
        {
            if (motionSide == null) return;
            Vector3 at = motionCamFixed ? motionCamAt : NOGame.Instance.Player.transform.position, right = Vector3.Cross(Vector3.up, motionForward);
            motionSide.transform.position = at + right * 8.4f + Vector3.up * 1.15f;
            motionSide.transform.rotation = Quaternion.LookRotation(at + Vector3.up * 0.95f - motionSide.transform.position);
            motionFront.transform.position = at + motionForward * 6.6f - right * 4.4f + Vector3.up * 1.4f;
            motionFront.transform.rotation = Quaternion.LookRotation(at + Vector3.up * 0.95f - motionFront.transform.position);
        }

        // the controls for the next frame: `hold` on top of standing still, the view held at `pitch` the way a hand
        // holds it (recoil climbs otherwise)
        void MotionDrive(System.Action hold, float pitch)
        {
            NOGame.Instance.DebugHoldReady();
            bot.move = Vector2.zero;
            bot.fire = bot.aim = bot.sprint = false;
            float now = NOGame.Instance.Player.Cam.transform.eulerAngles.x;
            if (now > 180f) now -= 360f;
            bot.look = new Vector2(0f, Mathf.Clamp(-(pitch - now) * 0.3f, -6f, 6f) / Mathf.Max(0.01f, NOSettings.Sensitivity));
            hold?.Invoke();
        }

        // One move: from the home spot (`settle`), `lead` seconds of `hold` to get up to speed, then `once`, and
        // `seconds` of it filmed.
        IEnumerator MotionMove(string label, float seconds, System.Action hold = null, System.Action once = null, float lead = 0.35f, float pitch = 0f, bool settle = true, System.Action<int> each = null)
        {
            var p = NOGame.Instance.Player;
            if (settle)
            {
                p.Teleport(motionHome, motionForward);
                p.Weapons.AddAmmoPack();
                p.Weapons.InstantReload();
                // stand a moment: the last move's momentum and the hair's swing die out
                for (int i = 0; i < 24; i++) { MotionDrive(null, 0f); yield return null; }
            }
            for (int i = Mathf.RoundToInt(lead * MotionFps); i > 0; i--) { MotionDrive(hold, pitch); yield return null; }
            string dir = Path.Combine(motionDir, label);
            Directory.CreateDirectory(dir);
            Transform[] feet = { motionBody.GetBoneTransform(HumanBodyBones.LeftFoot), motionBody.GetBoneTransform(HumanBodyBones.RightFoot) };
            Transform hipBone = motionBody.GetBoneTransform(HumanBodyBones.Hips), neckBone = motionBody.GetBoneTransform(HumanBodyBones.Neck);
            Vector3 start = p.transform.position;
            int frames = Mathf.RoundToInt(seconds * MotionFps);
            var track = new Vector3[2, frames];
            Vector3 gait = Vector3.zero;
            float tilt = 0f;   // how far the back (hips to neck) tips the way the body faces, degrees
            for (int i = 0; i < frames; i++)
            {
                MotionDrive(hold, pitch);
                if (i == 0) once?.Invoke();   // after the controls are laid down: `once` may press one of them
                yield return new WaitForEndOfFrame();
                each?.Invoke(i);
                // the ankles, with their height above the ground the body stands on
                for (int f = 0; f < 2; f++) track[f, i] = feet[f].position - Vector3.up * p.transform.position.y;
                gait += motionBody.velocity / frames;
                Vector3 back = neckBone.position - hipBone.position;
                tilt += Mathf.Atan2(Vector3.Dot(back, motionBody.transform.forward), back.y) * Mathf.Rad2Deg / frames;
                if (motionLid >= 0 && label != "down") motionBlink = Mathf.Max(motionBlink, motionFace.GetBlendShapeWeight(motionLid));   // (down: the eyes are shut)
                if (i % MotionEvery != 0) continue;
                ScreenCapture.CaptureScreenshotIntoRenderTexture(motionFull);
                // the backbuffer copy arrives upside down where UVs start at the top (D3D)
                if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(motionFull, motionSmall, new Vector2(1f, -1f), new Vector2(0f, 1f));
                else Graphics.Blit(motionFull, motionSmall);
                var req = AsyncGPUReadback.Request(motionSmall, 0, TextureFormat.RGBA32);
                req.WaitForCompletion();
                File.WriteAllBytes(Path.Combine(dir, $"f_{i / MotionEvery:D2}.jpg"),
                    ImageConversion.EncodeArrayToJPG(req.GetData<byte>().ToArray(), UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, 1280, 720, 0, 90));
            }
            // A foot is planted while its ankle is within 2.5 cm of the lowest it gets in the move; what a planted
            // foot travels over the ground is slide.
            float slid = 0f, planted = 0f;
            for (int f = 0; f < 2; f++)
            {
                float low = float.MaxValue;
                for (int i = 0; i < frames; i++) low = Mathf.Min(low, track[f, i].y);
                for (int i = 1; i < frames; i++)
                {
                    if (track[f, i].y > low + 0.025f || track[f, i - 1].y > low + 0.025f) continue;
                    Vector3 d = track[f, i] - track[f, i - 1];
                    slid += new Vector2(d.x, d.z).magnitude;
                    planted += 1f / MotionFps;
                }
            }
            Vector3 gone = p.transform.position - start;
            float speed = new Vector2(gone.x, gone.z).magnitude / seconds, slide = planted > 0.1f ? slid / planted : 0f;
            // `stride`: the speed the clips themselves travel at as played, the way the body went; next to `speed` it
            // says whether the legs keep pace
            float stride = speed > 0.1f ? (gait.x * gone.x + gait.z * gone.z) / (speed * seconds) : new Vector2(gait.x, gait.z).magnitude;
            motionLog.WriteLine($"{label}\tspeed={speed:F2}\tstride={stride:F2}\tslide={slide:F2}\tlean={tilt:F1}");
            Log($"motion {label} speed={speed:F2} m/s stride={stride:F2} m/s foot slide={slide:F2} m/s (planted {planted / (2f * seconds):P0} of the time) lean={tilt:F1} deg"
                + (motionBody.GetComponent<NOBodyRig>() == null ? " (pack motion)" : $" rate={motionBody.GetFloat("Rate"):F2} move=({motionBody.GetFloat("MoveX"):F2}, {motionBody.GetFloat("MoveZ"):F2}) scale={motionBody.humanScale * motionBody.transform.lossyScale.y:F3}"));
        }
    }
}
