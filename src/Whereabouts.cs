using System;
using System.Collections.Generic;
using System.IO;
using Map;
using SGlibrary;
using SGlibrary.GraphEditor;
using Town;
using Training;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>
    /// Tells the others exactly where we are, and shows the faces of friends in town and on the map. This travels in a message of its own,
    /// so that friends with version 2.0 still understand everything they know.
    /// </summary>
    public static class Whereabouts
    {
        private class Face { public byte Player; public RectTransform Node; public Func<Vector3> Where; public float Shift; }

        private const float Every = 0.3f, Size = 64f, LookEvery = 0.4f, LongEnough = 20f;

        private static readonly UiView view = new UiView(() => Ui.Hud);
        private static readonly List<Face> faces = new List<Face>();
        private static float next, nextLook, trainingSince;
        private static bool untold = true;
        private static readonly Dictionary<PlayerInfo, Func<Vector3>> places = new Dictionary<PlayerInfo, Func<Vector3>>();
        private static MainTraining camp;
        private static MainTown town;
        private static MainMap map;

        /// <summary>Somebody new is here and has not heard from us yet.</summary>
        public static void TellAgain() { untold = true; }

        public static void Update()
        {
            Follow();
            if (!Session.Active || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + Every;
            PlayerInfo me = Session.Get(Session.Me);
            string spot = Game.InWorld ? Game.Save.stagesState.Location ?? "" : "";
            int training = MainTraining.Running ? Array.IndexOf(Records.Trainings, MainTraining.Current) : -1;
            int combo = training < 0 || Camp == null ? 0 : Camp.progress.Combo;
            if (!untold && spot == me.Spot && training == me.Training && combo == me.Combo) return;
            if (training != me.Training)
            {
                // Starting and stopping at once is no training.
                if (me.Training >= 0 && Time.realtimeSinceStartup - trainingSince > LongEnough) Goals.Count(Goal.Trainings);
                trainingSince = Time.realtimeSinceStartup;
            }
            untold = false;
            me.Version = Plugin.Version;
            me.Features = Plugin.Features;
            me.Spot = spot;
            me.Training = training;
            me.Combo = combo;
            Session.Send(Msg.More, Session.All, w => { w.Write(me.Version); w.Write(me.Spot); w.Write((sbyte)me.Training); w.Write(me.Combo); w.Write(me.Features); });
        }

        public static MainTraining Camp
        {
            get
            {
                if (camp == null && Game.Scene == ScenesId.Training) camp = UnityEngine.Object.FindObjectOfType<MainTraining>();
                return camp;
            }
        }

        public static MainMap Map
        {
            get
            {
                if (map == null && Game.Scene == ScenesId.Map) map = UnityEngine.Object.FindObjectOfType<MainMap>();
                return map;
            }
        }

        /// <summary>A point above the face of a friend on our screen, when it is shown.</summary>
        public static Vector2? FaceOf(byte player)
        {
            foreach (Face f in faces) if (f.Player == player && f.Node != null) return f.Node.anchoredPosition + new Vector2(0f, Size + 32f);
            return null;
        }

        public static void Handle(byte from, BinaryReader r)
        {
            PlayerInfo p = Session.Get(from);
            if (p == null) return;
            p.Version = r.ReadString();
            p.Spot = r.ReadString();
            p.Training = r.ReadSByte();
            p.Combo = r.ReadInt32();
            p.Features = Session.HasMore(r) ? r.ReadByte() : (byte)0;
            if (p.Training >= Records.Trainings.Length) p.Training = -1;
        }

        // ---------------------------------------------------------------- faces

        public static void Show(bool covered)
        {
            ScenesId here = Game.Scene;
            if (covered || !Plugin.ShowFaces || !Session.Active || !Game.InWorld || (here != ScenesId.Town && here != ScenesId.Map) || !UISettings.UIClear())
            {
                view.Hide();
                faces.Clear();
                nextLook = 0f;
                return;
            }
            if (Time.realtimeSinceStartup < nextLook) return;
            nextLook = Time.realtimeSinceStartup + LookEvery;
            places.Clear();
            string state = "";
            foreach (PlayerInfo p in Session.Players.Values)
            {
                if (p.Id == Session.Me || !p.HasHero) continue;
                string name;
                Func<Vector3> where = here == ScenesId.Town ? InTown(p, out name) : OnMap(p, out name);
                if (where == null) continue;
                places[p] = where;
                state += Overlay.LookOf(p) + name + "|";
            }
            if (places.Count == 0) { view.Hide(); faces.Clear(); return; }
            view.Show("friends", here + state, delegate(RectTransform root)
            {
                root.SetAsFirstSibling(); // Under the lists and windows of the mod.
                faces.Clear();
                foreach (KeyValuePair<PlayerInfo, Func<Vector3>> place in places)
                {
                    RectTransform node = Ui.Node(root, "Friend", 0f, 0f, Size, Size + 30f);
                    node.pivot = new Vector2(0.5f, 0f);
                    Ui.Portrait(Ui.Node(node, "Face", 0f, 0f, Size, Size), place.Key);
                    Ui.Outline(Ui.Write(Ui.Node(node, "Name", -60f, Size - 2f, Size + 120f, 30f), place.Key.Name, 24, place.Key.Color, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
                    faces.Add(new Face { Player = place.Key.Id, Node = node, Where = place.Value });
                }
                // Friends in the same place stand next to each other.
                foreach (Face f in faces)
                {
                    List<Face> together = faces.FindAll(x => (x.Where() - f.Where()).sqrMagnitude < 0.01f);
                    f.Shift = (together.IndexOf(f) - (together.Count - 1) / 2f) * (Size + 14f);
                }
                Follow();
            });
        }

        /// <summary>The camera moves in both places, so the faces go along in every frame.</summary>
        private static void Follow()
        {
            if (faces.Count == 0) return;
            Camera camera = Camera.main;
            if (camera == null) return;
            foreach (Face f in faces)
            {
                if (f.Node == null) continue;
                Vector2 at;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(Ui.Hud, camera.WorldToScreenPoint(f.Where()), null, out at);
                f.Node.anchoredPosition = at + new Vector2(f.Shift, 0f);
            }
        }

        private static Func<Vector3> InTown(PlayerInfo p, out string name)
        {
            name = null;
            ScenesId to = p.Scene;
            if (to == ScenesId.Town) return null; // Around the corner; the list on the right says so.
            if (to == ScenesId.Fishing) to = ScenesId.Map;
            if (to == ScenesId.Combat) to = p.Spot == "Town" ? ScenesId.None : ScenesId.Map; // Endless fights start from the boat.
            if (to.ToString().StartsWith("Museum")) to = ScenesId.Museum;
            if (town == null) town = UnityEngine.Object.FindObjectOfType<MainTown>();
            if (town == null || town.buildings == null) return null;
            foreach (ButtonBuilding b in town.buildings)
            {
                if (b.TargetScene != to || !b.gameObject.activeInHierarchy) continue;
                name = b.name;
                SpriteRenderer house = b.building;
                return () => house == null ? Vector3.zero : new Vector3(house.bounds.center.x, Mathf.Lerp(house.bounds.center.y, house.bounds.max.y, 0.35f), 0f);
            }
            return null;
        }

        private static Func<Vector3> OnMap(PlayerInfo p, out string name)
        {
            name = p.Spot;
            if (Map == null || map.graphManager.vertices == null || string.IsNullOrEmpty(p.Spot)) return null;
            Vertex stop = map.graphManager.Get(p.Spot);
            if (stop == null || !stop.gameObject.activeInHierarchy) return null;
            Transform t = stop.transform;
            return () => t == null ? Vector3.zero : t.position + Vector3.up * 0.55f;
        }
    }

    /// <summary>A hero who is behind the strongest one in the party learns faster, or a friend who starts later could never join the fights.</summary>
    public static class CatchUp
    {
        private const float PerLevel = 0.1f, Most = 2f;

        /// <summary>0.3 means 30 percent more experience.</summary>
        public static float Bonus(PlayerInfo p)
        {
            if (p == null || !p.HasHero || p.Id != Session.Me && p.Version.Length == 0) return 0f; // Version 2.0 does not have this.
            int highest = p.Level;
            foreach (PlayerInfo other in Session.Players.Values) if (other.HasHero) highest = Mathf.Max(highest, other.Level);
            return Mathf.Min((highest - p.Level) * PerLevel, Most);
        }

        public static float Mine { get { return Session.Active ? Bonus(Session.Get(Session.Me)) : 0f; } }
    }
}
