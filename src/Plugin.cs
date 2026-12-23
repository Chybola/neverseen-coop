using System;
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
        public const string Version = "1.0.1";
        /// <summary>Changes only when two versions could no longer play together.</summary>
        public const string Network = "1.0.0";
        public const int MaxPlayers = 4;
        public const int DiscoveryPort = 26951;

        public static ManualLogSource Log;
        public static readonly SteamInvites Invites = new SteamInvites();

        private static ConfigEntry<int> port;
        private static ConfigEntry<string> lastAddress;
        private static ConfigEntry<float> enemyHealth, enemyPower;
        private static ConfigEntry<KeyCode> menuKey;

        public static int Port { get { return port.Value; } }
        public static float EnemyHealth { get { return Mathf.Clamp(enemyHealth.Value, 0f, 500f) / 100f; } }
        public static float EnemyPower { get { return Mathf.Clamp(enemyPower.Value, 0f, 500f) / 100f; } }
        public static KeyCode MenuKey { get { return menuKey.Value; } }
        public static string LastAddress { get { return lastAddress.Value; } set { lastAddress.Value = value; } }

        private void Awake()
        {
            Log = Logger;
            port = Config.Bind("Siec", "Port", 26950, "Port TCP dla gry po LAN / IP. | TCP port for LAN / direct games.");
            lastAddress = Config.Bind("Siec", "OstatniAdres", "", "Ostatnio wpisany adres hosta. | Last host address.");
            enemyHealth = Config.Bind("Trudnosc", "ZycieWrogowNaGracza", 100f,
                "O ile procent wiecej zycia maja wrogowie za kazdego dodatkowego gracza w walce. | Extra enemy health in percent per additional player.");
            enemyPower = Config.Bind("Trudnosc", "SilaWrogowNaGracza", 20f,
                "O ile procent mocniej bija wrogowie za kazdego dodatkowego gracza w walce. | Extra enemy damage in percent per additional player.");
            menuKey = Config.Bind("Interfejs", "KlawiszMenu", KeyCode.F8, "Klawisz otwierajacy menu co-op. | Key that opens the co-op menu.");
            Txt.Mode = Config.Bind("Interfejs", "Jezyk", "auto", "auto, pl albo en. | auto, pl or en.").Value.ToLower();
            new Harmony("neverseen.coop").PatchAll(Assembly.GetExecutingAssembly());
            Log.LogInfo("Neverseen Co-op " + Version + " ready");
        }

        private void Update()
        {
            Guard(Invites.Update);
            Guard(LanDiscovery.Update);
            Guard(Session.Update);
            Guard(WorldSync.Update);
            Guard(Lobby.Update);
            Guard(Battle.Update);
            Guard(Overlay.Update);
        }

        private void OnApplicationQuit()
        {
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
