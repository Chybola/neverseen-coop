using System;
using System.Collections.Generic;
using System.IO;
using Map;
using SGlibrary;
using UnityEngine;
using resources;
using system;

namespace NeverseenCoop
{
    /// <summary>What a hero has done together with others. The order is the order in messages and must stay.</summary>
    public enum Feat { Wins, Kills, Champions, Dangerous, Combo, Evades, Raises, Duels, Races, Fish, Goals, /* since 4 features: */ Bosses, Cups, Days, Endless }

    /// <summary>
    /// The deeds of a hero in co-op and the badges for them. They are saved in the hero's own co-op slot,
    /// so another hero starts from nothing.
    /// </summary>
    public static class Feats
    {
        public const int Tiers = 3;
        public const string Key = "coopFeats";
        private const string Title = "title";
        private const float AwayAfter = 180f;
        /// <summary>The badge that brings a title, silver.</summary>
        public const int TitleTier = 2;

        public static readonly int Count = Enum.GetValues(typeof(Feat)).Length;

        private static readonly int[][] needed =
        {
            new[] { 5, 25, 100 }, new[] { 50, 300, 1500 }, new[] { 3, 15, 50 }, new[] { 1, 10, 40 }, new[] { 4, 7, 12 }, new[] { 25, 150, 600 },
            new[] { 1, 10, 30 }, new[] { 1, 5, 20 }, new[] { 1, 5, 20 }, new[] { 10, 50, 200 }, new[] { 3, 15, 50 },
            new[] { 1, 5, 20 }, new[] { 1, 3, 10 }, new[] { 2, 10, 40 }, new[] { 5, 15, 40 }
        };

        private static Dictionary<string, float> mine = Empty();
        private static readonly string[] names = Enum.GetNames(typeof(Feat));
        private static bool untold = true;
        private static float next, touchedAt;
        private static Vector3 mouse;

        private static Dictionary<string, float> Empty()
        {
            Dictionary<string, float> empty = new Dictionary<string, float>();
            foreach (string name in Enum.GetNames(typeof(Feat))) empty[name] = 0f;
            foreach (string[] more in new[] { Goals.Keys, Daily.Keys, Depths.Keys }) foreach (string name in more) empty[name] = 0f;
            empty[Title] = 0f;
            return empty;
        }

        // ---------------------------------------------------------------- counting

        private static bool Counting { get { return SaveProfile.Coop && Session.Active && Game.InWorld; } }

        public static float Mine(Feat feat) { return mine[names[(int)feat]]; }

        public static void Add(Feat feat)
        {
            if (!Counting) return;
            Set(feat, Mine(feat) + 1f);
            Daily.Did(feat, 0f);
        }

        public static void Best(Feat feat, float value)
        {
            if (!Counting) return;
            if (value > Mine(feat)) Set(feat, value);
            Daily.Did(feat, value);
        }

        private static void Set(Feat feat, float value)
        {
            int before = Tier(feat, Mine(feat));
            mine[names[(int)feat]] = value;
            untold = true;
            int now = Tier(feat, value);
            if (now <= before) return;
            Overlay.Toast(Txt.T("Nowa odznaka: ", "New badge: ") + Name(feat) + " (" + TierName(now) + ")", false, 7f);
            Overlay.Ping();
        }

        /// <summary>0 without a badge, 1 to 3 for bronze, silver and gold.</summary>
        public static int Tier(Feat feat, float value)
        {
            int tier = 0;
            foreach (int need in needed[(int)feat]) if (value >= need) tier++;
            return tier;
        }

        /// <summary>What the next badge takes, or the last one when all are there.</summary>
        public static int Next(Feat feat, float value)
        {
            int[] steps = needed[(int)feat];
            return steps[Mathf.Min(Tier(feat, value), steps.Length - 1)];
        }

        public static int Badges(PlayerInfo p)
        {
            int all = 0;
            for (int i = 0; i < Count; i++) all += Tier((Feat)i, p.Feats[i]);
            return all;
        }

        public static string Name(Feat feat)
        {
            switch (feat)
            {
                case Feat.Wins: return Txt.T("Wygrane walki", "Fights won");
                case Feat.Kills: return Txt.T("Pokonani wrogowie", "Enemies defeated");
                case Feat.Champions: return Txt.T("Pokonani herszci", "Champions defeated");
                case Feat.Dangerous: return Txt.T("Wygrane trudne walki", "Hard fights won");
                case Feat.Combo: return Txt.T("Najdłuższe combo drużyny", "Longest team combo");
                case Feat.Evades: return Txt.T("Bloki i uniki", "Blocks and dodges");
                case Feat.Raises: return Txt.T("Podniesieni koledzy", "Friends helped up");
                case Feat.Duels: return Txt.T("Wygrane pojedynki", "Duels won");
                case Feat.Races: return Txt.T("Wygrane zawody", "Contests won");
                case Feat.Fish: return Txt.T("Złowione ryby", "Fish caught");
                case Feat.Goals: return Txt.T("Cele drużyny", "Team goals");
                case Feat.Bosses: return Txt.T("Bossowie drużynowi", "Team bosses");
                case Feat.Cups: return Txt.T("Wygrane turnieje", "Tournaments won");
                case Feat.Days: return Txt.T("Wyzwania dnia", "Challenges of the day");
                default: return Txt.T("Najdalej w Endless", "Farthest in Endless");
            }
        }

        // ---------------------------------------------------------------- titles

        /// <summary>What a silver badge lets a hero call themself.</summary>
        public static string TitleFor(Feat feat)
        {
            switch (feat)
            {
                case Feat.Wins: return Txt.T("Stara gwardia", "Old Guard");
                case Feat.Kills: return Txt.T("Postrach potworów", "Monster Bane");
                case Feat.Champions: return Txt.T("Koszmar hersztów", "Champion Hunter");
                case Feat.Dangerous: return Txt.T("Bez strachu", "Fearless");
                case Feat.Combo: return Txt.T("Maszyna do combo", "Combo Machine");
                case Feat.Evades: return Txt.T("Żywa tarcza", "Living Shield");
                case Feat.Raises: return Txt.T("Dobry duch", "Guardian Angel");
                case Feat.Duels: return Txt.T("Postrach areny", "Terror of the Arena");
                case Feat.Races: return Txt.T("Błyskawica", "Lightning");
                case Feat.Fish: return Txt.T("Złota rybka", "Golden Fish");
                case Feat.Goals: return Txt.T("Dusza drużyny", "Soul of the Team");
                case Feat.Bosses: return Txt.T("Pogromca bossów", "Boss Slayer");
                case Feat.Cups: return Txt.T("Gwiazda turniejów", "Tournament Star");
                case Feat.Days: return Txt.T("Codzienna forma", "Daily Hero");
                default: return Txt.T("Nie do zdarcia", "Unstoppable");
            }
        }

        /// <summary>The title that somebody wears and has earned, or null. 1 stands for the first badge.</summary>
        public static string TitleOf(PlayerInfo p)
        {
            return p.Title > 0 && p.Title <= Count && Tier((Feat)(p.Title - 1), p.Feats[p.Title - 1]) >= TitleTier ? TitleFor((Feat)(p.Title - 1)) : null;
        }

        /// <summary>The titles we may choose from. 0 means none.</summary>
        public static List<int> MyTitles()
        {
            List<int> list = new List<int> { 0 };
            for (int i = 0; i < Count; i++) if (Tier((Feat)i, Mine((Feat)i)) >= TitleTier) list.Add(i + 1);
            return list;
        }

        public static void NextTitle(int step)
        {
            List<int> list = MyTitles();
            int at = Mathf.Max(0, list.IndexOf((int)mine[Title]));
            mine[Title] = list[(at + step + list.Count) % list.Count];
            untold = true;
            next = 0f;
        }

        public static string TierName(int tier)
        {
            return tier == 1 ? Txt.T("brąz", "bronze") : tier == 2 ? Txt.T("srebro", "silver") : Txt.T("złoto", "gold");
        }

        private static readonly Color[] tierColors = { new Color(1f, 1f, 1f, 0.22f), new Color(0.80f, 0.50f, 0.26f), new Color(0.80f, 0.84f, 0.90f), new Color(1f, 0.80f, 0.25f) };

        public static Color TierColor(int tier) { return tierColors[tier]; }

        // ---------------------------------------------------------------- saving

        public static void Load()
        {
            mine = SaveProfile.Coop ? SaveSystem.LoadDictionary(Key, Empty()) : Empty();
            untold = true;
            Goals.Load();
        }

        /// <summary>Adds the deeds to the save that is just being put together.</summary>
        public static void Store() { SaveSystem.WriteDictionary(Key, mine); }

        /// <summary>The goals of the host are kept in the same place.</summary>
        public static float Kept(string key) { return mine[key]; }
        public static void Keep(string key, float value) { mine[key] = value; }

        // ---------------------------------------------------------------- telling the others

        public static void TellAgain() { untold = true; }

        public static void Update()
        {
            if (Input.anyKey || Input.mousePosition != mouse) { touchedAt = Time.realtimeSinceStartup; mouse = Input.mousePosition; }
            if (!Session.Active || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 1f;
            PlayerInfo me = Session.Get(Session.Me);
            bool away = Time.realtimeSinceStartup - touchedAt > AwayAfter;
            if (away != me.Away) { me.Away = away; untold = true; }
            if (!untold) return;
            untold = false;
            for (int i = 0; i < Count; i++) me.Feats[i] = mine[names[i]];
            for (int i = 0; i < Depths.Count; i++) me.Depths[i] = (int)mine[Depths.Keys[i]];
            me.Title = (int)mine[Title];
            Session.Send(Msg.Card, Session.All, w =>
            {
                w.Write(me.Away);
                w.Write((byte)Count);
                foreach (float feat in me.Feats) w.Write(feat);
                w.Write((byte)me.Title); // Version 3.0 stops reading before this.
                foreach (int depth in me.Depths) w.Write(depth);
            });
        }

        public static void Handle(byte from, BinaryReader r)
        {
            PlayerInfo p = Session.Get(from);
            if (p == null) return;
            p.Away = r.ReadBoolean();
            int count = r.ReadByte(), before = Badges(p);
            bool first = p.Card == false;
            for (int i = 0; i < count; i++)
            {
                float value = r.ReadSingle();
                if (i >= Count) continue;
                int old = Tier((Feat)i, p.Feats[i]), now = Tier((Feat)i, value);
                p.Feats[i] = value;
                if (!first && now > old) Overlay.Toast(p.Name + Txt.T(" zdobywa odznakę: ", " earns a badge: ") + Name((Feat)i) + " (" + TierName(now) + ")", false);
            }
            p.Card = true;
            if (!Session.HasMore(r)) return;
            p.Title = r.ReadByte();
            for (int i = 0; i < Depths.Count; i++) p.Depths[i] = r.ReadInt32();
        }
    }

    /// <summary>What the party can work on together. The order is the order in messages and must stay.</summary>
    public enum Goal : byte { None, Kills, Wins, Evades, Champions, Combo, Fish, Trainings, Races, Dangerous }

    /// <summary>
    /// Three goals for the whole party. The host keeps them, everybody reports what they did, and when a goal is reached
    /// everybody gets experience and the shared purse gets gold.
    /// </summary>
    public static class Goals
    {
        public class State { public Goal Goal; public int Have; public float GoneAt; }

        private enum Word : byte { Did, List, Done }

        private const int Slots = 3;
        private const float PartOfLevel = 0.2f, ShowDone = 6f;

        public static readonly string[] Keys = { "goal0", "have0", "goal1", "have1", "goal2", "have2" };
        /// <summary>What everybody sees. Empty until the host has told us.</summary>
        public static readonly List<State> Now = new List<State>();
        /// <summary>Grows with every change, so the list knows when to draw itself again.</summary>
        public static int Changes { get; private set; }
        private static bool untold;
        private static float nextTell;

        private static readonly int[] needed = { 0, 20, 3, 15, 2, 2, 6, 3, 1, 1 };

        public static int Need(Goal goal) { return needed[(int)goal]; }

        public static string Text(Goal goal)
        {
            switch (goal)
            {
                case Goal.Kills: return Txt.T("Pokonajcie wrogów", "Defeat enemies");
                case Goal.Wins: return Txt.T("Wygrajcie walki", "Win fights");
                case Goal.Evades: return Txt.T("Blokujcie i unikajcie ciosów", "Block and dodge hits");
                case Goal.Champions: return Txt.T("Pokonajcie herszta", "Defeat champions");
                case Goal.Combo: return Txt.T("Zróbcie combo x5", "Reach a combo of 5");
                case Goal.Fish: return Txt.T("Złówcie ryby", "Catch fish");
                case Goal.Trainings: return Txt.T("Skończcie treningi", "Finish trainings");
                case Goal.Races: return Txt.T("Zróbcie zawody", "Hold a contest");
                default: return Txt.T("Wygrajcie trudną walkę", "Win a hard fight");
            }
        }

        /// <summary>There is something to work on, and somebody to do it with.</summary>
        public static bool Shown { get { return Session.Active && Now.Count > 0 && Session.Players.Count > 1; } }

        public static void Reset()
        {
            Now.Clear();
            Changes++;
        }

        public static void TellAgain() { untold = true; }

        /// <summary>The host's hero brings the goals along.</summary>
        public static void Load()
        {
            if (Session.Active && !Session.IsHost) return;
            Now.Clear();
            for (int i = 0; i < Slots; i++)
            {
                Goal goal = (Goal)(int)Feats.Kept(Keys[i * 2]);
                if (goal != Goal.None && (int)goal < needed.Length) Now.Add(new State { Goal = goal, Have = (int)Feats.Kept(Keys[i * 2 + 1]) });
            }
            Changed();
        }

        private static void Changed()
        {
            Changes++;
            untold = true;
            for (int i = 0; i < Slots; i++)
            {
                State s = i < Now.Count && Now[i].GoneAt == 0f ? Now[i] : null;
                Feats.Keep(Keys[i * 2], s == null ? 0f : (float)s.Goal);
                Feats.Keep(Keys[i * 2 + 1], s == null ? 0f : s.Have);
            }
        }

        /// <summary>We did something that may be one of the goals.</summary>
        public static void Count(Goal goal)
        {
            if (!Session.Active || Session.Players.Count < 2 || !Now.Exists(s => s.Goal == goal && s.GoneAt == 0f)) return;
            if (Session.IsHost) Take(goal);
            else Session.Send(Msg.Goals, Session.HostId, w => { w.Write((byte)Word.Did); w.Write((byte)goal); });
        }

        private static void Take(Goal goal)
        {
            State state = Now.Find(s => s.Goal == goal && s.GoneAt == 0f);
            if (state == null) return;
            state.Have++;
            if (state.Have >= Need(goal))
            {
                state.GoneAt = Time.realtimeSinceStartup + ShowDone;
                last = goal;
                Session.Send(Msg.Goals, Session.All, w => { w.Write((byte)Word.Done); w.Write((byte)goal); });
                Reward(goal);
            }
            Changed();
        }

        private static void Reward(Goal goal)
        {
            Overlay.Toast(Txt.T("Cel wykonany: ", "Goal reached: ") + Text(goal) + Txt.T(". Nagroda: złoto i doświadczenie!", ". Your reward: gold and experience!"), false, 7f);
            Ui.Play("Rewards1");
            if (!Game.InWorld) return;
            Feats.Add(Feat.Goals);
            Prizes.Experience(PartOfLevel);
            if (Session.IsHost) Prizes.Gold(1f);
        }

        /// <summary>The host puts a new goal into every empty place.</summary>
        private static void Fill()
        {
            float now = Time.realtimeSinceStartup;
            bool changed = Now.RemoveAll(s => s.GoneAt > 0f && s.GoneAt < now) > 0;
            while (Now.Count < Slots)
            {
                List<Goal> free = new List<Goal>();
                for (int i = 1; i < needed.Length; i++) if (!Now.Exists(s => s.Goal == (Goal)i) && Possible((Goal)i) && (Goal)i != last) free.Add((Goal)i);
                if (free.Count == 0) break;
                Now.Add(new State { Goal = free[UnityEngine.Random.Range(0, free.Count)] });
                changed = true;
            }
            if (changed) Changed();
        }

        /// <summary>Just reached, so it does not come back at once.</summary>
        private static Goal last;

        private static bool Possible(Goal goal)
        {
            if (goal == Goal.Trainings || goal == Goal.Races) return Game.Save.townState.Get(ScenesId.Training);
            if (goal == Goal.Dangerous) // Such fights need version 3.0 from everybody.
            {
                foreach (PlayerInfo p in Session.Players.Values) if (p.Id != Session.Me && !p.Knows(3)) return false;
                return true;
            }
            if (goal != Goal.Fish) return true;
            foreach (KeyValuePair<string, StageStateStru> stage in Game.Save.stagesState.State)
                if (stage.Key.StartsWith("Fishing") && stage.Value.State != StageState.Locked) return true;
            return false;
        }

        public static void Update()
        {
            if (!Session.Active || !Session.IsHost || Time.realtimeSinceStartup < nextTell) return;
            nextTell = Time.realtimeSinceStartup + 0.5f;
            if (WorldSync.Synced && Game.InWorld) Fill();
            if (!untold) return;
            untold = false;
            Session.Send(Msg.Goals, Session.All, w =>
            {
                w.Write((byte)Word.List);
                w.Write((byte)Now.Count);
                foreach (State s in Now) { w.Write((byte)s.Goal); w.Write(s.Have); }
            });
        }

        public static void Handle(byte from, BinaryReader r)
        {
            switch ((Word)r.ReadByte())
            {
                case Word.Did:
                    if (Session.IsHost) Take((Goal)r.ReadByte());
                    break;
                case Word.List:
                    if (from != Session.HostId) break;
                    Now.Clear();
                    for (int n = r.ReadByte(); n > 0; n--)
                    {
                        State s = new State { Goal = (Goal)r.ReadByte(), Have = r.ReadInt32() };
                        if (s.Goal == Goal.None || (int)s.Goal >= needed.Length) continue; // A later version may have more of them.
                        if (s.Have >= Need(s.Goal)) s.GoneAt = 1f;
                        Now.Add(s);
                    }
                    Changes++;
                    break;
                case Word.Done:
                    if (from == Session.HostId) Reward((Goal)r.ReadByte());
                    break;
            }
        }
    }

    /// <summary>What happened lately, for everybody who missed a note.</summary>
    public static class Journal
    {
        public class Entry { public string Time, Text; public bool Error; }

        private const int Most = 60;
        /// <summary>The newest at the end.</summary>
        public static readonly List<Entry> Entries = new List<Entry>();
        public static int Total { get; private set; }

        public static void Add(string text, bool error)
        {
            Entries.Add(new Entry { Time = DateTime.Now.ToString("HH:mm"), Text = text, Error = error });
            if (Entries.Count > Most) Entries.RemoveAt(0);
            Total++;
        }
    }

    /// <summary>Training is more fun in company, and pays off more as well.</summary>
    public static class Together
    {
        private const float PerFriend = 0.15f;

        /// <summary>0.15 means 15 percent more experience from training, because one friend is in the camp too.</summary>
        public static float Bonus
        {
            get
            {
                if (!Session.Active || Game.Scene != ScenesId.Training) return 0f;
                int friends = 0;
                foreach (PlayerInfo p in Session.Players.Values) if (p.Id != Session.Me && p.HasHero && p.Scene == ScenesId.Training) friends++;
                return friends * PerFriend;
            }
        }
    }
}
