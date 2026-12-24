using System;
using System.Collections.Generic;
using System.IO;
using Hero;
using SGlibrary;
using Training;
using UnityEngine;
using heroMenu;

namespace NeverseenCoop
{
    /// <summary>
    /// A race in the training camp: everybody does the same training for a minute, and the longest combo wins. The training itself is the
    /// game's own, so points and experience count as always. Everyone keeps their own time from the moment their training really begins.
    /// </summary>
    public static class Race
    {
        public enum Step { None, Asking, Accepted, Meeting, Counting, Running, Finishing, Over }

        private enum Word : byte { Ask, Answer, Cancel, Meet, Here, Go, Score }

        public class Runner { public string Name; public Color Color; public int Best, Now; public bool Here, Done; }

        private const float Length = 60f, CountDown = 3f;

        private static int counter, id, sent;
        private static byte leader;
        private static bool here;
        private static float deadline, nextWalk, nextScore, ends;

        public static Step At { get; private set; }
        public static int Training { get; private set; }
        public static readonly SortedDictionary<byte, Lobby.Answer> Answers = new SortedDictionary<byte, Lobby.Answer>();
        public static readonly SortedDictionary<byte, Runner> Runners = new SortedDictionary<byte, Runner>();

        /// <summary>Somebody asks us for a race.</summary>
        public static bool Invited { get; private set; }
        public static byte Asker { get; private set; }

        /// <summary>No time for a fight now.</summary>
        public static bool Busy { get { return At >= Step.Asking && At <= Step.Running; } }

        public static string TrainingName { get { return Records.TrainingName(Training); } }

        /// <summary>Seconds left, or until it starts. -1 while the clock does not run yet.</summary>
        public static int Clock
        {
            get
            {
                if (At == Step.Counting) return Mathf.Max(1, Mathf.CeilToInt(deadline - Time.realtimeSinceStartup));
                return At != Step.Running || ends == 0f ? -1 : Mathf.Max(0, Mathf.CeilToInt(ends - Time.realtimeSinceStartup));
            }
        }

        /// <summary>We stand in the camp and nothing is going on there.</summary>
        public static bool InCamp
        {
            get { return Game.Scene == ScenesId.Training && Game.NothingOpen && !MainTraining.Running && !TrainingResult.Running && MainTraining.UI != null; }
        }

        public static bool CanAsk { get { return !Busy && InCamp && Rivals().Count > 0; } }

        private static List<byte> Rivals()
        {
            List<byte> list = new List<byte>();
            foreach (PlayerInfo p in Session.Players.Values)
                if (p.Id != Session.Me && p.HasHero && p.CanJoin && p.Version.Length > 0) list.Add(p.Id);
            return list;
        }

        public static bool Unlocked(int training)
        {
            bool open;
            return Game.Save.trainingState.Unlocked.TryGetValue(Records.Trainings[training].ToString(), out open) && open;
        }

        public static void Reset()
        {
            At = Step.None;
            Invited = false;
            Answers.Clear();
            Runners.Clear();
        }

        // ---------------------------------------------------------------- finding rivals

        public static void Ask(int training)
        {
            if (Busy || !Unlocked(training)) return;
            List<byte> rivals = Rivals();
            Decline();
            Reset();
            if (rivals.Count == 0) { Overlay.Toast(Txt.T("Nikt nie ma teraz czasu na wyścig", "Nobody has time for a race right now"), false); return; }
            id = (Session.Me + 1) * 100000 + ++counter;
            leader = Session.Me;
            Training = training;
            At = Step.Asking;
            foreach (byte rival in rivals)
            {
                Answers[rival] = Lobby.Answer.Waiting;
                Tell(rival, Word.Ask, w => w.Write((byte)training));
            }
        }

        public static void Cancel()
        {
            if (At != Step.Asking) return;
            Tell(Session.All, Word.Cancel, null);
            Reset();
        }

        public static void Accept()
        {
            if (!Invited || !Lobby.Ready()) return;
            Invited = false;
            At = Step.Accepted;
            deadline = Time.realtimeSinceStartup + 120f;
            Tell(leader, Word.Answer, w => w.Write(true));
        }

        public static void Decline()
        {
            if (!Invited) return;
            Invited = false;
            Tell(Asker, Word.Answer, w => w.Write(false));
        }

        /// <summary>We said yes, but go to a fight after all.</summary>
        public static void Withdraw()
        {
            if (At == Step.Asking) { Cancel(); return; }
            if (At != Step.Accepted && At != Step.Meeting) return;
            if (leader == Session.Me) Tell(Session.All, Word.Cancel, null);
            else Tell(leader, Word.Answer, w => w.Write(false));
            Reset();
        }

        /// <summary>Goes ahead with everybody who has said yes so far.</summary>
        public static void Meet()
        {
            if (At != Step.Asking) return;
            Enter(Session.Me);
            foreach (KeyValuePair<byte, Lobby.Answer> a in Answers)
                if (a.Value == Lobby.Answer.Joined) Enter(a.Key);
                else Tell(a.Key, Word.Cancel, null);
            if (Runners.Count < 2) { Off(Txt.T("Nikt nie chce się teraz ścigać", "Nobody wants to race now")); return; }
            TellRunners(Word.Meet);
            Gather();
        }

        private static void Enter(byte player)
        {
            PlayerInfo p = Session.Get(player);
            if (p != null) Runners[player] = new Runner { Name = Session.NameOf(player), Color = p.Color };
        }

        private static void Gather()
        {
            At = Step.Meeting;
            here = false;
            nextWalk = 0f;
            deadline = Time.realtimeSinceStartup + (leader == Session.Me ? 30f : 45f);
        }

        private static void Off(string why)
        {
            Reset();
            if (why != null) Overlay.Toast(why, false);
        }

        // ---------------------------------------------------------------- messages

        private static void Tell(byte to, Word word, Action<BinaryWriter> more)
        {
            Session.Send(Msg.Race, to, w => { w.Write((byte)word); w.Write(id); if (more != null) more(w); });
        }

        private static void TellRunners(Word word)
        {
            Tell(Session.All, word, w =>
            {
                w.Write((byte)Training);
                w.Write((byte)Runners.Count);
                foreach (byte runner in Runners.Keys) w.Write(runner);
            });
        }

        /// <summary>False when we are not in the race that the leader describes.</summary>
        private static bool ReadRunners(BinaryReader r)
        {
            Training = Mathf.Clamp(r.ReadByte(), 0, Records.Trainings.Length - 1);
            Runners.Clear();
            for (int n = r.ReadByte(); n > 0; n--) Enter(r.ReadByte());
            return Runners.ContainsKey(Session.Me);
        }

        public static void Handle(byte from, BinaryReader r)
        {
            Word word = (Word)r.ReadByte();
            int about = r.ReadInt32();
            if (word == Word.Ask)
            {
                byte training = r.ReadByte();
                if (training >= Records.Trainings.Length) return;
                if (Busy || Invited || !Game.CanBeInvited || Lobby.Gathering || Lobby.Invited != null)
                {
                    Session.Send(Msg.Race, from, w => { w.Write((byte)Word.Answer); w.Write(about); w.Write(false); });
                    return;
                }
                Reset();
                id = about;
                Asker = leader = from;
                Training = training;
                Invited = true;
                Overlay.Ping();
                return;
            }
            if (about != id) return;
            Runner runner;
            switch (word)
            {
                case Word.Answer:
                    bool yes = r.ReadBoolean();
                    if (At == Step.Asking && Answers.ContainsKey(from)) Answers[from] = yes ? Lobby.Answer.Joined : Lobby.Answer.Declined;
                    else if (At == Step.Meeting && leader == Session.Me && !yes) Runners.Remove(from);
                    break;
                case Word.Cancel:
                    if (from != leader) break;
                    if (Invited) Invited = false;
                    else if (At == Step.Accepted || At == Step.Meeting) Off(Txt.T("Wyścig odwołany", "The race is off"));
                    break;
                case Word.Meet:
                    if (from != leader || At != Step.Accepted) break;
                    if (ReadRunners(r)) Gather();
                    else Off(Txt.T("Wyścig odwołany", "The race is off"));
                    break;
                case Word.Here:
                    if (At == Step.Meeting && Runners.TryGetValue(from, out runner)) runner.Here = true;
                    break;
                case Word.Go:
                    if (from != leader || At != Step.Meeting) break;
                    if (ReadRunners(r)) Count();
                    else Off(Txt.T("Wyścig odwołany", "The race is off"));
                    break;
                case Word.Score:
                    if (At < Step.Counting || !Runners.TryGetValue(from, out runner)) break;
                    runner.Best = Mathf.Max(runner.Best, r.ReadInt32());
                    runner.Now = r.ReadInt32();
                    if (r.ReadBoolean()) runner.Done = true;
                    break;
            }
        }

        public static void OnPlayerGone(byte player)
        {
            Answers.Remove(player);
            if (Invited && Asker == player) Invited = false;
            if ((At == Step.Accepted || At == Step.Meeting) && leader == player) { Off(Txt.T("Wyścig odwołany", "The race is off")); return; }
            Runner runner;
            if (!Runners.TryGetValue(player, out runner)) return;
            if (At == Step.Meeting) Runners.Remove(player);
            else runner.Done = true; // What they reached so far counts.
        }

        // ---------------------------------------------------------------- the race

        public static void Update()
        {
            if (!Session.Active) return;
            float now = Time.realtimeSinceStartup;
            if (Invited && !Game.CanBeInvited) Decline();
            switch (At)
            {
                case Step.Asking:
                    if (!Game.InWorld) { Cancel(); break; }
                    foreach (Lobby.Answer a in Answers.Values) if (a == Lobby.Answer.Waiting) return;
                    Meet();
                    break;
                case Step.Accepted:
                    if (!Game.InWorld) Withdraw();
                    else if (now > deadline) Reset();
                    break;
                case Step.Meeting:
                    if (!Game.InWorld) Withdraw();
                    else WalkToCamp(now);
                    break;
                case Step.Counting:
                    if (now >= deadline) Begin();
                    break;
                case Step.Running:
                    Run(now);
                    break;
                case Step.Finishing:
                    bool all = true;
                    foreach (Runner r in Runners.Values) all &= r.Done;
                    if (!all && now < deadline) break;
                    At = Step.Over;
                    deadline = now + 25f;
                    Overlay.Ping();
                    break;
                case Step.Over:
                    if (now > deadline || Game.Scene != ScenesId.Training || MainTraining.Running) Reset();
                    break;
            }
        }

        private static void WalkToCamp(float now)
        {
            if (!here)
            {
                if (InCamp && (HeroMenu.Instance == null || !HeroMenu.Instance.isActiveAndEnabled))
                {
                    here = true;
                    if (MainTraining.UI.TopMenu.IsOpen) { MainTraining.TweenCamera(MainStats.None, 0.3f); MainTraining.UI.TopMenu.Close(); }
                    Runners[Session.Me].Here = true;
                    if (leader != Session.Me) Tell(leader, Word.Here, null);
                }
                else if (now >= nextWalk && !ScenesManager.Transitioning)
                {
                    nextWalk = now + 3f;
                    if (Game.Scene != ScenesId.Training) Game.Navigate(ScenesId.Training);
                    else if (HeroMenu.Instance != null && HeroMenu.Instance.isActiveAndEnabled) HeroMenu.Instance.Close();
                }
            }
            if (leader != Session.Me)
            {
                if (now > deadline) { Withdraw(); Overlay.Toast(Txt.T("Wyścig odwołany", "The race is off"), false); }
                return;
            }
            bool all = true;
            foreach (Runner r in Runners.Values) all &= r.Here;
            if (!all && now < deadline) return;
            foreach (KeyValuePair<byte, Runner> r in new Dictionary<byte, Runner>(Runners)) if (!r.Value.Here) Runners.Remove(r.Key);
            TellRunners(Word.Go); // Whoever is missing in it stays out.
            if (Runners.Count < 2 || !Runners.ContainsKey(Session.Me)) { Tell(Session.All, Word.Cancel, null); Off(Txt.T("Wyścig odwołany", "The race is off")); return; }
            Count();
        }

        private static void Count()
        {
            At = Step.Counting;
            deadline = Time.realtimeSinceStartup + CountDown;
            ends = 0f;
            sent = -1;
        }

        private static void Begin()
        {
            MainTraining camp = Whereabouts.Camp;
            ButtonTraining card = !InCamp || camp == null ? null : Array.Find(MainTraining.UI.ButtonsTraining, b => b.Stats == Records.Trainings[Training]);
            At = Step.Running;
            if (card == null) { Finish(); return; }
            camp.start(card);
        }

        private static void Run(float now)
        {
            MainTraining camp = Whereabouts.Camp;
            if (camp == null || !MainTraining.Running || MainTraining.Current != Records.Trainings[Training]) { Finish(); return; }
            TrainingManager training = camp.managers[MainTraining.Current];
            if (ends == 0f)
            {
                if (!training.enabled) return; // The first time the game explains the training before it begins.
                ends = now + Length;
            }
            Runner me = Runners[Session.Me];
            me.Now = training.Combo;
            me.Best = Mathf.Max(me.Best, me.Now);
            if (now >= ends) { camp.stop(); Finish(); return; }
            if (now < nextScore || sent == me.Now) return;
            nextScore = now + 0.3f;
            sent = me.Now;
            SendScore(me);
        }

        private static void SendScore(Runner me)
        {
            Tell(Session.All, Word.Score, w => { w.Write(me.Best); w.Write(me.Now); w.Write(me.Done); });
        }

        private static void Finish()
        {
            Runner me = Runners[Session.Me];
            me.Done = true;
            SendScore(me);
            At = Step.Finishing;
            deadline = Time.realtimeSinceStartup + Length + 30f; // Somebody may still have been reading how the training works.
        }

        /// <summary>The runners from the best to the worst.</summary>
        public static List<Runner> Places()
        {
            List<Runner> list = new List<Runner>(Runners.Values);
            list.Sort((a, b) => b.Best.CompareTo(a.Best));
            return list;
        }

        /// <summary>The name of the winner, or null when it is a draw.</summary>
        public static string Winner
        {
            get
            {
                List<Runner> places = Places();
                return places.Count > 1 && places[0].Best == places[1].Best ? null : places[0].Name;
            }
        }
    }
}
