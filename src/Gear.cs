using System;
using System.Collections.Generic;
using System.IO;
using Hero;
using SGlibrary;
using SGlibrary.Animation;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>Handing over a piece of equipment. Like a gift, it comes back when the other side cannot take it. Needs version 4.0 on both sides.</summary>
    public static class Gear
    {
        private class Parcel { public int Number; public byte To; public string Name, Id; public int Level, Rarity; }

        private enum Word : byte { Give, Answer }

        private static readonly List<Parcel> underWay = new List<Parcel>();
        private static int counter;

        private static Dictionary<string, EquipmentPieceState> Pieces { get { return Game.Save.equipmentState.State; } }

        public static string NameOf(string id)
        {
            string name = Loc.Get(EquipmentHelper.GetNameTerm(id));
            if (!string.IsNullOrEmpty(name)) return name;
            SetId set = EquipmentHelper.GetSet(id); // Helmets, armour and shields only have the name of their set.
            return Loc.Get(EquipmentHelper.GetSetNameTerm(set)) + ": " + Loc.Get(EquipmentHelper.GetPartNameTerm(id.Substring(0, id.Length - set.ToString().Length)));
        }

        public static Sprite Picture(string id)
        {
            SetId set = EquipmentHelper.GetSet(id);
            return EquipmentHelper.GetSprite(id.Substring(0, id.Length - set.ToString().Length), set);
        }

        /// <summary>What we own but do not wear, the best first. Everybody keeps the simple things they began with.</summary>
        public static List<string> Spare()
        {
            List<string> list = new List<string>();
            if (!Game.InWorld) return list;
            foreach (KeyValuePair<string, EquipmentPieceState> piece in Pieces)
                if (piece.Value.Owned && piece.Key != HeroSkinDefault.DefaultWeapon && EquipmentHelper.GetSet(piece.Key) != SetId.Basic && !Worn(piece.Key)) list.Add(piece.Key);
            list.Sort(delegate(string a, string b)
            {
                int level = Pieces[b].Level.CompareTo(Pieces[a].Level);
                return level != 0 ? level : string.CompareOrdinal(a, b);
            });
            return list;
        }

        public static int LevelOf(string id) { return Pieces[id].Level; }

        private static bool Worn(string id)
        {
            foreach (SlotState slot in Game.Save.heroSkin.SlotState.Values)
                if (Same(slot.attachment, id) || Same(slot.defaultAttachment, id) || Same(slot.previousAttachment, id)) return true;
            return false;
        }

        /// <summary>A shield is drawn in two halves that have names of their own.</summary>
        private static bool Same(string attachment, string id)
        {
            return attachment != null && (attachment == id || attachment.Replace("ShieldFront", "Shield").Replace("ShieldBack", "Shield") == id);
        }

        public static void Give(byte to, string id)
        {
            PlayerInfo p = Session.Get(to);
            if (p == null || !p.HasHero || !p.Knows(4) || !Spare().Contains(id)) return;
            EquipmentPieceState piece = Pieces[id];
            Parcel parcel = new Parcel { Number = ++counter, To = to, Name = p.Name, Id = id, Level = piece.Level, Rarity = piece.Rarity };
            underWay.Add(parcel);
            piece.Owned = piece.IsNew = false;
            Session.Send(Msg.Gear, to, w => { w.Write((byte)Word.Give); w.Write(parcel.Number); w.Write(id); w.Write(parcel.Level); w.Write(parcel.Rarity); });
        }

        public static void Handle(byte from, BinaryReader r)
        {
            Word word = (Word)r.ReadByte();
            int number = r.ReadInt32();
            if (word == Word.Give)
            {
                string id = r.ReadString();
                int level = r.ReadInt32(), rarity = r.ReadInt32();
                bool taken = Game.InWorld && Pieces.ContainsKey(id) && !Pieces[id].Owned;
                if (taken)
                {
                    Receive(id, level, rarity, true);
                    Overlay.Toast(Session.NameOf(from) + Txt.T(" daje Ci ekwipunek: ", " gives you equipment: ") + NameOf(id), false, 7f);
                    Overlay.Ping();
                }
                Session.Send(Msg.Gear, from, w => { w.Write((byte)Word.Answer); w.Write(number); w.Write(taken); });
                return;
            }
            Parcel parcel = underWay.Find(p => p.Number == number && p.To == from);
            if (parcel == null) return;
            if (!r.ReadBoolean()) { TakeBack(parcel, parcel.Name + Txt.T(" nie może tego wziąć albo już to ma: ", " cannot take this or already has it: ") + NameOf(parcel.Id)); return; }
            underWay.Remove(parcel);
            Overlay.Toast(parcel.Name + Txt.T(" dostaje: ", " gets: ") + NameOf(parcel.Id), false);
        }

        private static void Receive(string id, int level, int rarity, bool isNew)
        {
            EquipmentPieceState piece = Pieces[id];
            piece.Level = Math.Max(piece.Level, level);
            piece.Rarity = Math.Max(piece.Rarity, rarity);
            Game.Save.equipmentState.Unlock(id, isNew);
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
            if (Game.Save != null && Game.SaveLoaded) Receive(parcel.Id, parcel.Level, parcel.Rarity, false);
            if (why != null) Overlay.Toast(why, false);
        }
    }
}
