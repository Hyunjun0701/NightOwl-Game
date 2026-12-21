using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Classes: enum = identity, ClassDef = data, IClassAbility = behaviour (strategy).
    // Adding a class = one ClassDef entry + (optionally) one IClassAbility implementation.
    public enum PlayerClass { Rifleman, Sniper, Samurai, Engineer, Gunslinger }

    public interface IClassAbility
    {
        string Name { get; }
        string Description { get; }
        float Cooldown { get; }
        float Duration { get; }
        bool Activate(NOPlayer p);          // false = couldn't fire (no cooldown spent)
        void Tick(NOPlayer p, float dt);    // while active
        void End(NOPlayer p);
    }

    public class ClassDef
    {
        public PlayerClass id;
        public string nameKr, nameEn, role, passive;
        public Color color;
        public float maxHealth = 100f, moveMult = 1f;
        public System.Func<IClassAbility> makeAbility;
    }

    public static class NOClasses
    {
        static readonly ClassDef[] Defs =
        {
            new ClassDef
            {
                id = PlayerClass.Rifleman, nameKr = "라이플러", nameEn = "RIFLEMAN",color = new Color(0.25f, 0.9f, 1f),
                role = "균형형 전천후 사수", passive = "펄스 라이플 · [F] 유탄 · 재장전 20% 빠름 · 예비 탄약 +25%",
                maxHealth = 110f, makeAbility = () => new OverclockAbility(),
            },
            new ClassDef
            {
                id = PlayerClass.Sniper, nameKr = "저격수", nameEn = "SNIPER",color = new Color(1f, 0.3f, 0.85f),
                role = "원거리 정밀 처형자", passive = "아크 레일건 (명중 시 3연쇄 방전) · [F] 과충전 관통 · 헤드샷 피해 +50%",
                maxHealth = 95f, makeAbility = () => new DeadeyeAbility(),
            },
            new ClassDef
            {
                id = PlayerClass.Samurai, nameKr = "사무라이", nameEn = "SAMURAI",color = new Color(1f, 0.25f, 0.2f),
                role = "근접 돌격 · 고위험 고보상", passive = "고주파 블레이드 · [F/우클릭] 참격파 · 이동 +12% · 베기 흡혈",
                maxHealth = 140f, moveMult = 1.12f, makeAbility = () => new GaleSlashAbility(),
            },
            new ClassDef
            {
                id = PlayerClass.Engineer, nameKr = "터렛 엔지니어", nameEn = "ENGINEER",color = new Color(1f, 0.7f, 0.15f),
                role = "터렛 설계 · 방어선 지휘", passive = "증기 산탄총 · [F] 증기 폭풍 · 포탑 설치 전용 · 키트 -25% · 건설 2배 · 터렛 체력 +40%",
                maxHealth = 115f, makeAbility = () => new OverdriveAbility(),
            },
            new ClassDef
            {
                id = PlayerClass.Gunslinger, nameKr = "건슬링어", nameEn = "GUNSLINGER",color = new Color(0.72f, 0.45f, 1f),
                role = "쌍권총 런앤건 · 근중거리 난사", passive = "트윈 바이퍼 · [F] 패닝 탄막 · 이동 사격 탄퍼짐 없음 · 치명 +10% · 이동 +6%",
                maxHealth = 105f, moveMult = 1.06f, makeAbility = () => new BulletDanceAbility(),
            },
        };

        // every operative: the class colour as a rim light and a dark ink outline (NO_Operative), so the low-poly bodies
        // read as drawn characters against the neon; the gunslinger reuses the suit body, recoloured violet / ivory
        public static void TintBody(GameObject model, PlayerClass c)
        {
            if (model == null) return;
            var tmpl = NOConfig.Instance.operativeTemplate;
            Color rim = Get(c).color;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var src = r.sharedMaterials;
                var mats = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    var s = src[i];
                    if (s == null || !s.HasProperty("_Color")) { mats[i] = s; continue; }
                    // drawn bodies come with their own finished materials: only the class edge light is added
                    // (face decals keep it off through their rim strength)
                    if (s.shader.name == "NightOwl/Anime Character")
                    {
                        mats[i] = new Material(s) { name = s.name };
                        mats[i].SetColor("_RimColor", rim);
                        continue;
                    }
                    var m = tmpl != null ? new Material(tmpl) { name = s.name } : new Material(s);
                    if (tmpl != null)
                    {
                        if (s.mainTexture != null) m.mainTexture = s.mainTexture;
                        m.SetColor("_RimColor", rim);
                    }
                    Color col = s.color;
                    string n = s.name.ToLowerInvariant();
                    if (c == PlayerClass.Gunslinger && !(n.Contains("skin") || n.Contains("eye") || n.Contains("hair")))
                    {
                        float l = col.r * 0.3f + col.g * 0.59f + col.b * 0.11f;
                        col = l > 0.45f ? new Color(0.92f, 0.88f, 0.84f) : Color.Lerp(new Color(0.32f, 0.16f, 0.5f), new Color(0.12f, 0.06f, 0.2f), 1f - l * 2f);
                    }
                    m.color = col;
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        // an armed, idling operative body (no gameplay parts), 1.8 m tall with its feet at `feet`: the class cards and
        // showcase shots. `packPose`: left on the pack controller, for the poster shots that freeze frames of its clips.
        public static GameObject SpawnBody(PlayerClass c, Vector3 feet, bool packPose = false)
        {
            var cfg = NOConfig.Instance;
            int k = (int)c;
            if (cfg.teammateModels == null || k >= cfg.teammateModels.Length || cfg.teammateModels[k] == null || cfg.teammateController == null) return null;
            var m = Object.Instantiate(cfg.teammateModels[k]);
            TintBody(m, c);
            m.transform.position = feet;
            var rs = m.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                float s = 1.8f / Mathf.Max(0.1f, b.size.y);
                m.transform.localScale = Vector3.one * s;
                m.transform.position = feet + Vector3.up * (-(b.min.y - feet.y) * s);
            }
            var anim = m.GetComponent<Animator>();
            if (anim == null) anim = m.AddComponent<Animator>();
            anim.runtimeAnimatorController = c == PlayerClass.Samurai && cfg.teammateMeleeController != null ? cfg.teammateMeleeController : cfg.teammateController;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.UnscaledTime;   // menus pause the game clock
            Net.NORemotePlayer.AttachWeapon(m.transform, c, m.transform);
            if (!packPose) NOBodyRig.Attach(m, c);
            return m;
        }

        public static IReadOnlyList<ClassDef> All => Defs;
        public static ClassDef Get(PlayerClass c) => Defs[(int)c];

        public static PlayerClass Parse(string s, PlayerClass fallback)
        {
            foreach (var d in Defs)
                if (string.Equals(d.id.ToString(), s, System.StringComparison.OrdinalIgnoreCase)) return d.id;
            return fallback;
        }

        // Applies class stats/passives to a freshly spawned player (solo: session multipliers live on NOGame).
        public static void Apply(PlayerClass c, NOPlayer p, NOGame g)
        {
            var def = Get(c);
            p.SetBaseMaxHealth(def.maxHealth);
            p.Stats.moveMult *= def.moveMult;
            var w = p.Weapons;
            switch (c)
            {
                case PlayerClass.Rifleman:
                    p.Stats.reloadMult *= 0.8f;
                    foreach (var ws in w.weapons) ws.reserve = Mathf.RoundToInt(ws.reserve * 1.25f);
                    w.SetClassWeapon(0);
                    break;
                case PlayerClass.Sniper:
                    p.Stats.headshotMult += 0.5f;
                    w.SetClassWeapon(2);
                    break;
                case PlayerClass.Samurai:
                    w.EquipKatana();
                    w.SetClassWeapon(0);
                    break;
                case PlayerClass.Gunslinger:
                    w.EquipTwinPistols();
                    w.SetClassWeapon(0);
                    p.Stats.critChance += 0.1f;
                    break;
                case PlayerClass.Engineer:
                    w.SetClassWeapon(1);
                    g.turretCostMult = 0.75f;
                    g.turretBuildMult = 0.5f;
                    g.turretHpMult = 1.4f;
                    g.turretKits[0] += 1;
                    NOUI.Instance.RefreshKitPrices();
                    break;
            }
            var ab = p.GetComponent<NOClassAbility>();
            if (ab == null) ab = p.gameObject.AddComponent<NOClassAbility>();
            ab.Init(p, def.makeAbility());
            p.SetBody(c);
        }
    }

    // Drives the class ability on the player: [Q] to fire, cooldown, active duration.
    public class NOClassAbility : MonoBehaviour
    {
        public IClassAbility Ability { get; private set; }
        public float CooldownLeft { get; private set; }
        public float ActiveLeft { get; private set; }
        public bool Ready => CooldownLeft <= 0f && ActiveLeft <= 0f;
        public float Cooldown01 => Ability == null ? 0f : Mathf.Clamp01(CooldownLeft / Ability.Cooldown);
        NOPlayer player;

        public void Init(NOPlayer p, IClassAbility a)
        {
            player = p;
            Ability = a;
            CooldownLeft = 0f;
            ActiveLeft = 0f;
        }

        void Update()
        {
            if (Ability == null || NOGame.Instance.Paused) return;
            float dt = Time.deltaTime;
            if (ActiveLeft > 0f)
            {
                ActiveLeft -= dt;
                Ability.Tick(player, dt);
                if (ActiveLeft <= 0f) Ability.End(player);
            }
            else if (CooldownLeft > 0f) CooldownLeft -= dt * player.Stats.abilityCooldownRate;
            var st = NOGame.Instance.State;
            bool inPlay = st == GameState.Ready || st == GameState.Wave || st == GameState.Cleared;
            if (inPlay && !player.IsDead && NOInput.AbilityPressed)
            {
                if (!Ready)
                {
                    if (ActiveLeft <= 0f) NOUI.Instance.Toast($"{Ability.Name} 재사용 대기 {CooldownLeft:0}초", NOUI.Red);
                    return;
                }
                if (Ability.Activate(player))
                {
                    ActiveLeft = Ability.Duration;
                    CooldownLeft = Ability.Cooldown;
                    NOUI.Instance.Toast($"[Q] {Ability.Name}", NOClasses.Get(NOGame.Instance.SelectedClass).color);
                    if (ActiveLeft <= 0f) Ability.End(player);
                    NOSpeedLines.Punch(1f);
                    if (NOPostFx.Instance != null) NOPostFx.Instance.Punch(1f);
                    StartCoroutine(SkillBeat());
                }
            }
        }

        // the beat a skill lands on: solo play drops to slow motion for a fifth of a second (co-op clocks stay in step).
        // Anything else that takes the clock meanwhile (pause, perk picker, the capture bot) keeps it.
        IEnumerator SkillBeat()
        {
            const float Slow = 0.3f;
            if (!NOGame.Solo || !Mathf.Approximately(Time.timeScale, 1f)) yield break;
            Time.timeScale = Slow;
            for (float t = 0f; t < 0.2f; t += NOTime.Delta)
            {
                yield return null;
                if (!Mathf.Approximately(Time.timeScale, Slow)) yield break;
            }
            Time.timeScale = 1f;
        }
    }

    // ---------------------------------------------------------------- abilities

    // Rifleman: overclocked fire rate + no ammo drain
    public class OverclockAbility : IClassAbility
    {
        public string Name => "오버클럭";
        public string Description => "6초간 연사 속도 +60%, 탄약 소모 없음";
        public float Cooldown => 22f;
        public float Duration => 6f;

        public bool Activate(NOPlayer p)
        {
            p.Weapons.abilityFireRate = 1.6f;
            p.Weapons.freeAmmo = true;
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiBuy, 0.8f);
            NOFx.Instance.Burst(p.transform.position + Vector3.up, NOMaterials.Cyan, 30);
            return true;
        }

        public void Tick(NOPlayer p, float dt) { }

        public void End(NOPlayer p)
        {
            p.Weapons.abilityFireRate = 1f;
            p.Weapons.freeAmmo = false;
        }
    }

    // Sniper: every shot pierces, double damage, perfect accuracy
    public class DeadeyeAbility : IClassAbility
    {
        public string Name => "데드아이";
        public string Description => "6초간 모든 탄환 관통 · 피해 2배 · 탄퍼짐 없음";
        public float Cooldown => 24f;
        public float Duration => 6f;

        public bool Activate(NOPlayer p)
        {
            p.Weapons.abilityDamage = 2f;
            p.Weapons.forcePierce = true;
            p.Weapons.noSpread = true;
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiBuy, 0.8f);
            return true;
        }

        public void Tick(NOPlayer p, float dt) { }

        public void End(NOPlayer p)
        {
            p.Weapons.abilityDamage = 1f;
            p.Weapons.forcePierce = false;
            p.Weapons.noSpread = false;
        }
    }

    // Samurai: invulnerable dash that cuts through everything on the way
    public class GaleSlashAbility : IClassAbility
    {
        public string Name => "질풍참";
        public string Description => "전방 10m 무적 돌진, 경로의 모든 적에게 108 피해 (무기 레벨마다 +43)";
        public float Cooldown => 8f;
        public float Duration => 0.3f;
        readonly HashSet<NOEnemy> hit = new HashSet<NOEnemy>();
        static readonly Collider[] buf = new Collider[128];

        public bool Activate(NOPlayer p)
        {
            Vector3 dir = p.CameraTransform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = p.transform.forward;
            hit.Clear();
            p.Dash(dir.normalized, 10f, Duration);
            p.Weapons.ForceSlash();
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.bladeSwings), p.transform.position, 0.75f, 0.82f, 0f);
            p.AddShake(0.4f);
            return true;
        }

        public void Tick(NOPlayer p, float dt)
        {
            Vector3 c = p.transform.position + Vector3.up * 1f;
            int n = Physics.OverlapSphereNonAlloc(c, 1.8f, buf, NOLayers.EnemyMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var e = buf[i].TryGetComponent<NOHitbox>(out var hb) && hb.enemy != null ? hb.enemy : buf[i].GetComponentInParent<NOEnemy>();
                if (e == null || e.IsDead || !hit.Add(e)) continue;
                NODamage.Source = "직업 스킬";
                // with the blade's level like the blade itself: at a flat 180 the dash one-shot the horde from the first
                // wave to the last and did three quarters of a new samurai's damage
                bool killed = e.TakeDamage(180f * p.Stats.damageMult * p.Weapons.LevelDamage, e.AimPoint, p.transform.forward, true, false);
                e.Knockback(e.transform.position - p.transform.position, 8f);
                NOFx.Instance.Impact(e.AimPoint, -p.transform.forward, true, 1.3f);
                NOUI.Instance.HitMarker(killed, false);
                NOGame.Instance.HitStop(0.045f, 0.06f);   // each body the dash cuts through catches the blade for a moment
                p.Heal(4f);
            }
        }

        public void End(NOPlayer p)
        {
            // arrival: a red slash cuts across the view, the ground rings, and the cut enemies count off
            var cam = p.CameraTransform;
            NOFx.Instance.SlashArc(cam.position + cam.forward * 1.2f - cam.up * 0.35f, Quaternion.LookRotation(cam.forward, cam.up) * Quaternion.Euler(0f, 0f, 14f), 4.4f, new Color(1f, 0.2f, 0.25f));
            NOFx.Instance.Shockwave(p.transform.position + Vector3.up * 0.05f, 4.5f, new Color(1f, 0.25f, 0.3f));
            if (hit.Count > 0)
            {
                p.AddShake(0.35f);
                NOCombat.MeleeHitSfx(p.transform.position);
                if (hit.Count >= 5) NOUI.Instance.Toast($"질풍참 — {hit.Count}명 베기!", new Color(1f, 0.3f, 0.3f));
            }
            hit.Clear();
        }
    }

    // Gunslinger: dodge-roll, instant reload, then every round ricochets for a while (Rozzi-style bullet dance)
    public class BulletDanceAbility : IClassAbility
    {
        public string Name => "불릿 댄스";
        public string Description => "무적 구르기 + 즉시 재장전, 5초간 연사 +35% · 모든 탄환 도탄";
        public float Cooldown => 16f;
        public float Duration => 5f;

        public bool Activate(NOPlayer p)
        {
            Vector2 mv = NOInput.Move;
            Vector3 dir = p.CameraTransform.right * mv.x + p.CameraTransform.forward * mv.y;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.05f) { dir = -p.CameraTransform.forward; dir.y = 0f; }
            p.Dash(dir.normalized, 6.5f, 0.22f);
            p.Weapons.InstantReload();
            p.Weapons.abilityFireRate = 1.35f;
            p.Weapons.ricochetBuff = true;
            NOFx.Instance.Burst(p.transform.position + Vector3.up, new Color(0.75f, 0.45f, 1f), 30);
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.fistSwings), p.transform.position, 0.5f, 0.75f, 0f);
            NOAudio.Instance.PlayUI(NOConfig.Instance.reload, 0.7f);
            return true;
        }

        public void Tick(NOPlayer p, float dt) { }

        public void End(NOPlayer p)
        {
            p.Weapons.abilityFireRate = 1f;
            p.Weapons.ricochetBuff = false;
        }
    }

    // Engineer: nearby turrets overdrive (double fire rate) and get patched up
    public class OverdriveAbility : IClassAbility
    {
        public string Name => "오버드라이브";
        public string Description => "반경 35m 터렛 8초간 연사 2배 + 체력 35% 수리";
        public float Cooldown => 26f;
        public float Duration => 0f;

        public bool Activate(NOPlayer p)
        {
            int count = 0;
            foreach (var t in NOGame.Instance.Turrets)
            {
                if (t == null || t.IsDestroyed) continue;
                if ((t.transform.position - p.transform.position).sqrMagnitude > 35f * 35f) continue;
                t.Overdrive(8f, 0.35f);
                NOFx.Instance.Lightning(p.transform.position + Vector3.up * 1.5f, t.transform.position + Vector3.up * 1.2f, NOMaterials.Amber);
                count++;
            }
            if (count == 0)
            {
                NOUI.Instance.Toast("반경 35m 안에 터렛이 없습니다", NOUI.Red);
                return false;
            }
            NOAudio.Instance.PlayAt(NOConfig.Instance.arcZap, p.transform.position, 0.7f, 0.8f, 0f);
            return true;
        }

        public void Tick(NOPlayer p, float dt) { }
        public void End(NOPlayer p) { }
    }
}
