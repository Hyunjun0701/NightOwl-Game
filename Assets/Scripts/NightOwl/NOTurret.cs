using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    public enum TurretKind { Gatling = 0, Cannon = 1, Arc = 2 }

    public static class NOTurretStats
    {
        public static readonly string[] Names = { "개틀링", "헤비 캐논", "아크 테슬라" };
        public static readonly string[] Keys = { "5", "6", "7" };
        public static readonly int[] Cost = { 300, 550, 500 };
        public static readonly Color[] Colors = { NOMaterials.Cyan, NOMaterials.Amber, NOMaterials.Magenta };
        public static readonly float[] Range = { 15f, 20f, 11f };
        public static readonly float[] Interval = { 0.14f, 2.0f, 1.0f };
        public static readonly float[] Damage = { 5f, 60f, 20f };
        public static readonly float[] MaxHp = { 140f, 220f, 170f };
        public static readonly string[] Roles = { "빠른 연사 · 단일 표적", "느린 포격 · 범위 폭발", "체인 번개 · 감속" };
        public static float Dps(int k) => Damage[k] / Interval[k] * (k == 2 ? 2.2f : 1f);
        public const int MaxLevel = 3;

        public static int UpgradeCost(TurretKind k, int level) => Mathf.RoundToInt(Cost[(int)k] * NOGame.Instance.turretCostMult * 0.75f * level / 10f) * 10;
    }

    public class NOTurretPad : MonoBehaviour
    {
        public NOTurret Turret { get; private set; }
        public Vector3 Top { get; private set; }
        public int Id { get; private set; }
        public bool Placed { get; private set; }
        Renderer highlight;
        float highlightPulse;
        static int nextId = 1000;

        // free placement: a small anchor wherever the player drops a kit (host assigns the id, clients mirror it)
        public static NOTurretPad CreateAt(Vector3 point, int id = 0)
        {
            var go = new GameObject("Placed Turret Anchor");
            go.transform.position = point;
            go.layer = NOLayers.IgnoreRaycast;
            var pad = go.AddComponent<NOTurretPad>();
            pad.Placed = true;
            pad.Top = point;
            pad.Id = id != 0 ? id : nextId++;
            if (id >= nextId) nextId = id + 1;
            // anchor plate
            var plate = NOMaterials.MeshPart(go.transform, NOMaterials.Lathe("turretPlate", new[] {
                new Vector2(0f, 0f), new Vector2(1.1f, 0f), new Vector2(1.1f, 0.02f), new Vector2(1.02f, 0.06f), new Vector2(0f, 0.06f) }), Vector3.zero, Vector3.one, NOMaterials.Lit(new Color(0.08f, 0.09f, 0.11f), 0.7f, 0.6f));
            plate.layer = NOLayers.IgnoreRaycast;
            NOGame.Instance.Arena.pads.Add(pad);
            return pad;
        }

        public static NOTurretPad FindById(int id)
        {
            foreach (var p in NOGame.Instance.Arena.pads) if (p != null && p.Id == id) return p;
            return null;
        }

        void Awake()
        {
            if (Id == 0) Id = nextId++;
        }

        void Start()
        {
            var col = GetComponent<Collider>();
            if (!Placed) Top = col != null ? new Vector3(transform.position.x, col.bounds.max.y, transform.position.z) : transform.position + Vector3.up * 0.4f;
            var ring = new GameObject("Pad Highlight").transform;
            ring.SetParent(null);
            ring.position = Top + Vector3.up * 0.03f;
            var q = NOMaterials.Part(PrimitiveType.Cylinder, ring, Vector3.zero, new Vector3(3.4f, 0.01f, 3.4f), NOMaterials.AdditiveInstance(new Color(0.1f, 0.8f, 1f, 0.35f)));
            q.layer = NOLayers.IgnoreRaycast;
            highlight = q.GetComponent<Renderer>();
            highlight.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            highlight.enabled = false;
        }

        void Update()
        {
            var player = NOGame.Instance.Player;
            bool focused = player.FocusedPad == this;
            bool buildHint = Turret == null && !Placed && (NOGame.Instance.State == GameState.Ready);
            highlight.enabled = focused || buildHint;
            if (highlight.enabled)
            {
                highlightPulse += Time.deltaTime * (focused ? 5f : 2f);
                float a = focused ? 0.55f + Mathf.Sin(highlightPulse) * 0.2f : 0.12f + Mathf.Sin(highlightPulse) * 0.06f;
                Color c = Turret != null ? NOTurretStats.Colors[(int)Turret.Kind] : new Color(0.1f, 0.8f, 1f);
                highlight.sharedMaterial.SetColor("_TintColor", new Color(c.r, c.g, c.b, a));
            }
        }

        public const float ConstructTime = 3.5f;

        public NOTurret TryBuild(TurretKind kind)
        {
            if (Turret != null) return null;
            var game = NOGame.Instance;
            if (!game.CanAffordTurret((int)kind) || (!Net.NONetSession.IsClient && !game.ConsumeTurret((int)kind)))
            {
                NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.7f);
                NOUI.Instance.Toast($"크레딧 부족 — {NOTurretStats.Names[(int)kind]} {game.KitPrice((int)kind)} CR", NOUI.Red);
                return null;
            }
            if (Net.NONetSession.IsClient && !game.ConsumeTurret((int)kind)) return null;
            if (Net.NONetSession.IsClient)
            {
                // the host builds it and tells everyone (kits are carried by whoever bought them)
                Net.NONetSession.Instance.RequestTurret(Id, Net.TurretOp.Build, kind, game.turretBuildMult, Top);
                NOUI.Instance.Toast($"{NOTurretStats.Names[(int)kind]} 건설 요청", NOTurretStats.Colors[(int)kind]);
                return null;
            }
            return HostBuild(kind, ConstructTime * game.turretBuildMult);
        }

        // host / single player: actually place the turret
        public NOTurret HostBuild(TurretKind kind, float buildTime)
        {
            if (Turret != null) return null;
            Turret = NOTurret.Create(kind, this);
            Turret.BeginConstruction(buildTime);
            NOGame.Instance.turretsBuilt++;
            Net.NONetSession.Instance?.BroadcastTurret(this, Net.TurretOp.Build, kind, 1, buildTime);
            NOAudio.Instance.PlayAt(NOConfig.Instance.build, Top, 0.9f, 1f, 1f, 40f);
            NOUI.Instance.Toast($"{NOTurretStats.Names[(int)kind]} 건설 시작", NOTurretStats.Colors[(int)kind]);
            return Turret;
        }

        public void TryUpgrade()
        {
            if (Turret == null) return;
            if (Net.NONetSession.IsClient)
            {
                Net.NONetSession.Instance.RequestTurret(Id, Net.TurretOp.Upgrade, Turret.Kind, 1f, Top);
                return;
            }
            if (Turret.Level >= NOTurretStats.MaxLevel)
            {
                if (Turret.Health < Turret.MaxHealth)
                {
                    int repair = 60;
                    if (NOGame.Instance.TrySpend(repair))
                    {
                        Turret.RepairFull();
                        NOUI.Instance.Toast("터렛 수리 완료", NOUI.Green);
                    }
                }
                else NOUI.Instance.Toast("최대 레벨입니다", NOUI.Amber);
                return;
            }
            int cost = NOTurretStats.UpgradeCost(Turret.Kind, Turret.Level);
            if (!NOGame.Instance.TrySpend(cost)) return;
            Turret.Upgrade(cost);
            Net.NONetSession.Instance?.BroadcastTurret(this, Net.TurretOp.Upgrade, Turret.Kind, Turret.Level, 0f);
            NOAudio.Instance.PlayAt(NOConfig.Instance.build, Top, 0.9f, 1.2f, 1f, 40f);
            NOUI.Instance.Toast($"{NOTurretStats.Names[(int)Turret.Kind]} Lv.{Turret.Level}", NOTurretStats.Colors[(int)Turret.Kind]);
        }

        public void Sell()
        {
            if (Turret == null) return;
            if (Net.NONetSession.IsClient)
            {
                Net.NONetSession.Instance.RequestTurret(Id, Net.TurretOp.Sell, Turret.Kind, 1f, Top);
                return;
            }
            Net.NONetSession.Instance?.BroadcastTurret(this, Net.TurretOp.Sell, Turret.Kind, Turret.Level, 0f);
            int refund = Turret.SellValue;
            NOGame.Instance.AddCredits(refund, false);
            NOAudio.Instance.PlayAt(NOConfig.Instance.sell, Top, 0.8f, 1f, 1f, 40f);
            NOUI.Instance.Toast($"판매 +{refund} CR", NOUI.Amber);
            Turret.Remove();
            Turret = null;
            RemoveIfPlaced();
        }

        public void OnTurretDestroyed()
        {
            if (Turret != null) Net.NONetSession.Instance?.BroadcastTurret(this, Net.TurretOp.Destroyed, Turret.Kind, Turret.Level, 0f);
            Turret = null;
            RemoveIfPlaced();
        }

        void RemoveIfPlaced()
        {
            if (!Placed) return;
            NOGame.Instance.Arena.pads.Remove(this);
            if (highlight != null) Destroy(highlight.transform.parent.gameObject);
            Destroy(gameObject);
        }

        // client: mirror what the host did to this pad
        public void ApplyRemote(Net.TurretOp op, TurretKind kind, int level, float buildTime)
        {
            switch (op)
            {
                case Net.TurretOp.Build:
                    if (Turret != null) return;
                    Turret = NOTurret.Create(kind, this);
                    Turret.MarkReplica();
                    Turret.BeginConstruction(buildTime);
                    NOAudio.Instance.PlayAt(NOConfig.Instance.build, Top, 0.9f, 1f, 1f, 40f);
                    break;
                case Net.TurretOp.Upgrade:
                    while (Turret != null && Turret.Level < level) Turret.Upgrade(0);
                    break;
                case Net.TurretOp.Sell:
                case Net.TurretOp.Destroyed:
                    if (Turret == null) return;
                    if (op == Net.TurretOp.Destroyed) NOFx.Instance.Explosion(Turret.transform.position + Vector3.up, 3f);
                    Turret.Remove();
                    Turret = null;
                    RemoveIfPlaced();
                    break;
            }
        }
    }

    public class NOTurret : MonoBehaviour
    {
        public TurretKind Kind { get; private set; }
        public int Level { get; private set; } = 1;
        public float MaxHealth { get; private set; }
        public float Health { get; private set; }
        public bool IsDestroyed { get; private set; }
        public int SellValue => Mathf.RoundToInt(invested * 0.6f);

        NOTurretPad pad;
        Transform yaw, pitch;
        Transform[] muzzles;
        Transform spinner;
        int muzzleIndex;
        float cooldown;
        NOEnemy target;
        float retarget;
        int invested;
        Light topLight;
        Transform levelPips;
        Transform hpBar, hpFill;
        float lastHit = -99f;

        float Range => NOTurretStats.Range[(int)Kind] * (1f + 0.08f * (Level - 1)) * NOGame.Instance.turretRangeMult;
        float Damage => NOTurretStats.Damage[(int)Kind] * (1f + 0.3f * (Level - 1));
        float Interval => NOTurretStats.Interval[(int)Kind] * (1f - 0.08f * (Level - 1)) * (overdrive > 0f ? 0.5f : 1f);
        float overdrive;

        // engineer ability: double fire rate for a while + field repair
        public void Overdrive(float seconds, float repairFraction)
        {
            if (IsDestroyed) return;
            overdrive = Mathf.Max(overdrive, seconds);
            Health = Mathf.Min(MaxHealth, Health + MaxHealth * repairFraction);
            NOFx.Instance.Burst(transform.position + Vector3.up * 1.2f, NOMaterials.Amber, 20);
        }

        bool preview;

        // Display-only turret used for shop / HUD previews (no targeting, not registered).
        public static NOTurret CreatePreview(TurretKind kind, Vector3 position)
        {
            var go = new GameObject($"Preview {kind}");
            go.transform.position = position;
            var t = go.AddComponent<NOTurret>();
            t.Kind = kind;
            t.preview = true;
            t.MaxHealth = NOTurretStats.MaxHp[(int)kind];
            t.Health = t.MaxHealth;
            t.Build();
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            t.transform.localScale = Vector3.one;
            t.spawnAnim = 1f;
            return t;
        }

        public static NOTurret Create(TurretKind kind, NOTurretPad pad)
        {
            var go = new GameObject($"Turret {kind}");
            go.transform.position = pad.Top;
            var t = go.AddComponent<NOTurret>();
            t.Kind = kind;
            t.pad = pad;
            t.invested = NOGame.Instance.KitPrice((int)kind);
            t.MaxHealth = NOTurretStats.MaxHp[(int)kind] * NOGame.Instance.turretHpMult;
            t.Health = t.MaxHealth;
            t.Build();
            NOGame.Instance.Turrets.Add(t);
            return t;
        }

        void Build()
        {
            gameObject.layer = NOLayers.Turret;
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.height = 2.2f;
            col.radius = 0.9f;
            col.center = Vector3.up * 1.1f;

            Color accent = NOTurretStats.Colors[(int)Kind];
            var steel = NOMaterials.Lit(NOMaterials.DarkSteel, 0.8f, 0.6f);
            var metal = NOMaterials.Lit(NOMaterials.Gunmetal, 0.75f, 0.55f);
            var brass = NOMaterials.Lit(NOMaterials.Brass, 0.9f, 0.6f);
            var glow = NOMaterials.Emissive(accent, 4f);

            var root = transform;
            // turned pedestal: bevelled foot, waisted column, collar under the turntable (one lathe mesh)
            NOMaterials.MeshPart(root, NOMaterials.Lathe("turretBase", new[] {
                new Vector2(0f, 0f), new Vector2(0.94f, 0f), new Vector2(0.94f, 0.1f), new Vector2(0.86f, 0.2f), new Vector2(0.62f, 0.28f),
                new Vector2(0.46f, 0.33f), new Vector2(0.4f, 0.62f), new Vector2(0.5f, 0.7f), new Vector2(0.52f, 0.86f), new Vector2(0.4f, 0.94f), new Vector2(0f, 0.94f) }),
                Vector3.zero, Vector3.one, steel);
            NOMaterials.Ring(root, Vector3.up * 0.22f, 0.9f, 0.05f, glow, 14, 0.55f);
            NOMaterials.MeshPart(root, NOMaterials.Lathe("turretCollar", new[] {
                new Vector2(0.405f, 0.4f), new Vector2(0.43f, 0.42f), new Vector2(0.43f, 0.56f), new Vector2(0.405f, 0.58f) }), Vector3.zero, Vector3.one, metal);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 45f;
                var strut = NOMaterials.Part(PrimitiveType.Cube, root, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.4f, 0.75f), new Vector3(0.18f, 0.45f, 0.5f), steel, new Vector3(20f, a, 0f));
                strut.name = "Strut";
            }

            yaw = new GameObject("Yaw").transform;
            yaw.SetParent(root, false);
            yaw.localPosition = Vector3.up * 1.0f;
            // chamfered brass turntable
            NOMaterials.MeshPart(yaw, NOMaterials.Lathe("turretYaw", new[] {
                new Vector2(0f, -0.1f), new Vector2(0.48f, -0.1f), new Vector2(0.56f, -0.04f), new Vector2(0.56f, 0.04f), new Vector2(0.46f, 0.12f), new Vector2(0.3f, 0.14f), new Vector2(0f, 0.14f) }),
                Vector3.zero, Vector3.one, brass);
            pitch = new GameObject("Pitch").transform;
            pitch.SetParent(yaw, false);
            pitch.localPosition = Vector3.up * 0.45f;

            var cfgT = NOConfig.Instance;
            GameObject headModel = Kind == TurretKind.Gatling ? cfgT.gatlingHead : Kind == TurretKind.Cannon ? cfgT.cannonHead : cfgT.arcHead;
            Color accent2 = Kind == TurretKind.Gatling ? NOMaterials.Magenta : Kind == TurretKind.Cannon ? NOMaterials.Red : NOMaterials.Cyan;
            bool kitHead = headModel != null && headModel.name.StartsWith("Scifi");
            bool twin = kitHead && Kind == TurretKind.Gatling;
            var head = NOViewmodels.FromModel(pitch, headModel, Kind == TurretKind.Cannon ? 1.9f : Kind == TurretKind.Arc && kitHead ? 1.1f : 1.7f, accent, accent2, out var headMuzzle, out _);
            if (head != null)
            {
                NOMaterials.RoundPart(pitch, new Vector3(0f, -0.2f, -0.1f), new Vector3(twin ? 1.0f : 0.7f, 0.3f, 0.8f), metal);
                muzzles = new[] { headMuzzle };
                if (twin)
                {
                    // twin-linked guns on a shared cradle, firing alternately
                    head.transform.localPosition += Vector3.right * 0.32f;
                    var head2 = NOViewmodels.FromModel(pitch, headModel, 1.7f, accent, accent2, out var muzzle2, out _);
                    head2.transform.localPosition += Vector3.left * 0.32f;
                    muzzles = new[] { headMuzzle, muzzle2 };
                    NOMaterials.RoundPart(pitch, new Vector3(0f, 0.02f, -0.15f), new Vector3(0.5f, 0.22f, 0.5f), metal);
                    NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(0f, 0.15f, -0.15f), new Vector3(0.4f, 0.03f, 0.4f), glow);
                }
                if (Kind == TurretKind.Arc)
                {
                    var orb = NOMaterials.Part(PrimitiveType.Sphere, pitch, new Vector3(0f, 0.55f, 0.1f), Vector3.one * 0.28f, NOMaterials.Emissive(accent, 7f));
                    muzzles = new[] { orb.transform };
                    for (int i = 0; i < 2; i++) NOMaterials.Ring(pitch, new Vector3(0f, 0.55f, 0.1f), 0.32f + i * 0.14f, 0.03f, glow, 10, 0.5f);
                }
            }
            else switch (Kind)
            {
                case TurretKind.Gatling:
                    NOMaterials.Part(PrimitiveType.Cube, pitch, Vector3.zero, new Vector3(0.75f, 0.6f, 0.9f), metal);
                    NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(0f, 0.31f, -0.1f), new Vector3(0.5f, 0.04f, 0.5f), glow);
                    NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(0.42f, 0.05f, -0.1f), new Vector3(0.1f, 0.4f, 0.6f), steel);
                    NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(-0.42f, 0.05f, -0.1f), new Vector3(0.1f, 0.4f, 0.6f), steel);
                    spinner = new GameObject("Spinner").transform;
                    spinner.SetParent(pitch, false);
                    spinner.localPosition = new Vector3(0f, 0f, 0.5f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        NOMaterials.Part(PrimitiveType.Cylinder, spinner, new Vector3(Mathf.Cos(a) * 0.12f, Mathf.Sin(a) * 0.12f, 0.45f), new Vector3(0.07f, 0.45f, 0.07f), steel, new Vector3(90f, 0f, 0f));
                    }
                    NOMaterials.Part(PrimitiveType.Cylinder, spinner, new Vector3(0f, 0f, 0.1f), new Vector3(0.36f, 0.08f, 0.36f), brass, new Vector3(90f, 0f, 0f));
                    NOMaterials.Part(PrimitiveType.Cylinder, spinner, new Vector3(0f, 0f, 0.75f), new Vector3(0.34f, 0.04f, 0.34f), metal, new Vector3(90f, 0f, 0f));
                    muzzles = new[] { MakeMuzzle(spinner, new Vector3(0f, 0f, 0.95f)) };
                    break;
                case TurretKind.Cannon:
                    NOMaterials.Part(PrimitiveType.Cube, pitch, Vector3.zero, new Vector3(1.0f, 0.75f, 1.1f), metal);
                    NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(0f, 0.39f, -0.2f), new Vector3(0.7f, 0.04f, 0.5f), glow);
                    NOMaterials.Part(PrimitiveType.Cylinder, pitch, new Vector3(0f, 0.05f, 0.95f), new Vector3(0.36f, 0.6f, 0.36f), steel, new Vector3(90f, 0f, 0f));
                    NOMaterials.Part(PrimitiveType.Cylinder, pitch, new Vector3(0f, 0.05f, 1.5f), new Vector3(0.46f, 0.12f, 0.46f), brass, new Vector3(90f, 0f, 0f));
                    NOMaterials.Part(PrimitiveType.Cylinder, pitch, new Vector3(0.5f, 0.1f, 0f), new Vector3(0.3f, 0.35f, 0.3f), brass, new Vector3(90f, 0f, 0f));
                    NOMaterials.Part(PrimitiveType.Cylinder, pitch, new Vector3(-0.5f, 0.1f, 0f), new Vector3(0.3f, 0.35f, 0.3f), brass, new Vector3(90f, 0f, 0f));
                    muzzles = new[] { MakeMuzzle(pitch, new Vector3(0f, 0.05f, 1.65f)) };
                    break;
                default:
                    NOMaterials.Part(PrimitiveType.Cylinder, pitch, Vector3.zero, new Vector3(0.5f, 0.4f, 0.5f), metal);
                    NOMaterials.Part(PrimitiveType.Cylinder, pitch, new Vector3(0f, 0.55f, 0f), new Vector3(0.18f, 0.35f, 0.18f), brass);
                    for (int i = 0; i < 3; i++)
                        NOMaterials.Part(PrimitiveType.Cylinder, pitch, new Vector3(0f, 0.3f + i * 0.22f, 0f), new Vector3(0.62f - i * 0.12f, 0.03f, 0.62f - i * 0.12f), glow);
                    var orb = NOMaterials.Part(PrimitiveType.Sphere, pitch, new Vector3(0f, 1.05f, 0f), Vector3.one * 0.34f, NOMaterials.Emissive(accent, 7f));
                    muzzles = new[] { orb.transform };
                    break;
            }

            var lightGo = new GameObject("Turret Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = Vector3.up * 2.2f;
            topLight = lightGo.AddComponent<Light>();
            topLight.color = accent;
            topLight.range = 6f;
            topLight.intensity = 1.2f;
            topLight.shadows = LightShadows.None; topLight.renderMode = LightRenderMode.ForceVertex;

            levelPips = new GameObject("Level Pips").transform;
            levelPips.SetParent(root, false);
            RebuildPips();

            hpBar = new GameObject("Turret HP").transform;
            hpBar.SetParent(root, false);
            hpBar.localPosition = Vector3.up * 2.6f;
            NOMaterials.Part(PrimitiveType.Quad, hpBar, Vector3.zero, new Vector3(1.4f, 0.1f, 1f), NOMaterials.Emissive(new Color(0.04f, 0.04f, 0.05f), 1f));
            hpFill = new GameObject("Fill").transform;
            hpFill.SetParent(hpBar, false);
            hpFill.localPosition = new Vector3(-0.7f, 0f, -0.01f);
            NOMaterials.Part(PrimitiveType.Quad, hpFill, new Vector3(0.7f, 0f, 0f), new Vector3(1.4f, 0.07f, 1f), NOMaterials.Emissive(new Color(0.2f, 1f, 0.5f), 2.5f));
            hpBar.gameObject.SetActive(false);

            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.gameObject.layer = NOLayers.Turret;
                if (r.transform.IsChildOf(hpBar)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            transform.localScale = Vector3.one * 0.01f;
            spawnAnim = 0f;
        }

        float spawnAnim = 1f;

        static Transform MakeMuzzle(Transform parent, Vector3 pos)
        {
            var m = new GameObject("Muzzle").transform;
            m.SetParent(parent, false);
            m.localPosition = pos;
            return m;
        }

        void RebuildPips()
        {
            for (int i = levelPips.childCount - 1; i >= 0; i--) Destroy(levelPips.GetChild(i).gameObject);
            var mat = NOMaterials.Emissive(NOTurretStats.Colors[(int)Kind], 5f);
            for (int i = 0; i < Level; i++)
            {
                float a = (i - (Level - 1) * 0.5f) * 22f;
                NOMaterials.Part(PrimitiveType.Cube, levelPips, Quaternion.Euler(0f, a + 180f, 0f) * new Vector3(0f, 0.35f, 0.97f), new Vector3(0.14f, 0.1f, 0.06f), mat, new Vector3(0f, a + 180f, 0f));
            }
        }

        public void Upgrade(int cost)
        {
            Level++;
            invested += cost;
            MaxHealth *= 1.25f;
            Health = MaxHealth;
            RebuildPips();
            topLight.intensity = 1.2f + Level * 0.5f;
            transform.localScale = Vector3.one * (1f + (Level - 1) * 0.08f);
            NOFx.Instance.Burst(transform.position + Vector3.up, NOTurretStats.Colors[(int)Kind], 30);
            AddLevelParts(Level);
        }

        // ---------------------------------------------------------------- visual tiers
        readonly List<(Transform t, Vector3 scale)> popping = new List<(Transform, Vector3)>();
        float popTime = 1f;
        Transform halo;

        void AddLevelParts(int level)
        {
            Color accent = NOTurretStats.Colors[(int)Kind];
            var glow = NOMaterials.Emissive(accent, 5f + level);
            var plate = NOMaterials.Lit(NOMaterials.DarkSteel, 0.85f, 0.7f);
            var brass = NOMaterials.Lit(NOMaterials.Brass, 0.9f, 0.6f);
            var added = new List<GameObject>();
            if (level == 2)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    added.Add(NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(0.52f * s, 0.05f, 0.05f), new Vector3(0.12f, 0.6f, 0.95f), plate));
                    added.Add(NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(0.59f * s, 0.05f, 0.05f), new Vector3(0.02f, 0.42f, 0.75f), glow));
                }
                added.Add(NOMaterials.Ring(transform, Vector3.up * 0.55f, 1.05f, 0.07f, glow, 16, 0.6f).gameObject);
                added.Add(NOMaterials.Part(PrimitiveType.Cylinder, yaw, new Vector3(0f, -0.12f, 0f), new Vector3(1.35f, 0.06f, 1.35f), brass));
            }
            else if (level >= 3)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    added.Add(NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(0.66f * s, 0.4f, -0.25f), new Vector3(0.06f, 0.55f, 0.65f), plate, new Vector3(0f, 0f, -28f * s)));
                    added.Add(NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(0.78f * s, 0.62f, -0.25f), new Vector3(0.03f, 0.2f, 0.6f), glow, new Vector3(0f, 0f, -28f * s)));
                }
                added.Add(NOMaterials.Part(PrimitiveType.Cube, pitch, new Vector3(-0.28f, 0.7f, -0.4f), new Vector3(0.03f, 0.75f, 0.03f), plate));
                added.Add(NOMaterials.Part(PrimitiveType.Sphere, pitch, new Vector3(-0.28f, 1.1f, -0.4f), Vector3.one * 0.09f, NOMaterials.Emissive(NOMaterials.Red, 9f)));
                halo = NOMaterials.Ring(transform, Vector3.up * 2.35f, 0.65f, 0.05f, glow, 12, 0.5f);
                added.Add(halo.gameObject);
                for (int i = 0; i < 4; i++)
                {
                    float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                    added.Add(NOMaterials.Part(PrimitiveType.Cube, transform, new Vector3(Mathf.Cos(a) * 1.05f, 0.35f, Mathf.Sin(a) * 1.05f), new Vector3(0.12f, 0.55f, 0.12f), glow, new Vector3(0f, -i * 90f, 12f)));
                }
                if (topLight != null) topLight.range = 8f;
            }
            foreach (var go in added)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.gameObject.layer = NOLayers.Turret; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                popping.Add((go.transform, go.transform.localScale));
                go.transform.localScale = Vector3.zero;
            }
            popTime = 0f;
            NOAudio.Instance.PlayAt(NOConfig.Instance.build, transform.position, 0.8f, 1.3f, 1f, 40f);
        }

        // ---------------------------------------------------------------- construction
        public bool Constructing => buildProgress < 1f;
        public float BuildProgress => buildProgress;
        float buildProgress = 1f, buildTime = 1f, buildTop = 2.4f, buildSfx;
        readonly List<(Renderer r, Material[] mats, float h)> buildParts = new List<(Renderer, Material[], float)>();
        Material buildHolo;
        Transform scanRing;

        public void BeginConstruction(float time)
        {
            buildTime = time;
            buildProgress = 0f;
            spawnAnim = 1f;
            transform.localScale = Vector3.one;
            buildHolo = NOMaterials.AdditiveInstance(new Color(0.25f, 0.95f, 1f, 0.45f));
            buildParts.Clear();
            buildTop = 0.1f;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (hpBar != null && r.transform.IsChildOf(hpBar)) continue;
                float h = r.bounds.center.y - transform.position.y;
                buildTop = Mathf.Max(buildTop, r.bounds.max.y - transform.position.y);
                buildParts.Add((r, r.sharedMaterials, h));
                r.enabled = false;
            }
            buildParts.Sort((a, b) => a.h.CompareTo(b.h));
            scanRing = NOMaterials.Ring(transform, Vector3.zero, 1.25f, 0.06f, NOMaterials.Emissive(new Color(0.3f, 1f, 1f), 6f), 20, 0.6f);
            if (topLight != null) topLight.enabled = false;
        }

        void UpdateConstruction(float dt)
        {
            buildProgress = Mathf.Min(1f, buildProgress + dt / buildTime);
            float h = buildTop * buildProgress;
            foreach (var (r, mats, ph) in buildParts)
            {
                if (r == null) continue;
                bool shown = ph <= h + 0.25f;
                r.enabled = shown;
                if (!shown) continue;
                bool solid = ph <= h - 0.35f || buildProgress >= 1f;
                if (solid && r.sharedMaterials[0] == buildHolo) r.sharedMaterials = mats;
                else if (!solid && r.sharedMaterials[0] != buildHolo)
                {
                    var holo = new Material[mats.Length];
                    for (int i = 0; i < holo.Length; i++) holo[i] = buildHolo;
                    r.sharedMaterials = holo;
                }
            }
            buildHolo.SetColor("_TintColor", new Color(0.25f, 0.95f, 1f, 0.3f + 0.2f * Mathf.Sin(Time.time * 12f)));
            if (scanRing != null)
            {
                scanRing.localPosition = Vector3.up * h;
                scanRing.Rotate(0f, 180f * dt, 0f);
            }
            buildSfx -= dt;
            if (buildSfx <= 0f)
            {
                buildSfx = 0.12f;
                Vector3 p = transform.position + Vector3.up * h + Random.insideUnitSphere * 0.8f;
                NOFx.Instance.Burst(p, new Color(0.4f, 1f, 1f), 3);
                if (Random.value < 0.3f) NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.impactWorld), p, 0.25f, Random.Range(1.2f, 1.6f), 1f, 25f);
            }
            if (buildProgress >= 1f)
            {
                foreach (var (r, mats, _) in buildParts) if (r != null) { r.enabled = true; r.sharedMaterials = mats; }
                if (scanRing != null) Destroy(scanRing.gameObject);
                if (topLight != null) topLight.enabled = true;
                NOFx.Instance.Burst(transform.position + Vector3.up * 1.2f, NOTurretStats.Colors[(int)Kind], 40);
                NOFx.Instance.FlashLight(transform.position + Vector3.up * 1.5f, NOTurretStats.Colors[(int)Kind], 4f, 8f, 0.3f);
                NOAudio.Instance.PlayAt(NOConfig.Instance.uiBuy, transform.position, 0.9f, 1f, 1f, 40f);
                NOUI.Instance.Toast($"{NOTurretStats.Names[(int)Kind]} 가동!", NOTurretStats.Colors[(int)Kind]);
            }
        }

        public void RepairFull() => Health = MaxHealth;
        public bool Overdriven => overdrive > 0f;

        void Update()
        {
            if (overdrive > 0f) overdrive -= Time.deltaTime;
            if (preview)
            {
                if (yaw != null) yaw.Rotate(0f, 35f * NOTime.Delta, 0f);
                if (spinner != null) spinner.Rotate(0f, 0f, 200f * NOTime.Delta, Space.Self);
                return;
            }
            UpdateLive();
        }

        float damageFx, recoil;

        void UpdateLive()
        {
            if (popTime < 1f)
            {
                popTime = Mathf.Min(1f, popTime + Time.deltaTime * 2.5f);
                float t = popTime - 1f;
                float ease = 1f + 2.4f * t * t * t + 1.4f * t * t;
                foreach (var (tr, sc) in popping) if (tr != null) tr.localScale = sc * ease;
                if (popTime >= 1f) popping.Clear();
            }
            if (halo != null) halo.Rotate(0f, 90f * Time.deltaTime, 0f);
            if (Constructing && !IsDestroyed)
            {
                UpdateConstruction(Time.deltaTime);
                return;
            }
            if (pitch != null)
            {
                recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * (Kind == TurretKind.Cannon ? 3f : 12f));
                pitch.localPosition = Vector3.up * 0.45f - pitch.localRotation * Vector3.forward * recoil * (Kind == TurretKind.Cannon ? 0.35f : 0.08f);
            }
            if (!IsDestroyed && Health < MaxHealth * 0.45f)
            {
                damageFx -= Time.deltaTime;
                if (damageFx <= 0f)
                {
                    damageFx = Random.Range(0.15f, 0.45f);
                    NOFx.Instance.Impact(transform.position + Vector3.up * Random.Range(0.8f, 1.6f) + Random.insideUnitSphere * 0.4f, Vector3.up, false);
                }
            }
            if (IsDestroyed) return;
            float dt = Time.deltaTime;
            if (spawnAnim < 1f)
            {
                spawnAnim = Mathf.Min(1f, spawnAnim + dt * 2.5f);
                float s = Mathf.Sin(spawnAnim * Mathf.PI * 0.5f) * (1f + (Level - 1) * 0.08f);
                transform.localScale = Vector3.one * Mathf.Max(0.01f, s);
            }
            cooldown -= dt;
            retarget -= dt;
            if (retarget <= 0f || target == null || target.IsDead)
            {
                retarget = 0.25f;
                target = FindTarget();
            }

            if (spinner != null) spinner.Rotate(0f, 0f, (target != null ? 900f : 60f) * dt, Space.Self);

            if (target != null)
            {
                Vector3 aim = target.AimPoint;
                Vector3 flat = aim - yaw.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f) yaw.rotation = Quaternion.RotateTowards(yaw.rotation, Quaternion.LookRotation(flat), 360f * dt);
                Vector3 local = yaw.InverseTransformPoint(aim);
                float p = -Mathf.Atan2(local.y - pitch.localPosition.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
                if (Kind != TurretKind.Arc) pitch.localRotation = Quaternion.RotateTowards(pitch.localRotation, Quaternion.Euler(Mathf.Clamp(p, -60f, 40f), 0f, 0f), 240f * dt);

                if (cooldown <= 0f && Vector3.Angle(yaw.forward, flat) < 12f) Fire();
            }
            else
            {
                yaw.Rotate(0f, 20f * dt, 0f);
            }

            if (hpBar.gameObject.activeSelf)
            {
                hpBar.rotation = Quaternion.LookRotation(hpBar.position - NOGame.Instance.Player.Cam.transform.position);
                hpFill.localScale = new Vector3(Mathf.Max(0.001f, Health / MaxHealth), 1f, 1f);
                if (Time.time - lastHit > 5f && Health >= MaxHealth * 0.99f) hpBar.gameObject.SetActive(false);
            }
        }

        static readonly NOEnemy[] candidates = new NOEnemy[128];

        NOEnemy FindTarget()
        {
            var game = NOGame.Instance;
            float range = Range;
            NOEnemy best = null;
            float bestScore = float.MaxValue;
            Vector3 corePos = game.Arena.CorePosition;
            Vector3 origin = muzzles[0].position;
            int n = NOSpatialGrid.Query(origin, range, candidates);
            for (int i = 0; i < n; i++)
            {
                var e = candidates[i];
                Vector3 aim = e.AimPoint;
                float d = Vector3.Distance(origin, aim);
                if (d > range) continue;
                // prioritize enemies closest to the core
                float score = (NOArena.IsMegacity ? d : Vector3.Distance(aim, corePos) + d * 0.3f) - (e.Kind == EnemyKind.Titan ? 8f : 0f);
                if (score >= bestScore) continue;
                if (Physics.Linecast(origin, aim, NOArena.FloorMask & ~(1 << NOLayers.Turret) & ~(1 << NOLayers.Enemy) & ~(1 << NOLayers.Horde), QueryTriggerInteraction.Ignore)) continue;
                bestScore = score;
                best = e;
            }
            return best;
        }

        void Fire()
        {
            cooldown = Interval;
            recoil = 1f;
            var cfg = NOConfig.Instance;
            Transform muzzle = muzzles[muzzleIndex++ % muzzles.Length];
            Color c = NOTurretStats.Colors[(int)Kind];
            switch (Kind)
            {
                case TurretKind.Gatling:
                {
                    Vector3 dir = (target.AimPoint - muzzle.position).normalized;
                    dir = Quaternion.Euler(Random.Range(-1.5f, 1.5f), Random.Range(-1.5f, 1.5f), 0f) * dir;
                    NODamage.TurretContext = true;
                    var hit = NOCombat.Hitscan(muzzle.position, dir, Range + 2f, Damage, Range, false, false);
                    NODamage.TurretContext = false;
                    NOFx.Instance.Tracer(muzzle.position, hit.end, c, 0.03f, 0.05f);
                    NOFx.Instance.MuzzleFlash(muzzle, c, 0.7f);
                    NOAudio.Instance.PlayAt(NOConfig.Pick(cfg.gatlingShots), muzzle.position, 0.22f, Random.Range(1.05f, 1.2f), 1f, 45f);
                    break;
                }
                case TurretKind.Cannon:
                {
                    Vector3 impact = target.AimPoint;
                    NOFx.Instance.Tracer(muzzle.position, impact, c, 0.14f, 0.12f);
                    NOFx.Instance.MuzzleFlash(muzzle, c, 1.6f);
                    NODamage.TurretContext = true;
                    NOCombat.Explode(impact, 3f, Damage, false);
                    NODamage.TurretContext = false;
                    NOAudio.Instance.PlayAt(NOConfig.Pick(cfg.cannonShots), muzzle.position, 0.55f, Random.Range(0.9f, 1f), 1f, 60f);
                    pitch.localPosition -= pitch.forward * 0.0f;
                    break;
                }
                default:
                {
                    Vector3 from = muzzle.position;
                    NOEnemy current = target;
                    var hitSet = NOScratch.RentSet();
                    int chains = 2 + Level;
                    float dmg = Damage;
                    for (int i = 0; i < chains && current != null; i++)
                    {
                        hitSet.Add(current);
                        NOFx.Instance.Lightning(from, current.AimPoint, c);
                        current.Slow(1.2f);
                        NODamage.TurretContext = true;
                        current.TakeDamage(dmg, current.AimPoint, (current.AimPoint - from).normalized, false, false);
                        NODamage.TurretContext = false;
                        from = current.AimPoint;
                        dmg *= 0.8f;
                        current = NextChain(from, hitSet);
                    }
                    NOScratch.Return(hitSet);
                    NOAudio.Instance.PlayAt(cfg.arcZap, muzzle.position, 0.45f, Random.Range(0.9f, 1.15f), 1f, 45f);
                    break;
                }
            }
        }

        static readonly NOEnemy[] chainBuf = new NOEnemy[64];

        static NOEnemy NextChain(Vector3 from, System.Collections.Generic.HashSet<NOEnemy> exclude)
        {
            NOEnemy best = null;
            float bestD = 7f;
            int n = NOSpatialGrid.Query(from, 7f, chainBuf);
            for (int i = 0; i < n; i++)
            {
                var e = chainBuf[i];
                if (exclude.Contains(e)) continue;
                float d = Vector3.Distance(from, e.AimPoint);
                if (d < bestD)
                {
                    bestD = d;
                    best = e;
                }
            }
            return best;
        }

        // client copy: fires cosmetically at replicas (no damage leaves the machine), health comes from the host
        public bool Replica { get; private set; }
        public void MarkReplica() => Replica = true;
        public void SetHealth01(float v)
        {
            float before = Health;
            Health = Mathf.Clamp01(v) * MaxHealth;
            if (Health < before - 0.5f) { lastHit = Time.time; hpBar.gameObject.SetActive(true); }
        }

        public void TakeDamage(float amount)
        {
            if (IsDestroyed || Replica) return;
            Health -= amount;
            lastHit = Time.time;
            NOFx.Instance.Impact(transform.position + Vector3.up * 1.2f, Vector3.up, false);
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.impactWorld), transform.position, 0.5f, 0.7f, 1f, 30f);
            hpBar.gameObject.SetActive(true);
            if (Health <= 0f)
            {
                IsDestroyed = true;
                NOCombat.Explode(transform.position + Vector3.up, 3f, 0f, false);
                NOUI.Instance.Toast($"{NOTurretStats.Names[(int)Kind]} 파괴됨!", NOUI.Red);
                NOComms.Instance?.OnTurretDestroyed();
                pad.OnTurretDestroyed();
                Remove();
            }
        }

        public void Remove()
        {
            NOGame.Instance.Turrets.Remove(this);
            Destroy(gameObject);
        }
    }
}
