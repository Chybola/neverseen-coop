using System.Collections.Generic;
using Combat;
using DG.Tweening;
using Hero;
using SGlibrary;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>The strike of the whole party, the team boss and what the chosen twists do.</summary>
    public partial class Fight
    {
        /// <summary>So many hits of a combo fill the bar.</summary>
        public const int FullCharge = 12;
        private const float StrikePower = 2.5f, StrikeTakes = 1.9f, StrikeLands = 0.5f, StrikeReach = 3.4f;

        private bool strikeWanted;
        private byte strikeBy = Nobody;
        private int bossRounds, bossUsual, enemyRounds;
        private bool goneAgain;

        /// <summary>How full the bar of the team strike is. The leader counts.</summary>
        public int Charge { get; private set; }
        /// <summary>The leader has it from version 4.0 on.</summary>
        public bool CanStrike
        {
            get
            {
                PlayerInfo p = Session.Get(leader);
                return !Duel && Party.Count > 1 && (IsLeader || p != null && p.Knows(4));
            }
        }
        /// <summary>The next turn of the boss is the big one.</summary>
        public bool BossReady { get; private set; }
        public bool Raging { get; private set; }

        private bool WithBoss { get { return Setup.Mode == Mode.Boss; } }
        /// <summary>A fight that does not belong to a stage on the map, so afterwards we are back where we came from.</summary>
        public bool Elsewhere { get { return Duel || WithBoss; } }

        public bool Allows(ActionId item)
        {
            return !Duel && (item == ActionId.Flute || !Twists.Has(Setup.Twists, Twist.NoPotions));
        }

        // ---------------------------------------------------------------- the team strike

        private void AddCharge()
        {
            if (!IsLeader || !CanStrike || Charge >= FullCharge) return;
            Charge++;
            TellCharge(Session.All);
        }

        private void TellCharge(byte to) { Tell(to, Word.Charge, w => w.Write((byte)Charge)); }

        /// <summary>Somebody pressed the button. It happens between two turns.</summary>
        public void WantStrike()
        {
            if (!CanStrike || Charge < FullCharge || Over || Returning || Hero.State.Dead) return;
            if (IsLeader) OnStrikeWanted(Session.Me);
            else Tell(leader, Word.WantStrike, w => { });
        }

        private void OnStrikeWanted(byte by)
        {
            if (!IsLeader || strikeWanted || Charge < FullCharge) return;
            strikeWanted = true;
            strikeBy = by;
        }

        /// <summary>Called by the leader when nobody is acting. Returns true when the strike takes the place of a turn.</summary>
        private bool TryStrike()
        {
            if (!strikeWanted) return false;
            strikeWanted = false;
            if (Charge < FullCharge) return false;
            byte by = strikeBy;
            Tell(Session.All, Word.Strike, w => w.Write(by));
            Strike(by);
            nextTurnAt = Time.time + StrikeTakes;
            return true;
        }

        /// <summary>All heroes jump at the enemies at once. Everybody works out what their own hero does.</summary>
        private void Strike(byte by)
        {
            Charge = 0;
            if (!Built || Over || Returning) return;
            Overlay.Toast(Session.NameOf(by) + Txt.T(" daje znak: supercios drużyny!", " gives the signal: team strike!"), false);
            Ui.Play("CriticLoad");
            foreach (byte id in Party)
            {
                Fighter f = Find(id);
                if (f == null || f.State.Dead) continue;
                Vector3 home = f.Display.PosOrigin;
                f.ResetState();
                f.ResetAnim();
                f.transform.DOKill();
                f.transform.DOMove(home + new Vector3(StrikeReach, 0f, 0f), StrikeLands * 0.8f).SetEase(Ease.InBack);
                f.transform.DOMove(home, 0.45f).SetEase(Ease.OutQuad).SetDelay(StrikeLands + 0.55f);
                if (f.Anim.HasAnim("trainAttackMelee3")) DOVirtual.DelayedCall(StrikeLands * 0.7f, delegate
                {
                    if (f != null && !f.State.Dead) f.Anim.Play("trainAttackMelee3", false, f.Idle);
                }, false);
            }
            CombatManager m = Manager;
            DOVirtual.DelayedCall(StrikeLands, delegate { if (m != null && Battle.Current == this) StrikeHits(); }, false);
        }

        private void StrikeHits()
        {
            if (Over) return;
            HeroStats stats = Hero.ActionManager.heroStats;
            float power = Mathf.Round(StrikePower * Mathf.Max(stats.MeleeDmg(), Mathf.Max(stats.MagicDmg(), stats.RangeDmg())));
            foreach (FighterEnemy e in new List<FighterEnemy>(Manager.Enemies))
            {
                if (e.State.Dead || !e.State.Activated) continue;
                Particles.Play(ParticleId.ExplosionFireballMega, e.transform.position, 0f, string.Empty);
                Manager.actionFx.displayHitFx(Combat.HitPower.P6, e, true);
                if (e.Anim.CanBeCut && !e.Status.Manager.Has(StatusId.Shield)) e.Anim.Play(e.GetAnim("getHit"), false, e.idleCheckGone, 1f, true);
                if (Hero.State.Dead) continue;
                e.lastAttacker = Hero;
                e.GetDamage(power, DmgText.SuperCritic);
            }
            Ui.Play("FireballHitMega");
        }

        // ---------------------------------------------------------------- rounds

        /// <summary>All enemies had their turn. Returns true when they start over before the heroes.</summary>
        private bool EnemiesGoAgain()
        {
            if (goneAgain) { goneAgain = false; return false; }
            enemyRounds++;
            goneAgain = Raging || Twists.Has(Setup.Twists, Twist.Fast) && enemyRounds % 2 == 0;
            return goneAgain;
        }

        private void HealEnemies()
        {
            if (!Twists.Has(Setup.Twists, Twist.Healing)) return;
            foreach (FighterEnemy e in Manager.Enemies) if (!e.State.Dead && e.HealthPool.Ratio < 1f) e.GetHeal(Twists.Healed);
        }

        // ---------------------------------------------------------------- the team boss

        /// <summary>The leader plays the boss: two usual attacks, then one that hits everybody. Below half of its health it goes twice.</summary>
        public bool BossActs(FighterEnemy e)
        {
            if (!WithBoss || !IsLeader || !e.IsBoss) return false;
            if (bossRounds == 0 && BossReady) bossRounds = TeamBoss.Every - 1; // Taken over from a leader who left: the blow was announced.
            if (!goneAgain) bossRounds++;
            bool big = !goneAgain && bossRounds % TeamBoss.Every == 0;
            if (!Raging && e.HealthPool.Ratio <= TeamBoss.RageAt)
            {
                Raging = true;
                e.Status.AddStatus(new Status(StatusId.Strong, 4), 0f);
                ShowRage();
            }
            BossReady = (bossRounds + 1) % TeamBoss.Every == 0;
            TellBoss(Session.All);
            e.ActionManager.Do(TeamBoss.Action(e.Id, big, big ? 0 : bossUsual++));
            return true;
        }

        /// <summary>A stun of the boss costs a hero one turn, or the whole party would lie there most of the time.</summary>
        public int StunFor(Fighter target, Status status)
        {
            return WithBoss && status.Id == StatusId.Stun && !(target is FighterEnemy) ? 1 : status.Duration;
        }

        private void TellBoss(byte to) { Tell(to, Word.Boss, w => { w.Write(BossReady); w.Write(Raging); }); }

        private void ShowRage()
        {
            if (!Built || Manager.Enemies == null || Manager.Enemies.Count == 0) return;
            Overlay.Toast(Txt.T("Boss wpada w szał i atakuje dwa razy!", "The boss flies into a rage and attacks twice!"), true);
            FighterEnemy e = Manager.Enemies[0];
            e.Anim.PulseAllSlot(new Color(1f, 0.25f, 0.1f), 0.8f, 0.9f);
            Manager.actionFx.displayHitFx(Combat.HitPower.P6);
        }

        private void GrowBoss()
        {
            if (!WithBoss || Manager.Enemies.Count == 0) return;
            FighterEnemy e = Manager.Enemies[0];
            e.transform.localScale *= TeamBoss.Size;
            Marks.Boss(e, () => e != null && !e.State.Dead && !Over);
        }

        /// <summary>The game's own buttons after the fight would lead to a stage we are not at.</summary>
        public void AfterEnd(bool victory)
        {
            if (!WithBoss) return;
            CombatUI ui = Manager.ui;
            ui.ButtonContinue.TargetScene = ui.ButtonGoMap.TargetScene = Home;
            ui.goMapLoc.SetTerm("Combat/Result/To" + Home);
            ui.ButtonRetry.Disable();
        }

        private void RewardForBoss()
        {
            if (!WithBoss) return;
            Feats.Add(Feat.Bosses);
            Prizes.Experience(TeamBoss.PartOfLevel);
            if (IsLeader) Prizes.Gold(TeamBoss.Battles * Danger.Reward(Setup.Danger) * Twists.Reward(Setup.Twists));
            Overlay.Toast(Txt.T("Boss pokonany! Dodatkowe złoto i 30% poziomu dla każdego.", "The boss is beaten! Extra gold and 30% of a level for each of you."), false, 7f);
        }
    }
}
