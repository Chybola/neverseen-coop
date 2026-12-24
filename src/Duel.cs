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
            fight.EndDuel(true);
        }
    }

    public partial class Fight
    {
        private const int CalmRounds = 6;
        private const float ExtraPerRound = 0.25f;

        private int myTurns;
        private Rival rival;
        private string rivalName;
        /// <summary>The other player lost their connection, so nobody won.</summary>
        private bool noContest;

        public bool Duel { get { return Setup.Duel; } }
        public string RivalName { get { return rivalName; } }
        public bool WonDuel { get; private set; }

        /// <summary>After a few rounds every hit hurts more and more, so a duel between two shield bearers ends as well.</summary>
        public float DuelPower { get { return 1f + Mathf.Max(0, myTurns - CalmRounds) * ExtraPerRound; } }

        private void PlaceRival(CombatManager m, DiContainer di, Transform container, CombatUI ui)
        {
            m.enemiesPool = new List<FighterEnemy>();
            m.Enemies = new List<FighterEnemy>();
            foreach (byte id in Party)
            {
                PlayerInfo info = Session.Get(id);
                if (id == Session.Me || info == null || info.Skin == null) continue;
                rival = di.InstantiateComponentOnNewGameObject<Rival>();
                rival.Player = info;
                rivalName = info.Name;
                rival.SetFighterUI(ui.EnemiesUI[0]);
                rival.SetFighter(m.settings.EnemyPos(1, 0));
                rival.Display.Set(container);
                rival.UI.Display.SetPos(m.settings.EnemyUIpose(1, 0));
                rival.Anim.SortOrderOrigin = 4;
                puppets[id] = rival;
                m.enemiesPool.Add(rival);
                m.Enemies.Add(rival);
            }
        }

        private void StartDuel()
        {
            if (Over || Manager == null) return;
            if (rival == null) { Over = true; sentAway = true; return; } // The other player left while the arena was loading.
            Manager.waveRunning = true;
            Manager.allyTurnIndex = IsLeader ? 1 : 0; // Whoever was challenged strikes first.
            Manager.targetControler.start(Manager.Enemies);
            waitingForWave = true;
            LocalWaveReady();
        }

        private void DoDuelTurn()
        {
            CombatManager m = Manager;
            if (m.heroControler.CheckTotalPriority()) return;
            byte other = rival.Player.Id;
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

        /// <summary>One of the two heroes is down, or the other player ran away.</summary>
        public void EndDuel(bool won)
        {
            if (Over) return;
            Over = true;
            WonDuel = won;
            CombatManager m = Manager;
            m.combatEnded = true;
            if (!noContest) Duels.Count(rivalName, won);
            if (won)
            {
                m.actionFx.DecisiveDeath(true);
                Music.PlayBattleEnd(true, StageState.Complete);
                Hero.Status.Stop();
            }
            else if (rival != null) rival.Status.Stop();
            DOVirtual.DelayedCall(1f, delegate
            {
                if (m == null || Manager != m || Battle.Current != this) return;
                m.stop();
                if (won) Hero.Win();
                else if (rival != null) rival.Win();
                m.ui.DisplayResult(won, false);
                m.ui.DisplayButtonResult(won);
                m.ui.ButtonContinue.TargetScene = m.ui.ButtonGoMap.TargetScene = Home;
                m.ui.goMapLoc.SetTerm("Combat/Result/To" + Home);
                m.ui.ButtonRetry.Disable(); // It would start an ordinary stage.
            }, false);
        }
    }
}
