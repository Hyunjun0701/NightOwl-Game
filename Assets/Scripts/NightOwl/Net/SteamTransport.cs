// Steam Networking Sockets transport (release build). Requires Steamworks.NET in the project, a steam_appid.txt
// (480 = Spacewar for testing) and the scripting define NIGHTOWL_STEAM. Until then this file compiles to nothing
// and the game uses UtpTransport; both implement INetTransport so NONetSession doesn't change.
#if NIGHTOWL_STEAM
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace NightOwl.Net
{
    public sealed class SteamTransport : INetTransport
    {
        HSteamListenSocket listen = HSteamListenSocket.Invalid;
        HSteamNetPollGroup group = HSteamNetPollGroup.Invalid;
        HSteamNetConnection server = HSteamNetConnection.Invalid;       // client side
        readonly List<HSteamNetConnection> connections = new List<HSteamNetConnection>();
        readonly Queue<NetEvent> pending = new Queue<NetEvent>();
        readonly IntPtr[] messages = new IntPtr[128];
        readonly Stack<byte[]> pool = new Stack<byte[]>();
        readonly List<byte[]> handedOut = new List<byte[]>();
        Callback<SteamNetConnectionStatusChangedCallback_t> statusChanged;
        byte[] sendBuffer = new byte[16 * 1024];
        public bool IsServer { get; private set; }

        void Init()
        {
            SteamNetworkingUtils.InitRelayNetworkAccess();
            statusChanged = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatusChanged);
            group = SteamNetworkingSockets.CreatePollGroup();
        }

        public bool StartHost(ushort port)
        {
            Init();
            IsServer = true;
            listen = SteamNetworkingSockets.CreateListenSocketP2P(0, 0, null);
            return listen != HSteamListenSocket.Invalid;
        }

        // address = host's SteamID64 (from the Steam lobby / invite)
        public bool Connect(string address, ushort port)
        {
            Init();
            IsServer = false;
            if (!ulong.TryParse(address, out ulong id)) return false;
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(new CSteamID(id));
            server = SteamNetworkingSockets.ConnectP2P(ref identity, 0, 0, null);
            SteamNetworkingSockets.SetConnectionPollGroup(server, group);
            connections.Add(server);
            return server != HSteamNetConnection.Invalid;
        }

        void OnStatusChanged(SteamNetConnectionStatusChangedCallback_t cb)
        {
            var conn = cb.m_hConn;
            switch (cb.m_info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    if (IsServer && connections.Count < NONetSession.MaxPlayers - 1)
                    {
                        SteamNetworkingSockets.AcceptConnection(conn);
                        SteamNetworkingSockets.SetConnectionPollGroup(conn, group);
                    }
                    else if (IsServer) SteamNetworkingSockets.CloseConnection(conn, 0, "lobby full", false);
                    break;
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if (!connections.Contains(conn)) connections.Add(conn);
                    pending.Enqueue(new NetEvent { kind = NetEventKind.Connected, connection = (int)conn.m_HSteamNetConnection });
                    break;
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    connections.Remove(conn);
                    SteamNetworkingSockets.CloseConnection(conn, 0, null, false);
                    pending.Enqueue(new NetEvent { kind = NetEventKind.Disconnected, connection = (int)conn.m_HSteamNetConnection });
                    break;
            }
        }

        byte[] Rent(int size)
        {
            var b = pool.Count > 0 ? pool.Pop() : null;
            if (b == null || b.Length < size) b = new byte[Mathf.Max(size, 2048)];
            handedOut.Add(b);
            return b;
        }

        public void Poll(List<NetEvent> events)
        {
            foreach (var b in handedOut) pool.Push(b);
            handedOut.Clear();
            events.Clear();
            SteamAPI.RunCallbacks();
            while (pending.Count > 0) events.Add(pending.Dequeue());
            int n = SteamNetworkingSockets.ReceiveMessagesOnPollGroup(group, messages, messages.Length);
            for (int i = 0; i < n; i++)
            {
                var msg = Marshal.PtrToStructure<SteamNetworkingMessage_t>(messages[i]);
                var buf = Rent(msg.m_cbSize);
                Marshal.Copy(msg.m_pData, buf, 0, msg.m_cbSize);
                events.Add(new NetEvent { kind = NetEventKind.Data, connection = (int)msg.m_conn.m_HSteamNetConnection, data = buf, length = msg.m_cbSize });
                SteamNetworkingMessage_t.Release(messages[i]);
            }
        }

        public void Send(int connection, NetChannel channel, byte[] data, int length)
        {
            var conn = new HSteamNetConnection((uint)connection);
            var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                int flags = channel == NetChannel.Reliable ? Constants.k_nSteamNetworkingSend_Reliable : Constants.k_nSteamNetworkingSend_Unreliable;
                SteamNetworkingSockets.SendMessageToConnection(conn, handle.AddrOfPinnedObject(), (uint)length, flags, out _);
            }
            finally { handle.Free(); }
        }

        public void Disconnect(int connection) => SteamNetworkingSockets.CloseConnection(new HSteamNetConnection((uint)connection), 0, "kick", false);

        public void Dispose()
        {
            foreach (var c in connections) SteamNetworkingSockets.CloseConnection(c, 0, "shutdown", false);
            connections.Clear();
            if (listen != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(listen);
            if (group != HSteamNetPollGroup.Invalid) SteamNetworkingSockets.DestroyPollGroup(group);
            statusChanged?.Dispose();
        }
    }
}
#endif
