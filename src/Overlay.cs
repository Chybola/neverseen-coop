using System;
using System.Collections.Generic;
using DG.Tweening;
using Hero;
using SGlibrary;
using SGlibrary.Animation;
using SGlibrary.UI;
using Steamworks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeverseenCoop
{
    /// <summary>All the windows of the mod: co-op menu, list of players, fight invitations and short notices.</summary>
    public static partial class Overlay
    {
        private class Note { public string Text; public bool Error, Shown, IsChat; public float Until; }

        /// <summary>What the menu shows.</summary>
        private enum Page { Main, Settings, Gifts, Records, Race, Card, Goals, Journal, Solo, Arena, Live }

        private const int FriendsOnPage = 5;

        private static readonly List<Note> notes = new List<Note>();
        private static bool open, friendsOpen, saying;
        private static Page page;
        private static byte giftFor;
        private static int recordKind, sayingClosed = -1;
        private static string address;
        private static InputField addressField, chatField;
        private static string typed = "";
        private static int lastTyping = -1;
        /// <summary>Where the list on the right says what everybody is doing. A running combo changes too often to draw the list again.</summary>
        private static readonly Dictionary<byte, Text> placeTexts = new Dictionary<byte, Text>();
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
        private static readonly UiView help = new UiView(() => Ui.Hud);
        private static readonly UiView retry = new UiView(() => Ui.Hud);
        private static readonly UiView result = new UiView(() => Ui.Hud);
        private static readonly UiView phrases = new UiView(() => Ui.Hud);
        private static readonly UiView history = new UiView(() => Ui.Hud);
        private static readonly UiView race = new UiView(() => Ui.Hud);
        private static readonly UiView team = new UiView(() => Ui.Hud);
        private static readonly UiView messages = new UiView(() => Ui.Notes);

        public static bool IsOpen { get { return open; } set { open = value; page = Page.Main; Live.Stop(); Refresh(); } }

        /// <summary>The list of ready messages is open.</summary>
        private static bool Saying
        {
            get { return saying; }
            set
            {
                if (saying && !value) sayingClosed = lastTyping = Time.frameCount;
                if (!value) typed = "";
                saying = value;
                Refresh();
            }
        }

        /// <summary>Also true for the rest of the frame in which a number key closed the list.</summary>
        public static bool TakesNumberKeys { get { return saying || sayingClosed == Time.frameCount; } }

        /// <summary>A message is being typed, so no key may mean anything else. Also true for the frame after, in which Enter or Escape ended it.</summary>
        public static bool TakesAllKeys
        {
            get
            {
                if (chatField != null && chatField.isFocused) lastTyping = Time.frameCount;
                return lastTyping >= 0 && Time.frameCount - lastTyping <= 1;
            }
        }

        private static bool OnTitle { get { return Game.Scene == ScenesId.MainTitle && !ScenesManager.Transitioning; } }

        // ---------------------------------------------------------------- events

        public static void Toast(string text, bool error) { Toast(text, error, error ? 8f : 4f); }

        /// <summary>What players write to each other is private and stays out of the log.</summary>
        public static void Toast(string text, bool error, float seconds, bool isPrivate = false)
        {
            Note same = notes.Find(n => n.Text == text);
            if (same != null) { same.Until = Time.realtimeSinceStartup + seconds; return; }
            if (!isPrivate) { Plugin.Log.LogInfo("[" + text + "]"); Journal.Add(text, error); }
            notes.Add(new Note { Text = text, Error = error, IsChat = isPrivate, Until = Time.realtimeSinceStartup + seconds });
            if (notes.Count > 4) notes.RemoveAt(0);
            Refresh();
        }

        public static void Ping()
        {
            Taskbar.Blink();
            if (!Plugin.Sounds) return;
            try { Sfx.Play("Rewards1", 1.5f); } catch (Exception) { }
        }

        private static EscapeMenu escape;

        /// <summary>The game's own menu with the options is open. Looking it up is slow, so it is kept.</summary>
        private static bool Escaped
        {
            get
            {
                if (escape == null) escape = Game.Resolve<EscapeMenu>();
                return escape != null && escape.Menu.Visible;
            }
        }

        /// <summary>A window lies over the world, so nothing may hang there.</summary>
        public static bool CoversWorld { get { return window.Visible || saying || Escaped || (heroMenu.HeroMenu.Instance != null && heroMenu.HeroMenu.Instance.isActiveAndEnabled); } }

        /// <summary>A click with the middle button is meant for the world.</summary>
        public static bool WorldInReach { get { return !CoversWorld && !Dialog.Running && !Popup.Running; } }

        public static void OnSessionStarted()
        {
            IsOpen = false;
            Saying = false;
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
            OnTitleDo(delegate { Session.Join(() => TcpTransport.Join(host, port)); });
        }

        private static void JoinSteam(CSteamID lobby)
        {
            OnTitleDo(delegate { Session.Join(() => SteamTransport.Join(lobby)); });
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
            ShowHelp();
            ShowRetry();
            ShowResult();
            ShowRace();
            ShowTeam();
            ShowPhrases();
            Whereabouts.Show(window.Visible || saying || Escaped);
            ShowNotes();
        }

        /// <summary>Letters typed into a text field, such as the name of a new hero, are no answers.</summary>
        private static bool Writing
        {
            get
            {
                GameObject on = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
                InputField field = on == null ? null : on.GetComponent<InputField>();
                return field != null && field.isFocused;
            }
        }

        private static void Keys(Func<KeyCode, bool> pressed)
        {
            if (pressed(Plugin.MessageKey)) Saying = !saying && CanTalk;
            if (saying && (pressed(KeyCode.Return) || pressed(KeyCode.KeypadEnter))) EnterInChat();
            for (int i = 0; saying && !Writing && i < Chat.Count; i++)
                if (pressed(KeyCode.Alpha1 + i) || pressed(KeyCode.Keypad1 + i)) { Saying = false; Chat.Say(i); }
            if (Lobby.Invited == null)
            {
                if (pressed(Plugin.MenuKey)) IsOpen = !open;
                else if (Writing) return;
                else if (Race.Invited && pressed(Plugin.JoinKey)) { Race.Accept(); Refresh(); }
                else if (Race.Invited && pressed(Plugin.DeclineKey)) { Race.Decline(); Refresh(); }
                else if (Cup.Invited && pressed(Plugin.JoinKey)) { Cup.Answer(true); Refresh(); }
                else if (Cup.Invited && pressed(Plugin.DeclineKey)) { Cup.Answer(false); Refresh(); }
                else if (Votes.Asked && pressed(Plugin.JoinKey)) { Votes.Answer(true); Refresh(); }
                else if (Votes.Asked && pressed(Plugin.DeclineKey)) { Votes.Answer(false); Refresh(); }
                else if (pressed(Plugin.JoinKey) && Battle.On)
                {
                    if (StrikeByKey) Battle.Current.WantStrike();
                    else Battle.Current.ToggleRaise();
                    Refresh();
                }
            }
            else if (!Lobby.Accepted && !Writing) // The menu stays closed meanwhile, or it would jump up after the answer.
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
                string state = Lobby.Title + Lobby.CanChooseDanger + Lobby.Danger + "/" + Lobby.CanChooseTwists + Lobby.Twists;
                foreach (KeyValuePair<byte, Lobby.Answer> a in Lobby.Answers) state += "|" + Session.NameOf(a.Key) + a.Value + IsAway(a.Key);
                window.Show("gathering", state, BuildGathering);
            }
            else if (Race.At == Race.Step.Asking)
            {
                string state = Race.Training + "";
                foreach (KeyValuePair<byte, Lobby.Answer> a in Race.Answers) state += "|" + Session.NameOf(a.Key) + a.Value + IsAway(a.Key);
                window.Show("race", state, BuildRaceGathering);
            }
            else if (Cup.At == Cup.Step.Asking)
            {
                string state = "";
                foreach (KeyValuePair<byte, Lobby.Answer> a in Cup.Answers) state += "|" + Session.NameOf(a.Key) + a.Value + IsAway(a.Key);
                window.Show("cup", state, BuildCupGathering);
            }
            else if (!open || Lobby.Invited != null || Race.Invited || Cup.Invited) window.Hide(); // An invitation to a fight must not be hidden behind the menu.
            else if (page == Page.Settings)
                window.Show("settings" + tab, SettingsState(), BuildSettings);
            else if (Session.Active && page == Page.Solo && OnTitle) window.Show("solo", SoloHeroes.ToSolo + "/" + SoloHeroes.Found.Count + "/" + freeSlot + Session.IsHost, BuildSolo);
            else if (Session.Active && page == Page.Goals) window.Show("goals", Goals.Changes + "/" + Goals.Shown + Daily.Done, BuildGoals);
            else if (page == Page.Live && Live.Watching) window.Show("live" + Live.Watched, "", BuildLive);
            else if (Session.Active && page == Page.Arena) window.Show("arena", ArenaState(), BuildArena);
            else if (Session.Active && page == Page.Journal) window.Show("journal", Journal.Total + "", BuildJournal);
            else if (Session.Active && page == Page.Card && Session.Get(cardOf) != null) window.Show("card" + cardOf, CardState(), BuildCard);
            else if (Session.Active && page == Page.Race && Race.InCamp && Race.CanAsk) window.Show("trainings", "", BuildRaceChoice);
            else if (Session.Active && page == Page.Records) window.Show("records", RecordsState(), BuildRecords);
            else if (Session.Active && page == Page.Gifts && Session.Get(giftFor) != null && Session.Get(giftFor).HasHero)
                window.Show("gifts" + giftFor, GiftsState(), BuildGifts);
            else if (Session.Active) window.Show("party", PartyState(), BuildParty);
            else
            {
                string state = SteamTransport.Available + Updates.Newer;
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
            RectTransform[] end = w.Body.Split(Updates.Newer == null ? 1 : 2, 68f, 0f);
            if (Updates.Newer == null) end[0].sizeDelta = new Vector2(360f, 68f);
            else NewerButton(end[1], 28);
            Ui.Button(end[0], Txt.T("USTAWIENIA", "SETTINGS"), "TabMiddle", 30, Do(OpenSettings));
            w.Body.Text(Txt.T("wersja ", "version ") + Plugin.Version, 22, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 0f);
            w.Finish();
        }

        private static void NewerButton(RectTransform on, int size)
        {
            Ui.Button(on, Txt.T("NOWA WERSJA ", "NEW VERSION ") + Updates.Newer, "ButtonRed", size, Updates.OpenPage);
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

        private static void OpenSettings() { page = Page.Settings; tab = 0; }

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
            foreach (PlayerInfo p in Session.Players.Values) state += PlayerState(p) + Feats.Badges(p);
            state += Goals.Shown + "" + Daily.Shown;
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
            return LookOf(p) + (p.HasHero ? "h" : "") + (p.CanJoin ? "j" : "") + (p.InTutorial ? "t" : "") + (p.Away ? "a" : "")
                + p.Level + "/" + (int)p.Scene + "/" + p.DuelsWon + "/" + (int)(CatchUp.Bonus(p) * 100f) + "/" + Feats.TitleOf(p) + "|";
        }

        public static string LookOf(PlayerInfo p)
        {
            return p.Id + p.Name + "/" + p.Look;
        }

        private static void BuildParty(RectTransform root)
        {
            UiWindow w = Window(root, 1180f, Txt.T("WASZA DRUŻYNA", "YOUR PARTY"), CloseWindow);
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
            if (!friendsOpen) // The list of friends needs the room.
            {
                RectTransform[] more = w.Body.Split(5, 76f, 14f);
                UiButton goals = Ui.Button(more[0], Txt.T("CELE", "GOALS"), "TabMiddle", 28, Do(delegate { page = Page.Goals; }));
                Ui.Button(more[1], Txt.T("DZIENNIK", "JOURNAL"), "TabMiddle", 28, Do(delegate { page = Page.Journal; }));
                Ui.Button(more[2], Txt.T("REKORDY", "RECORDS"), "TabMiddle", 28, Do(delegate { page = Page.Records; }));
                Ui.Button(more[3], Txt.T("ARENA", "ARENA"), "TabMiddle", 28, Do(delegate { page = Page.Arena; }));
                Ui.Button(more[4], Txt.T("USTAWIENIA", "SETTINGS"), "TabMiddle", 28, Do(OpenSettings));
                if (!Goals.Shown && !Daily.Shown) goals.Off();
            }
            RectTransform[] end = w.Body.Split(2, 84f, 10f);
            Ui.Button(end[0], Txt.T("WRÓĆ DO GRY", "BACK TO THE GAME"), steam ? "TabMiddle" : "ButtonRed", 30, CloseWindow);
            Ui.Button(end[1], Session.IsHost ? Txt.T("ZAKOŃCZ CO-OP", "END CO-OP") : Txt.T("ODŁĄCZ SIĘ", "DISCONNECT"), "TabMiddle", 30, Do(delegate
            {
                IsOpen = false;
                Session.Close(null);
                Toast(Txt.T("Co-op zakończony", "Co-op ended"), false);
            }));
            w.Body.Text(Plugin.MenuKey + Txt.T(" otwiera i zamyka to okno, ", " opens and closes this window, ")
                + Plugin.MessageKey + Txt.T(" szybkie wiadomości.", " the quick messages."),
                24, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 0f);
            w.Finish();
        }

        private static UiButton RowButton(RectTransform row, float fromRight, float width, string text, Action clicked)
        {
            RectTransform r = RightEnd(row, width - 8f, 72f);
            r.anchoredPosition -= new Vector2(fromRight, 0f);
            return Ui.Button(r, text, "TabMiddleSelected", 26, Do(clicked));
        }

        // ---------------------------------------------------------------- presents and records

        private static string GiftsState()
        {
            string state = Session.Get(giftFor).Name + giftGear;
            if (giftGear)
            {
                foreach (string id in Gear.Spare()) state += "/" + id;
                return state + "/" + gearPage + Session.Get(giftFor).Knows(4);
            }
            foreach (ItemId item in Gifts.Items) state += "/" + Gifts.Mine(item);
            return state;
        }

        private static void BuildGifts(RectTransform root)
        {
            byte to = giftFor;
            UiWindow w = Window(root, 860f, Txt.T("PREZENT", "GIFT"), CloseWindow);
            w.Body.Text(Txt.T("Dla kogo: ", "For: ") + Session.NameOf(to), 34, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter, 16f);
            RectTransform[] kinds = w.Body.Split(2, 70f, 16f);
            Ui.Button(kinds[0], Txt.T("PRZEDMIOTY", "ITEMS"), giftGear ? "TabMiddle" : "TabMiddleSelected", 30, Do(delegate { giftGear = false; }));
            Ui.Button(kinds[1], Txt.T("EKWIPUNEK", "EQUIPMENT"), giftGear ? "TabMiddleSelected" : "TabMiddle", 30, Do(delegate { giftGear = true; }));
            if (giftGear) GearRows(w, to);
            else foreach (ItemId item in Gifts.Items)
            {
                ItemId it = item;
                int count = Gifts.Mine(it);
                RectTransform row = w.Body.Row(84f, 8f);
                Ui.Picture(row, "Slot", Color.white);
                Ui.Icon(Ui.Node(row, "Icon", 14f, 9f, 64f, 64f), ItemHelper.GetSprite(it));
                Ui.Write(Ui.Node(row, "Name", 98f, 0f, 340f, 82f), Gifts.NameOf(it), 30, Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleLeft);
                Ui.Write(Ui.Node(row, "Count", 440f, 0f, 120f, 82f), Txt.T("masz ", "you have ") + count, 25, count > 0 ? Ui.Gold : Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleRight);
                UiButton give = Ui.Button(RightEnd(row, 130f, 62f), Txt.T("DAJ", "GIVE"), "ButtonRed", 28, Do(delegate { Gifts.Give(to, it); }));
                if (count < 1) give.Off();
            }
            w.Body.Y += 12f;
            Ui.Button(Middle(w.Body.Row(80f, 0f), 300f), Txt.T("WRÓĆ", "BACK"), "TabMiddle", 32, Do(delegate { page = giftFromCard ? Page.Card : Page.Main; }));
            w.Finish();
        }

        private static string RecordsState()
        {
            string state = recordKind + "";
            foreach (PlayerInfo p in Session.Players.Values)
            {
                state += PlayerState(p);
                foreach (int record in p.Records) state += record + ",";
                foreach (int depth in p.Depths) state += depth + ";";
            }
            return state;
        }

        private static void BuildRecords(RectTransform root)
        {
            const float First = 270f, Height = 78f;
            UiWindow w = Window(root, 1180f, Txt.T("REKORDY", "RECORDS"), CloseWindow);
            bool endless = recordKind == Records.Kinds.Length;
            RectTransform[] kinds = w.Body.Split(Records.Kinds.Length + 1, 72f, 20f);
            for (int k = 0; k < kinds.Length; k++)
            {
                int kind = k;
                Ui.Button(kinds[k], k == Records.Kinds.Length ? "ENDLESS" : Records.KindName(k).ToUpper(), k == recordKind ? "TabMiddleSelected" : "TabMiddle", 30, Do(delegate { recordKind = kind; }));
            }
            float width = (w.Body.Width - First) / Session.Players.Count;
            RectTransform heads = w.Body.Row(104f, 10f);
            int column = 0;
            foreach (PlayerInfo p in Session.Players.Values)
            {
                RectTransform head = Ui.Node(heads, "Head", First + width * column++, 0f, width, 104f);
                Ui.Portrait(Ui.Node(head, "Face", width / 2f - 34f, 0f, 68f, 68f), p);
                Ui.Outline(Ui.Write(Ui.Node(head, "Name", 4f, 70f, width - 8f, 34f), Session.NameOf(p.Id).ToUpper(), 27, p.Color, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
            }
            if (endless) w.Body.Text(Txt.T("Najdalszy wygrany etap, osobno dla każdej wielkości drużyny.", "The farthest stage won, for every size of a party."), 27, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 12f);
            for (int t = 0; t < (endless ? Depths.Count : Records.Trainings.Length); t++)
            {
                int index = endless ? t : recordKind * Records.Trainings.Length + t, best = 1;
                Func<PlayerInfo, int> of = p => endless ? p.Depths[index] : p.Records[index];
                foreach (PlayerInfo p in Session.Players.Values) best = Mathf.Max(best, of(p));
                RectTransform row = w.Body.Row(Height, 8f);
                Ui.Picture(row, "Slot", Color.white);
                Ui.Write(Ui.Node(row, "Training", 26f, 0f, First - 30f, Height - 2f), endless ? Depths.Name(t) : Records.TrainingName(t), 32, Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleLeft);
                column = 0;
                foreach (PlayerInfo p in Session.Players.Values)
                {
                    int value = of(p);
                    Text text = Ui.Write(Ui.Node(row, "Value", First + width * column++, 0f, width, Height - 2f), value > 0 ? value.ToString() : "-",
                        value == best ? 40 : 32, value == best ? Ui.Gold : Ui.Pale, value == best ? Ui.Look.Bold : Ui.Look.Plain, TextAnchor.MiddleCenter);
                    if (value == best) Ui.Outline(text, 2.5f);
                }
            }
            w.Body.Y += 12f;
            Ui.Button(Middle(w.Body.Row(80f, 0f), 300f), Txt.T("WRÓĆ", "BACK"), "TabMiddle", 32, Do(delegate { page = Page.Main; }));
            w.Finish();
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
            if (pages > 1) Pages(w, friendsPage, pages, delegate(int turn) { friendsPage += turn; });
            w.Body.Y += 16f;
        }

        // ---------------------------------------------------------------- before a fight

        private static void BuildGathering(RectTransform root)
        {
            if (Lobby.Challenging)
                BuildAnswers(root, Txt.T("POJEDYNEK!", "DUEL!"), Lobby.What == Lobby.Kind.Teams ? Lobby.Title : null, Lobby.Answers, null, delegate { if (Lobby.Gathering) Lobby.Cancel(); });
            else
                BuildAnswers(root, Lobby.What == Lobby.Kind.Boss ? Txt.T("BOSS DRUŻYNOWY", "TEAM BOSS") : Txt.T("DO WALKI!", "TO BATTLE!"), Lobby.Title, Lobby.Answers,
                    delegate { if (Lobby.Gathering) Lobby.StartFight(); }, delegate { if (Lobby.Gathering) Lobby.Cancel(); });
        }

        private static void BuildRaceGathering(RectTransform root)
        {
            BuildAnswers(root, Race.AtLake ? Txt.T("ZAWODY!", "CONTEST!") : Txt.T("WYŚCIG!", "RACE!"), Race.TrainingName, Race.Answers, Race.Meet, Race.Cancel);
        }

        /// <summary>Who comes along and who does not. Without a start button when there is only one player to wait for.</summary>
        private static void BuildAnswers(RectTransform root, string title, string about, SortedDictionary<byte, Lobby.Answer> answers, Action start, Action cancel)
        {
            bool one = start == null;
            UiWindow w = Window(root, 820f, title, null);
            if (about != null) w.Body.Text(about, 40, Ui.Ink, Ui.Look.Loud, TextAnchor.MiddleCenter, 2f);
            w.Body.Text(one ? Txt.T("Czekam na odpowiedź…", "Waiting for the answer…") : Txt.T("Czekam na drużynę…", "Waiting for the party…"), 28, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 18f);
            foreach (KeyValuePair<byte, Lobby.Answer> a in answers)
            {
                PlayerInfo p = Session.Get(a.Key);
                if (p == null) continue;
                bool joined = a.Value == Lobby.Answer.Joined, refused = a.Value == Lobby.Answer.Declined;
                RectTransform row = w.Body.Row(92f, 10f);
                Ui.Picture(row, "Slot", Color.white);
                Ui.Portrait(Ui.Node(row, "Face", 7f, 6f, 80f, 80f), p);
                Ui.Outline(Ui.Write(Ui.Node(row, "Name", 108f, 0f, 320f, 90f), Session.NameOf(p.Id).ToUpper(), 36, p.Color, Ui.Look.Bold, TextAnchor.MiddleLeft), 2.5f);
                Ui.Outline(Ui.Write(Ui.Node(row, "Answer", row.sizeDelta.x - 244f, 0f, 220f, 90f),
                    joined ? Txt.T("DOŁĄCZA", "JOINING") : refused ? Txt.T("NIE TERAZ", "NOT NOW") : p.Away ? Txt.T("zaraz wraca", "away") : Txt.T("czeka…", "waiting…"), 30,
                    joined ? UIAnimation.ColorValueUp : refused ? UIAnimation.ColorValueDown : Ui.Pale,
                    joined || refused ? Ui.Look.Bold : Ui.Look.Plain, TextAnchor.MiddleRight), 2f);
            }
            if (!one && Lobby.Gathering) { DangerRows(w); TwistRows(w); }
            w.Body.Y += 14f;
            RectTransform[] b = w.Body.Split(one ? 1 : 2, 88f, 0f);
            if (one) b[0].sizeDelta = new Vector2(320f, 88f);
            else Ui.Button(b[0], Txt.T("ZACZNIJ TERAZ", "START NOW"), "ButtonRed", 34, Do(start));
            Ui.Button(b[b.Length - 1], Txt.T("ANULUJ", "CANCEL"), "TabMiddle", 34, Do(cancel));
            w.Finish();
        }

        private static void BuildRaceChoice(RectTransform root)
        {
            UiWindow w = Window(root, 760f, Txt.T("WYŚCIG", "RACE"), CloseWindow);
            w.Body.Text(Txt.T("Ten sam trening, 60 sekund. Wygrywa najdłuższe combo.", "The same training, 60 seconds. The longest combo wins."),
                28, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter, 18f);
            for (int t = 0; t < Records.Trainings.Length; t++)
            {
                int training = t;
                UiButton b = Ui.Button(Middle(w.Body.Row(76f, 10f), 460f), Records.TrainingName(t).ToUpper(), "TabMiddleSelected", 34,
                    Do(delegate { IsOpen = false; Race.Ask(training); }));
                if (!Race.Unlocked(t)) b.Off();
            }
            w.Finish();
        }

        private static void ShowInvitation()
        {
            Lobby.Invitation i = Lobby.Invited;
            if (i == null && Race.Invited && !window.Visible)
            {
                invitation.Show("invited to race", Session.NameOf(Race.Asker) + Race.Training, BuildRaceInvitation);
                return;
            }
            if (i == null && Cup.Invited && !window.Visible)
            {
                invitation.Show("invited to cup", Session.NameOf(Cup.Asker), BuildCupInvitation);
                return;
            }
            if (i == null && Votes.Asked && !window.Visible)
            {
                invitation.Show("vote", Session.NameOf(Votes.Asker) + Votes.AskedPrice, BuildVote);
                return;
            }
            if (i == null || window.Visible) { invitation.Hide(); return; }
            invitation.Show("invitation" + i.Id, Session.NameOf(i.Leader) + i.Title + i.Level + "/" + i.Danger + "/" + i.Twists + Lobby.Accepted, delegate(RectTransform root)
            {
                RectTransform box = Ui.Pin(Ui.Node(root, "Window", 0f, 0f, 760f, 236f), 0.5f, 1f, 0f, -96f);
                Ui.Picture(box, "FramePopUp", Color.white);
                UiColumn c = new UiColumn(box, 60f, 48f, 640f);
                bool back = i.Kind == Lobby.Kind.Back, duel = i.Kind == Lobby.Kind.Duel || i.Kind == Lobby.Kind.Teams;
                c.Text(back ? Txt.T("Twoja walka nadal trwa!", "Your fight is still going on!")
                    : Session.NameOf(i.Leader) + (duel ? Txt.T(" wyzywa Cię na pojedynek!", " challenges you to a duel!")
                    : i.Kind == Lobby.Kind.Boss ? Txt.T(" zaprasza na bossa!", " invites you to the team boss!") : Txt.T(" zaprasza do walki!", " invites you to a fight!")),
                    34, Ui.Ink, Ui.Look.Loud, TextAnchor.MiddleCenter, 0f);
                if (i.Kind == Lobby.Kind.Teams) c.Text(i.Title, 28, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter, 6f);
                c.Text(duel ? Txt.T("Bez mikstur i bez stawki, liczy się wygrana.", "No potions and nothing at stake but the win.")
                    : back && i.Title.Length == 0 ? Txt.T("Drużyna czeka na Ciebie.", "Your party is waiting for you.")
                    : i.Title + (i.Level > 0 ? Txt.T(", poziom ", ", level ") + i.Level : ""), 28, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 10f);
                if (i.Danger > 0 && i.Twists == 0) c.Text(Danger.Name(i.Danger) + ": " + DangerText(i.Danger), 27, Warning, Ui.Look.Bold, TextAnchor.MiddleCenter, 10f);
                else if (i.Twists != 0) c.Text(HardText(i.Danger, i.Twists), 27, Warning, Ui.Look.Bold, TextAnchor.MiddleCenter, 10f);
                if (Lobby.Accepted) c.Text(Txt.T("Dołączasz, zaraz ruszamy…", "Joining, starting soon…"), 32, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter, 0f);
                else
                {
                    RectTransform[] b = c.Split(2, 72f, 0f);
                    Ui.Button(b[0], (back ? Txt.T("WRÓĆ (", "RETURN (") : duel ? Txt.T("WALCZĘ (", "FIGHT (") : Txt.T("DOŁĄCZ (", "JOIN (")) + Plugin.JoinKey + ")", "ButtonRed", 30, Do(delegate { if (Lobby.Invited != null) Lobby.Accept(); }));
                    Ui.Button(b[1], Txt.T("NIE TERAZ (", "NOT NOW (") + Plugin.DeclineKey + ")", "TabMiddle", 30, Do(delegate { if (Lobby.Invited != null) Lobby.Decline(); }));
                }
                box.sizeDelta = new Vector2(760f, c.Y + 46f);
            });
        }

        private static void BuildRaceInvitation(RectTransform root)
        {
            RectTransform box = Ui.Pin(Ui.Node(root, "Window", 0f, 0f, 760f, 236f), 0.5f, 1f, 0f, -96f);
            Ui.Picture(box, "FramePopUp", Color.white);
            UiColumn c = new UiColumn(box, 60f, 48f, 640f);
            c.Text(Session.NameOf(Race.Asker) + (Race.AtLake ? Txt.T(" zaprasza na ryby!", " invites you to go fishing!") : Txt.T(" zaprasza na wyścig!", " invites you to a race!")), 34, Ui.Ink, Ui.Look.Loud, TextAnchor.MiddleCenter, 0f);
            c.Text(Race.TrainingName + ": " + Race.About, 28, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 10f);
            RectTransform[] b = c.Split(2, 72f, 0f);
            Ui.Button(b[0], Txt.T("DOŁĄCZ (", "JOIN (") + Plugin.JoinKey + ")", "ButtonRed", 30, Do(Race.Accept));
            Ui.Button(b[1], Txt.T("NIE TERAZ (", "NOT NOW (") + Plugin.DeclineKey + ")", "TabMiddle", 30, Do(Race.Decline));
            box.sizeDelta = new Vector2(760f, c.Y + 46f);
        }

        // ---------------------------------------------------------------- a race in the training camp

        private static void ShowRace()
        {
            if (Race.At < Race.Step.Accepted) { ShowCup(); return; }
            if (window.Visible || ScenesManager.Transitioning) { race.Hide(); return; }
            if (Race.At <= Race.Step.Meeting)
            {
                string waiting = "";
                foreach (Race.Runner r in Race.Runners.Values) if (!r.Here) waiting += (waiting.Length > 0 ? ", " : "") + r.Name;
                bool leads = Race.Runners.Count > 0 && Race.Answers.Count > 0;
                race.Show("race waits", leads ? waiting : "", delegate(RectTransform root)
                {
                    RectTransform box = Ui.Pin(Ui.Node(root, "Race", 0f, 0f, 620f, 74f), 0.5f, 1f, 0f, -130f);
                    Ui.Plate(box);
                    Ui.Outline(Ui.Write(Ui.Fill(box, "Text"), leads ? Txt.T("Czekam na: ", "Waiting for: ") + waiting : Txt.T("Zaraz zaczynamy…", "About to start…"),
                        32, Color.white, Ui.Look.Bold, TextAnchor.MiddleCenter), 2.5f);
                });
                return;
            }
            if (Race.At == Race.Step.Counting)
            {
                race.Show("race counts", Race.Clock.ToString(), delegate(RectTransform root)
                {
                    Ui.Picture(Ui.Fill(root, "Dim"), null, new Color(0.04f, 0.02f, 0f, 0.45f)); // Also keeps the mouse off the camp.
                    RectTransform number = Ui.Pin(Ui.Node(root, "Number", 0f, 0f, 600f, 260f), 0.5f, 0.5f, 0f, 60f);
                    Ui.Outline(Ui.Write(number, Race.Clock.ToString(), 220, Ui.Gold, Ui.Look.Loud, TextAnchor.MiddleCenter), 6f);
                    RectTransform name = Ui.Pin(Ui.Node(root, "Name", 0f, 0f, 900f, 60f), 0.5f, 0.5f, 0f, -110f);
                    Ui.Outline(Ui.Write(name, Race.TrainingName.ToUpper(), 48, Color.white, Ui.Look.Loud, TextAnchor.MiddleCenter), 3f);
                    Ui.Play("ScoreOK");
                });
                return;
            }
            bool over = Race.At == Race.Step.Over;
            List<Race.Runner> places = Race.Places();
            string state = Race.At + "/" + Race.Clock;
            foreach (Race.Runner r in places) state += "|" + r.Name + r.Best + "/" + r.Now + r.Done;
            race.Show("race runs", state, delegate(RectTransform root)
            {
                RectTransform box = Ui.Pin(Ui.Node(root, "Race", 0f, 0f, 400f, 78f + places.Count * 44f), 0f, 1f, 24f, -150f);
                Ui.Plate(box);
                string title = Race.At == Race.Step.Running ? (Race.Clock < 0 ? Txt.T("WYŚCIG", "RACE") : Race.Clock / 60 + ":" + (Race.Clock % 60).ToString("00"))
                    : !over ? Txt.T("CZEKAM NA RESZTĘ", "WAITING FOR THE REST")
                    : Race.Winner == null ? Txt.T("REMIS!", "A DRAW!") : Txt.T("WYGRYWA ", "WINNER: ") + Race.Winner.ToUpper();
                Text head = Ui.Write(Ui.Node(box, "Title", 16f, 10f, 368f, 44f), title, Race.At == Race.Step.Running ? 40 : 30, Ui.Gold, Ui.Look.Loud, TextAnchor.MiddleCenter);
                Ui.Outline(head, 2.5f);
                for (int i = 0; i < places.Count; i++)
                {
                    float y = 58f + i * 44f;
                    Race.Runner r = places[i];
                    Ui.Outline(Ui.Write(Ui.Node(box, "Name", 22f, y, 190f, 42f), r.Name, 28, r.Color, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                    if (!over && !r.Done && !Race.AtLake) Ui.Write(Ui.Node(box, "Now", 206f, y, 80f, 42f), r.Now.ToString(), 26, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleRight);
                    Ui.Outline(Ui.Write(Ui.Node(box, "Best", 290f, y, 88f, 42f), r.Best.ToString(), 32, r.Best == places[0].Best && r.Best > 0 ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
                }
            });
        }

        // ---------------------------------------------------------------- small things over the game

        /// <summary>The co-op button on the title screen, or the list of players while playing.</summary>
        private static void ShowSide()
        {
            if (Escaped) side.Hide();
            else if (OnTitle) side.Show("title", Session.Active + "/" + Session.Players.Count + Updates.Newer, BuildTitle);
            else if (!Session.Active || !Game.InWorld || (Battle.On && !Battle.Current.Over) || ScenesManager.Transitioning) side.Hide();
            else
            {
                string state = (Tutorial.Running ? "t" : "") + (Race.CanAsk ? "r" : "") + (GoalsBeside ? "g" + Goals.Changes : "") + Together.Bonus;
                foreach (PlayerInfo p in Session.Players.Values) state += PlayerState(p);
                side.Show("players", state, BuildPlayers);
                foreach (PlayerInfo p in Session.Players.Values)
                {
                    Text place;
                    if (placeTexts.TryGetValue(p.Id, out place) && place != null) place.text = Txt.Place(p);
                }
            }
        }

        private static void BuildTitle(RectTransform root)
        {
            RectTransform button = Ui.Pin(Ui.Node(root, "Button", 0f, 0f, 430f, 92f), 0.5f, 1f, 0f, 0f);
            button.pivot = new Vector2(0.5f, 0.5f);
            button.anchoredPosition = new Vector2(0f, Session.Active ? -432f : -450f);
            if (Updates.Newer != null && !Session.Active)
            {
                RectTransform newer = Ui.Pin(Ui.Node(root, "Button", 0f, 0f, 330f, 66f), 0.5f, 1f, 0f, 0f);
                newer.pivot = new Vector2(0.5f, 0.5f);
                newer.anchoredPosition = new Vector2(400f, -450f);
                NewerButton(newer, 26);
            }
            Ui.Button(button, Session.Active ? Txt.T("DRUŻYNA CO-OP  ", "CO-OP PARTY  ") + Session.Players.Count + "/" + Plugin.MaxPlayers
                : Txt.T("GRAJ RAZEM (CO-OP)", "PLAY TOGETHER (CO-OP)"), "TabMiddleSelected", 36, delegate { IsOpen = true; });
            if (!Session.Active) return;
            RectTransform bring = Ui.Pin(Ui.Node(root, "Button", 0f, 0f, 560f, 72f), 0.5f, 1f, 0f, 0f);
            bring.pivot = new Vector2(0.5f, 0.5f);
            bring.anchoredPosition = new Vector2(0f, -950f);
            Ui.Button(bring, Txt.T("PRZENIEŚ POSTAĆ: SOLO / CO-OP", "MOVE A HERO: SOLO / CO-OP"), "TabMiddleSelected", 30, Do(delegate { OpenSolo(false); }));
            Ui.Outline(Ui.Write(Ui.Pin(Ui.Node(root, "Hint", 0f, 0f, 1000f, 36f), 0.5f, 1f, 0f, -480f),
                Txt.T("Wybierz miejsce zapisu i stwórz swojego bohatera", "Pick a save slot and create your hero"), 30, Color.white, Ui.Look.Bold, TextAnchor.MiddleCenter), 2.5f);
        }

        private static void BuildPlayers(RectTransform root)
        {
            const float RowHeight = 66f;
            float y = 0f;
            RectTransform list = Ui.Pin(Ui.Node(root, "Players", 0f, 0f, 330f, 10f), 1f, 1f, -24f, -136f);
            placeTexts.Clear();
            foreach (PlayerInfo p in Session.Players.Values)
            {
                string title = Feats.TitleOf(p);
                float height = title == null ? RowHeight : RowHeight + 20f;
                RectTransform row = Ui.Node(list, "Player", 0f, y, 330f, height);
                Ui.Plate(row);
                Ui.Portrait(Ui.Node(row, "Face", 5f, 4f, 57f, 57f), p);
                Ui.Outline(Ui.Write(Ui.Node(row, "Name", 74f, 4f, 190f, 34f), Session.NameOf(p.Id), 27, p.Color, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                if (title != null) Ui.Write(Ui.Node(row, "Title", 74f, 32f, 240f, 26f), title, 21, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleLeft);
                placeTexts[p.Id] = Ui.Write(Ui.Node(row, "Place", 74f, height - 33f, 240f, 26f), Txt.Place(p), 22, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleLeft);
                if (p.HasHero) Ui.Outline(Ui.Write(Ui.Node(row, "Level", 260f, 4f, 56f, 34f), p.Level.ToString(), 27, Color.white, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
                y += height + 5f;
            }
            Ui.Button(HudButton(list, y), Txt.T("MENU CO-OP (", "CO-OP MENU (") + Plugin.MenuKey + ")", "TabMiddle", 24, delegate { IsOpen = true; });
            Ui.Button(HudButton(list, y + 64f), Txt.T("WIADOMOŚĆ (", "MESSAGE (") + Plugin.MessageKey + ")", "TabMiddle", 24, delegate { Saying = !saying; });
            if (Race.CanAsk) // Beside the arrow back, because on the right it would lie on a training card.
                Ui.Button(Ui.Pin(Ui.Node(root, "Race", 0f, 0f, 330f, 58f), 0f, 1f, 136f, -42f), Race.InCamp ? Txt.T("WYŚCIG", "RACE") : Txt.T("ZAWODY WĘDKARSKIE", "FISHING CONTEST"),
                    "TabMiddleSelected", 24, Do(delegate { if (!Race.InCamp) { Race.Ask(Race.Lake); return; } IsOpen = true; page = Page.Race; }));
            if (Together.Bonus > 0f)
                Ui.Outline(Ui.Write(Ui.Node(list, "Together", 0f, y + 128f, 330f, 30f), Txt.T("Razem w obozie: +", "Together in the camp: +") + Mathf.RoundToInt(Together.Bonus * 100f) + "% XP",
                    24, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
            if (GoalsBeside) GoalList(list, y + 132f);
            if (Tutorial.Running)
                Ui.Button(HudButton(list, y + 128f), Txt.T("POMIŃ SAMOUCZEK", "SKIP THE TUTORIAL"), "TabMiddleSelected", 24, Do(SkipTutorial));
        }

        /// <summary>In town there is no hero to hang a picture on, so it goes beside the player in the list. False when the list is hidden.</summary>
        public static bool EmoteBeside(byte who, int which)
        {
            Text place;
            if (!placeTexts.TryGetValue(who, out place) || place == null || !place.gameObject.activeInHierarchy) return false;
            Transform row = place.transform.parent, old = row.Find("Emote");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            RectTransform picture = Ui.Node(row, "Emote", -50f, 33f, 84f, 84f);
            picture.pivot = new Vector2(0.5f, 0.5f);
            Ui.Icon(picture, Emotes.Picture(which));
            picture.localScale = Vector3.one * 0.6f;
            picture.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
            UnityEngine.Object.Destroy(picture.gameObject, 3.5f);
            return true;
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
                else if (Battle.Current.BossReady && !Battle.Current.Over) text = Txt.T("Boss szykuje cios we wszystkich!", "The boss is about to hit everybody!");
                else if (Battle.Current.LocalHeroDown) text = Battle.Current.Duel ? null
                    : Txt.T("Leżysz na ziemi, ale drużyna walczy dalej", "You are down, but your party fights on");
            }
            if (text == null) { hint.Hide(); return; }
            hint.Show("hint", text, delegate(RectTransform root)
            {
                RectTransform box = Ui.Pin(Ui.Node(root, "Hint", 0f, 0f, 700f, 74f), 0.5f, 1f, Battle.On && Battle.Current.Setup.Mode == Mode.Boss ? -150f : 0f, -130f); // Not over the face of a boss.
                Ui.Plate(box);
                Text t = Ui.Write(Ui.Fill(box, "Text"), text, 34, Color.white, Ui.Look.Bold, TextAnchor.MiddleCenter);
                Ui.Outline(t, 2.5f);
                box.sizeDelta = new Vector2(t.preferredWidth + 140f, 74f);
            });
        }

        /// <summary>The connection broke: the game goes on while we try to get back in.</summary>
        private static void ShowRetry()
        {
            if (!Session.Reconnecting || window.Visible) { retry.Hide(); return; }
            retry.Show("retry", "", delegate(RectTransform root)
            {
                RectTransform box = Ui.Pin(Ui.Node(root, "Retry", 0f, 0f, 640f, 84f), 0.5f, 1f, 0f, -210f);
                Ui.Plate(box);
                Ui.Outline(Ui.Write(Ui.Node(box, "Text", 26f, 0f, 390f, 80f), Txt.T("Łączę ponownie…", "Reconnecting…"), 34, Color.white, Ui.Look.Bold, TextAnchor.MiddleLeft), 2.5f);
                RectTransform stop = Ui.Node(box, "Button", 525f, 41f, 200f, 62f);
                stop.pivot = new Vector2(0.5f, 0.5f);
                Ui.Button(stop, Txt.T("PRZERWIJ", "STOP"), "TabMiddle", 28,
                    Do(delegate { Session.Close(Txt.T("Nie jesteś już połączony", "You are no longer connected")); }));
            });
        }

        /// <summary>Offers to help a fallen friend up.</summary>
        private static void ShowHelp()
        {
            PlayerInfo fallen = Battle.On ? Battle.Current.Fallen : null;
            if (fallen == null || window.Visible) { help.Hide(); return; }
            bool raising = Battle.Current.Raising;
            help.Show("help", fallen.Name + raising, delegate(RectTransform root)
            {
                RectTransform button = Ui.Pin(Ui.Node(root, "Button", 0f, 0f, 640f, 76f), 0.5f, 1f, 0f, 0f);
                button.pivot = new Vector2(0.5f, 0.5f);
                button.anchoredPosition = new Vector2(0f, -250f);
                Ui.Button(button, raising ? Txt.T("PODNOSISZ W SWOJEJ TURZE  (", "HELPING UP ON YOUR TURN  (") + Plugin.JoinKey + Txt.T(" - ANULUJ)", " - CANCEL)")
                    : Txt.T("PODNIEŚ: ", "HELP UP: ") + fallen.Name.ToUpper() + "  (" + Plugin.JoinKey + ")", raising ? "TabMiddleSelected" : "ButtonRed", 32,
                    Do(delegate { if (Battle.On) Battle.Current.ToggleRaise(); }));
                Ui.Outline(Ui.Write(Ui.Pin(Ui.Node(root, "About", 0f, 0f, 800f, 32f), 0.5f, 1f, 0f, -292f),
                    Txt.T("raz na walkę, zamiast Twojej tury", "once per fight, instead of your turn"), 25, Color.white, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
            });
        }

        private static bool HasExtra(Fight fight) { return fight.BestCombo > 1 || fight.Setup.Danger > 0 || fight.Setup.Twists != 0; }

        private static float ResultHeight(Fight fight)
        {
            return fight.Duel ? 150f : 98f + fight.Scores.Count * 48f + (HasExtra(fight) ? 38f : 0f);
        }

        /// <summary>After a fight: who did what, or how the duels stand.</summary>
        private static void ShowResult()
        {
            if (!Battle.On || !Battle.Current.Over || ScenesManager.Transitioning || window.Visible) { result.Hide(); return; }
            Fight fight = Battle.Current;
            if (fight.Duel)
            {
                if (fight.RivalName == null || fight.Teams) { result.Hide(); return; }
                int[] score = Duels.Against(fight.RivalName);
                result.Show("duel", score[0] + ":" + score[1], delegate(RectTransform root)
                {
                    RectTransform box = Ui.Pin(Ui.Node(root, "Result", 0f, 0f, 430f, 150f), 0f, 1f, 24f, -150f);
                    Ui.Plate(box);
                    Ui.Outline(Ui.Write(Ui.Node(box, "Title", 0f, 12f, 430f, 40f), Txt.T("WASZE POJEDYNKI", "YOUR DUELS"), 30, Ui.Gold, Ui.Look.Loud, TextAnchor.MiddleCenter), 2f);
                    Ui.Outline(Ui.Write(Ui.Node(box, "Score", 0f, 54f, 430f, 50f), score[0] + " : " + score[1], 44, Color.white, Ui.Look.Bold, TextAnchor.MiddleCenter), 2.5f);
                    Ui.Write(Ui.Node(box, "Names", 12f, 104f, 406f, 34f), HeroState.Name + " - " + fight.RivalName, 26, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleCenter);
                });
                return;
            }
            if (fight.Scores.Count == 0) { result.Hide(); return; }
            string state = "";
            foreach (KeyValuePair<byte, Fight.Score> s in fight.Scores) state += s.Key + s.Value.Name + s.Value.Damage + "/" + s.Value.Kills + "/" + s.Value.Evades + "|";
            result.Show("result", state, delegate(RectTransform root)
            {
                List<KeyValuePair<byte, Fight.Score>> list = new List<KeyValuePair<byte, Fight.Score>>(fight.Scores);
                list.Sort((a, b) => b.Value.Damage.CompareTo(a.Value.Damage));
                int mostKills = 1, mostEvades = 1;
                foreach (KeyValuePair<byte, Fight.Score> s in list) { mostKills = Mathf.Max(mostKills, s.Value.Kills); mostEvades = Mathf.Max(mostEvades, s.Value.Evades); }
                bool extra = HasExtra(fight);
                RectTransform box = Ui.Pin(Ui.Node(root, "Result", 0f, 0f, 590f, ResultHeight(fight)), 0f, 1f, 24f, -150f);
                Ui.Plate(box);
                Ui.Outline(Ui.Write(Ui.Node(box, "Title", 20f, 12f, 300f, 40f), Txt.T("TA WALKA", "THIS FIGHT"), 30, Ui.Gold, Ui.Look.Loud, TextAnchor.MiddleLeft), 2f);
                Ui.Write(Ui.Node(box, "Damage", 210f, 50f, 140f, 28f), Txt.T("obrażenia", "damage"), 22, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleRight);
                Ui.Write(Ui.Node(box, "Kills", 350f, 50f, 110f, 28f), Txt.T("pokonani", "defeated"), 22, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleRight);
                Ui.Write(Ui.Node(box, "Evades", 460f, 50f, 110f, 28f), Txt.T("obrony", "evaded"), 22, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleRight);
                if (extra)
                    Ui.Write(Ui.Node(box, "Extra", 20f, 88f + list.Count * 48f, 550f, 32f), (fight.BestCombo > 1 ? Txt.T("Najdłuższe combo: x", "Longest combo: x") + fight.BestCombo + "    " : "")
                        + (fight.Setup.Twists == 0 ? HardText(fight.Setup.Danger, 0) : Times(Danger.Reward(fight.Setup.Danger) * Twists.Reward(fight.Setup.Twists))),
                        25, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleLeft);
                for (int i = 0; i < list.Count; i++)
                {
                    PlayerInfo p = Session.Get(list[i].Key);
                    Fight.Score s = list[i].Value;
                    float y = 82f + i * 48f;
                    Ui.Outline(Ui.Write(Ui.Node(box, "Name", 20f, y, 210f, 44f), s.Name, 29, p == null ? Ui.Pale : p.Color, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                    Ui.Outline(Ui.Write(Ui.Node(box, "Damage", 210f, y, 140f, 44f), Mathf.RoundToInt(s.Damage).ToString(), 30, i == 0 ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
                    Ui.Outline(Ui.Write(Ui.Node(box, "Kills", 350f, y, 110f, 44f), s.Kills.ToString(), 30, s.Kills == mostKills ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
                    Ui.Outline(Ui.Write(Ui.Node(box, "Evades", 460f, y, 110f, 44f), s.Evades.ToString(), 30, s.Evades == mostEvades ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
                }
            });
        }

        // ---------------------------------------------------------------- quick messages

        /// <summary>Also alone, because the button is there and has to do something.</summary>
        private static bool CanTalk { get { return Session.Active && Game.InWorld; } }

        private static void ShowPhrases()
        {
            if (saying && (!CanTalk || window.Visible)) Saying = false;
            if (!saying) { phrases.Hide(); history.Hide(); return; }
            bool alone = Session.Players.Count < 2;
            string deaf = "";
            foreach (PlayerInfo p in Session.Players.Values)
                if (p.Id != Session.Me && p.Version.Length == 0) deaf += (deaf.Length > 0 ? ", " : "") + Session.NameOf(p.Id);
            phrases.Show("phrases", alone + deaf, delegate(RectTransform root)
            {
                RectTransform box = Ui.Pin(Ui.Node(root, "Window", 0f, 0f, 620f, 100f), 0.5f, 0.5f, 290f, 40f);
                Ui.Picture(box, "FramePopUp", Color.white);
                UiColumn c = new UiColumn(box, 54f, 44f, 512f);
                EmoteRow(c);
                for (int i = 0; i < Chat.Count; i++)
                {
                    int index = i;
                    RectTransform cell = c.Split(1, 52f, 5f)[0];
                    Ui.Button(cell, (index + 1) + "   " + Chat.Phrase(index), "TabMiddle", 26, Do(delegate { Saying = false; Chat.Say(index); }));
                }
                c.Y += 10f;
                chatField = Ui.Input(c.Row(66f, 6f), typed, Txt.T("Enter - napisz wiadomość", "Enter - write a message"), delegate(string v) { typed = v; });
                chatField.characterLimit = Chat.MostLetters;
                if (alone) c.Text(Txt.T("Nikogo tu jeszcze nie ma. Zaproś kolegę: ", "Nobody else is here yet. Invite a friend: ") + Plugin.MenuKey, 26, Warning, Ui.Look.Bold, TextAnchor.MiddleCenter, 4f);
                else c.Text(Txt.T("Środkowy przycisk myszy pokazuje miejsce albo wroga.", "The middle mouse button points at a place or an enemy."), 22, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 4f);
                if (deaf.Length > 0)
                    c.Text(deaf + Txt.T(": wersja 2.0, nie zobaczy pisanych wiadomości", ": version 2.0, will not see written messages"), 22, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 0f);
                box.sizeDelta = new Vector2(620f, c.Y + 38f);
            });
            history.Show("history", Chat.Total + "", BuildHistory);
        }

        /// <summary>The last messages, the newest at the bottom. As many as there is room for.</summary>
        private static void BuildHistory(RectTransform root)
        {
            const float Width = 512f, Height = 480f;
            RectTransform box = Ui.Pin(Ui.Node(root, "Window", 0f, 0f, 620f, Height + 90f), 0.5f, 0.5f, -345f, 40f);
            Ui.Picture(box, "FramePopUp", Color.white);
            RectTransform area = Ui.Node(box, "Lines", 54f, 44f, Width, Height);
            if (Chat.Lines.Count == 0)
            {
                Ui.Write(Ui.Fill(area, "Empty"), Txt.T("Nikt jeszcze nic nie napisał", "Nobody has written anything yet"), 26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter);
                return;
            }
            float bottom = Height;
            for (int i = Chat.Lines.Count - 1; i >= 0; i--)
            {
                Chat.Line line = Chat.Lines[i];
                RectTransform row = Ui.Node(area, "Line", 0f, 0f, Width, 30f);
                Text name = Ui.Write(Ui.Node(row, "Name", 0f, 0f, 200f, 30f), line.Name, 25, Color.Lerp(line.Color, Ui.Ink, 0.55f), Ui.Look.Bold, TextAnchor.UpperLeft);
                float left = Mathf.Min(name.preferredWidth, 200f) + 10f;
                RectTransform words = Ui.Node(row, "Words", left, 0f, Width - left, 30f);
                Text text = Ui.Write(words, line.Text, 25, Ui.Ink, Ui.Look.Plain, TextAnchor.UpperLeft);
                float height = Mathf.Max(30f, text.preferredHeight);
                bottom -= height + 4f;
                if (bottom < 0f) { UnityEngine.Object.Destroy(row.gameObject); break; }
                row.anchoredPosition = new Vector2(0f, -bottom);
                words.sizeDelta = new Vector2(Width - left, height);
            }
        }

        /// <summary>Enter sends what is written, or goes to the field where one can write.</summary>
        private static void EnterInChat()
        {
            if (typed.Trim().Length > 0)
            {
                string text = typed;
                Saying = false;
                Chat.Write(text);
            }
            else if (chatField != null) chatField.ActivateInputField();
        }

        private static void ShowNotes()
        {
            // The chat window has the messages itself, and below the tallest window there is room for one note.
            List<Note> shown = notes.FindAll(n => !(saying && n.IsChat));
            bool below = window.Visible || saying && !Battle.On;
            if (below && shown.Count > 1) shown.RemoveRange(0, shown.Count - 1);
            if (shown.Count == 0) { messages.Hide(); return; }
            // In a fight the health of our heroes is where the notes usually are, so they go to the top, below the result.
            float top = !Battle.On || below ? 0f : result.Visible ? 160f + ResultHeight(Battle.Current) : 140f;
            float x = below ? 372f : 24f, widest = top > 0f ? 480f : 1100f;
            string state = below + "/" + top + "|";
            foreach (Note n in shown) state += n.Text + "|";
            messages.Show("notes", state, delegate(RectTransform root)
            {
                float y = top > 0f ? top : below ? 24f : 330f; // Beside or above the portrait of the hero.
                for (int i = shown.Count - 1; i >= 0; i--)
                {
                    Note n = shown[i];
                    RectTransform box = Ui.Pin(Ui.Node(root, "Note", 0f, 0f, 400f, 70f), 0f, top > 0f ? 1f : 0f, x, top > 0f ? -y : y);
                    Ui.Picture(Ui.Fill(box, "Paper"), "FramePaper", Color.white).raycastTarget = false;
                    RectTransform area = Ui.Fill(box, "Text");
                    area.offsetMin = new Vector2(40f, 4f);
                    area.offsetMax = new Vector2(-40f, 0f);
                    Text t = Ui.Write(area, n.Text, 29, n.Error ? new Color(0.63f, 0.11f, 0.03f) : Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter);
                    box.sizeDelta = new Vector2(Mathf.Min(t.preferredWidth + 90f, widest), 70f);
                    box.sizeDelta = new Vector2(box.sizeDelta.x, Mathf.Max(70f, t.preferredHeight + 34f));
                    if (!n.Shown)
                    {
                        box.anchoredPosition = new Vector2(-box.sizeDelta.x, box.anchoredPosition.y);
                        box.DOAnchorPosX(x, 0.35f).SetEase(Ease.OutCubic).SetUpdate(true);
                    }
                    n.Shown = true;
                    y += box.sizeDelta.y + 8f;
                }
            });
        }
    }
}
