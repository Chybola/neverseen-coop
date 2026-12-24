using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AnimationSpine;
using LitJson;
using SGlibrary;
using SGlibrary.Animation;
using resources;
using system;

namespace NeverseenCoop
{
    /// <summary>
    /// Copies a hero from the single-player saves into a free co-op slot, or the other way round. The hero stays where they were,
    /// and a slot that has a hero in it is never written to.
    /// </summary>
    public static class SoloHeroes
    {
        public class Entry
        {
            /// <summary>Name, level and looks, as our windows show them.</summary>
            public PlayerInfo Hero;
            public string Played;
            /// <summary>The whole save.</summary>
            public string Data;
        }

        /// <summary>Everything in a save that belongs to the island and not to the hero. What is missing starts like in a new game.</summary>
        private static readonly string[] island =
        {
            "homeState", "stagesState", "townState", "trainingCampLevel", "trainingUnlocked", "moneyValue", "museumStash", "mercState",
            "endlessStageIndex", "endlessStageIndexNew", "npcDialogQueued", "npcDialogSaid", "mapLocation"
        };

        /// <summary>What must not get from co-op into the single-player game: our own notes, and the endless stages, because the game puts those into the online ranking.</summary>
        private static readonly string[] onlyCoop = { Feats.Key, "endlessStageIndex", "endlessStageIndexNew" };

        public static readonly List<Entry> Found = new List<Entry>();
        /// <summary>From co-op to the single-player game.</summary>
        public static bool ToSolo { get; private set; }

        /// <summary>The first slot without a hero on the other side, or -1. One that cannot be read counts as taken.</summary>
        public static int FreeSlot
        {
            get
            {
                for (int i = 0; i < SaveProfile.Slots; i++)
                    try { if ((ToSolo ? SaveProfile.ReadSolo(i) : SaveProfile.ReadCoop(i)).Length == 0) return i; }
                    catch (Exception) { }
                return -1;
            }
        }

        /// <summary>Looks through the saves of one side.</summary>
        public static void Search(bool toSolo)
        {
            ToSolo = toSolo;
            Found.Clear();
            for (int i = 0; i < SaveProfile.Slots; i++)
            {
                try
                {
                    string data = toSolo ? SaveProfile.ReadCoop(i) : SaveProfile.ReadSolo(i);
                    if (data.Length > 0) Found.Add(Read(data, i));
                }
                catch (Exception e) { Plugin.Log.LogWarning((toSolo ? "Co-op" : "Solo") + " slot " + i + " cannot be read: " + e.Message); }
            }
        }

        private static Entry Read(string data, int slot)
        {
            JsonData save = JsonMapper.ToObject(data);
            PlayerInfo hero = new PlayerInfo
            {
                Id = (byte)slot, HasHero = true, Name = SaveSystem.parseData<string>("heroName", 0, false, save),
                Level = LevelOf(SaveSystem.parseData<float>("xpValue", 0, false, save)), Skin = new Dictionary<string, SlotState>()
            };
            for (int i = 0; i < save["heroSkin"].Count; i++)
                hero.Skin[SaveSystem.parseData<string>("heroSkin", i, false, save)] = SaveSystem.parseData<SlotState>("heroSkin", i, true, save);
            float seconds = 0f;
            for (int i = 0; i < save["gameStats"].Count; i++)
                if (SaveSystem.parseData<string>("gameStats", i, false, save) == GameStatsId.TotalGameTime.ToString()) seconds = SaveSystem.parseData<float>("gameStats", i, true, save);
            return new Entry { Hero = hero, Data = data, Played = TimeHelper.HMFromSec(seconds) };
        }

        /// <summary>Only the game's own counter knows what a level takes, so it is borrowed for a moment.</summary>
        private static int LevelOf(float value)
        {
            XpHero xp = Game.Save.xpHero;
            float before = xp.value;
            xp.value = value;
            xp.Compute();
            int level = xp.Level;
            xp.value = before;
            xp.Compute();
            return level;
        }

        /// <summary>With the island, or the hero alone on a new one.</summary>
        public static bool Take(Entry entry, bool withIsland)
        {
            if (!SaveProfile.Coop || Game.Scene != ScenesId.MainTitle) return false;
            int slot = FreeSlot;
            if (slot < 0) return false;
            try
            {
                string data = withIsland ? entry.Data : WithoutIsland(entry.Data);
                if (ToSolo) return SaveProfile.PutSolo(slot, Without(data, onlyCoop).ToJson());
                SaveProfile.Put(slot, data);
                if (SaveProfile.Readable(slot)) return true;
                SaveSystem.CleanSlot(slot);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Moving a hero failed: " + e); }
            return false;
        }

        private static JsonData Without(string data, string[] unwanted)
        {
            JsonData save = JsonMapper.ToObject(data);
            IDictionary parts = save;
            foreach (string part in unwanted) if (save.Keys.Contains(part)) parts.Remove(part);
            return save;
        }

        private static string WithoutIsland(string data)
        {
            JsonData save = Without(data, island);
            // The same three buildings and two trainings that everybody has after the tutorial.
            save["townState"] = Open(ScenesId.Map.ToString(), ScenesId.Training.ToString(), ScenesId.Blacksmith.ToString());
            save["trainingUnlocked"] = Open("Melee", "Defense");
            return save.ToJson();
        }

        private static JsonData Open(params string[] names)
        {
            JsonData list = new JsonData();
            foreach (string name in names)
            {
                JsonData entry = new JsonData();
                entry["Key"] = name;
                entry["Value"] = "True";
                list.Add(entry);
            }
            return list;
        }
    }
}
