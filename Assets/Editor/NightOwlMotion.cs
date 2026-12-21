using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightOwl;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// The operatives' motion: animator controllers built from the two packs Tools/models/motion_packs.py fetches.
//   Unity Standard Assets Characters: motion-captured strafing in eight directions, jump poses, falling, landing
//   Quaternius Universal Animation Library 1 and 2: slide, roll, sword cuts, throw, death, getting up
// The legs follow the direction of travel (base layer), the arms and chest act on their own (upper layer), and
// NOBodyRig puts the hands on the weapon at runtime.
public static class NightOwlMotion
{
    const string Sac = "Assets/ThirdParty/UnityStandardCharacters/";
    const string Ual = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/";
    const string AnimDir = "Assets/Art/Animation";

    internal static bool Available => File.Exists(Sac + "Female/Animations/Strafe/f@StrafeIdle.fbx") && File.Exists(Ual + "UAL1.fbx") && File.Exists(Ual + "UAL2.fbx");

    // Universal Animation Library files as the pack's Unity_Setup sheet says: axis conversion baked, Humanoid, root
    // motion on the rig's root bone, the *_Loop clips looping
    static bool EnsureLibrary(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) { Debug.LogWarning("[NightOwl] missing " + path); return false; }
        if (!imp.bakeAxisConversion || imp.animationType != ModelImporterAnimationType.Human || imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || !imp.importAnimation || imp.materialImportMode != ModelImporterMaterialImportMode.None)
        {
            imp.bakeAxisConversion = true;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.SaveAndReimport();
        }
        var clips = imp.clipAnimations;
        if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
        string root = imp.transformPaths.FirstOrDefault(p => p.EndsWith("/root") || p == "root");
        bool changed = imp.clipAnimations.Length == 0 || imp.motionNodeName != root;
        foreach (var c in clips)
        {
            bool loop = c.name.EndsWith("_Loop") || c.name.EndsWith("Sword_Idle");
            if (c.loopTime != loop) { c.loopTime = loop; changed = true; }
        }
        if (changed)
        {
            imp.motionNodeName = root;
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }
        var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        bool ok = avatar != null && avatar.isValid && avatar.isHuman;
        if (!ok) Debug.LogWarning("[NightOwl] humanoid avatar failed for " + path);
        return ok;
    }

    static AnimationClip[] Clips(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();

    // One motion-captured clip of a set ("Strafe/StrafeRight"). The player controller moves the body, so a clip's
    // travel is left out of the pose (dropped with the root motion) while its height and facing stay in it: a
    // landing crouch whose height went to the root would hover.
    static AnimationClip Mocap(string set, string rel, string clip = null)
    {
        int cut = rel.LastIndexOf('/');
        string name = rel.Substring(cut + 1), path = $"{Sac}{set}/Animations/{rel.Substring(0, cut)}/{(set == "Female" ? "f" : "m")}@{name}.fbx";
        var imp = (ModelImporter)AssetImporter.GetAtPath(path);
        var clips = imp.clipAnimations;
        bool changed = clips.Length == 0;
        if (changed) clips = imp.defaultClipAnimations;
        foreach (var c in clips)
        {
            if (c.lockRootHeightY && c.lockRootRotation && c.keepOriginalPositionY && c.keepOriginalOrientation) continue;
            c.lockRootHeightY = c.lockRootRotation = c.keepOriginalPositionY = c.keepOriginalOrientation = true;
            changed = true;
        }
        if (changed) { imp.clipAnimations = clips; imp.SaveAndReimport(); }
        return Clips(path).First(c => c.name == (clip ?? name));
    }

    // by PlayerClass (NightOwlAnimeBodies.ClassBodies): the gunslinger is the one male body
    static readonly string[] ClassSet = { "Female", "Female", "Female", "Female", "Male" };

    // Fills the config's operative controllers; leaves them empty (the pack controllers stay) without the packs.
    internal static void Build(NOConfig cfg)
    {
        cfg.operativeControllers = null;
        if (!Available || !EnsureLibrary(Ual + "UAL1.fbx") || !EnsureLibrary(Ual + "UAL2.fbx")) return;
        var library = Clips(Ual + "UAL1.fbx").Concat(Clips(Ual + "UAL2.fbx")).ToArray();
        AnimationClip Lib(string n) => library.First(c => c.name == n || c.name.EndsWith("|" + n));
        var mask = new AvatarMask { name = "NO_OperativeUpper" };
        for (var p = AvatarMaskBodyPart.Root; p < AvatarMaskBodyPart.LastBodyPart; p++)
            mask.SetHumanoidBodyPartActive(p, p == AvatarMaskBodyPart.Body || p == AvatarMaskBodyPart.Head || p == AvatarMaskBodyPart.LeftArm || p == AvatarMaskBodyPart.RightArm
                || p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers);
        AssetDatabase.DeleteAsset(AnimDir + "/NO_OperativeUpper.mask");
        AssetDatabase.CreateAsset(mask, AnimDir + "/NO_OperativeUpper.mask");
        var controllers = new Dictionary<string, RuntimeAnimatorController>();
        var strides = new Dictionary<string, Vector4>();
        foreach (string set in ClassSet.Distinct())
        {
            controllers[set] = BuildController(set, Lib, mask, out var stride);
            strides[set] = stride;
        }
        cfg.operativeControllers = ClassSet.Select(s => controllers[s]).ToArray();
        cfg.operativeStride = ClassSet.Select(s => strides[s]).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log($"[NightOwl] operative motion ready ({string.Join(", ", strides.Select(s => $"{s.Key} stride side {s.Value.x:F2} back {s.Value.y:F2} run {s.Value.z:F2} sprint {s.Value.w:F2} m/s"))})");
    }

    static RuntimeAnimatorController BuildController(string set, System.Func<string, AnimationClip> lib, AvatarMask upper, out Vector4 stride)
    {
        string path = $"{AnimDir}/NO_Operative{set}.controller";
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        foreach (string f in new[] { "MoveX", "MoveZ", "Rate", "VSpeed", "Stance" }) controller.AddParameter(f, AnimatorControllerParameterType.Float);
        foreach (string b in new[] { "Grounded", "Slide", "Dead" }) controller.AddParameter(b, AnimatorControllerParameterType.Bool);
        foreach (string t in new[] { "SlideIn", "Roll", "Lunge", "Land", "Slash", "Throw", "Climb" }) controller.AddParameter(t, AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Cut", AnimatorControllerParameterType.Int);
        var ps = controller.parameters;
        foreach (var p in ps)
        {
            if (p.name == "Rate") p.defaultFloat = 1f;
            if (p.name == "Grounded") p.defaultBool = true;
        }
        controller.parameters = ps;
        var sm = controller.layers[0].stateMachine;

        // ---- legs: each clip sits at the velocity it really travels at (m/s), so the blend for any velocity keeps
        // the feet planted. The set is captured to the front and the right; the left is its mirror, half a cycle on
        // so the same foot leads, and straight backwards is the blend of the two back diagonals.
        var kids = new List<ChildMotion>();
        // the fastest the clips go: sideways (x), backwards (y), forwards at a run (z) and at a sprint (w)
        Vector4 reach = Vector4.zero;
        void Place(string rel)
        {
            var clip = Mocap(set, rel);
            Vector3 v = clip.averageSpeed;
            if (Mathf.Abs(v.x) < 0.3f) v.x = 0f;   // the forward clips drift a few cm/s sideways
            kids.Add(new ChildMotion { motion = clip, position = new Vector2(v.x, v.z), timeScale = 1f });
            if (v.x != 0f) kids.Add(new ChildMotion { motion = clip, position = new Vector2(-v.x, v.z), timeScale = 1f, mirror = true, cycleOffset = 0.5f });
            reach = new Vector4(Mathf.Max(reach.x, Mathf.Abs(v.z) < 0.3f ? v.x : 0f), Mathf.Max(reach.y, -v.z), reach.w, Mathf.Max(reach.w, v.z));
        }
        foreach (string rel in new[]
        {
            "Strafe/StrafeIdle", "Strafe/StrafeWalkForwards", "Strafe/StrafeRight", "Strafe/StrafeRightWalkForwards", "Strafe/StrafeRightWalkBackwards",
            "Strafe/RapidStrafeForwards", "Strafe/RapidStrafeRight", "Strafe/RapidStrafeRightRunForward", "Strafe/RapidStrafeRightRunBackwards",
            "Strafe/RapidStrafeRightWalkFowards", "Strafe/RapidStrafeRightWalkBackwards", "Strafe/StrafeRightRunForwards", "Strafe/StrafeRightRunBackwards",
            "Exploration/SprintForwards",   // last: `reach.z` is the fastest before it
        }) Place(rel);
        stride = reach;
        var move = controller.CreateBlendTreeInController("Move", out var legs, 0);
        legs.blendType = BlendTreeType.FreeformCartesian2D;
        legs.blendParameter = "MoveX";
        legs.blendParameterY = "MoveZ";
        legs.children = kids.ToArray();
        move.speedParameter = "Rate";
        move.speedParameterActive = true;
        sm.defaultState = move;

        // ---- in the air: four poses from take-off to coming down, picked by the vertical speed (so any jump height
        // and any launch reads right), standing or running into the jump
        var air = controller.CreateBlendTreeInController("Air", out var jump, 0);
        jump.blendType = BlendTreeType.Simple1D;
        jump.blendParameter = "MoveZ";
        jump.useAutomaticThresholds = false;
        void Poses(float speed, string frames)
        {
            var t = jump.CreateBlendTreeChild(speed);
            t.blendType = BlendTreeType.Simple1D;
            t.blendParameter = "VSpeed";
            t.useAutomaticThresholds = false;
            t.AddChild(Mocap(set, frames + "4"), -1f);
            t.AddChild(Mocap(set, frames + "3"), 0.35f);
            t.AddChild(Mocap(set, frames + "2"), 0.65f);
            t.AddChild(Mocap(set, frames + "1"), 1f);
        }
        Poses(0f, "Aerial/Jump/Strafe/IdleJump/StrafeJump_Frame0");
        Poses(3.5f, "Aerial/Jump/Strafe/ForwardJumpLeftFoot/StrafeForwardJumpLeftFoot_Frame0");

        AnimatorState State(string name, Motion motion, float speed = 1f, string tag = "")
        {
            var st = sm.AddState(name);
            st.motion = motion;
            st.speed = speed;
            st.tag = tag;
            return st;
        }
        AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float blend)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = blend;
            return t;
        }
        void After(AnimatorState from, AnimatorState to, float exit, float blend)
        {
            var t = Link(from, to, blend);
            t.hasExitTime = true;
            t.exitTime = exit;
        }
        void Any(AnimatorStateMachine machine, AnimatorState to, string trigger, float blend)
        {
            var t = machine.AddAnyStateTransition(to);
            t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = blend;
            t.canTransitionToSelf = true;
        }
        // the tags tell NOBodyRig what has the whole body: in "Dash" it turns the way the body travels, and in
        // "Dash" and "Down" it lets go of the aim and the weapon hold
        var fall = State("Fall", Mocap(set, "Aerial/Falling", "Falling"));
        var land = State("Land", Mocap(set, "Aerial/Landing/FallLand"), 1.3f);
        var slideIn = State("SlideIn", lib("Slide_Start"), 2f);
        var slide = State("Slide", lib("Slide_Loop"));
        var roll = State("Roll", lib("Roll"), 2.2f, "Dash");
        var lunge = State("Lunge", lib("Sword_Dash_RM"), 1.6f, "Dash");
        // up and over a ledge in NOPlayer.ClimbTime, which carries the body along the clip's travel meanwhile
        var climb = State("Climb", lib("ClimbUp_1m_RM"), lib("ClimbUp_1m_RM").length / NOPlayer.ClimbTime, "Dash");
        var die = State("Die", lib("Death01"), 1.25f, "Down");
        var getUp = State("GetUp", lib("LayToIdle"), 1.4f, "Down");
        Link(move, air, 0.1f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
        Link(air, move, 0.12f).AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        After(air, fall, 0.7f, 0.3f);   // 0.9 s up there: longer than any jump, so a drop or a launch
        Link(fall, move, 0.15f).AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        Any(sm, land, "Land", 0.06f);
        After(land, move, 0.5f, 0.25f);
        Any(sm, slideIn, "SlideIn", 0.08f);
        After(slideIn, slide, 0.85f, 0.1f);
        Link(slideIn, move, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Slide");
        Link(slide, move, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Slide");
        Any(sm, roll, "Roll", 0.05f);
        After(roll, move, 0.8f, 0.15f);
        Any(sm, lunge, "Lunge", 0.04f);
        After(lunge, move, 0.75f, 0.2f);
        Any(sm, climb, "Climb", 0.06f);
        After(climb, move, 0.94f, 0.1f);
        var toDie = sm.AddAnyStateTransition(die);
        toDie.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
        toDie.hasExitTime = false;
        toDie.duration = 0.1f;
        toDie.canTransitionToSelf = false;
        Link(die, getUp, 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
        After(getUp, move, 0.9f, 0.15f);

        // ---- the stand, the whole body of it: NOBodyRig fades the layer in as the body comes to a stand. By
        // "Stance": 0 the sword guard (its arms on the captured stand's legs hunched over), 1 a shooter's, one foot
        // ahead and breathing (the captured strafe set stands with its feet together, sat back on its heels).
        var ready = new AnimatorStateMachine { name = "Guard", hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(ready, controller);
        controller.AddLayer(new AnimatorControllerLayer { name = "Guard", defaultWeight = 0f, stateMachine = ready });
        var guard = ready.AddState("Guard");
        var stances = new BlendTree { name = "Stances", blendType = BlendTreeType.Simple1D, blendParameter = "Stance", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(stances, controller);
        stances.AddChild(lib("Sword_Idle"), 0f);
        stances.AddChild(lib("Pistol_Idle_Loop"), 1f);
        guard.motion = stances;
        ready.defaultState = guard;

        // ---- arms and chest, over whatever the legs do: sword cuts and the grenade throw
        var arms = new AnimatorStateMachine { name = "Upper", hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(arms, controller);
        controller.AddLayer(new AnimatorControllerLayer { name = "Upper", defaultWeight = 1f, avatarMask = upper, stateMachine = arms });
        var rest = arms.AddState("Rest");   // no clip: the legs' own arms show through
        arms.defaultState = rest;
        string[] cuts = { "Sword_Regular_A", "Sword_Regular_B" };
        for (int i = 0; i < cuts.Length; i++)
        {
            var st = arms.AddState("Cut" + i);
            st.motion = lib(cuts[i]);
            st.tag = "Arms";   // both arms are the clip's
            var t = arms.AddAnyStateTransition(st);
            t.AddCondition(AnimatorConditionMode.If, 0f, "Slash");
            t.AddCondition(AnimatorConditionMode.Equals, i, "Cut");
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = 0.04f;
            t.canTransitionToSelf = true;
            var back = st.AddTransition(rest);
            back.hasExitTime = true;
            back.exitTime = 0.95f;
            back.hasFixedDuration = true;
            back.duration = 0.22f;
        }
        // thrown with the left arm (the clip mirrored): the right keeps the weapon up
        var toss = arms.AddState("Throw");
        toss.motion = lib("OverhandThrow");
        toss.speed = 1.7f;
        toss.mirror = true;
        toss.tag = "Left";
        Any(arms, toss, "Throw", 0.08f);
        var done = toss.AddTransition(rest);
        done.hasExitTime = true;
        done.exitTime = 0.8f;
        done.hasFixedDuration = true;
        done.duration = 0.2f;
        EditorUtility.SetDirty(controller);
        return controller;
    }
}
