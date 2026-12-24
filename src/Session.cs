using System;
using System.Collections.Generic;
using System.IO;
using AnimationSpine;
using Hero;
using SGlibrary.Animation;
using UnityEngine;

namespace NeverseenCoop
{
    public enum Msg : byte
    {
        Hello = 1, Welcome, Reject, PlayerLeft, Status, Ping, Bye, Rules, Say, Gift, GiftAnswer,
        More = 12, Race, Text, // Unknown to version 2.0, which skips them.
        Card, Goals, Mark, Extra, Level, // And these to everything before 3.0.
        WorldRequest = 20, WorldFull, WorldDelta, MoneyDelta, MoneyTotal,
        Gear = 25, Vote, Live, Cup, // Unknown to everything with less than 4 features.
        Invite = 40, InviteCancel, Join, Decline, Start, Ready, Leave, Return,
        Wave = 60, WaveReady, Turn, TurnDone, Priority, Act, ActEnd, Stance,
        Hit, Hp, HpSync, Heal, Die, StatusAdd, StatusTick, StatusClear, Capture,
        Raise, Back, Snapshot, Boost
    }

    /// <summary>What everyone knows about one player: identity, whereabouts and the look and strength of their hero.</summary>
    public class PlayerInfo
    {
        public byte Id;
        public string Name = "?";
        public int Level = 1;
        public ScenesId Scene;
        public bool HasHero;
        public bool CanJoin;
        public bool InTutorial;
        public float MaxHp = 1f;
        /// <summary>Duels won since this session began.</summary>
        public int DuelsWon;
        /// <summary>The fight this player lost the connection to and now plays on alone, or 0.</summary>
        public int LostFight;
        public int[] Records = new int[NeverseenCoop.Records.Count];
        public Dictionary<string, SlotState> Skin;

        // Told by Msg.More, so friends with version 2.0 leave these empty.
        public string Version = "", Spot = "";
        /// <summary>What the mod over there can do, see Plugin.Features. 0 when it does not tell.</summary>
        public byte Features;
        /// <summary>The training that is going on, as an index into Records.Trainings, or -1.</summary>
        public int Training = -1;
        public int Combo;

        // Told by Msg.Card, so everybody before version 3.0 leaves these empty.
        public float[] Feats = new float[NeverseenCoop.Feats.Count];
        /// <summary>The badge whose title this hero wears, counted from 1, or 0 for none.</summary>
        public int Title;
        /// <summary>The farthest stages in the endless fights with 2, 3 and 4 players.</summary>
        public readonly int[] Depths = new int[NeverseenCoop.Depths.Count];
        /// <summary>Has not touched the keyboard or the mouse for a while.</summary>
        public bool Away;
        /// <summary>We have heard their deeds before, so whatever is new in them has just happened.</summary>
        public bool Card;

        /// <summary>Changes with everything that can be seen of the hero.</summary>
        public int Look { get; private set; }

        /// <summary>This player's mod has at least these features, see Plugin.Features. Older ones only tell their version, and there it was the first number.</summary>
        public bool Knows(int version)
        {
            if (Features > 0) return Features >= version;
            int dot = Version.IndexOf('.'), major;
            return int.TryParse(dot < 0 ? Version : Version.Substring(0, dot), out major) && major >= version;
        }

        /// <summary>A number that differs when anything of what Write sends has changed. Asked twice a second, so it creates nothing.</summary>
        public int Print()
        {
            LookAgain();
            int print = Look;
            print = print * 31 + Name.GetHashCode();
            print = print * 31 + Level;
            print = print * 31 + (int)Scene;
            print = print * 31 + (HasHero ? 1 : 0) + (CanJoin ? 2 : 0) + (InTutorial ? 4 : 0);
            print = print * 31 + MaxHp.GetHashCode();
            print = print * 31 + DuelsWon;
            print = print * 31 + LostFight;
            foreach (int record in Records) print = print * 31 + record;
            return print;
        }

        private void LookAgain()
        {
            int look = Skin == null ? 0 : Skin.Count;
            if (Skin != null)
                foreach (KeyValuePair<string, SlotState> slot in Skin)
                {
                    SlotState s = slot.Value;
                    look = look * 31 + (s.attachment == null ? 0 : s.attachment.GetHashCode());
                    look = look * 31 + (s.defaultAttachment == null ? 0 : s.defaultAttachment.GetHashCode());
                    look = look * 31 + (s.previousAttachment == null ? 0 : s.previousAttachment.GetHashCode());
                    look = look * 31 + s.color.GetHashCode();
                    look = look * 31 + (s.hidden ? 1 : 0) + (s.overHide ? 2 : 0) + (s.overShow ? 4 : 0);
                }
            Look = look;
        }

        public Color Color { get { return Palette[Id % Palette.Length]; } }

        private static readonly Color[] Palette =
        {
            new Color(1f, 0.82f, 0.32f), new Color(0.45f, 0.83f, 1f),
            new Color(0.62f, 0.95f, 0.5f), new Color(1f, 0.58f, 0.75f)
        };

        public void Write(BinaryWriter w)
        {
            w.Write(Name);
            w.Write(Level);
            w.Write((int)Scene);
            w.Write(HasHero);
            w.Write(CanJoin);
            w.Write(InTutorial);
            w.Write(MaxHp);
            w.Write(DuelsWon);
            w.Write(LostFight);
            foreach (int record in Records) w.Write(record);
            w.Write(Skin == null ? 0 : Skin.Count);
            if (Skin == null) return;
            foreach (KeyValuePair<string, SlotState> slot in Skin)
            {
                SlotState s = slot.Value;
                w.Write(slot.Key);
                w.Write(s.attachment ?? "");
                w.Write(s.defaultAttachment ?? "");
                w.Write(s.previousAttachment ?? "");
                w.Write(s.sourceSlot ?? "");
                w.Write(s.color.r); w.Write(s.color.g); w.Write(s.color.b); w.Write(s.color.a);
                w.Write((byte)((s.hidden ? 1 : 0) | (s.overHide ? 2 : 0) | (s.overShow ? 4 : 0)));
            }
        }

        public void Read(BinaryReader r)
        {
            Name = r.ReadString();
            Level = r.ReadInt32();
            Scene = (ScenesId)r.ReadInt32();
            HasHero = r.ReadBoolean();
            CanJoin = r.ReadBoolean();
            InTutorial = r.ReadBoolean();
            MaxHp = r.ReadSingle();
            DuelsWon = r.ReadInt32();
            LostFight = r.ReadInt32();
            Records = new int[NeverseenCoop.Records.Count];
            for (int i = 0; i < Records.Length; i++) Records[i] = r.ReadInt32();
            int count = r.ReadInt32();
            if (count <= 0 || count > 500) { Skin = null; LookAgain(); return; }
            Skin = new Dictionary<string, SlotState>();
            for (int i = 0; i < count; i++)
            {
                string key = r.ReadString();
                SlotState s = new SlotState(r.ReadString(), "");
                s.defaultAttachment = r.ReadString();
                s.previousAttachment = r.ReadString();
                s.sourceSlot = r.ReadString();
                s.color = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                byte flags = r.ReadByte();
                s.hidden = (flags & 1) != 0;
                s.overHide = (flags & 2) != 0;
                s.overShow = (flags & 4) != 0;
                Skin[key] = s;
            }
            LookAgain();
        }

        /// <summary>A private copy, so that an animated stand-in can hide weapons without touching the shared data.</summary>
        public Dictionary<string, SlotState> CloneSkin()
        {
            Dictionary<string, SlotState> copy = new Dictionary<string, SlotState>();
            foreach (KeyValuePair<string, SlotState> slot in Skin)
            {
                SlotState s = slot.Value;
                copy[slot.Key] = new SlotState(s.attachment, s.sourceSlot)
                {
                    defaultAttachment = s.defaultAttachment, previousAttachment = s.previousAttachment,
                    color = s.color, hidden = s.hidden, overHide = s.overHide, overShow = s.overShow
                };
            }
            return copy;
        }
    }

    /// <summary>The group of connected players. Guests talk only to the host, which relays messages between them.</summary>
    public static class Session
    {
        public const byte All = 255;
        public const byte HostId = 0;
        private const float TimeoutSeconds = 30f, HandshakeSeconds = 20f, HelloEvery = 4f, RetryFor = 60f, RetryEvery = 5f;

        /// <summary>Lets the host recognise a guest who comes back after a lost connection.</summary>
        private struct Pass { public int Key, Visit; }

        private static ITransport transport;
        private static readonly Dictionary<int, byte> connToPlayer = new Dictionary<int, byte>();
        private static readonly Dictionary<byte, int> playerToConn = new Dictionary<byte, int>();
        private static readonly Dictionary<byte, float> lastHeard = new Dictionary<byte, float>();
        /// <summary>Connections that have not introduced themselves yet, and since when.</summary>
        private static readonly Dictionary<int, float> strangers = new Dictionary<int, float>();
        private static readonly Dictionary<byte, Pass> passes = new Dictionary<byte, Pass>();
        private static float nextPing, nextStatus, joiningSince, nextHello, retryUntil, nextTry;
        /// <summary>How we came in, to do the same again after a lost connection. Only a guest has one.</summary>
        private static Func<ITransport> way;
        private static Pass mine;
        private static int lastStatus;
        private static readonly MemoryStream parcel = new MemoryStream();
        private static readonly BinaryWriter parcelWriter = new BinaryWriter(parcel);
        private static bool forceStatus, ranInBackground;

        public static readonly SortedDictionary<byte, PlayerInfo> Players = new SortedDictionary<byte, PlayerInfo>();
        public static byte Me { get; private set; }
        public static bool IsHost { get; private set; }
        /// <summary>Connected (or hosting) and past the handshake.</summary>
        public static bool Active { get; private set; }
        public static bool Connecting { get { return transport != null && !Active && !Reconnecting; } }
        /// <summary>The connection broke and we are trying to get back in. The player keeps playing meanwhile.</summary>
        public static bool Reconnecting { get; private set; }
        /// <summary>Differs from one hosted game to the next.</summary>
        public static int Number { get; private set; }
        public static ITransport Transport { get { return transport; } }
        public static SteamTransport Steam { get { return transport as SteamTransport; } }

        public static PlayerInfo Get(byte id)
        {
            PlayerInfo p;
            return Players.TryGetValue(id, out p) ? p : null;
        }

        public static string NameOf(byte id)
        {
            PlayerInfo p = Get(id);
            return p == null || !p.HasHero ? Txt.T("Gracz ", "Player ") + (id + 1) : p.Name;
        }

        public static void Host(ITransport t)
        {
            Close(null);
            Attach(t);
            IsHost = true;
            Active = true;
            Me = HostId;
            Number = Random();
            Players[Me] = new PlayerInfo { Id = Me };
            SaveProfile.Use(true);
            Overlay.OnSessionStarted();
        }

        public static void Join(Func<ITransport> how)
        {
            Close(null);
            way = how;
            mine = new Pass { Key = Random() };
            GoIn();
        }

        private static int Random() { return UnityEngine.Random.Range(1, int.MaxValue) ^ (Environment.TickCount & 0xFFFE); }

        private static void GoIn()
        {
            mine.Visit++;
            Attach(way());
            IsHost = false;
            joiningSince = Time.realtimeSinceStartup;
            nextHello = float.MaxValue;
        }

        private static void Attach(ITransport t)
        {
            if (!Reconnecting) ranInBackground = Application.runInBackground;
            transport = t;
            t.Connected += OnConnected;
            t.Disconnected += OnDisconnected;
            t.Data += OnData;
            Application.runInBackground = true;
            forceStatus = true;
        }

        /// <summary>Leaves the session. A reason is shown to the player; null means they chose to leave.</summary>
        public static void Close(string reason)
        {
            if (transport == null && !Reconnecting) return;
            bool wasIn = Active || Reconnecting;
            Hang();
            Reconnecting = false;
            way = null;
            Application.runInBackground = ranInBackground; // Alone, the game stops while its window is in the background.
            Duels.Reset();
            Chat.Lines.Clear();
            WorldSync.Forget();
            if (reason != null) Overlay.Toast(reason, true);
            if (wasIn) Overlay.OnSessionEnded();
        }

        /// <summary>Ends the connection, or the attempt to make one.</summary>
        private static void Hang()
        {
            if (transport == null) return;
            bool wasActive = Active;
            if (Active) Send(Msg.Bye, All, null);
            ITransport old = transport;
            transport = null;
            Active = false;
            old.Close();
            if (!wasActive) return; // Nobody was here yet, and what is kept for our return has to stay.
            Lobby.Reset();
            Race.Reset();
            Whereabouts.TellAgain();
            Feats.TellAgain();
            Goals.Reset();
            Marks.Reset();
            Gifts.Reset();
            Gear.Reset();
            Votes.Reset();
            Cup.Reset();
            Live.Reset();
            Battle.OnSessionClosed();
            WorldSync.Reset();
            Players.Clear();
            connToPlayer.Clear();
            playerToConn.Clear();
            lastHeard.Clear();
            strangers.Clear();
            passes.Clear();
            Rules.Reset();
        }

        /// <summary>A guest whose connection broke goes on playing and tries to get back in for a while.</summary>
        private static void Lost(string reason)
        {
            Overlay.Toast(reason, true);
            WorldSync.Keep();
            Reconnecting = true;
            Hang();
            retryUntil = Time.realtimeSinceStartup + RetryFor;
            nextTry = Time.realtimeSinceStartup + 1f;
        }

        private static void Failed(string reason)
        {
            if (Reconnecting) { Plugin.Log.LogInfo("Not yet: " + reason); Hang(); }
            else Close(reason);
        }

        private static void Retry()
        {
            if (transport != null) return;
            float now = Time.realtimeSinceStartup;
            if (now > retryUntil) { Close(Txt.T("Nie udało się połączyć ponownie", "Could not reconnect")); return; }
            if (now < nextTry) return;
            nextTry = now + RetryEvery;
            GoIn();
        }

        public static void Update()
        {
            if (Reconnecting) Retry();
            if (transport == null) return;
            transport.Poll();
            if (transport == null) return;
            float now = Time.realtimeSinceStartup;
            if (!Active)
            {
                if (now - joiningSince > HandshakeSeconds)
                    Failed(Txt.T("Nie udało się połączyć: host nie odpowiada", "Could not connect: the host does not answer"));
                else if (now >= nextHello) SayHello(); // Steam may drop the first one while the host does not know yet that we are in the lobby.
                return;
            }
            if (now >= nextPing)
            {
                nextPing = now + 3f;
                Send(Msg.Ping, All, null);
                foreach (KeyValuePair<byte, float> heard in new Dictionary<byte, float>(lastHeard))
                {
                    if (now - heard.Value < TimeoutSeconds) continue;
                    if (!IsHost) { Lost(Txt.T("Utracono połączenie z hostem", "Lost connection to the host")); return; }
                    int conn;
                    if (playerToConn.TryGetValue(heard.Key, out conn)) { transport.Kick(conn); RemovePlayer(heard.Key); }
                }
                foreach (KeyValuePair<int, float> stranger in new Dictionary<int, float>(strangers))
                    if (now - stranger.Value > HandshakeSeconds) { strangers.Remove(stranger.Key); transport.Kick(stranger.Key); }
            }
            if (now >= nextStatus || forceStatus)
            {
                nextStatus = now + 0.5f;
                SendStatus();
            }
        }

        /// <summary>Makes sure the others have the current look and health of our hero before a fight.</summary>
        public static void PushStatusNow()
        {
            forceStatus = true;
            if (Active) SendStatus();
        }

        private static void SendStatus()
        {
            PlayerInfo me = Players[Me];
            Game.FillLocalInfo(me);
            int print = me.Print();
            if (print == lastStatus && !forceStatus) return;
            lastStatus = print;
            forceStatus = false;
            Send(Msg.Status, All, me.Write);
        }

        public static byte[] Pack(Action<BinaryWriter> write)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                BinaryWriter w = new BinaryWriter(ms);
                write(w);
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>Like Pack, but in one buffer that is used again and again.</summary>
        private static byte[] PackMessage(Msg type, byte to, Action<BinaryWriter> write)
        {
            parcel.SetLength(0);
            parcelWriter.Write((byte)type);
            parcelWriter.Write(Me);
            parcelWriter.Write(to);
            if (write != null) write(parcelWriter);
            parcelWriter.Flush();
            return parcel.ToArray();
        }

        public static void Send(Msg type, byte to, Action<BinaryWriter> write)
        {
            if (transport == null || (to == Me && Active) || (IsHost && playerToConn.Count == 0)) return;
            byte[] packet = PackMessage(type, to, write);
            if (!IsHost) { transport.Send(0, packet); return; }
            Forward(packet, to, Me);
        }

        private static void Forward(byte[] packet, byte to, byte except)
        {
            foreach (KeyValuePair<byte, int> target in playerToConn)
                if (target.Key != except && (to == All || to == target.Key)) transport.Send(target.Value, packet);
        }

        private static void OnConnected(int conn)
        {
            if (IsHost) { strangers[conn] = Time.realtimeSinceStartup; return; }
            joiningSince = Time.realtimeSinceStartup;
            if (!Reconnecting) Overlay.Toast(Txt.T("Połączono, czekam na hosta…", "Connected, waiting for the host…"), false);
            SayHello();
        }

        private static void SayHello()
        {
            nextHello = Time.realtimeSinceStartup + HelloEvery;
            transport.Send(0, Pack(w =>
            {
                w.Write((byte)Msg.Hello);
                w.Write(All);
                w.Write(HostId);
                w.Write(Plugin.Network);
                w.Write(mine.Key); // Version 2.0 stops reading before this.
                w.Write(mine.Visit);
            }));
        }

        private static void OnDisconnected(int conn, string reason)
        {
            Plugin.Log.LogInfo("Disconnected " + conn + ": " + reason);
            if (conn == -1) { Close(Txt.T("Steam nie utworzył lobby: ", "Steam did not create a lobby: ") + reason); return; }
            if (!IsHost)
            {
                if (Active) Lost(Txt.T("Rozłączono z hostem", "Disconnected from the host"));
                else Failed(Txt.T("Nie udało się połączyć: ", "Could not connect: ") + reason);
                return;
            }
            strangers.Remove(conn);
            byte id;
            if (connToPlayer.TryGetValue(conn, out id)) RemovePlayer(id);
        }

        private static void RemovePlayer(byte id)
        {
            int conn;
            if (playerToConn.TryGetValue(id, out conn)) { connToPlayer.Remove(conn); playerToConn.Remove(id); }
            if (IsHost) Send(Msg.PlayerLeft, All, w => w.Write(id));
            ForgetPlayer(id);
        }

        private static void ForgetPlayer(byte id)
        {
            if (!Players.ContainsKey(id)) return;
            Overlay.Toast(NameOf(id) + Txt.T(" wychodzi z gry", " left the game"), false);
            Lobby.OnPlayerGone(id);
            Race.OnPlayerGone(id);
            Battle.OnPlayerGone(id);
            Gifts.OnPlayerGone(id);
            Gear.OnPlayerGone(id);
            Votes.OnPlayerGone(id);
            Cup.OnPlayerGone(id);
            Live.OnPlayerGone(id);
            WorldSync.OnPlayerGone(id);
            Players.Remove(id);
            lastHeard.Remove(id);
            passes.Remove(id);
        }

        /// <summary>The number a guest keeps for as long as they do not leave by themselves, or 0.</summary>
        public static int KeyOf(byte id)
        {
            Pass p;
            return passes.TryGetValue(id, out p) ? p.Key : 0;
        }

        /// <summary>True when there is more in the message than version 2.0 writes.</summary>
        public static bool HasMore(BinaryReader r) { return r.BaseStream.Position < r.BaseStream.Length; }

        private static void OnData(int conn, byte[] packet)
        {
            try
            {
                using (BinaryReader r = new BinaryReader(new MemoryStream(packet)))
                {
                    Msg type = (Msg)r.ReadByte();
                    byte from = r.ReadByte();
                    byte to = r.ReadByte();
                    if (IsHost)
                    {
                        if (type == Msg.Hello)
                        {
                            string version = r.ReadString();
                            OnHello(conn, version, HasMore(r) ? new Pass { Key = r.ReadInt32(), Visit = r.ReadInt32() } : new Pass());
                            return;
                        }
                        // The connection decides who is speaking, not the packet.
                        if (!connToPlayer.TryGetValue(conn, out from)) return;
                        packet[1] = from;
                        if (to != HostId) Forward(packet, to, from);
                        if (to != HostId && to != All) return;
                    }
                    lastHeard[IsHost ? from : HostId] = Time.realtimeSinceStartup;
                    Handle(type, from, r);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Message failed: " + e);
            }
        }

        /// <summary>Whoever comes back does not have to wait until we notice that their old connection is dead.</summary>
        private static void PutOut(Pass pass, int conn)
        {
            foreach (KeyValuePair<byte, Pass> p in passes)
            {
                if (p.Value.Key != pass.Key || p.Value.Visit == pass.Visit) continue;
                int old = playerToConn[p.Key];
                RemovePlayer(p.Key);
                if (old != conn) transport.Kick(old);
                return;
            }
        }

        private static void OnHello(int conn, string version, Pass pass)
        {
            if (pass.Key != 0) PutOut(pass, conn);
            if (connToPlayer.ContainsKey(conn)) return;
            strangers.Remove(conn);
            string problem = null; // In both languages, because the guest may use the other one.
            if (version != Plugin.Network)
                problem = "Różne wersje moda: host ma " + Plugin.Network + ", Ty masz " + version + "\nMod versions differ: the host has " + Plugin.Network + ", you have " + version;
            else if (Players.Count >= Plugin.MaxPlayers)
                problem = "Gra jest pełna\nThe game is full";
            if (problem != null)
            {
                transport.Send(conn, Pack(w => { w.Write((byte)Msg.Reject); w.Write(HostId); w.Write(All); w.Write(problem); }));
                transport.Kick(conn);
                return;
            }
            byte id = 1;
            while (Players.ContainsKey(id)) id++;
            connToPlayer[conn] = id;
            playerToConn[id] = conn;
            lastHeard[id] = Time.realtimeSinceStartup;
            Players[id] = new PlayerInfo { Id = id };
            if (pass.Key != 0) { passes[id] = pass; WorldSync.OnPlayerBack(id, pass.Key); }
            Send(Msg.Welcome, id, w =>
            {
                w.Write(id);
                w.Write(Players.Count);
                foreach (PlayerInfo p in Players.Values) { w.Write(p.Id); p.Write(w); }
            });
            Rules.Send(id);
            // Lets the other guests know that this player exists.
            byte[] status = Pack(w => { w.Write((byte)Msg.Status); w.Write(id); w.Write(All); Players[id].Write(w); });
            Forward(status, All, id);
            Whereabouts.TellAgain();
            Feats.TellAgain();
            Goals.TellAgain();
            Overlay.Toast(Txt.T("Dołącza nowy gracz", "A new player is joining"), false);
        }

        private static void Handle(Msg type, byte from, BinaryReader r)
        {
            switch (type)
            {
                case Msg.Welcome:
                    Me = r.ReadByte();
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++)
                    {
                        PlayerInfo p = new PlayerInfo { Id = r.ReadByte() };
                        p.Read(r);
                        Players[p.Id] = p;
                    }
                    Active = true;
                    forceStatus = true;
                    if (Reconnecting) Overlay.Toast(Txt.T("Połączono ponownie", "Connected again"), false);
                    Reconnecting = false;
                    SaveProfile.Use(true);
                    Overlay.OnSessionStarted();
                    break;
                case Msg.Reject:
                    string[] problem = r.ReadString().Split('\n');
                    string english = problem[problem.Length - 1];
                    System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(english, "^Mod versions differ: the host has (.+), you have (.+)$");
                    Failed(m.Success ? Txt.T("Różne wersje moda: host ma ", "Mod versions differ: the host has ") + m.Groups[1].Value + Txt.T(", Ty masz ", ", you have ") + m.Groups[2].Value
                        : Txt.T(problem[0], english));
                    break;
                case Msg.Bye:
                    if (IsHost) RemovePlayer(from);
                    else if (from == HostId) Close(Txt.T("Host zakończył grę", "The host ended the game"));
                    break;
                case Msg.PlayerLeft:
                    ForgetPlayer(r.ReadByte());
                    break;
                case Msg.Status:
                    PlayerInfo info = Get(from);
                    if (info == null)
                    {
                        Players[from] = info = new PlayerInfo { Id = from };
                        Whereabouts.TellAgain();
                        Feats.TellAgain();
                    }
                    bool wasHere = info.HasHero;
                    int[] records = info.Records;
                    info.Read(r);
                    if (wasHere && info.HasHero) Records.OnNews(info, records);
                    if (!wasHere && info.HasHero) Overlay.Toast(info.Name + Txt.T(" jest w grze", " is in the game"), false);
                    break;
                case Msg.Rules:
                    if (!IsHost && from == HostId) Rules.Receive(r);
                    break;
                case Msg.Ping:
                    break;
                case Msg.Say:
                    Chat.Hear(from, r);
                    break;
                case Msg.Text:
                    Chat.Read(from, r);
                    break;
                case Msg.More:
                    Whereabouts.Handle(from, r);
                    break;
                case Msg.Race:
                    Race.Handle(from, r);
                    break;
                case Msg.Card:
                    Feats.Handle(from, r);
                    break;
                case Msg.Goals:
                    Goals.Handle(from, r);
                    break;
                case Msg.Mark:
                    Marks.Handle(from, r);
                    break;
                case Msg.Extra:
                    Battle.HandleExtra(from, r);
                    break;
                case Msg.Level:
                    Lobby.HandleLevel(from, r);
                    break;
                case Msg.Gift:
                case Msg.GiftAnswer:
                    Gifts.Handle(type, from, r);
                    break;
                case Msg.Gear:
                    Gear.Handle(from, r);
                    break;
                case Msg.Vote:
                    Votes.Handle(from, r);
                    break;
                case Msg.Cup:
                    Cup.Handle(from, r);
                    break;
                case Msg.Live:
                    Live.Handle(from, r);
                    break;
                default:
                    if ((byte)type < 40) WorldSync.Handle(type, from, r);
                    else if ((byte)type < 60 && type != Msg.Ready && type != Msg.Leave) Lobby.Handle(type, from, r);
                    else Battle.Handle(type, from, r);
                    break;
            }
        }
    }
}
