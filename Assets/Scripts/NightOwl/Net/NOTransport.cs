using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

namespace NightOwl.Net
{
    public enum NetChannel : byte { Reliable = 0, Unreliable = 1 }

    public enum NetEventKind { Connected, Disconnected, Data }

    public struct NetEvent
    {
        public NetEventKind kind;
        public int connection;      // transport-local connection id
        public byte[] data;         // pooled buffer (valid until the next Poll)
        public int length;
    }

    // Transport abstraction: Unity Transport for LAN / dev tests now, Steam Networking Sockets for release.
    public interface INetTransport : IDisposable
    {
        bool IsServer { get; }
        bool StartHost(ushort port);
        bool Connect(string address, ushort port);
        void Send(int connection, NetChannel channel, byte[] data, int length);
        void Poll(List<NetEvent> events);
        void Disconnect(int connection);
    }

    // Unity Transport 2.x implementation (UDP; reliable-sequenced + fragmented pipeline, and an unreliable one).
    public sealed class UtpTransport : INetTransport
    {
        NetworkDriver driver;
        NetworkPipeline reliable, unreliable;
        readonly List<NetworkConnection> connections = new List<NetworkConnection>();
        NativeArray<byte> scratch;
        readonly Stack<byte[]> bufferPool = new Stack<byte[]>();
        readonly List<byte[]> handedOut = new List<byte[]>();
        public bool IsServer { get; private set; }

        void CreateDriver()
        {
            var settings = new NetworkSettings();
            settings.WithFragmentationStageParameters(payloadCapacity: 16 * 1024);
            driver = NetworkDriver.Create(settings);
            reliable = driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
            unreliable = driver.CreatePipeline(typeof(UnreliableSequencedPipelineStage));
            scratch = new NativeArray<byte>(16 * 1024, Allocator.Persistent);
        }

        public bool StartHost(ushort port)
        {
            CreateDriver();
            IsServer = true;
            var ep = NetworkEndpoint.AnyIpv4.WithPort(port);
            if (driver.Bind(ep) != 0) { Debug.LogError("[NightOwl/Net] bind failed on port " + port); return false; }
            driver.Listen();
            return true;
        }

        public bool Connect(string address, ushort port)
        {
            CreateDriver();
            IsServer = false;
            if (!NetworkEndpoint.TryParse(address, port, out var ep)) { Debug.LogError("[NightOwl/Net] bad address " + address); return false; }
            connections.Add(driver.Connect(ep));
            return true;
        }

        byte[] Rent(int size)
        {
            var b = bufferPool.Count > 0 ? bufferPool.Pop() : null;
            if (b == null || b.Length < size) b = new byte[Mathf.Max(size, 2048)];
            handedOut.Add(b);
            return b;
        }

        public void Poll(List<NetEvent> events)
        {
            // buffers handed out last poll are free again
            foreach (var b in handedOut) bufferPool.Push(b);
            handedOut.Clear();
            events.Clear();
            if (!driver.IsCreated) return;
            driver.ScheduleUpdate().Complete();

            if (IsServer)
            {
                for (int i = connections.Count - 1; i >= 0; i--)
                    if (!connections[i].IsCreated) connections.RemoveAt(i);
                NetworkConnection c;
                while ((c = driver.Accept()) != default)
                {
                    connections.Add(c);
                    events.Add(new NetEvent { kind = NetEventKind.Connected, connection = c.GetHashCode() });
                }
            }

            for (int i = 0; i < connections.Count; i++)
            {
                var conn = connections[i];
                if (!conn.IsCreated) continue;
                NetworkEvent.Type type;
                while ((type = driver.PopEventForConnection(conn, out var reader, out _)) != NetworkEvent.Type.Empty)
                {
                    int id = conn.GetHashCode();
                    switch (type)
                    {
                        case NetworkEvent.Type.Connect:
                            events.Add(new NetEvent { kind = NetEventKind.Connected, connection = id });
                            break;
                        case NetworkEvent.Type.Disconnect:
                            events.Add(new NetEvent { kind = NetEventKind.Disconnected, connection = id });
                            connections[i] = default;
                            break;
                        case NetworkEvent.Type.Data:
                            int len = reader.Length;
                            var sub = scratch.GetSubArray(0, len);
                            reader.ReadBytes(sub);
                            var buf = Rent(len);
                            NativeArray<byte>.Copy(sub, 0, buf, 0, len);
                            events.Add(new NetEvent { kind = NetEventKind.Data, connection = id, data = buf, length = len });
                            break;
                    }
                }
            }
        }

        NetworkConnection Find(int id)
        {
            foreach (var c in connections) if (c.IsCreated && c.GetHashCode() == id) return c;
            return default;
        }

        public void Send(int connection, NetChannel channel, byte[] data, int length)
        {
            var conn = Find(connection);
            if (!conn.IsCreated) return;
            if (driver.BeginSend(channel == NetChannel.Reliable ? reliable : unreliable, conn, out var writer) != 0) return;
            NativeArray<byte>.Copy(data, 0, scratch, 0, length);
            writer.WriteBytes(scratch.GetSubArray(0, length));
            driver.EndSend(writer);
        }

        public void Disconnect(int connection)
        {
            var conn = Find(connection);
            if (conn.IsCreated) driver.Disconnect(conn);
        }

        public void Dispose()
        {
            if (driver.IsCreated)
            {
                foreach (var c in connections) if (c.IsCreated) driver.Disconnect(c);
                driver.ScheduleUpdate().Complete();
                driver.Dispose();
            }
            if (scratch.IsCreated) scratch.Dispose();
        }
    }

    // ------------------------------------------------------------------ serialization

    // Little-endian writer over a reusable byte[] with quantisation helpers (zero allocations per message).
    public sealed class NetWriter
    {
        public byte[] Buffer = new byte[16 * 1024];
        public int Length;

        public NetWriter Begin(NetMsg type) { Length = 0; Byte((byte)type); return this; }
        public void Byte(byte v) { Ensure(1); Buffer[Length++] = v; }
        public void Bool(bool v) => Byte(v ? (byte)1 : (byte)0);
        public void UShort(ushort v) { Ensure(2); Buffer[Length++] = (byte)v; Buffer[Length++] = (byte)(v >> 8); }
        public void Short(short v) => UShort((ushort)v);
        public void Int(int v) { Ensure(4); for (int i = 0; i < 4; i++) Buffer[Length++] = (byte)(v >> (8 * i)); }
        public void Float(float v) => Int(BitConverter.SingleToInt32Bits(v));
        // position: 1 cm precision, +-327 m range
        public void Pos(Vector3 p) { Short(Q(p.x)); Short(Q(p.y)); Short(Q(p.z)); }
        public void Angle(float deg) => Byte((byte)Mathf.RoundToInt(Mathf.Repeat(deg, 360f) / 360f * 255f));
        public void Unit(float v01) => Byte((byte)Mathf.RoundToInt(Mathf.Clamp01(v01) * 255f));
        public void String(string s)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(s ?? "");
            Byte((byte)Mathf.Min(255, bytes.Length));
            Ensure(bytes.Length);
            System.Array.Copy(bytes, 0, Buffer, Length, Mathf.Min(255, bytes.Length));
            Length += Mathf.Min(255, bytes.Length);
        }
        static short Q(float v) => (short)Mathf.Clamp(Mathf.RoundToInt(v * 100f), short.MinValue, short.MaxValue);
        void Ensure(int n) { if (Length + n > Buffer.Length) System.Array.Resize(ref Buffer, Buffer.Length * 2); }
    }

    public struct NetReader
    {
        readonly byte[] b;
        int pos;
        readonly int end;

        public NetReader(byte[] data, int length) { b = data; pos = 0; end = length; }
        public bool More => pos < end;
        public byte Byte() => b[pos++];
        public bool Bool() => Byte() != 0;
        public ushort UShort() { ushort v = (ushort)(b[pos] | (b[pos + 1] << 8)); pos += 2; return v; }
        public short Short() => (short)UShort();
        public int Int() { int v = b[pos] | (b[pos + 1] << 8) | (b[pos + 2] << 16) | (b[pos + 3] << 24); pos += 4; return v; }
        public float Float() => BitConverter.Int32BitsToSingle(Int());
        public Vector3 Pos() { float x = Short() / 100f, y = Short() / 100f, z = Short() / 100f; return new Vector3(x, y, z); }
        public float Angle() => Byte() / 255f * 360f;
        public float Unit() => Byte() / 255f;
        public string String() { int n = Byte(); var s = System.Text.Encoding.UTF8.GetString(b, pos, n); pos += n; return s; }
    }
}
