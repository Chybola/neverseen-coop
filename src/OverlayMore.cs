using System;
using System.Collections.Generic;
using DG.Tweening;
using SGlibrary;
using UnityEngine;
using UnityEngine.UI;

namespace NeverseenCoop
{
    /// <summary>The windows that came with version 4.0.</summary>
    public static partial class Overlay
    {
        private const int GearOnPage = 6;

        private static bool giftGear;
        private static int gearPage;

        // ---------------------------------------------------------------- equipment as a present

        private static void GearRows(UiWindow w, byte to)
        {
            List<string> spare = Gear.Spare();
            bool can = Session.Get(to).Knows(4);
            int pages = Mathf.Max(1, (spare.Count + GearOnPage - 1) / GearOnPage);
            gearPage = Mathf.Clamp(gearPage, 0, pages - 1);
            if (!can) w.Body.Text(Session.NameOf(to) + Txt.T(" potrzebuje do tego wersji 4.0 moda.", " needs version 4.0 of the mod for this."), 27, Warning, Ui.Look.Plain, TextAnchor.MiddleCenter, 14f);
            else if (spare.Count == 0) w.Body.Text(Txt.T("Nie masz nic wolnego. Tego, co nosisz, nie można oddać.", "You have nothing to spare. What you wear cannot be given away."), 27, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 14f);
            for (int i = gearPage * GearOnPage; can && i < spare.Count && i < (gearPage + 1) * GearOnPage; i++)
            {
                string id = spare[i];
                RectTransform row = w.Body.Row(84f, 8f);
                Ui.Picture(row, "Slot", Color.white);
                Sprite picture = Gear.Picture(id);
                if (picture != null) Ui.Icon(Ui.Node(row, "Icon", 14f, 9f, 64f, 64f), picture);
                Ui.Write(Ui.Node(row, "Name", 98f, 0f, 340f, 82f), Gear.NameOf(id), 28, Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleLeft);
                Ui.Write(Ui.Node(row, "Level", 440f, 0f, 120f, 82f), Txt.T("poziom ", "level ") + Gear.LevelOf(id), 25, Ui.Gold, Ui.Look.Plain, TextAnchor.MiddleRight);
                Ui.Button(RightEnd(row, 130f, 62f), Txt.T("DAJ", "GIVE"), "ButtonRed", 28, Do(delegate { Gear.Give(to, id); }));
            }
            if (can && pages > 1) Pages(w, gearPage, pages, delegate(int turn) { gearPage += turn; });
        }

        private static void Pages(UiWindow w, int page, int pages, Action<int> turn)
        {
            RectTransform[] b = w.Body.Split(3, 56f, 0f);
            UiButton back = Ui.Button(b[0], Txt.T("WSTECZ", "BACK"), "TabMiddle", 26, Do(delegate { turn(-1); }));
            Ui.Write(b[1], (page + 1) + " / " + pages, 28, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter);
            UiButton next = Ui.Button(b[2], Txt.T("DALEJ", "NEXT"), "TabMiddle", 26, Do(delegate { turn(1); }));
            if (page == 0) back.Off();
            if (page == pages - 1) next.Off();
        }

        // ---------------------------------------------------------------- a vote about gold

        private static void BuildVote(RectTransform root)
        {
            RectTransform box = Ui.Pin(Ui.Node(root, "Window", 0f, 0f, 760f, 236f), 0.5f, 1f, 0f, -96f);
            Ui.Picture(box, "FramePopUp", Color.white);
            UiColumn c = new UiColumn(box, 60f, 48f, 640f);
            c.Text(Session.NameOf(Votes.Asker) + Txt.T(" chce wydać dużo złota: ", " wants to spend a lot of gold: ") + Votes.AskedPrice, 34, Ui.Ink, Ui.Look.Loud, TextAnchor.MiddleCenter, 0f);
            c.Text(Txt.T("Brak odpowiedzi przez 20 sekund to zgoda.", "No answer within 20 seconds means yes."), 28, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 10f);
            RectTransform[] b = c.Split(2, 72f, 0f);
            Ui.Button(b[0], Txt.T("ZGODA (", "OK (") + Plugin.JoinKey + ")", "ButtonRed", 30, Do(delegate { Votes.Answer(true); }));
            Ui.Button(b[1], Txt.T("NIE (", "NO (") + Plugin.DeclineKey + ")", "TabMiddle", 30, Do(delegate { Votes.Answer(false); }));
            box.sizeDelta = new Vector2(760f, c.Y + 46f);
        }
    }
}
