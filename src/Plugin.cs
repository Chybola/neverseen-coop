using System;
using System.Collections.Generic;
using System.Reflection;
using System.Security;
using System.Security.Permissions;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SGlibrary;
using UnityEngine;

// The mod reads the game's private fields; this tells the game's Mono runtime to allow it.
[module: UnverifiableCode]
#pragma warning disable 618
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
#pragma warning restore 618

namespace NeverseenCoop
{
    [BepInPlugin("neverseen.coop", "Neverseen Co-op", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Version = "3.0.0";
        /// <summary>Grows with every set of new messages, so that builds with the same version cannot be mixed up. An early 3.0.0 that was never published had 3.</summary>
        public const byte Features = 4;
        /// <summary>Changes only when two versions could no longer play together.</summary>
        public const string Network = "2.0.0";
        public const int MaxPlayers = 4;
        public const int DiscoveryPort = 26951;
        /// <summary>The most that enemies can gain per extra player; 5 means 500 percent.</summary>
        public const float MostExtra = 5f;
        /// <summary>Yes and no, to an invitation; yes also helps a fallen friend up during a fight. The game itself uses neither key.</summary>
        public const KeyCode JoinKey = KeyCode.Y, DeclineKey = KeyCode.N;

        public static ManualLogSource Log;
        public static readonly SteamInvites Invites = new SteamInvites();

        private static ConfigEntry<int> port;
        private static ConfigEntry<string> lastAddress, language;
        private static ConfigEntry<float> enemyHealth, enemyPower;
        private static ConfigEntry<KeyCode> menuKey, messageKey;
        private static ConfigEntry<bool> lookForUpdates, showFaces, showBubbles, showGoals, sounds, flash, autoAccept, askSpending;
        private static Plugin instance;

        /// <summary>The whole game is being closed, not just a fight left.</summary>
        public static bool Closing;


        public static int Port { get { return port.Value; } }
        public static float EnemyHealth
        {
            get { return Mathf.Clamp(enemyHealth.Value / 100f, 0f, MostExtra); }
            set { enemyHealth.Value = Mathf.Round(Mathf.Clamp(value, 0f, MostExtra) * 100f); }
        }
        public static float EnemyPower
        {
            get { return Mathf.Clamp(enemyPower.Value / 100f, 0f, MostExtra); }
            set { enemyPower.Value = Mathf.Round(Mathf.Clamp(value, 0f, MostExtra) * 100f); }
        }
        public static float NormalHealth { get { return (float)enemyHealth.DefaultValue / 100f; } }
        public static float NormalPower { get { return (float)enemyPower.DefaultValue / 100f; } }
        /// <summary>"auto" or one of Txt.Codes.</summary>
        public static string Language { get { return Txt.Mode; } set { language.Value = Txt.Mode = value; } }
        public static KeyCode MenuKey { get { return menuKey.Value; } }
        public static KeyCode MessageKey { get { return messageKey.Value; } }
        public static bool LookForUpdates
        {
            get { return lookForUpdates.Value; }
            set { lookForUpdates.Value = value; instance.StartCoroutine(Updates.Ask()); }
        }
        /// <summary>The faces of friends in town and on the map.</summary>
        public static bool ShowFaces { get { return showFaces.Value; } set { showFaces.Value = value; } }
        public static bool ShowBubbles { get { return showBubbles.Value; } set { showBubbles.Value = value; } }
        public static bool ShowGoals { get { return showGoals.Value; } set { showGoals.Value = value; } }
        /// <summary>The mod's own sounds, for invitations and messages.</summary>
        public static bool Sounds { get { return sounds.Value; } set { sounds.Value = value; } }
        /// <summary>The button of the game in the task bar blinks when somebody needs us and another window is in front.</summary>
        public static bool Flash { get { return flash.Value; } set { flash.Value = value; } }
        public static bool AutoAccept { get { return autoAccept.Value; } set { autoAccept.Value = value; } }
        /// <summary>Big purchases with the shared gold are put to the vote. The host's choice counts.</summary>
        public static bool AskSpending { get { return askSpending.Value; } set { askSpending.Value = value; } }
        public static string LastAddress { get { return lastAddress.Value; } set { lastAddress.Value = value; } }

        private void Awake()
        {
            Log = Logger;
            instance = this;
            Reports.Start();
            port = Config.Bind("Siec", "Port", 26950, "Port TCP dla gry po LAN / IP. | TCP port for LAN / direct games.");
            lastAddress = Config.Bind("Siec", "OstatniAdres", "", "Ostatnio wpisany adres hosta. | Last host address.");
            enemyHealth = Config.Bind("Trudnosc", "ZycieWrogowNaGracza", 100f,
                "O ile procent wiecej zycia maja wrogowie za kazdego dodatkowego gracza w walce. | Extra enemy health in percent per additional player.");
            enemyPower = Config.Bind("Trudnosc", "SilaWrogowNaGracza", 75f,
                "O ile procent mocniej bija wrogowie za kazdego dodatkowego gracza w walce. | Extra enemy damage in percent per additional player.");
            menuKey = Config.Bind("Interfejs", "MenuKey", KeyCode.F6, "Klawisz otwierajacy menu co-op. | Key that opens the co-op menu.");
            messageKey = Config.Bind("Interfejs", "MessageKey", KeyCode.F5, "Klawisz szybkich wiadomosci. | Key for the quick messages.");
            lookForUpdates = Config.Bind("Interfejs", "LookForUpdates", true,
                "Przy starcie pyta GitHub o najnowszy numer wersji moda. | Asks GitHub at the start for the newest version number of the mod.");
            showFaces = Config.Bind("Interfejs", "ShowFaces", true, "Twarze kolegow w miasteczku i na mapie. | Faces of friends in town and on the map.");
            showBubbles = Config.Bind("Interfejs", "ShowBubbles", true, "Wiadomosci w dymkach nad bohaterami. | Messages in bubbles over the heroes.");
            showGoals = Config.Bind("Interfejs", "ShowGoals", true, "Cele druzyny pod lista graczy. | Goals of the party below the list of players.");
            sounds = Config.Bind("Interfejs", "Sounds", true, "Dzwieki moda przy zaproszeniach i wiadomosciach. | Sounds of the mod for invitations and messages.");
            flash = Config.Bind("Interfejs", "FlashTaskbar", true, "Gra miga na pasku zadan, gdy ktos Cie wola. | The game blinks in the task bar when somebody needs you.");
            autoAccept = Config.Bind("Interfejs", "AutoAccept", false, "Dolaczaj do walk bez pytania. | Join fights without asking.");
            askSpending = Config.Bind("Interfejs", "AskSpending", true, "Pyta druzyne przed duzym wydatkiem. | Asks the party before a big purchase.");
            language = Config.Bind("Interfejs", "Jezyk", "auto", "auto, pl, en, de, fr, es, ru albo zh. | auto, pl, en, de, fr, es, ru or zh.");
            Txt.Mode = language.Value.Trim().ToLower();
            if (Array.IndexOf(Txt.Codes, Txt.Mode) < 0) Txt.Mode = "auto";
            TakeOldMenuKey();
            TakeOldStrength();
            new Harmony("neverseen.coop").PatchAll(Assembly.GetExecutingAssembly());
            Log.LogInfo("Neverseen Co-op " + Version + " ready");
        }

        private void Start() { StartCoroutine(Updates.Ask()); }

        /// <summary>Version 1.0 wrote its F8 into every settings file. Only a key that the player chose is kept.</summary>
        private void TakeOldMenuKey()
        {
            PropertyInfo unused = AccessTools.Property(typeof(ConfigFile), "OrphanedEntries");
            Dictionary<ConfigDefinition, string> old = unused == null ? null : unused.GetValue(Config, null) as Dictionary<ConfigDefinition, string>;
            ConfigDefinition name = new ConfigDefinition("Interfejs", "KlawiszMenu");
            string key;
            if (old == null || !old.TryGetValue(name, out key)) return;
            old.Remove(name);
            try { if (key != "F8") menuKey.Value = (KeyCode)Enum.Parse(typeof(KeyCode), key); }
            catch (ArgumentException) { }
            Config.Save();
        }

        /// <summary>Until version 2.0 more friends made a fight easier. Whoever never touched the old numbers gets the new ones.</summary>
        private void TakeOldStrength()
        {
            ConfigEntry<bool> done = Config.Bind("Trudnosc", "NewStrength", false, "Wewnetrzne, nie zmieniaj. | Internal, do not change.");
            if (done.Value) return;
            done.Value = true;
            if (enemyHealth.Value == 100f && enemyPower.Value == 20f) enemyPower.Value = (float)enemyPower.DefaultValue;
        }

        private void Update()
        {
            Guard(Invites.Update);
            Guard(LanDiscovery.Update);
            Guard(Session.Update);
            Guard(WorldSync.Update);
            Guard(Lobby.Update);
            Guard(Race.Update);
            Guard(Votes.Update);
            Guard(Cup.Update);
            Guard(Whereabouts.Update);
            Guard(Feats.Update);
            Guard(Goals.Update);
            Guard(Battle.Update);
            Guard(Live.Update);
            Guard(Marks.Update);
            Guard(Taskbar.Update);
            Guard(Overlay.Update);
        }

        private void OnApplicationQuit()
        {
            Closing = true;
            Overlay.Quit();
            SaveProfile.SaveBeforeLeaving();
            Session.Close(null);
        }

        private static string lastError;

        /// <summary>One failing part must not stop the others, and must not flood the log every frame.</summary>
        private static void Guard(Action step)
        {
            try { step(); }
            catch (Exception e)
            {
                string text = e.ToString();
                if (text != lastError) Log.LogError(text);
                lastError = text;
            }
        }
    }

    public static class Reflect
    {
        /// <summary>The delegate behind the event Resource.Changed, which C# only lets the declaring class raise.</summary>
        public static readonly FieldInfo ResourceChanged =
            typeof(Resource).GetField("Changed", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    }
}
