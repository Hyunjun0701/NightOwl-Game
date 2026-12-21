using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace NightOwl
{
    // Risk/reward altars (Megabonk shrine variety). Host / single player only.
    //  Challenge altar (鬼): summons an elite squad around the altar; kill them all for a golden chest + EXP burst.
    //  Greed altar (貪): for the rest of the wave loot drops x1.6, but a pack of extra infected rises around you.
    public class NOAltars : MonoBehaviour
    {
        public static NOAltars Instance { get; private set; }
        public enum Kind { Challenge, Greed }

        class Altar
        {
            public Kind kind;
            public Transform t, crystal;
            public Vector3 pos;
            public bool used;
            public float hold;
            public readonly List<NOEnemy> squad = new List<NOEnemy>();
            public bool active;
        }

        readonly List<Altar> altars = new List<Altar>();
        static readonly HashSet<NOEnemy> challengeEnemies = new HashSet<NOEnemy>();
        public static bool IsChallengeEnemy(NOEnemy e) => challengeEnemies.Contains(e);
        public static float LootMult { get; private set; } = 1f;
        const float Radius = 2.6f, HoldTime = 0.9f;
        static readonly Color ChallengeColor = new Color(1f, 0.2f, 0.25f), GreedColor = new Color(1f, 0.78f, 0.2f);

        void Awake() => Instance = this;

        void Start()
        {
            challengeEnemies.Clear();
            LootMult = 1f;
            NOGame.Instance.StateChanged += OnState;
            if (Net.NONetSession.IsClient) return;
            Place(Kind.Challenge, 3);
            Place(Kind.Greed, 2);
            // static-batch the stone parts only (spinning crystals and the TMP glyph stay dynamic)
            var root = new GameObject("Altars").transform;
            var parts = new List<GameObject>();
            foreach (var a in altars)
            {
                a.t.SetParent(root, true);
                foreach (var mf in a.t.GetComponentsInChildren<MeshFilter>())
                    if (mf.transform != a.crystal && mf.GetComponent<TMPro.TMP_Text>() == null) parts.Add(mf.gameObject);
            }
            if (parts.Count > 0) StaticBatchingUtility.Combine(parts.ToArray(), root.gameObject);
        }

        void OnState(GameState s)
        {
            if (s == GameState.Ready || s == GameState.Cleared)
            {
                LootMult = 1f;
                foreach (var a in altars) { a.used = false; a.active = false; a.squad.Clear(); }
            }
        }

        void Place(Kind kind, int count)
        {
            var game = NOGame.Instance;
            Vector3 core = game.Arena != null ? game.Arena.CorePosition : Vector3.zero;
            int placed = 0, guard = 0;
            while (placed < count && guard++ < 400)
            {
                var probe = new Vector3(Random.Range(-85f, 85f), 0.5f, Random.Range(-85f, 85f));
                if (!NavMesh.SamplePosition(probe, out var hit, 3f, NavMesh.AllAreas)) continue;
                Vector3 q = hit.position;
                if ((q - core).sqrMagnitude < 26f * 26f) continue;
                if (NavMesh.FindClosestEdge(q, out var edge, NavMesh.AllAreas) && edge.distance < 3.2f) continue;
                bool crowded = false;
                foreach (var o in altars) if ((o.pos - q).sqrMagnitude < 40f * 40f) { crowded = true; break; }
                if (crowded) continue;
                altars.Add(Build(kind, q));
                placed++;
            }
        }

        Altar Build(Kind kind, Vector3 pos)
        {
            Color c = kind == Kind.Challenge ? ChallengeColor : GreedColor;
            var root = new GameObject(kind == Kind.Challenge ? "Challenge Altar" : "Greed Altar").transform;
            root.position = pos;
            var stone = NOMaterials.Lit(new Color(0.06f, 0.065f, 0.08f), 0.6f, 0.55f);
            var trim = NOMaterials.Lit(kind == Kind.Greed ? new Color(0.55f, 0.4f, 0.12f) : new Color(0.3f, 0.06f, 0.07f), 0.85f, 0.65f);
            var glow = NOMaterials.Emissive(c, 3.5f);
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.12f, 0f), new Vector3(3.2f, 0.12f, 3.2f), stone);
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.3f, 0f), new Vector3(2.2f, 0.08f, 2.2f), trim);
            NOMaterials.Ring(root, new Vector3(0f, 0.26f, 0f), 1.65f, 0.07f, glow, 24, 0.6f);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 1.4f, 0f), new Vector3(0.7f, 2.2f, 0.7f), stone, new Vector3(0f, 45f, 0f));
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 2.55f, 0f), new Vector3(0.82f, 0.12f, 0.82f), trim, new Vector3(0f, 45f, 0f));
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 45f;
                var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                NOMaterials.Part(PrimitiveType.Cube, root, d * 0.36f + Vector3.up * 1.4f, new Vector3(0.05f, 1.9f, 0.05f), glow, new Vector3(0f, a, 0f));
            }
            // floating cut gem (Quaternius CC0) in a glassy glowing crystal of the altar colour
            var gemMat = new Material(NOMaterials.Lit(c * 0.5f, 0.1f, 0.95f)) { name = "Altar Gem" };
            gemMat.EnableKeyword("_EMISSION");
            gemMat.SetColor("_EmissionColor", c * 1.6f);
            gemMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            var crystal = NOModels.Spawn(kind == Kind.Greed ? "GemBlue" : "GemPink", root, 0.75f, new Vector3(0f, 3.3f, 0f), Quaternion.identity, false, m => gemMat);
            if (crystal == null) crystal = NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 3.3f, 0f), new Vector3(0.45f, 0.45f, 0.45f), glow, new Vector3(45f, 0f, 45f)).transform;
            // headless runs have no glyph atlas for the CJK fallback (TMP throws every frame)
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
            var label = new GameObject("Glyph").AddComponent<TMPro.TextMeshPro>();
            label.transform.SetParent(root, false);
            label.transform.localPosition = new Vector3(0f, 1.6f, -0.52f);
            label.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            label.font = NOUI.Font;
            label.text = kind == Kind.Challenge ? "鬼" : "貪";
            label.fontSize = 6f;
            label.color = c;
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(2f, 2f);
            }
            var l = new GameObject("Altar Light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = Vector3.up * 3f;
            l.color = c; l.range = 9f; l.intensity = 2f; l.renderMode = LightRenderMode.ForceVertex;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var col = r.GetComponent<Collider>();
                if (col != null && r.transform != root.GetChild(3)) Destroy(col);
            }
            return new Altar { kind = kind, t = root, crystal = crystal, pos = pos };
        }

        // ---- co-op replication
        public void WriteNet(Net.NetWriter w)
        {
            w.Byte((byte)altars.Count);
            foreach (var a in altars)
            {
                w.Byte((byte)a.kind);
                w.Pos(a.pos);
                w.Bool(a.used);
            }
        }

        public static void ReadNet(ref Net.NetReader r)
        {
            int n = r.Byte();
            var inst = Instance;
            for (int i = 0; i < n; i++)
            {
                var kind = (Kind)r.Byte();
                Vector3 pos = r.Pos();
                bool used = r.Bool();
                if (inst == null) continue;
                if (i >= inst.altars.Count) inst.altars.Add(inst.Build(kind, pos));
                inst.altars[i].used = used;
                inst.altars[i].hold = 0f;
            }
        }

        public void HostActivate(ushort index)
        {
            if (index >= altars.Count || NOGame.Instance.State != GameState.Wave) return;
            var a = altars[index];
            if (!a.used) Activate(a);
        }

        void Update()
        {
            var game = NOGame.Instance;
            if (game == null || game.Paused) return;
            float dt = Time.deltaTime;
            if (Net.NONetSession.IsClient)
            {
                var me = game.Player;
                Vector3 mp = me != null ? me.transform.position : Vector3.zero;
                for (int i = 0; i < altars.Count; i++)
                {
                    var a = altars[i];
                    a.crystal.Rotate(0f, (a.used ? 20f : 90f) * dt, 0f, Space.World);
                    a.crystal.gameObject.SetActive(!a.used);
                    bool nearMe = me != null && !me.IsDead && game.State == GameState.Wave && !a.used && (a.pos - mp).sqrMagnitude < Radius * Radius;
                    if (nearMe && NOInput.InteractHeld)
                    {
                        a.hold += dt;
                        if (a.hold >= HoldTime) { a.used = true; Net.NONetSession.Instance?.SendInteract(1, (ushort)i); }
                    }
                    else a.hold = 0f;
                }
                return;
            }
            var player = game.Player;
            Vector3 pp = player != null ? player.transform.position : Vector3.zero;
            bool wave = game.State == GameState.Wave;
            foreach (var a in altars)
            {
                a.crystal.Rotate(0f, (a.used ? 20f : 90f) * dt, 0f, Space.World);
                a.crystal.localPosition = new Vector3(0f, 3.3f + Mathf.Sin(Time.time * 2f + a.pos.x) * 0.12f, 0f);
                a.crystal.gameObject.SetActive(!a.used || a.active);
                if (a.active && a.kind == Kind.Challenge) TickChallenge(a);
                if (a.used || player == null || player.IsDead || !wave) { a.hold = 0f; continue; }
                bool near = (a.pos - pp).sqrMagnitude < Radius * Radius && Mathf.Abs(a.pos.y - pp.y) < 2.5f;
                if (near && NOInput.InteractHeld)
                {
                    a.hold += dt;
                    if (a.hold >= HoldTime) Activate(a);
                }
                else a.hold = 0f;
            }
        }

        void Activate(Altar a)
        {
            var game = NOGame.Instance;
            a.used = true;
            a.hold = 0f;
            if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastWorld(Net.NONetSession.WorldAltars);
            int wave = Mathf.Max(1, game.WaveIndex + 1);
            float hs = game.CurrentWave != null ? game.CurrentWave.healthScale : 1f;
            NOFx.Instance.Shockwave(a.pos, 8f, a.kind == Kind.Challenge ? ChallengeColor : GreedColor);
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.titanRoars) ?? NOConfig.Instance.enemyGrowl, a.pos, 0.9f, 1.2f, 1f, 50f);
            if (a.kind == Kind.Challenge)
            {
                a.active = true;
                var kinds = new[] { EnemyKind.Bruiser, EnemyKind.Runner, EnemyKind.Leaper, EnemyKind.Shielder };
                int n = 3 + Mathf.Min(3, wave / 3);
                for (int i = 0; i < n; i++)
                {
                    float ang = i * Mathf.PI * 2f / n;
                    Vector3 p = a.pos + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 7f;
                    if (!NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) continue;
                    var e = game.SpawnAt(kinds[i % kinds.Length], hit.position, hs * 1.5f, (EnemyAffix)(1 << (i % 3)));
                    if (e == null) continue;
                    a.squad.Add(e);
                    challengeEnemies.Add(e);
                }
                NOUI.Instance.Banner("도전 제단", $"엘리트 {a.squad.Count}체를 처치하면 황금 상자!", ChallengeColor);
            }
            else
            {
                LootMult = Mathf.Min(2.5f, LootMult + 0.6f);
                NOQuests.RunGreed++;
                for (int i = 0; i < 8 + wave * 2; i++) game.SpawnEnemy(i % 3 == 0 ? EnemyKind.Runner : EnemyKind.Walker, Gate.North, hs);
                NOUI.Instance.Banner("탐욕 제단", $"이번 웨이브 전리품 ×{LootMult:0.0}, 대신 무리가 몰려온다", GreedColor);
                NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(Rarity.Epic), 0.7f, 0.9f);
            }
        }

        void TickChallenge(Altar a)
        {
            for (int i = a.squad.Count - 1; i >= 0; i--)
                if (a.squad[i] == null || a.squad[i].IsDead) { challengeEnemies.Remove(a.squad[i]); a.squad.RemoveAt(i); }
            if (a.squad.Count > 0) return;
            a.active = false;
            NOQuests.RunChallenges++;
            var game = NOGame.Instance;
            int wave = Mathf.Max(1, game.WaveIndex + 1);
            NOExploration.Instance?.DropEliteChest(a.pos + a.t.forward * 2.2f, true);
            for (int i = 0; i < 10; i++)
            {
                float ang = i * 0.628f;
                NOPickup.Spawn(a.pos + new Vector3(Mathf.Cos(ang) * 1.6f, 1.2f, Mathf.Sin(ang) * 1.6f), PickupKind.Exp, 15 + wave * 5);
            }
            NOUI.Instance.Banner("도전 성공", "황금 상자 획득!", NORarity.ColorOf(Rarity.Legendary));
            NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(Rarity.Legendary), 0.8f, 1f);
        }

        // autotest: position of the first unused altar of a kind, and a forced activation
        public bool DebugFind(Kind kind, out Vector3 pos, out Vector3 fwd)
        {
            foreach (var a in altars)
                if (a.kind == kind && !a.used) { pos = a.pos; fwd = a.t.forward; return true; }
            pos = fwd = Vector3.zero;
            return false;
        }

        public void DebugActivate(Kind kind)
        {
            foreach (var a in altars)
                if (a.kind == kind && !a.used) { Activate(a); return; }
        }

        public int ActiveChallenges { get { int n = 0; foreach (var a in altars) if (a.active) n++; return n; } }

        // HUD hooks
        public string PromptNear(Vector3 p)
        {
            if (NOGame.Instance.State != GameState.Wave) return null;
            foreach (var a in altars)
            {
                if (a.used || (a.pos - p).sqrMagnitude > Radius * Radius) continue;
                return a.kind == Kind.Challenge
                    ? "<color=#FF5060>[E] 길게 · 도전 제단</color>   <color=#FFB0B0>엘리트 소환 → 처치 시 황금 상자</color>"
                    : "<color=#FFC433>[E] 길게 · 탐욕 제단</color>   <color=#FFE0A0>전리품 ×1.6 · 적 대량 출현</color>";
            }
            return null;
        }

        public void CollectPois(List<(Vector3 pos, string label, Color color)> into)
        {
            if (NOGame.Instance.State != GameState.Wave) return;
            foreach (var a in altars)
                if (!a.used) into.Add((a.pos + Vector3.up * 3.8f, a.kind == Kind.Challenge ? "CHALLENGE" : "GREED", a.kind == Kind.Challenge ? ChallengeColor : GreedColor));
        }
    }
}
