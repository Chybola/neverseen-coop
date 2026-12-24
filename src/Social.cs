using System.Collections.Generic;
using System.IO;
using Hero;
using SGlibrary;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>
    /// Messages between the players. Of the ready ones only the number travels, so everyone reads them in their own language.
    /// Written ones arrive as they were typed.
    /// </summary>
    public static class Chat
    {
        public class Line { public string Name, Text; public Color Color; }

        public const int Count = 8, MostLetters = 100;
        private const int Remembered = 20;
        /// <summary>The last messages, the newest at the end.</summary>
        public static readonly List<Line> Lines = new List<Line>();
        /// <summary>Grows with every message, so the window knows when to draw them again.</summary>
        public static int Total { get; private set; }
        private static float quietUntil;

        public static string Phrase(int index)
        {
            switch (index)
            {
                case 0: return Txt.T("Chodź na walkę!", "Come and fight!");
                case 1: return Txt.T("Czekaj na mnie", "Wait for me");
                case 2: return Txt.T("Nie wydawaj złota", "Don't spend the gold");
                case 3: return Txt.T("Idę trenować", "I'm going to train");
                case 4: return Txt.T("Pomocy!", "Help!");
                case 5: return Txt.T("Dobra robota!", "Well done!");
                case 6: return Txt.T("Tak", "Yes");
                default: return Txt.T("Nie", "No");
            }
        }

        public static void Say(int index)
        {
            if (!Session.Active || index < 0 || index >= Count || Time.realtimeSinceStartup < quietUntil) return;
            quietUntil = Time.realtimeSinceStartup + 0.7f;
            Session.Send(Msg.Say, Session.All, w => w.Write((byte)index));
            Show(Session.Me, Phrase(index));
        }

        public static void Write(string text)
        {
            text = Clean(text);
            if (!Session.Active || text.Length == 0) return;
            Session.Send(Msg.Text, Session.All, w => w.Write(text));
            Show(Session.Me, text);
        }

        public static void Read(byte from, BinaryReader r)
        {
            string text = Clean(r.ReadString());
            if (text.Length == 0) return;
            Show(from, text);
            Overlay.Ping();
        }

        /// <summary>One line without anything invisible in it.</summary>
        private static string Clean(string text)
        {
            System.Text.StringBuilder clean = new System.Text.StringBuilder();
            foreach (char c in text)
                if (clean.Length < MostLetters && !char.IsControl(c)) clean.Append(c);
            return clean.ToString().Trim();
        }

        private static void Show(byte from, string text)
        {
            PlayerInfo p = Session.Get(from);
            bool me = from == Session.Me;
            Lines.Add(new Line { Name = Session.NameOf(from), Text = text, Color = p == null ? Ui.Pale : p.Color });
            if (Lines.Count > Remembered) Lines.RemoveAt(0);
            Total++;
            if (Marks.Bubble(from, text) && Battle.On && !Battle.Current.Over) return; // Seen right where the eyes are in a fight.
            Overlay.Toast((me ? Txt.T("Ty", "You") : Session.NameOf(from)) + ": " + text, false, 4f + text.Length / 15f, true);
        }

        public static void Hear(byte from, BinaryReader r)
        {
            int index = r.ReadByte();
            if (index >= Emotes.First) { Emotes.Show(from, index - Emotes.First); return; }
            if (index >= Count) return;
            Show(from, Phrase(index));
            Overlay.Ping();
        }
    }

    /// <summary>
    /// Giving away something from the backpack. The giver has it taken at once and gets it back when the other side has no room,
    /// is not in the game, or leaves before answering.
    /// </summary>
    public static class Gifts
    {
        private class Parcel { public int Number; public byte To; public string Name; public ItemId Item; }

        public static readonly ItemId[] Items = { ItemId.Potion1, ItemId.Potion2, ItemId.Potion3, ItemId.Clover, ItemId.Coupon, ItemId.PetFood };

        private static readonly List<Parcel> underWay = new List<Parcel>();
        private static int counter;

        public static int Mine(ItemId item) { return Game.InWorld ? Game.Save.itemState.Get(item) : 0; }

        public static string NameOf(ItemId item) { return Loc.Get(ItemHelper.GetNameTerm(item)); }

        public static void Give(byte to, ItemId item)
        {
            PlayerInfo p = Session.Get(to);
            if (p == null || !p.HasHero || Mine(item) < 1) return;
            Parcel parcel = new Parcel { Number = ++counter, To = to, Name = p.Name, Item = item };
            underWay.Add(parcel);
            Game.Save.itemState.Decrease(item);
            Session.Send(Msg.Gift, to, w => { w.Write(parcel.Number); w.Write((byte)item); });
        }

        public static void Handle(Msg type, byte from, BinaryReader r)
        {
            int number = r.ReadInt32();
            if (type == Msg.Gift)
            {
                ItemId item = (ItemId)r.ReadByte();
                bool taken = System.Array.IndexOf(Items, item) >= 0 && Game.InWorld && !Game.Save.itemState.IsMaxed(item);
                if (taken)
                {
                    Game.Save.itemState.Acquire(item);
                    Overlay.Toast(Session.NameOf(from) + Txt.T(" daje Ci prezent: ", " gives you a present: ") + NameOf(item), false);
                    Overlay.Ping();
                }
                Session.Send(Msg.GiftAnswer, from, w => { w.Write(number); w.Write(taken); });
                return;
            }
            Parcel parcel = underWay.Find(p => p.Number == number && p.To == from);
            if (parcel == null) return;
            if (r.ReadBoolean())
            {
                underWay.Remove(parcel);
                Overlay.Toast(parcel.Name + Txt.T(" dostaje: ", " gets: ") + NameOf(parcel.Item), false);
            }
            else TakeBack(parcel, parcel.Name + Txt.T(" nie ma miejsca na: ", " has no room for: ") + NameOf(parcel.Item));
        }

        public static void OnPlayerGone(byte id)
        {
            foreach (Parcel p in underWay.FindAll(x => x.To == id)) TakeBack(p, null);
        }

        public static void Reset()
        {
            foreach (Parcel p in new List<Parcel>(underWay)) TakeBack(p, null);
        }

        private static void TakeBack(Parcel parcel, string why)
        {
            underWay.Remove(parcel);
            if (Game.Save != null && Game.SaveLoaded) Game.Save.itemState.Acquire(parcel.Item);
            if (why != null) Overlay.Toast(why, false);
        }
    }

    /// <summary>The best results in the training camp of everybody in the party.</summary>
    public static class Records
    {
        public static readonly MainStats[] Trainings = { MainStats.Melee, MainStats.Range, MainStats.Defense, MainStats.Agility, MainStats.Magic };
        public static readonly MedalId[] Kinds = { MedalId.Combo, MedalId.ComboStar, MedalId.Mission };
        public static readonly int Count = Trainings.Length * Kinds.Length;

        /// <summary>Our results the last time we looked; null right after a hero was loaded.</summary>
        private static int[] mine;
        private static readonly int[] fresh = new int[Count];
        private static readonly string[] keys = Keys();

        private static string[] Keys()
        {
            string[] list = new string[Count];
            for (int i = 0; i < Count; i++) list[i] = Trainings[i % Trainings.Length].ToString() + Kinds[i / Trainings.Length];
            return list;
        }

        public static string TrainingName(int training) { return Loc.Get("HeroStats/Name/" + Trainings[training]); }
        public static string KindName(int kind) { return Loc.Get("Training/" + Kinds[kind]); }

        public static void Forget() { mine = null; }

        public static int[] Look()
        {
            bool same = mine != null;
            for (int i = 0; i < Count; i++)
            {
                fresh[i] = Kinds[i / Trainings.Length] == MedalId.Mission
                    ? Training.MissionState.Instance.GetNum(Trainings[i % Trainings.Length]) : (int)GameStats.Get(keys[i]);
                same &= mine != null && fresh[i] == mine[i];
            }
            if (same) return mine;
            int[] now = (int[])fresh.Clone(), before = mine;
            mine = now;
            if (before != null && Session.Active)
                foreach (PlayerInfo p in Session.Players.Values)
                {
                    if (p.Id == Session.Me || !p.HasHero) continue;
                    int i = Beaten(before, now, p.Records);
                    if (i >= 0) Overlay.Toast(Txt.T("Pobity rekord gracza ", "You beat the record of ") + p.Name + ": " + Describe(i, now[i]), false);
                }
            return now;
        }

        public static void OnNews(PlayerInfo p, int[] before)
        {
            if (mine == null) return;
            int i = Beaten(before, p.Records, mine);
            if (i >= 0) Overlay.Toast(p.Name + Txt.T(" bije Twój rekord: ", " beats your record: ") + Describe(i, p.Records[i]), false);
        }

        /// <summary>Where somebody just overtook a result; -1 when nowhere.</summary>
        private static int Beaten(int[] before, int[] now, int[] target)
        {
            for (int i = 0; i < Count; i++) if (target[i] > 0 && before[i] <= target[i] && now[i] > target[i]) return i;
            return -1;
        }

        private static string Describe(int index, int value)
        {
            return TrainingName(index % Trainings.Length) + ", " + KindName(index / Trainings.Length) + " " + value;
        }
    }
}
