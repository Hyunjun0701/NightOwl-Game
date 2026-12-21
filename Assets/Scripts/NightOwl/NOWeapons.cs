using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    public class WeaponDef
    {
        public string name;
        public string koreanName;
        public bool automatic;
        public float damage;
        public int pellets = 1;
        public float fireInterval;
        public int magSize;
        public int startReserve;
        public int maxReserve;
        public float hipSpread;
        public float aimSpread;
        public float range;
        public float falloffStart;
        public float reloadTime;
        public float recoilPitch;
        public float recoilYaw;
        public float aimFov = 0.72f;
        public Color tracerColor;
        public bool unlocked;
        public bool melee;
        public bool twin;   // dual pistols: alternating muzzles, no movement spread
    }

    public class WeaponState
    {
        public WeaponDef def;
        public int mag;
        public int reserve;
        public GameObject model;
        public Transform muzzle;
        public float sight = 0.09f;
        // kit-gun rig: gloved hands, stretched forearms and the removable magazine
        public Transform handL, handR, armL, armR, magazine;
        public Vector3 handLHome, handRHome, magHome, magCenter;
        public float magHalf, length;
        // per-weapon copy of the neon accent: recoloured as the weapon levels up
        public Material accentMat;
        public Color baseAccent;
        // twin pistols: second muzzle and the two guns (each kicks on its own shot)
        public Transform muzzleL, gunR, gunL, twinHandR, twinHandL, twinArmR, twinArmL;
        public Vector3 gunRHome, gunLHome;
    }

    // Owns the player's weapons: firing, reloading, ADS, grenades and the procedural viewmodel.
    public class NOWeaponController : MonoBehaviour
    {
        public readonly List<WeaponState> weapons = new List<WeaponState>();
        public int CurrentIndex { get; private set; }
        public WeaponState Current => weapons[CurrentIndex];
        public bool Aiming { get; private set; }
        public float AimFovScale => Current.def.aimFov;
        public bool Reloading => reloadTimer > 0f;
        public float ReloadProgress => Reloading ? 1f - reloadTimer / Current.def.reloadTime / player.Stats.reloadMult : 0f;
        public int Grenades { get; set; } = 3;
        public int MaxGrenades = 5;
        public float Spread01 { get; private set; }
        public bool Unarmed { get; private set; }
        // class ability modifiers
        public float abilityFireRate = 1f, abilityDamage = 1f;
        public bool freeAmmo, forcePierce, noSpread, ricochetBuff;
        public bool Melee => Current.def.melee;
        public bool Twin => Current.def.twin;
        float twinKickR, twinKickL;
        int fanLeft;
        float fanTimer;

        // ---------------------------------------------------------------- class weapon, level, right-click skill
        public const int MaxWeaponLevel = 6;
        public int WeaponLevel { get; private set; } = 1;
        public int ClassWeapon { get; private set; }
        float skillCd;
        int shotCount;
        // A fresh weapon deals 0.6 of its listed damage and every level adds 0.4 of that start (1.8 at level 6, where
        // +15% a level ended at 1.75): a new rifle needs five rounds for a husk instead of three, a new blade two cuts
        // instead of one, and each weapon card takes a hit off.
        public float LevelDamage => 0.6f * (1f + 0.4f * (WeaponLevel - 1));
        float LevelRate => 1f + 0.05f * (WeaponLevel - 1);
        float SkillCdMult => 1f - 0.08f * (WeaponLevel - 1);
        public bool Scoped => !Melee && CurrentIndex == 2;
        public float SkillCooldownLeft => Mathf.Max(0f, skillCd);
        public string SkillName => Melee ? "참격파" : Twin ? "패닝 탄막" : CurrentIndex == 0 ? "유탄 발사" : CurrentIndex == 1 ? "증기 폭풍" : "과충전 관통";
        string WeaponTitle => Melee ? "고주파 블레이드" : Twin ? "트윈 바이퍼" : CurrentIndex == 0 ? "펄스 라이플" : CurrentIndex == 1 ? "증기 산탄총" : "아크 레일건";

        // one weapon per class: everything else stays locked
        public void SetClassWeapon(int index)
        {
            ClassWeapon = index;
            for (int i = 0; i < weapons.Count; i++) weapons[i].def.unlocked = i == index;
            weapons[index].mag = weapons[index].def.magSize;
            if (CurrentIndex != index)
            {
                Current.model.SetActive(false);
                CurrentIndex = index;
                Current.model.SetActive(!Unarmed);
            }
        }

        public void UpgradeWeapon()
        {
            if (WeaponLevel >= MaxWeaponLevel) return;
            WeaponLevel++;
            if (WeaponLevel == MaxWeaponLevel) NOUI.Instance.Banner($"{WeaponTitle}  MAX", DescribeMax(), NOUI.Amber);
            ApplyWeaponTier();
            if (Current.muzzle != null && Current.accentMat != null)
                NOFx.Instance.Burst(Current.muzzle.position, TierColor(Current), 18);
        }

        // weapon growth you can see: class neon -> violet (Lv3+) -> gold (MAX), brighter every level
        Color TierColor(WeaponState w)
        {
            if (WeaponLevel >= MaxWeaponLevel) return new Color(1f, 0.75f, 0.2f);
            if (WeaponLevel >= 3) return Color.Lerp(w.baseAccent, new Color(0.8f, 0.4f, 1f), 0.6f + 0.2f * (WeaponLevel - 3));
            return w.baseAccent;
        }

        void ApplyWeaponTier()
        {
            foreach (var w in weapons)
            {
                if (w.accentMat == null) continue;
                Color c = TierColor(w);
                float i = 1.8f + 0.35f * (WeaponLevel - 1);
                w.accentMat.color = c * 0.3f;
                w.accentMat.SetColor("_EmissionColor", c * i);
            }
        }

        public string UpgradeTitle => $"무기 강화: {WeaponTitle}  Lv.{WeaponLevel + 1}";

        public string DescribeLevel(int level)
        {
            string basic = $"피해 +40% (1레벨 기준), 연사 +5%, 스킬 쿨 -8%";
            if (level == 3)
                return basic + "\n<color=#FFE066>" + (Melee ? "베기 범위·각도 확대" : Twin ? "명중 시 도탄 1회 (근처 적에게 튕김)" : CurrentIndex == 0 ? "탄환 관통 1" : CurrentIndex == 1 ? "산탄 +3발" : "명중 시 폭발") + "</color>";
            if (level == MaxWeaponLevel) return basic + "\n<color=#FF7AD9>MAX: " + DescribeMax() + "</color>";
            return basic;
        }

        string DescribeMax() => Melee ? "베기마다 참격파 발사" : Twin ? "도탄 3회 · 패닝 탄막 2배" : CurrentIndex == 0 ? "5발마다 폭발탄" : CurrentIndex == 1 ? "명중 시 뇌격 연쇄" : "대형 폭발 + 관통 연쇄";

        void UseSkill()
        {
            if (skillCd > 0f)
            {
                NOUI.Instance.Toast($"{SkillName} 재사용 대기 {skillCd:0.0}초", NOUI.Red);
                return;
            }
            float dmgMult = player.Stats.damageMult * LevelDamage * abilityDamage;
            Vector3 fwd = cam.forward;
            if (Melee)
            {
                NOSlashWave.Fire(cam.position + fwd * 0.8f - Vector3.up * 0.3f, fwd, 130f * dmgMult, 20f, 1.7f);
                slashAnim = 1f;
                skillCd = 3.5f * SkillCdMult;
            }
            else if (Twin)
            {
                // fan the hammers: a burst that auto-finds targets in front, alternating guns
                fanLeft = WeaponLevel >= MaxWeaponLevel ? 12 : 6;
                fanTimer = 0f;
                player.AddShake(0.25f);
                skillCd = 6f * SkillCdMult;
            }
            else if (CurrentIndex == 0)
            {
                NOShell.Fire(cam.position + fwd * 0.7f - cam.up * 0.1f, fwd * 38f + Vector3.up * 1.5f, 140f * dmgMult, 4.5f);
                kick = 1.2f;
                player.AddRecoil(3f, 0f);
                skillCd = 7f * SkillCdMult;
            }
            else if (CurrentIndex == 1)
            {
                // steam storm: wide knock-back cone in front of the player
                NOFx.Instance.Explosion(cam.position + fwd * 2.2f, 2.2f);
                var buf = new NOEnemy[128];
                int n = NOSpatialGrid.Query(player.transform.position, 9.5f, buf);
                for (int i = 0; i < n; i++)
                {
                    var e = buf[i];
                    Vector3 to = e.AimPoint - cam.position;
                    if (Vector3.Angle(fwd, to) > 42f) continue;
                    NODamage.Source = "무기 스킬";
                    e.TakeDamage(90f * dmgMult, e.AimPoint, to.normalized, true, false);
                    e.Knockback(to, 14f);
                    e.Slow(1.5f);
                }
                kick = 1.4f;
                player.AddShake(0.5f);
                skillCd = 6f * SkillCdMult;
            }
            else
            {
                // railgun overcharge: one piercing beam through everything in the line
                Vector3 from = cam.position;
                float reach = 90f;
                if (Physics.Raycast(from, fwd, out var wall, reach, NOArena.FloorMask, QueryTriggerInteraction.Ignore)) reach = wall.distance;
                var game = NOGame.Instance;
                for (int i = game.Alive.Count - 1; i >= 0; i--)
                {
                    if (i >= game.Alive.Count) continue;
                    var e = game.Alive[i];
                    if (e == null || e.IsDead) continue;
                    Vector3 to = e.AimPoint - from;
                    float along = Vector3.Dot(to, fwd);
                    if (along < 0f || along > reach) continue;
                    if ((to - fwd * along).sqrMagnitude > 1.6f * 1.6f) continue;
                    NODamage.Source = "무기 스킬";
                    e.TakeDamage(260f * dmgMult, e.AimPoint, fwd, true, false);
                }
                NOFx.Instance.Tracer(from + fwd * 0.6f - cam.up * 0.15f, from + fwd * reach, new Color(0.5f, 0.85f, 1f), 0.35f, 0.35f);
                NOFx.Instance.Tracer(from + fwd * 0.6f - cam.up * 0.15f, from + fwd * reach, Color.white, 0.1f, 0.2f);
                kick = 1.6f;
                player.AddRecoil(4f, 0f);
                player.AddShake(0.4f);
                skillCd = 8f * SkillCdMult;
            }
            NOAudio.Instance.PlayAt(NOConfig.Instance.grenadeExplode, cam.position + fwd, 0.35f, 1.6f, 0f);
        }
        float slashAnim;
        bool slashRight;
        public bool GrenadeReady { get; private set; }
        GameObject grenadeModel;
        LineRenderer arc;
        Transform arcEnd;
        GameObject hands;
        Transform leftFist, rightFist;
        float punchCooldown, punchAnim;
        bool punchLeft;

        NOPlayer player;
        Transform cam;
        Transform viewRoot;
        Transform swayPivot;
        float fireCooldown;
        float reloadTimer;
        float switchTimer;
        float kick;
        float kickRoll;
        float bloom;
        float aimBlend;
        Vector3 swayPos;
        Quaternion swayRot = Quaternion.identity;
        Light muzzleLight;
        float muzzleLightTimer;
        bool visible = true;

        // third person: the viewmodel keeps running (timers, reload, aim) but is not drawn, and tracers and muzzle
        // flashes leave the gun in the body's hands
        public Transform WorldMuzzle;
        public float LastFireTime { get; private set; } = -99f;
        public float LastThrowTime { get; private set; } = -99f;
        bool viewHidden;
        Renderer[] viewRenderers;

        public void SetViewHidden(bool hidden)
        {
            viewHidden = hidden;
            foreach (var r in viewRenderers) if (r != null) r.forceRenderingOff = hidden;
        }

        // cached while no pooled muzzle flash hangs on a muzzle: those return to the shared pool and must stay drawable
        void CacheViewRenderers()
        {
            viewRenderers = viewRoot.GetComponentsInChildren<Renderer>(true);
            SetViewHidden(viewHidden);
        }

        Transform Muzzle(bool left) => viewHidden && WorldMuzzle != null ? WorldMuzzle : left ? Current.muzzleL : Current.muzzle;

        public void Init(NOPlayer owner, Transform cameraTransform)
        {
            player = owner;
            cam = cameraTransform;

            weapons.Add(new WeaponState
            {
                def = new WeaponDef
                {
                    name = "VX-9 PULSE RIFLE", koreanName = "VX-9 펄스 라이플", automatic = true, damage = 29f, fireInterval = 0.12f,
                    magSize = 32, startReserve = 224, maxReserve = 384, hipSpread = 0.7f, aimSpread = 0.04f, range = 160f, falloffStart = 60f,
                    reloadTime = 1.7f, recoilPitch = 0.75f, recoilYaw = 0.35f, aimFov = 0.7f, tracerColor = new Color(0.3f, 0.95f, 1f), unlocked = true
                }
            });
            weapons.Add(new WeaponState
            {
                def = new WeaponDef
                {
                    name = "BRASS-12 STEAM SCATTER", koreanName = "BRASS-12 증기 산탄총", automatic = false, damage = 17f, pellets = 10, fireInterval = 0.84f,
                    magSize = 6, startReserve = 36, maxReserve = 60, hipSpread = 5.5f, aimSpread = 4f, range = 45f, falloffStart = 12f,
                    reloadTime = 2.2f, recoilPitch = 5f, recoilYaw = 1.2f, aimFov = 0.85f, tracerColor = new Color(1f, 0.65f, 0.25f), unlocked = false
                }
            });
            weapons.Add(new WeaponState
            {
                def = new WeaponDef
                {
                    name = "ARC LANCE", koreanName = "아크 랜스 레일건", automatic = false, damage = 225f, fireInterval = 0.9f,
                    magSize = 6, startReserve = 30, maxReserve = 48, hipSpread = 0.8f, aimSpread = 0f, range = 220f, falloffStart = 220f,
                    reloadTime = 2.4f, recoilPitch = 3.5f, recoilYaw = 0.6f, aimFov = 0.45f, tracerColor = new Color(1f, 0.25f, 0.9f), unlocked = false
                }
            });
            foreach (var w in weapons)
            {
                w.mag = w.def.magSize;
                w.reserve = w.def.startReserve;
            }

            viewRoot = new GameObject("Viewmodel").transform;
            viewRoot.SetParent(cam, false);
            swayPivot = new GameObject("Sway").transform;
            swayPivot.SetParent(viewRoot, false);
            var cfg = NOConfig.Instance;
            weapons[0].model = NOViewmodels.FromModel(swayPivot, cfg.rifleModel, 0.7f, NOMaterials.Cyan, NOMaterials.Magenta, out weapons[0].muzzle, out weapons[0].sight);
            if (weapons[0].model == null) weapons[0].model = NOViewmodels.BuildRifle(swayPivot, out weapons[0].muzzle);
            weapons[1].model = NOViewmodels.FromModel(swayPivot, cfg.shotgunModel, 0.64f, NOMaterials.Amber, NOMaterials.Red, out weapons[1].muzzle, out weapons[1].sight);
            if (weapons[1].model == null) weapons[1].model = NOViewmodels.BuildShotgun(swayPivot, out weapons[1].muzzle);
            weapons[2].model = NOViewmodels.FromModel(swayPivot, cfg.railModel, 0.86f, NOMaterials.Magenta, NOMaterials.Cyan, out weapons[2].muzzle, out weapons[2].sight);
            if (weapons[2].model == null) weapons[2].model = NOViewmodels.BuildRailgun(swayPivot, out weapons[2].muzzle);
            // soft key light that only touches the viewmodel layer so the gun reads at night
            var fill = new GameObject("Viewmodel Fill").AddComponent<Light>();
            fill.transform.SetParent(cam, false);
            fill.transform.localPosition = new Vector3(-0.35f, 0.35f, 0.1f);
            fill.type = LightType.Point;
            fill.range = 1.6f;
            fill.intensity = 1.1f;
            fill.color = new Color(0.8f, 0.88f, 1f);
            fill.shadows = LightShadows.None;
            fill.renderMode = LightRenderMode.ForcePixel;
            fill.cullingMask = 1 << NOLayers.IgnoreRaycast;
            RigHands(weapons[0], 0.7f);
            RigHands(weapons[1], 0.64f);
            RigHands(weapons[2], 0.86f);
            weapons[1].model.SetActive(false);
            weapons[2].model.SetActive(false);
            hands = NOViewmodels.BuildHands(swayPivot, out leftFist, out rightFist);
            hands.SetActive(false);
            grenadeModel = new GameObject("Held Grenade");
            grenadeModel.transform.SetParent(swayPivot, false);
            grenadeModel.transform.localPosition = new Vector3(-0.07f, 0.03f, 0.08f);
            if (NOModels.Spawn("Grenade", grenadeModel.transform, 0.13f, Vector3.zero, Quaternion.Euler(-10f, 30f, 15f)) == null)
            {
                NOMaterials.Part(PrimitiveType.Sphere, grenadeModel.transform, Vector3.zero, Vector3.one * 0.075f, NOMaterials.Lit(NOMaterials.Gunmetal, 0.8f, 0.6f));
                NOMaterials.Part(PrimitiveType.Cylinder, grenadeModel.transform, Vector3.zero, new Vector3(0.08f, 0.008f, 0.08f), NOMaterials.Emissive(NOMaterials.Amber, 5f));
                NOMaterials.Part(PrimitiveType.Cube, grenadeModel.transform, new Vector3(0f, 0.045f, 0f), new Vector3(0.02f, 0.02f, 0.04f), NOMaterials.Lit(NOMaterials.Brass, 0.9f, 0.6f));
            }
            foreach (var r in grenadeModel.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.gameObject.layer = NOLayers.IgnoreRaycast; }
            grenadeModel.SetActive(false);
            var arcGo = new GameObject("Grenade Arc");
            arc = arcGo.AddComponent<LineRenderer>();
            arc.positionCount = 0;
            // a thin dotted arc: the solid 0.08-0.22 m glowing band read as an orange comet streaking out of the hand
            arc.startWidth = 0.02f;   // a few px at 360p a metre from the eye
            arc.endWidth = 0.09f;
            arc.numCapVertices = 2;
            var dash = new Texture2D(8, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int i = 0; i < 8; i++) dash.SetPixel(i, 0, i < 4 ? Color.white : Color.black);   // additive: black is a gap
            dash.Apply();
            var arcMat = NOMaterials.AdditiveInstance(new Color(1f, 0.6f, 0.15f, 0.8f));
            arcMat.mainTexture = dash;
            arcMat.mainTextureScale = new Vector2(2.5f, 1f);   // Tile mode repeats per world unit: a dash every 0.4 m
            arc.textureMode = LineTextureMode.Tile;
            arc.sharedMaterial = arcMat;
            arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arc.enabled = false;
            arcEnd = new GameObject("Grenade Landing").transform;
            // blast-radius ring: thin dashes, not a circle of glowing bricks laid out in front of the player
            NOMaterials.Ring(arcEnd, Vector3.zero, 6.5f, 0.05f, NOMaterials.Emissive(new Color(1f, 0.35f, 0.1f), 2f), 48, 0.5f);
            NOMaterials.Part(PrimitiveType.Cylinder, arcEnd, Vector3.zero, new Vector3(0.8f, 0.01f, 0.8f), NOMaterials.Emissive(new Color(1f, 0.6f, 0.15f), 4f));
            foreach (var t in arcEnd.GetComponentsInChildren<Transform>()) t.gameObject.layer = NOLayers.IgnoreRaycast;
            arcEnd.gameObject.SetActive(false);

            var lightGo = new GameObject("Muzzle Light");
            lightGo.transform.SetParent(cam, false);
            lightGo.transform.localPosition = new Vector3(0.1f, -0.05f, 0.8f);
            muzzleLight = lightGo.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.range = 9f;
            muzzleLight.intensity = 0f;
            muzzleLight.shadows = LightShadows.None;
            CacheViewRenderers();
        }

        public void SetVisible(bool v)
        {
            visible = v;
            if (viewRoot != null) viewRoot.gameObject.SetActive(v);
        }

        public void Unlock(int index)
        {
            weapons[index].def.unlocked = true;
            weapons[index].mag = weapons[index].def.magSize;
            Switch(index);
        }

        public void RefillOnRespawn()
        {
            foreach (var w in weapons)
            {
                w.mag = w.def.magSize;
                w.reserve = Mathf.Max(w.reserve, w.def.startReserve / 2);
            }
        }

        public void AddAmmoPack()
        {
            foreach (var w in weapons)
            {
                w.reserve = Mathf.Min(w.def.maxReserve, w.reserve + Mathf.CeilToInt(w.def.maxReserve * 0.5f));
            }
        }

        // samurai: the high-frequency blade replaces the pulse rifle in slot 1
        public void EquipKatana()
        {
            var w = weapons[0];
            if (w.model != null) Destroy(w.model);
            w.def = new WeaponDef
            {
                name = "MURASAME HF-BLADE", koreanName = "무라사메 고주파 블레이드", melee = true, automatic = true, damage = 90f, fireInterval = 0.5f,
                magSize = 1, startReserve = 0, maxReserve = 0, range = 3f, aimFov = 1f, tracerColor = new Color(1f, 0.2f, 0.25f), unlocked = true,
            };
            w.mag = 1;
            w.reserve = 0;
            w.model = NOViewmodels.BuildKatana(swayPivot, out w.muzzle);
            w.handL = w.handR = w.armL = w.armR = w.magazine = null;
            w.accentMat = null;
            // two-handed grip on the hilt; forearms stretch to the shoulders through every slash
            var kr = w.model.transform;
            w.handRHome = new Vector3(0f, -0.005f, 0.05f);
            w.handLHome = new Vector3(0f, -0.005f, -0.07f);
            w.handR = NOViewmodels.GunHand(kr, 1, w.handRHome, out w.armR);
            w.handL = NOViewmodels.GunHand(kr, -1, w.handLHome, out w.armL);
            float inv = 1f / Mathf.Max(0.01f, kr.localScale.x);
            foreach (var h in new[] { w.handR, w.handL })
            {
                h.localScale = Vector3.one * inv;
                h.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            w.model.SetActive(CurrentIndex == 0 && !Unarmed);
            CacheViewRenderers();
        }

        // hands on the grip / handguard of a kit gun (guns carrying a Muzzle marker)
        void RigHands(WeaponState w, float length)
        {
            if (w.model == null || !w.model.name.StartsWith("Scifi")) return;
            var root = w.model.transform;
            var b = NOViewmodels.LocalBounds(root, root.gameObject);
            float h = b.size.y;
            w.length = length;
            w.magazine = NOViewmodels.FindMagazine(w.model);
            float gripZ = -0.02f * length;
            if (w.magazine != null)
            {
                var mr = w.magazine.GetComponent<Renderer>();
                if (mr != null)
                {
                    var mb = mr.bounds;
                    w.magCenter = root.InverseTransformPoint(mb.center);
                    w.magHalf = mb.extents.y;
                    gripZ = w.magCenter.z - 0.13f * length;
                }
                w.magHome = root.InverseTransformPoint(w.magazine.position);
            }
            w.handRHome = new Vector3(b.center.x + 0.004f, b.max.y - 0.56f * h, gripZ);
            w.handLHome = new Vector3(b.center.x - 0.004f, b.max.y - 0.4f * h, Mathf.Min(gripZ + 0.36f * length, b.max.z - 0.08f));
            foreach (var r in w.model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("KitMain")) continue;
                    if (w.accentMat == null)
                    {
                        w.accentMat = new Material(mats[i]) { name = "KitMain Tier" };
                        w.baseAccent = mats[i].GetColor("_EmissionColor") / 1.8f;
                    }
                    mats[i] = w.accentMat;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
            w.handR = NOViewmodels.GunHand(root, 1, w.handRHome, out w.armR);
            w.handL = NOViewmodels.GunHand(root, -1, w.handLHome, out w.armL);
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        // camera-space shoulder anchors the forearms reach back to
        static readonly Vector3 ShoulderR = new Vector3(0.3f, -0.42f, -0.12f), ShoulderL = new Vector3(-0.2f, -0.5f, 0.02f);

        // reload choreography: mag out -> hand fetches a fresh one -> slap in (mag-less guns get a pump)
        void UpdateGunRig()
        {
            var w = Current;
            if (w.handL == null || !w.model.activeInHierarchy) return;
            if (WeaponLevel >= MaxWeaponLevel && w.accentMat != null)
                w.accentMat.SetColor("_EmissionColor", TierColor(w) * (3.5f + 1.2f * Mathf.Sin(Time.time * 6f)));
            var root = w.model.transform;
            float p = Reloading ? ReloadProgress : 0f;
            Vector3 handL = w.handLHome;
            if (w.magazine != null)
            {
                Vector3 drop = new Vector3(-0.03f, -0.34f, -0.06f);
                Vector3 underMag = new Vector3(w.magCenter.x, w.magCenter.y - w.magHalf - 0.012f, w.magCenter.z);
                Vector3 magOff = Vector3.zero;
                bool magOn = true;
                if (p > 0f)
                {
                    if (p < 0.18f) handL = Vector3.Lerp(w.handLHome, underMag, Ease(0f, 0.18f, p));
                    else if (p < 0.36f) { float e = Ease(0.18f, 0.36f, p); magOff = drop * e; handL = underMag + magOff; magOn = p < 0.33f; }
                    else if (p < 0.5f) { handL = underMag + drop; magOn = false; }
                    else if (p < 0.72f) { float e = Ease(0.5f, 0.72f, p); magOff = drop * (1f - e); handL = underMag + magOff; }
                    else handL = Vector3.Lerp(underMag, w.handLHome, Ease(0.76f, 0.94f, p));
                }
                w.magazine.position = root.TransformPoint(w.magHome + magOff);
                if (w.magazine.gameObject.activeSelf != magOn) w.magazine.gameObject.SetActive(magOn);
            }
            else if (p > 0f)
            {
                float pump = Ease(0.28f, 0.46f, p) - Ease(0.5f, 0.64f, p);
                handL = w.handLHome + new Vector3(0f, -0.01f, -0.1f) * pump;
            }
            w.handL.localPosition = handL;
            StretchArm(w.handR, w.armR, ShoulderR, 1);
            StretchArm(w.handL, w.armL, ShoulderL, -1);
        }

        void StretchArm(Transform hand, Transform arm, Vector3 shoulderCam, int side)
        {
            Vector3 wrist = hand.position - hand.forward * 0.035f + hand.right * (0.01f * side);
            Vector3 shoulder = cam.TransformPoint(shoulderCam);
            Vector3 d = shoulder - wrist;
            arm.position = wrist;
            arm.rotation = Quaternion.LookRotation(d, cam.up);
            float ps = arm.parent != null ? Mathf.Max(0.01f, arm.parent.lossyScale.x) : 1f;   // katana root is scaled
            arm.localScale = new Vector3(1f / ps, 1f / ps, d.magnitude / ps);
        }

        static readonly Collider[] slashBuf = new Collider[96];

        void Slash()
        {
            var game = NOGame.Instance;
            fireCooldown = Current.def.fireInterval / (player.Stats.fireRateMult * abilityFireRate * LevelRate * (1f + NOItems.AdrenalineBoost));
            slashAnim = 1f;
            slashRight = !slashRight;
            LastFireTime = Time.time;
            player.AddShake(0.15f);
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.bladeSwings), cam.position, 0.6f, Random.Range(0.95f, 1.08f), 0f);
            // cone hit: everything within 3 m and 75 degrees of the view
            int hits = 0;
            bool anyKill = false;
            bool wide = WeaponLevel >= 3;
            // the cut itself: a crescent of light across the front of the body, tilted the way the blade went and
            // leading with the end it swung toward
            NOFx.Instance.SlashArc(cam.position + cam.forward * 0.7f - cam.up * 0.45f, Quaternion.LookRotation(cam.forward, cam.up) * Quaternion.Euler(0f, 0f, slashRight ? 162f : 18f),
                wide ? 3.3f : 2.7f, Current.def.tracerColor);
            if (WeaponLevel >= MaxWeaponLevel) NOSlashWave.Fire(cam.position + cam.forward * 0.8f - Vector3.up * 0.3f, cam.forward, Current.def.damage * player.Stats.damageMult * LevelDamage * 0.7f, 9f, 1.2f);
            int n = Physics.OverlapSphereNonAlloc(cam.position + cam.forward * 1.5f, wide ? 2.9f : 2.2f, slashBuf, NOLayers.EnemyMask, QueryTriggerInteraction.Collide);
            NOLootProp.DamageRadius(cam.position + cam.forward * 1.5f - Vector3.up * 0.8f, wide ? 2.9f : 2.3f, Current.def.damage * player.Stats.damageMult);
            var done = NOScratch.RentSet();
            for (int i = 0; i < n && hits < 8; i++)
            {
                var col = slashBuf[i];
                var e = col.TryGetComponent<NOHitbox>(out var hb) && hb.enemy != null ? hb.enemy : col.GetComponentInParent<NOEnemy>();
                if (e == null || e.IsDead || !done.Add(e)) continue;
                Vector3 to = e.AimPoint - cam.position;
                if (Vector3.Angle(cam.forward, to) > (wide ? 95f : 75f) || to.magnitude > (wide ? 4.2f : 3.4f)) continue;
                NODamage.Source = WeaponTitle;
                bool killed = e.TakeDamage(Current.def.damage * player.Stats.damageMult * abilityDamage * LevelDamage, e.AimPoint, cam.forward, true, false);
                e.Knockback(cam.forward, 6f);
                NOFx.Instance.Impact(e.AimPoint, -cam.forward, true, 1.3f, slashRight ? 162f : 18f);
                player.Heal(2f);
                anyKill |= killed;
                hits++;
            }
            NOScratch.Return(done);
            if (hits > 0)
            {
                game.shotsHit++;
                NOUI.Instance.HitMarker(anyKill, false);
                NOCombat.MeleeHitSfx(cam.position + cam.forward);
                // the blade bites: the world holds for a few frames, the view leans into the cut
                player.AddShake(anyKill ? 0.45f : 0.32f);
                player.AddKick(-0.12f);
                game.HitStop(anyKill ? 0.085f : 0.06f, 0.12f);
            }
            game.shotsFired++;
        }

        // shotgun MAX: a zap jumps from the hit target to a neighbour
        static readonly NOEnemy[] arcBuf = new NOEnemy[32];
        void ChainArc(NOEnemy from, float dmg)
        {
            int n = NOSpatialGrid.Query(from.transform.position, 6f, arcBuf);
            for (int i = 0; i < n; i++)
            {
                var e = arcBuf[i];
                if (e == from || e.IsDead) continue;
                NOFx.Instance.Lightning(from.AimPoint, e.AimPoint, new Color(0.5f, 0.8f, 1f));
                e.TakeDamage(dmg, e.AimPoint, (e.AimPoint - from.AimPoint).normalized, true, false, false);
                e.Slow(1f);
                return;
            }
        }

        public void OnMagPerk()
        {
            foreach (var w in weapons)
            {
                w.def.magSize += Mathf.Max(1, Mathf.RoundToInt(w.def.magSize * 0.25f));
                w.mag = w.def.magSize;
            }
        }

        void Update()
        {
            var game = NOGame.Instance;
            if (game.Paused || player.IsDead) return;
            float dt = Time.deltaTime;
            fireCooldown -= dt;
            skillCd -= dt;
            switchTimer -= dt;
            muzzleLightTimer -= dt;
            muzzleLight.intensity = muzzleLightTimer > 0f ? 5f : 0f;

            bool controllable = !NOInput.Blocked && visible && !player.Installing && !player.Climbing && (game.State == GameState.Ready || game.State == GameState.Wave || game.State == GameState.Cleared);
            punchCooldown -= dt;
            if (controllable && NOInput.HandsToggle) SetUnarmed(!Unarmed);
            if (controllable && GrenadeReady)
            {
                Aiming = false;
                int gslot = NOInput.WeaponSlot;
                if (gslot >= 0 && gslot != 3)
                {
                    SetGrenadeReady(false);
                    if (Unarmed) SetUnarmed(false);
                    Switch(gslot);
                }
                else if (NOInput.HandsToggle)
                {
                    SetGrenadeReady(false);
                    SetUnarmed(true);
                }
                else if (NOInput.FireDown && fireCooldown <= 0f && switchTimer <= 0f)
                {
                    ThrowGrenade();
                    fireCooldown = 0.7f;
                    punchCooldown = 0.3f;
                    if (Grenades <= 0) SetGrenadeReady(false);
                    else switchTimer = 0.5f; // next grenade comes up
                }
                else if (NOInput.Grenade || Grenades <= 0) SetGrenadeReady(false);
                if (GrenadeReady) UpdateArc();
            }
            else if (controllable && Unarmed)
            {
                int s = NOInput.WeaponSlot;
                if (s == 3) SetGrenadeReady(true);
                else if (s >= 0) Switch(s);
                Aiming = false;
                if (NOInput.FireDown && punchCooldown <= 0f && switchTimer <= 0f) Punch();
                if (NOInput.Grenade) SetGrenadeReady(true);
            }
            else if (controllable)
            {
                int slot = NOInput.WeaponSlot;
                if (slot == 3) SetGrenadeReady(true);
                else if (slot >= 0) Switch(slot);

                if (Melee)
                {
                    // blade: hold to keep slashing, no ammo / reload / ADS
                    Aiming = false;
                    if (NOInput.SkillPressed || NOInput.AltFireDown) UseSkill();
                    if (NOInput.Fire && fireCooldown <= 0f && switchTimer <= 0f) Slash();
                    if (NOInput.Grenade) SetGrenadeReady(true);
                    goto Done;
                }
                Aiming = NOInput.Aim && !Reloading && !player.Sprinting;
                if (NOInput.SkillPressed) UseSkill();

                if (Reloading)
                {
                    reloadTimer -= dt;
                    if (reloadTimer <= 0f) FinishReload();
                }
                else if (NOInput.Reload && !NOUI.Instance.PerkOpen) StartReload();

                bool wantFire = Current.def.automatic ? NOInput.Fire : NOInput.FireDown;
                if (wantFire && fireCooldown <= 0f && switchTimer <= 0f && !Reloading)
                {
                    if (Current.mag > 0) Fire();
                    else
                    {
                        fireCooldown = 0.25f;
                        NOAudio.Instance.PlayAt(NOConfig.Instance.dryFire, cam.position, 0.6f, 1f, 0f);
                        if (Current.reserve > 0) StartReload();
                    }
                }

                if (NOInput.Grenade) SetGrenadeReady(true);
            }
            else Aiming = false;
        Done:
            if (!GrenadeReady && arc.enabled)
            {
                arc.enabled = false;
                arcEnd.gameObject.SetActive(false);
            }

            if (fanLeft > 0 && Twin && !Unarmed && !GrenadeReady)
            {
                fanTimer -= dt;
                while (fanTimer <= 0f && fanLeft > 0)
                {
                    fanTimer += 0.085f;
                    fanLeft--;
                    FanShot();
                }
            }
            else fanLeft = 0;
            bloom = Mathf.MoveTowards(bloom, 0f, dt * 4f);
            float move = Twin ? 0f : player.Speed01;   // gunslinger: run-and-gun, no movement spread
            Spread01 = Mathf.Clamp01(bloom * 0.5f + move * 0.3f + (player.Grounded ? 0f : (Twin ? 0.2f : 0.6f))) * (Aiming ? 0.2f : 1f);
            UpdateViewmodel(dt);
        }

        void Cycle(int dir)
        {
            int idx = CurrentIndex;
            for (int i = 0; i < weapons.Count; i++)
            {
                idx = (idx + dir + weapons.Count) % weapons.Count;
                if (weapons[idx].def.unlocked)
                {
                    Switch(idx);
                    return;
                }
            }
        }

        public void DebugHands(bool v) => SetUnarmed(v);

        // autotest: force a reload so the viewmodel choreography can be captured
        public bool DebugReload()
        {
            if (Melee) return false;
            Current.reserve = Mathf.Max(Current.reserve, Current.def.magSize);
            Current.mag = Mathf.Max(0, Current.mag - 1);
            StartReload();
            return Reloading;
        }

        public void BlockFire(float t)
        {
            fireCooldown = Mathf.Max(fireCooldown, t);
            punchCooldown = Mathf.Max(punchCooldown, t);
        }
        public void DebugGrenade(bool v) { SetGrenadeReady(v); if (v) UpdateArc(); }

        void SetGrenadeReady(bool v)
        {
            if (v && Grenades <= 0)
            {
                NOUI.Instance.Toast("수류탄이 없습니다", NOUI.Red);
                return;
            }
            if (GrenadeReady == v) return;
            GrenadeReady = v;
            reloadTimer = 0f;
            Aiming = false;
            grenadeModel.SetActive(v);
            Current.model.SetActive(!v && !Unarmed);
            hands.SetActive(!v && Unarmed);
            switchTimer = 0.2f;
            if (v) NOAudio.Instance.PlayUI(NOConfig.Instance.uiClick, 0.35f);
        }

        Vector3 ThrowOrigin => cam.position + cam.forward * 0.6f + cam.right * 0.15f - cam.up * 0.1f;
        Vector3 ThrowVelocity => cam.forward * 19f + Vector3.up * 4.5f;

        void UpdateArc()
        {
            Vector3 p = ThrowOrigin, v = ThrowVelocity, g = Physics.gravity;
            var pts = new System.Collections.Generic.List<Vector3> { p };
            bool hit = false;
            for (int i = 0; i < 40; i++)
            {
                Vector3 next = p + v * 0.04f + 0.5f * g * 0.04f * 0.04f;
                v += g * 0.04f;
                if (Physics.Linecast(p, next, out var h, NOArena.FloorMask, QueryTriggerInteraction.Ignore))
                {
                    pts.Add(h.point);
                    arcEnd.position = h.point + h.normal * 0.03f;
                    arcEnd.rotation = Quaternion.FromToRotation(Vector3.up, h.normal);
                    hit = true;
                    break;
                }
                pts.Add(next);
                p = next;
            }
            // draw from 0.9 m out: seen almost end-on, the near stretch is the only part that spreads across the screen,
            // so it stays (thin) while the bit right against the lens goes
            int skip = 0;
            while (skip < pts.Count - 2 && (pts[skip] - cam.position).sqrMagnitude < 0.81f) skip++;
            if (skip > 0) pts.RemoveRange(0, skip);
            arc.enabled = true;
            arc.positionCount = pts.Count;
            arc.SetPositions(pts.ToArray());
            arcEnd.gameObject.SetActive(hit);
        }

        void SetUnarmed(bool v)
        {
            if (Unarmed == v) return;
            Unarmed = v;
            reloadTimer = 0f;
            Aiming = false;
            Current.model.SetActive(!v);
            hands.SetActive(v);
            switchTimer = 0.4f;
            kick = -0.6f;
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiClick, 0.35f);
        }

        void Punch()
        {
            punchCooldown = 0.42f;
            punchAnim = 1f;
            punchLeft = !punchLeft;
            LastFireTime = Time.time;
            player.AddShake(0.12f);
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.fistSwings), cam.position, 0.55f, Random.Range(0.95f, 1.1f), 0f);
            StartCoroutine(PunchHit());
        }

        System.Collections.IEnumerator PunchHit()
        {
            yield return new WaitForSeconds(0.08f);
            foreach (var h in Physics.SphereCastAll(cam.position, 0.45f, cam.forward, 2.3f, NOLayers.EnemyMask, QueryTriggerInteraction.Collide))
            {
                var e = h.collider.GetComponentInParent<NOEnemy>();
                if (e == null || e.IsDead) continue;
                NODamage.Source = "맨손";
                bool killed = e.TakeDamage(38f * player.Stats.damageMult, h.point == Vector3.zero ? e.AimPoint : h.point, cam.forward, true, false);
                e.Knockback(cam.forward, 9f);
                NOUI.Instance.HitMarker(killed, false);
                NOFx.Instance.Impact(e.AimPoint, -cam.forward, true, 1.3f);
                NOCombat.MeleeHitSfx(e.AimPoint);
                player.AddShake(0.4f);
                player.AddKick(-0.1f);
                NOGame.Instance.HitStop(0.06f, 0.12f);
                break;
            }
        }

        void Switch(int index)
        {
            if (Unarmed)
            {
                if (index >= 0 && index < weapons.Count && weapons[index].def.unlocked) SetUnarmed(false);
                if (index == CurrentIndex) return;
            }
            if (index < 0 || index >= weapons.Count || index == CurrentIndex) return;
            if (!weapons[index].def.unlocked) return;   // one weapon per class
            reloadTimer = 0f;
            Current.model.SetActive(false);
            CurrentIndex = index;
            Current.model.SetActive(true);
            switchTimer = 0.35f;
            kick = -0.6f;
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiClick, 0.35f);
        }

        void StartReload()
        {
            if (Reloading || Current.mag >= Current.def.magSize) return;
            reloadTimer = Current.def.reloadTime * player.Stats.reloadMult;
            NOAudio.Instance.PlayAt(NOConfig.Instance.reload, cam.position, 0.8f, 1f, 0f);
        }

        void FinishReload()
        {
            reloadTimer = 0f;
            int need = Current.def.magSize - Current.mag;
            Current.mag += need;   // reserve is unlimited: reloading is pacing, not a resource
        }

        void Fire()
        {
            NODamage.Source = WeaponTitle;
            var game = NOGame.Instance;
            var def = Current.def;
            if (!freeAmmo) Current.mag--;
            fireCooldown = def.fireInterval / (player.Stats.fireRateMult * abilityFireRate * LevelRate * (1f + NOItems.AdrenalineBoost));
            game.shotsFired++;
            shotCount++;
            LastFireTime = Time.time;

            float spread = noSpread ? 0f : Mathf.Lerp(def.hipSpread, def.aimSpread, Aiming ? 1f : 0f) * (1f + Spread01 * 1.0f);
            bool anyHit = false;
            bool anyKill = false;
            bool anyHead = false;
            bool leftGun = Twin && Current.muzzleL != null && (shotCount & 1) == 1;
            Transform muzzleT = Muzzle(leftGun);
            Vector3 muzzlePos = muzzleT.position;
            if (Twin)
            {
                if (leftGun) twinKickL = 1f; else twinKickR = 1f;
                player.AddShake(0.16f);
            }
            int pellets = def.pellets + (CurrentIndex == 1 && WeaponLevel >= 3 ? 3 : 0);
            for (int p = 0; p < pellets; p++)
            {
                Vector3 dir = Quaternion.Euler(Random.Range(-spread, spread) * 0.5f, Random.Range(-spread, spread) * 0.5f, 0f) * Vector3.forward;
                dir = cam.TransformDirection(dir);
                bool pierce = CurrentIndex == 2 || forcePierce || (CurrentIndex == 0 && WeaponLevel >= 3);
                float shotDmg = def.damage * player.Stats.damageMult * abilityDamage * LevelDamage;
                var result = NOCombat.Hitscan(cam.position, dir, def.range, shotDmg, def.falloffStart, true, pierce, player.Stats.headshotMult);
                // level uniques
                if (CurrentIndex == 0 && WeaponLevel >= MaxWeaponLevel && shotCount % 5 == 0) NOCombat.Explode(result.end, 2.6f, shotDmg * 1.2f, true, true);
                // arc lance: every hit discharges into three more infected (the sniper's answer to a horde)
                if (CurrentIndex == 2 && !Melee && result.enemy != null)
                {
                    var prevSrc = NODamage.Source;
                    NODamage.Source = "아크 방전";
                    NOPassives.ChainFrom(result.enemy, 3, shotDmg * 0.45f);
                    NODamage.Source = prevSrc;
                }
                if (CurrentIndex == 2 && WeaponLevel >= 3) NOCombat.Explode(result.end, WeaponLevel >= MaxWeaponLevel ? 4.5f : 2.5f, shotDmg * (WeaponLevel >= MaxWeaponLevel ? 1f : 0.5f), true, WeaponLevel < MaxWeaponLevel);
                if (CurrentIndex == 1 && WeaponLevel >= MaxWeaponLevel && result.enemy != null && Random.value < 0.35f) ChainArc(result.enemy, shotDmg * 0.8f);
                if (Twin && result.enemy != null && (WeaponLevel >= 3 || ricochetBuff))
                    Ricochet(result.enemy, shotDmg * 0.6f, (WeaponLevel >= MaxWeaponLevel ? 3 : WeaponLevel >= 3 ? 1 : 0) + (ricochetBuff ? 1 : 0));
                NOFx.Instance.Tracer(muzzlePos, result.end, def.tracerColor, CurrentIndex == 2 ? 0.09f : 0.04f, CurrentIndex == 2 ? 0.35f : 0.07f);
                if (result.enemy != null)
                {
                    anyHit = true;
                    anyKill |= result.killed;
                    anyHead |= result.headshot;
                }
            }
            if (anyHit)
            {
                game.shotsHit++;
                NOUI.Instance.HitMarker(anyKill, anyHead);
                // a heavy round landing holds the world a moment (a hand cannon only on a kill; the rifle's stream
                // never: it would stutter)
                if (def.pellets > 1 || CurrentIndex == 2 || (Twin && anyKill)) game.HitStop(anyKill ? 0.055f : 0.035f, 0.25f);
            }
            player.AddKick(def.pellets > 1 || CurrentIndex == 2 ? 0.16f : Twin ? 0.09f : 0.035f);

            bloom = Mathf.Min(1f, bloom + (def.pellets > 1 ? 0.8f : 0.18f));
            kick = Mathf.Min(1.4f, kick + (def.pellets > 1 || CurrentIndex == 2 ? 1.2f : 0.45f));
            kickRoll = Mathf.Clamp(kickRoll + Random.Range(-1f, 1f) * (def.pellets > 1 || CurrentIndex == 2 ? 5f : 2f), -8f, 8f);
            float aimRecoil = Aiming ? 0.6f : 1f;
            player.AddRecoil(def.recoilPitch * aimRecoil, Random.Range(-def.recoilYaw, def.recoilYaw) * aimRecoil);
            player.AddShake(def.pellets > 1 || CurrentIndex == 2 ? 0.35f : 0.08f);
            muzzleLight.color = def.tracerColor;
            muzzleLightTimer = 0.05f;
            NOFx.Instance.MuzzleFlash(muzzleT, def.tracerColor, Twin ? 0.85f : CurrentIndex == 0 ? 0.55f : 1f);
            if (CurrentIndex != 2)
                NOFx.Instance.Casing(muzzleT.position - cam.forward * 0.3f + cam.right * 0.04f, cam.right * Random.Range(1.6f, 2.6f) + cam.up * Random.Range(1.2f, 2f) - cam.forward * 0.4f, CurrentIndex == 1);

            var cfg = NOConfig.Instance;
            AudioClip clip = CurrentIndex == 0 ? NOConfig.Pick(cfg.rifleShots) : CurrentIndex == 1 ? NOConfig.Pick(cfg.shotgunShots) : (NOConfig.Pick(cfg.railShots) ?? cfg.arcZap);
            if (Twin) clip = NOConfig.Pick(cfg.pistolShots) ?? clip;
            // Each weapon its own report at its own pitch, one round a clip. (A laser laid over the rifle, and a
            // shotgun wound up a third to stand in for the pistols, read as toys.)
            NOAudio.Instance.PlayAt(clip, cam.position, Twin || CurrentIndex == 0 ? 0.5f : 0.8f, Random.Range(0.95f, 1.05f), 0f);
            if (!Twin && CurrentIndex == 2) NOAudio.Instance.PlayAt(cfg.railCrack, cam.position, 0.5f, Random.Range(0.82f, 0.88f), 0f);
            if (Current.mag == 0 && Current.reserve > 0) Invoke(nameof(AutoReload), 0.2f);
        }

        void AutoReload() => StartReload();

        static readonly NOEnemy[] ricoBuf = new NOEnemy[64];
        static readonly HashSet<NOEnemy> ricoSeen = new HashSet<NOEnemy>();

        // twin pistols: the round skips off the target into the nearest other infected
        void Ricochet(NOEnemy from, float dmg, int bounces)
        {
            ricoSeen.Clear();
            ricoSeen.Add(from);
            var cur = from;
            for (int b = 0; b < bounces && cur != null; b++)
            {
                int n = NOSpatialGrid.Query(cur.transform.position, 9f, ricoBuf);
                NOEnemy best = null;
                float bd = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var e = ricoBuf[i];
                    if (e == null || e.IsDead || ricoSeen.Contains(e)) continue;
                    float d = (e.transform.position - cur.transform.position).sqrMagnitude;
                    if (d < bd) { bd = d; best = e; }
                }
                if (best == null) break;
                ricoSeen.Add(best);
                Vector3 a = cur.AimPoint, c = best.AimPoint;
                NOFx.Instance.Tracer(a, c, new Color(1f, 0.8f, 0.35f), 0.03f, 0.08f);
                NODamage.Source = "도탄";
                best.TakeDamage(dmg, c, (c - a).normalized, true, false, false);
                cur = best;
            }
        }

        // one round of the fan: snaps to an infected inside the front cone, else sprays
        void FanShot()
        {
            var def = Current.def;
            Vector3 fwd = cam.forward;
            int n = NOSpatialGrid.Query(cam.position, 32f, ricoBuf);
            NOEnemy pick = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var e = ricoBuf[i];
                if (e == null || e.IsDead) continue;
                Vector3 to = e.AimPoint - cam.position;
                float ang = Vector3.Angle(fwd, to);
                if (ang > 38f) continue;
                float score = ang + to.magnitude * 0.6f + Random.value * 12f;
                if (score < bestScore) { bestScore = score; pick = e; }
            }
            Vector3 dir = pick != null ? (pick.AimPoint - cam.position).normalized
                : cam.TransformDirection(Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(-22f, 22f), 0f) * Vector3.forward);
            shotCount++;
            LastFireTime = Time.time;
            bool leftGun = Current.muzzleL != null && (shotCount & 1) == 1;
            Transform muzzleT = Muzzle(leftGun);
            if (leftGun) twinKickL = 1f; else twinKickR = 1f;
            NODamage.Source = "무기 스킬";
            float shotDmg = def.damage * 1.1f * player.Stats.damageMult * abilityDamage * LevelDamage;
            var result = NOCombat.Hitscan(cam.position, dir, def.range, shotDmg, def.falloffStart, true, false, player.Stats.headshotMult);
            if (result.enemy != null && (WeaponLevel >= 3 || ricochetBuff)) Ricochet(result.enemy, shotDmg * 0.6f, WeaponLevel >= MaxWeaponLevel ? 2 : 1);
            if (result.enemy != null) NOUI.Instance.HitMarker(result.killed, result.headshot);
            NOFx.Instance.Tracer(muzzleT.position, result.end, def.tracerColor, 0.025f, 0.06f);
            NOFx.Instance.MuzzleFlash(muzzleT, def.tracerColor, 0.45f);
            player.AddRecoil(0.9f, Random.Range(-0.6f, 0.6f));
            player.AddShake(0.2f);
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.pistolShots), cam.position, 0.45f, Random.Range(1.02f, 1.1f), 0f);
        }

        // class dash: the blade swings through the dash
        public void ForceSlash()
        {
            slashAnim = 1f;
            slashRight = !slashRight;
        }

        public void InstantReload()
        {
            reloadTimer = 0f;
            Current.mag = Current.def.magSize;
        }

        // gunslinger: two kit pistols replace slot 1, a gloved hand on each grip
        public void EquipTwinPistols()
        {
            var cfg = NOConfig.Instance;
            if (cfg.pistolModel == null) return;
            var w = weapons[0];
            if (w.model != null) Destroy(w.model);
            w.def = new WeaponDef
            {
                name = "TWIN VIPERS", koreanName = "트윈 바이퍼 핸드캐논", twin = true, automatic = true, damage = 52f, fireInterval = 0.23f,
                magSize = 12, startReserve = 240, maxReserve = 400, hipSpread = 0.7f, aimSpread = 0.25f, range = 95f, falloffStart = 36f,
                reloadTime = 1.7f, recoilPitch = 1.5f, recoilYaw = 0.7f, aimFov = 0.86f, tracerColor = new Color(0.85f, 0.55f, 1f), unlocked = true,
            };
            w.mag = w.def.magSize;
            w.reserve = w.def.startReserve;
            var root = new GameObject("Twin Vipers").transform;
            root.SetParent(swayPivot, false);
            w.model = root.gameObject;
            Color acc = new Color(0.75f, 0.45f, 1f), acc2 = new Color(1f, 0.75f, 0.3f);
            var r = NOViewmodels.FromModel(root, cfg.pistolModel, 0.33f, acc, acc2, out w.muzzle, out w.sight);
            var l = NOViewmodels.FromModel(root, cfg.pistolModel, 0.33f, acc, acc2, out w.muzzleL, out _);
            if (r == null || l == null) return;
            w.gunR = r.transform;
            w.gunL = l.transform;
            w.gunRHome = new Vector3(0.17f, -0.02f, 0.05f);
            w.gunLHome = new Vector3(-0.17f, -0.025f, 0.03f);
            w.gunR.localPosition = w.gunRHome;
            w.gunL.localPosition = w.gunLHome;
            w.gunR.localRotation = Quaternion.Euler(0f, -9f, -14f);
            w.gunL.localRotation = Quaternion.Euler(0f, 9f, 14f);
            foreach (var g in new[] { w.gunR, w.gunL })
            {
                var b = NOViewmodels.LocalBounds(g, g.gameObject);
                Vector3 grip = new Vector3(b.center.x, b.center.y - b.size.y * 0.28f, b.center.z - b.size.z * 0.22f);
                if (g == w.gunR) w.twinHandR = NOViewmodels.GunHand(g, 1, grip, out w.twinArmR);
                else w.twinHandL = NOViewmodels.GunHand(g, -1, grip, out w.twinArmL);
            }
            // tier glow follows the right gun's accent
            foreach (var rr in root.GetComponentsInChildren<Renderer>())
            {
                var mats = rr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("KitMain")) continue;
                    if (w.accentMat == null)
                    {
                        w.accentMat = new Material(mats[i]) { name = "KitMain Tier" };
                        w.baseAccent = mats[i].GetColor("_EmissionColor") / 1.8f;
                    }
                    mats[i] = w.accentMat;
                    changed = true;
                }
                if (changed) rr.sharedMaterials = mats;
            }
            w.handL = w.handR = w.armL = w.armR = w.magazine = null;
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = NOLayers.IgnoreRaycast;
            foreach (var rr in root.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            w.model.SetActive(CurrentIndex == 0 && !Unarmed);
            CacheViewRenderers();
        }

        void ThrowGrenade()
        {
            if (Grenades <= 0)
            {
                NOUI.Instance.Toast("수류탄이 없습니다", NOUI.Red);
                return;
            }
            Grenades--;
            LastThrowTime = Time.time;
            NOGrenade.Throw(ThrowOrigin, ThrowVelocity);
            kick = -0.4f;
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiHover, 0.6f);
        }

        void UpdateViewmodel(float dt)
        {
            aimBlend = Mathf.MoveTowards(aimBlend, Aiming ? 1f : 0f, dt * 7f);
            kick = Mathf.MoveTowards(kick, 0f, dt * 7f);
            kickRoll = Mathf.Lerp(kickRoll, 0f, dt * 10f);
            Vector2 look = NOInput.Look;
            swayPos = Vector3.Lerp(swayPos, new Vector3(-look.x * 0.012f, -look.y * 0.012f, 0f), dt * 8f);
            swayRot = Quaternion.Slerp(swayRot, Quaternion.Euler(look.y * 1.4f, -look.x * 1.8f, -look.x * 2.2f), dt * 8f);

            float speed = player.Speed01 * (player.Grounded ? 1f : 0f);
            float t = Time.time * (player.Sprinting ? 13f : 9f);
            Vector3 bob = new Vector3(Mathf.Cos(t * 0.5f) * 0.012f, Mathf.Abs(Mathf.Sin(t * 0.5f)) * 0.014f, 0f) * speed * (1f - aimBlend * 0.8f);

            Vector3 hip = Twin ? new Vector3(0f, -0.175f, 0.36f) : Current.handL != null ? new Vector3(0.2f, -0.215f, 0.36f) : new Vector3(0.17f, -0.17f, 0.32f);
            Vector3 ads = Twin ? new Vector3(0f, -0.165f, 0.3f) : new Vector3(0f, -Current.sight - (Current.handL != null ? 0.03f : 0.018f), Current.handL != null ? 0.26f : 0.16f);
            if (Twin && Current.gunR != null)
            {
                twinKickR = Mathf.MoveTowards(twinKickR, 0f, dt * 5.5f);
                twinKickL = Mathf.MoveTowards(twinKickL, 0f, dt * 5.5f);
                float inward = aimBlend * 0.035f;
                float kr = twinKickR * twinKickR * (3f - 2f * twinKickR), kl = twinKickL * twinKickL * (3f - 2f * twinKickL);
                Current.gunR.localPosition = Current.gunRHome + new Vector3(-inward, kr * 0.02f, -kr * 0.11f);
                Current.gunL.localPosition = Current.gunLHome + new Vector3(inward, kl * 0.02f, -kl * 0.11f);
                // canted inward so the slides read in profile; each hand cannon bucks hard on its own shot
                Current.gunR.localRotation = Quaternion.Euler(-kr * 34f, -9f + aimBlend * 5f, -14f - kr * 6f);
                Current.gunL.localRotation = Quaternion.Euler(-kl * 34f, 9f - aimBlend * 5f, 14f + kl * 6f);
                if (Current.twinHandR != null && Current.model.activeInHierarchy)
                {
                    StretchArm(Current.twinHandR, Current.twinArmR, ShoulderR, 1);
                    StretchArm(Current.twinHandL, Current.twinArmL, new Vector3(-0.3f, -0.42f, -0.12f), -1);
                }
            }
            Vector3 pos = Vector3.Lerp(hip, ads, aimBlend) + bob + swayPos * (1f - aimBlend * 0.7f);
            pos.z -= Mathf.Max(0f, kick) * 0.05f;
            // idle breathing when standing still, and the gun dips with the camera on a hard landing
            float still = (1f - speed) * (1f - aimBlend * 0.85f);
            float bt = Time.time;
            pos += new Vector3(Mathf.Sin(bt * 1.1f) * 0.0025f, Mathf.Sin(bt * 2.2f) * 0.0035f, 0f) * still;
            pos.y -= player.LandKick * 0.045f;
            pos.y -= switchTimer > 0f ? switchTimer * 0.35f : 0f;
            if (player.Rolling) pos += new Vector3(-0.05f, -0.06f, 0.02f);
            // inertia: the gun lags behind jumps and falls
            pos.y += Mathf.Clamp(-player.VerticalSpeed * 0.0035f, -0.045f, 0.055f);

            Quaternion rot = swayRot * Quaternion.Euler(-Mathf.Max(0f, kick) * 6f, 0f, kickRoll * (1f - aimBlend * 0.7f));
            if (player.Sprinting && !Aiming) rot *= Quaternion.Euler(8f, -28f, 12f);
            if (player.Rolling && !Aiming) rot *= Quaternion.Euler(-6f, 8f, 20f);
            if (Reloading)
            {
                float rp = ReloadProgress;
                float r = Mathf.Sin(rp * Mathf.PI);
                if (Current.handL != null)
                {
                    // kit guns roll the mag well toward the camera; the slap jolts the whole gun
                    float slap = Mathf.Exp(-Mathf.Pow((rp - (Current.magazine != null ? 0.72f : 0.64f)) * 28f, 2f));
                    rot *= Quaternion.Euler(r * 10f - slap * 5f, r * 14f, r * -24f);
                    pos += new Vector3(-0.03f * r, -0.03f * r + slap * 0.012f, -slap * 0.02f);
                }
                else
                {
                    rot *= Quaternion.Euler(r * 28f, r * 12f, r * -35f);
                    pos.y -= r * 0.06f;
                }
            }
            viewRoot.localPosition = Vector3.Lerp(viewRoot.localPosition, pos, dt * 18f);
            if (GrenadeReady)
            {
                // exactly one thing in hand: the grenade
                if (Current.model.activeSelf) Current.model.SetActive(false);
                if (hands.activeSelf) hands.SetActive(false);
                if (!grenadeModel.activeSelf) grenadeModel.SetActive(true);
                grenadeModel.transform.localPosition = new Vector3(-0.07f, 0.03f + Mathf.Sin(Time.time * 2f) * 0.004f, 0.08f);
            }
            else if (Unarmed)
            {
                punchAnim = Mathf.MoveTowards(punchAnim, 0f, dt * 4.5f);
                float pk = Mathf.Sin(punchAnim * Mathf.PI);
                float tt = Time.time * (player.Sprinting ? 14f : 9f);
                float pump = Mathf.Sin(tt * 0.5f) * 0.045f * player.Speed01;
                leftFist.localPosition = new Vector3(-0.16f, pump, -pump * 0.8f) + (punchLeft ? new Vector3(0.1f, 0.05f, 0.3f) * pk : Vector3.zero);
                rightFist.localPosition = new Vector3(0.16f, -pump, pump * 0.8f) + (!punchLeft ? new Vector3(-0.1f, 0.05f, 0.3f) * pk : Vector3.zero);
                leftFist.localRotation = Quaternion.Euler(-8f - (punchLeft ? pk * 10f : 0f), 12f, 8f);
                rightFist.localRotation = Quaternion.Euler(-8f - (!punchLeft ? pk * 10f : 0f), -12f, -8f);
            }
            else if (Melee)
            {
                if (!Current.model.activeSelf) Current.model.SetActive(true);
                slashAnim = Mathf.MoveTowards(slashAnim, 0f, dt * 5.5f);
                Quaternion idle = Quaternion.Euler(-50f, -20f, 24f);
                Quaternion a = slashRight ? Quaternion.Euler(-70f, 55f, 70f) : Quaternion.Euler(-70f, -40f, -60f);
                Quaternion b = slashRight ? Quaternion.Euler(30f, -65f, -35f) : Quaternion.Euler(30f, 60f, 40f);
                Quaternion swing = Quaternion.Slerp(a, b, Mathf.SmoothStep(0f, 1f, 1f - slashAnim));
                Current.model.transform.localRotation = Quaternion.Slerp(idle, swing, Mathf.Clamp01(slashAnim * 3f));
            }
            else
            {
                bool scoped = aimBlend > 0.5f && Scoped;
                if (Current.model.activeSelf == scoped) Current.model.SetActive(!scoped);
            }
            swayPivot.localRotation = Quaternion.Slerp(swayPivot.localRotation, rot, dt * 14f);
            UpdateGunRig();
        }
    }

    public struct HitResult
    {
        public Vector3 end;
        public NOEnemy enemy;
        public bool killed;
        public bool headshot;
    }

    public static class NOCombat
    {
        static readonly RaycastHit[] Buffer = new RaycastHit[256];
        static float lastWorldSfx, lastFleshSfx;

        static void ImpactSfx(Vector3 p, bool flesh)
        {
            float now = Time.time;
            var cfg = NOConfig.Instance;
            if (flesh)
            {
                if (now - lastFleshSfx < 0.06f) return;
                lastFleshSfx = now;
                NOAudio.Instance.PlayAt(NOConfig.Pick(cfg.impactFlesh), p, 0.35f, Random.Range(0.85f, 1.15f), 1f, 35f);
            }
            else
            {
                if (now - lastWorldSfx < 0.07f) return;
                lastWorldSfx = now;
                NOAudio.Instance.PlayAt(NOConfig.Pick(cfg.impactWorld), p, 0.22f, Random.Range(0.9f, 1.2f), 1f, 30f);
            }
        }

        // a blade or a fist landing: the body's low thud, and the smack over it (the thud alone is lost on small speakers)
        public static void MeleeHitSfx(Vector3 at)
        {
            var cfg = NOConfig.Instance;
            NOAudio.Instance.PlayAt(NOConfig.Pick(cfg.impactFlesh), at, 0.8f, Random.Range(0.92f, 1.05f), 0f);
            NOAudio.Instance.PlayAt(NOConfig.Pick(cfg.smacks), at, 0.7f, Random.Range(0.85f, 0.95f), 0f);
        }
        static readonly List<RaycastHit> Sorted = new List<RaycastHit>(32);

        // the point a ray stops on under Hitscan's rules: what the third-person camera's screen centre is aiming at
        public static Vector3 AimPoint(Vector3 origin, Vector3 dir, float range)
        {
            int mask = NOLayers.ShotMask & ~(1 << NOLayers.Turret);
            int count = Physics.RaycastNonAlloc(origin, dir, Buffer, range, mask, QueryTriggerInteraction.Collide);
            float best = range;
            for (int i = 0; i < count; i++)
            {
                var hit = Buffer[i];
                if (hit.distance >= best) continue;
                hit.collider.TryGetComponent<NOHitbox>(out var hitbox);
                if (hit.collider.isTrigger && hitbox == null) continue;
                NOEnemy enemy = hitbox != null ? hitbox.enemy : hit.collider.GetComponentInParent<NOEnemy>();
                if (enemy != null && enemy.IsDead) continue;
                best = hit.distance;
            }
            return origin + dir * best;
        }

        public static HitResult Hitscan(Vector3 origin, Vector3 dir, float range, float damage, float falloffStart, bool byPlayer, bool pierce, float headshotMult = 2f)
        {
            var result = new HitResult { end = origin + dir * range };
            int mask = NOLayers.ShotMask & ~(1 << NOLayers.Turret);
            int count = Physics.RaycastNonAlloc(origin, dir, Buffer, range, mask, QueryTriggerInteraction.Collide);
            Sorted.Clear();
            for (int i = 0; i < count; i++) Sorted.Add(Buffer[i]);
            Sorted.Sort((a, b) => a.distance.CompareTo(b.distance));
            var damaged = pierce ? NOScratch.RentSet() : null;
            try
            {
            foreach (var hit in Sorted)
            {
                hit.collider.TryGetComponent<NOHitbox>(out var hitbox);
                NOEnemy enemy = hitbox != null ? hitbox.enemy : hit.collider.GetComponentInParent<NOEnemy>();
                if (hit.collider.isTrigger && hitbox == null) continue;
                if (enemy != null && enemy.IsDead) continue;

                if (enemy != null)
                {
                    if (damaged != null && damaged.Contains(enemy)) continue;
                    float falloff = hit.distance > falloffStart ? Mathf.Lerp(1f, 0.45f, (hit.distance - falloffStart) / Mathf.Max(1f, range - falloffStart)) : 1f;
                    bool head = hitbox != null && (hitbox.isHead || (enemy.Lite && hit.point.y >= enemy.HeadPoint.y - enemy.HeadRadius));
                    float mult = head ? headshotMult : 1f;
                    bool killed = enemy.TakeDamage(damage * falloff * mult, hit.point, dir, byPlayer, head);
                    NOFx.Instance.Impact(hit.point, -dir, true);   // the sparks go on along the shot, out the far side
                    if (byPlayer) ImpactSfx(hit.point, true);
                    if (result.enemy == null)
                    {
                        result.enemy = enemy;
                        result.headshot = head;
                    }
                    result.killed |= killed;
                    result.end = hit.point;
                    if (damaged == null) return result;
                    damaged.Add(enemy);
                    continue;
                }

                if (byPlayer && hit.collider.TryGetComponent<NOLootProp>(out var prop)) prop.Hit(damage, dir);
                NOFx.Instance.Impact(hit.point, hit.normal, false);
                if (byPlayer) ImpactSfx(hit.point, false);
                result.end = hit.point;
                return result;
            }
            return result;
            }
            finally { NOScratch.Return(damaged); }
        }

        // one overlap buffer per nesting level (an explosion can kill a titan whose death explodes again)
        static readonly Collider[][] OverlapBuffers = { new Collider[512], new Collider[512], new Collider[512] };
        static int explodeDepth;

        static float lastBoomSound;

        public static void Explode(Vector3 center, float radius, float damage, bool byPlayer, bool small = false)
        {
            if (small) NOFx.Instance.SmallBlast(center, radius);
            else NOFx.Instance.Explosion(center, radius);
            if (Time.time - lastBoomSound > (small ? 0.2f : 0.05f))
            {
                lastBoomSound = Time.time;
                // (a small blast has its own short report: several a second of the grenade's, a second long each, never stopped)
                NOAudio.Instance.PlayAt(small ? NOConfig.Instance.smallBlast : NOConfig.Instance.grenadeExplode, center, small ? 0.45f : 1f, Random.Range(0.9f, 1.05f), 1f, 80f);
                if (!small) NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.explosionLayers), center, 0.7f, Random.Range(0.85f, 1.05f), 1f, 90f);
            }
            var hitEnemies = NOScratch.RentSet();
            Collider[] cols;
            int n;
            if (explodeDepth < OverlapBuffers.Length)
            {
                cols = OverlapBuffers[explodeDepth];
                n = Physics.OverlapSphereNonAlloc(center, radius, cols, NOLayers.EnemyMask, QueryTriggerInteraction.Collide);
            }
            else
            {
                cols = Physics.OverlapSphere(center, radius, NOLayers.EnemyMask, QueryTriggerInteraction.Collide);
                n = cols.Length;
            }
            if (byPlayer) NOLootProp.DamageRadius(center, radius, damage);
            int struck = 0;
            explodeDepth++;
            try
            {
                for (int i = 0; i < n; i++)
                {
                    var col = cols[i];
                    var enemy = col.TryGetComponent<NOHitbox>(out var hb) && hb.enemy != null ? hb.enemy : col.GetComponentInParent<NOEnemy>();
                    if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                    float d = Vector3.Distance(center, enemy.transform.position + Vector3.up);
                    float f = Mathf.Clamp01(1f - d / (radius + 1f)) * 0.7f + 0.3f;
                    enemy.TakeDamage(damage * f, enemy.transform.position + Vector3.up, (enemy.transform.position - center).normalized, byPlayer, false);
                    struck++;
                }
            }
            finally
            {
                explodeDepth--;
                NOScratch.Return(hitEnemies);
            }
            var p = NOGame.Instance.Player;
            float pd = Vector3.Distance(p.transform.position, center);
            if (!small && pd < radius * 1.8f)
            {
                p.AddShake(Mathf.Lerp(1.2f, 0.2f, pd / (radius * 1.8f)));
                p.FovPunch(Mathf.Lerp(4f, 0.5f, pd / (radius * 1.8f)));
            }
            // a blast that catches something holds the world for a few frames
            if (byPlayer && !small && struck > 0) NOGame.Instance.HitStop(0.06f);
        }
    }

    public class NOGrenade : MonoBehaviour
    {
        float fuse = 1.6f;
        bool exploded;

        public static void Throw(Vector3 origin, Vector3 velocity)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Grenade";
            go.layer = NOLayers.IgnoreRaycast;
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * 0.22f;
            go.GetComponent<Renderer>().sharedMaterial = NOMaterials.Emissive(new Color(1f, 0.55f, 0.1f), 3f);
            // the real grenade tumbles inside the (hidden) physics ball, with a hot fuse glow
            var gm = NOModels.Spawn("Grenade", go.transform, 1.5f, Vector3.zero, Quaternion.identity);
            if (gm != null)
            {
                go.GetComponent<Renderer>().enabled = false;
                var tr = go.AddComponent<TrailRenderer>();
                tr.time = 0.2f; tr.startWidth = 0.08f; tr.endWidth = 0f;
                tr.sharedMaterial = NOMaterials.AdditiveInstance(new Color(1f, 0.55f, 0.15f, 0.6f));
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.insideUnitSphere * 10f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Physics.IgnoreCollision(go.GetComponent<Collider>(), NOGame.Instance.Player.GetComponent<CharacterController>());
            go.AddComponent<NOGrenade>();
            var l = go.AddComponent<Light>();
            l.color = new Color(1f, 0.5f, 0.1f);
            l.range = 3f;
            l.intensity = 2f;
        }

        void Update()
        {
            fuse -= Time.deltaTime;
            if (fuse <= 0f) Detonate();
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.collider.GetComponentInParent<NOEnemy>() != null) Detonate();
        }

        void Detonate()
        {
            if (exploded) return;
            exploded = true;
            NODamage.Source = "수류탄";
            NOCombat.Explode(transform.position, 6.5f, 190f * NOGame.Instance.Player.Stats.damageMult, true);
            Destroy(gameObject);
        }
    }
}

namespace NightOwl
{
    // rifle skill: impact-fused launcher shell
    public class NOShell : MonoBehaviour
    {
        Vector3 vel;
        float damage, radius, life = 4f;

        public static void Fire(Vector3 from, Vector3 velocity, float damage, float radius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "Launcher Shell";
            go.layer = NOLayers.IgnoreRaycast;
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 0.2f;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = NOMaterials.Emissive(new Color(1f, 0.6f, 0.2f), 3f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.2f; tr.startWidth = 0.15f; tr.endWidth = 0f;
            tr.sharedMaterial = NOMaterials.AdditiveInstance(new Color(1f, 0.6f, 0.2f, 0.6f));
            var s = go.AddComponent<NOShell>();
            s.vel = velocity; s.damage = damage; s.radius = radius;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            vel += Physics.gravity * 0.35f * dt;
            Vector3 p = transform.position, next = p + vel * dt;
            bool hit = Physics.Linecast(p, next, out var h, NOLayers.ShotMask, QueryTriggerInteraction.Collide);
            transform.position = hit ? h.point : next;
            if (hit || life <= 0f)
            {
                NODamage.Source = "무기 스킬";
                NOCombat.Explode(transform.position, radius, damage, true);
                Destroy(gameObject);
            }
        }
    }

    // katana skill: a flying blade of light that cuts through everything in a line
    public class NOSlashWave : MonoBehaviour
    {
        Vector3 dir;
        float damage, range, width, travelled;
        readonly System.Collections.Generic.HashSet<NOEnemy> hit = new System.Collections.Generic.HashSet<NOEnemy>();
        static readonly NOEnemy[] buf = new NOEnemy[64];

        public static void Fire(Vector3 from, Vector3 direction, float damage, float range, float width)
        {
            var go = new GameObject("Slash Wave");
            go.layer = NOLayers.IgnoreRaycast;
            go.transform.position = from;
            direction.y = Mathf.Clamp(direction.y, -0.2f, 0.2f);
            go.transform.rotation = Quaternion.LookRotation(direction.normalized);
            NOFx.Instance.SlashWave(go.transform, width, range / 34f);
            var w = go.AddComponent<NOSlashWave>();
            w.dir = direction.normalized; w.damage = damage; w.range = range; w.width = width;
        }

        void Update()
        {
            float step = 34f * Time.deltaTime;
            transform.position += dir * step;
            travelled += step;
            int n = NOSpatialGrid.Query(transform.position, width + 0.6f, buf);
            for (int i = 0; i < n; i++)
            {
                var e = buf[i];
                if (e.IsDead || !hit.Add(e) || Mathf.Abs(e.AimPoint.y - transform.position.y) > 2.2f) continue;
                e.TakeDamage(damage, e.AimPoint, dir, true, false);
                NOFx.Instance.Impact(e.AimPoint, -dir, true, 1.3f);
            }
            transform.localScale = Vector3.one * (1f - travelled / range * 0.4f);
            if (travelled >= range || Physics.Raycast(transform.position, dir, step, NOArena.FloorMask & ~NOLayers.EnemyMask, QueryTriggerInteraction.Ignore))
                Destroy(gameObject);
        }
    }
}
