using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>Makes the button of the game in the Windows task bar blink while another window is in front.</summary>
    public static class Taskbar
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Info { public uint Size; public IntPtr Window; public uint Flags, Count, Timeout; }

        private const uint ButtonUntilSeen = 2 | 12;

        [DllImport("user32.dll")]
        private static extern bool FlashWindowEx(ref Info info);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        private static IntPtr window;
        private static bool broken;

        /// <summary>The Mono of this game does not know its own window, so it is remembered as soon as the player is in it.</summary>
        public static void Update()
        {
            if (broken || window != IntPtr.Zero || !Application.isFocused || Application.platform != RuntimePlatform.WindowsPlayer) return;
            try { window = GetActiveWindow(); }
            catch (Exception e) { broken = true; Plugin.Log.LogWarning("No blinking: " + e.Message); }
        }

        public static void Blink()
        {
            if (broken || window == IntPtr.Zero || Application.isFocused || !Plugin.Flash) return;
            try
            {
                Info info = new Info { Window = window, Flags = ButtonUntilSeen, Count = 5 };
                info.Size = (uint)Marshal.SizeOf(info);
                FlashWindowEx(ref info);
            }
            catch (Exception e)
            {
                broken = true;
                Plugin.Log.LogWarning("No blinking: " + e.Message);
            }
        }
    }
}
