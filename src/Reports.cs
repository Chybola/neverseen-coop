using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>
    /// Keeps the notes of the last few games, because the game throws the old ones away at every start, also after a crash.
    /// Nothing is ever sent: the button only shows the file and opens the page for reports.
    /// </summary>
    public class Reports : ILogListener
    {
        private const int Games = 5;
        private const long MostBytes = 5 * 1024 * 1024;
        private const string Page = "https://github.com/Chybola/neverseen-coop/issues/new?body=";

        private static readonly Regex Address = new Regex(@"\b\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}\b");
        private static StreamWriter file;
        private static string home, user;

        public static string Folder { get { return Path.Combine(Paths.BepInExRootPath, "NeverseenCoop-logs"); } }
        public static string Current { get; private set; }

        public static void Start()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                List<string> old = new List<string>(Directory.GetFiles(Folder, "game-*.txt"));
                old.Sort(StringComparer.Ordinal); // The names begin with the date.
                for (int i = 0; i <= old.Count - Games; i++) File.Delete(old[i]);
                home = Environment.GetEnvironmentVariable("USERPROFILE");
                user = Environment.UserName;
                Current = Path.Combine(Folder, "game-" + DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss") + ".txt");
                file = new StreamWriter(new FileStream(Current, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
                file.WriteLine("Neverseen Co-op " + Plugin.Version + ", game " + Application.version + ", " + SystemInfo.operatingSystem + ", " + Application.systemLanguage);
                BepInEx.Logging.Logger.Listeners.Add(new Reports());
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("No notes of this game: " + e.Message);
            }
        }

        public void LogEvent(object sender, LogEventArgs e)
        {
            if (e.Level == LogLevel.Debug) return;
            string line = DateTime.Now.ToString("HH:mm:ss") + " [" + e.Level + ":" + e.Source.SourceName + "] " + Hide(e.Data == null ? "" : e.Data.ToString());
            lock (Address)
            {
                if (file == null || file.BaseStream.Length > MostBytes) return;
                try { file.WriteLine(line); }
                catch (IOException) { file = null; }
            }
        }

        /// <summary>The file may end up on a public page, so the name of the Windows account and network addresses stay out of it.</summary>
        public static string Hide(string text)
        {
            if (!string.IsNullOrEmpty(home)) text = text.Replace(home, "~").Replace(home.Replace('\\', '/'), "~");
            if (!string.IsNullOrEmpty(user) && user.Length > 2) text = Regex.Replace(text, @"(?<=[\\/])" + Regex.Escape(user) + @"(?=[\\/])", "~");
            return Address.Replace(text, "x.x.x.x");
        }

        public void Dispose() { }

        /// <summary>Shows the notes of this game in their folder and opens the page where problems are reported.</summary>
        public static void Open()
        {
            try { if (Current != null) Process.Start("explorer.exe", "/select,\"" + Current + "\""); }
            catch (Exception e) { Plugin.Log.LogWarning("Could not show the folder: " + e.Message); }
            Overlay.Toast(Txt.T("Dołącz zaznaczony plik do zgłoszenia. Nic nie wysyła się samo.", "Add the selected file to your report. Nothing is sent by itself."), false, 12f);
            Application.OpenURL(Page + WWW.EscapeURL("Mod version: " + Plugin.Version
                + "\n\nWhat happened:\n\nWhat were you doing just before:\n\n(Please drag the file game-....txt from the folder that has just opened into this box.)"));
        }
    }
}
