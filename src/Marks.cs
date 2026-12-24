using System;
using System.Collections.Generic;
using System.IO;
using Combat;
using DG.Tweening;
using Map;
using SGlibrary;
using SGlibrary.GraphEditor;
using UnityEngine;
using UnityEngine.UI;

namespace NeverseenCoop
{
    /// <summary>
    /// Small things that hang over the world and move along with it: places and enemies that somebody points at with the middle mouse button,
    /// what players say, and the name of a champion.
    /// </summary>
    public static class Marks
    {
        private class Tag
        {
            public string Key;
            public RectTransform Node;
            /// <summary>Where it hangs, in the coordinates of our screen. Null hides it for the moment.</summary>
            public Func<Vector2?> Where;
            public Func<bool> Alive;
            public float Until;
        }

        private enum Kind : byte { Place, Enemy }

        private const float PlaceFor = 8f, EnemyFor = 14f, Pause = 0.4f, EnemyReach = 150f, StageReach = 1.2f;

        private static readonly List<Tag> tags = new List<Tag>();
        private static RectTransform layer;
        private static float nextMark;
        private static ScenesId scene;

        public static void Reset() { Clear(); }

        private static void Clear()
        {
            foreach (Tag t in tags) if (t.Node != null) UnityEngine.Object.Destroy(t.Node.gameObject);
            tags.Clear();
        }

        // ---------------------------------------------------------------- every frame

        public static void Update()
        {
            if (scene != Game.Scene) { scene = Game.Scene; Clear(); }
            if (Session.Active && Input.GetMouseButtonDown(2) && Time.realtimeSinceStartup >= nextMark && Overlay.WorldInReach) Point(Input.mousePosition);
            if (tags.Count == 0) return;
            float now = Time.realtimeSinceStartup;
            for (int i = tags.Count - 1; i >= 0; i--)
            {
                Tag t = tags[i];
                if (t.Node == null || now > t.Until || !t.Alive())
                {
                    if (t.Node != null) { t.Node.DOKill(); UnityEngine.Object.Destroy(t.Node.gameObject); }
                    tags.RemoveAt(i);
                    continue;
                }
                Vector2? at = Overlay.CoversWorld ? null : t.Where();
                if (t.Node.gameObject.activeSelf != at.HasValue) t.Node.gameObject.SetActive(at.HasValue);
                if (at.HasValue) t.Node.anchoredPosition = at.Value;
            }
        }

        /// <summary>From the world to the coordinates of a node on our screen.</summary>
        public static Vector2? OnScreen(Vector3 world)
        {
            Camera camera = Camera.main;
            if (camera == null) return null;
            Vector2 at;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Ui.Hud, camera.WorldToScreenPoint(world), null, out at);
            return at;
        }

        private static Tag Hang(string key, float seconds, Func<Vector2?> where, Func<bool> alive, float width, float height)
        {
            Tag old = tags.Find(t => t.Key == key);
            if (old != null)
            {
                if (old.Node != null) UnityEngine.Object.Destroy(old.Node.gameObject);
                tags.Remove(old);
            }
            if (layer == null)
            {
                layer = Ui.Fill(Ui.Hud, "Marks");
                layer.SetAsFirstSibling(); // Under the lists and windows of the mod.
            }
            RectTransform node = Ui.Node(layer, key, 0f, 0f, width, height);
            node.pivot = new Vector2(0.5f, 0f);
            Tag tag = new Tag { Key = key, Node = node, Where = where, Alive = alive, Until = Time.realtimeSinceStartup + seconds };
            tags.Add(tag);
            node.gameObject.SetActive(false); // Until its place is known in the next frame.
            node.localScale = Vector3.one * 0.6f;
            node.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
            return tag;
        }

        // ---------------------------------------------------------------- pointing at something

        private static void Point(Vector3 mouse)
        {
            Camera camera = Camera.main;
            if (camera == null || !Game.InWorld || ScenesManager.Transitioning) return;
            if (Battle.On)
            {
                if (Battle.Current.Over) return;
                FighterEnemy enemy = Nearest(camera, mouse);
                if (enemy == null) return;
                nextMark = Time.realtimeSinceStartup + Pause;
                int fight = Battle.Current.Setup.Id, number = Battle.Current.NumberOf(enemy);
                Session.Send(Msg.Mark, Session.All, w => { w.Write((byte)Kind.Enemy); w.Write(fight); w.Write((byte)number); });
                ShowEnemy(Session.Me, enemy);
                return;
            }
            ScenesId here = Game.Scene;
            if (here != ScenesId.Town && here != ScenesId.Map) return;
            nextMark = Time.realtimeSinceStartup + Pause;
            mouse.z = -camera.transform.position.z;
            Vector3 at = camera.ScreenToWorldPoint(mouse);
            at.z = 0f;
            string stage = here == ScenesId.Map ? StageAt(at) : "";
            Session.Send(Msg.Mark, Session.All, w => { w.Write((byte)Kind.Place); w.Write((int)here); w.Write(at.x); w.Write(at.y); w.Write(stage); });
            ShowPlace(Session.Me, at);
        }

        private static FighterEnemy Nearest(Camera camera, Vector3 mouse)
        {
            FighterEnemy best = null;
            float reach = EnemyReach * Screen.height / 1080f;
            foreach (FighterEnemy e in Battle.Current.Manager.Enemies)
            {
                if (e.State.Dead || e is Rival) continue;
                Vector3 feet = camera.WorldToScreenPoint(e.transform.position), head = camera.WorldToScreenPoint(e.AbovePos);
                float x = Mathf.Abs(mouse.x - feet.x), y = mouse.y < feet.y ? feet.y - mouse.y : Mathf.Max(0f, mouse.y - head.y), far = Mathf.Max(x, y);
                if (far >= reach) continue;
                reach = far;
                best = e;
            }
            return best;
        }

        private static string StageAt(Vector3 at)
        {
            MainMap map = Whereabouts.Map;
            if (map == null || map.graphManager.vertices == null) return "";
            string best = "";
            float reach = StageReach;
            foreach (string id in Game.Save.stagesState.stagesData.Data.Keys)
            {
                Vertex stop = map.graphManager.Get(id);
                if (stop == null || !stop.gameObject.activeInHierarchy) continue;
                float far = ((Vector2)(stop.transform.position - at)).magnitude;
                if (far >= reach) continue;
                reach = far;
                best = id;
            }
            return best;
        }

        public static void Handle(byte from, BinaryReader r)
        {
            Kind kind = (Kind)r.ReadByte();
            if (!Game.InWorld) return;
            if (kind == Kind.Enemy)
            {
                int fight = r.ReadInt32(), number = r.ReadByte();
                FighterEnemy enemy = Battle.On && Battle.Current.Setup.Id == fight ? Battle.Current.EnemyWith(number) : null;
                if (enemy == null) return;
                ShowEnemy(from, enemy);
                Ui.Play("ScoreOK");
                return;
            }
            if (kind != Kind.Place) return;
            ScenesId where = (ScenesId)r.ReadInt32();
            Vector3 at = new Vector3(r.ReadSingle(), r.ReadSingle(), 0f);
            string stage = r.ReadString();
            if (Battle.On && !Battle.Current.Over) return; // Nobody needs that in the middle of a fight.
            if (where == Game.Scene) { ShowPlace(from, at); Ui.Play("ScoreOK"); }
            StageDataStru data;
            string name = stage.Length > 0 && Game.Save.stagesState.stagesData.Data.TryGetValue(stage, out data) ? data.TitleLocalized : "";
            if (name.Length > 0) Overlay.Toast(Session.NameOf(from) + Txt.T(" pokazuje na mapie: ", " points at the map: ") + name, false);
            else if (where != Game.Scene) Overlay.Toast(Session.NameOf(from) + Txt.T(" pokazuje coś: ", " points at something: ")
                + (where == ScenesId.Map ? Txt.T("mapa", "map") : Txt.T("miasteczko", "town")), false);
        }

        private static void ShowPlace(byte who, Vector3 at)
        {
            Draw(Hang("place" + who, PlaceFor, () => OnScreen(at), Yes, 300f, 132f), who, Txt.T("TUTAJ!", "HERE!"));
        }

        private static void ShowEnemy(byte who, FighterEnemy enemy)
        {
            Draw(Hang("enemy" + who, EnemyFor, () => Above(enemy, 26f + 8f * who), () => enemy != null && !enemy.State.Dead, 300f, 76f), who, Txt.T("TEN!", "THIS ONE!"));
        }

        private static bool Yes() { return true; }

        /// <summary>A plate with the name of whoever points, and a tip that touches the place.</summary>
        private static void Draw(Tag tag, byte who, string text)
        {
            PlayerInfo p = Session.Get(who);
            Color color = p == null ? Ui.Pale : p.Color;
            float free = tag.Node.sizeDelta.y - 76f; // A place gets a pole, so that the plate does not hide what stands there.
            if (free > 0f)
            {
                RectTransform pole = Ui.Pin(Ui.Node(tag.Node, "Pole", 0f, 0f, 5f, free + 26f), 0.5f, 0f, 0f, 0f);
                pole.pivot = new Vector2(0.5f, 0f);
                pole.anchoredPosition = Vector2.zero;
                Ui.Picture(pole, null, color).raycastTarget = false;
            }
            RectTransform tip = Ui.Pin(Ui.Node(tag.Node, "Tip", 0f, 0f, 24f, 24f), 0.5f, 0f, 0f, 0f);
            tip.pivot = new Vector2(0.5f, 0.5f);
            tip.anchoredPosition = new Vector2(0f, 18f + free);
            tip.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Ui.Picture(tip, null, color).raycastTarget = false;
            RectTransform box = Ui.Pin(Ui.Node(tag.Node, "Box", 0f, 0f, 300f, 50f), 0.5f, 1f, 0f, 0f);
            Ui.Picture(box, "Slot", Color.white).raycastTarget = false;
            Ui.Picture(Ui.Fill(box, "Plate"), "Slot", Color.white).raycastTarget = false;
            Text t = Ui.Write(Ui.Fill(box, "Text"), Session.NameOf(who) + ": " + text, 27, color, Ui.Look.Bold, TextAnchor.MiddleCenter);
            Ui.Outline(t, 2f);
            box.sizeDelta = new Vector2(t.preferredWidth + 44f, 50f);
            box.DOAnchorPosY(8f, 0.45f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }

        // ---------------------------------------------------------------- above fighters and faces

        private static Vector2? Above(Fighter f, float higher)
        {
            if (f == null) return null;
            Vector2? at = OnScreen(f.AbovePos);
            return at.HasValue ? at.Value + new Vector2(0f, higher) : at;
        }

        /// <summary>Hangs something over a player, or gives nothing when we cannot see them.</summary>
        private static Tag Says(byte who, float seconds, float width, float height)
        {
            if (!Plugin.ShowBubbles || !Ui.Ready || !Game.InWorld) return null;
            if (!(Battle.On && Battle.Current.BodyOf(who) != null) && !Whereabouts.FaceOf(who).HasValue) return null;
            return Hang("bubble" + who, seconds, delegate
            {
                if (!Battle.On) return Whereabouts.FaceOf(who);
                return Above(Battle.Current.BodyOf(who), 14f);
            }, Yes, width, height);
        }

        /// <summary>A small picture instead of words.</summary>
        public static bool Emote(byte who, int which)
        {
            Tag tag = Says(who, 3f, 118f, 118f);
            if (tag == null) return false;
            RectTransform picture = Ui.Fill(tag.Node, "Picture");
            picture.pivot = new Vector2(0.5f, 0.5f);
            Ui.Icon(picture, Emotes.Picture(which));
            picture.DOPunchRotation(new Vector3(0f, 0f, 16f), 1.4f, 5).SetUpdate(true);
            return true;
        }

        /// <summary>What somebody says, over their hero in a fight or over their face in town and on the map. False when neither is there.</summary>
        public static bool Bubble(byte who, string text)
        {
            Tag tag = Says(who, 3.5f + text.Length / 15f, 320f, 60f);
            if (tag == null) return false;
            Ui.Picture(Ui.Fill(tag.Node, "Paper"), "FramePaper", Color.white).raycastTarget = false;
            RectTransform area = Ui.Fill(tag.Node, "Text");
            area.offsetMin = new Vector2(24f, 6f);
            area.offsetMax = new Vector2(-24f, -2f);
            Text t = Ui.Write(area, text, 25, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter);
            tag.Node.sizeDelta = new Vector2(Mathf.Clamp(t.preferredWidth + 60f, 120f, 380f), 60f);
            tag.Node.sizeDelta = new Vector2(tag.Node.sizeDelta.x, Mathf.Max(60f, t.preferredHeight + 32f));
            return true;
        }

        public static void Champion(FighterEnemy e, Func<bool> alive)
        {
            Name("champion", e, Txt.T("HERSZT", "CHAMPION"), 2f, alive);
        }

        public static void Boss(FighterEnemy e, Func<bool> alive) { Name("boss", e, Txt.T("BOSS DRUŻYNOWY", "TEAM BOSS"), 50f, alive); } // Over the crown.

        private static void Name(string key, FighterEnemy e, string text, float higher, Func<bool> alive)
        {
            Tag tag = Hang(key, 1800f, () => e.State.Dead ? null : Above(e, higher), alive, 320f, 34f);
            Ui.Outline(Ui.Write(Ui.Fill(tag.Node, "Text"), text, 28, Ui.Gold, Ui.Look.Loud, TextAnchor.MiddleCenter), 2.5f);
        }
    }
}
