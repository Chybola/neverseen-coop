using System;
using System.Collections.Generic;
using System.IO;
using Home;
using Map;
using Merc;
using SGlibrary;
using Town;
using Training;
using UnityEngine;
using resources;

namespace NeverseenCoop
{
    /// <summary>The shared part of the save: everything about the island, nothing about the hero.</summary>
    public class World
    {
        public readonly HashSet<string> Home = new HashSet<string>();
        public readonly HashSet<string> Town = new HashSet<string>();
        public readonly HashSet<string> Trainings = new HashSet<string>();
        public readonly HashSet<string> Mercs = new HashSet<string>();
        public readonly Dictionary<string, int> Stages = new Dictionary<string, int>();
        public int Camp;
        public int Endless;
        public float MuseumShare;

        public bool IsEmpty
        {
            get { return Home.Count + Town.Count + Trainings.Count + Mercs.Count + Stages.Count == 0 && Camp == 0 && Endless == 0 && MuseumShare == 0f; }
        }

        public static World Capture()
        {
            World w = new World();
            AddTrue(w.Home, Game.Save.homeState.State);
            AddTrue(w.Town, Game.Save.townState.State);
            AddTrue(w.Trainings, Game.Save.trainingState.Unlocked);
            foreach (KeyValuePair<string, MercStateStru> merc in Game.Save.mercState.State) if (merc.Value.Unlocked) w.Mercs.Add(merc.Key);
            foreach (KeyValuePair<string, StageStateStru> stage in Game.Save.stagesState.State)
                if (stage.Value.State != StageState.Locked) w.Stages[stage.Key] = (int)stage.Value.State;
            w.Camp = Game.Save.trainingState.CampLevel;
            w.Endless = Game.Save.endlessState.StageIndex;
            w.MuseumShare = Game.Save.museumStash.SharePercent;
            return w;
        }

        /// <summary>The save has something that this copy lacks. Asked all the time, so it creates nothing.</summary>
        public bool IsBehind()
        {
            if (Lacks(Home, Game.Save.homeState.State) || Lacks(Town, Game.Save.townState.State) || Lacks(Trainings, Game.Save.trainingState.Unlocked)) return true;
            foreach (KeyValuePair<string, MercStateStru> merc in Game.Save.mercState.State) if (merc.Value.Unlocked && !Mercs.Contains(merc.Key)) return true;
            foreach (KeyValuePair<string, StageStateStru> stage in Game.Save.stagesState.State)
            {
                int before;
                if (stage.Value.State != StageState.Locked && (!Stages.TryGetValue(stage.Key, out before) || before < (int)stage.Value.State)) return true;
            }
            return Game.Save.trainingState.CampLevel > Camp || Game.Save.endlessState.StageIndex > Endless || Game.Save.museumStash.SharePercent > MuseumShare;
        }

        private static bool Lacks(HashSet<string> set, Dictionary<string, bool> source)
        {
            foreach (KeyValuePair<string, bool> entry in source) if (entry.Value && !set.Contains(entry.Key)) return true;
            return false;
        }

        private static void AddTrue(HashSet<string> set, Dictionary<string, bool> source)
        {
            foreach (KeyValuePair<string, bool> entry in source) if (entry.Value) set.Add(entry.Key);
        }

        /// <summary>What this world has that the older one lacked. Progress only ever grows.</summary>
        public World Since(World old)
        {
            World d = new World();
            foreach (string s in Home) if (!old.Home.Contains(s)) d.Home.Add(s);
            foreach (string s in Town) if (!old.Town.Contains(s)) d.Town.Add(s);
            foreach (string s in Trainings) if (!old.Trainings.Contains(s)) d.Trainings.Add(s);
            foreach (string s in Mercs) if (!old.Mercs.Contains(s)) d.Mercs.Add(s);
            foreach (KeyValuePair<string, int> s in Stages)
            {
                int before;
                if (!old.Stages.TryGetValue(s.Key, out before) || before < s.Value) d.Stages[s.Key] = s.Value;
            }
            if (Camp > old.Camp) d.Camp = Camp;
            if (Endless > old.Endless) d.Endless = Endless;
            if (MuseumShare > old.MuseumShare) d.MuseumShare = MuseumShare;
            return d;
        }

        /// <summary>Takes in what another world has on top of this one.</summary>
        public void Add(World more)
        {
            Home.UnionWith(more.Home);
            Town.UnionWith(more.Town);
            Trainings.UnionWith(more.Trainings);
            Mercs.UnionWith(more.Mercs);
            foreach (KeyValuePair<string, int> s in more.Stages)
            {
                int now;
                if (!Stages.TryGetValue(s.Key, out now) || now < s.Value) Stages[s.Key] = s.Value;
            }
            Camp = Math.Max(Camp, more.Camp);
            Endless = Math.Max(Endless, more.Endless);
            MuseumShare = Math.Max(MuseumShare, more.MuseumShare);
        }

        /// <summary>The things in here that cost money.</summary>
        public List<string> Purchases()
        {
            List<string> bought = new List<string>();
            foreach (string s in Home) bought.Add("home " + s);
            foreach (string s in Trainings) bought.Add("training " + s);
            if (Camp > 0) bought.Add("camp " + Camp);
            if (MuseumShare > 0f) bought.Add("museum " + MuseumShare);
            return bought;
        }

        public void Write(BinaryWriter w)
        {
            WriteSet(w, Home);
            WriteSet(w, Town);
            WriteSet(w, Trainings);
            WriteSet(w, Mercs);
            w.Write(Stages.Count);
            foreach (KeyValuePair<string, int> s in Stages) { w.Write(s.Key); w.Write((byte)s.Value); }
            w.Write(Camp);
            w.Write(Endless);
            w.Write(MuseumShare);
        }

        public static World Read(BinaryReader r)
        {
            World w = new World();
            ReadSet(r, w.Home);
            ReadSet(r, w.Town);
            ReadSet(r, w.Trainings);
            ReadSet(r, w.Mercs);
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) { string id = r.ReadString(); w.Stages[id] = r.ReadByte(); }
            w.Camp = r.ReadInt32();
            w.Endless = r.ReadInt32();
            w.MuseumShare = r.ReadSingle();
            return w;
        }

        private static void WriteSet(BinaryWriter w, HashSet<string> set)
        {
            w.Write(set.Count);
            foreach (string s in set) w.Write(s);
        }

        private static void ReadSet(BinaryReader r, HashSet<string> set)
        {
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) set.Add(r.ReadString());
        }
    }

    /// <summary>
    /// Keeps one island and one purse between all players. The host's save is the truth: a guest takes it over on arrival,
    /// afterwards everybody sends only what they added. Money travels as differences, so nobody overwrites anybody's purchase.
    /// </summary>
    public static class WorldSync
    {
        private struct Pending { public int Seq; public float Delta; }
        private struct Receipt { public float Price; public float Until; }

        /// <summary>How things stood when our connection broke.</summary>
        private class Break { public int Island, Seq; public float Money; public List<Pending> Unsent; }

        private const float SaveEvery = 15f;

        private static World known;
        private static float nextTick, nextRequest;
        private static bool moneyDirty;
        private static double sharedMoney;
        private static int moneySeq;
        private static readonly List<Pending> pendingMoney = new List<Pending>();
        private static readonly Dictionary<byte, int> ackedSeq = new Dictionary<byte, int>();
        private static World arrivedWorld;
        private static double arrivedMoney;
        /// <summary>Tells the islands of different hosts and save slots apart. 0 when the host has version 2.0.</summary>
        private static int island;
        private static int arrivedSeq;
        private static Break kept;
        /// <summary>The last payment that came in from each guest who may still be back, by their key.</summary>
        private static readonly Dictionary<int, int> remembered = new Dictionary<int, int>();
        /// <summary>Our island and gold when we came in. What we earn before the host is there gets added to the shared island.</summary>
        private static World before;
        private static float moneyBefore;
        private static float spent;
        private static readonly Dictionary<string, Receipt> receipts = new Dictionary<string, Receipt>();
        private static int hostSlot = -1;
        private static World missedWorld = new World();
        private static float missedMoney;
        private static bool unsaved, leaving;
        private static float nextSave;

        /// <summary>This player's island is connected to the shared one.</summary>
        public static bool Synced { get; private set; }

        public static void Reset()
        {
            known = null;
            Synced = false;
            arrivedWorld = null;
            before = null;
            pendingMoney.Clear();
            ackedSeq.Clear();
            moneyDirty = false;
            moneySeq = 0;
            receipts.Clear();
            hostSlot = -1;
            missedWorld = new World();
            missedMoney = 0f;
            leaving = false;
            island = 0;
            remembered.Clear();
        }

        /// <summary>A guest whose connection broke notes what the host may not have heard of. A later break before we were back changes nothing.</summary>
        public static void Keep()
        {
            if (!Synced || island == 0) return;
            kept = new Break { Island = island, Seq = moneySeq, Money = Game.Save.money.Value, Unsent = new List<Pending>(pendingMoney) };
        }

        public static void Forget() { kept = null; }

        /// <summary>The next player with this number starts counting from the beginning, unless it is the same one again.</summary>
        public static void OnPlayerGone(byte id)
        {
            int seq, key = Session.KeyOf(id);
            if (key != 0 && ackedSeq.TryGetValue(id, out seq)) remembered[key] = seq;
            ackedSeq.Remove(id);
        }

        public static void OnPlayerBack(byte id, int key)
        {
            int seq;
            if (remembered.TryGetValue(key, out seq)) ackedSeq[id] = seq;
        }

        /// <summary>The game was just saved and goes to the title screen, so what arrives from now on would be lost here.</summary>
        public static void Leave()
        {
            leaving = Session.Active || Session.Reconnecting;
            Synced = false;
        }

        /// <summary>The credits roll in the middle of the game, so the island stays connected behind them.</summary>
        private static bool OnIsland
        {
            get { return !leaving && (Game.InWorld || (Synced && Game.Scene == ScenesId.Credits)); }
        }

        public static void Update()
        {
            if (Game.Scene == ScenesId.MainTitle) { leaving = false; kept = null; }
            if (!Session.Active) return;
            if (!OnIsland)
            {
                Synced = false;
                arrivedWorld = null;
                before = null;
                pendingMoney.Clear();
                nextRequest = 0f;
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (!Synced)
            {
                if (Session.IsHost)
                {
                    TakeMissed();
                    CatchUpStory();
                    known = World.Capture();
                    Synced = true;
                    SendFull(Session.All);
                    return;
                }
                if (before == null) { before = World.Capture(); moneyBefore = Game.Save.money.Value; }
                if (arrivedWorld != null) TakeOver();
                else if (now >= nextRequest)
                {
                    nextRequest = now + 3f;
                    PlayerInfo host = Session.Get(Session.HostId);
                    if (host == null || !host.HasHero)
                        Overlay.Toast(Txt.T("Hosta nie ma jeszcze na wyspie. Połączymy się, gdy tu dotrze.",
                            "The host is not on the island yet. You will be connected when they arrive."), false);
                    Session.Send(Msg.WorldRequest, Session.HostId, null);
                }
                return;
            }
            if (moneyDirty && Session.IsHost)
            {
                moneyDirty = false;
                SendMoney();
            }
            if (now < nextTick && spent == 0f) return;
            nextTick = now + 0.3f;
            SendAdded();
            // Friends change this save too, and the hero alone would not be saved before the next visit in town.
            if (!unsaved || now < nextSave || Game.Scene == ScenesId.Combat || ScenesManager.Transitioning) return;
            nextSave = now + SaveEvery;
            unsaved = false;
            Game.Save.Save();
        }

        private static void SendAdded()
        {
            if (!known.IsBehind()) { spent = 0f; return; }
            World current = World.Capture();
            World added = current.Since(known);
            known = current;
            if (!added.IsEmpty) Session.Send(Msg.WorldDelta, Session.All, added.Write);
            if (spent == 0f) return;
            List<string> bought = added.Purchases();
            if (bought.Count == 1) receipts[bought[0]] = new Receipt { Price = spent, Until = Time.realtimeSinceStartup + 10f };
            spent = 0f;
        }

        /// <summary>Two players bought the same thing at the same moment: the one with the higher number gets the money back.</summary>
        private static void RefundDoubles(byte from, World theirs)
        {
            if (from > Session.Me) return;
            foreach (string thing in theirs.Purchases())
            {
                Receipt receipt;
                if (!receipts.TryGetValue(thing, out receipt)) continue;
                receipts.Remove(thing);
                if (receipt.Until < Time.realtimeSinceStartup) continue;
                Game.Save.money.Increase(receipt.Price);
                Overlay.Toast(Session.NameOf(from) + Txt.T(" kupuje to samo, złoto wraca", " bought the same thing, gold returned"), false);
            }
        }

        /// <summary>What the guests did while the host was on the title screen. Only counts when the host comes back to the same island.</summary>
        private static void TakeMissed()
        {
            if (hostSlot == SaveSystem.CurrentSlot)
            {
                SetMoney(Game.Save.money.Value + missedMoney);
                if (!missedWorld.IsEmpty) Apply(missedWorld, false);
            }
            hostSlot = SaveSystem.CurrentSlot;
            missedWorld = new World();
            missedMoney = 0f;
        }

        public static void Handle(Msg type, byte from, BinaryReader r)
        {
            switch (type)
            {
                case Msg.WorldRequest:
                    if (Session.IsHost && Synced) SendFull(from);
                    break;
                case Msg.WorldFull:
                    if (!OnIsland) break; // Would be outdated by the time we get there; we ask for it then.
                    arrivedWorld = World.Read(r);
                    arrivedMoney = r.ReadDouble();
                    arrivedSeq = r.ReadInt32();
                    island = Session.HasMore(r) ? r.ReadInt32() : 0;
                    pendingMoney.RemoveAll(p => p.Seq <= arrivedSeq);
                    if (Synced) TakeOver();
                    break;
                case Msg.WorldDelta:
                    World theirs = World.Read(r);
                    if (!Synced) { if (Session.IsHost) missedWorld.Add(theirs); break; }
                    SendAdded(); // Our own news first, otherwise it would be mistaken for theirs.
                    RefundDoubles(from, theirs);
                    if (theirs.Since(known).IsEmpty) break; // After a fight together everybody reports the same.
                    Apply(theirs, false);
                    unsaved = true;
                    Overlay.Toast(Session.NameOf(from) + Txt.T(" ulepsza wyspę", " improved the island"), false);
                    break;
                case Msg.MoneyDelta:
                    if (!Session.IsHost) break;
                    int number = r.ReadInt32();
                    float delta = r.ReadSingle();
                    ackedSeq[from] = number;
                    if (!Synced) { missedMoney += delta; break; }
                    unsaved = true;
                    SetMoney(Game.Save.money.Value + delta);
                    moneyDirty = true;
                    break;
                case Msg.MoneyTotal:
                    double total = r.ReadDouble();
                    int count = r.ReadByte();
                    int acked = 0;
                    for (int i = 0; i < count; i++) { byte who = r.ReadByte(); int s = r.ReadInt32(); if (who == Session.Me) acked = s; }
                    if (!Synced) break;
                    sharedMoney = total;
                    pendingMoney.RemoveAll(p => p.Seq <= acked);
                    ShowSharedMoney();
                    break;
            }
        }

        /// <summary>Called for every coin the local player earns or spends.</summary>
        public static void OnMoney(float delta)
        {
            if (!Session.Active || !Synced) return;
            if (delta < 0f) { spent -= delta; unsaved = true; }
            if (Session.IsHost) { moneyDirty = true; return; }
            moneySeq++;
            pendingMoney.Add(new Pending { Seq = moneySeq, Delta = delta });
            int seq = moneySeq;
            Session.Send(Msg.MoneyDelta, Session.HostId, w => { w.Write(seq); w.Write(delta); });
        }

        private static void SendFull(byte to)
        {
            World world = World.Capture();
            foreach (byte id in Session.Players.Keys)
            {
                if (id == Session.Me || (to != Session.All && to != id)) continue;
                int seq;
                ackedSeq.TryGetValue(id, out seq);
                Session.Send(Msg.WorldFull, id, w => { world.Write(w); w.Write((double)Game.Save.money.Value); w.Write(seq); w.Write(Session.Number ^ (SaveSystem.CurrentSlot << 28)); });
            }
        }

        private static void SendMoney()
        {
            Session.Send(Msg.MoneyTotal, Session.All, w =>
            {
                w.Write((double)Game.Save.money.Value);
                w.Write((byte)ackedSeq.Count);
                foreach (KeyValuePair<byte, int> a in ackedSeq) { w.Write(a.Key); w.Write(a.Value); }
            });
        }

        private static void TakeOver()
        {
            if (!Synced) SaveProfile.BackupCurrentSlot();
            World earned = before == null ? new World() : World.Capture().Since(before);
            float gained = before == null ? 0f : Game.Save.money.Value - moneyBefore;
            if (!Synced && kept != null && kept.Island == island)
            {
                // Back on the same island. Whatever it lacks we did since the break or could not tell in time, and the same goes for the gold.
                earned = World.Capture();
                gained = Game.Save.money.Value - kept.Money;
                foreach (Pending p in kept.Unsent) if (p.Seq > arrivedSeq) gained += p.Delta;
                moneySeq = kept.Seq;
            }
            kept = null;
            gained = Mathf.Max(gained, -(float)arrivedMoney);
            before = null;
            Apply(arrivedWorld, true);
            sharedMoney = arrivedMoney;
            arrivedWorld = null;
            ShowSharedMoney();
            known = World.Capture();
            if (!Synced) Overlay.Toast(Txt.T("Jesteś na wspólnej wyspie", "You are on the shared island"), false);
            Synced = true;
            if (gained != 0f) { SetMoney(Game.Save.money.Value + gained); OnMoney(gained); }
            if (earned.IsEmpty) return;
            World shared = known;
            Apply(earned, false);
            known = shared; // So that the next look sends it to the others.
        }

        private static void ShowSharedMoney()
        {
            double value = sharedMoney;
            foreach (Pending p in pendingMoney) value += p.Delta;
            SetMoney((float)value);
        }

        private static void SetMoney(float value)
        {
            Money money = Game.Save.money;
            if (money.value == value) return;
            money.value = value;
            Action changed = Reflect.ResourceChanged.GetValue(money) as Action;
            if (changed != null) changed();
        }

        private static void Apply(World w, bool replace)
        {
            SaveManagerView v = new SaveManagerView();
            if (replace)
            {
                foreach (string key in new List<string>(v.Home.State.Keys)) v.Home.State[key] = false;
                foreach (StageStateStru stage in v.Stages.State.Values) stage.State = StageState.Locked;
                v.Camp.CampLevel = 0;
                Game.Save.endlessState.StageIndex = 0;
                Game.Save.museumStash.sharePercent = 0f;
            }
            foreach (string part in w.Home) if (v.Home.State.ContainsKey(part)) v.Home.State[part] = true;
            foreach (string id in w.Town)
            {
                if (!v.Town.State.ContainsKey(id) || v.Town.State[id]) continue;
                if (replace) v.Town.State[id] = true;
                else v.Town.Unlock((ScenesId)Enum.Parse(typeof(ScenesId), id)); // Plays the unlocking animation in town.
            }
            foreach (string stat in w.Trainings) if (v.Camp.Unlocked.ContainsKey(stat)) v.Camp.Unlocked[stat] = true;
            foreach (string merc in w.Mercs) if (Game.Save.mercState.State.ContainsKey(merc)) Game.Save.mercState.State[merc].Unlocked = true;
            foreach (KeyValuePair<string, int> stage in w.Stages)
            {
                StageStateStru s;
                if (!v.Stages.State.TryGetValue(stage.Key, out s)) v.Stages.State[stage.Key] = s = new StageStateStru();
                if ((int)s.State < stage.Value) s.State = (StageState)stage.Value;
            }
            v.Camp.CampLevel = Math.Max(v.Camp.CampLevel, w.Camp);
            if (Game.Save.endlessState.StageIndex < w.Endless) Game.Save.endlessState.StageIndex = w.Endless;
            if (Game.Save.museumStash.sharePercent < w.MuseumShare) Game.Save.museumStash.sharePercent = w.MuseumShare;
            if (replace) ForgetLaterChapters();
            CatchUpStory();
            if (known != null) known = World.Capture();
            RefreshScene(w, replace);
        }

        /// <summary>A chapter a friend finished without us still gets its next conversation, so our story does not stall.</summary>
        private static void CatchUpStory()
        {
            StagesState stages = Game.Save.stagesState;
            if (stages.stagesData.Data == null) return;
            foreach (StageDataStru stage in stages.stagesData.Data.Values)
            {
                StageStateStru state;
                if (!stage.Combat || !stages.State.TryGetValue(stage.Id, out state) || state.State != StageState.Complete) continue;
                if (stage.Id == "Combat0") Game.Save.dialogState.AddLine(NpcTownId.Barman, "Chapter1");
                if (!stage.StoryBoss || stage.ChapterNum >= 6) continue;
                Game.Save.dialogState.AddLine(NpcTownId.Barman, "Chapter" + (stage.ChapterNum + 1));
                // Whoever was in the fight gets the trophy on the map, with a window.
                if (Game.Scene != ScenesId.Combat && stages.NewlyCompletetedStage != stage.Id) Game.Save.itemState.CheckNewQuestItem(stage.ChapterNum);
            }
            // The game only looks for new buildings when it enters the town, and the way to the training camp is closed until the tavern was visited.
            int won = stages.TotalCombatCompleted;
            foreach (KeyValuePair<ScenesId, int> step in TownData.BuildingUnlockStep)
                if (won >= step.Value) Game.Save.townState.Unlock(step.Key);
        }

        /// <summary>
        /// A hero from further down the story joins an island that is not there yet. The quests of the later chapters are forgotten,
        /// because the map opens a chapter for everybody as soon as one player has heard its quest. They come again in due time.
        /// </summary>
        private static void ForgetLaterChapters()
        {
            StagesState stages = Game.Save.stagesState;
            if (stages.stagesData.Data == null) return;
            HashSet<string> open = new HashSet<string>();
            foreach (StageDataStru stage in stages.stagesData.Data.Values)
            {
                StageStateStru state;
                if (!stage.Combat || !stages.State.TryGetValue(stage.Id, out state) || state.State != StageState.Complete) continue;
                open.Add("Chapter1");
                if (stage.StoryBoss) open.Add("Chapter" + (stage.ChapterNum + 1));
            }
            DialogState talk = Game.Save.dialogState;
            string npc = NpcTownId.Barman.ToString();
            Predicate<string> later = line => line.StartsWith("Chapter") && !open.Contains(line);
            talk.Said.RemoveAll(s => s.StartsWith(npc) && later(s.Substring(npc.Length)));
            List<string> queue = new List<string>();
            for (string line; talk.Queued.TryGetValue(npc + queue.Count, out line); ) queue.Add(line);
            for (int i = 0; i < queue.Count; i++) talk.Queued.Remove(npc + i);
            queue.RemoveAll(later);
            for (int i = 0; i < queue.Count; i++) talk.Queued[npc + i] = queue[i];
        }

        private struct SaveManagerView
        {
            public HomeState Home { get { return Game.Save.homeState; } }
            public TownState Town { get { return Game.Save.townState; } }
            public StagesState Stages { get { return Game.Save.stagesState; } }
            public TrainingState Camp { get { return Game.Save.trainingState; } }
        }

        /// <summary>Shows a friend's upgrade right away when we happen to be standing in the place that changed.</summary>
        private static void RefreshScene(World w, bool replace)
        {
            try
            {
                switch (Game.Scene)
                {
                    case ScenesId.Home:
                        MainHome home = UnityEngine.Object.FindObjectOfType<MainHome>();
                        if (home != null) { home.UpdateHome(); home.topMenu.updateValue(); }
                        break;
                    case ScenesId.Training:
                        TrainingCampView camp = UnityEngine.Object.FindObjectOfType<TrainingCampView>();
                        if (camp != null)
                            foreach (TrainingPart part in camp.parts.Values)
                                part.UpdateView((int)Enum.Parse(typeof(Training.PartsId), part.name) < Game.Save.trainingState.CampLevel);
                        MainTraining training = UnityEngine.Object.FindObjectOfType<MainTraining>();
                        if (training != null && MainTraining.UI != null)
                        {
                            foreach (ButtonTraining b in MainTraining.UI.ButtonsTraining)
                                if (Game.Save.trainingState.Unlocked[b.Stats.ToString()]) b.Unlocked = true;
                            training.updatePrices();
                            TrainingTopMenu menu = MainTraining.UI.TopMenu as TrainingTopMenu;
                            if (menu != null) { menu.updatePrice(); menu.updateValue(); }
                        }
                        break;
                    case ScenesId.Map:
                        MainMap map = UnityEngine.Object.FindObjectOfType<MainMap>();
                        if (map != null && w.Stages.Count > 0 && !ChapterManager.ObjectiveTraveling) map.graphManager.UpdateGraph();
                        break;
                    case ScenesId.Museum:
                        Museum.MuseumTopMenu register = UnityEngine.Object.FindObjectOfType<Museum.MuseumTopMenu>();
                        if (register != null && w.MuseumShare > 0f) { register.updatePrice(); register.updateValue(); register.museumIncome.UpdateIncomesInfo(); }
                        break;
                    case ScenesId.Town:
                        MainTown town = UnityEngine.Object.FindObjectOfType<MainTown>();
                        if (town != null && town.buildings != null)
                            foreach (ButtonBuilding b in town.buildings)
                                if (replace || b.enabled) b.UpdateState(Game.Save.townState.Get(b.TargetScene)); // New ones appear with their animation.
                        break;
                }
            }
            catch (Exception e)
            {
                // Purely visual: the new state is already stored and shows up on the next visit.
                Plugin.Log.LogWarning("Scene refresh: " + e.Message);
            }
        }
    }
}
