using System.Collections.Generic;
using System.IO;
using Combat;
using Map;
using SGlibrary;
using UnityEngine;
using resources;

namespace NeverseenCoop
{
    /// <summary>Gathers players before a fight: whoever picks a stage invites the others, who may join or keep doing their own thing.</summary>
    public static class Lobby
    {
        public enum Answer { Waiting, Joined, Declined }
        /// <summary>A stage together, a duel, or the way back into a fight that is still running. Since 4 features also a team boss and a duel of two teams.</summary>
        public enum Kind : byte { Stage, Duel, Back, Boss, Teams }

        public class Invitation
        {
            public byte Leader;
            public int Id;
            public string Title;
            public string Location;
            public int Level;
            public Kind Kind;
            /// <summary>See the classes Danger and Twists.</summary>
            public int Danger, Twists;
        }

        private static bool passing;
        private static float nextTry;
        private static int counter;
        private static string location;
        private static int danger, twists, toldDanger;
        private static Kind kind;
        private static NpcId boss;
        private static int bossLevel;
        private static byte partner;

        /// <summary>How dangerous our next fight will be. The choice stays until the session ends.</summary>
        public static int Danger { get { return CanChooseDanger ? danger : 0; } }

        /// <summary>Not in a duel, and not while somebody with an older version may come along: they would see weaker enemies than we do.</summary>
        public static bool CanChooseDanger { get { return !Challenging && AllKnow(3); } }

        /// <summary>The chosen ones of the enum Twist, which came with 4 features.</summary>
        public static int Twists { get { return CanChooseTwists ? twists : 0; } }
        public static bool CanChooseTwists { get { return !Challenging && AllKnow(4); } }

        private static bool AllKnow(int version)
        {
            foreach (KeyValuePair<byte, Answer> a in Answers)
            {
                PlayerInfo p = Session.Get(a.Key);
                if (a.Value != Answer.Declined && p != null && !p.Knows(version)) return false;
            }
            return true;
        }

        public static void Turn(int twist) { twists ^= 1 << twist; }

        public static void ChooseDanger(int level)
        {
            danger = Mathf.Clamp(level, 0, NeverseenCoop.Danger.Count - 1);
        }

        /// <summary>Also when it changes by itself, because the only one with an older version stays away.</summary>
        private static void TellDanger()
        {
            int level = Danger, chosen = Twists, all = level + chosen * 256;
            if (all == toldDanger) return;
            toldDanger = all;
            Session.Send(Msg.Level, Session.All, w => { w.Write(Id); w.Write((byte)level); w.Write((byte)chosen); });
        }

        public static void HandleLevel(byte from, BinaryReader r)
        {
            int about = r.ReadInt32(), level = Mathf.Clamp(r.ReadByte(), 0, NeverseenCoop.Danger.Count - 1);
            if (Invited == null || Invited.Id != about || Invited.Leader != from) return;
            Invited.Danger = level;
            Invited.Twists = Session.HasMore(r) ? r.ReadByte() & NeverseenCoop.Twists.All : 0;
        }

        /// <summary>We picked a stage and are waiting for the others.</summary>
        public static bool Gathering { get; private set; }
        public static int Id { get; private set; }
        public static string Title { get; private set; }
        /// <summary>We are waiting for an answer to a challenge, not for a party.</summary>
        public static bool Challenging { get { return kind == Kind.Duel || kind == Kind.Teams; } }
        public static Kind What { get { return kind; } }
        public static readonly SortedDictionary<byte, Answer> Answers = new SortedDictionary<byte, Answer>();

        /// <summary>Somebody invites us.</summary>
        public static Invitation Invited { get; private set; }
        public static bool Accepted { get; private set; }

        public static void Reset()
        {
            Gathering = false;
            Answers.Clear();
            Invited = null;
            Accepted = false;
            danger = twists = 0;
        }

        /// <summary>Changes the scene without asking the others again.</summary>
        public static void Navigate(ScenesId scene)
        {
            passing = true;
            try { Game.Navigate(scene); }
            finally { passing = false; }
        }

        /// <summary>Called whenever the game wants to change the scene. Returns false when the fight has to wait for the lobby.</summary>
        public static bool AllowNavigation(ScenesId scene)
        {
            if (passing || scene != ScenesId.Combat || !Session.Active || ScenesManager.Transitioning || !Game.InWorld) return true;
            if (Gathering) return false;
            Race.Withdraw();
            // Picking the very stage we are invited to (both press "Retry" after a defeat) means joining, not a second party.
            if (Invited != null && Invited.Kind == Kind.Stage && Invited.Location == Game.Save.stagesState.Location) { Accept(); return false; }
            List<byte> free = new List<byte>();
            string busy = null;
            foreach (PlayerInfo p in Session.Players.Values)
            {
                if (p.Id == Session.Me || !p.HasHero) continue;
                if (p.CanJoin) free.Add(p.Id);
                else busy = p.Name;
            }
            if (free.Count == 0)
            {
                if (busy != null) Overlay.Toast(busy + Txt.T(" jest zajęty, walczysz bez niego", " is busy, you fight alone"), false);
                return true;
            }
            StagesState stages = Game.Save.stagesState;
            location = stages.Location;
            int level;
            if (location == "Town")
            {
                Title = Loc.Get("Interface/PopUp/Endless/Stage") + " " + (Game.Save.endlessState.StageIndex + 1);
                level = 0;
            }
            else
            {
                Title = stages.stagesData.Get(location).TitleLocalized;
                level = stages.GetEnemyLevel(location);
            }
            kind = Kind.Stage;
            Invite(free, level);
            return false;
        }

        private static int NewId() { return (Session.Me + 1) * 100000 + ++counter; }

        private static void Invite(List<byte> players, int level)
        {
            Id = NewId();
            Answers.Clear();
            foreach (byte id in players) Answers[id] = Answer.Waiting;
            Gathering = true;
            foreach (byte id in players)
                Session.Send(Msg.Invite, id, w =>
                {
                    w.Write(Id); w.Write(Title); w.Write(location); w.Write(level); w.Write((byte)kind);
                });
            toldDanger = 0;
            TellDanger();
            Decline(); // After our own invitation, so that the other side still counts as gathering when it arrives.
        }

        /// <summary>Asks one player for a duel.</summary>
        public static void Challenge(byte rival)
        {
            PlayerInfo p = Session.Get(rival);
            if (p == null || Gathering || Battle.Next != null || !Ready()) return;
            if (!p.HasHero || !p.CanJoin) { Overlay.Toast(p.Name + Txt.T(" jest teraz zajęty", " is busy right now"), false); return; }
            kind = Kind.Duel;
            location = Duels.PickArena();
            Title = Txt.T("Pojedynek", "Duel");
            Invite(new List<byte> { rival }, 0);
        }

        /// <summary>All four players, and everybody knows what a duel of teams is.</summary>
        public static bool CanTeamUp
        {
            get
            {
                if (Session.Players.Count != 4) return false;
                foreach (PlayerInfo p in Session.Players.Values) if (p.Id != Session.Me && !(p.HasHero && p.CanJoin && p.Knows(4))) return false;
                return true;
            }
        }

        /// <summary>We and a friend against the other two.</summary>
        public static void ChallengeTeams(byte with)
        {
            if (Gathering || Battle.Next != null || !CanTeamUp || !Ready()) return;
            List<byte> others = new List<byte>(Session.Players.Keys);
            others.Remove(Session.Me);
            kind = Kind.Teams;
            partner = with;
            location = Duels.PickArena();
            string against = "";
            foreach (byte id in others) if (id != with) against += (against.Length > 0 ? " + " : "") + Session.NameOf(id);
            Title = Session.NameOf(Session.Me) + " + " + Session.NameOf(with) + "  vs  " + against;
            Invite(others, 0);
        }

        /// <summary>A duel that was agreed on before, so nobody is asked again. False when we are busy.</summary>
        public static bool StartDuel(byte rival)
        {
            PlayerInfo p = Session.Get(rival);
            if (p == null || !p.HasHero || Gathering || Battle.Next != null || !Free) return false;
            Decline();
            BattleSetup setup = new BattleSetup { Id = NewId(), Leader = Session.Me, Location = Duels.PickArena(), Duel = true };
            setup.Party.Add(Session.Me);
            setup.Party.Add(rival);
            Begin(setup);
            return true;
        }

        /// <summary>Like Ready, but without telling anybody what stands in the way.</summary>
        public static bool Free
        {
            get
            {
                return Game.CanJoinFight && !Race.Busy && !(Battle.On && Battle.Current.Over && !Battle.Current.Manager.ui.ButtonBack.Visible);
            }
        }

        /// <summary>Asks everybody who can come to fight the team boss.</summary>
        public static void Hunt(NpcId what)
        {
            if (Gathering || Battle.Next != null || !Ready()) return;
            List<byte> free = new List<byte>();
            foreach (PlayerInfo p in Session.Players.Values) if (p.Id != Session.Me && p.HasHero && p.CanJoin && p.Knows(4)) free.Add(p.Id);
            if (free.Count == 0) { Overlay.Toast(Txt.T("Nikt nie może teraz iść z Tobą na bossa", "Nobody can come with you to the boss right now"), false); return; }
            kind = Kind.Boss;
            boss = what;
            bossLevel = TeamBoss.Level;
            location = TeamBoss.PlaceFor(what);
            Title = ((int)what).ToString(); // The others read the name in their own language.
            Invite(free, bossLevel);
            Title = TeamBoss.NameOf(what);
        }

        /// <summary>We are still in our own copy of the very fight that this invitation leads back to.</summary>
        private static bool FromLostFight(Invitation i)
        {
            return i.Kind == Kind.Back && Battle.On && !Battle.Current.Over && Battle.Current.LostId == i.Id;
        }

        /// <summary>Nothing would get lost if we went into a fight now. Says what stands in the way.</summary>
        public static bool Ready()
        {
            if (Battle.On && Battle.Current.Over && !Battle.Current.LootTaken())
                Overlay.Toast(Txt.T("Najpierw otwórz skrzynię i zbierz łupy", "Open the chest and collect the loot first"), false);
            else if (Training.MainTraining.Running || Training.TrainingResult.Running)
                Overlay.Toast(Txt.T("Najpierw skończ trening", "Finish your training first"), false);
            else if (!Game.CanJoinFight)
                Overlay.Toast(Txt.T("Najpierw dokończ rozmowę albo zamknij okno", "Finish the conversation or close the window first"), false);
            else return true;
            return false;
        }

        public static void Cancel()
        {
            if (!Gathering) return;
            Gathering = false;
            Session.Send(Msg.InviteCancel, Session.All, w => w.Write(Id));
        }

        /// <summary>Starts the fight with everyone who has joined so far.</summary>
        public static void StartFight()
        {
            if (!Gathering) return;
            Gathering = false;
            BattleSetup setup = new BattleSetup
            {
                Id = Id, Leader = Session.Me, Location = location, EndlessIndex = Game.Save.endlessState.StageIndex,
                HpPerPlayer = Rules.Health, PowerPerPlayer = Rules.Power, Duel = Challenging, Danger = Danger, Twists = Twists
            };
            if (kind == Kind.Teams)
            {
                foreach (Answer a in Answers.Values)
                {
                    if (a == Answer.Joined) continue;
                    Session.Send(Msg.InviteCancel, Session.All, w => w.Write(Id));
                    Overlay.Toast(Txt.T("Nic z tego, do 2 na 2 potrzeba wszystkich czterech graczy", "No luck, two against two needs all four players"), false);
                    return;
                }
                setup.Teams = 2;
                setup.Party.Add(Session.Me);
                setup.Party.Add(partner);
                foreach (byte id in Answers.Keys) if (id != partner) setup.Party.Add(id);
                Begin(setup);
                return;
            }
            if (kind == Kind.Boss) { setup.Mode = Mode.Boss; setup.Boss = boss; setup.BossLevel = bossLevel; }
            setup.Party.Add(Session.Me);
            foreach (KeyValuePair<byte, Answer> a in Answers) if (a.Value == Answer.Joined) setup.Party.Add(a.Key);
            if (setup.Party.Count == 1)
            {
                Session.Send(Msg.InviteCancel, Session.All, w => w.Write(Id));
                if (Challenging) { Overlay.Toast(Txt.T("Pojedynek odrzucony", "The duel was declined"), false); return; }
                if (kind == Kind.Boss) { Overlay.Toast(Txt.T("Nikt nie idzie, a sam na bossa nie dasz rady", "Nobody is coming, and the boss is too much for one"), false); return; }
                Game.Save.stagesState.Location = location;
                Navigate(ScenesId.Combat);
                return;
            }
            NpcId pet = Game.Save.petState.Equipped;
            if (pet != NpcId.None && !Challenging)
            {
                XpPet xp = Game.Resolve<XpPet>();
                setup.Pet = pet;
                setup.PetLevel = xp.Level;
                setup.PetHp = NpcHelper.HealthPet(NpcFighterData.Get(pet), xp.Level);
            }
            Begin(setup);
        }

        private static void Begin(BattleSetup setup)
        {
            Session.PushStatusNow();
            Session.Send(Msg.Start, Session.All, setup.Write);
            Battle.Begin(setup);
        }

        public static void Accept()
        {
            if (Invited == null || Accepted) return;
            if (FromLostFight(Invited) ? !Game.NothingOpen : !Ready()) return;
            Accepted = true;
            Session.PushStatusNow();
            Session.Send(Msg.Join, Invited.Leader, w => w.Write(Invited.Id));
        }

        public static void Decline()
        {
            if (Invited == null) return;
            Session.Send(Msg.Decline, Invited.Leader, w => w.Write(Invited.Id));
            Invited = null;
            Accepted = false;
        }

        public static void OnPlayerGone(byte id)
        {
            Answers.Remove(id);
            if (Invited != null && Invited.Leader == id) { Invited = null; Accepted = false; }
        }

        public static void Update()
        {
            if (Gathering)
            {
                if (!Game.InWorld) { Cancel(); return; }
                bool waiting = false;
                foreach (Answer a in Answers.Values) if (a == Answer.Waiting) waiting = true;
                if (kind == Kind.Teams) foreach (Answer a in Answers.Values) if (a == Answer.Declined) { StartFight(); return; } // Which then says why not.
                TellDanger();
                if (!waiting) StartFight();
            }
            if (Invited != null && !Accepted && Plugin.AutoAccept && (Invited.Kind == Kind.Stage || Invited.Kind == Kind.Boss) && Time.realtimeSinceStartup >= nextTry && Game.CanJoinFight)
            {
                nextTry = Time.realtimeSinceStartup + 1f; // While we are busy with something small, it just waits.
                Accept();
            }
            // Somebody who wandered into a shop dialog can still answer, but leaving for the title screen or a fight of their own ends it.
            if (Invited == null || Game.CanBeInvited || FromLostFight(Invited)) return;
            if (Invited.Kind != Kind.Back) { Decline(); return; }
            Invited = null; // Not a no: the way back is offered again when we are free.
            Accepted = false;
        }

        public static void Handle(Msg type, byte from, BinaryReader r)
        {
            switch (type)
            {
                case Msg.Invite:
                    Invitation invitation = new Invitation { Leader = from, Id = r.ReadInt32(), Title = r.ReadString(), Location = r.ReadString(), Level = r.ReadInt32(), Kind = (Kind)r.ReadByte() };
                    Answer answer;
                    // Two players picked a stage at the same moment: the one with the lower number leads, the other one follows.
                    bool crossed = Gathering && Answers.TryGetValue(from, out answer) && answer == Answer.Waiting;
                    bool lead = Gathering && (!crossed || Session.Me < from);
                    bool haveBetter = Invited != null && Invited.Id != invitation.Id && (Accepted || (Invited.Location == invitation.Location && Invited.Leader < from));
                    if (!Game.CanBeInvited && !FromLostFight(invitation) || Battle.Next != null || lead || haveBetter)
                    {
                        if (invitation.Kind == Kind.Back && !haveBetter) break;
                        Session.Send(Msg.Decline, from, w => w.Write(invitation.Id));
                        break;
                    }
                    // The leader may play in another language. Endless stages have no name of their own, so their text stays.
                    var stagesHere = Game.Save.stagesState.stagesData.Data;
                    int which;
                    if (invitation.Kind == Kind.Duel) invitation.Title = Txt.T("Pojedynek", "Duel");
                    else if (invitation.Kind == Kind.Boss) invitation.Title = int.TryParse(invitation.Title, out which) ? TeamBoss.NameOf((NpcId)which) : "";
                    else if (invitation.Location != "Town" && stagesHere != null && stagesHere.ContainsKey(invitation.Location))
                        invitation.Title = stagesHere[invitation.Location].TitleLocalized;
                    bool sameStage = crossed && kind == invitation.Kind && (kind != Kind.Stage || location == invitation.Location);
                    Cancel();
                    Decline();
                    Invited = invitation;
                    if (sameStage) Accept();
                    else Overlay.Ping();
                    break;
                case Msg.InviteCancel:
                    int cancelled = r.ReadInt32();
                    if (Invited != null && Invited.Id == cancelled) { Invited = null; Accepted = false; }
                    break;
                case Msg.Join:
                case Msg.Decline:
                    int about = r.ReadInt32();
                    if (about == Id && Gathering && Answers.ContainsKey(from)) Answers[from] = type == Msg.Join ? Answer.Joined : Answer.Declined;
                    else if (Battle.Current != null && Battle.Current.Setup.Id == about) Battle.Current.AnswerReturn(from, type == Msg.Join);
                    break;
                case Msg.Return:
                    BattleSetup back = BattleSetup.Read(r);
                    if (Invited == null || Invited.Id != back.Id) break;
                    Invited = null;
                    Accepted = false;
                    Cancel();
                    Battle.Begin(back);
                    break;
                case Msg.Start:
                    BattleSetup setup = BattleSetup.Read(r);
                    bool mine = Invited != null && Invited.Id == setup.Id;
                    if (mine) { Invited = null; Accepted = false; }
                    if (setup.Party.Contains(Session.Me))
                    {
                        Cancel();
                        Battle.Begin(setup);
                    }
                    break;
            }
        }
    }
}
