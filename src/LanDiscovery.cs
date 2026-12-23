using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

namespace NeverseenCoop
{
    public class LanGame
    {
        public string Address;
        public int Port;
        public string Name;
        public int Players;
        public string Version;
        public float SeenAt;
    }

    /// <summary>
    /// Finds games on the local network. The searching player asks with a small UDP broadcast and every host answers directly,
    /// so nothing is announced while nobody is looking.
    /// </summary>
    public static class LanDiscovery
    {
        private const string Question = "NSCOOP?";
        private const string Answer = "NSCOOP!";
        private const float ForgetAfter = 5f;

        private static UdpClient answering;
        private static UdpClient searching;
        private static int gamePort;
        private static float nextAsk;
        private static readonly Dictionary<string, LanGame> found = new Dictionary<string, LanGame>();

        public static bool Searching { get { return searching != null; } }

        public static List<LanGame> Games
        {
            get
            {
                List<LanGame> list = new List<LanGame>(found.Values);
                list.Sort((a, b) => string.CompareOrdinal(a.Address, b.Address));
                return list;
            }
        }

        /// <summary>Starts answering searches. A failure only means friends have to type the address by hand.</summary>
        public static void StartAnswering(int port)
        {
            StopAnswering();
            gamePort = port;
            try
            {
                answering = new UdpClient();
                answering.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                answering.Client.Bind(new IPEndPoint(IPAddress.Any, Plugin.DiscoveryPort));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("LAN discovery is off: " + e.Message);
                StopAnswering();
            }
        }

        public static void StopAnswering()
        {
            Dispose(ref answering);
        }

        public static void StartSearching()
        {
            if (searching != null) return;
            found.Clear();
            nextAsk = 0f;
            try
            {
                searching = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
                searching.EnableBroadcast = true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("LAN search failed: " + e.Message);
                Dispose(ref searching);
            }
        }

        public static void StopSearching()
        {
            Dispose(ref searching);
            found.Clear();
        }

        private static void Dispose(ref UdpClient client)
        {
            if (client != null) try { client.Close(); } catch (Exception) { }
            client = null;
        }

        public static void Update()
        {
            if (answering != null) AnswerQuestions();
            if (searching != null) Search();
        }

        private static void AnswerQuestions()
        {
            try
            {
                while (answering.Available > 0)
                {
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] packet = answering.Receive(ref from);
                    using (BinaryReader r = new BinaryReader(new MemoryStream(packet)))
                        if (r.ReadString() != Question) continue;
                    byte[] reply = Session.Pack(w =>
                    {
                        w.Write(Answer);
                        w.Write(Plugin.Network);
                        w.Write(gamePort);
                        w.Write(Session.NameOf(Session.Me));
                        w.Write((byte)Session.Players.Count);
                    });
                    answering.Send(reply, reply.Length, from);
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
        }

        private static void Search()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= nextAsk)
            {
                nextAsk = now + 1f;
                byte[] question = Session.Pack(w => w.Write(Question));
                foreach (IPAddress target in BroadcastAddresses())
                    try { searching.Send(question, question.Length, new IPEndPoint(target, Plugin.DiscoveryPort)); }
                    catch (SocketException) { }
            }
            try
            {
                while (searching.Available > 0)
                {
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] packet = searching.Receive(ref from);
                    using (BinaryReader r = new BinaryReader(new MemoryStream(packet)))
                    {
                        if (r.ReadString() != Answer) continue;
                        LanGame game = new LanGame
                        {
                            Address = from.Address.ToString(), Version = r.ReadString(), Port = r.ReadInt32(),
                            Name = r.ReadString(), Players = r.ReadByte(), SeenAt = now
                        };
                        if (game.Name.Length > 40) game.Name = game.Name.Substring(0, 40);
                        found[game.Address + ":" + game.Port] = game;
                    }
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
            foreach (KeyValuePair<string, LanGame> old in new Dictionary<string, LanGame>(found))
                if (now - old.Value.SeenAt > ForgetAfter) found.Remove(old.Key);
        }

        /// <summary>The broadcast address of every network card, because Windows sends 255.255.255.255 through only one of them.</summary>
        private static List<IPAddress> BroadcastAddresses()
        {
            List<IPAddress> list = new List<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
            try
            {
                foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (UnicastIPAddressInformation own in card.GetIPProperties().UnicastAddresses)
                    {
                        if (own.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(own.Address)) continue;
                        byte[] address = own.Address.GetAddressBytes();
                        byte[] mask = Mask(own);
                        for (int i = 0; i < 4; i++) address[i] |= (byte)~mask[i];
                        IPAddress broadcast = new IPAddress(address);
                        if (!list.Contains(broadcast)) list.Add(broadcast);
                    }
                }
            }
            catch (Exception) { }
            return list;
        }

        private static byte[] Mask(UnicastIPAddressInformation own)
        {
            // Unity's old Mono does not report the mask on every system; home networks are /24.
            try { if (own.IPv4Mask != null && !own.IPv4Mask.Equals(IPAddress.Any)) return own.IPv4Mask.GetAddressBytes(); }
            catch (Exception) { }
            return new byte[] { 255, 255, 255, 0 };
        }

        /// <summary>This computer's addresses, shown to the host in case someone has to type them in.</summary>
        public static List<string> OwnAddresses()
        {
            List<string> list = new List<string>();
            try
            {
                foreach (IPAddress a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)
                        && !a.ToString().StartsWith("169.254.")) list.Add(a.ToString()); // 169.254 is a card without a network.
            }
            catch (Exception) { }
            return list;
        }
    }
}
