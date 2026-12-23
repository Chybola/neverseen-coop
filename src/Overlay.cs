using System;
using System.Collections.Generic;
using DG.Tweening;
using SGlibrary;
using SGlibrary.Animation;
using SGlibrary.UI;
using Steamworks;
using UnityEngine;
using UnityEngine.UI;

namespace NeverseenCoop
{
    /// <summary>All the windows of the mod: co-op menu, list of players, fight invitations and short notices.</summary>
    public static class Overlay
    {
        private class Note { public string Text; public bool Error, Shown; public float Until; }

        private const int FriendsOnPage = 5;

        private static readonly List<Note> notes = new List<Note>();
        private static bool open, friendsOpen, settingsOpen;
        private static string address;
        private static InputField addressField;
        private static int friendsPage;
        private static List<KeyValuePair<CSteamID, string>> friends = new List<KeyValuePair<CSteamID, string>>();
        private static readonly HashSet<ulong> invited = new HashSet<ulong>();
        private static float friendsAt;
        private static List<string> ownAddresses = new List<string>();
        private static Action whenOnTitle;
        private static bool quitting;
        private static float nextRefresh, goToTitleAt;

        private static readonly UiView window = new UiView(() => Ui.Windows);
        private static readonly UiView side = new UiView(() => Ui.Hud);
        private static readonly UiView invitation = new UiView(() => Ui.Hud);
        private static readonly UiView hint = new UiView(() => Ui.Hud);
        private static readonly UiView messages = new UiView(() => Ui.Notes);

        public static bool IsOpen { get { return open; } set { open = value; settingsOpen = false; Refresh(); } }

        private static bool OnTitle { get { return Game.Scene == ScenesId.MainTitle && !ScenesManager.Transitioning; } }

        // ---------------------------------------------------------------- events

        public static void Toast(string text, bool error)
        {
            Note same = notes.Find(n => n.Text == text);
            if (same != null) { same.Until = Time.realtimeSinceStartup + (error ? 8f : 4f); return; }
            Plugin.Log.LogInfo("[" + text + "]");
            notes.Add(new Note { Text = text, Error = error, Until = Time.realtimeSinceStartup + (error ? 8f : 4f) });
            if (notes.Count > 4) notes.RemoveAt(0);
            Refresh();
        }

        public static void Ping()
        {
            try { Sfx.Play("Rewards1", 1.5f); } catch (Exception) { }
        }

        public static void OnSessionStarted()
        {
            IsOpen = false;
            friendsOpen = false;
            invited.Clear();
            LanDiscovery.StopSearching();
            // The title screen shows the save slots, so it has to be drawn again for the co-op ones.
            if (Game.Scene == ScenesId.MainTitle) MainBase.sceneManager.LoadScene(ScenesId.MainTitle);
        }

        public static void Quit() { quitting = true; }

        public static void OnSessionEnded()
        {
            LanDiscovery.StopAnswering();
            friendsOpen = false;
            if (Game.Scene == ScenesId.MainTitle && !quitting) MainBase.sceneManager.LoadScene(ScenesId.MainTitle);
        }

        // ---------------------------------------------------------------- starting and joining

        /// <summary>Sessions begin on the title screen only, so a solo hero is saved and put away first.</summary>
        private static void OnTitleDo(Action action)
        {
            if (OnTitle) { action(); return; }
            whenOnTitle = action;
            goToTitleAt = 0f;
        }

        public static void HostSteam()
        {
            OnTitleDo(delegate
            {
                Session.Host(SteamTransport.Host(Plugin.MaxPlayers, false));
                Session.Steam.OpenInviteDialog();
            });
        }

        public static void HostLan()
        {
            OnTitleDo(delegate
            {
                try
                {
                    Session.Host(TcpTransport.Host(Plugin.Port, false));
                    LanDiscovery.StartAnswering(Plugin.Port);
                    ownAddresses = LanDiscovery.OwnAddresses();
                }
                catch (Exception e)
                {
                    Toast(Txt.T("Nie udało się założyć gry: ", "Could not host: ") + e.Message, true);
                }
            });
        }

        public static void JoinAddress(string text)
        {
            string host = text.Trim();
            int port = Plugin.Port;
            int colon = host.LastIndexOf(':');
            if (colon > 0 && int.TryParse(host.Substring(colon + 1), out port)) host = host.Substring(0, colon);
            if (host.Length == 0) return;
            OnTitleDo(delegate { Session.Join(TcpTransport.Join(host, port)); });
        }

        private static void JoinSteam(CSteamID lobby)
        {
            OnTitleDo(delegate { Session.Join(SteamTransport.Join(lobby)); });
        }

        public static void SkipTutorial()
        {
            Game.Resolve<Tutorial>().Skip();
        }

        // ---------------------------------------------------------------- frame

        /// <summary>Shows changes at once instead of at the next regular look, ten times a second.</summary>
        private static void Refresh() { nextRefresh = 0f; }

        public static void Update()
        {
            Keys(Input.GetKeyDown);
            if (whenOnTitle != null && OnTitle)
            {
                Action action = whenOnTitle;
                whenOnTitle = null;
                action();
            }
            else if (whenOnTitle != null && !ScenesManager.Transitioning && Time.realtimeSinceStartup > goToTitleAt)
            {
                goToTitleAt = Time.realtimeSinceStartup + 3f; // The game ignores this now and then, for example while a scene still fades in.
                if (Game.InWorld) Game.Save.Save();
                Game.Navigate(ScenesId.MainTitle);
            }
            bool search = open && !Session.Active && !Session.Connecting;
            if (search && !LanDiscovery.Searching) LanDiscovery.StartSearching();
            if (!search && LanDiscovery.Searching) LanDiscovery.StopSearching();
            float now = Time.realtimeSinceStartup;
            notes.RemoveAll(n => n.Until < now);
            if (now < nextRefresh || !Ui.Ready) return;
            nextRefresh = now + 0.1f;
            ShowWindow();
            ShowSide();
            ShowInvitation();
            ShowHint();
            ShowNotes();
        }

        private static void Keys(Func<KeyCode, bool> pressed)
        {
            if (Lobby.Invited == null)
            {
                if (pressed(Plugin.MenuKey)) IsOpen = !open;
            }
            else if (!Lobby.Accepted) // The menu stays closed meanwhile, or it would jump up after the answer.
            {
                if (pressed(Plugin.JoinKey)) { Lobby.Accept(); Refresh(); }
                else if (pressed(Plugin.DeclineKey)) { Lobby.Decline(); Refresh(); }
            }
        }

        // ---------------------------------------------------------------- the window in the middle

        /// <summary>The one window that blocks the game while it is shown.</summary>
        private static void ShowWindow()
        {
            if (Plugin.Invites.HasPending) window.Show("steam", OnTitle.ToString(), BuildSteamInvite);
            else if (whenOnTitle != null) window.Hide();
            else if (Session.Connecting) window.Show("connecting", Session.Transport.Describe, BuildConnecting);
            else if (Lobby.Gathering)
            {
                string state = Lobby.Title;
                foreach (KeyValuePair<byte, Lobby.Answer> a in Lobby.Answers) state += "|" + Session.NameOf(a.Key) + a.Value;
                window.Show("gathering", state, BuildGathering);
            }
            else if (!open || Lobby.Invited != null) window.Hide(); // An invitation to a fight must not be hidden behind the menu.
            else if (settingsOpen) window.Show("settings", Txt.Mode + Rules.Health + "/" + Rules.Power + Rules.Mine, BuildSettings);
            else if (Session.Active) window.Show("party", PartyState(), BuildParty);
            else
            {
                string state = SteamTransport.Available.ToString();
                foreach (LanGame g in LanDiscovery.Games) state += "|" + g.Name + g.Address + g.Port + g.Players;
                bool typing = addressField != null && addressField.isFocused;
                window.Show("start", state, BuildStart);
                // A game that appears in the list must not interrupt typing.
                if (typing && !addressField.isFocused) { addressField.ActivateInputField(); addressField.MoveTextEnd(false); }
            }
        }

        private static UiWindow Window(RectTransform root, float width, string title, Action close)
        {
            Ui.Picture(Ui.Fill(root, "Dim"), null, new Color(0.04f, 0.02f, 0f, 0.62f));
            return new UiWindow(root, width, title, close);
        }

        private static void CloseWindow() { IsOpen = false; }

        /// <summary>Every button also makes sure that its effect is on screen right away.</summary>
        private static Action Do(Action action) { return delegate { action(); Refresh(); }; }

        private static void BuildStart(RectTransform root)
        {
            UiWindow w = Window(root, 1000f, Txt.T("GRAJ RAZEM", "PLAY TOGETHER"), CloseWindow);
            w.Body.Text(Txt.T("Każdy ma własnego bohatera, a złoto, dom, obóz i wyspa są wspólne.",
                "Everyone has their own hero; gold, home, camp and the island are shared."), 30, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter, 0f);
            w.Body.Text(Txt.T("Twoje zwykłe zapisy zostają nietknięte.", "Your solo saves stay untouched."),
                26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 26f);

            w.Body.Heading(Txt.T("ZAŁÓŻ GRĘ", "HOST A GAME"), 12f);
            RectTransform[] host = w.Body.Split(2, 96f, 6f);
            UiButton steam = Ui.Button(host[0], Txt.T("PRZEZ STEAM", "ON STEAM"), "ButtonRed", 38, Do(HostSteam));
            Ui.Button(host[1], Txt.T("W SIECI LAN", "ON THE LAN"), "TabMiddleSelected", 38, Do(HostLan));
            RectTransform[] about = w.Body.Split(2, 34f, 26f);
            Ui.Write(about[0], SteamTransport.Available ? Txt.T("zaprosisz znajomych z listy", "invite friends from your list")
                : Txt.T("uruchom grę przez Steam", "start the game through Steam"), 25, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter);
            Ui.Write(about[1], Txt.T("także Radmin i Hamachi", "Radmin and Hamachi too"), 25, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter);
            if (!SteamTransport.Available) steam.Off();

            w.Body.Heading(Txt.T("DOŁĄCZ", "JOIN"), 12f);
            List<LanGame> games = LanDiscovery.Games;
            if (games.Count == 0)
                w.Body.Text(Txt.T("Szukam gier w Twojej sieci…  Zaproszenie ze Steama otworzy się samo.",
                    "Looking for games on your network…  A Steam invitation opens by itself."), 26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 14f);
            for (int i = 0; i < games.Count && i < 3; i++)
            {
                LanGame g = games[i];
                RectTransform row = w.Body.Row(76f, 10f);
                Ui.Picture(row, "Slot", Color.white);
                Ui.Outline(Ui.Write(Ui.Node(row, "Name", 24f, 0f, 330f, 74f), g.Name, 32, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                Ui.Write(Ui.Node(row, "Address", 360f, 0f, 260f, 74f), g.Address + "   " + g.Players + "/" + Plugin.MaxPlayers, 27, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleLeft);
                string target = g.Address + ":" + g.Port;
                Ui.Button(RightEnd(row, 210f, 64f), Txt.T("DOŁĄCZ", "JOIN"), "ButtonRed", 30, Do(delegate { JoinAddress(target); }));
            }
            if (address == null) address = Plugin.LastAddress;
            RectTransform line = w.Body.Row(76f, 22f);
            addressField = Ui.Input(Ui.Node(line, "Address", 0f, 0f, w.Body.Width - 230f, 76f), address,
                Txt.T("adres IP hosta", "host IP address"), delegate(string v) { address = v; });
            Ui.Button(RightEnd(line, 212f, 76f), Txt.T("DOŁĄCZ", "JOIN"), "TabMiddle", 30, Do(delegate
            {
                if (address.Trim().Length == 0) return;
                Plugin.LastAddress = address.Trim();
                JoinAddress(address);
            }));
            Ui.Button(Middle(w.Body.Row(68f, 0f), 360f), Txt.T("USTAWIENIA", "SETTINGS"), "TabMiddle", 30, Do(OpenSettings));
            w.Finish();
        }

        /// <summary>A place for a button at the right end of a row.</summary>
        private static RectTransform RightEnd(RectTransform row, float width, float height)
        {
            RectTransform r = Ui.Pin(Ui.Node(row, "Side", 0f, 0f, width, height), 1f, 0.5f, 0f, 0f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(-width / 2f - (row.sizeDelta.y - height) / 2f, 0f);
            return r;
        }

        private static RectTransform Middle(RectTransform row, float width)
        {
            return Ui.Pin(Ui.Node(row, "Middle", 0f, 0f, width, row.sizeDelta.y), 0.5f, 0.5f, 0f, 0f);
        }

        // ---------------------------------------------------------------- settings

        private static void OpenSettings() { settingsOpen = true; }

        private static void BuildSettings(RectTransform root)
        {
            UiWindow w = Window(root, 900f, Txt.T("USTAWIENIA", "SETTINGS"), CloseWindow);
            w.Body.Heading(Txt.T("JĘZYK MODA", "LANGUAGE OF THE MOD"), 12f);
            RectTransform[] l = w.Body.Split(3, 80f, 30f);
            LanguageButton(l[0], "auto", Txt.T("JAK W WINDOWS", "SAME AS WINDOWS"));
            LanguageButton(l[1], "pl", "POLSKI");
            LanguageButton(l[2], "en", "ENGLISH");

            w.Body.Heading(Txt.T("SIŁA WROGÓW", "ENEMY STRENGTH"), 10f);
            w.Body.Text(Txt.T("Tyle wrogowie zyskują za każdego dodatkowego gracza w walce.", "What enemies gain for every extra player in a fight."),
                27, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 14f);
            StrengthRow(w, "Health", Txt.T("Życie", "Health"), Rules.Health, 0.25f, v => Rules.Set(v, Rules.Power));
            StrengthRow(w, "Power", Txt.T("Obrażenia", "Damage"), Rules.Power, 0.1f, v => Rules.Set(Rules.Health, v));
            w.Body.Text(Rules.Mine ? Txt.T("W co-opie liczą się ustawienia hosta. Zmiana działa od następnej walki.", "In co-op the host's settings count. A change works from the next fight on.")
                : Txt.T("W tej grze ustawia to host.", "In this game the host decides."), 25, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 24f);

            RectTransform[] end = w.Body.Split(2, 84f, 0f);
            Ui.Button(end[0], Txt.T("GOTOWE", "DONE"), "ButtonRed", 32, Do(delegate { settingsOpen = false; }));
            UiButton normal = Ui.Button(end[1], Txt.T("DOMYŚLNA SIŁA", "DEFAULT STRENGTH"), "TabMiddle", 32,
                Do(delegate { Rules.Set(Plugin.NormalHealth, Plugin.NormalPower); }));
            if (!Rules.Mine) normal.Off();
            w.Finish();
        }

        private static void LanguageButton(RectTransform on, string mode, string name)
        {
            on.name = "Language " + mode;
            Ui.Button(on, name, Plugin.Language == mode ? "TabMiddleSelected" : "TabMiddle", 28, Do(delegate { Plugin.Language = mode; }));
        }

        private static void StrengthRow(UiWindow w, string id, string name, float value, float step, Action<float> set)
        {
            RectTransform row = w.Body.Row(84f, 10f);
            Ui.Picture(row, "Slot", Color.white);
            Ui.Write(Ui.Node(row, "Name", 28f, 0f, 320f, 82f), name, 32, Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleLeft);
            float right = row.sizeDelta.x;
            // Steps lead to round values, also from an odd number typed into the settings file.
            UiButton less = StepButton(row, id + " less", right - 368f, "-", delegate { set((Mathf.Ceil(value / step - 0.01f) - 1f) * step); });
            Ui.Outline(Ui.Write(Ui.Node(row, "Value", right - 320f, 0f, 224f, 82f), "+" + Mathf.RoundToInt(value * 100f) + "%", 36, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleCenter), 2.5f);
            UiButton more = StepButton(row, id + " more", right - 48f, "+", delegate { set((Mathf.Floor(value / step + 0.01f) + 1f) * step); });
            if (!Rules.Mine || value <= 0f) less.Off();
            if (!Rules.Mine || value >= Plugin.MostExtra) more.Off();
        }

        private static UiButton StepButton(RectTransform row, string id, float middle, string sign, Action clicked)
        {
            RectTransform r = Ui.Node(row, id, 0f, 0f, 72f, 66f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(middle, -42f);
            return Ui.Button(r, sign, "TabMiddleSelected", 44, Do(clicked));
        }

        private static void BuildConnecting(RectTransform root)
        {
            UiWindow w = Window(root, 720f, Txt.T("ŁĄCZENIE…", "CONNECTING…"), null);
            w.Body.Text(Session.Transport.Describe, 32, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter, 30f);
            Ui.Button(Middle(w.Body.Row(84f, 0f), 300f), Txt.T("ANULUJ", "CANCEL"), "TabMiddle", 34,
                Do(delegate { Session.Close(Txt.T("Anulowano łączenie", "Connection cancelled")); }));
            w.Finish();
        }

        private static void BuildSteamInvite(RectTransform root)
        {
            UiWindow w = Window(root, 820f, Txt.T("ZAPROSZENIE", "INVITATION"), null);
            w.Body.Text(Txt.T("Znajomy ze Steama zaprasza Cię do wspólnej gry.", "A Steam friend invites you to play together."),
                32, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter, 6f);
            if (!OnTitle)
                w.Body.Text(Txt.T("Twoja obecna gra zostanie zapisana i wrócisz do menu.", "Your current game will be saved and you will return to the menu."),
                    27, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 0f);
            w.Body.Y += 24f;
            RectTransform[] b = w.Body.Split(2, 88f, 0f);
            Ui.Button(b[0], Txt.T("DOŁĄCZ", "JOIN"), "ButtonRed", 36, Do(delegate
            {
                CSteamID lobby = Plugin.Invites.Pending;
                Plugin.Invites.Pending = CSteamID.Nil;
                Session.Close(null);
                JoinSteam(lobby);
            }));
            Ui.Button(b[1], Txt.T("NIE TERAZ", "NOT NOW"), "TabMiddle", 36, Do(delegate { Plugin.Invites.Pending = CSteamID.Nil; }));
            w.Finish();
        }

        // ---------------------------------------------------------------- the party

        private static string PartyState()
        {
            string state = "";
            foreach (PlayerInfo p in Session.Players.Values) state += PlayerState(p);
            if (Session.Steam == null || !Session.IsHost) return state;
            if (friendsOpen && Time.realtimeSinceStartup - friendsAt > 10f)
            {
                friends = Session.Steam.OnlineFriends();
                friendsAt = Time.realtimeSinceStartup;
            }
            state += friendsOpen + "/" + friendsPage + "/" + Session.Steam.LobbyReady + "/" + invited.Count;
            if (friendsOpen) foreach (KeyValuePair<CSteamID, string> f in friends) state += "|" + f.Value;
            return state;
        }

        /// <summary>Everything about a player that our windows show.</summary>
        private static string PlayerState(PlayerInfo p)
        {
            int look = 0;
            if (p.Skin != null)
                foreach (KeyValuePair<string, SlotState> s in p.Skin)
                    look = look * 31 + (s.Value.attachment ?? "").GetHashCode() + s.Value.color.GetHashCode() + (s.Value.hidden ? 1 : 0);
            return p.Id + p.Name + "/" + p.HasHero + p.Level + p.Scene + p.InTutorial + look + "|";
        }

        private static void BuildParty(RectTransform root)
        {
            UiWindow w = Window(root, 960f, Txt.T("WASZA DRUŻYNA", "YOUR PARTY"), CloseWindow);
            bool steam = Session.Steam != null && Session.IsHost;
            foreach (PlayerInfo p in Session.Players.Values) PartyRow(w.Body.Row(100f, 10f), p);
            for (int i = Session.Players.Count; i < Plugin.MaxPlayers && !friendsOpen; i++)
            {
                RectTransform row = w.Body.Row(58f, 10f);
                Ui.Picture(row, "Slot", new Color(1f, 1f, 1f, 0.28f));
                Ui.Write(Ui.Fill(row, "Free"), Txt.T("wolne miejsce", "empty slot"), 27, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter);
            }
            w.Body.Y += 12f;
            if (steam)
            {
                if (friendsOpen) BuildFriends(w);
                RectTransform[] b = w.Body.Split(2, 84f, 18f);
                Ui.Button(b[0], friendsOpen ? Txt.T("SCHOWAJ LISTĘ", "HIDE THE LIST") : Txt.T("ZAPROŚ ZNAJOMYCH", "INVITE FRIENDS"), "ButtonRed", 32,
                    Do(delegate { friendsOpen = !friendsOpen; friendsPage = 0; friendsAt = -100f; }));
                Ui.Button(b[1], Txt.T("OKNO STEAMA", "STEAM WINDOW"), "TabMiddleSelected", 32, Do(delegate { Session.Steam.OpenInviteDialog(); }));
            }
            else if (Session.IsHost)
            {
                w.Body.Text(Txt.T("Znajomi w tej samej sieci zobaczą Twoją grę w menu „Graj razem”.",
                    "Friends on the same network see your game in their co-op menu."), 28, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter, 4f);
                if (ownAddresses.Count > 0)
                    w.Body.Text(Txt.T("Twój adres: ", "Your address: ") + string.Join("   ", ownAddresses.ToArray()), 27, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 0f);
                w.Body.Y += 20f;
            }
            RectTransform[] end = w.Body.Split(3, 84f, 10f);
            Ui.Button(end[0], Txt.T("WRÓĆ DO GRY", "BACK TO THE GAME"), steam ? "TabMiddle" : "ButtonRed", 32, CloseWindow);
            Ui.Button(end[1], Txt.T("USTAWIENIA", "SETTINGS"), "TabMiddle", 32, Do(OpenSettings));
            Ui.Button(end[2], Session.IsHost ? Txt.T("ZAKOŃCZ CO-OP", "END CO-OP") : Txt.T("ODŁĄCZ SIĘ", "DISCONNECT"), "TabMiddle", 32, Do(delegate
            {
                IsOpen = false;
                Session.Close(null);
                Toast(Txt.T("Co-op zakończony", "Co-op ended"), false);
            }));
            w.Body.Text(Txt.T("Klawisz " + Plugin.MenuKey + " otwiera i zamyka to okno.", "Press " + Plugin.MenuKey + " to open or close this window."),
                24, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 0f);
            w.Finish();
        }

        private static void PartyRow(RectTransform row, PlayerInfo p)
        {
            Ui.Picture(row, "Slot", Color.white);
            Ui.Portrait(Ui.Node(row, "Face", 8f, 7f, 86f, 86f), p);
            Ui.Outline(Ui.Write(Ui.Node(row, "Name", 118f, 0f, 390f, 98f), Session.NameOf(p.Id).ToUpper(), 38, p.Color, Ui.Look.Bold, TextAnchor.MiddleLeft), 2.5f);
            if (p.HasHero)
                Ui.Outline(Ui.Write(Ui.Node(row, "Level", 510f, 0f, 110f, 98f), Txt.T("POZ. ", "LV. ") + p.Level, 30, Color.white, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
            Ui.Write(Ui.Node(row, "Place", row.sizeDelta.x - 224f, 0f, 200f, 98f), Txt.Place(p), 28, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleRight);
        }

        private static void BuildFriends(UiWindow w)
        {
            int pages = Mathf.Max(1, (friends.Count + FriendsOnPage - 1) / FriendsOnPage);
            friendsPage = Mathf.Clamp(friendsPage, 0, pages - 1);
            w.Body.Heading(Txt.T("ZNAJOMI ONLINE", "FRIENDS ONLINE"), 10f);
            if (friends.Count == 0)
                w.Body.Text(Txt.T("Nikt ze znajomych nie jest teraz online.", "None of your friends are online."), 27, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 14f);
            for (int i = friendsPage * FriendsOnPage; i < friends.Count && i < (friendsPage + 1) * FriendsOnPage; i++)
            {
                CSteamID who = friends[i].Key;
                RectTransform row = w.Body.Row(64f, 6f);
                Ui.Picture(row, "Slot", Color.white);
                Ui.Write(Ui.Node(row, "Name", 24f, 0f, 540f, 62f), friends[i].Value, 30, Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleLeft);
                bool sent = invited.Contains(who.m_SteamID);
                UiButton b = Ui.Button(RightEnd(row, 200f, 56f), sent ? Txt.T("WYSŁANO", "SENT") : Txt.T("ZAPROŚ", "INVITE"), "TabMiddleSelected", 26,
                    Do(delegate { if (Session.Steam != null && Session.Steam.Invite(who)) invited.Add(who.m_SteamID); }));
                if (sent || !Session.Steam.LobbyReady) b.Off();
            }
            if (pages > 1)
            {
                RectTransform[] b = w.Body.Split(3, 56f, 0f);
                UiButton back = Ui.Button(b[0], Txt.T("WSTECZ", "BACK"), "TabMiddle", 26, Do(delegate { friendsPage--; }));
                Ui.Write(b[1], (friendsPage + 1) + " / " + pages, 28, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter);
                UiButton next = Ui.Button(b[2], Txt.T("DALEJ", "NEXT"), "TabMiddle", 26, Do(delegate { friendsPage++; }));
                if (friendsPage == 0) back.Off();
                if (friendsPage == pages - 1) next.Off();
            }
            w.Body.Y += 16f;
        }

        // ---------------------------------------------------------------- before a fight

        private static void BuildGathering(RectTransform root)
        {
            UiWindow w = Window(root, 820f, Txt.T("DO WALKI!", "TO BATTLE!"), null);
            w.Body.Text(Lobby.Title, 40, Ui.Ink, Ui.Look.Loud, TextAnchor.MiddleCenter, 2f);
            w.Body.Text(Txt.T("Czekam na drużynę…", "Waiting for the party…"), 28, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 18f);
            foreach (KeyValuePair<byte, Lobby.Answer> a in Lobby.Answers)
            {
                PlayerInfo p = Session.Get(a.Key);
                if (p == null) continue;
                bool joined = a.Value == Lobby.Answer.Joined, refused = a.Value == Lobby.Answer.Declined;
                RectTransform row = w.Body.Row(92f, 10f);
                Ui.Picture(row, "Slot", Color.white);
                Ui.Portrait(Ui.Node(row, "Face", 7f, 6f, 80f, 80f), p);
                Ui.Outline(Ui.Write(Ui.Node(row, "Name", 108f, 0f, 320f, 90f), Session.NameOf(p.Id).ToUpper(), 36, p.Color, Ui.Look.Bold, TextAnchor.MiddleLeft), 2.5f);
                Ui.Outline(Ui.Write(Ui.Node(row, "Answer", row.sizeDelta.x - 244f, 0f, 220f, 90f),
                    joined ? Txt.T("DOŁĄCZA", "JOINING") : refused ? Txt.T("NIE TERAZ", "NOT NOW") : Txt.T("czeka…", "waiting…"), 30,
                    joined ? UIAnimation.ColorValueUp : refused ? UIAnimation.ColorValueDown : Ui.Pale,
                    joined || refused ? Ui.Look.Bold : Ui.Look.Plain, TextAnchor.MiddleRight), 2f);
            }
            w.Body.Y += 14f;
            RectTransform[] b = w.Body.Split(2, 88f, 0f);
            Ui.Button(b[0], Txt.T("ZACZNIJ TERAZ", "START NOW"), "ButtonRed", 34, Do(delegate { if (Lobby.Gathering) Lobby.StartFight(); }));
            Ui.Button(b[1], Txt.T("ANULUJ", "CANCEL"), "TabMiddle", 34, Do(delegate { if (Lobby.Gathering) Lobby.Cancel(); }));
            w.Finish();
        }

        private static void ShowInvitation()
        {
            Lobby.Invitation i = Lobby.Invited;
            if (i == null || window.Visible) { invitation.Hide(); return; }
            invitation.Show("invitation" + i.Id, Session.NameOf(i.Leader) + i.Title + i.Level + Lobby.Accepted, delegate(RectTransform root)
            {
                RectTransform box = Ui.Pin(Ui.Node(root, "Window", 0f, 0f, 760f, 236f), 0.5f, 1f, 0f, -96f);
                Ui.Picture(box, "FramePopUp", Color.white);
                UiColumn c = new UiColumn(box, 60f, 48f, 640f);
                c.Text(Session.NameOf(i.Leader) + Txt.T(" zaprasza do walki!", " invites you to a fight!"), 34, Ui.Ink, Ui.Look.Loud, TextAnchor.MiddleCenter, 0f);
                c.Text(i.Title + (i.Level > 0 ? Txt.T(", poziom ", ", level ") + i.Level : ""), 28, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 10f);
                if (Lobby.Accepted) c.Text(Txt.T("Dołączasz, zaraz ruszamy…", "Joining, starting soon…"), 32, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter, 0f);
                else
                {
                    RectTransform[] b = c.Split(2, 72f, 0f);
                    Ui.Button(b[0], Txt.T("DOŁĄCZ (", "JOIN (") + Plugin.JoinKey + ")", "ButtonRed", 30, Do(delegate { if (Lobby.Invited != null) Lobby.Accept(); }));
                    Ui.Button(b[1], Txt.T("NIE TERAZ (", "NOT NOW (") + Plugin.DeclineKey + ")", "TabMiddle", 30, Do(delegate { if (Lobby.Invited != null) Lobby.Decline(); }));
                }
                box.sizeDelta = new Vector2(760f, c.Y + 46f);
            });
        }

        // ---------------------------------------------------------------- small things over the game

        /// <summary>The co-op button on the title screen, or the list of players while playing.</summary>
        private static void ShowSide()
        {
            if (Game.Resolve<EscapeMenu>().Menu.Visible) side.Hide();
            else if (OnTitle) side.Show("title", Session.Active + "/" + Session.Players.Count, BuildTitle);
            else if (!Session.Active || !Game.InWorld || (Battle.On && !Battle.Current.Over) || ScenesManager.Transitioning) side.Hide();
            else
            {
                string state = Tutorial.Running.ToString();
                foreach (PlayerInfo p in Session.Players.Values) state += PlayerState(p);
                side.Show("players", state, BuildPlayers);
            }
        }

        private static void BuildTitle(RectTransform root)
        {
            RectTransform button = Ui.Pin(Ui.Node(root, "Button", 0f, 0f, 430f, 92f), 0.5f, 1f, 0f, 0f);
            button.pivot = new Vector2(0.5f, 0.5f);
            button.anchoredPosition = new Vector2(0f, Session.Active ? -432f : -450f);
            Ui.Button(button, Session.Active ? Txt.T("DRUŻYNA CO-OP  ", "CO-OP PARTY  ") + Session.Players.Count + "/" + Plugin.MaxPlayers
                : Txt.T("GRAJ RAZEM (CO-OP)", "PLAY TOGETHER (CO-OP)"), "TabMiddleSelected", 36, delegate { IsOpen = true; });
            if (!Session.Active) return;
            Ui.Outline(Ui.Write(Ui.Pin(Ui.Node(root, "Hint", 0f, 0f, 1000f, 36f), 0.5f, 1f, 0f, -480f),
                Txt.T("Wybierz miejsce zapisu i stwórz swojego bohatera", "Pick a save slot and create your hero"), 30, Color.white, Ui.Look.Bold, TextAnchor.MiddleCenter), 2.5f);
        }

        private static void BuildPlayers(RectTransform root)
        {
            const float RowHeight = 66f;
            float y = 0f;
            RectTransform list = Ui.Pin(Ui.Node(root, "Players", 0f, 0f, 330f, 10f), 1f, 1f, -24f, -136f);
            foreach (PlayerInfo p in Session.Players.Values)
            {
                RectTransform row = Ui.Node(list, "Player", 0f, y, 330f, RowHeight);
                Ui.Plate(row);
                Ui.Portrait(Ui.Node(row, "Face", 5f, 4f, 57f, 57f), p);
                Ui.Outline(Ui.Write(Ui.Node(row, "Name", 74f, 4f, 190f, 34f), Session.NameOf(p.Id), 27, p.Color, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                Ui.Write(Ui.Node(row, "Place", 74f, 33f, 240f, 26f), Txt.Place(p), 22, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleLeft);
                if (p.HasHero) Ui.Outline(Ui.Write(Ui.Node(row, "Level", 260f, 4f, 56f, 34f), p.Level.ToString(), 27, Color.white, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
                y += RowHeight + 5f;
            }
            Ui.Button(HudButton(list, y), Txt.T("MENU CO-OP (", "CO-OP MENU (") + Plugin.MenuKey + ")", "TabMiddle", 24, delegate { IsOpen = true; });
            if (Tutorial.Running)
                Ui.Button(HudButton(list, y + 64f), Txt.T("POMIŃ SAMOUCZEK", "SKIP THE TUTORIAL"), "TabMiddleSelected", 24, Do(SkipTutorial));
        }

        private static RectTransform HudButton(RectTransform list, float y)
        {
            RectTransform r = Ui.Node(list, "Button", 165f, y + 29f, 330f, 58f);
            r.pivot = new Vector2(0.5f, 0.5f);
            return r;
        }

        private static void ShowHint()
        {
            string text = null;
            if (Battle.On)
            {
                if (Battle.Current.WaitingFor != null) text = Txt.T("Czekam na: ", "Waiting for: ") + Battle.Current.WaitingFor;
                else if (Battle.Current.LocalHeroDown) text = Txt.T("Poległeś, ale drużyna walczy dalej", "You have fallen, but your party fights on");
            }
            if (text == null) { hint.Hide(); return; }
            hint.Show("hint", text, delegate(RectTransform root)
            {
                RectTransform box = Ui.Pin(Ui.Node(root, "Hint", 0f, 0f, 700f, 74f), 0.5f, 1f, 0f, -130f);
                Ui.Plate(box);
                Text t = Ui.Write(Ui.Fill(box, "Text"), text, 34, Color.white, Ui.Look.Bold, TextAnchor.MiddleCenter);
                Ui.Outline(t, 2.5f);
                box.sizeDelta = new Vector2(t.preferredWidth + 140f, 74f);
            });
        }

        private static void ShowNotes()
        {
            if (notes.Count == 0) { messages.Hide(); return; }
            string state = "";
            foreach (Note n in notes) state += n.Text + "|";
            messages.Show("notes", state, delegate(RectTransform root)
            {
                float y = 330f; // Above the portrait of the hero.
                for (int i = notes.Count - 1; i >= 0; i--)
                {
                    Note n = notes[i];
                    RectTransform box = Ui.Pin(Ui.Node(root, "Note", 0f, 0f, 400f, 70f), 0f, 0f, 24f, y);
                    Ui.Picture(Ui.Fill(box, "Paper"), "FramePaper", Color.white).raycastTarget = false;
                    RectTransform area = Ui.Fill(box, "Text");
                    area.offsetMin = new Vector2(40f, 4f);
                    area.offsetMax = new Vector2(-40f, 0f);
                    Text t = Ui.Write(area, n.Text, 29, n.Error ? new Color(0.63f, 0.11f, 0.03f) : Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter);
                    box.sizeDelta = new Vector2(Mathf.Min(t.preferredWidth + 90f, 1100f), 70f);
                    box.sizeDelta = new Vector2(box.sizeDelta.x, Mathf.Max(70f, t.preferredHeight + 34f));
                    if (!n.Shown)
                    {
                        box.anchoredPosition = new Vector2(-box.sizeDelta.x, y);
                        box.DOAnchorPosX(24f, 0.35f).SetEase(Ease.OutCubic).SetUpdate(true);
                    }
                    n.Shown = true;
                    y += box.sizeDelta.y + 8f;
                }
            });
        }
    }
}
