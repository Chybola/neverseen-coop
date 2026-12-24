using System;
using System.Diagnostics;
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

        private static bool broken;

        public static void Blink()
        {
            if (broken || Application.isFocused || !Plugin.Flash || Application.platform != RuntimePlatform.WindowsPlayer) return;
            try
            {
                Info info = new Info { Window = Process.GetCurrentProcess().MainWindowHandle, Flags = ButtonUntilSeen, Count = 5 };
                info.Size = (uint)Marshal.SizeOf(info);
                if (info.Window != IntPtr.Zero) FlashWindowEx(ref info);
            }
            catch (Exception e)
            {
                broken = true;
                Plugin.Log.LogWarning("No blinking: " + e.Message);
            }
        }
    }
}
