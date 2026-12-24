using System.Collections.Generic;
using System.IO;
using Combat;
using DG.Tweening;
using Hero;
using Map;
using SGlibrary;
using UnityEngine;
using Zenject;

namespace NeverseenCoop
{
    /// <summary>Who won how many duels since the session began.</summary>
    public static class Duels
    {
        private static readonly Dictionary<string, int[]> tally = new Dictionary<string, int[]>();

        public static int Won { get; private set; }

        public static void Reset()
        {
            tally.Clear();
            Won = 0;
        }

        public static int[] Against(string name)
        {
            int[] score;
            if (!tally.TryGetValue(name, out score)) tally[name] = score = new int[2];
            return score;
        }

        public static void Count(string name, bool won)
        {
            Against(name)[won ? 0 : 1]++;
            if (!won) return;
            Won++;
            Feats.Add(Feat.Duels);
        }

        /// <summary>A fight of two teams has no tally between two names.</summary>
        public static void CountTeams(bool won)
        {
            if (!won) return;
            Won++;
            Feats.Add(Feat.Duels);
        }

        /// <summary>A place the challenger has already seen, so that a duel never shows what comes later in the story.</summary>
        public static string PickArena()
        {
            StagesState stages = Game.Save.stagesState;
            List<string> known = new List<string>();
            foreach (StageDataStru stage in stages.stagesData.Data.Values)
                if (stage.Combat && !stage.StoryBoss && stages.State.ContainsKey(stage.Id) && stages.GetState(stage.Id) == StageState.Complete) known.Add(stage.Id);
            return known.Count == 0 ? "Combat1" : known[Random.Range(0, known.Count)];
        }
    }

    /// <summary>The opponent in a duel. The game only lets a hero aim at enemies, so here the other player's hero is one.</summary>
    public class Rival : FighterEnemy
    {
        public PlayerInfo Player;
        /// <summary>The power of the three parts of the Omnisoul attack, which the game works out for our own hero only.</summary>
        public float[] Omnisoul;

        public override float HealthPoint { get { return Mathf.Max(1f, Player.MaxHp); } }
        public override float Power { get { return 0f; } }
        public override Resistance Resistance { get { return RemoteHero.None; } }

        public override void SetFighter(Vector3 pos)
        {
            base.SetFighter(pos);
            name = "Rival " + Player.Id;
            initState();
            Puppet.Dress(this, Player, -1);
        }

        public override TurnInfo executeTurn()
        {
            return new TurnInfo();
        }

        public override void Disappear()
        {
        }

        /// <summary>Like the death of any fighter, but without the loot, the experience and the entry in the museum that enemies give.</summary>
        public override void Die()
        {
            Fight fight = Battle.Current;
            if (fight == null || !fight.AllowDeath(this)) return;
            Deactivate();
            DOTween.Kill(DelayedCall);
            IsGone = false;
            Status.Stop();
            ResetState();
            State.Dead = true;
            Anim.Play("die", false);
            ActionManager.EndActionIfActing();
            fight.RivalDown(this);
        }
    }

    public partial class Fight
    {
        private const int CalmRounds = 6;
        private const float ExtraPerRound = 0.25f;

        private int myTurns;
        private readonly List<Rival> rivals = new List<Rival>();
        private string rivalName;
        private readonly Dictionary<byte, int> sides = new Dictionary<byte, int>();
        /// <summary>In a duel of teams: whose turn comes after whose, and how far we are.</summary>
        private readonly List<byte> order = new List<byte>();
        private int turn;
        /// <summary>The other player lost their connection, so nobody won.</summary>
        private bool noContest;

        public bool Duel { get { return Setup.Duel; } }
        /// <summary>A duel of two against two.</summary>
        public bool Teams { get { return Setup.Teams > 0; } }
        public string RivalName { get { return rivalName; } }
        public bool WonDuel { get; private set; }

        /// <summary>After a few rounds every hit hurts more and more, so a duel between two shield bearers ends as well.</summary>
        public float DuelPower { get { return 1f + Mathf.Max(0, myTurns - CalmRounds) * ExtraPerRound; } }

        /// <summary>Worked out once at the start, because places become empty when somebody leaves. The challenged side strikes first.</summary>
        private void MakeSides()
        {
            if (!Duel) return;
            for (int i = 0; i < Setup.Party.Count; i++) sides[Setup.Party[i]] = Teams ? i / Setup.Teams : i;
            for (int i = 0; i < Setup.Teams; i++)
            {
                if (i + Setup.Teams < Setup.Party.Count) order.Add(Setup.Party[i + Setup.Teams]);
                order.Add(Setup.Party[i]);
            }
        }

        private bool OnOurSide(byte id)
        {
            int ours, theirs;
            return !Duel || sides.TryGetValue(Session.Me, out ours) && sides.TryGetValue(id, out theirs) && ours == theirs;
        }

        private string OurNames
        {
            get
            {
                string names = "";
                foreach (byte id in Party) if (OnOurSide(id)) names += (names.Length > 0 ? " & " : "") + (id == Session.Me ? HeroState.Name : Session.NameOf(id));
                return names;
            }
        }

        private void PlaceRivals(CombatManager m, DiContainer di, Transform container, CombatUI ui)
        {
            m.enemiesPool = new List<FighterEnemy>();
            m.Enemies = new List<FighterEnemy>();
            List<byte> there = Party.FindAll(id => !OnOurSide(id));
            foreach (byte id in there)
            {
                PlayerInfo info = Session.Get(id);
                if (info == null || info.Skin == null) continue;
                int place = rivals.Count;
                Rival rival = di.InstantiateComponentOnNewGameObject<Rival>();
                rival.Player = info;
                rivalName += (place > 0 ? " & " : "") + info.Name;
                rival.SetFighterUI(ui.EnemiesUI[place]);
                rival.SetFighter(m.settings.EnemyPos(there.Count, place));
                rival.Display.Set(container);
                rival.UI.Display.SetPos(m.settings.EnemyUIpose(there.Count, place));
                rival.Anim.SortOrderOrigin = 4 + place * 5;
                rivals.Add(rival);
                puppets[id] = rival;
                m.enemiesPool.Add(rival);
                m.Enemies.Add(rival);
            }
        }

        private void StartDuel()
        {
            if (Over || Manager == null) return;
            if (rivals.Count == 0) { Over = true; sentAway = true; return; } // The other player left while the arena was loading.
            Manager.waveRunning = true;
            Manager.allyTurnIndex = IsLeader ? 1 : 0; // Whoever was challenged strikes first.
            Manager.targetControler.start(Manager.Enemies);
            waitingForWave = true;
            LocalWaveReady();
        }

        private void NextInDuel()
        {
            if (Teams) turn++;
            else Manager.allyTurnIndex = 0;
        }

        /// <summary>The teams take turns, and the fallen are passed over.</summary>
        private void DoTeamTurn()
        {
            CombatManager m = Manager;
            if (m.heroControler.CheckTotalPriority()) return;
            foreach (byte id in new List<byte>(wantsPriority))
            {
                wantsPriority.Remove(id);
                if (BodyOf(id) == null) continue;
                GiveTurn(id, true);
                return;
            }
            for (int i = 0; i < order.Count; i++, turn++)
            {
                byte id = order[turn % order.Count];
                if (BodyOf(id) == null) continue;
                if (id != Session.Me) { GiveTurn(id, false); return; }
                if (!Hero.TryExecuteTurn().CountAsTurn) return;
                m.heroControler.CountTurn();
                myTurns++;
                turn++;
                return;
            }
        }

        private void DoDuelTurn()
        {
            if (Teams) { DoTeamTurn(); return; }
            CombatManager m = Manager;
            if (m.heroControler.CheckTotalPriority()) return;
            byte other = rivals[0].Player.Id;
            if (wantsPriority.Remove(other)) { GiveTurn(other, true); return; }
            if (m.allyTurnIndex != 0) { GiveTurn(other, false); return; }
            if (!Hero.TryExecuteTurn().CountAsTurn) return;
            m.heroControler.CountTurn();
            myTurns++;
            m.allyTurnIndex = 1;
        }

        /// <summary>The hit gets stronger in the middle of the attack, when the player presses the button for a super critical in time.</summary>
        public void SendBoost(FighterAction action)
        {
            Announce(Msg.Boost, w => w.Write(action.CurrPower));
        }

        private void Boost(byte from, float power)
        {
            Fighter f = Find(from);
            if (f == null || FighterAction.FighterActing != f) return;
            f.ActionManager.CurrPower = power;
            f.ActionManager.SuperCritical = true;
        }

        public void RivalDown(Rival r)
        {
            if (Teams)
            {
                Manager.Enemies.Remove(r);
                Manager.targetControler.SwitchTargetDead(r);
                if (Manager.Enemies.Count > 0) return;
            }
            EndDuel(true);
        }

        private void CountDuel(bool won)
        {
            if (Teams) Duels.CountTeams(won);
            else
            {
                Duels.Count(rivalName, won);
                Cup.OnDuel(rivals[0].Player.Id, won, Built && !Hero.State.Dead ? Hero.HealthPool.Ratio : 0f);
            }
        }

        /// <summary>One side is down, or has run away.</summary>
        public void EndDuel(bool won)
        {
            if (Over) return;
            Over = true;
            WonDuel = won;
            CombatManager m = Manager;
            m.combatEnded = true;
            if (!noContest) CountDuel(won);
            if (won)
            {
                m.actionFx.DecisiveDeath(true);
                Music.PlayBattleEnd(true, StageState.Complete);
                Hero.Status.Stop();
            }
            else foreach (Rival r in rivals) r.Status.Stop();
            DOVirtual.DelayedCall(1f, delegate
            {
                if (m == null || Manager != m || Battle.Current != this) return;
                m.stop();
                foreach (Fighter f in won ? m.Allies : rivals.ConvertAll(r => (Fighter)r)) if (!f.State.Dead) f.Win();
                m.ui.DisplayResult(won, false);
                m.ui.DisplayButtonResult(won);
                m.ui.ButtonContinue.TargetScene = m.ui.ButtonGoMap.TargetScene = Home;
                m.ui.goMapLoc.SetTerm("Combat/Result/To" + Home);
                m.ui.ButtonRetry.Disable(); // It would start an ordinary stage.
            }, false);
        }
    }
}
