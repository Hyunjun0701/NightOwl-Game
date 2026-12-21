using UnityEngine;

namespace NightOwl
{
    // Asset references the runtime needs. Filled by the editor setup (NightOwl > Game > Setup Game Scene).
    [CreateAssetMenu(menuName = "NightOwl/Game Config", fileName = "NightOwlGameConfig")]
    public class NOConfig : ScriptableObject
    {
        [Header("Fonts")]
        public TMPro.TMP_FontAsset latinFont;
        public Font koreanFontSource;
        public Font displayFontSource;      // e.g. Orbitron
        public Font bodyFontSource;         // e.g. Rajdhani
        public Font monoFontSource;         // e.g. Share Tech Mono
        public Font koreanDisplaySource;    // e.g. Black Han Sans / Orbit
        public Font koreanBodySource;       // e.g. Noto Sans KR
        public Font jpFallbackSource;       // Galmuri11 regular: kana + kanji for UI glyphs

        [Header("Enemy")]
        public GameObject enemyModel;
        // co-op teammate avatars (Kenney Blocky Characters), indexed by PlayerClass
        public GameObject[] teammateModels;
        public RuntimeAnimatorController teammateController;
        public RuntimeAnimatorController enemyAnimator;
        [Header("Rigged humanoid zombies (Quaternius UMC + zombie clips)")]
        public GameObject[] zombieBodies;
        public RuntimeAnimatorController zombieController;
        public RuntimeAnimatorController crawlerController;
        public Material infectedSkinnedTemplate;
        public Material operativeTemplate;   // class bodies: rim + ink outline (NOClasses.TintBody)
        [Header("Horde monsters (Quaternius CC0, baked to instanced frames at load)")]
        public MonsterModel[] monsters;
        public Material hordeTemplate;
        [Header("Prop models (by id, see NOModels)")]
        public MonsterModel[] props;

        [System.Serializable]
        public class MonsterModel
        {
            public string id;
            public GameObject prefab;
            public AnimationClip move, attack, death;
            public float yaw;
        }
        public RuntimeAnimatorController teammateMeleeController;
        // The drawn operatives' own motion (NightOwlMotion), by PlayerClass: a controller, and the fastest strides
        // its leg clips hold in m/s at the clips' own size (x sideways, y backwards, z forwards at a run, w at a
        // sprint). Empty without the motion packs: the pack controllers above drive the bodies then.
        public RuntimeAnimatorController[] operativeControllers;
        public Vector4[] operativeStride;
        public GameObject swordModel;
        // the holographic street crowd: light bodies, however detailed the operatives are
        public GameObject[] crowdModels;
        public RuntimeAnimatorController crowdController;

        [Header("Material templates (keep shader variants in builds)")]
        public Material litTemplate;
        public Material emissiveTemplate;
        public Material additiveTemplate;
        public Material fadeTemplate;
        public Material particleAlphaTemplate;
        public Material uiAdditiveTemplate;
        public Shader postFxShader;
        public Shader vfxShader;
        public Shader markShader;

        [Header("Turret heads / enemy skin")]
        public GameObject gatlingHead;
        public GameObject cannonHead;
        public GameObject arcHead;
        public Material infectedTemplate;

        [Header("Weapon models")]
        public GameObject rifleModel;
        public GameObject pistolModel;
        public GameObject shotgunModel;
        public GameObject railModel;
        public Material weaponRetint;

        [Header("Environment audio")]
        public AudioClip doorOpen;
        public AudioClip doorSlam;
        public AudioClip klaxon;
        public AudioClip machineLoop;
        public AudioClip sirenLoop;
        public AudioClip cityHumLoop;
        public Material billboardKeyArt;
        public Material billboardMina;
        public Material billboardRaven;

        [Header("Comms")]
        public Texture2D[] portraits;
        public AudioClip radioBlip;

        [Header("Art")]
        public Texture2D titleKeyArt;
        public Texture2D logoArt;

        [Header("Audio - Weapons")]
        public AudioClip[] rifleShots;
        public AudioClip[] shotgunShots;
        public AudioClip[] pistolShots;
        public AudioClip railCrack;        // the report of a heavy round, under the railgun's discharge
        public AudioClip[] fistSwings;
        public AudioClip[] bladeSwings;
        public AudioClip[] smacks;         // a blow or a round landing on a body, over impactFlesh's low thud
        public AudioClip rifleTail;
        public AudioClip reload;
        public AudioClip dryFire;
        public AudioClip grenadeExplode;
        public AudioClip smallBlast;

        [Header("Audio - Turrets")]
        public AudioClip[] gatlingShots;
        public AudioClip[] cannonShots;
        public AudioClip arcZap;
        public AudioClip build;
        public AudioClip sell;

        [Header("Audio - Combat")]
        public AudioClip hitMarker;
        public AudioClip killConfirm;
        public AudioClip playerHurt;
        public AudioClip enemyGrowl;
        public AudioClip enemyDeath;
        public AudioClip coreHit;
        public AudioClip pickup;

        [Header("Audio - UI")]
        public AudioClip uiClick;
        public AudioClip uiHover;
        public AudioClip uiBuy;
        public AudioClip uiDenied;
        public AudioClip waveStart;
        public AudioClip waveClear;
        public AudioClip alarm;

        [Header("Audio - Layers & variations")]
        public AudioClip[] railShots;
        public AudioClip[] footsteps;
        public AudioClip[] impactWorld;
        public AudioClip[] impactFlesh;
        public AudioClip[] enemyGrowls;
        public AudioClip[] enemySnarls;    // short and sharp: about to swing
        public AudioClip[] enemyDeaths;
        public AudioClip[] titanRoars;
        public AudioClip[] explosionLayers;
        public AudioClip[] coreHits;
        public AudioClip jumpPad;

        [Header("Music")]
        public AudioClip[] musicCombatTracks;
        public AudioClip musicBoss;
        public AudioClip musicVictory;
        public AudioClip musicDefeat;
        public AudioClip musicCalm;
        public AudioClip musicCombat;
        public AudioClip ambienceLoop;

        static NOConfig _instance;

        public static NOConfig Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<NOConfig>("NightOwlGameConfig");
                if (_instance == null) _instance = CreateInstance<NOConfig>();
                return _instance;
            }
        }

        public static AudioClip Pick(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            return clips[Random.Range(0, clips.Length)];
        }
    }
}
