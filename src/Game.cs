using System;
using System.IO;
using Hero;
using SGlibrary;
using SGlibrary.UI;
using Town;
using Training;
using UnityEngine;
using Zenject;
using heroMenu;
using system;

namespace NeverseenCoop
{
    /// <summary>Access to the game's own services and questions about what the local player is doing.</summary>
    public static class Game
    {
        /// <summary>The game's save manager, which holds every piece of persistent state. Set when the first scene wakes up.</summary>
        public static SaveManager Save;
        public static bool SaveLoaded;

        public static ScenesId Scene
        {
            get { try { return ScenesManager.ActiveScene; } catch (Exception) { return ScenesId.None; } }
        }

        public static T Resolve<T>() where T : class
        {
            return ProjectContext.Instance.Container.TryResolve(typeof(T)) as T;
        }

        /// <summary>A hero is loaded and walking around the island (not in menus, hero creation or the tutorial).</summary>
        public static bool InWorld
        {
            get
            {
                if (Save == null || !SaveLoaded || Tutorial.Running) return false;
                switch (Scene)
                {
                    case ScenesId.None:
                    case ScenesId.BootAudio:
                    case ScenesId.MainTitle:
                    case ScenesId.HeroCreation:
                    case ScenesId.HeroMenu:
                    case ScenesId.Leaderboard:
                    case ScenesId.LogoOnly:
                    case ScenesId.Credits:
                        return false;
                }
                return true;
            }
        }

        /// <summary>Worth asking to join a fight: on the island and not in the middle of another one.</summary>
        public static bool CanBeInvited
        {
            get { return InWorld && !Race.Busy && (Scene != ScenesId.Combat || (Battle.Current != null && Battle.Current.Over)); }
        }

        public static bool NothingOpen
        {
            get { return InWorld && !ScenesManager.Transitioning && !Dialog.Running && !Popup.Running && !PopupChapter.Running; }
        }

        /// <summary>The player could be pulled into a fight right now without losing anything.</summary>
        public static bool CanJoinFight
        {
            get
            {
                if (!NothingOpen) return false;
                if (ButtonBuilding.IsUnlocking || TopMenu.Upgrading) return false;
                // Leaving a training or its results early would throw away the points gained in it.
                if (Scene == ScenesId.Training && (MainTraining.Running || TrainingResult.Running)) return false;
                // On the result screen the chest has to be opened first, or its contents would be lost.
                return Scene != ScenesId.Combat || (Battle.Current != null && Battle.Current.Over && Battle.Current.Manager.ui.ButtonBack.gameObject.activeInHierarchy);
            }
        }

        public static void FillLocalInfo(PlayerInfo info)
        {
            info.Scene = Scene;
            info.InTutorial = Tutorial.Running;
            info.HasHero = InWorld;
            info.CanJoin = CanBeInvited;
            if (!info.HasHero) { Records.Forget(); return; }
            info.Name = HeroState.Name;
            info.Level = Save.xpHero.Level;
            info.MaxHp = HeroStats.Instance.Health();
            info.Skin = Save.heroSkin.SlotState;
            info.DuelsWon = Duels.Won;
            info.LostFight = Battle.On && !Battle.Current.Over ? Battle.Current.LostId : 0;
            info.Records = Records.Look();
        }

        public static void Navigate(ScenesId scene)
        {
            if (HeroMenu.Instance != null && HeroMenu.Instance.isActiveAndEnabled) HeroMenu.Instance.Close();
            MainBase.sceneManager.NavigateTo(scene);
        }
    }

    /// <summary>Co-op heroes live in their own save slots, so the single-player slots are never read or written in co-op.</summary>
    public static class SaveProfile
    {
        public const int Slots = 4;
        private const int Days = 5;
        private static string solo;

        public static bool Coop { get; private set; }
        public static string FolderName = "coop";

        private static string CoopFolder { get { return Path.Combine(Application.persistentDataPath, FolderName); } }

        public static void Use(bool coop)
        {
            if (solo == null) solo = SaveSystem.path;
            if (coop == Coop) return;
            Coop = coop;
            if (coop) Directory.CreateDirectory(CoopFolder);
            SaveSystem.path = coop ? Path.Combine(CoopFolder, "slot") : solo;
            SaveSystem.lastLoadedSlot = -1;
            SaveSystem.jsonData = null;
            Game.SaveLoaded = false;
            if (!coop) return;
            for (int i = 0; i < Slots; i++)
            {
                if (!File.Exists(SaveSystem.path + i)) SaveSystem.CleanSlot(i);
                else if (!Readable(i)) Repair(i);
                else KeepForDays(i);
            }
            SaveSystem.SetCurrentSlot(0);
        }

        /// <summary>Saves the prepared data in one step and keeps the version before it, so a crash never costs more than the last save.</summary>
        public static void Write(int slot)
        {
            if (SaveSystem.buffer.Contains("\"heroName\"")) Feats.Store(); // An emptied slot has neither a hero nor deeds.
            string data = SaveSystem.buffer.Remove(SaveSystem.buffer.Length - 1) + "}";
            SaveSystem.buffer = "{";
            Put(slot, data);
        }

        public static void Put(int slot, string data)
        {
            string path = SaveSystem.path + slot, fresh = path + ".new";
            SaveSystem.lastLoadedSlot = -1;
            File.WriteAllText(fresh, data);
            EncryptionSystem.EncryptFile(fresh);
            if (File.Exists(path)) File.Copy(path, path + ".old", true);
            File.Copy(fresh, path, true);
            File.Delete(fresh);
            written++;
        }

        /// <summary>How many times a co-op slot was saved.</summary>
        private static int written;

        public static string ReadSolo(int slot) { return solo == null ? "" : ReadCopy(solo + slot); }

        public static string ReadCoop(int slot) { return ReadCopy(Path.Combine(CoopFolder, "slot") + slot); }

        /// <summary>What is in a save, or nothing. The game would write such a file again just to read it, so only a copy is opened.</summary>
        private static string ReadCopy(string save)
        {
            if (!File.Exists(save)) return "";
            Directory.CreateDirectory(CoopFolder);
            string copy = Path.Combine(CoopFolder, "reading");
            try
            {
                File.Copy(save, copy, true);
                if (new FileInfo(copy).Length == 0) return "";
                string data = File.ReadAllText(copy);
                if (data.StartsWith("{\"")) return data;
                EncryptionSystem.DecryptFile(copy);
                return File.ReadAllText(copy);
            }
            finally { File.Delete(copy); }
        }

        /// <summary>Puts a hero into a single-player slot, but only into an empty one.</summary>
        public static bool PutSolo(int slot, string data)
        {
            if (solo == null || ReadSolo(slot).Length > 0) return false;
            string fresh = Path.Combine(CoopFolder, "writing"), target = solo + slot;
            byte[] before = File.Exists(target) ? File.ReadAllBytes(target) : null;
            bool done = false;
            try
            {
                File.WriteAllText(fresh, data);
                EncryptionSystem.EncryptFile(fresh);
                if (ReadCopy(fresh) != data) return false;
                File.Copy(fresh, target, true);
                return done = ReadCopy(target) == data;
            }
            finally
            {
                File.Delete(fresh);
                // The game does not even start with half a save, so nothing of the kind may stay behind.
                if (!done && before != null) File.WriteAllBytes(target, before);
                else if (!done) File.Delete(target);
            }
        }

        public static bool Readable(int slot)
        {
            // Even an empty slot has a few bytes in it.
            if (new FileInfo(SaveSystem.path + slot).Length == 0) return false;
            try { return !SaveSystem.SlotExists(slot) || SaveSystem.getJsonData(slot).Keys.Contains("heroName"); }
            catch (Exception) { return false; }
        }

        /// <summary>The first co-op game of a day puts a copy of every hero aside, for the last five days on which there was one.</summary>
        private static void KeepForDays(int slot)
        {
            try
            {
                if (!SaveSystem.SlotExists(slot)) return;
                string folder = Path.Combine(CoopFolder, "backups"), name = "slot" + slot + "-";
                Directory.CreateDirectory(folder);
                string today = Path.Combine(folder, name + DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
                if (File.Exists(today)) return;
                File.Copy(SaveSystem.path + slot, today);
                string[] all = Directory.GetFiles(folder, name + "????-??-??");
                Array.Sort(all, StringComparer.Ordinal);
                for (int i = 0; i < all.Length - Days; i++) File.Delete(all[i]);
            }
            catch (Exception e) { Plugin.Log.LogWarning("No daily copy of slot " + slot + ": " + e.Message); }
        }

        /// <summary>A damaged slot would break the whole title screen. It is put aside and the version before it comes back.</summary>
        private static void Repair(int slot)
        {
            string path = SaveSystem.path + slot;
            Plugin.Log.LogWarning("Co-op slot " + slot + " is damaged");
            File.Copy(path, path + ".damaged", true);
            foreach (string spare in new[] { path + ".new", path + ".old" })
            {
                if (!File.Exists(spare)) continue;
                File.Copy(spare, path, true);
                if (Readable(slot)) return;
            }
            SaveSystem.CleanSlot(slot);
        }

        /// <summary>In co-op the friends keep what was bought and earned together, so it must not get lost on this side either.</summary>
        public static void SaveBeforeLeaving()
        {
            if (!Coop || !Game.InWorld) return;
            int before = written;
            try { Game.Save.Save(); }
            catch (Exception e)
            {
                // When the game closes, its note "saved" is gone already. The save itself is complete by then.
                if (written == before) Plugin.Log.LogWarning("Saving failed: " + e.GetType().Name + " " + e.Message + " " + e.StackTrace);
            }
        }

        /// <summary>Keeps the previous version of a co-op slot next to it, because joining replaces the island with the host's.</summary>
        public static void BackupCurrentSlot()
        {
            if (!Coop) return;
            string slot = SaveSystem.path + SaveSystem.CurrentSlot;
            try { if (File.Exists(slot)) File.Copy(slot, slot + ".bak", true); }
            catch (Exception e) { Plugin.Log.LogWarning("Slot backup failed: " + e.Message); }
        }
    }

    public static class Txt
    {
        public static string Mode = "auto";

        /// <summary>
        /// The language of the mod's own texts: pl, en, de, fr, es, ru or zh. By itself the mod follows the game, but the game has no Polish,
        /// so with a Polish Windows it speaks Polish.
        /// </summary>
        public static string Code
        {
            get
            {
                if (Array.IndexOf(Codes, Mode) >= 0) return Mode;
                if (Application.systemLanguage == SystemLanguage.Polish) return "pl";
                switch (UserSettings.Language)
                {
                    case "German": return "de";
                    case "French": return "fr";
                    case "Spanish": return "es";
                    case "Russian": return "ru";
                    case "Chinese": return "zh";
                    default: return "en";
                }
            }
        }

        public static readonly string[] Codes = { "pl", "en", "de", "fr", "es", "ru", "zh" };
        public static readonly string[] Names = { "POLSKI", "ENGLISH", "DEUTSCH", "FRANÇAIS", "ESPAÑOL", "РУССКИЙ", "中文" };

        public static string T(string pl, string en)
        {
            string code = Code;
            return code == "pl" ? pl : code == "en" ? en : Translations.Find(code, en);
        }

        public static string Place(PlayerInfo p)
        {
            if (p.InTutorial) return T("samouczek", "tutorial");
            if (p.Away) return T("zaraz wraca", "away");
            if (p.Training >= 0) return Records.TrainingName(p.Training) + ": " + p.Combo;
            switch (p.Scene)
            {
                case ScenesId.Town: return T("miasteczko", "town");
                case ScenesId.Home: return T("dom", "home");
                case ScenesId.Map: return T("mapa", "map");
                case ScenesId.Combat: return T("walka", "fight");
                case ScenesId.Training: return T("obóz treningowy", "training camp");
                case ScenesId.Blacksmith: return T("kowal", "blacksmith");
                case ScenesId.Market: return T("targ", "market");
                case ScenesId.Tavern: return T("tawerna", "tavern");
                case ScenesId.PetsGarden: return T("ogród zwierzaków", "pet garden");
                case ScenesId.Fishing: return T("łowisko", "fishing");
                case ScenesId.HeroCreation: return T("tworzy postać", "creating a hero");
                case ScenesId.MainTitle:
                case ScenesId.None: return T("menu", "menu");
            }
            return p.Scene.ToString().StartsWith("Museum") ? T("muzeum", "museum") : p.Scene.ToString();
        }
    }
}
