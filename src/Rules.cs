using System.IO;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>How much stronger enemies get for every extra player. In co-op the host's choice counts for everyone.</summary>
    public static class Rules
    {
        private static bool fromHost;
        private static float hostHealth, hostPower;

        public static bool Mine { get { return !Session.Active || Session.IsHost; } }

        /// <summary>1 means 100 percent more. A host with version 1.0 does not tell, so then our own setting counts.</summary>
        public static float Health { get { return !Mine && fromHost ? hostHealth : Plugin.EnemyHealth; } }
        public static float Power { get { return !Mine && fromHost ? hostPower : Plugin.EnemyPower; } }

        public static void Set(float health, float power)
        {
            if (!Mine) return;
            Plugin.EnemyHealth = health;
            Plugin.EnemyPower = power;
            if (Session.Active) Send(Session.All);
        }

        public static void Send(byte to)
        {
            Session.Send(Msg.Rules, to, w => { w.Write(Plugin.EnemyHealth); w.Write(Plugin.EnemyPower); });
        }

        public static void Receive(BinaryReader r)
        {
            float health = Mathf.Clamp(r.ReadSingle(), 0f, Plugin.MostExtra), power = Mathf.Clamp(r.ReadSingle(), 0f, Plugin.MostExtra);
            if (fromHost && (health != hostHealth || power != hostPower))
                Overlay.Toast(Txt.T("Host zmienił siłę wrogów", "The host changed the enemy strength"), false);
            hostHealth = health;
            hostPower = power;
            fromHost = true;
        }

        public static void Reset() { fromHost = false; }
    }
}
