using System;
using System.Collections.Generic;
using AnimationSpine;
using DG.Tweening;
using Hero;
using SGlibrary;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.UI.Extensions;

namespace NeverseenCoop
{
    /// <summary>
    /// Builds windows from the game's own parchment, buttons and fonts, so the co-op menus look like the rest of the game.
    /// All sizes are in pixels of a 1920x1080 screen, like in the game itself.
    /// </summary>
    public static class Ui
    {
        public static readonly Color Dark = new Color32(0x14, 0x0C, 0x05, 0xFF);
        public static readonly Color Ink = new Color32(0x4B, 0x32, 0x14, 0xFF);
        public static readonly Color Faded = new Color32(0x7F, 0x63, 0x39, 0xFF);
        public static readonly Color Gold = new Color32(0xF9, 0xAB, 0x39, 0xFF);
        public static readonly Color Pale = new Color32(0xE8, 0xD9, 0xB5, 0xFF);

        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        private static Material glow;
        private static float nextSearch;
        private static RectTransform hud, windows, notes;

        public static RectTransform Hud { get { Create(); return hud; } }
        public static RectTransform Windows { get { Create(); return windows; } }
        public static RectTransform Notes { get { Create(); return notes; } }

        /// <summary>The game loads its interface together with the first scene; before that there is nothing to build from.</summary>
        public static bool Ready
        {
            get
            {
                if (sprites.ContainsKey("FramePopUp") && fonts.Count > 0) return true;
                if (Time.realtimeSinceStartup < nextSearch) return false;
                nextSearch = Time.realtimeSinceStartup + 1f;
                foreach (Sprite s in Resources.FindObjectsOfTypeAll<Sprite>()) if (!sprites.ContainsKey(s.name)) sprites.Add(s.name, s);
                foreach (Font f in Resources.FindObjectsOfTypeAll<Font>()) if (!fonts.ContainsKey(f.name)) fonts.Add(f.name, f);
                foreach (Material m in Resources.FindObjectsOfTypeAll<Material>()) if (m.name == "OutlineButton") glow = m;
                if (sprites.ContainsKey("FramePopUp")) KeepOnlyUsed();
                return sprites.ContainsKey("FramePopUp") && fonts.Count > 0;
            }
        }

        private static readonly string[] Used =
        {
            "FramePopUp", "DialogTitle", "ButtonRed", "TabMiddle", "TabMiddleSelected", "ButtonOutline", "Slot", "SlotSelected",
            "FramePaper", "IconCross", "ButtonSquareLeft"
        };

        /// <summary>A sprite we hold stays in memory for good, so hold only the few we need.</summary>
        private static void KeepOnlyUsed()
        {
            Dictionary<string, Sprite> all = new Dictionary<string, Sprite>(sprites);
            sprites.Clear();
            foreach (string name in Used)
            {
                Sprite s;
                if (all.TryGetValue(name, out s)) sprites.Add(name, s);
                else Plugin.Log.LogWarning("The game has no picture called " + name);
            }
        }

        private static void Create()
        {
            if (hud != null) return;
            GameObject go = new GameObject("NeverseenCoopUi");
            UnityEngine.Object.DontDestroyOnLoad(go);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            hud = Fill(go.transform, "Hud");
            windows = Fill(go.transform, "Windows");
            notes = Fill(go.transform, "Notes");
        }

        // ---------------------------------------------------------------- pieces

        public static RectTransform Node(Transform parent, string name, float x, float y, float width, float height)
        {
            RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(width, height);
            return r;
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            RectTransform r = Node(parent, name, 0f, 0f, 0f, 0f);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            return r;
        }

        /// <summary>Places a node by a point of its parent, for example (0.5, 1) for the middle of the upper edge.</summary>
        public static RectTransform Pin(RectTransform r, float anchorX, float anchorY, float x, float y)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(anchorX, anchorY);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        public static Image Picture(RectTransform on, string sprite, Color color)
        {
            Image i = on.gameObject.AddComponent<Image>();
            Sprite s;
            if (sprite != null && sprites.TryGetValue(sprite, out s))
            {
                i.sprite = s;
                i.type = s.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            }
            else if (sprite != null) color = Color.Lerp(color, Ink, 0.7f);
            i.color = color;
            return i;
        }

        /// <summary>A picture that the game itself loads by name, such as an item.</summary>
        public static void Icon(RectTransform on, Sprite picture)
        {
            Image i = on.gameObject.AddComponent<Image>();
            i.sprite = picture;
            i.preserveAspect = true;
            i.raycastTarget = false;
        }

        /// <summary>The game's dark plate is half transparent, which is hard to read over a bright landscape.</summary>
        public static void Plate(RectTransform on)
        {
            Picture(on, "Slot", Color.white);
            RectTransform more = Fill(on, "Plate");
            Picture(more, "Slot", Color.white).raycastTarget = false;
        }

        public enum Look { Loud, Bold, Plain }

        public static Text Write(RectTransform on, string text, int size, Color color, Look look, TextAnchor align)
        {
            Text t = on.gameObject.AddComponent<Text>();
            t.font = FontFor(look);
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        private static Font FontFor(Look look)
        {
            // The game's usual letters have no Russian ones. Chinese ones come from Windows, as in the rest of the game.
            if (Txt.Code == "ru" && UISettings.RussianFont != null) return UISettings.RussianFont;
            string[] names = look == Look.Loud
                ? new[] { "FiraSansExtraCondensed-Black", "FiraSansExtraCondensed-ExtraBold", "FiraSansExtraCondensed-Bold" }
                : look == Look.Bold
                    ? new[] { "FiraSansExtraCondensed-Bold", "FiraSansExtraCondensed-ExtraBold" }
                    : new[] { "FiraSansExtraCondensed-Medium", "FiraSansExtraCondensed-Regular" };
            Font f;
            foreach (string name in names) if (fonts.TryGetValue(name, out f) && f != null) return f;
            foreach (Font any in fonts.Values) if (any != null) return any;
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        public static void Outline(Graphic on, float width)
        {
            NicerOutline o = on.gameObject.AddComponent<NicerOutline>();
            o.effectColor = Dark;
            o.effectDistance = new Vector2(width, -width);
        }

        public static UiButton Button(RectTransform on, string text, string frame, int size, Action clicked)
        {
            Picture(on, frame, Color.white);
            UiButton b = on.gameObject.AddComponent<UiButton>();
            b.Clicked = clicked;
            RectTransform ring = Fill(on, "Glow");
            ring.offsetMin = new Vector2(6f, 7f);
            ring.offsetMax = new Vector2(-6f, -5f);
            b.Glow = Picture(ring, "ButtonOutline", Color.white);
            if (glow != null) b.Glow.material = glow;
            b.Glow.raycastTarget = false;
            b.Glow.enabled = false;
            RectTransform title = Fill(on, "Title");
            title.offsetMin = new Vector2(16f, 10f);
            title.offsetMax = new Vector2(-16f, -4f);
            Text t = Write(title, text, size, Color.white, Look.Bold, TextAnchor.MiddleCenter);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 14;
            t.resizeTextMaxSize = size;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            Outline(t, 2.5f);
            return b;
        }

        public static InputField Input(RectTransform on, string text, string hint, Action<string> changed)
        {
            Image back = Picture(on, "Slot", Color.white);
            RectTransform area = Fill(on, "Text");
            area.offsetMin = new Vector2(20f, 6f);
            area.offsetMax = new Vector2(-20f, -6f);
            Text t = Write(area, "", 30, Color.white, Look.Plain, TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            RectTransform empty = Fill(on, "Hint");
            empty.offsetMin = area.offsetMin;
            empty.offsetMax = area.offsetMax;
            Text h = Write(empty, hint, 28, new Color(1f, 1f, 1f, 0.35f), Look.Plain, TextAnchor.MiddleLeft);
            InputField f = on.gameObject.AddComponent<InputField>();
            f.targetGraphic = back;
            f.transition = Selectable.Transition.None;
            f.textComponent = t;
            f.placeholder = h;
            f.characterLimit = 60;
            f.customCaretColor = true;
            f.caretColor = Gold;
            f.caretWidth = 3;
            f.selectionColor = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
            f.text = text;
            f.onValueChanged.AddListener(v => changed(v));
            return f;
        }

        /// <summary>The head of a player's hero, dressed like the real one.</summary>
        public static void Portrait(RectTransform on, PlayerInfo player)
        {
            Picture(on, "Slot", Color.white).raycastTarget = false;
            RectTransform window = Fill(on, "Window");
            window.offsetMin = new Vector2(4f, 5f);
            window.offsetMax = new Vector2(-4f, -4f);
            Image shape = Picture(window, null, Color.white);
            shape.raycastTarget = false;
            window.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            if (player.Skin != null)
            {
                try
                {
                    float scale = on.sizeDelta.y / 245f;
                    RectTransform body = Pin(Node(window, "Hero", 0f, 0f, 100f, 100f), 0.5f, 0.5f, 0f, 0f);
                    SGAnimation anim = body.gameObject.AddComponent<SGAnimation>();
                    anim.SetFromResources("Portrait", "", "Animation/Character/Soul/Soul_SkeletonData", null, true);
                    anim.SkelGraph.raycastTarget = false;
                    new SoulSkin { SlotState = player.CloneSkin() }.Apply(anim);
                    anim.Play("idle", true);
                    anim.Skeleton.UpdateWorldTransform();
                    Spine.Bone head = anim.GetBone("Head");
                    body.localScale = Vector3.one * scale;
                    body.anchoredPosition = new Vector2(-head.WorldX * 100f - 2f, -head.WorldY * 100f - 78f) * scale;
                }
                catch (Exception e) { Plugin.Log.LogWarning("No portrait: " + e.Message); }
            }
            RectTransform edge = Fill(on, "Edge");
            Image line = Picture(edge, "SlotSelected", player.Color);
            line.raycastTarget = false;
        }

        public static void Play(string sound)
        {
            try { Sfx.Play(sound); } catch (Exception) { }
        }
    }

    /// <summary>A button that glows, moves and sounds like the ones of the game.</summary>
    public class UiButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Action Clicked;
        public Image Glow;
        private bool off;

        /// <summary>A grey button that cannot be pressed.</summary>
        public UiButton Off()
        {
            off = true;
            foreach (Graphic g in GetComponentsInChildren<Graphic>(true)) g.color *= new Color(0.55f, 0.55f, 0.55f, 0.9f);
            return this;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (off) return;
            Glow.enabled = true;
            Scale(1.04f);
            Ui.Play("ButtonEnterBase");
        }

        public void OnPointerExit(PointerEventData e)
        {
            Glow.enabled = false;
            Scale(1f);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (off) return;
            Scale(0.95f);
            Ui.Play("ButtonDownBase");
        }

        public void OnPointerUp(PointerEventData e) { Scale(1f); }

        public void OnPointerClick(PointerEventData e)
        {
            if (!off && e.button == PointerEventData.InputButton.Left && Clicked != null) Clicked();
        }

        private void Scale(float to)
        {
            transform.DOKill();
            transform.DOScale(to, 0.12f).SetEase(Ease.OutQuad).SetUpdate(true);
        }

        private void OnDestroy() { transform.DOKill(); }
    }

    /// <summary>Stacks rows from top to bottom.</summary>
    public class UiColumn
    {
        public readonly RectTransform Parent;
        public readonly float Left, Width;
        public float Y;

        public UiColumn(RectTransform parent, float left, float top, float width)
        {
            Parent = parent;
            Left = left;
            Y = top;
            Width = width;
        }

        public RectTransform Row(float height, float gap)
        {
            RectTransform r = Ui.Node(Parent, "Row", Left, Y, Width, height);
            Y += height + gap;
            return r;
        }

        public Text Text(string text, int size, Color color, Ui.Look look, TextAnchor align, float gap)
        {
            RectTransform r = Ui.Node(Parent, "Text", Left, Y, Width, size);
            Text t = Ui.Write(r, text, size, color, look, align);
            float height = Mathf.Ceil(t.preferredHeight);
            r.sizeDelta = new Vector2(Width, height);
            Y += height + gap;
            return t;
        }

        /// <summary>A small heading with a line on both sides.</summary>
        public void Heading(string text, float gap)
        {
            RectTransform r = Row(38f, gap);
            Text t = Ui.Write(r, text, 32, Ui.Ink, Ui.Look.Loud, TextAnchor.MiddleCenter);
            float side = (Width - t.preferredWidth) / 2f - 18f;
            if (side < 20f) return;
            Color line = new Color(Ui.Faded.r, Ui.Faded.g, Ui.Faded.b, 0.6f);
            Ui.Picture(Ui.Node(r, "Line", 0f, 19f, side, 3f), null, line).raycastTarget = false;
            Ui.Picture(Ui.Node(r, "Line", Width - side, 19f, side, 3f), null, line).raycastTarget = false;
        }

        /// <summary>Buttons next to each other, all equally wide.</summary>
        public RectTransform[] Split(int count, float height, float gap)
        {
            const float Between = 18f;
            RectTransform row = Row(height, gap);
            float width = (Width - Between * (count - 1)) / count;
            RectTransform[] cells = new RectTransform[count];
            for (int i = 0; i < count; i++) cells[i] = Ui.Node(row, "Cell", i * (width + Between), 0f, width, height);
            foreach (RectTransform cell in cells)
            {
                // Buttons grow around their middle.
                cell.pivot = new Vector2(0.5f, 0.5f);
                cell.anchoredPosition += new Vector2(width / 2f, -height / 2f);
            }
            return cells;
        }
    }

    /// <summary>A parchment window with a title plate. Fill Body from top to bottom, then call Finish.</summary>
    public class UiWindow
    {
        public readonly RectTransform Frame;
        public readonly UiColumn Body;

        public UiWindow(RectTransform parent, float width, string title, Action close)
        {
            Frame = Ui.Pin(Ui.Node(parent, "Window", 0f, 0f, width, 100f), 0.5f, 0.5f, 0f, 0f);
            Ui.Picture(Frame, "FramePopUp", Color.white);
            Body = new UiColumn(Frame, 66f, 96f, width - 132f);

            RectTransform plate = Ui.Pin(Ui.Node(Frame, "Plate", 0f, 0f, 300f, 100f), 0.5f, 1f, 0f, 34f);
            Ui.Picture(plate, "DialogTitle", Color.white);
            RectTransform label = Ui.Fill(plate, "Title");
            label.offsetMax = new Vector2(0f, 2f);
            Text t = Ui.Write(label, title, 46, Color.white, Ui.Look.Loud, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Outline(t, 3f);
            plate.sizeDelta = new Vector2(Mathf.Clamp(t.preferredWidth + 130f, 300f, width - 60f), 100f);

            if (close == null) return;
            RectTransform cross = Ui.Pin(Ui.Node(Frame, "Close", 0f, 0f, 78f, 77f), 1f, 1f, 26f, 22f);
            cross.pivot = new Vector2(0.5f, 0.5f);
            cross.anchoredPosition = new Vector2(-14f, -14f);
            Ui.Button(cross, "", "ButtonSquareLeft", 10, close);
            Image icon = Ui.Picture(Ui.Pin(Ui.Node(cross, "Icon", 0f, 0f, 28f, 28f), 0.5f, 0.5f, 0f, 2f), "IconCross", Color.white);
            icon.raycastTarget = false;
            Ui.Outline(icon, 2.5f);
        }

        public void Finish()
        {
            Frame.sizeDelta = new Vector2(Frame.sizeDelta.x, Body.Y + 48f);
        }
    }

    /// <summary>A part of the screen that is built again only when what it shows has changed.</summary>
    public class UiView
    {
        private readonly Func<RectTransform> parent;
        private RectTransform root;
        private string kind, state;

        public UiView(Func<RectTransform> parent) { this.parent = parent; }

        public bool Visible { get { return kind != null; } }

        /// <summary>Kind says which window it is (null for none); state is everything on it that can change.</summary>
        public void Show(string newKind, string newState, Action<RectTransform> build)
        {
            if (newKind != null) newState = Txt.Code + newState; // Everything is written again after a change of language.
            if (newKind == kind && newState == state) return;
            bool appears = newKind != kind;
            if (root != null)
            {
                root.gameObject.SetActive(false);
                foreach (Transform child in root) child.DOKill();
                UnityEngine.Object.Destroy(root.gameObject);
                root = null;
            }
            kind = newKind;
            state = newState;
            if (kind == null) return;
            root = Ui.Fill(parent(), kind);
            build(root);
            if (!appears) return;
            foreach (Transform child in root)
            {
                if (child.name != "Window") continue;
                child.localScale = Vector3.one * 0.8f;
                child.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true);
            }
        }

        public void Hide() { Show(null, null, null); }
    }
}
