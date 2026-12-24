using System;
using System.Collections.Generic;
using System.IO;
using Combat;
using DG.Tweening;
using Hero;
using SGlibrary;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>Helping a fallen friend up, and counting who did what.</summary>
    public partial class Fight
    {
        public class Score { public string Name; public float Damage; public int Kills, Evades; }

        private const float RaisedHealth = 0.4f;

        /// <summary>By player; the pet has its own line. Everybody counts from the same messages and so comes to the same result.</summary>
        public readonly SortedDictionary<byte, Score> Scores = new SortedDictionary<byte, Score>();
        private readonly Dictionary<Fighter, byte> burnedBy = new Dictionary<Fighter, byte>(), poisonedBy = new Dictionary<Fighter, byte>();
        private Fighter lastActor;
        private readonly HashSet<byte> haveRaised = new HashSet<byte>();
        private byte raising = Nobody;
        /// <summary>Those who borrow the movement of a spell to help somebody up.</summary>
        private readonly HashSet<Fighter> helping = new HashSet<Fighter>();

        // ---------------------------------------------------------------- who did what

        private byte WhoIs(Fighter f)
        {
            return f is FighterHero ? Session.Me : f is FighterPet ? PetId : Nobody;
        }

        private byte CreditFor(Fighter target, float value, DmgText type)
        {
            if (type != DmgText.Dot) return WhoIs(target.lastAttacker);
            byte who;
            return (Mathf.Approximately(value, target.Status.burnDmg) ? burnedBy : poisonedBy).TryGetValue(target, out who) ? who : Nobody;
        }

        private void RememberStatus(Fighter target, StatusId status, byte who)
        {
            if (status == StatusId.Burn) burnedBy[target] = who;
            else if (status == StatusId.Poison) poisonedBy[target] = who;
        }

        private void Credit(byte who, float damage, bool kill, Fighter enemy)
        {
            if (kill) CountKill(who, enemy);
            if (who == Nobody || Over && !kill && damage <= 0f) return;
            Score score = ScoreOf(who);
            score.Damage += damage;
            if (kill) score.Kills++;
        }

        private Score ScoreOf(byte who)
        {
            Score score;
            if (!Scores.TryGetValue(who, out score))
                Scores[who] = score = new Score { Name = who == PetId ? Txt.T("Zwierzak", "Pet") : Session.NameOf(who) };
            return score;
        }

        // ---------------------------------------------------------------- helping a friend up

        /// <summary>The fallen friend our hero could help up now, or null.</summary>
        public PlayerInfo Fallen
        {
            get
            {
                if (!Built || Over || Duel || Twists.Has(Setup.Twists, Twist.NoHelp) || Returning || Hero == null || Hero.State.Dead || haveRaised.Contains(Session.Me)) return null;
                foreach (byte id in Party)
                {
                    Fighter f;
                    if (id != Session.Me && puppets.TryGetValue(id, out f) && f.State.Dead) return Puppet.PlayerOf(f);
                }
                return null;
            }
        }

        /// <summary>We chose to help, and it happens as soon as it is our turn.</summary>
        public bool Raising { get { return raising != Nobody; } }

        public void ToggleRaise()
        {
            PlayerInfo fallen = Fallen;
            raising = Raising || fallen == null ? Nobody : fallen.Id;
        }

        /// <summary>Called instead of an ordinary turn of our hero. Returns false when there is nobody to help.</summary>
        public bool TakeTurnToRaise()
        {
            if (!Raising) return false;
            byte id = raising;
            raising = Nobody;
            Fighter f = Find(id);
            if (f == null || !f.State.Dead || !Party.Contains(id) || haveRaised.Contains(Session.Me)) return false;
            Announce(Msg.Raise, w => w.Write(id));
            ShowRaise(Session.Me, id);
            return true;
        }

        private void ShowRaise(byte by, byte who)
        {
            haveRaised.Add(by);
            if (by == Session.Me) Feats.Add(Feat.Raises);
            Fighter helper = Find(by), fallen = Find(who);
            if (Over || fallen == null || !fallen.State.Dead) return;
            if (helper != null && !helper.State.Dead)
            {
                helping.Add(helper);
                helper.Anim.Play(helper.GetAnim("cast"), false, helper.Idle);
            }
            Revive(fallen, fallen.HealthPool.Max * RaisedHealth);
            fallen.ActionManager.Fx.Property(PropId.Heal, fallen);
            fallen.TextDisplayer.Heal(fallen.AbovePos, fallen.HealthPool.Curr);
            Sfx.Play("Rewards1", 1.5f);
            Overlay.Toast(who == Session.Me
                ? Session.NameOf(by) + Txt.T(" stawia Cię na nogi!", " helps you up!")
                : Session.NameOf(who) + Txt.T(" znowu walczy!", " is back on their feet!"), false);
        }

        private void Revive(Fighter f, float health)
        {
            f.State.Dead = false;
            f.State.Activated = true;
            f.IsGone = false;
            f.enabled = true;
            f.transform.DOKill();
            f.transform.position = f.Display.PosOrigin;
            f.Status.Reset();
            f.HealthPool.Curr = Mathf.Clamp(health, 1f, f.HealthPool.Max);
            f.Idle();
            f.SetSortingOrder(f.Anim.SortOrderOrigin);
            LineUp(f);
        }

        /// <summary>Puts a fighter back into the row at its own place, and moves the turn counter along.</summary>
        private void LineUp(Fighter f)
        {
            List<Fighter> allies = Manager.Allies;
            if (allies.Contains(f)) return;
            int index = 0;
            while (index < allies.Count && SlotOf(allies[index]) < SlotOf(f)) index++;
            allies.Insert(index, f);
            if (index <= Manager.allyTurnIndex) Manager.allyTurnIndex++;
        }

        private int SlotOf(Fighter f)
        {
            return f is FighterPet ? int.MaxValue : Setup.Party.IndexOf(IdOf(f));
        }
    }
}
