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
    /// <summary>Puts a copy of a hero from the single-player saves into a free co-op slot. The single-player files are only ever read.</summary>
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

        public static readonly List<Entry> Found = new List<Entry>();

        /// <summary>The first co-op slot without a hero, or -1. A hero that is there already never gets replaced.</summary>
        public static int FreeSlot
        {
            get
            {
                for (int i = 0; i < SaveProfile.Slots; i++) if (!SaveSystem.SlotExists(i)) return i;
                return -1;
            }
        }

        /// <summary>Looks through the single-player saves.</summary>
        public static void Search()
        {
            Found.Clear();
            for (int i = 0; i < SaveProfile.Slots; i++)
            {
                try
                {
                    string data = SaveProfile.ReadSolo(i);
                    if (data.Length > 0) Found.Add(Read(data, i));
                }
                catch (Exception e) { Plugin.Log.LogWarning("Solo slot " + i + " cannot be read: " + e.Message); }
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
                SaveProfile.Put(slot, withIsland ? entry.Data : WithoutIsland(entry.Data));
                if (SaveProfile.Readable(slot)) return true;
                SaveSystem.CleanSlot(slot);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Taking a solo hero failed: " + e); }
            return false;
        }

        private static string WithoutIsland(string data)
        {
            JsonData save = JsonMapper.ToObject(data);
            IDictionary parts = save;
            foreach (string part in island) if (save.Keys.Contains(part)) parts.Remove(part);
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
