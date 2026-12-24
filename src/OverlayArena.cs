using System;
using System.Collections.Generic;
using System.Globalization;
using Combat;
using DG.Tweening;
using SGlibrary;
using SGlibrary.UI;
using UnityEngine;
using UnityEngine.UI;

namespace NeverseenCoop
{
    /// <summary>The arena page of the menu, the twists of a fight and the bar of the team strike.</summary>
    public static partial class Overlay
    {
        private static int bossChoice, partnerChoice;

        // ---------------------------------------------------------------- twists

        private static string Times(float loot) { return Txt.T("łupy x", "loot x") + loot.ToString("0.##", CultureInfo.InvariantCulture); }

        private static string TwistNames(int chosen)
        {
            string text = "";
            for (int i = 0; i < Twists.Count; i++) if ((chosen & 1 << i) != 0) text += (text.Length > 0 ? ", " : "") + Twists.Name(i);
            return text;
        }

        /// <summary>What was made harder and what it brings, or nothing for a usual fight.</summary>
        private static string HardText(int danger, int chosen)
        {
            string text = danger > 0 ? Danger.Name(danger) : "";
            if (chosen != 0) text += (text.Length > 0 ? ", " : "") + TwistNames(chosen);
            return text.Length == 0 ? "" : text + ": " + Times(Danger.Reward(danger) * Twists.Reward(chosen));
        }

        private static void TwistRows(UiWindow w)
        {
            if (!Lobby.CanChooseTwists) return;
            w.Body.Heading(Txt.T("UTRUDNIENIA", "TWISTS"), 8f);
            for (int from = 0; from < Twists.Count; from += 2)
            {
                RectTransform[] b = w.Body.Split(2, 58f, 6f);
                for (int i = 0; i < b.Length; i++)
                {
                    int which = from + i;
                    b[i].name = "Twist " + which;
                    Ui.Button(b[i], Twists.Name(which) + "  +" + Mathf.RoundToInt(Twists.Reward(1 << which) * 100f - 100f) + "%",
                        (Lobby.Twists & 1 << which) != 0 ? "TabMiddleSelected" : "TabMiddle", 25, Do(delegate { Lobby.Turn(which); }));
                }
            }
            string all = HardText(Lobby.Danger, Lobby.Twists);
            w.Body.Text(all.Length > 0 ? all : Txt.T("Każde utrudnienie to więcej złota i doświadczenia.", "Every twist brings more gold and experience."), 25,
                all.Length > 0 ? Warning : Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 6f);
        }

        // ---------------------------------------------------------------- the arena page

        private static bool SomebodyFree(int version)
        {
            foreach (PlayerInfo p in Session.Players.Values) if (p.Id != Session.Me && p.HasHero && p.CanJoin && p.Knows(version)) return true;
            return false;
        }

        private static string ArenaState()
        {
            string state = bossChoice + "/" + partnerChoice + "/" + Game.InWorld + Game.CanBeInvited + Cup.CanAsk + Cup.At + Cup.Changes + Lobby.CanTeamUp;
            foreach (PlayerInfo p in Session.Players.Values) state += PlayerState(p) + p.Version;
            return state;
        }

        private static void BuildArena(RectTransform root)
        {
            UiWindow w = Window(root, 1100f, Txt.T("ARENA", "ARENA"), CloseWindow);
            if (Game.InWorld && !Cup.Shown) { BossRows(w); TeamRows(w); }
            if (Game.InWorld) CupRows(w);
            w.Body.Y += 12f;
            Ui.Button(Middle(w.Body.Row(80f, 0f), 300f), Txt.T("WRÓĆ", "BACK"), "TabMiddle", 32, Do(delegate { page = Page.Main; }));
            w.Finish();
        }

        private static void BossRows(UiWindow w)
        {
            List<NpcId> known = TeamBoss.Known();
            bossChoice = Mathf.Clamp(bossChoice, 0, known.Count - 1);
            NpcId boss = known[bossChoice];
            w.Body.Heading(Txt.T("BOSS DRUŻYNOWY", "TEAM BOSS"), 8f);
            RectTransform row = w.Body.Row(92f, 8f);
            Ui.Picture(row, "Slot", Color.white);
            Ui.Outline(Ui.Write(Ui.Node(row, "Name", known.Count > 1 ? 92f : 30f, 0f, 400f, 90f), TeamBoss.NameOf(boss).ToUpper(), 36, Ui.Gold, Ui.Look.Bold,
                known.Count > 1 ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft), 2.5f);
            Ui.Write(Ui.Node(row, "Level", 590f, 0f, 150f, 90f), Txt.T("poziom ", "level ") + TeamBoss.Level, 28, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleLeft);
            if (known.Count > 1)
            {
                StepButton(row, "Boss less", 48f, "<", delegate { bossChoice = (bossChoice + known.Count - 1) % known.Count; }).transform.localPosition += new Vector3(0f, -4f, 0f);
                StepButton(row, "Boss more", 536f, ">", delegate { bossChoice = (bossChoice + 1) % known.Count; }).transform.localPosition += new Vector3(0f, -4f, 0f);
            }
            RectTransform side = RightEnd(row, 190f, 68f);
            side.name = "Hunt";
            UiButton go = Ui.Button(side, Txt.T("DO WALKI!", "TO BATTLE!"), "ButtonRed", 30, Do(delegate { IsOpen = false; Lobby.Hunt(boss); }));
            if (!SomebodyFree(4) || !Game.CanBeInvited) go.Off();
            w.Body.Text(Txt.T("Ma dużo życia, co trzecią rundę bije wszystkich naraz, a poniżej połowy życia wpada w szał. Nagroda: dużo złota i 30% poziomu.",
                "It has lots of health, hits everybody at once every third round, and rages below half of its health. Your reward: lots of gold and 30% of a level."), 26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 18f);
        }

        // ---------------------------------------------------------------- two against two

        private static void TeamRows(UiWindow w)
        {
            w.Body.Heading(Txt.T("2 NA 2", "2 AGAINST 2"), 14f);
            List<PlayerInfo> others = new List<PlayerInfo>();
            foreach (PlayerInfo p in Session.Players.Values) if (p.Id != Session.Me) others.Add(p);
            if (others.Count < 3)
            {
                w.Body.Text(Txt.T("Potrzeba czterech graczy.", "This needs four players."), 26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 8f);
                return;
            }
            partnerChoice %= others.Count;
            PlayerInfo with = others[partnerChoice];
            string against = "";
            foreach (PlayerInfo p in others) if (p != with) against += (against.Length > 0 ? " + " : "") + Session.NameOf(p.Id);
            RectTransform row = w.Body.Row(92f, 8f);
            Ui.Picture(row, "Slot", Color.white);
            StepButton(row, "Partner less", 48f, "<", delegate { partnerChoice += 2; }).transform.localPosition += new Vector3(0f, -4f, 0f);
            Ui.Outline(Ui.Write(Ui.Node(row, "With", 92f, 6f, 400f, 44f), Txt.T("Ty + ", "You + ") + Session.NameOf(with.Id), 32, with.Color, Ui.Look.Bold, TextAnchor.MiddleCenter), 2.5f);
            Ui.Write(Ui.Node(row, "Against", 92f, 48f, 400f, 34f), Txt.T("przeciw: ", "against: ") + against, 25, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleCenter);
            StepButton(row, "Partner more", 536f, ">", delegate { partnerChoice++; }).transform.localPosition += new Vector3(0f, -4f, 0f);
            RectTransform side = RightEnd(row, 190f, 68f);
            UiButton go = Ui.Button(side, Txt.T("WYZWIJ", "CHALLENGE"), "ButtonRed", 30, Do(delegate { IsOpen = false; Lobby.ChallengeTeams(with.Id); }));
            if (!Lobby.CanTeamUp || !Game.CanBeInvited) go.Off();
        }

        // ---------------------------------------------------------------- the tournament

        private static void CupRows(UiWindow w)
        {
            w.Body.Heading(Txt.T("TURNIEJ", "TOURNAMENT"), 14f);
            if (Cup.Shown)
            {
                CupTable(w);
                if (Cup.Organising) Ui.Button(Middle(w.Body.Row(70f, 12f), 420f), Txt.T("PRZERWIJ TURNIEJ", "CALL IT OFF"), "TabMiddle", 28, Do(Cup.Cancel));
                else if (Cup.Playing) Ui.Button(Middle(w.Body.Row(70f, 12f), 420f), Txt.T("WYCOFUJĘ SIĘ", "I GIVE UP"), "TabMiddle", 28, Do(Cup.Quit));
                return;
            }
            w.Body.Text(Txt.T("Dla 3 lub 4 graczy, każdy walczy z każdym. Zwycięzca dostaje pół poziomu, a wszyscy złoto i doświadczenie.",
                "For 3 or 4 players, everybody fights everybody. The winner gets half a level, and all of you gold and experience."), 26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 8f);
            UiButton b = Ui.Button(Middle(w.Body.Row(76f, 10f), 420f), Txt.T("OGŁOŚ TURNIEJ", "CALL A TOURNAMENT"), "ButtonRed", 30, Do(delegate { IsOpen = false; Cup.Ask(); }));
            if (!Cup.CanAsk) b.Off();
        }

        private static void CupTable(UiWindow w)
        {
            List<Cup.Entrant> places = Cup.Places();
            for (int i = 0; i < places.Count; i++)
            {
                Cup.Entrant e = places[i];
                PlayerInfo p = Session.Get(e.Id);
                RectTransform row = w.Body.Row(54f, 5f);
                Ui.Plate(row);
                Ui.Write(Ui.Node(row, "Place", 18f, 0f, 40f, 52f), (i + 1) + ".", 28, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleLeft);
                Ui.Outline(Ui.Write(Ui.Node(row, "Name", 64f, 0f, 420f, 52f), e.Name, 30, e.Gone || p == null ? Ui.Faded : p.Color, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                Ui.Outline(Ui.Write(Ui.Node(row, "Wins", row.sizeDelta.x - 320f, 0f, 300f, 52f), Txt.T("wygrane: ", "wins: ") + e.Wins, 28, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
            }
            string all = "";
            foreach (Cup.Match m in Cup.Matches)
            {
                string line = Cup.Entrants[m.A].Name + " - " + Cup.Entrants[m.B].Name;
                all += (all.Length > 0 ? "\n" : "") + line + (m.Winner >= 0 ? ":  " + Cup.Entrants[m.Winner].Name : m.Winner == Cup.None ? ":  -" : m.Runs ? "  " + Txt.T("(trwa)", "(now)") : "");
            }
            w.Body.Text(all, 26, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter, 10f);
        }

        private static void BuildCupGathering(RectTransform root)
        {
            BuildAnswers(root, Txt.T("TURNIEJ", "TOURNAMENT"), Txt.T("Każdy z każdym", "Everybody against everybody"), Cup.Answers, Cup.Start, Cup.Cancel);
        }

        private static void BuildCupInvitation(RectTransform root)
        {
            RectTransform box = Ui.Pin(Ui.Node(root, "Window", 0f, 0f, 760f, 236f), 0.5f, 1f, 0f, -96f);
            Ui.Picture(box, "FramePopUp", Color.white);
            UiColumn c = new UiColumn(box, 60f, 48f, 640f);
            c.Text(Session.NameOf(Cup.Asker) + Txt.T(" zaprasza na turniej!", " invites you to a tournament!"), 34, Ui.Ink, Ui.Look.Loud, TextAnchor.MiddleCenter, 0f);
            c.Text(Txt.T("Pojedynki, każdy z każdym.", "Duels, everybody against everybody."), 28, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 10f);
            RectTransform[] b = c.Split(2, 72f, 0f);
            Ui.Button(b[0], Txt.T("DOŁĄCZ (", "JOIN (") + Plugin.JoinKey + ")", "ButtonRed", 30, Do(delegate { Cup.Answer(true); }));
            Ui.Button(b[1], Txt.T("NIE TERAZ (", "NOT NOW (") + Plugin.DeclineKey + ")", "TabMiddle", 30, Do(delegate { Cup.Answer(false); }));
            box.sizeDelta = new Vector2(760f, c.Y + 46f);
        }

        /// <summary>The table at the edge of the screen between two duels.</summary>
        private static void ShowCup()
        {
            if (!Cup.Shown || window.Visible || Escaped || ScenesManager.Transitioning || !Game.InWorld || Battle.On && !Battle.Current.Over) { race.Hide(); return; }
            List<Cup.Entrant> places = Cup.Places();
            string next = Cup.At == Cup.Step.Over ? Txt.T("Koniec turnieju", "The tournament is over") : NextMatch();
            race.Show("cup", Cup.Changes + next, delegate(RectTransform root)
            {
                RectTransform box = Ui.Pin(Ui.Node(root, "Cup", 0f, 0f, 400f, 108f + places.Count * 40f), 0f, 1f, 24f, -150f);
                Ui.Plate(box);
                Ui.Outline(Ui.Write(Ui.Node(box, "Title", 16f, 8f, 368f, 44f), Txt.T("TURNIEJ", "TOURNAMENT"), 34, Ui.Gold, Ui.Look.Loud, TextAnchor.MiddleCenter), 2.5f);
                for (int i = 0; i < places.Count; i++)
                {
                    PlayerInfo p = Session.Get(places[i].Id);
                    Ui.Outline(Ui.Write(Ui.Node(box, "Name", 22f, 54f + i * 40f, 280f, 38f), places[i].Name, 27, places[i].Gone || p == null ? Ui.Faded : p.Color, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                    Ui.Outline(Ui.Write(Ui.Node(box, "Wins", 300f, 54f + i * 40f, 78f, 38f), places[i].Wins.ToString(), 30, i == 0 && places[i].Wins > 0 ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
                }
                Ui.Write(Ui.Node(box, "Next", 14f, 58f + places.Count * 40f, 372f, 40f), next, 23, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleCenter);
            });
        }

        private static string NextMatch()
        {
            foreach (Cup.Match m in Cup.Matches)
            {
                if (m.Winner != Cup.Open || m.Round != Cup.Round) continue;
                Cup.Entrant a = Cup.Entrants[m.A], b = Cup.Entrants[m.B];
                if (a.Id == Session.Me || b.Id == Session.Me) return Txt.T("Zaraz walczysz: ", "You are next against: ") + (a.Id == Session.Me ? b : a).Name;
            }
            return Txt.T("Teraz walczą inni", "The others are fighting now");
        }

        // ---------------------------------------------------------------- a friend's fight

        private static void OpenLive(byte player)
        {
            open = true;
            page = Page.Live;
            Live.Watch(player);
            Refresh();
        }

        public static bool OnLivePage { get { return open && page == Page.Live; } }

        /// <summary>There is nothing to look at any more, and why.</summary>
        public static void CloseLive(string why)
        {
            if (!open || page != Page.Live) return;
            IsOpen = false;
            if (why != null) Toast(why, false);
        }

        private static void BuildLive(RectTransform root)
        {
            UiWindow w = Window(root, 1200f, Session.NameOf(Live.Watched).ToUpper(), CloseWindow);
            Text about = w.Body.Text(Txt.T("Zaraz zobaczysz walkę…", "The fight is about to appear…"), 30, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter, 8f);
            RectTransform stage = Middle(w.Body.Row(Live.Height, 6f), Live.Width);
            stage.sizeDelta = new Vector2(Live.Width, Live.Height);
            Image sky = Ui.Picture(stage, null, new Color(0.23f, 0.17f, 0.12f)); // Until we know the place.
            stage.gameObject.AddComponent<RectMask2D>();
            Image ground = Ui.Picture(Ui.Node(stage, "Ground", 0f, Live.Height * 0.56f, Live.Width, Live.Height * 0.44f), null, new Color(0.31f, 0.23f, 0.15f));
            sky.raycastTarget = ground.raycastTarget = false;
            Live.Show(stage, about, sky, ground);
            Ui.Button(Middle(w.Body.Row(76f, 0f), 300f), Txt.T("WRÓĆ", "BACK"), "TabMiddle", 32, Do(delegate { page = Page.Main; }));
            w.Finish();
        }

        // ---------------------------------------------------------------- the team strike

        private static bool StrikeByKey { get { return Battle.Current.Fallen == null && !Battle.Current.Raising; } }

        /// <summary>The bar below the speed of the fight. Full, it turns into a button. Returns how much room it took.</summary>
        private static float StrikeBar(RectTransform list, float y, Fight fight)
        {
            if (!fight.CanStrike) return 0f;
            RectTransform box = Ui.Node(list, "Strike", 130f, y + 30f, 260f, 60f);
            box.pivot = new Vector2(0.5f, 0.5f);
            if (fight.Charge >= Fight.FullCharge)
            {
                UiButton b = Ui.Button(box, Txt.T("SUPERCIOS!", "TEAM STRIKE!") + (StrikeByKey ? " (" + Plugin.JoinKey + ")" : ""), "ButtonRed", 28, Do(delegate { if (Battle.On) Battle.Current.WantStrike(); }));
                if (fight.LocalHeroDown) b.Off();
                else box.DOScale(1.06f, 0.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
                return 68f;
            }
            Ui.Plate(box);
            Ui.Outline(Ui.Write(Ui.Node(box, "Text", 0f, 3f, 260f, 34f), Txt.T("SUPERCIOS", "TEAM STRIKE"), 23, fight.Charge > 0 ? Ui.Gold : Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
            Bar(box, 16f, 39f, 228f, 10f, (float)fight.Charge / Fight.FullCharge);
            return 68f;
        }
    }
}
