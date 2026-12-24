using System.Collections.Generic;
using System.IO;
using SGlibrary;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>
    /// Before somebody spends a big part of the shared gold, the others are asked. The purchase is stopped once, and after a yes the same
    /// click goes through. Silence means yes. The host decides whether there are votes; friends with older versions are not asked.
    /// </summary>
    public static class Votes
    {
        private enum Word : byte { Ask, Answer, Cancel }

        private const float Part = 0.5f, TimeToVote = 20f, YesLasts = 90f, NoLasts = 15f;
        private const int Battles = 3;

        private static readonly Dictionary<byte, bool?> answers = new Dictionary<byte, bool?>();
        private static int counter, id;
        private static float price, deadline, allowed, allowedUntil, refusedUntil;

        /// <summary>We asked and wait for the others.</summary>
        public static bool Running { get { return answers.Count > 0; } }

        /// <summary>Somebody asks us.</summary>
        public static bool Asked { get; private set; }
        public static byte Asker { get; private set; }
        public static int AskedPrice { get; private set; }
        private static int askedId;
        private static float askedUntil;

        public static void Reset()
        {
            answers.Clear();
            allowed = refusedUntil = 0f;
            Asked = false;
        }

        /// <summary>Only what costs at least half of the purse, and more than a few fights bring.</summary>
        private static bool IsBig(float cost)
        {
            return cost >= Game.Save.money.Value * Part && cost >= Prizes.Battle * Battles;
        }

        /// <summary>Called for every purchase that we could pay. False stops it.</summary>
        public static bool MayBuy(float cost)
        {
            if (!Session.Active || !Rules.AskSpending || !Game.InWorld || cost > Game.Save.money.Value || !IsBig(cost)) return true;
            float now = Time.realtimeSinceStartup;
            if (cost <= allowed && now < allowedUntil) { allowed = 0f; return true; }
            if (Running) { Overlay.Toast(Txt.T("Drużyna jeszcze głosuje", "Your party is still voting"), false); return false; }
            if (now < refusedUntil) { Overlay.Toast(Txt.T("Drużyna przed chwilą powiedziała nie", "Your party just said no"), false); return false; }
            foreach (PlayerInfo p in Session.Players.Values) if (p.Id != Session.Me && p.HasHero && p.Knows(4) && !p.Away) answers[p.Id] = null;
            if (answers.Count == 0) return true;
            id = (Session.Me + 1) * 100000 + ++counter;
            price = cost;
            deadline = now + TimeToVote;
            foreach (byte player in new List<byte>(answers.Keys)) Session.Send(Msg.Vote, player, w => { w.Write((byte)Word.Ask); w.Write(id); w.Write(cost); });
            Overlay.Toast(Txt.T("To duży wydatek. Pytam drużynę o zgodę…", "That is a lot of gold. Asking your party…"), false, 6f);
            return false;
        }

        public static void Answer(bool yes)
        {
            if (!Asked) return;
            Asked = false;
            int about = askedId;
            Session.Send(Msg.Vote, Asker, w => { w.Write((byte)Word.Answer); w.Write(about); w.Write(yes); });
        }

        public static void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (Asked && now > askedUntil) Asked = false;
            if (!Running) return;
            if (!Game.InWorld) { Stop(); return; }
            int no = 0;
            bool waiting = false;
            foreach (bool? a in answers.Values) if (!a.HasValue) waiting = true; else if (!a.Value) no++;
            bool refused = no * 2 > answers.Count;
            if (waiting && !refused && now < deadline) return;
            Stop();
            if (refused)
            {
                refusedUntil = now + NoLasts;
                Overlay.Toast(Txt.T("Drużyna mówi nie: zostawcie to złoto", "Your party says no: keep that gold"), true, 6f);
                return;
            }
            allowed = price;
            allowedUntil = now + YesLasts;
            Overlay.Toast(Txt.T("Drużyna się zgadza! Kliknij jeszcze raz, żeby kupić.", "Your party agrees! Click again to buy."), false, 8f);
            Overlay.Ping();
        }

        /// <summary>Whoever has not answered yet does not have to any more.</summary>
        private static void Stop()
        {
            foreach (KeyValuePair<byte, bool?> a in answers) if (!a.Value.HasValue) Session.Send(Msg.Vote, a.Key, w => { w.Write((byte)Word.Cancel); w.Write(id); });
            answers.Clear();
        }

        public static void OnPlayerGone(byte player)
        {
            answers.Remove(player);
            if (Asked && Asker == player) Asked = false;
        }

        public static void Handle(byte from, BinaryReader r)
        {
            Word word = (Word)r.ReadByte();
            int about = r.ReadInt32();
            switch (word)
            {
                case Word.Ask:
                    Asked = true;
                    Asker = from;
                    askedId = about;
                    AskedPrice = Mathf.RoundToInt(r.ReadSingle());
                    askedUntil = Time.realtimeSinceStartup + TimeToVote;
                    if (!Game.InWorld || (Battle.On && !Battle.Current.Over)) Answer(true); // A fight is no time for questions.
                    else Overlay.Ping();
                    break;
                case Word.Answer:
                    if (about == id && answers.ContainsKey(from)) answers[from] = r.ReadBoolean();
                    break;
                case Word.Cancel:
                    if (Asked && Asker == from && askedId == about) Asked = false;
                    break;
            }
        }
    }

    /// <summary>What gold and experience are worth at the point of the story where the party is.</summary>
    public static class Prizes
    {
        /// <summary>What the game pays for a fight that was won.</summary>
        public static float Battle
        {
            get
            {
                Map.StagesState stages = Game.Save.stagesState;
                resources.MoneySettings prices = Game.Resolve<resources.MoneySettings>();
                return prices == null ? 0f : prices.BattleWon.Get(stages.TotalCombatCompleted, stages.stagesData.TotalNbCombat);
            }
        }

        public static void Gold(float battles) { if (Game.InWorld) Game.Save.money.Increase(Mathf.Ceil(Battle * battles)); }

        /// <summary>The same part of a level for everybody, whatever their home is worth.</summary>
        public static void Experience(float partOfLevel)
        {
            if (!Game.InWorld) return;
            resources.XpHero xp = Game.Save.xpHero;
            xp.Increase(Mathf.Ceil(xp.Needed * partOfLevel / xp.increaseCoef));
        }
    }
}
