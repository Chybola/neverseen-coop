using System;
using System.Globalization;
using SGlibrary;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>One task a day, the same for everybody because it follows from the date. Everyone does it with their own hero while playing with others.</summary>
    public static class Daily
    {
        private struct Task { public Feat Feat; public int Need; }

        private const float Battles = 2f, PartOfLevel = 0.5f;
        private const string Day = "dayNumber", Have = "dayHave";
        public static readonly string[] Keys = { Day, Have };

        private static readonly Task[] tasks =
        {
            Do(Feat.Kills, 15), Do(Feat.Wins, 4), Do(Feat.Evades, 12), Do(Feat.Champions, 2), Do(Feat.Combo, 5),
            Do(Feat.Dangerous, 1), Do(Feat.Goals, 2), Do(Feat.Kills, 25), Do(Feat.Wins, 6), Do(Feat.Evades, 20),
            Do(Feat.Bosses, 1), Do(Feat.Combo, 6), Do(Feat.Dangerous, 2), Do(Feat.Duels, 1), Do(Feat.Champions, 3)
        };

        private static Task Do(Feat feat, int need) { return new Task { Feat = feat, Need = need }; }

        private static int Today { get { return (int)(DateTime.UtcNow.Date - new DateTime(2026, 1, 1)).TotalDays; } }

        /// <summary>Seven steps on every day, so that similar tasks are not neighbours.</summary>
        private static Task Now { get { return tasks[(Today * 7 % tasks.Length + tasks.Length) % tasks.Length]; } }

        public static bool Shown { get { return Session.Active && Session.Players.Count > 1 && Game.InWorld; } }
        public static int Need { get { return Now.Need; } }
        public static int Done { get { return Feats.Kept(Day) == Today ? Mathf.Min((int)Feats.Kept(Have), Need) : 0; } }
        public static bool Over { get { return Done >= Need; } }

        public static string Text
        {
            get
            {
                switch (Now.Feat)
                {
                    case Feat.Kills: return Txt.T("Pokonaj wrogów", "Defeat enemies yourself");
                    case Feat.Wins: return Txt.T("Wygraj wspólne walki", "Win fights together");
                    case Feat.Evades: return Txt.T("Zablokuj ciosy albo zrób uniki", "Block or dodge hits yourself");
                    case Feat.Champions: return Txt.T("Pokonajcie herszta", "Defeat champions");
                    case Feat.Combo: return Txt.T("Zróbcie długie combo", "Reach a long combo");
                    case Feat.Dangerous: return Txt.T("Wygrajcie trudną walkę", "Win a hard fight");
                    case Feat.Goals: return Txt.T("Wykonajcie cele drużyny", "Reach team goals");
                    case Feat.Bosses: return Txt.T("Pokonajcie bossa drużynowego", "Defeat the team boss");
                    default: return Txt.T("Wygraj pojedynek", "Win a duel");
                }
            }
        }

        /// <summary>Called with every deed. Best is the length of a combo, or 0 when something was simply done once more.</summary>
        public static void Did(Feat feat, float best)
        {
            if (feat != Now.Feat || Session.Players.Count < 2 || Over) return;
            float have = Done;
            Feats.Keep(Day, Today);
            Feats.Keep(Have, best > 0f ? Mathf.Max(have, best) : have + 1f);
            if (!Over) return;
            Overlay.Toast(Txt.T("Wyzwanie dnia wykonane! Złoto i pół poziomu dla Ciebie.", "Challenge of the day done! Gold and half a level for you."), false, 8f);
            Ui.Play("Rewards1");
            Prizes.Gold(Battles);
            Prizes.Experience(PartOfLevel);
            Feats.Add(Feat.Days);
        }
    }

    /// <summary>How far a hero has come in the endless fights with two, three and four players.</summary>
    public static class Depths
    {
        public const int Count = Plugin.MaxPlayers - 1;
        public static readonly string[] Keys = { "endless2", "endless3", "endless4" };

        public static string Name(int which)
        {
            return which == 0 ? Txt.T("2 graczy", "2 players") : which == 1 ? Txt.T("3 graczy", "3 players") : Txt.T("4 graczy", "4 players");
        }

        /// <summary>A stage was won with so many players.</summary>
        public static void Reached(int players, int stage)
        {
            int which = players - 2;
            if (which < 0 || which >= Count || stage <= Feats.Kept(Keys[which])) return;
            bool record = Feats.Kept(Keys[which]) > 0f;
            Feats.Keep(Keys[which], stage);
            Feats.TellAgain();
            Feats.Best(Feat.Endless, stage);
            if (record) Overlay.Toast(Txt.T("Nowy rekord drużyny, ", "New team record, ") + Name(which) + ": " + Loc.Get("Interface/PopUp/Endless/Stage") + " " + stage.ToString(CultureInfo.InvariantCulture), false, 7f);
        }
    }
}
