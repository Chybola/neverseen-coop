using System;
using System.Collections.Generic;
using System.IO;
using Combat;
using DG.Tweening;
using Hero;
using Map;
using Pet;
using SGlibrary;
using UnityEngine;
using Zenject;

namespace NeverseenCoop
{
    /// <summary>Everything the participants must agree on before the arena loads.</summary>
    public class BattleSetup
    {
        public int Id;
        public byte Leader;
        public List<byte> Party = new List<byte>();
        public string Location = "";
        public int EndlessIndex;
        public NpcId Pet;
        public int PetLevel;
        public float PetHp = 1f;
        public float HpPerPlayer;
        public float PowerPerPlayer;
        /// <summary>Two players against each other, without enemies.</summary>
        public bool Duel;
        /// <summary>Sent to a player who comes back into this fight while it is running.</summary>
        public bool Returning;
        /// <summary>See the class of the same name. Versions before 3.0 do not know it and are never asked to such a fight.</summary>
        public int Danger;
        // Mods with less than 4 features do not know the rest and are never asked to a fight that needs it.
        public Mode Mode;
        /// <summary>The chosen ones of the enum Twist.</summary>
        public int Twists;
        public NpcId Boss;
        public int BossLevel;
        /// <summary>In a duel of teams: how many at the beginning of the party belong to the leader's team. Otherwise 0.</summary>
        public int Teams;

        public BattleSetup Copy()
        {
            BattleSetup copy = (BattleSetup)MemberwiseClone();
            copy.Party = new List<byte>(Party);
            return copy;
        }

        public void Write(BinaryWriter w)
        {
            w.Write(Id);
            w.Write(Leader);
            w.Write((byte)Party.Count);
            foreach (byte p in Party) w.Write(p);
            w.Write(Location);
            w.Write(EndlessIndex);
            w.Write((int)Pet);
            w.Write(PetLevel);
            w.Write(PetHp);
            w.Write(HpPerPlayer);
            w.Write(PowerPerPlayer);
            w.Write(Duel);
            w.Write(Returning);
            w.Write((byte)Danger);
            w.Write((byte)Mode);
            w.Write((byte)Twists);
            w.Write((int)Boss);
            w.Write(BossLevel);
            w.Write((byte)Teams);
        }

        public static BattleSetup Read(BinaryReader r)
        {
            BattleSetup s = new BattleSetup { Id = r.ReadInt32(), Leader = r.ReadByte() };
            int n = r.ReadByte();
            for (int i = 0; i < n; i++) s.Party.Add(r.ReadByte());
            s.Location = r.ReadString();
            s.EndlessIndex = r.ReadInt32();
            s.Pet = (NpcId)r.ReadInt32();
            s.PetLevel = r.ReadInt32();
            s.PetHp = r.ReadSingle();
            s.HpPerPlayer = r.ReadSingle();
            s.PowerPerPlayer = r.ReadSingle();
            s.Duel = r.ReadBoolean();
            s.Returning = r.ReadBoolean();
            if (Session.HasMore(r)) s.Danger = Mathf.Clamp(r.ReadByte(), 0, NeverseenCoop.Danger.Count - 1);
            if (!Session.HasMore(r)) return s;
            s.Mode = (Mode)r.ReadByte();
            s.Twists = r.ReadByte() & NeverseenCoop.Twists.All;
            s.Boss = (NpcId)r.ReadInt32();
            s.BossLevel = r.ReadInt32();
            s.Teams = r.ReadByte();
            return s;
        }
    }

    public static class Battle
    {
        /// <summary>The shared fight the local player stands in.</summary>
        public static Fight Current { get; private set; }

        /// <summary>A shared fight whose arena is still loading.</summary>
        public static Fight Next { get; private set; }

        private static float nextNavigate, giveUpAt;

        /// <summary>True while the game's combat code has to follow the co-op rules.</summary>
        public static bool On { get { return Current != null && Current.Built; } }

        public static void Begin(BattleSetup setup)
        {
            Next = new Fight(setup);
            nextNavigate = 0f;
            giveUpAt = Time.realtimeSinceStartup + 30f;
        }

        public static void Update()
        {
            if (Next != null)
            {
                float now = Time.realtimeSinceStartup;
                if (now > giveUpAt) { Next.Announce(Msg.Leave, w => w.Write(Session.Me)); Next = null; }
                else if (now >= nextNavigate && !ScenesManager.Transitioning)
                {
                    // Coins still lying around from the last fight are picked up first, like when leaving with the game's own buttons.
                    if (Current != null && now < giveUpAt - 27f && !Current.Manager.loot.checkLootBeforeNavigate()) return;
                    nextNavigate = now + 3f;
                    if (!Next.Elsewhere) Game.Save.stagesState.Location = Next.Setup.Location; // A duel does not move us on the map.
                    Lobby.Navigate(ScenesId.Combat);
                }
            }
            if (On) Current.Update();
            Pace.Set(On && !Current.Over ? Current.Speed : 1f);
        }

        /// <summary>Replaces the game's own arena setup when a shared fight is about to start in it.</summary>
        public static bool TryBuild(CombatManager manager, Transform container, CombatUI ui, CombatLoot loot)
        {
            if (Next == null) return false;
            Current = Next;
            Next = null;
            Current.Build(manager, container, ui, loot);
            return true;
        }

        public static void OnArenaGone(CombatManager manager)
        {
            if (Current == null || Current.Manager != manager) return;
            Current.WalkOut();
            Current = null;
        }

        public static void OnPlayerGone(byte id)
        {
            if (Next != null) Next.Remove(id, true);
            if (Current != null) Current.Remove(id, true);
        }

        public static void OnSessionClosed()
        {
            Next = null;
            if (Current == null) return;
            Current.CutOff();
        }

        public static void Handle(Msg type, byte from, BinaryReader r)
        {
            int id = r.ReadInt32();
            Fight fight = Current != null && Current.Setup.Id == id ? Current : Next != null && Next.Setup.Id == id ? Next : null;
            if (fight != null) fight.Receive(type, from, r);
        }

        /// <summary>Things that a fight can do without, and that versions before 3.0 skip.</summary>
        public static void HandleExtra(byte from, BinaryReader r)
        {
            int id = r.ReadInt32();
            Fight fight = Current != null && Current.Setup.Id == id ? Current : Next != null && Next.Setup.Id == id ? Next : null;
            if (fight != null) fight.ReceiveExtra(from, r);
        }
    }

    /// <summary>
    /// One shared fight. Every participant runs the whole arena. The leader decides whose turn it is and plays the enemies and the pet;
    /// each player plays their own hero. Whoever attacks an enemy computes that hit, whoever is attacked computes their own block or dodge,
    /// and the result is sent to the rest.
    /// </summary>
    public partial class Fight
    {
        private const byte PetId = 9, FirstEnemyId = 10, Nobody = 255;

        private class Queued { public Msg Type; public byte From; public byte[] Body; }
        private class WaveInfo { public int Num; public int Level; public float[] Hp; }

        public readonly BattleSetup Setup;
        public readonly List<byte> Party;
        /// <summary>Where the back button leads. After a duel that is the place we came from.</summary>
        public readonly ScenesId Home;
        public CombatManager Manager { get; private set; }
        public bool Built { get; private set; }
        public bool Over;
        /// <summary>We are repeating something another player already decided, so nothing may be sent out again.</summary>
        public bool Applying;
        /// <summary>A repeated status tick: show it, but the health change itself arrives separately.</summary>
        public bool Muted;
        /// <summary>The action being repeated right now has these targets instead of freshly drawn ones.</summary>
        public List<Fighter> ReplayTargets;
        /// <summary>Set while an action starts, to remember its id before a combo changes it.</summary>
        public bool CaptureId;
        public ActionId StartedId;
        public string WaitingFor { get; private set; }
        private Transform container;

        private byte leader;
        private bool allowDeath;
        private readonly Dictionary<byte, Fighter> puppets = new Dictionary<byte, Fighter>();
        private readonly List<Queued> early = new List<Queued>();
        private readonly HashSet<byte> loaded = new HashSet<byte>();
        private readonly Dictionary<byte, int> waveReady = new Dictionary<byte, int>();
        private readonly Dictionary<byte, int> idleAt = new Dictionary<byte, int>();
        private readonly HashSet<byte> wantsPriority = new HashSet<byte>();
        private readonly HashSet<Fighter> captured = new HashSet<Fighter>();
        private int acts, reportedActs = -1;
        private bool petFights, sentPriority, sentAway;
        private WaveInfo arrivedWave;
        private bool waveWanted, creatingWave, waitingForWave;
        private float loadDeadline, waveDeadline, lagSince = -1f, awaitingSince, nextTurnAt = -1f;
        private byte awaiting = Nobody;
        private Fighter lastActing;
        private float actingSince, forceEndAt = -1f;

        public bool IsLeader { get { return leader == Session.Me; } }
        public FighterHero Hero { get { return Manager.hero; } }
        /// <summary>More players, stronger enemies. Whoever left the fight no longer counts from the next wave on.</summary>
        public float HpScale { get { return (1f + Setup.HpPerPlayer * (Party.Count - 1)) * Danger.Health(Setup.Danger) * (WithBoss ? TeamBoss.Health : 1f); } }
        public float PowerScale { get { return (1f + Setup.PowerPerPlayer * (Party.Count - 1)) * Danger.Power(Setup.Danger) * (WithBoss ? TeamBoss.Power : 1f); } }
        public bool LocalHeroDown { get { return Built && !Over && Hero != null && Hero.State.Dead; } }

        public Fight(BattleSetup setup)
        {
            Setup = setup;
            MakeSides();
            HitPower = 1f;
            Party = new List<byte>(setup.Party);
            leader = setup.Leader;
            Returning = setup.Returning;
            if (!Elsewhere) Home = setup.Location == "Town" ? ScenesId.Town : ScenesId.Map;
            else if (Game.Scene == ScenesId.Combat && Battle.Current != null) Home = Battle.Current.Home;
            else Home = Game.Scene == ScenesId.Map ? ScenesId.Map : ScenesId.Town;
            giveUpAt = Time.realtimeSinceStartup + 60f;
        }

        // ---------------------------------------------------------------- who is who

        private byte IdOf(Fighter f)
        {
            PlayerInfo player = Puppet.PlayerOf(f);
            if (player != null) return player.Id;
            if (f is FighterHero) return Session.Me;
            if (f is FighterPet) return PetId;
            return (byte)(FirstEnemyId + Manager.enemiesPool.IndexOf(f as FighterEnemy));
        }

        private Fighter Find(byte id)
        {
            if (id == Session.Me) return Hero;
            Fighter remote;
            if (puppets.TryGetValue(id, out remote)) return remote;
            if (id == PetId) return petFights ? Manager.pet : null;
            int enemy = id - FirstEnemyId;
            return enemy >= 0 && enemy < Manager.enemiesPool.Count ? Manager.enemiesPool[enemy] : null;
        }

        private byte OwnerOf(Fighter f)
        {
            PlayerInfo player = Puppet.PlayerOf(f);
            if (player != null) return player.Id;
            return f is FighterHero ? Session.Me : leader;
        }

        public bool Owns(Fighter f) { return OwnerOf(f) == Session.Me; }

        /// <summary>Heroes decide what happens to them; against enemies and the pet the attacker decides.</summary>
        public bool Resolves(Fighter attacker, Fighter target)
        {
            if (target is FighterHero) return true;
            if (Puppet.PlayerOf(target) != null) return false;
            return Owns(attacker);
        }

        /// <summary>After the fight: like the game's own buttons, the first try picks up what still lies around, and an unopened chest keeps us here.</summary>
        public bool LootTaken()
        {
            return Manager == null || (Manager.ui.ButtonBack.Visible && Manager.loot.checkLootBeforeNavigate());
        }

        public void Announce(Msg type, Action<BinaryWriter> write)
        {
            Session.Send(type, Session.All, w => { w.Write(Setup.Id); if (write != null) write(w); });
        }

        private void SendTo(byte player, Msg type, Action<BinaryWriter> write)
        {
            Session.Send(type, player, w => { w.Write(Setup.Id); if (write != null) write(w); });
        }

        // ---------------------------------------------------------------- arena

        /// <summary>The game's CombatManager.Set with a different line-up: one hero per player, no mercenary, a pet only in a duo.</summary>
        public void Build(CombatManager m, Transform container, CombatUI ui, CombatLoot loot)
        {
            Manager = m;
            m.ui = ui;
            m.loot = loot;
            if (!Elsewhere) m.stagesState.Location = Setup.Location;
            CombatManager.IsEndless = Setup.Location == "Town";
            if (CombatManager.IsEndless) m.endlessState.StageIndex = Setup.EndlessIndex;
            m.CurrStageData = CombatManager.IsEndless ? m.endlessGenerator.GetNext() : m.stagesData.Get(Setup.Location);
            if (WithBoss)
            {
                m.CurrStageData = TeamBoss.Stage(Setup, m.CurrStageData);
                m.bossIntroSaid = m.npcIntroSaid = true;
            }
            m.stageLevel = CombatManager.IsEndless ? m.endlessGenerator.GetEnemyLevel() : WithBoss ? Setup.BossLevel : m.stagesState.GetEnemyLevel(m.CurrStageData.Id);
            m.stateInitial = Elsewhere ? StageState.Complete : m.stagesState.GetState(m.CurrStageData.Id);
            Music.PlayBattle(Elsewhere || m.CurrStageData.StoryBoss, Elsewhere ? NpcId.None : m.CurrStageData.LastEnemyInCenter);
            FighterAction.FighterActing = null;
            m.hero.HeroUI = ui.HeroUI;

            DiContainer di = UnityEngine.Object.FindObjectOfType<SceneContext>().Container;
            m.Allies = new List<Fighter>();
            // Everybody has to come to the same answer about the pet and the places, even if someone just left.
            petFights = Setup.Pet != NpcId.None && Setup.Party.Count == 2 && !Duel;
            this.container = container;
            PrepareAllyPanels(di, ui, Places);
            for (int slot = 0; slot < Setup.Party.Count; slot++)
            {
                byte id = Setup.Party[slot];
                if (id == Session.Me)
                {
                    m.Allies.Add(m.hero);
                    PlaceAlly(m.hero, PlaceOf(slot));
                    m.hero.OnDie += m.onAllyDie;
                    continue;
                }
                PlayerInfo info = Session.Get(id);
                if (!OnOurSide(id) || id == Nobody || !Party.Contains(id) || info == null || info.Skin == null) continue;
                RemoteHero remote = di.InstantiateComponentOnNewGameObject<RemoteHero>();
                remote.SetPlayer(info);
                puppets[id] = remote;
                m.Allies.Add(remote);
                PlaceAlly(remote, PlaceOf(slot));
                remote.OnDie += m.onAllyDie;
            }
            UnityEngine.Object.Destroy(m.merc);
            if (petFights)
            {
                m.pet.SetPet(Setup.Pet, Setup.PetLevel);
                m.Allies.Add(m.pet);
                PlaceAlly(m.pet, Places - 1);
                m.pet.OnDie += m.onAllyDie;
                m.pet.HealthPool.Set(Setup.PetHp);
            }
            else UnityEngine.Object.Destroy(m.pet);

            int order = -1;
            if (Duel) PlaceRivals(m, di, container, ui);
            else
            {
                m.hero.Pickpocket += m.onPickpocket;
                m.enemiesPool = new List<FighterEnemy>();
                m.Enemies = new List<FighterEnemy>();
                for (int i = 0; i < 3; i++)
                {
                    FighterEnemy enemy = m.enemyFactory.Create();
                    m.enemiesPool.Add(enemy);
                    enemy.SetFighter(Vector2.zero);
                    enemy.Display.Set(container);
                    enemy.SetFighterUI(ui.EnemiesUI[i]);
                    enemy.ActionManager.OnEndAction += m.onFighterEndAction;
                    enemy.OnDie += m.onEnemyDie;
                    enemy.Anim.SortOrderOrigin = order += 5;
                }
            }
            m.currSortingOrder = order;
            m.waveNum = 0;
            m.waveRunning = false;
            m.heroControler.Set(ui.HeroUI);
            m.heroControler.start();
            m.targetControler.stop();
            loot.CurrStageData = m.CurrStageData;
            ui.WaveView.Set(Duel ? 1 : m.CurrStageData.NbWaves);
            ui.ButtonBack.Clicked += m.onBack;
            string title = Duel ? OurNames + " vs " + rivalName : CombatManager.IsEndless
                ? Loc.Get("Interface/PopUp/Endless/Stage") + " " + (m.endlessState.StageIndex + 1)
                : WithBoss ? TeamBoss.NameOf(Setup.Boss) : m.CurrStageData.TitleLocalized;
            DOVirtual.DelayedCall(0.5f, delegate { ui.DisplayIntro(title); }, false).SetId(CombatManager.DelayedCallIntro);
            DOVirtual.DelayedCall(m.settings.SpawnDelay, m.spawnAllies, false).SetId(CombatManager.DelayedCallSpawn);
            if (Duel)
            {
                foreach (Rival r in rivals) DOVirtual.DelayedCall(m.settings.SpawnDelay, r.Spawn, false).SetId(CombatManager.DelayedCallSpawn);
                DOVirtual.DelayedCall(m.settings.CombatStartDelay + m.settings.SpawnDuration, StartDuel, false).SetId(CombatManager.DelayedCallCreateWave);
            }
            else DOVirtual.DelayedCall(m.settings.CombatStartDelay, m.createWave, false).SetId(CombatManager.DelayedCallCreateWave);

            Built = true;
            loadDeadline = Time.realtimeSinceStartup + 30f;
            loaded.Add(Session.Me);
            Announce(Msg.Ready, null);
            TellSpeed();
            foreach (Queued q in early)
                using (BinaryReader r = new BinaryReader(new MemoryStream(q.Body))) Execute(q.Type, q.From, r);
            early.Clear();
            Plugin.Log.LogInfo("Shared fight at " + Setup.Location + ", party " + Party.Count + ", leader " + leader);
        }

        /// <summary>How many places our side of the arena has. A place stays free when its player is gone.</summary>
        private int Places { get { return Duel ? Mathf.Max(1, Setup.Teams) : Setup.Party.Count + (petFights ? 1 : 0); } }

        private int PlaceOf(int slot) { return !Duel ? slot : Teams ? slot % Setup.Teams : 0; }

        private void PlaceAlly(Fighter ally, int place)
        {
            CombatManager m = Manager;
            ally.SetFighterUI(m.ui.AlliesUI[place]);
            ally.SetFighter(AllyPosition(m.settings, Places, place));
            ally.Display.Set(container);
            ally.ActionManager.OnEndAction += m.onFighterEndAction;
            ally.Anim.SortOrderOrigin = (place + 1) * 5;
            ally.UI.Display.SetPos(AllyPanelPosition(m.settings, Places, place));
        }

        private static void PrepareAllyPanels(DiContainer di, CombatUI ui, int count)
        {
            if (ui.AlliesUI.Length >= count) return;
            List<FighterUI> panels = new List<FighterUI>(ui.AlliesUI);
            while (panels.Count < count)
            {
                FighterUI last = panels[panels.Count - 1];
                FighterUI panel = UnityEngine.Object.Instantiate(last, last.transform.parent);
                di.InjectGameObject(panel.gameObject); // A plain copy lacks the factory of its status icons.
                panels.Add(panel);
            }
            ui.AlliesUI = panels.ToArray();
        }

        private static readonly Vector3[] FourPositions =
            { new Vector3(-2.2f, -0.5f), new Vector3(-3.2f, -1.25f), new Vector3(-2.6f, -2.1f), new Vector3(-4f, -3f) };

        private static Vector3 AllyPosition(CombatSettings s, int count, int index)
        {
            return count <= 3 ? s.AllyPos(count, index) : FourPositions[index];
        }

        private static Vector3 AllyPanelPosition(CombatSettings s, int count, int index)
        {
            return count <= 3 ? s.AllyUIPos(count, index) : new Vector3(-570f - index * 15f, 20f - index * 88f);
        }

        // ---------------------------------------------------------------- waves

        /// <summary>Returns true when the game may really create the wave now.</summary>
        public bool AllowCreateWave()
        {
            if (creatingWave) { ForgetChampion(); return true; }
            if (!IsLeader) { waveWanted = true; return false; }
            foreach (byte id in new List<byte>(Party))
            {
                if (loaded.Contains(id)) continue;
                if (Time.realtimeSinceStartup < loadDeadline)
                {
                    WaitingFor = Session.NameOf(id);
                    DOVirtual.DelayedCall(0.25f, Manager.createWave, false).SetId(CombatManager.DelayedCallCreateWave);
                    return false;
                }
                Announce(Msg.Leave, w => w.Write(id));
                Remove(id);
            }
            WaitingFor = null;
            if (!Hero.Anim.IsPlayingType("attackOmnisoul")) ForgetChampion(); // Otherwise the game postpones the wave.
            return true;
        }

        public void AfterCreateWave(List<FighterEnemy> before)
        {
            if (Manager.Enemies == before) return; // The game postponed it.
            captured.Clear();
            waitingForWave = true;
            waveDeadline = -1f;
            GrowBoss();
            if (!IsLeader || creatingWave) return;
            PickChampion();
            Announce(Msg.Wave, w =>
            {
                w.Write(Manager.waveNum);
                w.Write(Manager.stageLevel);
                w.Write((byte)Manager.Enemies.Count);
                foreach (FighterEnemy e in Manager.Enemies) w.Write(e.HealthPool.Max);
            });
        }

        private void FollowWave()
        {
            if (arrivedWave != null && arrivedWave.Num < Manager.waveNum) arrivedWave = null; // A new leader repeated a wave we already had.
            if (!waveWanted || arrivedWave == null || Hero.Anim.IsPlayingType("attackOmnisoul")) return;
            WaveInfo wave = arrivedWave;
            arrivedWave = null;
            waveWanted = false;
            Manager.waveNum = wave.Num;
            Manager.stageLevel = wave.Level;
            creatingWave = true;
            try { Manager.createWave(); }
            finally { creatingWave = false; }
            for (int i = 0; i < Manager.Enemies.Count && i < wave.Hp.Length; i++) Manager.Enemies[i].HealthPool.Set(wave.Hp[i]);
            CatchUpWave();
            ShowChampion();
        }

        private bool ReadyForWave(byte player)
        {
            int wave;
            return waveReady.TryGetValue(player, out wave) && wave >= Manager.waveNum;
        }

        /// <summary>Who still reads a dialog while the others are ready for the wave.</summary>
        private string MissingForWave()
        {
            foreach (byte id in Party) if (!ReadyForWave(id)) return Session.NameOf(id);
            return null;
        }

        public void LocalWaveReady()
        {
            CatchUpStatuses();
            waveReady[Session.Me] = Manager.waveNum;
            Announce(Msg.WaveReady, w => w.Write(Manager.waveNum));
        }

        // ---------------------------------------------------------------- turns

        public void Update()
        {
            if (sentAway && !ScenesManager.Transitioning) { sentAway = false; Game.Navigate(Home); }
            if (Over && IsLeader) CloseDoor();
            if (Over || Manager == null) { WaitingFor = null; return; }
            if (Returning)
            {
                WaitingFor = Session.NameOf(leader);
                if (Time.realtimeSinceStartup > giveUpAt) GiveUpReturning(Txt.T("Nie udało się wrócić do walki", "Could not get back into the fight"));
                return;
            }
            ReportIdle();
            if (!IsLeader)
            {
                if (!loaded.Contains(leader) && Time.realtimeSinceStartup > loadDeadline) { Remove(leader, Duel); return; } // They never got here.
                FollowWave();
                ReportPriority();
                WaitingFor = ReadyForWave(Session.Me) ? MissingForWave() : null;
                return;
            }
            if (Duel && Time.realtimeSinceStartup > loadDeadline)
                foreach (byte late in new List<byte>(Party))
                {
                    if (loaded.Contains(late)) continue;
                    byte id = late;
                    Announce(Msg.Leave, w => w.Write(id));
                    Remove(id, true);
                    return;
                }
            if (!Duel) WatchForReturns();
            RunTurns();
        }

        private void ReportIdle()
        {
            float now = Time.realtimeSinceStartup;
            Fighter acting = FighterAction.FighterActing;
            if (acting != lastActing) { lastActing = acting; actingSince = now; }
            if (acting != null)
            {
                if ((forceEndAt > 0f && now >= forceEndAt) || now - actingSince > (acting.ActionManager.CurrId == ActionId.Flute ? 60f : 12f))
                {
                    forceEndAt = -1f;
                    Plugin.Log.LogWarning("Ending a stuck action of " + acting.name);
                    acting.Idle();
                    acting.ActionManager.EndActionIfActing();
                }
                return;
            }
            forceEndAt = -1f;
            if (reportedActs == acts) return;
            reportedActs = acts;
            idleAt[Session.Me] = acts;
            Announce(Msg.ActEnd, w => { w.Write(acts); w.Write(Hero.State.Dead ? 0f : Hero.HealthPool.Curr); });
        }

        private void ReportPriority()
        {
            bool wants = Hero.CanDoTurn && (Hero.AtkBowQueued > 0
                || (Hero.CurrMeleePart == "Spear" && Manager.heroControler.queue.Contains(ActionId.WeaponSpecial)));
            if (wants == sentPriority) return;
            sentPriority = wants;
            SendTo(leader, Msg.Priority, w => w.Write(wants));
        }

        private void RunTurns()
        {
            float now = Time.realtimeSinceStartup;
            WaitingFor = null;
            if (waitingForWave)
            {
                if (!ReadyForWave(Session.Me)) return;
                if (waveDeadline < 0f) waveDeadline = now + 90f; // Long enough to read a boss's speech.
                WaitingFor = MissingForWave();
                if (WaitingFor != null && now < waveDeadline) return;
                WaitingFor = null;
                waitingForWave = false;
                nextTurnAt = Time.time + Manager.settings.FirstWaveTurnDelay;
                return;
            }
            if (!Manager.waveRunning || Manager.Enemies.Count == 0 || Manager.Allies.Count == 0) { nextTurnAt = -1f; return; }
            if (awaiting != Nobody)
            {
                if (now - awaitingSince > 1.5f) WaitingFor = Session.NameOf(awaiting);
                if (now - awaitingSince > 10f)
                {
                    Plugin.Log.LogWarning("No answer to a turn from player " + awaiting);
                    awaiting = Nobody;
                    if (Duel) NextInDuel();
                    else Manager.allyTurnIndex++;
                }
                return;
            }
            if (FighterAction.FighterActing != null) { nextTurnAt = -1f; lagSince = -1f; return; }
            foreach (byte id in Party)
            {
                int at;
                if (id == Session.Me || (idleAt.TryGetValue(id, out at) && at == acts) || acts == 0) continue;
                if (lagSince < 0f) lagSince = now;
                if (now - lagSince > 1.5f) WaitingFor = Session.NameOf(id);
                if (now - lagSince < 6f) { nextTurnAt = -1f; return; }
                Plugin.Log.LogWarning("Player " + id + " is behind: " + (idleAt.TryGetValue(id, out at) ? at : -1) + " of " + acts + " actions");
            }
            if (nextTurnAt < 0f) { nextTurnAt = Time.time + Manager.settings.TurnIntervalDelay; return; }
            if (Time.time < nextTurnAt) return;
            nextTurnAt = -1f;
            lagSince = -1f;
            if (arrived) LetIn();
            else if (TryStrike()) return;
            else if (Duel) DoDuelTurn();
            else DoTurn();
        }

        private void DoTurn()
        {
            CombatManager m = Manager;
            m.firstTurnOccured = true;
            Announce(Msg.HpSync, w =>
            {
                List<Fighter> list = m.EnemiesAsFighter;
                if (petFights && !m.pet.State.Dead) list.Add(m.pet);
                w.Write((byte)list.Count);
                foreach (Fighter f in list) { w.Write(IdOf(f)); w.Write(f.HealthPool.Curr); }
            });
            if (m.heroControler.CheckTotalPriority()) return;
            foreach (byte id in wantsPriority)
            {
                Fighter remote;
                if (!puppets.TryGetValue(id, out remote) || remote.State.Dead) continue;
                wantsPriority.Remove(id);
                GiveTurn(id, true);
                return;
            }
            if (m.allyTurnIndex < m.Allies.Count)
            {
                Fighter ally = m.Allies[m.allyTurnIndex];
                if (ally is RemoteHero) { GiveTurn(((RemoteHero)ally).Player.Id, false); return; }
                TurnInfo info = ally.TryExecuteTurn();
                if (!info.CountAsTurn) return;
                if (ally is FighterHero) m.heroControler.CountTurn();
                if (m.Allies.Contains(ally)) m.allyTurnIndex++;
                return;
            }
            m.heroControler.ResetProcs();
            if (m.enemyTurnIndex >= m.Enemies.Count) m.enemyTurnIndex = m.Enemies.Count - 1;
            if (m.Enemies[m.enemyTurnIndex].TryExecuteTurn().CountAsTurn) m.enemyTurnIndex++;
            if (m.enemyTurnIndex < m.Enemies.Count) return;
            m.enemyTurnIndex = 0;
            if (EnemiesGoAgain()) return;
            m.allyTurnIndex = 0;
            HealEnemies();
        }

        private void GiveTurn(byte player, bool priority)
        {
            awaiting = player;
            awaitingSince = Time.realtimeSinceStartup;
            SendTo(player, Msg.Turn, w => w.Write(priority));
        }

        /// <summary>The leader says it is our hero's turn.</summary>
        private void TakeTurn(bool priority)
        {
            bool counts = true;
            try
            {
                CombatManager m = Manager;
                if (Over || Hero.State.Dead || m.Enemies.Count == 0) return;
                if (m.targetControler.CurrTarget == null) m.targetControler.start(m.Enemies);
                if (priority)
                {
                    counts = false;
                    sentPriority = false;
                    m.heroControler.CheckTotalPriority();
                    return;
                }
                counts = Hero.TryExecuteTurn().CountAsTurn;
                if (counts) { m.heroControler.CountTurn(); myTurns++; }
            }
            finally
            {
                SendTo(leader, Msg.TurnDone, w => w.Write(counts));
            }
        }

        /// <summary>A fallen ally shortens the list, so the turn counter has to move with it.</summary>
        public void BeforeAllyDies(Fighter ally)
        {
            int index = Manager.Allies.IndexOf(ally);
            if (IsLeader && index >= 0 && index < Manager.allyTurnIndex && Manager.allyTurnIndex < Manager.Allies.Count) Manager.allyTurnIndex--;
        }

        // ---------------------------------------------------------------- actions

        /// <summary>One of our fighters just started an action: show it to everyone.</summary>
        public void ActionStarted(FighterAction action, bool deflect)
        {
            acts++;
            Fighter f = action.fighter;
            lastActor = f;
            helping.Remove(f);
            ActionDataStru data = action.CurrData;
            bool withData = f is FighterHero;
            ActionId id = deflect ? action.CurrId : StartedId;
            Announce(Msg.Act, w =>
            {
                w.Write(IdOf(f));
                w.Write(deflect);
                w.Write((int)id);
                w.Write(action.CurrPower);
                w.Write((byte)action.currTargets.Count);
                foreach (Fighter t in action.currTargets) w.Write(t == null ? Nobody : IdOf(t));
                w.Write(withData);
                if (!withData) return;
                float extra = action.omnisoulMagicBowPowerMod;
                w.Write(action.heroStats.MeleeDmg());
                w.Write(action.heroStats.MagicDmg() * extra);
                w.Write(action.heroStats.RangeDmg() * extra);
                w.Write((byte)data.Reach);
                w.Write((byte)data.Element);
                w.Write((byte)data.TargetType);
                w.Write((byte)(data.Status == null ? 0 : data.Status.Count));
                if (data.Status != null) foreach (Status s in data.Status) { w.Write((byte)s.Id); w.Write(s.Duration); w.Write(s.Chance); }
                w.Write((byte)(data.Properties == null ? 0 : data.Properties.Count));
                if (data.Properties != null) foreach (Property p in data.Properties) { w.Write((byte)p.Id); w.Write(p.Chance); }
            });
        }

        private void ReplayAction(BinaryReader r)
        {
            acts++;
            forceEndAt = -1f;
            Fighter f = Find(r.ReadByte());
            bool deflect = r.ReadBoolean();
            ActionId id = (ActionId)r.ReadInt32();
            float power = r.ReadSingle();
            List<Fighter> targets = new List<Fighter>();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++) { Fighter t = Find(r.ReadByte()); if (t != null) targets.Add(t); }
            ActionDataStru data = null;
            float[] omnisoul = null;
            if (r.ReadBoolean())
            {
                omnisoul = new[] { r.ReadSingle(), r.ReadSingle(), r.ReadSingle() };
                Reach reach = (Reach)r.ReadByte();
                Element element = (Element)r.ReadByte();
                data = new ActionDataStru(null, "", reach, element, (Target)r.ReadByte());
                int statuses = r.ReadByte();
                if (statuses > 0) data.Status = new List<Status>();
                for (int i = 0; i < statuses; i++) data.Status.Add(new Status((StatusId)r.ReadByte(), r.ReadInt32(), r.ReadSingle()));
                int properties = r.ReadByte();
                if (properties > 0) data.Properties = new List<Property>();
                for (int i = 0; i < properties; i++) data.Properties.Add(new Property((PropId)r.ReadByte(), r.ReadSingle()));
                if (Duel && data.Properties != null) data.Properties.RemoveAll(p => p.Id == PropId.Death); // Daggers may kill any enemy at once, but not a friend.
            }
            lastActor = f;
            helping.Remove(f);
            if (Over || f == null || f.State.Dead || targets.Count == 0) return;
            if (f is FighterEnemy) Manager.heroControler.ResetProcs();
            if (f is Rival) ((Rival)f).Omnisoul = omnisoul;
            FighterAction action = f.ActionManager;
            Applying = true;
            ReplayTargets = targets;
            try
            {
                if (deflect) action.deflectBackAtAttacker(targets[0]);
                else action.Do(id);
            }
            finally
            {
                ReplayTargets = null;
                Applying = false;
            }
            action.CurrPower = power;
            if (data != null && !deflect)
            {
                data.AnimID = action.CurrData.AnimID;
                data.Direction = action.CurrData.Direction;
                action.CurrData = data;
            }
        }

        /// <summary>The game's FighterAction.onActionCast, limited to the targets we decide about.</summary>
        public void Cast(FighterAction action)
        {
            if (helping.Contains(action.fighter)) return; // Only the movement; its last spell must not happen again.
            if (action.CurrId == ActionId.Potion2 && action.fighter is FighterHero) action.HeroControler.IncreaseActionCharge();
            action.Fx.OnActionCast(action.fighter);
            List<Fighter> mine = new List<Fighter>();
            foreach (Fighter t in action.currTargets) if (t != null && Resolves(action.fighter, t)) mine.Add(t);
            action.ApplyStatusAndProperty(mine, action.CurrData, action.CurrPower);
        }

        /// <summary>The game's FighterAction.tryHit, limited to the targets we decide about.</summary>
        public HitResult Strike(FighterAction action)
        {
            Fighter attacker = action.fighter;
            Fighter main = action.currMainTarget;
            bool mainDodged = false, mainBlocked = false;
            foreach (Fighter target in new List<Fighter>(action.currTargets))
            {
                if (target == null || !Resolves(attacker, target)) continue;
                FighterHero hero = target as FighterHero;
                EvadeResult block = default(EvadeResult);
                bool success = false;
                EvadeResult dodge = target.TryDodge(attacker);
                if (!dodge.success)
                {
                    block = target.TryBlock(attacker);
                    if (block.success)
                    {
                        if (action.CurrData.Reach == Reach.Melee) attacker.GetBlocked(block.counter);
                        else if (hero != null && block.counter && ActionHelper.IsDeflectable(action.CurrId) && hero.TryAbility(SkillId.BlockDeflectChance))
                            hero.ActionManager.deflectBackAtAttacker(attacker);
                    }
                    else
                    {
                        if (attacker is FighterHero && target is FighterEnemy) AimCombo();
                        try { success = target.GetHit(attacker); }
                        finally { HitPower = 1f; }
                        if (hero != null && !hero.State.Dead && hero.HealthPool.Ratio <= 0.5f && !hero.Status.Manager.Has(StatusId.Regen)
                            && hero.TryRing(RingEffect.RegenChance, RingStats.Instance.RegenChance)) hero.Status.AddStatus(Status.Regen5, 1f);
                    }
                }
                if (target == main) { mainDodged = dodge.success; mainBlocked = block.success; }
                action.Fx.OnActionHit(attacker, target, success, dodge.success);
                byte flags = (byte)((success ? 1 : 0) | (dodge.success ? 2 : 0) | (block.success ? 4 : 0) | (block.counter ? 8 : 0) | (action.SuperCritical ? 16 : 0));
                Announce(Msg.Hit, w => { w.Write(IdOf(attacker)); w.Write(IdOf(target)); w.Write(flags); });
                CountHit(attacker, target, success, dodge.success || block.success);
            }
            FighterHero me = attacker as FighterHero;
            if (me != null)
            {
                // On the leader's side the kill has not been confirmed yet, so the game's own check never fires for a follower.
                if (!IsLeader && main != null && main is FighterEnemy && main.HealthPool.Curr <= 0f && action.CurrId.ToString().StartsWith("AtkBow")
                    && me.TryRing(RingEffect.FreeBowOnKillChance, RingStats.Instance.FreeBowOnKillChance)) me.HeroUI.BtnAtkBow.IncreaseStack(1);
                if (action.SuperCritical && action.CurrId == ActionId.AtkMeleeCritic && me.TryRing(RingEffect.LifeSteal)) me.GetHeal(RingStats.Instance.LifeSteal);
                if (action.CurrData.Reach == Reach.Melee && main != null && !main.State.Dead)
                {
                    if (me.TryRing(RingEffect.BurnMeleeChance, RingStats.Instance.BurnMeleeChance))
                        main.Status.AddStatus(new Status(StatusId.Burn, 2 + RingStats.Instance.BurnDurationBonus), action.CurrPower);
                    if (me.TryRing(RingEffect.PoisonMeleeChance, RingStats.Instance.PoisonMeleeChance))
                        main.Status.AddStatus(Status.Poison, me.Hero.SkillStats.PoisonDmg());
                    if (action.CurrId != ActionId.AtkSelf && !Duel) me.TryPickpocket(main);
                }
            }
            if (action.CurrId == ActionId.SelfExplodeMega) attacker.Anim.SetAlpha(0f);
            return new HitResult(mainDodged, mainBlocked);
        }

        private void ShowHit(BinaryReader r)
        {
            Fighter attacker = Find(r.ReadByte());
            Fighter target = Find(r.ReadByte());
            byte flags = r.ReadByte();
            if (attacker == null || target == null || attacker.ActionManager.CurrData == null) return;
            bool success = (flags & 1) != 0, dodged = (flags & 2) != 0, blocked = (flags & 4) != 0;
            attacker.ActionManager.SuperCritical = (flags & 16) != 0;
            CountHit(attacker, target, success, dodged || blocked);
            if (blocked)
            {
                if (Puppet.PlayerOf(target) != null) Puppet.ShowBlocked(target);
                if (attacker.ActionManager.CurrData.Reach == Reach.Melee && !attacker.State.Dead) attacker.GetBlocked((flags & 8) != 0);
            }
            else if (success && !target.State.Dead && target.Anim.CanBeCut && !target.Status.Manager.Has(StatusId.Shield))
            {
                target.ResetAnim();
                target.Anim.Play(target.GetAnim("getHit"), false, target.idleCheckGone, 1f, true);
            }
            attacker.ActionManager.Fx.OnActionHit(attacker, target, success, dodged);
        }

        // ---------------------------------------------------------------- health and statuses

        public void SendDamage(Fighter f, float value, DmgText type)
        {
            byte who = f is FighterEnemy && !(f is Rival) ? CreditFor(f, value, type) : Nobody;
            float left = f.HealthPool.Curr, counted = who == Nobody ? 0f : Mathf.Clamp(value, 0f, left);
            bool lastPhase = !(f is FighterEnemy) || ((FighterEnemy)f).Id != NpcId.Soph || ((FighterEnemy)f).Phase == 2;
            bool kill = counted > 0f && value >= left && lastPhase;
            Credit(who, counted, kill, f);
            Announce(Msg.Hp, w => { w.Write(IdOf(f)); w.Write(value); w.Write((byte)type); w.Write(who); w.Write(counted); w.Write(kill); });
        }

        public void SendHeal(Fighter f, float ratio)
        {
            Announce(Msg.Heal, w => { w.Write(IdOf(f)); w.Write(ratio); });
        }

        public void SendStatus(Fighter f, Status status, float power)
        {
            byte who = WhoIs(lastActor);
            RememberStatus(f, status.Id, who);
            Announce(Msg.StatusAdd, w => { w.Write(IdOf(f)); w.Write((byte)status.Id); w.Write(status.Duration); w.Write(power); w.Write(who); });
        }

        public void SendTick(Fighter f)
        {
            Announce(Msg.StatusTick, w => w.Write(IdOf(f)));
        }

        public void SendClear(Fighter f, bool positive)
        {
            Announce(Msg.StatusClear, w => { w.Write(IdOf(f)); w.Write(positive); });
        }

        public void SendStance(byte stance, string animation)
        {
            Announce(Msg.Stance, w => { w.Write(stance); w.Write(animation ?? ""); });
        }

        /// <summary>Only a fighter's owner may let it die; everyone else waits for the message.</summary>
        public bool AllowDeath(Fighter f)
        {
            if (allowDeath) return true;
            FighterEnemy enemy = f as FighterEnemy;
            bool tamed = enemy != null && enemy.Taming.Captured;
            if (Owns(f))
            {
                Announce(Msg.Die, w => { w.Write(IdOf(f)); w.Write(tamed); });
                return true;
            }
            if (tamed && captured.Add(f)) Announce(Msg.Capture, w => w.Write(IdOf(f)));
            return false;
        }

        private void Kill(Fighter f, bool tamed)
        {
            if (f == null || f.State.Dead) return;
            if (tamed && f is FighterEnemy) ((FighterEnemy)f).Taming.Captured = true;
            allowDeath = true;
            try { f.Die(); }
            finally { allowDeath = false; }
            if (tamed) ShowTamed(f);
        }

        private static void ShowTamed(Fighter f)
        {
            f.Anim.Play(f.GetAnim("idleFight"), false, f.Disappear, 0.4f, true);
        }

        // ---------------------------------------------------------------- people leaving

        /// <summary>Our own way out, by the back button or by closing the game.</summary>
        public void WalkOut()
        {
            if (Over) return;
            if (IsLeader) CloseDoor(); // The next leader opens it again.
            // Whoever closes the whole game may still come back into the fight, so for the others that is a lost connection.
            if (Duel || !Plugin.Closing) Announce(Msg.Leave, w => w.Write(Session.Me));
            if (Duel && rivals.Count > 0) CountDuel(false);
        }

        /// <summary>Lost means that the connection broke, so this player may come back.</summary>
        public void Remove(byte id, bool lost = false)
        {
            offered.Remove(id);
            wantBack.Remove(id);
            if (id == arriving) { arriving = Nobody; arrived = false; }
            if (!Party.Remove(id)) return;
            Plugin.Log.LogInfo("Player " + id + (lost ? " lost the connection to the fight" : " left the fight"));
            if (Returning)
            {
                if (Built && id == Session.Me) GiveUpReturning(Txt.T("Walka skończyła się przed Twoim powrotem", "The fight ended before you got back"));
                else if (id == leader) GiveUpReturning(Txt.T("Nie udało się wrócić do walki", "Could not get back into the fight"));
                return;
            }
            loaded.Remove(id);
            wantsPriority.Remove(id);
            if (awaiting == id) awaiting = Nobody;
            bool lostLeader = id == leader && Party.Count > 0;
            if (lostLeader) leader = Party[0];
            if (!Built || Over) return;
            if (id == Session.Me)
            {
                Overlay.Toast(Txt.T("Wczytywanie trwało za długo, walka ruszyła bez Ciebie", "Loading took too long, the fight started without you"), true);
                Over = true;
                sentAway = true; // This usually comes while the arena still fades in, when the game ignores a change of place.
                return;
            }
            Fighter remote;
            int slot = Setup.Party.IndexOf(id);
            if (slot >= 0) Setup.Party[slot] = Nobody; // Somebody else may get this number later.
            if (puppets.TryGetValue(id, out remote))
            {
                if (lost && !Duel)
                    gone.Add(new Gone
                    {
                        Slot = (byte)slot, Name = Puppet.PlayerOf(remote).Name, Id = id, Body = remote,
                        Health = remote.State.Dead ? 0f : remote.HealthPool.Ratio
                    });
                noContest = lost && !Teams;
                Kill(remote, false);
            }
            if (lostLeader && IsLeader && !Over) TakeLead();
        }

        /// <summary>The previous leader is gone. Our arena is complete, so we carry on from here.</summary>
        private void TakeLead()
        {
            Plugin.Log.LogInfo("Taking over the fight");
            FollowWave();
            Manager.allyTurnIndex = 0;
            Manager.enemyTurnIndex = 0;
            wantsPriority.Clear();
            waitingForWave = true;
            waveDeadline = -1f;
            foreach (FighterEnemy e in new List<FighterEnemy>(Manager.Enemies)) if (e.HealthPool.Curr <= 0f) e.Die();
            if (!waveWanted) return;
            waveWanted = false;
            Manager.createWave();
        }

        // ---------------------------------------------------------------- messages

        public void Receive(Msg type, byte from, BinaryReader r)
        {
            if (Built) { Execute(type, from, r); return; }
            byte[] rest = r.ReadBytes((int)(r.BaseStream.Length - r.BaseStream.Position));
            early.Add(new Queued { Type = type, From = from, Body = rest });
        }

        private void Execute(Msg type, byte from, BinaryReader r)
        {
            if (Manager == null) return;
            if (Returning && type != Msg.Snapshot && type != Msg.Leave) return; // The snapshot already contains it.
            switch (type)
            {
                case Msg.Ready:
                    if (from == arriving) arrived = true;
                    else loaded.Add(from);
                    return;
                case Msg.Raise: ShowRaise(from, r.ReadByte()); return;
                case Msg.Back: TakeBack(r.ReadByte(), r.ReadByte(), r.ReadSingle(), r.ReadBoolean()); return;
                case Msg.Snapshot: if (Returning) ReadSnapshot(r); return;
                case Msg.Boost: Boost(from, r.ReadSingle()); return;
                case Msg.Leave: Remove(r.ReadByte()); return;
                case Msg.WaveReady: waveReady[from] = r.ReadInt32(); return;
                case Msg.Turn: TakeTurn(r.ReadBoolean()); return;
                case Msg.Act: ReplayAction(r); return;
                case Msg.Hit: ShowHit(r); return;
                case Msg.Priority:
                    if (r.ReadBoolean()) wantsPriority.Add(from); else wantsPriority.Remove(from);
                    return;
                case Msg.TurnDone:
                    bool counted = r.ReadBoolean();
                    if (awaiting != from) return;
                    awaiting = Nobody;
                    Fighter who;
                    if (!counted) return;
                    if (Duel) NextInDuel();
                    else if (puppets.TryGetValue(from, out who) && Manager.Allies.Contains(who)) Manager.allyTurnIndex++;
                    return;
                case Msg.Wave:
                    WaveInfo wave = new WaveInfo { Num = r.ReadInt32(), Level = r.ReadInt32(), Hp = new float[r.ReadByte()] };
                    for (int i = 0; i < wave.Hp.Length; i++) wave.Hp[i] = r.ReadSingle();
                    arrivedWave = wave;
                    return;
                case Msg.ActEnd:
                    int at = r.ReadInt32();
                    float hp = r.ReadSingle();
                    idleAt[from] = at;
                    SetHealth(Find(from), hp);
                    Fighter acting = FighterAction.FighterActing;
                    if (acting != null && at == acts && OwnerOf(acting) == from)
                        forceEndAt = Time.realtimeSinceStartup + (acting.ActionManager.CurrId == ActionId.Flute ? 0.2f : 3f);
                    return;
                case Msg.HpSync:
                    int count = r.ReadByte();
                    for (int i = 0; i < count; i++) { byte id = r.ReadByte(); SetHealth(Find(id), r.ReadSingle()); }
                    return;
                case Msg.Die:
                    Fighter dead = Find(r.ReadByte());
                    Kill(dead, r.ReadBoolean());
                    return;
                case Msg.Capture:
                    FighterEnemy tamed = Find(r.ReadByte()) as FighterEnemy;
                    if (!IsLeader || tamed == null || tamed.State.Dead) return;
                    tamed.Taming.Captured = true;
                    tamed.Die();
                    ShowTamed(tamed);
                    return;
                case Msg.Stance:
                    Fighter remote = Find(from);
                    byte stance = r.ReadByte();
                    string animation = r.ReadString();
                    if (remote == null || remote.State.Dead) return;
                    if (stance == 1) Puppet.ShowBlocking(remote);
                    else if (stance == 0) Puppet.StopBlocking(remote);
                    else Puppet.ShowDodge(remote, animation);
                    return;
            }
            Fighter f = Find(r.ReadByte());
            float value = 0f;
            DmgText look = DmgText.Normal;
            if (type == Msg.Hp) // Counted even when the enemy is already gone here.
            {
                value = r.ReadSingle();
                look = (DmgText)r.ReadByte();
                byte by = r.ReadByte();
                Credit(by, r.ReadSingle(), r.ReadBoolean(), f);
            }
            if (f == null || f.State.Dead) return;
            Applying = true;
            try
            {
                switch (type)
                {
                    case Msg.Hp:
                        f.GetDamage(value, look);
                        break;
                    case Msg.Heal:
                        f.ActionManager.Fx.Property(PropId.Heal, f);
                        f.GetHeal(r.ReadSingle());
                        break;
                    case Msg.StatusAdd:
                        Status status = new Status((StatusId)r.ReadByte(), r.ReadInt32());
                        float strength = r.ReadSingle();
                        RememberStatus(f, status.Id, r.ReadByte());
                        f.Status.AddStatus(status, strength);
                        break;
                    case Msg.StatusTick:
                        if (f is FighterEnemy) Manager.heroControler.ResetProcs();
                        Muted = true;
                        f.Status.CountTurn();
                        break;
                    case Msg.StatusClear:
                        if (r.ReadBoolean()) { f.ActionManager.Fx.Property(PropId.Dispel, f); f.Status.RemovePositive(); }
                        else { f.ActionManager.Fx.Property(PropId.Cure, f); f.Status.RemoveNegative(); }
                        break;
                }
            }
            finally
            {
                Applying = false;
                Muted = false;
            }
        }

        private static void SetHealth(Fighter f, float value)
        {
            if (f == null || f.State.Dead || value <= 0f || Mathf.Abs(f.HealthPool.Curr - value) < 0.5f) return;
            f.HealthPool.Curr = Mathf.Min(value, f.HealthPool.Max);
        }
    }
}
