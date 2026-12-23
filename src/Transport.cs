using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace NeverseenCoop
{
    /// <summary>A reliable, ordered packet pipe. On the host each guest is one connection; on a guest, connection 0 is the host.</summary>
    public interface ITransport
    {
        bool IsHost { get; }
        string Describe { get; }
        event Action<int> Connected;
        event Action<int, string> Disconnected;
        event Action<int, byte[]> Data;
        void Poll();
        void Send(int conn, byte[] data);
        void Kick(int conn);
        void Close();
    }

    /// <summary>Direct TCP connection: LAN, a VPN such as Radmin/Hamachi, or a forwarded port.</summary>
    public class TcpTransport : ITransport
    {
        private const int MaxPacket = 4 * 1024 * 1024;

        private enum Kind { Connected, Disconnected, Data }

        private struct Event
        {
            public Kind Kind;
            public int Conn;
            public byte[] Data;
            public string Reason;
        }

        private class Peer
        {
            public int Id;
            public TcpClient Client;
            public NetworkStream Stream;
            public readonly Queue<byte[]> Outgoing = new Queue<byte[]>();
            public readonly AutoResetEvent Wake = new AutoResetEvent(false);
            public volatile bool Dead;
        }

        private readonly Queue<Event> events = new Queue<Event>();
        private readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        private TcpListener listener;
        private volatile bool closed;
        private int nextId;
        private readonly string describe;

        public bool IsHost { get; private set; }
        public string Describe { get { return describe; } }

        public event Action<int> Connected;
        public event Action<int, string> Disconnected;
        public event Action<int, byte[]> Data;

        private TcpTransport(bool host, string describe)
        {
            IsHost = host;
            this.describe = describe;
        }

        public static TcpTransport Host(int port, bool loopbackOnly)
        {
            TcpTransport t = new TcpTransport(true, "TCP :" + port);
            t.listener = new TcpListener(loopbackOnly ? IPAddress.Loopback : IPAddress.Any, port);
            t.listener.Start();
            t.StartThread(t.AcceptLoop);
            return t;
        }

        public static TcpTransport Join(string address, int port)
        {
            TcpTransport t = new TcpTransport(false, address + ":" + port);
            t.StartThread(delegate { t.ConnectLoop(address, port); });
            return t;
        }

        private void StartThread(ThreadStart body)
        {
            Thread thread = new Thread(body);
            thread.IsBackground = true;
            thread.Start();
        }

        private void AcceptLoop()
        {
            while (!closed)
            {
                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    int id;
                    lock (peers) { id = ++nextId; }
                    StartPeer(id, client);
                }
                catch (Exception)
                {
                    if (closed) return;
                    Thread.Sleep(100);
                }
            }
        }

        private void ConnectLoop(string address, int port)
        {
            try
            {
                TcpClient client = new TcpClient();
                IAsyncResult pending = client.BeginConnect(address, port, null, null);
                if (!pending.AsyncWaitHandle.WaitOne(8000, false))
                {
                    client.Close();
                    Push(Kind.Disconnected, 0, null, "timeout");
                    return;
                }
                client.EndConnect(pending);
                StartPeer(0, client);
            }
            catch (Exception e)
            {
                Push(Kind.Disconnected, 0, null, e.Message);
            }
        }

        private void StartPeer(int id, TcpClient client)
        {
            client.NoDelay = true;
            Peer peer = new Peer { Id = id, Client = client, Stream = client.GetStream() };
            lock (peers) { peers[id] = peer; }
            Push(Kind.Connected, id, null, null);
            StartThread(delegate { ReadLoop(peer); });
            StartThread(delegate { WriteLoop(peer); });
        }

        private void ReadLoop(Peer peer)
        {
            string reason = "closed";
            try
            {
                byte[] header = new byte[4];
                while (!closed && !peer.Dead)
                {
                    if (!ReadExact(peer.Stream, header, 4)) break;
                    int size = BitConverter.ToInt32(header, 0);
                    if (size <= 0 || size > MaxPacket) { reason = "bad packet"; break; }
                    byte[] body = new byte[size];
                    if (!ReadExact(peer.Stream, body, size)) break;
                    Push(Kind.Data, peer.Id, body, null);
                }
            }
            catch (Exception e) { reason = e.Message; }
            Drop(peer, reason);
        }

        private static bool ReadExact(NetworkStream stream, byte[] buffer, int count)
        {
            int done = 0;
            while (done < count)
            {
                int n = stream.Read(buffer, done, count - done);
                if (n <= 0) return false;
                done += n;
            }
            return true;
        }

        private void WriteLoop(Peer peer)
        {
            try
            {
                while (!closed && !peer.Dead)
                {
                    byte[] next = null;
                    lock (peer.Outgoing) { if (peer.Outgoing.Count > 0) next = peer.Outgoing.Dequeue(); }
                    if (next == null) { peer.Wake.WaitOne(500, false); continue; }
                    peer.Stream.Write(next, 0, next.Length);
                }
            }
            catch (Exception e) { Drop(peer, e.Message); }
        }

        private void Drop(Peer peer, string reason)
        {
            lock (peers)
            {
                if (peer.Dead) return;
                peer.Dead = true;
                peers.Remove(peer.Id);
            }
            try { peer.Client.Close(); } catch (Exception) { }
            peer.Wake.Set();
            Push(Kind.Disconnected, peer.Id, null, reason);
        }

        private void Push(Kind kind, int conn, byte[] data, string reason)
        {
            lock (events) { events.Enqueue(new Event { Kind = kind, Conn = conn, Data = data, Reason = reason }); }
        }

        public void Poll()
        {
            while (!closed)
            {
                Event e;
                lock (events)
                {
                    if (events.Count == 0) return;
                    e = events.Dequeue();
                }
                if (e.Kind == Kind.Connected) { if (Connected != null) Connected(e.Conn); }
                else if (e.Kind == Kind.Disconnected) { if (Disconnected != null) Disconnected(e.Conn, e.Reason); }
                else if (Data != null) Data(e.Conn, e.Data);
            }
        }

        public void Send(int conn, byte[] data)
        {
            Peer peer;
            lock (peers) { if (!peers.TryGetValue(conn, out peer)) return; }
            byte[] framed = new byte[data.Length + 4];
            Buffer.BlockCopy(BitConverter.GetBytes(data.Length), 0, framed, 0, 4);
            Buffer.BlockCopy(data, 0, framed, 4, data.Length);
            lock (peer.Outgoing) { peer.Outgoing.Enqueue(framed); }
            peer.Wake.Set();
        }

        public void Kick(int conn)
        {
            Peer peer;
            lock (peers) { if (!peers.TryGetValue(conn, out peer)) return; }
            // Give the writer a moment to flush a final "rejected" message.
            StartThread(delegate { Thread.Sleep(400); Drop(peer, "kicked"); });
        }

        public void Close()
        {
            if (closed) return;
            List<Peer> all;
            lock (peers) { all = new List<Peer>(peers.Values); }
            // Let a farewell message leave before the sockets go away.
            Thread.Sleep(60);
            closed = true;
            try { if (listener != null) listener.Stop(); } catch (Exception) { }
            foreach (Peer peer in all)
            {
                peer.Dead = true;
                try { peer.Client.Close(); } catch (Exception) { }
                peer.Wake.Set();
            }
        }
    }
}
