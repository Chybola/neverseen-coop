using System.Collections.Generic;
using System.IO;
using Combat;
using DG.Tweening;
using SGlibrary;
using AnimationSpine;
using Hero;
using SGlibrary.Animation;
using Spine;
using UnityEngine;
using UnityEngine.UI;

namespace NeverseenCoop
{
    /// <summary>
    /// Looking at a friend's fight. The one who fights tells the watchers several times a second who stands where and does what,
    /// and they see the same figures in a window. Nothing of the fight itself runs there.
    /// </summary>
    public static class Live
    {
        private enum Word : byte { Watch, Stop, Frame, End }

        private const byte Nobody = 255;
        private const float Every = 0.12f, Patience = 6f;
        /// <summary>The place for the figures in the window, and how many of its pixels one step in the world has.</summary>
        public const float Width = 1080f, Height = 520f, Step = 58f;

        // ---------------------------------------------------------------- the one who fights

        private class Known { public byte Key; public int Who, Wave; public float Time; public string Anim; public byte Restarts; }

        private static readonly HashSet<byte> watchers = new HashSet<byte>();
        private static readonly Dictionary<Fighter, Known> known = new Dictionary<Fighter, Known>();
        private static CombatManager manager;
        private static byte nextKey;
        private static float nextFrame, nextSearch, goneSince;

        // ---------------------------------------------------------------- the one who watches

        private class Figure
        {
            public RectTransform Body, Bar;
            public Image Health;
            public SGAnimation Anim;
            public Vector2 Goal;
            public string Playing;
            public byte Restarts;
            public float Points = -1f;
            public bool Fresh = true;
        }

        private static readonly Dictionary<byte, Figure> figures = new Dictionary<byte, Figure>();
        private static RectTransform bodies, bars;
        private static Text caption;
        private static Image sky, ground;
        private static float lastFrame;

        /// <summary>Whose fight we look at.</summary>
        public static byte Watched { get; private set; }
        public static bool Watching { get { return Watched != Nobody; } }
        public static int Watchers { get { return watchers.Count; } }

        static Live() { Watched = Nobody; }

        public static bool CanWatch(PlayerInfo p)
        {
            return p.Id != Session.Me && p.Knows(4) && p.HasHero && p.Scene == ScenesId.Combat && !p.CanJoin && Game.InWorld && (!Battle.On || Battle.Current.Over);
        }

        public static void Watch(byte player)
        {
            Stop();
            Watched = player;
            lastFrame = Time.realtimeSinceStartup;
            Tell(player, Word.Watch, null);
        }

        public static void Stop()
        {
            if (!Watching) return;
            if (Session.Active) Tell(Watched, Word.Stop, null);
            Forget();
        }

        private static void Forget()
        {
            Watched = Nobody;
            figures.Clear();
            bodies = bars = null;
            caption = null;
            sky = ground = null;
        }

        public static void Reset()
        {
            Forget();
            watchers.Clear();
            known.Clear();
            manager = null;
        }

        public static void OnPlayerGone(byte id)
        {
            watchers.Remove(id);
            if (Watched == id) { Forget(); Overlay.CloseLive(null); }
        }

        private static void Tell(byte to, Word word, System.Action<BinaryWriter> write)
        {
            Session.Send(Msg.Live, to, w => { w.Write((byte)word); if (write != null) write(w); });
        }

        public static void Update()
        {
            if (!Session.Active) return;
            float now = Time.realtimeSinceStartup;
            if (Watching)
            {
                if (!Overlay.OnLivePage) Stop();
                else if (now - lastFrame > Patience) { Stop(); Overlay.CloseLive(Txt.T("Nie ma już czego oglądać", "There is nothing to watch any more")); }
                else Move();
            }
            if (watchers.Count == 0 || now < nextFrame) return;
            nextFrame = now + Every;
            if (manager == null && now > nextSearch)
            {
                nextSearch = now + 0.5f;
                if (Game.Scene == ScenesId.Combat) manager = Object.FindObjectOfType<CombatManager>();
                known.Clear();
            }
            if (manager != null && manager.hero != null && manager.hero.Anim != null && manager.CurrStageData != null)
            {
                goneSince = now;
                Tell(watchers, Word.Frame, WriteFrame);
            }
            else if (now - goneSince > 2.5f)
            {
                Tell(watchers, Word.End, null);
                watchers.Clear();
            }
        }

        private static void Tell(HashSet<byte> all, Word word, System.Action<BinaryWriter> write) { foreach (byte id in all) Tell(id, word, write); }

        // ---------------------------------------------------------------- what is going on here

        private static void WriteFrame(BinaryWriter w)
        {
            List<Fighter> all = new List<Fighter>();
            if (!manager.Allies.Contains(manager.hero)) all.Add(manager.hero);
            foreach (Fighter f in manager.Allies) all.Add(f);
            int ours = all.Count;
            foreach (FighterEnemy e in manager.Enemies) all.Add(e);
            foreach (KeyValuePair<Fighter, Known> k in known) // After a defeat they still stand there, but the game has taken them off its list.
                if (k.Key is FighterEnemy && k.Key != null && k.Key.gameObject.activeInHierarchy && !k.Key.State.Dead && k.Value.Wave == manager.waveNum && !all.Contains(k.Key)) all.Add(k.Key);
            w.Write(CombatManager.IsEndless || manager.stagesState == null ? "" : manager.stagesState.Location);
            w.Write((byte)Mathf.Clamp(manager.waveNum + 1, 1, 255));
            w.Write((byte)Mathf.Clamp(manager.CurrStageData.NbWaves, 1, 255));
            w.Write((byte)Mathf.Clamp(Time.timeScale * 20f, 1f, 255f));
            int there = 0;
            foreach (Fighter f in all) if (Visible(f)) there++;
            w.Write((byte)there);
            for (int i = 0; i < all.Count; i++) if (Visible(all[i])) Write(w, all[i], i < ours);
        }

        private static bool Visible(Fighter f) { return f != null && f.Anim != null && f.Anim.AnimationState != null && f.Anim.CurrAnimID != null; }

        private static void Write(BinaryWriter w, Fighter f, bool ally)
        {
            PlayerInfo player = f is FighterHero ? Session.Get(Session.Me) : Puppet.PlayerOf(f);
            FighterNpc npc = f as FighterNpc;
            int who = player != null ? -1 - player.Id : npc != null ? (int)npc.Id : 0;
            Known k;
            if (!known.TryGetValue(f, out k) || k.Who != who || !ally && k.Wave != manager.waveNum) known[f] = k = new Known { Key = nextKey++, Who = who, Wave = manager.waveNum };
            TrackEntry track = f.Anim.AnimationState.GetCurrent(0);
            string anim = f.Anim.CurrAnimID;
            float time = track == null ? 0f : track.TrackTime;
            if (anim == k.Anim && time < k.Time) k.Restarts++;
            k.Anim = anim;
            k.Time = time;
            Vector3 at = f.transform.position;
            w.Write(k.Key);
            w.Write(who);
            w.Write((byte)((ally ? 1 : 0) | (f.State.Dead ? 2 : 0) | (track != null && track.Loop ? 4 : 0) | (f.Anim.FlipX ? 8 : 0)));
            w.Write(at.x);
            w.Write(at.y);
            w.Write(Mathf.Abs(f.transform.lossyScale.x));
            w.Write(f.HealthPool.Curr);
            w.Write(f.HealthPool.Ratio);
            w.Write(anim);
            w.Write(k.Restarts);
        }

        // ---------------------------------------------------------------- and what it looks like there

        /// <summary>The window is new and still empty.</summary>
        /// <summary>The colours of the landscape, sky first.</summary>
        private static Color[] Landscape(Map.EnvironmentId place)
        {
            switch (place)
            {
                case Map.EnvironmentId.Forest: return new[] { new Color(0.36f, 0.55f, 0.50f), new Color(0.36f, 0.46f, 0.25f) };
                case Map.EnvironmentId.ForestMagic: return new[] { new Color(0.34f, 0.36f, 0.56f), new Color(0.30f, 0.37f, 0.40f) };
                case Map.EnvironmentId.Swamp: return new[] { new Color(0.45f, 0.50f, 0.38f), new Color(0.32f, 0.34f, 0.22f) };
                case Map.EnvironmentId.Cave:
                case Map.EnvironmentId.Grotto: return new[] { new Color(0.20f, 0.19f, 0.24f), new Color(0.33f, 0.30f, 0.30f) };
                case Map.EnvironmentId.Beach: return new[] { new Color(0.47f, 0.76f, 0.90f), new Color(0.86f, 0.76f, 0.52f) };
                case Map.EnvironmentId.Ship: return new[] { new Color(0.47f, 0.72f, 0.87f), new Color(0.55f, 0.38f, 0.23f) };
                case Map.EnvironmentId.MountainHigh:
                case Map.EnvironmentId.MountainLow:
                case Map.EnvironmentId.MountainTop: return new[] { new Color(0.60f, 0.76f, 0.88f), new Color(0.68f, 0.72f, 0.76f) };
                case Map.EnvironmentId.Tower: return new[] { new Color(0.30f, 0.27f, 0.33f), new Color(0.42f, 0.38f, 0.38f) };
                default: return new[] { new Color(0.47f, 0.72f, 0.87f), new Color(0.56f, 0.66f, 0.36f) };
            }
        }

        public static void Show(RectTransform stage, Text about, Image above, Image below)
        {
            sky = above;
            ground = below;
            figures.Clear();
            caption = about;
            bodies = Ui.Fill(stage, "Bodies");
            bars = Ui.Fill(stage, "Bars");
        }

        private static void ReadFrame(BinaryReader r)
        {
            lastFrame = Time.realtimeSinceStartup;
            string place = r.ReadString();
            int wave = r.ReadByte(), waves = r.ReadByte();
            float speed = r.ReadByte() / 20f;
            if (bodies == null) return;
            Color[] colours = Landscape(place.Length > 0 && Game.Save.stagesState.stagesData.Data.ContainsKey(place) ? Game.Save.stagesState.stagesData.Get(place).Environment : Map.EnvironmentId.Plain);
            sky.color = colours[0];
            ground.color = colours[1];
            string title = place.Length > 0 && Game.Save.stagesState.stagesData.Data.ContainsKey(place) ? Game.Save.stagesState.stagesData.Get(place).TitleLocalized : "";
            caption.text = title + (waves > 1 ? (title.Length > 0 ? ", " : "") + Txt.T("fala ", "wave ") + Mathf.Min(wave, waves) + "/" + waves : "");
            HashSet<byte> there = new HashSet<byte>();
            for (int n = r.ReadByte(); n > 0; n--)
            {
                byte key = r.ReadByte();
                int who = r.ReadInt32();
                int flags = r.ReadByte();
                Vector2 at = new Vector2(r.ReadSingle(), r.ReadSingle()) * Step;
                float size = r.ReadSingle(), points = r.ReadSingle(), ratio = r.ReadSingle();
                string anim = r.ReadString();
                byte restarts = r.ReadByte();
                there.Add(key);
                Figure f;
                if (!figures.TryGetValue(key, out f)) figures[key] = f = Create(who, size, (flags & 1) != 0);
                if (f.Anim == null) continue;
                f.Goal = at;
                if (f.Fresh) { f.Body.anchoredPosition = at; f.Fresh = false; Sort(); }
                f.Anim.FlipX = (flags & 8) != 0;
                bool dead = (flags & 2) != 0;
                f.Bar.gameObject.SetActive(!dead);
                f.Health.rectTransform.sizeDelta = new Vector2(104f * Mathf.Clamp01(ratio), 8f);
                if (f.Points >= 0f && Mathf.Abs(points - f.Points) >= 1f) Number(f, points - f.Points);
                f.Points = points;
                if ((f.Playing != anim || f.Restarts != restarts) && f.Anim.HasAnim(anim)) f.Anim.Play(anim, (flags & 4) != 0, null, speed, true);
                f.Playing = anim;
                f.Restarts = restarts;
            }
            foreach (byte key in new List<byte>(figures.Keys))
            {
                if (there.Contains(key)) continue;
                if (figures[key].Body != null) Object.Destroy(figures[key].Body.gameObject);
                if (figures[key].Bar != null) Object.Destroy(figures[key].Bar.gameObject);
                figures.Remove(key);
            }
        }

        private static Figure Create(int who, float size, bool ally)
        {
            Figure f = new Figure();
            PlayerInfo player = who < 0 ? Session.Get((byte)(-1 - who)) : null;
            NpcId npc = (NpcId)Mathf.Max(0, who);
            f.Body = Ui.Pin(Ui.Node(bodies, "Figure", 0f, 0f, 100f, 100f), 0.5f, 0.5f, 0f, 0f);
            f.Body.pivot = new Vector2(0.5f, 0.5f);
            f.Body.localScale = Vector3.one * size * Step / 100f;
            f.Bar = Ui.Pin(Ui.Node(bars, "Bar", 0f, 0f, 220f, 40f), 0.5f, 0.5f, 0f, 0f);
            f.Bar.pivot = new Vector2(0.5f, 0f);
            Ui.Outline(Ui.Write(Ui.Node(f.Bar, "Name", 0f, 0f, 220f, 26f), player != null ? Session.NameOf(player.Id) : Loc.Get(NpcHelper.GetNameTerm(npc)), 20,
                player != null ? player.Color : Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
            Ui.Picture(Ui.Node(f.Bar, "Back", 56f, 28f, 108f, 12f), null, new Color(0.08f, 0.04f, 0.02f, 0.9f)).raycastTarget = false;
            f.Health = Ui.Picture(Ui.Node(f.Bar, "Health", 58f, 30f, 104f, 8f), null, ally ? new Color(0.35f, 0.78f, 0.25f) : new Color(0.86f, 0.22f, 0.14f));
            f.Health.raycastTarget = false;
            try
            {
                SGAnimation anim = f.Body.gameObject.AddComponent<SGAnimation>();
                anim.SetFromResources("Live", "", who < 0 ? "Animation/Character/Soul/Soul_SkeletonData" : ResourcePath.GetSkeleton(npc), null, true);
                anim.SkelGraph.raycastTarget = false;
                if (player != null && player.Skin != null) new SoulSkin { SlotState = player.CloneSkin() }.Apply(anim);
                else if (who >= 0)
                {
                    SGSkin skin = NpcSkinData.Get(npc);
                    skin.Apply(anim);
                }
                f.Anim = anim;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Nothing to show for " + (player != null ? "a hero" : npc.ToString()) + ": " + e.Message); }
            return f;
        }

        /// <summary>Whoever stands lower is nearer and covers the others.</summary>
        private static void Sort()
        {
            List<Figure> all = new List<Figure>(figures.Values);
            all.Sort((a, b) => b.Goal.y.CompareTo(a.Goal.y));
            foreach (Figure f in all) f.Body.SetAsLastSibling();
        }

        private static void Number(Figure f, float change)
        {
            RectTransform at = Ui.Pin(Ui.Node(bars, "Number", 0f, 0f, 200f, 50f), 0.5f, 0.5f, 0f, 0f);
            at.pivot = new Vector2(0.5f, 0f);
            at.anchoredPosition = f.Bar.anchoredPosition + new Vector2(0f, 30f);
            Text text = Ui.Write(at, (change > 0f ? "+" : "") + Mathf.RoundToInt(change), change > 0f ? 28 : 36, change > 0f ? new Color(0.5f, 0.95f, 0.35f) : Color.white, Ui.Look.Loud, TextAnchor.MiddleCenter);
            Ui.Outline(text, 2.5f);
            at.DOAnchorPosY(at.anchoredPosition.y + 60f, 0.9f).SetEase(Ease.OutQuad).SetUpdate(true).OnComplete(delegate { if (at != null) Object.Destroy(at.gameObject); });
        }

        private static void Move()
        {
            if (bodies == null) return;
            float part = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
            foreach (Figure f in figures.Values)
            {
                if (f.Body == null || f.Anim == null) continue;
                f.Body.anchoredPosition = Vector2.Lerp(f.Body.anchoredPosition, f.Goal, part);
                Bone above = f.Anim.GetBone("PointAbove");
                float up = above == null ? 230f : above.WorldY * 100f;
                Vector2 bar = f.Body.anchoredPosition + new Vector2(0f, up * f.Body.localScale.y + 12f);
                f.Bar.anchoredPosition = new Vector2(bar.x, Mathf.Min(Mathf.Lerp(f.Bar.anchoredPosition.y, bar.y, f.Bar.anchoredPosition.y == 0f ? 1f : part), Height / 2f - 44f));
            }
        }

        // ---------------------------------------------------------------- messages

        public static void Handle(byte from, BinaryReader r)
        {
            switch ((Word)r.ReadByte())
            {
                case Word.Watch:
                    watchers.Add(from);
                    goneSince = Time.realtimeSinceStartup;
                    nextSearch = 0f;
                    break;
                case Word.Stop: watchers.Remove(from); break;
                case Word.Frame: if (from == Watched) ReadFrame(r); break;
                case Word.End:
                    if (from != Watched) break;
                    Forget();
                    Overlay.CloseLive(Session.NameOf(from) + Txt.T(" już nie walczy", " is not fighting any more"));
                    break;
            }
        }
    }
}
