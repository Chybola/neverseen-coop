using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace NeverseenCoop
{
    /// <summary>Asks GitHub once per start which version is the newest. Nothing about the player is sent, and nothing is downloaded.</summary>
    public static class Updates
    {
        private const string Question = "https://api.github.com/repos/Chybola/neverseen-coop/releases/latest";
        private const string Page = "https://github.com/Chybola/neverseen-coop/releases/latest";
        private static bool asked;

        /// <summary>The number of a newer version, or null.</summary>
        public static string Newer { get; private set; }

        public static IEnumerator Ask()
        {
            if (asked || !Plugin.LookForUpdates) yield break;
            asked = true;
            using (UnityWebRequest request = UnityWebRequest.Get(Question))
            {
                request.timeout = 15;
                yield return request.SendWebRequest();
                if (request.isNetworkError || request.isHttpError)
                {
                    Plugin.Log.LogInfo("Could not look for a newer version: " + request.error);
                    yield break;
                }
                Compare(request.downloadHandler.text);
            }
        }

        public static void Compare(string answer)
        {
            Match tag = Regex.Match(answer, "\"tag_name\"\\s*:\\s*\"v?(\\d+(?:\\.\\d+){1,3})\"");
            if (!tag.Success) return;
            string latest = tag.Groups[1].Value;
            Plugin.Log.LogInfo("The newest version is " + latest);
            Newer = new System.Version(latest) > new System.Version(Plugin.Version) ? latest : null;
        }

        public static void OpenPage() { Application.OpenURL(Page); }
    }
}
