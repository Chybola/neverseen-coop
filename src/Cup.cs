using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>
    /// A small tournament for three or four players: everybody fights a duel against everybody else. Whoever calls it out keeps the table,
    /// starts a duel as soon as both players are free, and sends the table to all after every change.
    /// </summary>
    public static class Cup
    {
        public enum Step { None, Asking, Running, Over }

        public class Entrant
        {
            public byte Id;
            public string Name = "";
            public bool Gone;
            /// <summary>Only the organiser needs these: can start right away, and when we last saw this player.</summary>
            public bool Free, Missing;
            public float Seen;
            public int Wins;
            /// <summary>The health that was left after the wins, to tell equals apart.</summary>
            public float Left;
        }

        public class Match
        {
            public int A, B, Round, Winner = Open;
            public bool Runs;
            public float Left;
            public float Since;
            public int Tries;
        }

        private enum Word : byte { Ask, Answer, Table, Free, Play, Result, Stop, Quit }

        /// <summary>A match without a winner yet, and one that nobody won because both have left.</summary>
        public const int Open = -1, None = -2;
        public const int Fewest = 3;
        private const float Pause = 4f, LostAfter = 20f, ForgetAfter = 60f, ShowFor = 40f, Battles = 1.5f, ForAll = 0.15f, ForWinner = 0.5f;

        private static byte organiser;
        private static bool mine, toldFree;
        private static float nextLook, overAt;
        private static byte asker;

        public static Step At { get; private set; }
        public static readonly List<Entrant> Entrants = new List<Entrant>();
        public static readonly List<Match> Matches = new List<Match>();
        public static readonly SortedDictionary<byte, Lobby.Answer> Answers = new SortedDictionary<byte, Lobby.Answer>();
        /// <summary>Somebody asks whether we play along.</summary>
        public static bool Invited { get; private set; }
        public static byte Asker { get { return asker; } }
        /// <summary>Changes with everything in the table.</summary>
        public static int Changes { get; private set; }
        public static bool Organising { get { return mine && At == Step.Running; } }
        public static bool Shown { get { return At == Step.Running || At == Step.Over && Time.realtimeSinceStartup < overAt + ShowFor; } }

        public static void Reset()
        {
            At = Step.None;
            mine = Invited = toldFree = false;
            Entrants.Clear();
            Matches.Clear();
            Answers.Clear();
        }

        // ---------------------------------------------------------------- calling it out

        private static List<byte> Others()
        {
            List<byte> others = new List<byte>();
            foreach (PlayerInfo p in Session.Players.Values) if (p.Id != Session.Me && p.HasHero && p.Knows(4)) others.Add(p.Id);
            return others;
        }

        public static bool CanAsk { get { return Session.Active && Game.InWorld && At != Step.Asking && At != Step.Running && !Invited && Others().Count + 1 >= Fewest; } }

        public static void Ask()
        {
            if (!CanAsk) return;
            Reset();
            At = Step.Asking;
            mine = true;
            foreach (byte id in Others())
            {
                Answers[id] = Lobby.Answer.Waiting;
                Tell(id, Word.Ask, null);
            }
        }

        public static void Cancel()
        {
            if (At != Step.Asking && !Organising) return;
            Tell(Session.All, Word.Stop, null);
            Reset();
        }

        public static void Answer(bool yes)
        {
            if (!Invited) return;
            Invited = false;
            Tell(asker, Word.Answer, w => w.Write(yes));
        }

        /// <summary>We do not want to play on. The matches that are left go to the others.</summary>
        public static void Quit()
        {
            Entrant me = Mine;
            if (At != Step.Running || me == null || me.Gone) return;
            if (mine) Leave(Session.Me);
            else Tell(organiser, Word.Quit, null);
        }

        private static Entrant Mine { get { return Entrants.Find(e => e.Id == Session.Me); } }
        public static bool Playing { get { return At == Step.Running && Mine != null && !Mine.Gone; } }

        public static void Start()
        {
            if (At != Step.Asking) return;
            List<byte> all = new List<byte> { Session.Me };
            foreach (KeyValuePair<byte, Lobby.Answer> a in Answers) if (a.Value == Lobby.Answer.Joined) all.Add(a.Key);
            if (all.Count < Fewest)
            {
                Overlay.Toast(Txt.T("Do turnieju potrzeba co najmniej 3 graczy", "A tournament needs at least 3 players"), false);
                Cancel();
                return;
            }
            Tell(Session.All, Word.Stop, null); // For those who have not answered yet.
            float now = Time.realtimeSinceStartup;
            foreach (byte id in all) Entrants.Add(new Entrant { Id = id, Name = Session.NameOf(id), Seen = now });
            // Four players make three rounds of two duels, three players three rounds of one.
            int[] pairs = all.Count == 3 ? new[] { 0, 1, 1, 2, 2, 0 } : new[] { 0, 1, 2, 3, 0, 2, 1, 3, 0, 3, 1, 2 };
            for (int i = 0; i < pairs.Length; i += 2) Matches.Add(new Match { A = pairs[i], B = pairs[i + 1], Round = all.Count == 3 ? i / 2 : i / 4 });
            At = Step.Running;
            organiser = Session.Me;
            Answers.Clear();
            Changed();
            Overlay.Toast(Txt.T("Turniej! Każdy walczy z każdym.", "Tournament! Everybody fights everybody."), false);
        }

        // ---------------------------------------------------------------- the organiser's side

        private static void Changed()
        {
            Count();
            Changes++;
            Tell(Session.All, Word.Table, WriteTable);
        }

        /// <summary>The player behind an entrant. After a lost connection somebody comes back under another number.</summary>
        private static PlayerInfo PlayerOf(Entrant e)
        {
            PlayerInfo p = Session.Get(e.Id);
            if (p != null && (!p.HasHero || p.Name == e.Name)) return p;
            foreach (PlayerInfo other in Session.Players.Values)
                if (other.HasHero && other.Name == e.Name && !Entrants.Exists(x => x.Id == other.Id && x != e)) return other;
            return null;
        }

        public static int Round
        {
            get
            {
                int round = int.MaxValue;
                foreach (Match m in Matches) if (m.Winner == Open) round = Mathf.Min(round, m.Round);
                return round;
            }
        }

        public static void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now < nextLook) return;
            nextLook = now + 0.5f;
            if (At == Step.Asking)
            {
                if (!Game.InWorld) { Cancel(); return; }
                foreach (Lobby.Answer a in Answers.Values) if (a == Lobby.Answer.Waiting) return;
                Start();
                return;
            }
            if (At != Step.Running) return;
            TellFree();
            if (!mine) return;
            bool changed = false;
            foreach (Entrant e in Entrants)
            {
                PlayerInfo p = PlayerOf(e);
                if (p != null)
                {
                    e.Seen = now;
                    if (p.Id == e.Id && !e.Missing) continue;
                    e.Id = p.Id;
                    e.Free = e.Missing = false; // Back again, and without the table.
                    changed = true;
                }
                else if (!e.Gone && now - e.Seen > ForgetAfter) { e.Gone = true; changed = true; }
            }
            int round = Round;
            foreach (Match m in Matches)
            {
                if (m.Winner != Open || m.Round != round) continue;
                Entrant a = Entrants[m.A], b = Entrants[m.B];
                if (a.Gone || b.Gone) { m.Winner = !a.Gone ? m.A : !b.Gone ? m.B : None; m.Runs = false; changed = true; continue; }
                bool free = a.Free && b.Free;
                if (!free) { if (!m.Runs) m.Since = now; continue; }
                if (m.Runs)
                {
                    if (now - m.Since < LostAfter) continue; // It did not start, or ended without a result: once more, but not for ever.
                    m.Runs = false;
                    m.Since = now;
                    if (++m.Tries >= 3) m.Winner = None;
                    changed = true;
                    continue;
                }
                if (now - m.Since < Pause) continue;
                m.Runs = true;
                m.Since = now;
                changed = true;
                bool swap = Random.value < 0.5f; // Whoever is challenged strikes first.
                byte first = (swap ? b : a).Id, second = (swap ? a : b).Id;
                if (first == Session.Me) Lobby.StartDuel(second);
                else Tell(first, Word.Play, w => w.Write(second));
            }
            if (Round == int.MaxValue) Finish();
            else if (changed) Changed();
        }

        private static void Leave(byte id)
        {
            Entrant e = Entrants.Find(x => x.Id == id);
            if (e == null || e.Gone) return;
            e.Gone = true;
            Changed();
        }

        private static void Finish()
        {
            At = Step.Over;
            Changed();
            Prizes.Gold(Battles);
            Ended();
        }

        private static void OnResult(byte winner, byte loser, float left)
        {
            if (!mine || At != Step.Running) return;
            foreach (Match m in Matches)
            {
                byte a = Entrants[m.A].Id, b = Entrants[m.B].Id;
                if (m.Winner != Open || !m.Runs || !(a == winner && b == loser || a == loser && b == winner)) continue;
                m.Winner = a == winner ? m.A : m.B;
                m.Left = left;
                m.Runs = false;
                Entrants[m.A].Free = Entrants[m.B].Free = false; // Until they say so again.
                Changed();
                return;
            }
        }

        // ---------------------------------------------------------------- everybody

        /// <summary>Told again now and then, because the organiser forgets it after every match.</summary>
        private static float freeAgain;

        private static void TellFree()
        {
            Entrant me = Mine;
            if (me == null || me.Gone) return;
            bool free = Lobby.Free && !Lobby.Gathering && Lobby.Invited == null && Battle.Next == null;
            if (mine) { me.Free = free; return; }
            if (free == toldFree && Time.realtimeSinceStartup < freeAgain) return;
            toldFree = free;
            freeAgain = Time.realtimeSinceStartup + 2f;
            Tell(organiser, Word.Free, w => w.Write(free));
        }

        /// <summary>A duel is over. Both players report the same.</summary>
        public static void OnDuel(byte rival, bool won, float health)
        {
            if (!Playing) return;
            byte winner = won ? Session.Me : rival, loser = won ? rival : Session.Me;
            Rival body = null;
            if (!won && Battle.On) foreach (Combat.FighterEnemy e in Battle.Current.Manager.Enemies) body = e as Rival ?? body;
            float left = won ? health : body == null ? 0f : body.HealthPool.Ratio;
            if (mine) OnResult(winner, loser, left);
            else Tell(organiser, Word.Result, w => { w.Write(winner); w.Write(loser); w.Write(left); });
        }

        /// <summary>Best first.</summary>
        public static List<Entrant> Places()
        {
            List<Entrant> places = new List<Entrant>(Entrants);
            places.Sort((a, b) => a.Wins != b.Wins ? b.Wins.CompareTo(a.Wins) : b.Left.CompareTo(a.Left));
            return places;
        }

        private static void Count()
        {
            foreach (Entrant e in Entrants) { e.Wins = 0; e.Left = 0f; }
            foreach (Match m in Matches) if (m.Winner >= 0) { Entrants[m.Winner].Wins++; Entrants[m.Winner].Left += m.Left; }
        }

        private static void Ended()
        {
            overAt = Time.realtimeSinceStartup;
            Entrant best = Places()[0], me = Mine;
            Overlay.Toast(best.Wins == 0 ? Txt.T("Turniej skończony bez zwycięzcy", "The tournament ended without a winner") : Txt.T("Turniej wygrywa ", "The tournament goes to ") + best.Name + "!", false, 8f);
            Ui.Play("Rewards1");
            if (me == null || me.Gone) return;
            Prizes.Experience(me == best && best.Wins > 0 ? ForWinner : ForAll);
            if (me == best && best.Wins > 0) Feats.Add(Feat.Cups);
        }

        public static void OnPlayerGone(byte id)
        {
            Answers.Remove(id);
            if (Invited && asker == id) Invited = false;
            Entrant gone = Entrants.Find(e => e.Id == id);
            if (gone != null) gone.Missing = true;
            if (At != Step.Running || mine || organiser != id) return;
            Overlay.Toast(Txt.T("Turniej przerwany", "The tournament was called off"), false);
            Reset();
        }

        // ---------------------------------------------------------------- messages

        private static void Tell(byte to, Word word, System.Action<BinaryWriter> write)
        {
            Session.Send(Msg.Cup, to, w => { w.Write((byte)word); if (write != null) write(w); });
        }

        private static void WriteTable(BinaryWriter w)
        {
            w.Write((byte)At);
            w.Write((byte)Entrants.Count);
            foreach (Entrant e in Entrants) { w.Write(e.Id); w.Write(e.Name); w.Write(e.Gone); }
            w.Write((byte)Matches.Count);
            foreach (Match m in Matches) { w.Write((byte)m.A); w.Write((byte)m.B); w.Write((byte)m.Round); w.Write((sbyte)m.Winner); w.Write(m.Runs); w.Write(m.Left); }
        }

        private static void ReadTable(byte from, BinaryReader r)
        {
            if (mine && (At == Step.Asking || At == Step.Running)) return;
            mine = false; // Ours is over, this one belongs to somebody else.
            Step before = At;
            bool known = At == Step.Running && organiser == from;
            organiser = from;
            At = (Step)r.ReadByte();
            Entrants.Clear();
            Matches.Clear();
            for (int n = r.ReadByte(); n > 0; n--) Entrants.Add(new Entrant { Id = r.ReadByte(), Name = r.ReadString(), Gone = r.ReadBoolean() });
            for (int n = r.ReadByte(); n > 0; n--)
                Matches.Add(new Match { A = r.ReadByte(), B = r.ReadByte(), Round = r.ReadByte(), Winner = r.ReadSByte(), Runs = r.ReadBoolean(), Left = r.ReadSingle() });
            Count();
            Changes++;
            if (!known && At == Step.Running)
            {
                Invited = false;
                Overlay.Toast(Txt.T("Turniej! Każdy walczy z każdym.", "Tournament! Everybody fights everybody."), false);
            }
            if (At == Step.Over && before == Step.Running) Ended();
        }

        public static void Handle(byte from, BinaryReader r)
        {
            switch ((Word)r.ReadByte())
            {
                case Word.Ask:
                    if (!Game.InWorld || At == Step.Asking || At == Step.Running) { Tell(from, Word.Answer, w => w.Write(false)); break; }
                    asker = from;
                    Invited = true;
                    Overlay.Ping();
                    break;
                case Word.Answer:
                    bool yes = r.ReadBoolean();
                    if (At == Step.Asking && Answers.ContainsKey(from)) Answers[from] = yes ? Lobby.Answer.Joined : Lobby.Answer.Declined;
                    break;
                case Word.Table: ReadTable(from, r); break;
                case Word.Free:
                    Entrant e = mine ? Entrants.Find(x => x.Id == from) : null;
                    if (e != null) e.Free = r.ReadBoolean();
                    break;
                case Word.Play: if (from == organiser && At == Step.Running) Lobby.StartDuel(r.ReadByte()); break;
                case Word.Result: OnResult(r.ReadByte(), r.ReadByte(), r.ReadSingle()); break;
                case Word.Quit: if (mine) Leave(from); break;
                case Word.Stop:
                    if (Invited && asker == from) Invited = false;
                    if (At != Step.Running || mine || organiser != from) break;
                    Overlay.Toast(Txt.T("Turniej przerwany", "The tournament was called off"), false);
                    Reset();
                    break;
            }
        }
    }
}
