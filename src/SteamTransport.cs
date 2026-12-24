using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>Steam lobby + Steam P2P. Friends join from an invite; Steam relays the traffic, so no ports or IPs are needed.</summary>
    public class SteamTransport : ITransport
    {
        private const int Channel = 7;
        private const string LobbyKey = "neverseen_coop";

        private readonly Dictionary<int, CSteamID> byConn = new Dictionary<int, CSteamID>();
        private readonly Dictionary<ulong, int> bySteam = new Dictionary<ulong, int>();
        private readonly Queue<Action> pending = new Queue<Action>();
        private readonly Dictionary<CSteamID, float> leaving = new Dictionary<CSteamID, float>();
        private readonly Dictionary<CSteamID, float> knocking = new Dictionary<CSteamID, float>();

        private CSteamID lobby = CSteamID.Nil;
        private CSteamID hostId = CSteamID.Nil;
        private int nextId;
        private bool closed;
        private bool inviteWhenReady;
        /// <summary>Where we were a guest last, and with whom. When the host leaves, Steam makes another guest the owner of the lobby.</summary>
        private static CSteamID lastLobby = CSteamID.Nil, lastHost = CSteamID.Nil;

        private CallResult<LobbyCreated_t> lobbyCreated;
        private CallResult<LobbyEnter_t> lobbyEntered;
        private Callback<LobbyChatUpdate_t> lobbyChat;
        private Callback<P2PSessionRequest_t> p2pRequest;
        private Callback<P2PSessionConnectFail_t> p2pFail;

        public bool IsHost { get; private set; }
        public bool LobbyReady { get { return lobby != CSteamID.Nil; } }
        public string Describe { get { return "Steam"; } }

        public event Action<int> Connected;
        public event Action<int, string> Disconnected;
        public event Action<int, byte[]> Data;

        public static bool Available
        {
            get { try { return SteamManager.Initialized; } catch (Exception) { return false; } }
        }

        private SteamTransport(bool host)
        {
            IsHost = host;
            lobbyChat = Callback<LobbyChatUpdate_t>.Create(OnLobbyChat);
            p2pRequest = Callback<P2PSessionRequest_t>.Create(OnP2PRequest);
            p2pFail = Callback<P2PSessionConnectFail_t>.Create(OnP2PFail);
            SteamNetworking.AllowP2PPacketRelay(true);
        }

        public static SteamTransport Host(int maxPlayers, bool privateLobby)
        {
            SteamTransport t = new SteamTransport(true);
            t.lobbyCreated = CallResult<LobbyCreated_t>.Create(t.OnLobbyCreated);
            t.lobbyCreated.Set(SteamMatchmaking.CreateLobby(
                privateLobby ? ELobbyType.k_ELobbyTypePrivate : ELobbyType.k_ELobbyTypeFriendsOnly, maxPlayers));
            return t;
        }

        public static SteamTransport Join(CSteamID lobbyId)
        {
            SteamTransport t = new SteamTransport(false);
            t.lobbyEntered = CallResult<LobbyEnter_t>.Create(t.OnLobbyEntered);
            t.lobbyEntered.Set(SteamMatchmaking.JoinLobby(lobbyId));
            return t;
        }

        /// <summary>Opens Steam's own "invite friends" window. If the lobby is still being created it opens as soon as it is ready.</summary>
        public void OpenInviteDialog()
        {
            if (LobbyReady) SteamFriends.ActivateGameOverlayInviteDialog(lobby);
            else inviteWhenReady = true;
        }

        public List<KeyValuePair<CSteamID, string>> OnlineFriends()
        {
            List<KeyValuePair<CSteamID, string>> list = new List<KeyValuePair<CSteamID, string>>();
            int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (int i = 0; i < count; i++)
            {
                CSteamID id = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (SteamFriends.GetFriendPersonaState(id) == EPersonaState.k_EPersonaStateOffline) continue;
                list.Add(new KeyValuePair<CSteamID, string>(id, SteamFriends.GetFriendPersonaName(id)));
            }
            list.Sort((a, b) => string.Compare(a.Value, b.Value, StringComparison.CurrentCultureIgnoreCase));
            return list;
        }

        public bool Invite(CSteamID friend)
        {
            return LobbyReady && SteamMatchmaking.InviteUserToLobby(lobby, friend);
        }

        private void OnLobbyCreated(LobbyCreated_t e, bool ioFailure)
        {
            if (closed)
            {
                if (!ioFailure && e.m_eResult == EResult.k_EResultOK) SteamMatchmaking.LeaveLobby(new CSteamID(e.m_ulSteamIDLobby)); // Cancelled meanwhile.
                return;
            }
            if (ioFailure || e.m_eResult != EResult.k_EResultOK)
            {
                string reason = ioFailure ? "Steam I/O" : e.m_eResult.ToString();
                pending.Enqueue(delegate { if (Disconnected != null) Disconnected(-1, reason); });
                return;
            }
            lobby = new CSteamID(e.m_ulSteamIDLobby);
            SteamMatchmaking.SetLobbyData(lobby, LobbyKey, Plugin.Network);
            Plugin.Log.LogInfo("Steam lobby ready");
            if (inviteWhenReady) { inviteWhenReady = false; OpenInviteDialog(); }
        }

        private void OnLobbyEntered(LobbyEnter_t e, bool ioFailure)
        {
            if (closed)
            {
                if (!ioFailure) SteamMatchmaking.LeaveLobby(new CSteamID(e.m_ulSteamIDLobby));
                return;
            }
            if (ioFailure || e.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                pending.Enqueue(delegate { if (Disconnected != null) Disconnected(0, Txt.T("nie udało się wejść do lobby", "could not enter the lobby")); });
                return;
            }
            lobby = new CSteamID(e.m_ulSteamIDLobby);
            hostId = SteamMatchmaking.GetLobbyOwner(lobby);
            if (lobby == lastLobby && hostId != lastHost)
            {
                pending.Enqueue(delegate { if (Disconnected != null) Disconnected(0, Txt.T("hosta już tam nie ma", "the host is no longer there")); });
                return;
            }
            lastLobby = lobby;
            lastHost = hostId;
            byConn[0] = hostId;
            bySteam[hostId.m_SteamID] = 0;
            pending.Enqueue(delegate { if (Connected != null) Connected(0); });
        }

        private bool InLobby(CSteamID user)
        {
            if (!LobbyReady) return false;
            int n = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < n; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i) == user) return true;
            return false;
        }

        private void OnP2PRequest(P2PSessionRequest_t e)
        {
            if (!closed) knocking[e.m_steamIDRemote] = Time.realtimeSinceStartup + 20f;
            LetIn();
        }

        /// <summary>Only people who are in our lobby may talk to us. Their first message can get here before Steam tells us that they entered.</summary>
        private void LetIn()
        {
            foreach (KeyValuePair<CSteamID, float> k in new Dictionary<CSteamID, float>(knocking))
            {
                bool welcome = InLobby(k.Key);
                if (welcome) SteamNetworking.AcceptP2PSessionWithUser(k.Key);
                if (welcome || k.Value < Time.realtimeSinceStartup) knocking.Remove(k.Key);
            }
        }

        private void OnP2PFail(P2PSessionConnectFail_t e)
        {
            DropUser(e.m_steamIDRemote, "P2P " + e.m_eP2PSessionError);
        }

        private void OnLobbyChat(LobbyChatUpdate_t e)
        {
            if (closed || !LobbyReady || e.m_ulSteamIDLobby != lobby.m_SteamID) return;
            if (e.m_rgfChatMemberStateChange != (uint)EChatMemberStateChange.k_EChatMemberStateChangeEntered)
                DropUser(new CSteamID(e.m_ulSteamIDUserChanged), "left");
        }

        private void DropUser(CSteamID user, string reason)
        {
            int conn;
            if (closed || !bySteam.TryGetValue(user.m_SteamID, out conn)) return;
            bySteam.Remove(user.m_SteamID);
            byConn.Remove(conn);
            leaving[user] = Time.realtimeSinceStartup + 3f; // Closing at once would throw away our last message, such as "the game is full".
            pending.Enqueue(delegate { if (Disconnected != null) Disconnected(conn, reason); });
        }

        public void Poll()
        {
            while (pending.Count > 0 && !closed) pending.Dequeue()();
            if (knocking.Count > 0) LetIn();
            if (leaving.Count > 0)
                foreach (KeyValuePair<CSteamID, float> l in new Dictionary<CSteamID, float>(leaving))
                {
                    if (l.Value > Time.realtimeSinceStartup) continue;
                    leaving.Remove(l.Key);
                    if (!bySteam.ContainsKey(l.Key.m_SteamID)) SteamNetworking.CloseP2PSessionWithUser(l.Key);
                }
            uint size;
            while (!closed && SteamNetworking.IsP2PPacketAvailable(out size, Channel))
            {
                byte[] buffer = new byte[size];
                uint read;
                CSteamID from;
                if (!SteamNetworking.ReadP2PPacket(buffer, size, out read, out from, Channel)) break;
                int conn;
                if (!bySteam.TryGetValue(from.m_SteamID, out conn))
                {
                    if (!IsHost || !InLobby(from)) continue;
                    conn = ++nextId;
                    byConn[conn] = from;
                    bySteam[from.m_SteamID] = conn;
                    if (Connected != null) Connected(conn);
                }
                if (read != size) Array.Resize(ref buffer, (int)read);
                if (Data != null) Data(conn, buffer);
            }
        }

        public void Send(int conn, byte[] data)
        {
            CSteamID to;
            if (closed || !byConn.TryGetValue(conn, out to)) return;
            SteamNetworking.SendP2PPacket(to, data, (uint)data.Length, EP2PSend.k_EP2PSendReliable, Channel);
        }

        public void Kick(int conn)
        {
            CSteamID user;
            if (byConn.TryGetValue(conn, out user)) DropUser(user, "kicked");
        }

        public void Close()
        {
            if (closed) return;
            closed = true;
            foreach (CSteamID user in byConn.Values) SteamNetworking.CloseP2PSessionWithUser(user);
            foreach (CSteamID user in leaving.Keys) SteamNetworking.CloseP2PSessionWithUser(user);
            if (LobbyReady) SteamMatchmaking.LeaveLobby(lobby);
            lobby = CSteamID.Nil;
            lobbyChat.Unregister();
            p2pRequest.Unregister();
            p2pFail.Unregister();
        }
    }

    /// <summary>Listens for accepted Steam invites for as long as the game runs, including the one that launched the game.</summary>
    public class SteamInvites
    {
        private Callback<GameLobbyJoinRequested_t> joinRequested;
        private bool started;

        /// <summary>Lobby the player accepted an invite to and that has not been joined yet.</summary>
        public CSteamID Pending = CSteamID.Nil;

        public bool HasPending { get { return Pending != CSteamID.Nil; } }

        public void Update()
        {
            if (started || !SteamTransport.Available) return;
            started = true;
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(delegate (GameLobbyJoinRequested_t e) { Pending = e.m_steamIDLobby; });
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                ulong id;
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out id)) Pending = new CSteamID(id);
            }
            Plugin.Log.LogInfo("Steam invites enabled");
        }
    }
}
