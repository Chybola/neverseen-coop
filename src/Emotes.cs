using System;
using System.IO;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>
    /// Small pictures over the heads of the heroes. They travel as ready messages with a number that older versions do not know and skip.
    /// The pictures are drawn here, so the mod needs no files of its own.
    /// </summary>
    public static class Emotes
    {
        public const int First = 100, Count = 6;
        private const int Size = 128;

        private static readonly Color ink = new Color(0.23f, 0.13f, 0.07f), yellow = new Color(1f, 0.82f, 0.27f), red = new Color(0.90f, 0.24f, 0.22f),
            orange = new Color(0.97f, 0.47f, 0.27f), blue = new Color(0.38f, 0.72f, 0.98f), white = new Color(1f, 1f, 1f, 0.75f);
        private static readonly Sprite[] pictures = new Sprite[Count];
        private static Color[] canvas;
        private static float quietUntil;

        public static string Name(int which)
        {
            switch (which)
            {
                case 0: return Txt.T("śmiech", "laughing");
                case 1: return Txt.T("brawo", "bravo");
                case 2: return Txt.T("serce", "love");
                case 3: return Txt.T("szok", "wow");
                case 4: return Txt.T("smutek", "sad");
                default: return Txt.T("złość", "angry");
            }
        }

        public static void Say(int which)
        {
            if (!Session.Active || which < 0 || which >= Count || Time.realtimeSinceStartup < quietUntil) return;
            quietUntil = Time.realtimeSinceStartup + 0.7f;
            Session.Send(Msg.Say, Session.All, w => w.Write((byte)(First + which)));
            Show(Session.Me, which);
        }

        public static void Show(byte from, int which)
        {
            if (which < 0 || which >= Count) return; // From a later version.
            Ui.Play("ScoreOK");
            if (Marks.Emote(from, which) || Overlay.EmoteBeside(from, which)) return;
            Overlay.Toast((from == Session.Me ? Txt.T("Ty", "You") : Session.NameOf(from)) + ": " + Name(which), false, 4f, true);
        }

        // ---------------------------------------------------------------- the pictures

        public static Sprite Picture(int which)
        {
            if (pictures[which] == null) pictures[which] = Draw(which);
            return pictures[which];
        }

        private static Sprite Draw(int which)
        {
            canvas = new Color[Size * Size];
            if (which == 1) Thumb();
            else if (which == 2)
            {
                Paint(p => Heart(p) - 0.07f, ink);
                Paint(Heart, red);
                Paint(p => Disc(p, -0.4f, 0.36f, 0.13f), white);
            }
            else
            {
                Paint(p => Disc(p, 0f, 0f, 0.92f), ink);
                Paint(p => Disc(p, 0f, 0f, 0.84f), which == 5 ? orange : yellow);
                if (which == 0) Laughing(); else if (which == 3) Surprised(); else if (which == 4) Sad(); else Angry();
            }
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(canvas);
            texture.Apply(false, true);
            canvas = null;
            return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f));
        }

        private static void Laughing()
        {
            Both(x => Paint(p => Mathf.Min(Line(p, x * 0.52f, 0.14f, x * 0.34f, 0.34f, 0.055f), Line(p, x * 0.34f, 0.34f, x * 0.16f, 0.14f, 0.055f)), ink));
            Func<Vector2, float> mouth = p => Mathf.Max(Disc(p, 0f, -0.08f, 0.5f), p.y + 0.08f);
            Paint(mouth, ink);
            Paint(p => Mathf.Max(mouth(p) + 0.03f, Disc(p, 0f, -0.62f, 0.3f)), red);
            Both(x => Paint(p => Disc(p, x * 0.68f, 0.02f, 0.14f), blue));
        }

        private static void Surprised()
        {
            Both(x => { Paint(p => Disc(p, x * 0.3f, 0.2f, 0.12f), ink); Paint(p => Line(p, x * 0.44f, 0.5f, x * 0.2f, 0.56f, 0.045f), ink); });
            Paint(p => Disc(p, 0f, -0.36f, 0.23f), ink);
            Paint(p => Disc(p, 0f, -0.42f, 0.13f), red);
        }

        private static void Sad()
        {
            Both(x => { Paint(p => Disc(p, x * 0.3f, 0.12f, 0.11f), ink); Paint(p => Line(p, x * 0.5f, 0.36f, x * 0.2f, 0.48f, 0.045f), ink); });
            Paint(p => Arc(p, 0f, -0.8f, 0.42f, 0.055f), ink);
            Paint(p => Line(p, 0.42f, -0.02f, 0.44f, -0.26f, 0.1f), blue);
        }

        private static void Angry()
        {
            Both(x => { Paint(p => Disc(p, x * 0.3f, 0.08f, 0.11f), ink); Paint(p => Line(p, x * 0.54f, 0.44f, x * 0.16f, 0.24f, 0.06f), ink); });
            Paint(p => Arc(p, 0f, -0.82f, 0.42f, 0.06f), ink);
        }

        private static void Thumb()
        {
            Func<Vector2, float> hand = p => Mathf.Min(Box(p, 0.14f, -0.26f, 0.44f, 0.4f, 0.16f), Line(p, -0.06f, 0.05f, 0.1f, 0.62f, 0.17f)), cuff = p => Box(p, -0.62f, -0.28f, 0.16f, 0.44f, 0.06f);
            Paint(p => Mathf.Min(hand(p), cuff(p)) - 0.075f, ink);
            Paint(cuff, blue);
            Paint(hand, yellow);
            for (int i = 0; i < 3; i++)
            {
                float y = -0.04f - i * 0.21f;
                Paint(p => Line(p, 0.26f, y, 0.52f, y, 0.025f), ink);
            }
        }

        private static void Both(Action<float> draw) { draw(-1f); draw(1f); }

        /// <summary>Lays a shape over the picture. A shape says for every point how far away its edge is, less than zero on the inside.</summary>
        private static void Paint(Func<Vector2, float> shape, Color color)
        {
            for (int i = 0; i < canvas.Length; i++)
            {
                float part = Mathf.Clamp01(0.5f - shape(new Vector2((i % Size + 0.5f) / Size * 2f - 1f, (i / Size + 0.5f) / Size * 2f - 1f)) * Size / 2f) * color.a;
                if (part <= 0f) continue;
                Color under = canvas[i];
                float rest = under.a * (1f - part), all = part + rest;
                canvas[i] = new Color((color.r * part + under.r * rest) / all, (color.g * part + under.g * rest) / all, (color.b * part + under.b * rest) / all, all);
            }
        }

        private static float Disc(Vector2 p, float x, float y, float radius) { return (p - new Vector2(x, y)).magnitude - radius; }

        private static float Line(Vector2 p, float x1, float y1, float x2, float y2, float radius)
        {
            Vector2 a = new Vector2(x1, y1), way = new Vector2(x2, y2) - a;
            return (p - a - way * Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude)).magnitude - radius;
        }

        private static float Box(Vector2 p, float x, float y, float halfWidth, float halfHeight, float round)
        {
            Vector2 far = new Vector2(Mathf.Abs(p.x - x) - halfWidth + round, Mathf.Abs(p.y - y) - halfHeight + round);
            return new Vector2(Mathf.Max(far.x, 0f), Mathf.Max(far.y, 0f)).magnitude + Mathf.Min(Mathf.Max(far.x, far.y), 0f) - round;
        }

        /// <summary>The upper part of a circle, a mouth that points down.</summary>
        private static float Arc(Vector2 p, float x, float y, float radius, float thick)
        {
            Vector2 from = new Vector2(Mathf.Abs(p.x - x), p.y - y);
            if (from.y > from.x * 0.7f) return Mathf.Abs(from.magnitude - radius) - thick;
            return (from - new Vector2(1f, 0.7f).normalized * radius).magnitude - thick;
        }

        private static float Heart(Vector2 at)
        {
            const float Scale = 1.45f;
            Vector2 p = new Vector2(Mathf.Abs(at.x), at.y) / Scale + new Vector2(0f, 0.55f);
            float far;
            if (p.x + p.y > 1f) far = (p - new Vector2(0.25f, 0.75f)).magnitude - 0.3536f;
            else
            {
                float middle = 0.5f * Mathf.Max(p.x + p.y, 0f);
                far = Mathf.Sqrt(Mathf.Min((p - new Vector2(0f, 1f)).sqrMagnitude, (p - new Vector2(middle, middle)).sqrMagnitude)) * Mathf.Sign(p.x - p.y);
            }
            return far * Scale;
        }
    }
}
