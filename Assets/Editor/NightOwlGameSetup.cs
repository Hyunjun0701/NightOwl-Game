using System.IO;
using System.Linq;
using NightOwl;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Creates the playable NightOwl game: config asset, enemy animator, game scene and Windows build.
public static class NightOwlGameSetup
{
    const string SourceScene = "Assets/Scenes/NightOwl_CyberSteam_Blockout.unity";
    const string GameScene = "Assets/Scenes/NightOwl_Game.unity";
    const string ConfigPath = "Assets/Resources/NightOwlGameConfig.asset";
    const string MatDir = "Assets/Art/Materials/NightOwlGame";
    const string AnimDir = "Assets/Art/Animation";
    const string ControllerPath = AnimDir + "/NightOwlEnemy.controller";
    const string GhoulFbx = "Assets/_GhoulZombie/Ghoul@Animations.fbx";

    [MenuItem("NightOwl/Game/1. Setup Config + Game Scene", priority = 0)]
    public static void SetupAll()
    {
        SetupConfig();
        NightOwlArenaBuilder.BuildCityScene();
        ConfigureBuild();
        AssetDatabase.SaveAssets();
        Debug.Log("[NightOwl] Setup complete");
    }

    [MenuItem("NightOwl/Game/2. Open Game Scene", priority = 1)]
    public static void OpenGameScene()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(PlayScene);
    }

    [MenuItem("NightOwl/Game/3. Build Windows Player", priority = 2)]
    public static void BuildWindowsMenu() => BuildWindows();

    // ------------------------------------------------------------------ config

    public static NOConfig SetupConfig()
    {
        EnsureFolder("Assets/Resources");
        EnsureFolder(MatDir);
        EnsureFolder(AnimDir);

        var cfg = AssetDatabase.LoadAssetAtPath<NOConfig>(ConfigPath);
        if (cfg == null)
        {
            cfg = ScriptableObject.CreateInstance<NOConfig>();
            AssetDatabase.CreateAsset(cfg, ConfigPath);
        }

        cfg.latinFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        cfg.koreanFontSource = AssetDatabase.LoadAssetAtPath<Font>("Assets/ThirdParty/Fonts/Galmuri/Galmuri11-Bold.ttf");   // OFL (CookieRun dropped: licence unverified)
        cfg.enemyModel = null;
        cfg.enemyAnimator = null;
        BuildTeammates(cfg);
        BuildZombieHumans(cfg);
        BuildMonsters(cfg);
        BuildIconSprites();
        BuildProps(cfg);
        cfg.titleKeyArt = AssetDatabase.LoadAssetAtPath<Texture2D>(KeyArt);
        cfg.postFxShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/NightOwlPostFX.shader");
        cfg.vfxShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/NightOwlVfx.shader");
        cfg.markShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/NightOwlMark.shader");

        cfg.litTemplate = MakeMaterial("NO_Lit", "Standard", m => { });
        cfg.emissiveTemplate = MakeMaterial("NO_Emissive", "Standard", m =>
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });
        cfg.additiveTemplate = MakeMaterial("NO_Additive", "Legacy Shaders/Particles/Additive", m => { });
        cfg.particleAlphaTemplate = MakeMaterial("NO_ParticleAlpha", "Legacy Shaders/Particles/Alpha Blended", m => { });
        cfg.fadeTemplate = MakeMaterial("NO_Fade", "Standard", m =>
        {
            m.SetFloat("_Mode", 2f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
        });

        const string gun = "Assets/Sounds/Gun/";
        const string se = "Assets/Sounds/Ather Sound/SE/";
        cfg.rifleShots = Clips(gun + "AutoGun_1p_01.wav", gun + "AutoGun_1p_02.wav");
        cfg.shotgunShots = Clips(gun + "JackHammer_1p_01.wav", gun + "JackHammer_1p_02.wav", gun + "JackHammer_1p_03.wav");
        cfg.rifleTail = Clip(gun + "AssaultCanon_1p_tail.wav");
        cfg.reload = Clip(gun + "Minigun_Reload_04.wav") ?? Clip(gun + "reload.mp3");
        cfg.dryFire = Clip(gun + "Pistol_ClipIn_05.wav");
        cfg.arcZap = Clip(gun + "Zapper_1p_01.wav");
        cfg.gatlingShots = Clips(gun + "AutoGun_3p_01.wav", gun + "AutoGun_3p_02.wav");
        cfg.cannonShots = Clips(gun + "AssaultCanon_3p.wav");
        cfg.build = Clip(se + "Build_Apply_ejfortin.wav");
        cfg.sell = Clip(se + "Slot_Down.mp3");
        cfg.pickup = Clip(se + "Item_Pickup_Sound.mp3");
        cfg.uiClick = Clip(se + "Button_Click.mp3");
        cfg.uiHover = Clip(se + "button_beep2.mp3");
        cfg.uiBuy = Clip(se + "Build beep_oddworld.wav");
        cfg.uiDenied = Clip(se + "button_Cancel.mp3");
        cfg.waveStart = Clip(se + "Machine_Activate.mp3");
        cfg.waveClear = Clip(se + "Archemy_Table_Activate.mp3");
        cfg.musicCombat = Clip(TP + "Music/Combat_AIFight_120bpm.ogg");   // CC0 (the old commercial placeholder track is gone)
        cfg.musicCalm = Clip("Assets/Flooded_Grounds/Content/Sounds/Background.mp3");
        cfg.ambienceLoop = Clip("Assets/Flooded_Grounds/Content/Sounds/DeepRattle.mp3");

        ApplyThirdParty(cfg);
        EditorUtility.SetDirty(cfg);
        AssetDatabase.SaveAssets();
        return cfg;
    }

    const string TP = "Assets/ThirdParty/";

    static Font FontAt(string path) => AssetDatabase.LoadAssetAtPath<Font>(TP + "Fonts/" + path);

    // All clips in a folder whose file name starts with prefix
    static AudioClip[] Like(string folder, string prefix, int max = 12)
    {
        string dir = TP + folder;
        if (!AssetDatabase.IsValidFolder(dir)) return new AudioClip[0];
        return AssetDatabase.FindAssets("t:AudioClip", new[] { dir })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileName(p).StartsWith(prefix))
            .OrderBy(p => p)
            .Take(max)
            .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
            .Where(c => c != null)
            .ToArray();
    }

    static AudioClip One(string folder, string prefix) => Like(folder, prefix, 1).FirstOrDefault();

    static AudioClip[] OrKeep(AudioClip[] found, AudioClip[] current) => found != null && found.Length > 0 ? found : current;
    static AudioClip OrKeep(AudioClip found, AudioClip current) => found != null ? found : current;

    // game-made art (Tools/models/emblem.py): cube-character comms portraits, the owl app icon, and the key art
    // (a real game frame under the emblem) that the city billboards and HQ screens show
    internal const string PortraitDir = "Assets/Art/Portraits/";
    internal const string KeyArt = "Assets/Art/Concept/NightOwl_KeyArt_Game.png";
    const string AppIcon = "Assets/Art/Concept/NightOwl_Icon.png";

    static void ApplyThirdParty(NOConfig cfg)
    {
        // comms portraits (pixel art, point filtered)
        var portraits = new System.Collections.Generic.List<Texture2D>();
        foreach (var n in new[] { "comms_mina", "comms_raven" })
        {
            string pp = PortraitDir + n + ".png";
            var ti = AssetImporter.GetAtPath(pp) as TextureImporter;
            if (ti != null && (ti.filterMode != FilterMode.Point || ti.textureCompression != TextureImporterCompression.Uncompressed || ti.mipmapEnabled))
            {
                ti.filterMode = FilterMode.Point;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(pp);
            if (tex != null) portraits.Add(tex);
        }
        cfg.portraits = portraits.ToArray();
        cfg.radioBlip = One("Kenney/Audio/SciFiSounds", "computerNoise_000");
        cfg.doorOpen = One("Kenney/Audio/SciFiSounds", "doorOpen_002");
        cfg.doorSlam = One("Kenney/Audio/SciFiSounds", "doorClose_002");
        cfg.klaxon = One("SFX/Alarm", "Alarm_jfxr");
        cfg.machineLoop = One("SFX/SciFi_rubberduck", "loop_machine_01");
        cfg.sirenLoop = One("SFX/Alarm", "Siren_Loop");
        cfg.cityHumLoop = One("Kenney/Audio/SciFiSounds", "spaceEngineLow_000");

        // weapon models
        // Quaternius sci-fi guns (Muzzle/Sight markers baked in by the Blender conversion), Kenney blasters as fallback
        cfg.rifleModel = AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Quaternius/SciFiGuns/ScifiSmg.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Kenney/Models/BlasterKit/blaster-p.fbx");
        cfg.shotgunModel = AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Quaternius/SciFiGuns/ScifiLauncher.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Kenney/Models/BlasterKit/blaster-o.fbx");
        cfg.pistolModel = AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Quaternius/SciFiGuns/ScifiPistol.fbx");
        cfg.railModel = AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Quaternius/SciFiGuns/ScifiSniper.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Kenney/Models/BlasterKit/blaster-e.fbx");
        // turret heads share the sci-fi gun kit with the player weapons (Kenney blasters as fallback)
        cfg.gatlingHead = AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Quaternius/SciFiGuns/ScifiRifle.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Kenney/Models/BlasterKit/blaster-j.fbx");
        cfg.cannonHead = AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Quaternius/SciFiGuns/ScifiLauncher.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Kenney/Models/BlasterKit/blaster-l.fbx");
        cfg.arcHead = AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Quaternius/SciFiGuns/ScifiPistol.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>(TP + "Kenney/Models/BlasterKit/blaster-i.fbx");
        cfg.infectedTemplate = MakeMaterial("NO_Infected", "NightOwl/Infected", m => { });
        cfg.weaponRetint = MakeMaterial("NO_WeaponRetint", "NightOwl/Neon Retint", m => { });

        // fonts
        // pixel-art typography
        cfg.displayFontSource = FontAt("Galmuri/Galmuri11-Bold.ttf");
        cfg.bodyFontSource = FontAt("Galmuri/Galmuri11-Bold.ttf");
        cfg.monoFontSource = FontAt("Galmuri/GalmuriMono11.ttf");
        cfg.koreanDisplaySource = FontAt("Galmuri/Galmuri11-Bold.ttf");
        cfg.koreanBodySource = FontAt("Galmuri/Galmuri11-Bold.ttf");
        cfg.jpFallbackSource = FontAt("Galmuri/Galmuri11.ttf");

        const string sci = "Kenney/Audio/SciFiSounds";
        const string ui = "Kenney/Audio/InterfaceSounds";
        const string imp = "Kenney/Audio/ImpactSounds";
        const string dig = "Kenney/Audio/DigitalAudio";

        // shots, swings, blows and the infected's voices: one event a file, cut by Tools/audio/combat_sfx.py (the
        // AK-47 files the rifle played a round with were bursts of eight)
        const string combat = "SFX/Combat";
        cfg.railShots = Like(sci, "laserLarge_");
        cfg.railCrack = One(combat, "Shot_Heavy");
        cfg.shotgunShots = OrKeep(Like(combat, "Shot_Shotgun"), cfg.shotgunShots);
        cfg.rifleShots = OrKeep(Like(combat, "Shot_Rifle"), cfg.rifleShots);
        cfg.pistolShots = Like(combat, "Shot_Pistol");
        cfg.fistSwings = Like(combat, "Swing_Fist_");
        cfg.bladeSwings = Like(combat, "Swing_Blade_");
        cfg.smacks = Like(combat, "Hit_Smack_");
        cfg.rifleTail = null;                                                                 // the unverified tail layer is gone
        cfg.cannonShots = OrKeep(Like("SFX/Explosions", "Pack2_Explosion_", 3), cfg.cannonShots);
        cfg.dryFire = OrKeep(One(ui, "click_005"), cfg.dryFire);
        cfg.gatlingShots = OrKeep(Like("SFX/Lasers", "Pack2_Laser-weapon_", 4), cfg.gatlingShots);
        cfg.arcZap = OrKeep(One(sci, "laserSmall_001"), cfg.arcZap);   // a quarter second (the three-tone zap ran over a second, a tenth of it silence, and an arc a second kept it always sounding)
        cfg.reload = OrKeep(One("SFX/Guns", "Reload_AssaultRifle"), cfg.reload);
        cfg.grenadeExplode = OrKeep(One(combat, "Boom_Grenade"), cfg.grenadeExplode);
        cfg.smallBlast = One(combat, "Boom_Small");
        cfg.explosionLayers = Like(sci, "explosionCrunch_");
        cfg.footsteps = Like(imp, "footstep_concrete_");
        cfg.impactWorld = Like(imp, "impactMetal_light_");
        cfg.impactFlesh = Like(imp, "impactPunch_medium_");
        cfg.enemyGrowls = Like(combat, "Voice_Growl_");
        cfg.enemySnarls = Like(combat, "Voice_Snarl_");
        cfg.enemyDeaths = Like(combat, "Voice_Death_");
        cfg.titanRoars = Like("SFX/Zombie/Creatures_rubberduck", "roar_");
        cfg.coreHits = Like(sci, "forceField_");
        cfg.jumpPad = One(dig, "phaseJump1");
        cfg.build = OrKeep(One(sci, "doorClose_000"), cfg.build);
        cfg.sell = OrKeep(One(ui, "back_001"), cfg.sell);
        cfg.pickup = OrKeep(One(ui, "pluck_001"), cfg.pickup);   // a tenth of a second: a hoover of chips climbs a scale of them (a half-second sweep each smeared into one)
        cfg.uiClick = OrKeep(One(ui, "click_002"), cfg.uiClick);
        cfg.uiHover = OrKeep(One(ui, "tick_001"), cfg.uiHover);
        cfg.uiBuy = OrKeep(One(ui, "confirmation_001"), cfg.uiBuy);
        cfg.uiDenied = OrKeep(One(ui, "error_001"), cfg.uiDenied);
        cfg.waveStart = OrKeep(One(sci, "doorOpen_001"), cfg.waveStart);
        cfg.waveClear = OrKeep(One(dig, "powerUp7"), cfg.waveClear);
        cfg.alarm = OrKeep(One("SFX/Alarm", "Alarm_jfxr"), cfg.alarm);
        cfg.hitMarker = One(ui, "tick_002");
        cfg.killConfirm = One(ui, "glass_001");   // one short ring of glass
        cfg.playerHurt = OrKeep(One(imp, "impactSoft_heavy_000"), cfg.playerHurt);

        cfg.musicCalm = OrKeep(One("Music", "Menu_NightClubChill"), cfg.musicCalm);
        cfg.musicCombatTracks = Like("Music", "Combat_").Where(c => !c.name.Contains("ElectricStream")).ToArray();
        cfg.musicBoss = One("Music", "Combat_ElectricStream");
        cfg.musicVictory = One("Music", "Victory_");
        cfg.musicDefeat = One("Music", "Ending_");
        cfg.ambienceLoop = OrKeep(One("SFX/SciFi_rubberduck", "loop_ambient_01"), cfg.ambienceLoop);

        // music & long loops: stream from disk
        foreach (var clip in new[] { cfg.musicCalm, cfg.musicBoss, cfg.musicVictory, cfg.musicDefeat, cfg.ambienceLoop }.Concat(cfg.musicCombatTracks ?? new AudioClip[0]))
        {
            if (clip == null) continue;
            var imp2 = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
            if (imp2 == null) continue;
            var s = imp2.defaultSampleSettings;
            if (s.loadType != AudioClipLoadType.Streaming)
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                imp2.defaultSampleSettings = s;
                imp2.SaveAndReimport();
            }
        }
    }

    static AudioClip Clip(string path)
    {
        var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (c == null) Debug.LogWarning("[NightOwl] Missing audio " + path);
        return c;
    }

    static AudioClip[] Clips(params string[] paths) => paths.Select(Clip).Where(c => c != null).ToArray();

    static Material MakeMaterial(string name, string shaderName, System.Action<Material> configure)
    {
        string path = $"{MatDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find(shaderName);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.enableInstancing = true; // keeps instancing variants in player builds
        configure(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ------------------------------------------------------------------ enemy animator

    // ------------------------------------------------------------------ co-op teammate avatars
    const string BlockyDir = "Assets/ThirdParty/Kenney/Models/BlockyCharacters/";
    // class order: Rifleman (tactical police), Sniper (black-suit agent), Samurai (ninja), Engineer (robot)
    static readonly string[] TeammateFiles = { "character-j", "character-q", "character-r", "character-g" };
    static readonly string[] LoopClips = { "idle", "walk", "sprint", "move-forward", "move-back", "move-left", "move-right", "holding-both", "holding-right", "static" };

    // Rifleman = SWAT, Sniper = suit, Samurai = punk, Engineer = space suit. The individual UMC characters ship
    // with their own 24-clip rig (IK bones keep it from mapping to Humanoid), but they all share the same
    // bone paths, so one Generic controller built from the SWAT clips drives every class body.
    internal static readonly string[] ClassBodies = { "Swat", "Suit", "Punk", "Spacesuit", "Suit" };   // gunslinger wears a recoloured suit
    internal const string UmcIndDir = UmcDir + "Anim/Ind_";
    static readonly string[] UmcLoops = { "|Idle", "Idle_Gun", "Idle_Neutral", "Idle_Sword", "|Run", "Run_Back", "Run_Left", "Run_Right", "Run_Shoot", "|Walk" };

    static bool EnsureGeneric(string path, string[] loopClips)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) { Debug.LogWarning("[NightOwl] missing model " + path); return false; }
        bool dirty = false;
        if (imp.animationType != ModelImporterAnimationType.Generic) { imp.animationType = ModelImporterAnimationType.Generic; dirty = true; }
        if (!imp.importAnimation) { imp.importAnimation = true; dirty = true; }
        if (dirty) imp.SaveAndReimport();
        var clips = imp.clipAnimations;
        if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
        bool changed = false;
        foreach (var c in clips)
        {
            bool loop = loopClips.Any(n => c.name.EndsWith(n));
            if (c.loopTime != loop) { c.loopTime = loop; changed = true; }
        }
        if (changed || imp.clipAnimations.Length == 0) { imp.clipAnimations = clips; imp.SaveAndReimport(); }
        return true;
    }

    static void BuildTeammates(NOConfig cfg)
    {
        var bodies = new GameObject[ClassBodies.Length];
        bool all = true;
        for (int i = 0; i < ClassBodies.Length; i++)
        {
            string p = UmcIndDir + ClassBodies[i] + ".fbx";
            if (File.Exists(p) && EnsureGeneric(p, UmcLoops))
                bodies[i] = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            else all = false;
        }
        if (all)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(UmcIndDir + "Swat.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            AnimationClip F(string n) => clips.FirstOrDefault(c => c.name.EndsWith("|" + n)) ?? clips.FirstOrDefault(c => c.name == n);
            cfg.teammateModels = bodies;
            // 0.016 m ink outline = about one pixel on the class cards (118x150 at 3.8 m)
            cfg.operativeTemplate = MakeMaterial("NO_Operative", "NightOwl/Infected Skinned", m =>
            {
                m.SetFloat("_Grime", 0f);
                m.SetFloat("_Veins", 0f);
                // the class colour is an edge light, not body paint: at 1.2 / 2.6 the dark swat suit read as a solid cyan cut-out
                m.SetFloat("_SelfLit", 0.2f);
                m.SetFloat("_RimPower", 3.4f);
                m.SetFloat("_RimStrength", 0.7f);
                m.SetFloat("_RimBoost", 0f);
                m.SetColor("_OutlineColor", new Color(0.015f, 0.012f, 0.03f));
                m.SetFloat("_OutlineWidth", 0.016f);
            });
            cfg.teammateController =BuildHumanTeammateController(AnimDir + "/NO_TeammateHuman.controller", F("Idle_Gun"), F("Walk"), F("Run"), F("Idle_Gun_Shoot") ?? F("Gun_Shoot"), F("Punch_Right"), F("Death"));
            cfg.teammateMeleeController = BuildHumanTeammateController(AnimDir + "/NO_TeammateMelee.controller", F("Idle_Sword"), F("Walk"), F("Run"), F("Sword_Slash"), F("Sword_Slash"), F("Death"));
            cfg.swordModel = AssetDatabase.LoadAssetAtPath<GameObject>(UmcDir + "Weapons/Sword.fbx");
            // the holographic street crowd stays on the light pack bodies (28 walkers)
            cfg.crowdModels = bodies;
            cfg.crowdController = cfg.teammateController;
            Debug.Log($"[NightOwl] UMC teammates ready ({clips.Length} clips)");
            BuildAnimeTeammates(cfg);
            return;
        }
        BuildBlockyTeammates(cfg);
    }

    // Operatives as drawn characters: VRoid bodies on Humanoid avatars (NightOwlAnimeBodies), driven by the pack's
    // clips copied onto its plain skeleton, which Unity maps as Humanoid (Tools/models/umc_humanoid_clips.py).
    // Without the converted files the pack bodies set above stay.
    const string HumanClipFbx = UmcDir + "Anim/Humanoid_Swat.fbx";

    static void BuildAnimeTeammates(NOConfig cfg)
    {
        if (!File.Exists(HumanClipFbx) || !EnsureHumanoid(HumanClipFbx, true, UmcLoops)) return;
        var bodies = NightOwlAnimeBodies.ClassBodies.Select(NightOwlAnimeBodies.Build).ToArray();
        if (bodies.Any(b => b == null)) return;
        var clips = AssetDatabase.LoadAllAssetsAtPath(HumanClipFbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
        AnimationClip F(string n) => clips.FirstOrDefault(c => c.name.EndsWith("|" + n)) ?? clips.FirstOrDefault(c => c.name == n);
        cfg.teammateModels = bodies;
        cfg.teammateController = BuildHumanTeammateController(AnimDir + "/NO_Operative.controller", F("Idle_Gun"), F("Walk"), F("Run"), F("Idle_Gun_Shoot") ?? F("Gun_Shoot"), F("Punch_Right"), F("Death"));
        cfg.teammateMeleeController = BuildHumanTeammateController(AnimDir + "/NO_OperativeMelee.controller", F("Idle_Sword"), F("Walk"), F("Run"), F("Sword_Slash"), F("Sword_Slash"), F("Death"));
        Debug.Log($"[NightOwl] anime operatives ready ({string.Join(", ", NightOwlAnimeBodies.ClassBodies)}; {clips.Length} humanoid clips)");
        // the bodies in play move on the motion packs; the two pack controllers above stay for the poster poses
        NightOwlMotion.Build(cfg);
    }

    static RuntimeAnimatorController BuildHumanTeammateController(string path, AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip shoot, AnimationClip melee, AnimationClip death)
    {
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Melee", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        var sm = controller.layers[0].stateMachine;
        var loco = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
        tree.blendParameter = "Speed";
        tree.blendType = BlendTreeType.Simple1D;
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 1.6f);
        tree.AddChild(run, 5f);
        sm.defaultState = loco;
        void OneShot(string name, AnimationClip clip, string trigger)
        {
            var st = sm.AddState(name);
            st.motion = clip;
            var any = sm.AddAnyStateTransition(st);
            any.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            any.duration = 0.05f;
            any.canTransitionToSelf = true;
            var back = st.AddTransition(loco);
            back.hasExitTime = true;
            back.exitTime = 0.8f;
            back.duration = 0.12f;
        }
        OneShot("Shoot", shoot, "Shoot");
        OneShot("Melee", melee, "Melee");
        var die = sm.AddState("Die");
        die.motion = death;
        var toDie = sm.AddAnyStateTransition(die);
        toDie.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
        toDie.duration = 0.1f;
        toDie.canTransitionToSelf = false;
        var revive = die.AddTransition(loco);
        revive.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
        revive.duration = 0.2f;
        AssetDatabase.SaveAssets();
        return controller;
    }

    static void BuildBlockyTeammates(NOConfig cfg)
    {
        var models = new GameObject[TeammateFiles.Length];
        for (int i = 0; i < TeammateFiles.Length; i++)
        {
            string path = BlockyDir + TeammateFiles[i] + ".fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) { Debug.LogWarning("[NightOwl] missing teammate model " + path); continue; }
            bool dirty = false;
            if (imp.animationType != ModelImporterAnimationType.Generic) { imp.animationType = ModelImporterAnimationType.Generic; dirty = true; }
            if (!imp.importAnimation) { imp.importAnimation = true; dirty = true; }
            var clips = imp.clipAnimations;
            if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                bool loop = System.Array.IndexOf(LoopClips, c.name) >= 0;
                if (c.loopTime != loop) { c.loopTime = loop; dirty = true; }
            }
            if (dirty || imp.clipAnimations.Length == 0)
            {
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
            models[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        cfg.teammateModels = models;
        cfg.teammateController = BuildTeammateController(BlockyDir + TeammateFiles[0] + ".fbx");
    }

    static RuntimeAnimatorController BuildTeammateController(string clipSource)
    {
        string path = AnimDir + "/NO_Teammate.controller";
        var all = AssetDatabase.LoadAllAssetsAtPath(clipSource).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
        AnimationClip Find(string n) => all.FirstOrDefault(c => c.name == n);
        if (Find("idle") == null) { Debug.LogWarning("[NightOwl] teammate clips missing"); return null; }
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Melee", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        var sm = controller.layers[0].stateMachine;
        var loco = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
        tree.blendParameter = "Speed";
        tree.blendType = BlendTreeType.Simple1D;
        tree.useAutomaticThresholds = false;
        tree.AddChild(Find("holding-both") ?? Find("idle"), 0f);
        tree.AddChild(Find("walk"), 1.6f);
        tree.AddChild(Find("sprint") ?? Find("walk"), 5f);
        sm.defaultState = loco;

        AnimatorState OneShot(string name, string clip, string trigger)
        {
            var st = sm.AddState(name);
            st.motion = Find(clip);
            var any = sm.AddAnyStateTransition(st);
            any.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            any.duration = 0.05f;
            any.canTransitionToSelf = true;
            var back = st.AddTransition(loco);
            back.hasExitTime = true;
            back.exitTime = 0.85f;
            back.duration = 0.1f;
            return st;
        }
        OneShot("Shoot", "both-shoot", "Shoot");
        OneShot("Melee", "melee-right", "Melee");

        var die = sm.AddState("Die");
        die.motion = Find("die");
        var toDie = sm.AddAnyStateTransition(die);
        toDie.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
        toDie.duration = 0.1f;
        toDie.canTransitionToSelf = false;
        var revive = die.AddTransition(loco);
        revive.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
        revive.duration = 0.2f;
        AssetDatabase.SaveAssets();
        return controller;
    }

    // ------------------------------------------------------------------ rigged humanoid zombies
    internal const string UmcDir = "Assets/ThirdParty/Quaternius/UltimateModularCharacters/";
    const string ZombieClipFbx = "Assets/ThirdParty/Quaternius/AnimatedZombie/Zombie.fbx";
    public static readonly string[] ZombieBodyNames = { "Worker", "Casual", "Casual2", "Suit", "Punk", "Farmer", "Beach", "Adventurer", "Swat", "King", "Spacesuit" };

    static bool EnsureHumanoid(string path, bool withAnimation, string[] loopClips = null)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) { Debug.LogWarning("[NightOwl] missing model " + path); return false; }
        bool dirty = false;
        if (imp.animationType != ModelImporterAnimationType.Human) { imp.animationType = ModelImporterAnimationType.Human; dirty = true; }
        if (imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }
        if (imp.importAnimation != withAnimation) { imp.importAnimation = withAnimation; dirty = true; }
        if (dirty) imp.SaveAndReimport();
        if (withAnimation && loopClips != null)
        {
            var clips = imp.clipAnimations;
            if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
            bool changed = false;
            foreach (var c in clips)
            {
                bool loop = loopClips.Any(n => c.name.EndsWith(n));
                if (c.loopTime != loop) { c.loopTime = loop; changed = true; }
                // in-place: the AI moves the body, the clip must not drift
                if (!c.lockRootPositionXZ) { c.lockRootPositionXZ = true; changed = true; }
                if (!c.keepOriginalPositionY) { c.keepOriginalPositionY = true; changed = true; }
                if (!c.lockRootRotation) { c.lockRootRotation = true; changed = true; }
            }
            if (changed || imp.clipAnimations.Length == 0) { imp.clipAnimations = clips; imp.SaveAndReimport(); }
        }
        var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        bool ok = avatar != null && avatar.isValid && avatar.isHuman;
        if (!ok) Debug.LogWarning($"[NightOwl] humanoid avatar failed for {path}");
        return ok;
    }

    static void BuildZombieHumans(NOConfig cfg)
    {
        EnsureFolder("Assets/ThirdParty/Quaternius");
        var bodies = new System.Collections.Generic.List<GameObject>();
        foreach (var n in ZombieBodyNames)
        {
            string p = UmcDir + n + ".fbx";
            if (!File.Exists(p)) continue;
            // readable: the horde layer bakes posed copies of these bodies into instanced frames at runtime
            var bimp = AssetImporter.GetAtPath(p) as ModelImporter;
            if (bimp != null && !bimp.isReadable) { bimp.isReadable = true; bimp.SaveAndReimport(); }
            if (EnsureHumanoid(p, false)) bodies.Add(AssetDatabase.LoadAssetAtPath<GameObject>(p));
        }
        cfg.zombieBodies = bodies.ToArray();
        cfg.infectedSkinnedTemplate = MakeMaterial("NO_InfectedSkinned", "NightOwl/Infected Skinned", m => { });
        cfg.hordeTemplate = MakeMaterial("NO_InfectedHorde", "NightOwl/Infected Horde", m => { });
        bool clipsOk = File.Exists(ZombieClipFbx) && EnsureHumanoid(ZombieClipFbx, true, new[] { "Idle", "Walk", "Run", "Crawl" });
        // attack 2 / death come from the Quaternius UMC humanoid clips (CC0); the Ghoul pack is no longer used
        var ghoul = AssetDatabase.LoadAllAssetsAtPath(UmcIndDir + "Swat.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
        var zc = clipsOk ? AssetDatabase.LoadAllAssetsAtPath(ZombieClipFbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray() : new AnimationClip[0];
        AnimationClip Z(string n) => zc.FirstOrDefault(c => c.name.EndsWith(n));
        AnimationClip G(string n)
        {
            string m = n == "Attack1" || n == "Attack2" ? "Punch_Right" : n;
            return ghoul.FirstOrDefault(c => c.name.EndsWith("|" + m)) ?? ghoul.FirstOrDefault(c => c.name == m);
        }
        Debug.Log($"[NightOwl] zombie bodies {bodies.Count}, zombie clips: {string.Join(",", zc.Select(c => c.name))}");
        cfg.zombieController = BuildHumanZombieController(AnimDir + "/NO_ZombieHuman.controller",
            Z("ZombieIdle") ?? G("Idle"), Z("ZombieWalk") ?? G("Walk"), Z("ZombieRun") ?? G("Run"), Z("ZombieBite") ?? G("Attack1"), G("Attack2") ?? G("Attack1"), G("Death"));
        var crawl = Z("ZombieCrawl");
        cfg.crawlerController = crawl == null ? cfg.zombieController : BuildHumanZombieController(AnimDir + "/NO_ZombieCrawl.controller",
            crawl, crawl, crawl, Z("ZombieBite") ?? G("Attack1"), Z("ZombieBite") ?? G("Attack1"), G("Death"));
    }

    // Quaternius CC0 creatures / robots (converted GLB -> FBX with every action as a take); baked at runtime
    internal const string MonsterDir = "Assets/ThirdParty/Quaternius/Monsters/";
    internal static readonly (string id, string move, string attack, string death, float yaw)[] MonsterSpecs =
    {
        ("Spider", "Spider_Walk", "Spider_Attack", "Spider_Death", 0f),
        ("Bat", "Bat_Flying", "Bat_Attack", "Bat_Death", 0f),
        ("Wolf", "Gallop", "Attack", "Death", 0f),
        ("RobotSentry", "Walk", "Shoot", "Death", 0f),
        ("RobotDrone", "Run", "Shoot", "Dead", 0f),
        ("Mech", "Walk", "Shoot_Big", "Death", 0f),
        ("Alien", "Alien_Run", "Alien_Punch", "Alien_Death", 0f),
        ("GhostSkull", "Fast_Flying", "Headbutt", "Death", 0f),
    };

    static void BuildMonsters(NOConfig cfg)
    {
        var list = new System.Collections.Generic.List<NOConfig.MonsterModel>();
        foreach (var spec in MonsterSpecs)
        {
            string p = MonsterDir + spec.id + ".fbx";
            var imp = AssetImporter.GetAtPath(p) as ModelImporter;
            if (imp == null) { Debug.LogWarning("[NightOwl] missing monster " + p); continue; }
            bool dirty = false;
            if (imp.animationType != ModelImporterAnimationType.Generic) { imp.animationType = ModelImporterAnimationType.Generic; dirty = true; }
            if (!imp.importAnimation) { imp.importAnimation = true; dirty = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; dirty = true; }
            if (!imp.isReadable) { imp.isReadable = true; dirty = true; }
            if (dirty) imp.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            AnimationClip Find(string n) => clips.FirstOrDefault(c => c.name == n || c.name.EndsWith("|" + n));
            var move = Find(spec.move);
            var atk = Find(spec.attack);
            Debug.Log($"[NightOwl] monster {spec.id}: clips {clips.Length} move={(move != null ? move.name : "-")} attack={(atk != null ? atk.name : "-")}");
            if (move == null) continue;
            list.Add(new NOConfig.MonsterModel { id = spec.id, prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p), move = move, attack = atk, death = Find(spec.death), yaw = spec.yaw });
        }
        cfg.monsters = list.ToArray();
        EditorUtility.SetDirty(cfg);
    }

    // game-icons.net glyphs (CC-BY 3.0, rasterised by the scratch tool make_icons.py) as a TMP sprite asset:
    // any text can show <sprite="NightOwlIcons" name="flame" tint=1> and it takes the text colour
    static void BuildIconSprites()
    {
        const string png = "Assets/Art/Icons/NightOwlIcons.png";
        const string table = "Assets/Art/Icons/NightOwlIcons.txt";
        var ti = AssetImporter.GetAtPath(png) as TextureImporter;
        if (ti == null || !File.Exists(table)) { Debug.LogWarning("[NightOwl] icon atlas missing"); return; }
        bool dirty = false;
        if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
        if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
        if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
        if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
        if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
        if (dirty) ti.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
        EnsureFolder("Assets/TextMesh Pro/Resources/Sprite Assets");
        const string path = "Assets/TextMesh Pro/Resources/Sprite Assets/NightOwlIcons.asset";
        var asset = AssetDatabase.LoadAssetAtPath<TMPro.TMP_SpriteAsset>(path);
        bool fresh = asset == null;
        if (fresh)
        {
            asset = ScriptableObject.CreateInstance<TMPro.TMP_SpriteAsset>();
            AssetDatabase.CreateAsset(asset, path);
        }
        asset.spriteSheet = tex;
        asset.spriteGlyphTable.Clear();
        asset.spriteCharacterTable.Clear();
        uint index = 0;
        foreach (var line in File.ReadAllLines(table))
        {
            var f = line.Split(' ');
            if (f.Length < 5) continue;
            int x = int.Parse(f[1]), y = int.Parse(f[2]), w = int.Parse(f[3]), h = int.Parse(f[4]);
            var glyph = new TMPro.TMP_SpriteGlyph(index, new UnityEngine.TextCore.GlyphMetrics(w, h, 0f, h * 0.84f, w), new UnityEngine.TextCore.GlyphRect(x, y, w, h), 1f, 0);
            asset.spriteGlyphTable.Add(glyph);
            var ch = new TMPro.TMP_SpriteCharacter(0xFFFE, glyph) { name = f[0], scale = 1.15f };
            asset.spriteCharacterTable.Add(ch);
            index++;
        }
        if (asset.material == null)
        {
            var mat = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "NightOwlIcons Material" };
            AssetDatabase.AddObjectToAsset(mat, asset);
            asset.material = mat;
        }
        asset.material.mainTexture = tex;
        // a code-built asset has no version string: without one TMP tries to "upgrade" a legacy sprite list that doesn't exist
        for (var t = asset.GetType(); t != null; t = t.BaseType)
        {
            var fv = t.GetField("m_Version", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (fv != null) { fv.SetValue(asset, "1.1.0"); break; }
        }
        asset.UpdateLookupTables();
        EditorUtility.SetDirty(asset);
        EditorUtility.SetDirty(asset.material);
        AssetDatabase.SaveAssets();
        Debug.Log($"[NightOwl] icon sprites: {index}");
    }

    // prop models for pickups, loot, skills and booths (NOModels.Spawn by id)
    static void BuildProps(NOConfig cfg)
    {
        const string kit = "Assets/ThirdParty/Quaternius/ModularSciFiMegaKit/Modular SciFi MegaKit[Standard]/FBX (Unity)/Props/";
        var list = new System.Collections.Generic.List<NOConfig.MonsterModel>();
        foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/ThirdParty/Quaternius/Props" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!p.EndsWith(".fbx") || p.EndsWith("/VendingMachine.fbx")) continue;   // replaced by the cube-modelled machine below
            if (AssetImporter.GetAtPath(p) is ModelImporter mi && (mi.importAnimation || mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard))
            {
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.SaveAndReimport();
            }
            list.Add(new NOConfig.MonsterModel { id = Path.GetFileNameWithoutExtension(p), prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p) });
        }
        list.Add(new NOConfig.MonsterModel { id = "VendingMachine", prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NightOwlArenaBuilder.VendingModel) });
        // breakable crates and barrels wear the cube clutter models (Tools/models/clutter.py); spawns fit them by height
        var cubeProps = new System.Collections.Generic.Dictionary<string, string> { ["Prop_Crate3"] = "crate_gen", ["Prop_Crate4"] = "crate_gen", ["Prop_Barrel_Large"] = "barrel_gen" };
        foreach (var n in new[] { "Prop_Chest", "Prop_Crate3", "Prop_Crate4", "Prop_Barrel_Large", "Prop_Computer", "Prop_ItemHolder", "Prop_AccessPoint", "Prop_Light_Floor" })
        {
            var go = cubeProps.TryGetValue(n, out var cube) ? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Props/" + cube + ".bbmodel") : null;
            if (go == null) go = AssetDatabase.LoadAssetAtPath<GameObject>(kit + n + ".fbx");
            if (go != null) list.Add(new NOConfig.MonsterModel { id = n, prefab = go });
        }
        // Kenney Space Kit (CC0): traffic craft, turret heads, altar machines
        foreach (var n in new[] { "craft_speederA", "craft_speederB", "craft_speederC", "craft_speederD", "craft_racer", "craft_cargoA", "craft_cargoB",
                                  "turret_double", "turret_single", "machine_generator", "machine_wireless", "satelliteDish_detailed", "machine_barrelLarge" })
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/SpaceKit/" + n + ".fbx");
            if (go != null) list.Add(new NOConfig.MonsterModel { id = n, prefab = go });
        }
        // the police search drone wears the same cube body as the enemy drone (BuildMonsters runs first)
        var drone = cfg.monsters?.FirstOrDefault(m => m.id == "RobotDrone")?.prefab ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Quaternius/Monsters/RobotDrone.fbx");
        if (drone != null) list.Add(new NOConfig.MonsterModel { id = "RobotDrone", prefab = drone });
        cfg.props = list.ToArray();
        Debug.Log($"[NightOwl] props: {string.Join(",", list.ConvertAll(x => x.id))}");
    }

    // Release size pass: the game renders through a 540p pixel filter, so 2K textures and full-quality music are wasted bytes.
    // Caps third-party textures at 1024, compresses music harder (streamed), keeps SFX as-is.
    public static void ReleaseOptimize()
    {
        int tex = 0, aud = 0;
        string[] texRoots = { "Assets/ThirdParty", "Assets/Flooded_Grounds", "Assets/_GhoulZombie", "Assets/Art/Generated" };
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", texRoots))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
            if (p.Contains("/Fonts/") || ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI) continue;
            bool dirty = false;
            if (ti.maxTextureSize > 1024) { ti.maxTextureSize = 1024; dirty = true; }
            if (ti.textureCompression == TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
            if (!ti.crunchedCompression && ti.textureType == TextureImporterType.Default) { ti.crunchedCompression = true; ti.compressionQuality = 60; dirty = true; }
            if (dirty) { ti.SaveAndReimport(); tex++; }
        }
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/ThirdParty/Music", "Assets/Flooded_Grounds" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(p) is AudioImporter ai)) continue;
            var st = ai.defaultSampleSettings;
            if (st.loadType == AudioClipLoadType.Streaming && st.quality <= 0.55f) continue;
            st.loadType = AudioClipLoadType.Streaming;
            st.compressionFormat = AudioCompressionFormat.Vorbis;
            st.quality = 0.5f;
            ai.defaultSampleSettings = st;
            ai.SaveAndReimport();
            aud++;
        }
        Debug.Log($"[NightOwl] release optimize: {tex} textures, {aud} music clips reimported");
    }

    public static void OptimizeAndBuild()
    {
        ReleaseOptimize();
        SetupConfig();
        AssetDatabase.SaveAssets();
        BuildWindows();
    }

    // Batch entry: refresh the config asset (models / clips) and build the player, without rebuilding the city
    public static void ConfigAndBuild()
    {
        SetupConfig();
        AssetDatabase.SaveAssets();
        BuildWindows();
    }

    static RuntimeAnimatorController BuildHumanZombieController(string path, AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip atkA, AnimationClip atkB, AnimationClip death)
    {
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Offset", AnimatorControllerParameterType.Float);
        controller.AddParameter("AttackVariant", AnimatorControllerParameterType.Int);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
        var sm = controller.layers[0].stateMachine;
        var loco = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
        tree.blendParameter = "Speed";
        tree.blendType = BlendTreeType.Simple1D;
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 0.55f);
        tree.AddChild(run, 1.4f);
        loco.cycleOffsetParameter = "Offset";
        loco.cycleOffsetParameterActive = true;
        sm.defaultState = loco;
        var atks = new[] { atkA, atkB };
        for (int v = 0; v < 2; v++)
        {
            var atk = sm.AddState("Attack" + (v + 1));
            atk.motion = atks[v];
            var tin = sm.AddAnyStateTransition(atk);
            tin.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            tin.AddCondition(AnimatorConditionMode.Equals, v, "AttackVariant");
            tin.duration = 0.1f;
            tin.canTransitionToSelf = false;
            var tout = atk.AddTransition(loco);
            tout.hasExitTime = true;
            tout.exitTime = 0.9f;
            tout.duration = 0.15f;
        }
        var deathSt = sm.AddState("Death");
        deathSt.motion = death;
        var td = sm.AddAnyStateTransition(deathSt);
        td.AddCondition(AnimatorConditionMode.If, 0, "Die");
        td.duration = 0.08f;
        td.canTransitionToSelf = false;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    static RuntimeAnimatorController BuildEnemyController()
    {
        // make idle loop
        var importer = (ModelImporter)AssetImporter.GetAtPath(GhoulFbx);
        if (importer != null)
        {
            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            bool changed = false;
            foreach (var c in clips)
            {
                bool shouldLoop = c.name == "Idle" || c.name == "Walk" || c.name == "Run";
                if (c.loopTime != shouldLoop)
                {
                    c.loopTime = shouldLoop;
                    changed = true;
                }
            }
            if (changed)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        var all = AssetDatabase.LoadAllAssetsAtPath(GhoulFbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
        AnimationClip Find(string n) => all.FirstOrDefault(c => c.name == n);

        AssetDatabase.DeleteAsset(ControllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Offset", AnimatorControllerParameterType.Float);
        controller.AddParameter("AttackVariant", AnimatorControllerParameterType.Int);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        var sm = controller.layers[0].stateMachine;
        var loco = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
        tree.blendParameter = "Speed";
        tree.blendType = BlendTreeType.Simple1D;
        tree.useAutomaticThresholds = false;
        tree.AddChild(Find("Idle"), 0f);
        tree.AddChild(Find("Walk"), 0.6f);
        tree.AddChild(Find("Run"), 1.5f);
        loco.cycleOffsetParameter = "Offset";
        loco.cycleOffsetParameterActive = true;
        sm.defaultState = loco;

        for (int v = 0; v < 2; v++)
        {
            var atk = sm.AddState("Attack" + (v + 1));
            atk.motion = Find("Attack" + (v + 1));
            var tin = sm.AddAnyStateTransition(atk);
            tin.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            tin.AddCondition(AnimatorConditionMode.Equals, v, "AttackVariant");
            tin.duration = 0.1f;
            tin.canTransitionToSelf = false;
            var tout = atk.AddTransition(loco);
            tout.hasExitTime = true;
            tout.exitTime = 0.9f;
            tout.duration = 0.15f;
        }

        var death = sm.AddState("Death");
        death.motion = Find("Death");
        var td = sm.AddAnyStateTransition(death);
        td.AddCondition(AnimatorConditionMode.If, 0, "Die");
        td.duration = 0.08f;
        td.canTransitionToSelf = false;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    // ------------------------------------------------------------------ scene

    static readonly string[] LegacyRoots =
    {
        "Gameplay Canvas - Legacy Systems Hidden",
        "Player - FPS Controller",
        "Shop - Ready Console",
        "Monster Spawner - Gate Prototype",
        "Runtime Player Restart Point",
        "Starting Defense Turrets",
        "Cyber HUD Overlay",
        "Blockout Overview Camera",
        "EventSystem",
    };

    public static void BuildGameScene()
    {
        AssetDatabase.DeleteAsset(GameScene);
        AssetDatabase.CopyAsset(SourceScene, GameScene);
        var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);

        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
        var shop = all.FirstOrDefault(t => t != null && t.name == "Shop - Ready Console");
        Vector3 shopPos = shop != null ? shop.position : new Vector3(-8f, 14.6f, -31f);

        int removed = 0;
        foreach (var t in all)
        {
            if (t == null) continue;
            if (LegacyRoots.Contains(t.name))
            {
                Object.DestroyImmediate(t.gameObject);
                removed++;
            }
        }

        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include)) Object.DestroyImmediate(cam.gameObject);
        foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include)) Object.DestroyImmediate(l);

        // strip legacy gameplay behaviours from the core
        var core = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).FirstOrDefault(t => t.name == "Steam Arc Core");
        if (core != null)
        {
            foreach (var mb in core.GetComponents<MonoBehaviour>())
            {
                if (mb is MainCenter || mb is HpManager) Object.DestroyImmediate(mb);
            }
        }

        // hide route debug spheres
        foreach (var route in Object.FindObjectsByType<EnemyRoute>(FindObjectsInactive.Include))
        {
            foreach (var r in route.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        var marker = new GameObject("Shop Console Marker");
        marker.transform.position = shopPos;

        var gameRoot = new GameObject("NightOwl Game");
        gameRoot.AddComponent<NOGame>();

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.035f, 0.045f, 0.07f);
        RenderSettings.fogDensity = 0.012f;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[NightOwl] Game scene built, removed {removed} legacy objects");
    }

    // the Sector 7 megacity is the game map (the Downtown kit experiment is kept but opt-in: -nightowl-downtown)
    static string PlayScene => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nightowl-downtown") >= 0 && File.Exists(NightOwlArenaBuilder.DowntownScenePath) ? NightOwlArenaBuilder.DowntownScenePath
        : File.Exists(NightOwlArenaBuilder.CityScenePath) ? NightOwlArenaBuilder.CityScenePath
        : File.Exists(NightOwlArenaBuilder.ScenePath) ? NightOwlArenaBuilder.ScenePath : GameScene;

    // Batch entry: rebuild only the city map scene + player
    public static void CityAndBuild()
    {
        SetupConfig();
        NightOwlArenaBuilder.BuildCityScene();
        ConfigureBuild();
        AssetDatabase.SaveAssets();
        BuildWindows();
    }

    // Batch entry: rebuild the Downtown map scene + player
    public static void DowntownAndBuild()
    {
        NightOwlArenaBuilder.BuildDowntownScene();
        ConfigureBuildFor(NightOwlArenaBuilder.DowntownScenePath);
        AssetDatabase.SaveAssets();
        BuildWindows();
    }

    public static void ConfigureBuildFor(string scene)
    {
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scene, true) };
    }

    public static void ConfigureBuild()
    {
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(PlayScene, true) };
        PlayerSettings.productName = "NightOwl";
        PlayerSettings.bundleVersion = "1.9.0";   // Application.version: error reports and the title footer read it
        PlayerSettings.companyName = "NightOwl Studio";
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.enableFrameTimingStats = true;   // GPU / thread timings for the autotest perf log
        PlayerSettings.stripUnusedMeshComponents = true;   // drop vertex channels no shader reads (big city meshes)
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIcon);
        if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
    }

    // ------------------------------------------------------------------ build

    public static void BuildWindows()
    {
        ConfigureBuild();
        string folder = "NightOwl";
        var args = System.Environment.GetCommandLineArgs();
        int oi = System.Array.IndexOf(args, "-nightowl-out");
        if (oi >= 0 && oi + 1 < args.Length) folder = args[oi + 1];
        string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", folder, "NightOwl.exe"));
        var options = new BuildPlayerOptions
        {
            scenes = new[] { PlayScene },
            locationPathName = outPath,
            target = BuildTarget.StandaloneWindows64,
            options = System.Array.IndexOf(args, "-nightowl-dev") >= 0 ? BuildOptions.Development : BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[NightOwl] Build {report.summary.result} -> {outPath} ({report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors)");
        // attribution travels with the game (CC-BY music / sfx require it)
        try { File.Copy(Path.Combine(Application.dataPath, "ThirdParty", "CREDITS.md"), Path.Combine(Path.GetDirectoryName(outPath), "CREDITS.txt"), true); }
        catch (System.Exception ex) { Debug.LogWarning("[NightOwl] credits copy failed: " + ex.Message); }
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // Batch entry: setup + build
    public static void SetupAndBuild()
    {
        SetupAll();
        BuildWindows();
    }
}
