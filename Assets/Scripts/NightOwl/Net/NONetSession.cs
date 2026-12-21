using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightOwl.Net
{
    public enum NetRole { Offline, Host, Client }

    public enum NetMsg : byte
    {
        Hello = 1,          // C->H  name, class
        Welcome,            // H->C  slot, seed, mode
        Roster,             // H->C  every player's slot / name / class
        PlayerState,        // any   pose of one player (host relays)
        EnemySnap,          // H->C  batched enemy states
        EnemyGone,          // H->C  enemy died / despawned
        Hit,                // C->H  client damaged an enemy
        GameState,          // H->C  director state, core, economy
        DamagePlayer,       // H->C  an enemy hit that client's player
        LootSpawn,          // H->C  id, kind, pos, amount
        LootTake,           // C->H  client touched a drop
        LootGone,           // H->C  drop collected / expired
        Grant,              // H->C  reward for this client (exp / hp / ammo / grenade)
        BuyReq,             // C->H  shop item index + price
        BuyResult,          // H->C  item index, ok
        TurretReq,          // C->H  pad, op, kind, build-time multiplier
        TurretEvent,        // H->C  pad, op, kind, level, build time
        TurretHp,           // H->C  hp of every built turret
        Revive,             // any   revive the player in slot N (host relays)
        Fx,                 // H->C  world effect (boss telegraph / shockwave)
        World,              // H->C  interactables: altars / breakable props / chests
        Interact,           // C->H  break prop / activate altar / open chest
        ChestPrize,         // H->C  the item a client's chest rolled
        Ping,               // any   squad ping (host relays)
    }

    public enum TurretOp : byte { Build, Upgrade, Sell, Destroyed }

    public struct RemotePose
    {
        public Vector3 pos;
        public float yaw, pitch;
        public byte flags;       // 1 dead, 2 firing, 4 aiming
        public byte weapon;
    }

    // Host-authoritative co-op session (max 4 players). The host runs the full simulation;
    // clients render replicated enemies, simulate only their own player and send hit requests.
    public class NONetSession : MonoBehaviour
    {
        public static NONetSession Instance { get; private set; }
        public static NetRole Role { get; private set; } = NetRole.Offline;
        public static bool IsHost => Role == NetRole.Host;
        public static bool IsClient => Role == NetRole.Client;
        public static bool Online => Role != NetRole.Offline;

        public const int MaxPlayers = 4;
        public const ushort DefaultPort = 7777;
        const float SnapInterval = 1f / 15f, PoseInterval = 1f / 20f, StateInterval = 0.25f;

        INetTransport transport;
        readonly List<NetEvent> events = new List<NetEvent>();
        readonly NetWriter w = new NetWriter();
        // message dispatch table: type -> handler (connection, reader)
        readonly Dictionary<NetMsg, Action<int, NetReader>> handlers = new Dictionary<NetMsg, Action<int, NetReader>>();

        // host: connection -> slot ; client: my slot
        readonly Dictionary<int, byte> slotOf = new Dictionary<int, byte>();
        readonly string[] names = new string[MaxPlayers];
        readonly PlayerClass[] classes = new PlayerClass[MaxPlayers];
        readonly bool[] present = new bool[MaxPlayers];
        readonly NORemotePlayer[] avatars = new NORemotePlayer[MaxPlayers];
        public byte LocalSlot { get; private set; }
        int hostConnection = -1;
        float snapTimer, poseTimer, stateTimer;
        public int ConnectedClients => slotOf.Count;
        public int SnapshotsReceived { get; private set; }
        public int HitsReceived { get; private set; }

        // shown above your head to teammates (never the OS account name)
        public static string Nickname
        {
            get
            {
                string n = PlayerPrefs.GetString("no.nick", "");
                if (string.IsNullOrEmpty(n))
                {
                    n = "OWL-" + UnityEngine.Random.Range(100, 1000);
                    PlayerPrefs.SetString("no.nick", n);
                }
                return n;
            }
            set => PlayerPrefs.SetString("no.nick", value);
        }

        public NORemotePlayer Avatar(int slot) => slot >= 0 && slot < MaxPlayers ? avatars[slot] : null;

        public static NONetSession Create(NetRole role)
        {
            var go = new GameObject("NightOwl Net Session");
            var s = go.AddComponent<NONetSession>();
            Role = role;
            return s;
        }

        void Awake()
        {
            Instance = this;
            handlers[NetMsg.Hello] = OnHello;
            handlers[NetMsg.Welcome] = OnWelcome;
            handlers[NetMsg.Roster] = OnRoster;
            handlers[NetMsg.PlayerState] = OnPlayerState;
            handlers[NetMsg.EnemySnap] = OnEnemySnap;
            handlers[NetMsg.EnemyGone] = OnEnemyGone;
            handlers[NetMsg.Hit] = OnHit;
            handlers[NetMsg.GameState] = OnGameState;
            handlers[NetMsg.DamagePlayer] = OnDamagePlayer;
            handlers[NetMsg.LootSpawn] = OnLootSpawn;
            handlers[NetMsg.LootTake] = OnLootTake;
            handlers[NetMsg.LootGone] = OnLootGone;
            handlers[NetMsg.Grant] = OnGrant;
            handlers[NetMsg.BuyReq] = OnBuyReq;
            handlers[NetMsg.BuyResult] = OnBuyResult;
            handlers[NetMsg.TurretReq] = OnTurretReq;
            handlers[NetMsg.TurretEvent] = OnTurretEvent;
            handlers[NetMsg.TurretHp] = OnTurretHp;
            handlers[NetMsg.Revive] = OnRevive;
            handlers[NetMsg.Fx] = OnFx;
            handlers[NetMsg.World] = OnWorld;
            handlers[NetMsg.Interact] = OnInteract;
            handlers[NetMsg.ChestPrize] = OnChestPrize;
            handlers[NetMsg.Ping] = OnPing;
        }

        public string LocalName => names[LocalSlot] ?? "";

        public void SendPing(Vector3 pos, byte kind)
        {
            w.Begin(NetMsg.Ping);
            w.Byte(LocalSlot);
            w.Byte(kind);
            w.Pos(pos);
            if (IsHost) SendAll(NetChannel.Reliable);
            else if (hostConnection >= 0) SendTo(hostConnection, NetChannel.Reliable);
        }

        void OnPing(int conn, NetReader r)
        {
            byte slot = r.Byte();
            byte kind = r.Byte();
            Vector3 pos = r.Pos();
            NOPing.Instance?.Place(pos, (NOPing.Kind)kind, names[slot] ?? "");
            NOPing.Received++;
            if (IsHost)
            {
                // relay to everyone else
                w.Begin(NetMsg.Ping);
                w.Byte(slot);
                w.Byte(kind);
                w.Pos(pos);
                SendAll(NetChannel.Reliable, conn);
            }
        }

        // ---- interactables (host authoritative; clients mirror and ask)
        public const byte WorldAltars = 1, WorldProps = 2, WorldChests = 4, WorldMerchant = 8;

        void WriteWorld(byte flags)
        {
            w.Begin(NetMsg.World);
            w.Byte(flags);
            if ((flags & WorldAltars) != 0) NOAltars.Instance.WriteNet(w);
            if ((flags & WorldProps) != 0) NOLootProp.WriteNet(w);
            if ((flags & WorldChests) != 0) NOExploration.Instance.WriteNet(w);
            if ((flags & WorldMerchant) != 0) NOMerchant.Instance.WriteNet(w);
        }

        public void BroadcastWorld(byte flags)
        {
            if (!IsHost || slotOf.Count == 0) return;
            if ((flags & WorldAltars) != 0 && NOAltars.Instance == null) flags &= unchecked((byte)~WorldAltars);
            if ((flags & WorldChests) != 0 && NOExploration.Instance == null) flags &= unchecked((byte)~WorldChests);
            if ((flags & WorldMerchant) != 0 && NOMerchant.Instance == null) flags &= unchecked((byte)~WorldMerchant);
            if (flags == 0) return;
            WriteWorld(flags);
            SendAll(NetChannel.Reliable);
        }

        void SendWorldTo(int conn)
        {
            byte flags = WorldProps;
            if (NOAltars.Instance != null) flags |= WorldAltars;
            if (NOExploration.Instance != null) flags |= WorldChests;
            if (NOMerchant.Instance != null) flags |= WorldMerchant;
            WriteWorld(flags);
            SendTo(conn, NetChannel.Reliable);
        }

        void OnWorld(int conn, NetReader r)
        {
            byte flags = r.Byte();
            if ((flags & WorldAltars) != 0) NOAltars.ReadNet(ref r);
            if ((flags & WorldProps) != 0) NOLootProp.ReadNet(ref r);
            if ((flags & WorldChests) != 0) NOExploration.ReadNet(ref r);
            if ((flags & WorldMerchant) != 0) NOMerchant.ReadNet(ref r);
        }

        public void SendInteract(byte kind, ushort id)
        {
            if (!IsClient || hostConnection < 0) return;
            w.Begin(NetMsg.Interact);
            w.Byte(kind);
            w.UShort(id);
            SendTo(hostConnection, NetChannel.Reliable);
        }

        void OnInteract(int conn, NetReader r)
        {
            if (!IsHost) return;
            byte kind = r.Byte();
            ushort id = r.UShort();
            if (kind == 0) NOLootProp.HostBreak(id);
            else if (kind == 1) NOAltars.Instance?.HostActivate(id);
            else if (kind == 2) NOExploration.Instance?.HostOpenFor(id, conn);
            else if (kind == 3) NOMerchant.Instance?.HostBuyFor(id, conn);
        }

        public void SendChestPrize(int conn, PerkDef prize)
        {
            w.Begin(NetMsg.ChestPrize);
            w.String(prize.id);
            w.Byte((byte)prize.rarity);
            SendTo(conn, NetChannel.Reliable);
        }

        void OnChestPrize(int conn, NetReader r)
        {
            string id = r.String();
            var rar = (Rarity)r.Byte();
            if (id == NOMerchant.LevelChipDef.id)
            {
                NOGame.Instance.GrantLevelUp();
                NOUI.Instance.Toast("레벨업 칩 — 강화 1회 획득  [T]", new Color(0.45f, 1f, 0.85f));
                return;
            }
            foreach (var p in NOPerks.Everything)
                if (p.id == id)
                {
                    var prize = p.WithRarity(rar);
                    NOChestRoll.Show(NOUI.Instance.Root, prize, () => NOPerks.Apply(prize));
                    return;
                }
        }

        // host -> clients: cosmetic world effects that gameplay depends on reading (boss slam telegraphs)
        public void BroadcastFx(byte type, Vector3 pos, float radius, float duration, Color color)
        {
            if (!IsHost || slotOf.Count == 0) return;
            w.Begin(NetMsg.Fx);
            w.Byte(type);
            w.Pos(pos);
            w.Float(radius);
            w.Float(duration);
            w.Byte((byte)(Mathf.Clamp01(color.r) * 255f));
            w.Byte((byte)(Mathf.Clamp01(color.g) * 255f));
            w.Byte((byte)(Mathf.Clamp01(color.b) * 255f));
            SendAll(NetChannel.Reliable);
        }

        void OnFx(int conn, NetReader r)
        {
            byte type = r.Byte();
            Vector3 pos = r.Pos();
            float radius = r.Float(), duration = r.Float();
            var c = new Color(r.Byte() / 255f, r.Byte() / 255f, r.Byte() / 255f);
            if (type == 0) NOFx.Instance.Telegraph(pos, radius, duration, c);
            else if (type == 2) NOWaveEvents.Announce((NOWaveEvents.Kind)Mathf.RoundToInt(radius));
            else if (type == 3) NOLootProp.RemoteBroken((ushort)Mathf.RoundToInt(radius));
            else if (type == 5)
            {
                // squad charged a shrine: everyone banks a free level-up
                NOGame.Instance.GrantLevelUp();
                NOFx.Instance.Burst(pos + Vector3.up, c, 60);
                NOUI.Instance.Toast("제단 충전 완료 — 무료 강화!  [T]", c);
            }
            else NOFx.Instance.Shockwave(pos, radius, c);
        }

        public bool Begin(string address, ushort port)
        {
            startedAt = NOTime.Now;
            transport = new UtpTransport();
            bool ok = Role == NetRole.Host ? transport.StartHost(port) : transport.Connect(address, port);
            if (Role == NetRole.Host)
            {
                LocalSlot = 0;
                present[0] = true;
                names[0] = Nickname;
                classes[0] = NOGame.Instance.SelectedClass;
                GameEvents.EnemyKilled += BroadcastKill;
                NOPickup.Spawned += BroadcastLootSpawn;
            }
            Debug.Log($"[NightOwl/Net] {Role} start {(ok ? "ok" : "FAILED")} {address}:{port}");
            return ok;
        }

        void OnDestroy()
        {
            transport?.Dispose();
            Role = NetRole.Offline;
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (transport == null) return;
            transport.Poll(events);
            foreach (var ev in events)
            {
                switch (ev.kind)
                {
                    case NetEventKind.Connected:
                        if (IsClient)
                        {
                            hostConnection = ev.connection;
                            w.Begin(NetMsg.Hello);
                            w.String(Nickname);
                            w.Byte((byte)NOGame.Instance.SelectedClass);
                            transport.Send(hostConnection, NetChannel.Reliable, w.Buffer, w.Length);
                        }
                        Debug.Log($"[NightOwl/Net] connected {ev.connection}");
                        break;
                    case NetEventKind.Disconnected:
                        Debug.Log($"[NightOwl/Net] disconnected {ev.connection}");
                        if (IsHost && slotOf.TryGetValue(ev.connection, out var slot)) RemovePlayer(slot, ev.connection);
                        if (IsClient) { Welcomed = false; NOUI.Instance.Toast("호스트와 연결이 끊겼습니다", NOUI.Red); }
                        break;
                    case NetEventKind.Data:
                        var r = new NetReader(ev.data, ev.length);
                        var type = (NetMsg)r.Byte();
                        if (handlers.TryGetValue(type, out var h)) h(ev.connection, r);
                        break;
                }
            }

            float dt = NOTime.Delta;
            poseTimer -= dt;
            if (poseTimer <= 0f)
            {
                poseTimer = PoseInterval;
                SendLocalPose();
            }
            if (IsHost)
            {
                snapTimer -= dt;
                if (snapTimer <= 0f) { snapTimer = SnapInterval; BroadcastEnemies(); }
                stateTimer -= dt;
                if (stateTimer <= 0f) { stateTimer = StateInterval; BroadcastGameState(); BroadcastTurretHp(); }
            }
        }

        // ------------------------------------------------------------------ send helpers

        void SendTo(int conn, NetChannel ch) => transport.Send(conn, ch, w.Buffer, w.Length);

        void SendAll(NetChannel ch, int except = int.MinValue)
        {
            foreach (var kv in slotOf) if (kv.Key != except) transport.Send(kv.Key, ch, w.Buffer, w.Length);
        }

        // ------------------------------------------------------------------ handshake / roster

        void OnHello(int conn, NetReader r)
        {
            if (!IsHost) return;
            string name = r.String();
            var cls = (PlayerClass)r.Byte();
            byte slot = 0;
            for (byte s = 1; s < MaxPlayers; s++) if (!present[s]) { slot = s; break; }
            if (slot == 0) { transport.Disconnect(conn); return; }   // lobby full
            present[slot] = true;
            names[slot] = name;
            classes[slot] = cls;
            slotOf[conn] = slot;
            EnsureAvatar(slot);
            w.Begin(NetMsg.Welcome);
            w.Byte(slot);
            w.Byte((byte)NOGame.Instance.Mode);
            w.Byte((byte)NOStages.Selected);   // clients fight the host's stage at the host's threat tier
            w.Byte((byte)NOGame.Heat);
            SendTo(conn, NetChannel.Reliable);
            if (NOGame.Instance.State != GameState.Title) SendWorldTo(conn);
            BroadcastRoster();
            NOUI.Instance.Toast($"{name} 합류 ({NOClasses.Get(cls).nameKr})", NOMaterials.Cyan);
            Debug.Log($"[NightOwl/Net] player {name} joined as slot {slot}");
        }

        void OnWelcome(int conn, NetReader r)
        {
            Welcomed = true;
            NOUI.Instance.Toast("호스트에 접속했습니다!", NOMaterials.Cyan);
            LocalSlot = r.Byte();
            NOGame.Instance.Mode = (GameMode)r.Byte();
            NOStages.NetOverride = r.Byte();
            NOGame.HeatOverride = r.Byte();
            Debug.Log($"[NightOwl/Net] welcome, slot {LocalSlot}");
        }

        // host picked (or changed) a class after opening the room from the lobby
        public void SetLocalClass(PlayerClass c)
        {
            classes[LocalSlot] = c;
            if (IsHost) BroadcastRoster();
        }

        void BroadcastRoster()
        {
            w.Begin(NetMsg.Roster);
            for (byte s = 0; s < MaxPlayers; s++)
            {
                w.Bool(present[s]);
                w.String(names[s] ?? "");
                w.Byte((byte)classes[s]);
            }
            SendAll(NetChannel.Reliable);
        }

        void OnRoster(int conn, NetReader r)
        {
            for (byte s = 0; s < MaxPlayers; s++)
            {
                present[s] = r.Bool();
                names[s] = r.String();
                classes[s] = (PlayerClass)r.Byte();
                if (s == LocalSlot) continue;
                if (present[s]) EnsureAvatar(s);
                else if (avatars[s] != null) { Destroy(avatars[s].gameObject); avatars[s] = null; }
            }
        }

        void RemovePlayer(byte slot, int conn)
        {
            slotOf.Remove(conn);
            present[slot] = false;
            if (avatars[slot] != null) { NOGame.Instance.Pawns.Remove(avatars[slot]); Destroy(avatars[slot].gameObject); avatars[slot] = null; }
            BroadcastRoster();
            NOUI.Instance.Toast($"{names[slot]} 연결 끊김", NOUI.Red);
        }

        NORemotePlayer EnsureAvatar(byte slot)
        {
            if (avatars[slot] != null) return avatars[slot];
            var a = NORemotePlayer.Create(slot, names[slot], classes[slot]);
            avatars[slot] = a;
            if (IsHost) NOGame.Instance.Pawns.Add(a);   // enemies on the host can target remote players
            return a;
        }

        // ------------------------------------------------------------------ player poses

        void SendLocalPose()
        {
            var p = NOGame.Instance.Player;
            if (p == null) return;
            w.Begin(NetMsg.PlayerState);
            w.Byte(LocalSlot);
            WritePose(p.transform.position, p.transform.eulerAngles.y, p.CameraTransform.localEulerAngles.x,
                (byte)((p.IsDead ? 1 : 0) | (NOInput.Fire ? 2 : 0) | (p.Weapons.Aiming ? 4 : 0) | (p.Downed ? 8 : 0)), (byte)p.Weapons.CurrentIndex);
            if (IsHost) SendAll(NetChannel.Unreliable);
            else if (hostConnection >= 0) SendTo(hostConnection, NetChannel.Unreliable);
        }

        void WritePose(Vector3 pos, float yaw, float pitch, byte flags, byte weapon)
        {
            w.Pos(pos);
            w.Angle(yaw);
            w.Angle(pitch);
            w.Byte(flags);
            w.Byte(weapon);
        }

        void OnPlayerState(int conn, NetReader r)
        {
            byte slot = r.Byte();
            if (IsHost && (!slotOf.TryGetValue(conn, out var real) || real != slot)) return;   // no spoofing other slots
            var pose = new RemotePose { pos = r.Pos(), yaw = r.Angle(), pitch = r.Angle(), flags = r.Byte(), weapon = r.Byte() };
            if (slot == LocalSlot) return;
            EnsureAvatar(slot).Push(pose);
            if (IsHost)
            {
                // relay to the other clients
                w.Begin(NetMsg.PlayerState);
                w.Byte(slot);
                WritePose(pose.pos, pose.yaw, pose.pitch, pose.flags, pose.weapon);
                SendAll(NetChannel.Unreliable, conn);
            }
        }

        // ------------------------------------------------------------------ enemies

        const int EnemiesPerPacket = 100;

        void BroadcastEnemies()
        {
            if (slotOf.Count == 0) return;
            var alive = NOGame.Instance.Alive;
            int i = 0;
            while (i < alive.Count || i == 0)
            {
                int count = Mathf.Min(EnemiesPerPacket, alive.Count - i);
                w.Begin(NetMsg.EnemySnap);
                w.UShort((ushort)Mathf.Max(0, count));
                for (int k = 0; k < count; k++)
                {
                    var e = alive[i + k];
                    w.UShort(e.NetId);
                    w.Byte((byte)e.Kind);
                    w.Pos(e.transform.position);
                    w.Angle(e.transform.eulerAngles.y);
                    w.Unit(e.Health01);
                    w.Byte((byte)((e.IsAttacking ? 1 : 0) | ((int)e.Affix << 1)));
                }
                SendAll(NetChannel.Unreliable);
                i += Mathf.Max(1, count);
                if (alive.Count == 0) break;
            }
        }

        void OnEnemySnap(int conn, NetReader r)
        {
            SnapshotsReceived++;
            int count = r.UShort();
            for (int k = 0; k < count; k++)
            {
                ushort id = r.UShort();
                var kind = (EnemyKind)r.Byte();
                Vector3 pos = r.Pos();
                float yaw = r.Angle();
                float hp = r.Unit();
                byte flags = r.Byte();
                NOEnemyReplicas.Apply(id, kind, pos, yaw, hp, flags);
            }
        }

        void BroadcastKill(EnemyKilledInfo info)
        {
            if (!IsHost || slotOf.Count == 0) return;
            w.Begin(NetMsg.EnemyGone);
            w.UShort(info.enemy.NetIdAtDeath);
            w.Bool(true);
            w.Pos(info.position);
            SendAll(NetChannel.Reliable);
        }

        void OnEnemyGone(int conn, NetReader r)
        {
            ushort id = r.UShort();
            bool killed = r.Bool();
            Vector3 pos = r.Pos();
            NOEnemyReplicas.Remove(id, killed);
        }

        // client -> host: damage request for a replicated enemy
        public void SendHit(ushort netId, float damage, bool head, Vector3 dir)
        {
            if (!IsClient || hostConnection < 0) return;
            w.Begin(NetMsg.Hit);
            w.UShort(netId);
            w.Float(damage);
            w.Bool(head);
            w.Angle(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            SendTo(hostConnection, NetChannel.Reliable);
        }

        void OnHit(int conn, NetReader r)
        {
            if (!IsHost) return;
            ushort id = r.UShort();
            float dmg = Mathf.Min(r.Float(), 2000f);     // sanity clamp
            bool head = r.Bool();
            float yaw = r.Angle() * Mathf.Deg2Rad;
            HitsReceived++;
            var e = NOEnemyPool.Find(id);
            if (e == null || e.IsDead) return;
            NODamage.Source = "팀원";
            e.TakeDamage(dmg, e.AimPoint, new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)), true, head, false);
        }

        // host -> client: an enemy hit that client's player
        public void SendDamage(byte slot, float amount, Vector3 source)
        {
            foreach (var kv in slotOf)
            {
                if (kv.Value != slot) continue;
                w.Begin(NetMsg.DamagePlayer);
                w.Float(amount);
                w.Pos(source);
                SendTo(kv.Key, NetChannel.Reliable);
            }
        }

        void OnDamagePlayer(int conn, NetReader r)
        {
            float amount = r.Float();
            Vector3 src = r.Pos();
            NOGame.Instance.Player.TakeDamage(amount, src);
        }

        // ------------------------------------------------------------------ director state

        void BroadcastGameState()
        {
            if (slotOf.Count == 0) return;
            var g = NOGame.Instance;
            // host still on the title / intro: nothing to mirror yet (clients wait in Ready)
            if (g.State == GameState.Title || g.State == GameState.Intro) return;
            w.Begin(NetMsg.GameState);
            w.Byte((byte)g.State);
            w.Short((short)g.WaveIndex);
            w.Float(g.StateTimer);
            w.Unit(g.Core != null ? g.Core.Health01 : 1f);
            w.Int(g.Credits);
            w.UShort((ushort)g.EnemiesRemaining);
            SendAll(NetChannel.Unreliable);
        }

        void OnGameState(int conn, NetReader r)
        {
            var state = (GameState)r.Byte();
            int wave = r.Short();
            float timer = r.Float();
            float core = r.Unit();
            int credits = r.Int();
            int remaining = r.UShort();
            NOGame.Instance.ApplyRemoteState(state, wave, timer, core, credits, remaining);
        }

        // ================================================================== loot

        public ILootDistribution Loot = new SharedLoot();
        public int PlayerCount => slotOf.Count + 1;
        public int GrantsReceived { get; private set; }

        void BroadcastLootSpawn(NOPickup p)
        {
            if (!IsHost || slotOf.Count == 0) return;
            w.Begin(NetMsg.LootSpawn);
            w.UShort(p.NetId);
            w.Byte((byte)p.Kind);
            w.Pos(p.transform.position);
            w.UShort((ushort)Mathf.Clamp(p.Amount, 0, ushort.MaxValue));
            SendAll(NetChannel.Reliable);
        }

        void OnLootSpawn(int conn, NetReader r)
        {
            ushort id = r.UShort();
            var kind = (PickupKind)r.Byte();
            Vector3 pos = r.Pos();
            int amount = r.UShort();
            NOPickup.SpawnRemote(id, pos, kind, amount);
        }

        public void RequestLoot(ushort id)
        {
            if (!IsClient || hostConnection < 0) return;
            w.Begin(NetMsg.LootTake);
            w.UShort(id);
            SendTo(hostConnection, NetChannel.Reliable);
        }

        void OnLootTake(int conn, NetReader r)
        {
            if (!IsHost || !slotOf.TryGetValue(conn, out var slot)) return;
            ushort id = r.UShort();
            var p = NOPickup.Find(id);
            if (p == null) return;                    // someone else got it first
            p.CollectedRemotely(slot, this);
        }

        // host: a drop is gone for everybody
        public void BroadcastLootGone(ushort id)
        {
            if (!IsHost || slotOf.Count == 0) return;
            w.Begin(NetMsg.LootGone);
            w.UShort(id);
            SendAll(NetChannel.Reliable);
        }

        void OnLootGone(int conn, NetReader r) => NOPickup.RemoveRemote(r.UShort());

        public void GrantTo(byte slot, PickupKind kind, int amount)
        {
            if (slot == LocalSlot) { NOPickup.GrantLocal(kind, amount, NOGame.Instance.Player); return; }
            foreach (var kv in slotOf)
            {
                if (kv.Value != slot) continue;
                w.Begin(NetMsg.Grant);
                w.Byte((byte)kind);
                w.UShort((ushort)amount);
                SendTo(kv.Key, NetChannel.Reliable);
            }
        }

        public void SendGrantToAll(PickupKind kind, int amount)
        {
            if (slotOf.Count == 0) return;
            w.Begin(NetMsg.Grant);
            w.Byte((byte)kind);
            w.UShort((ushort)amount);
            SendAll(NetChannel.Reliable);
        }

        void OnGrant(int conn, NetReader r)
        {
            var kind = (PickupKind)r.Byte();
            int amount = r.UShort();
            GrantsReceived++;
            if (kind == PickupKind.Credits) return;      // pooled on the host
            NOPickup.GrantLocal(kind, amount, NOGame.Instance.Player);
        }

        // ================================================================== shop

        public void RequestBuy(int itemIndex, int price)
        {
            if (!IsClient || hostConnection < 0) return;
            w.Begin(NetMsg.BuyReq);
            w.Byte((byte)itemIndex);
            w.Int(price);
            SendTo(hostConnection, NetChannel.Reliable);
        }

        void OnBuyReq(int conn, NetReader r)
        {
            if (!IsHost) return;
            int index = r.Byte();
            int price = r.Int();
            bool ok = NOUI.Instance.HostApproveBuy(index, price);
            w.Begin(NetMsg.BuyResult);
            w.Byte((byte)index);
            w.Bool(ok);
            SendTo(conn, NetChannel.Reliable);
        }

        void OnBuyResult(int conn, NetReader r)
        {
            int index = r.Byte();
            bool ok = r.Bool();
            NOUI.Instance.ClientBuyResult(index, ok);
        }

        // ================================================================== turrets

        public void RequestTurret(int padId, TurretOp op, TurretKind kind, float buildMult, Vector3 at)
        {
            if (!IsClient || hostConnection < 0) return;
            w.Begin(NetMsg.TurretReq);
            w.Int(padId);
            w.Byte((byte)op);
            w.Byte((byte)kind);
            w.Float(buildMult);
            w.Pos(at);
            SendTo(hostConnection, NetChannel.Reliable);
        }

        void OnTurretReq(int conn, NetReader r)
        {
            if (!IsHost) return;
            int padId = r.Int();
            var op = (TurretOp)r.Byte();
            var kind = (TurretKind)r.Byte();
            float mult = Mathf.Clamp(r.Float(), 0.25f, 2f);
            Vector3 at = r.Pos();
            var pad = NOTurretPad.FindById(padId);
            if (pad == null && op == TurretOp.Build) pad = NOTurretPad.CreateAt(at);
            if (pad == null) return;
            switch (op)
            {
                case TurretOp.Build: pad.HostBuild(kind, NOTurretPad.ConstructTime * mult); break;
                case TurretOp.Upgrade: pad.TryUpgrade(); break;
                case TurretOp.Sell: pad.Sell(); break;
            }
        }

        // host: tell everyone a pad changed
        public void BroadcastTurret(NOTurretPad pad, TurretOp op, TurretKind kind, int level, float buildTime)
        {
            if (!IsHost || slotOf.Count == 0) return;
            w.Begin(NetMsg.TurretEvent);
            w.Int(pad.Id);
            w.Pos(pad.Top);
            w.Byte((byte)op);
            w.Byte((byte)kind);
            w.Byte((byte)level);
            w.Float(buildTime);
            SendAll(NetChannel.Reliable);
        }

        void OnTurretEvent(int conn, NetReader r)
        {
            int id = r.Int();
            Vector3 at = r.Pos();
            var op = (TurretOp)r.Byte();
            var kind = (TurretKind)r.Byte();
            int level = r.Byte();
            float buildTime = r.Float();
            var pad = NOTurretPad.FindById(id);
            if (pad == null && op == TurretOp.Build) pad = NOTurretPad.CreateAt(at, id);
            if (pad != null) pad.ApplyRemote(op, kind, level, buildTime);
        }

        void BroadcastTurretHp()
        {
            if (slotOf.Count == 0) return;
            var pads = NOGame.Instance.Arena.pads;
            w.Begin(NetMsg.TurretHp);
            int count = 0;
            foreach (var p in pads) if (p.Turret != null) count++;
            w.Byte((byte)Mathf.Min(255, count));
            int sent = 0;
            for (int i = 0; i < pads.Count && sent < 255; i++)
            {
                var t = pads[i].Turret;
                if (t == null) continue;
                w.Int(pads[i].Id);
                w.Unit(t.Health / Mathf.Max(1f, t.MaxHealth));
                sent++;
            }
            SendAll(NetChannel.Unreliable);
        }

        void OnTurretHp(int conn, NetReader r)
        {
            int count = r.Byte();
            var pads = NOGame.Instance.Arena.pads;
            for (int k = 0; k < count; k++)
            {
                int id = r.Int();
                float hp = r.Unit();
                var pad = NOTurretPad.FindById(id);
                if (pad != null && pad.Turret != null) pad.Turret.SetHealth01(hp);
            }
        }

        // ---- lobby info for the HUD
        public bool Welcomed { get; private set; }
        float startedAt;
        public float SinceStart => NOTime.Now - startedAt;

        public string RosterText()
        {
            var sb = new System.Text.StringBuilder();
            for (int s = 0; s < MaxPlayers; s++)
            {
                if (!present[s]) continue;
                var def = NOClasses.Get(classes[s]);
                string me = s == LocalSlot ? " <color=#FFE066>(나)</color>" : "";
                string host = s == 0 ? " <color=#8FA6BF>HOST</color>" : "";
                sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(def.color)}>■</color> {names[s]}  <size=85%>{def.nameKr}</size>{host}{me}\n");
            }
            return sb.ToString();
        }

        public int PresentCount
        {
            get { int n = 0; for (int s = 0; s < MaxPlayers; s++) if (present[s]) n++; return n; }
        }

        // addresses friends can use: Tailscale (100.x), Radmin (26.x), LAN
        public static string LocalAddresses()
        {
            var list = new System.Collections.Generic.List<string>();
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("127.") || ip.StartsWith("169.254.")) continue;
                        string tag = ip.StartsWith("100.") ? "Tailscale" : ip.StartsWith("26.") ? "Radmin" : "LAN";
                        // automated runs publish screenshots: never print the machine's real addresses there
                        if (NOGame.AutoTest) ip = ip.Substring(0, ip.IndexOf('.')) + ".xx.xx.xx";
                        list.Add($"{ip} <size=80%><color=#8FA6BF>{tag}</color></size>");
                    }
                }
            }
            catch { }
            list.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            return list.Count > 0 ? string.Join("\n", list.GetRange(0, Mathf.Min(3, list.Count))) : "IP 확인 불가";
            int Rank(string s) => s.Contains("Tailscale") ? 0 : s.Contains("Radmin") ? 1 : 2;
        }

        public void SendRevive(byte slot)
        {
            w.Begin(NetMsg.Revive);
            w.Byte(slot);
            if (IsHost) RouteRevive(slot);
            else if (hostConnection >= 0) SendTo(hostConnection, NetChannel.Reliable);
        }

        void OnRevive(int conn, NetReader r)
        {
            byte slot = r.Byte();
            if (IsHost) RouteRevive(slot);
            else if (slot == LocalSlot) NOGame.Instance.Player.Revive(0.35f);
        }

        void RouteRevive(byte slot)
        {
            if (slot == LocalSlot) { NOGame.Instance.Player.Revive(0.35f); return; }
            foreach (var kv in slotOf)
                if (kv.Value == slot)
                {
                    w.Begin(NetMsg.Revive);
                    w.Byte(slot);
                    SendTo(kv.Key, NetChannel.Reliable);
                }
        }

        public string Status()
        {
            return IsHost ? $"HOST · {slotOf.Count + 1}/{MaxPlayers}" : IsClient ? $"CLIENT · slot {LocalSlot} · snaps {SnapshotsReceived}" : "OFFLINE";
        }
    }
}
