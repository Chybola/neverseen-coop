using System;
using System.Collections.Generic;
using DG.Tweening;
using SGlibrary;
using UnityEngine;
using UnityEngine.UI;

namespace NeverseenCoop
{
    /// <summary>The windows that came with version 3.0.</summary>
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
            if (!can) w.Body.Text(Session.NameOf(to) + Txt.T(" potrzebuje do tego najnowszej wersji moda.", " needs the newest version of the mod for this."), 27, Warning, Ui.Look.Plain, TextAnchor.MiddleCenter, 14f);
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

        // ---------------------------------------------------------------- titles, emotes and the challenge of the day

        /// <summary>On our own card: which title we wear.</summary>
        private static void TitleRow(UiWindow w)
        {
            RectTransform row = w.Body.Row(72f, 14f);
            Ui.Picture(row, "Slot", Color.white);
            if (Feats.MyTitles().Count < 2)
            {
                Ui.Write(Ui.Fill(row, "Text"), Txt.T("Srebrna odznaka daje tytuł, który widać obok imienia.", "A silver badge brings a title that is shown beside your name."), 27, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleCenter);
                return;
            }
            string title = Feats.TitleOf(Session.Get(Session.Me));
            Ui.Write(Ui.Node(row, "Name", 28f, 0f, 300f, 70f), Txt.T("Tytuł obok imienia", "Title beside the name"), 28, Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleLeft);
            Ui.Outline(Ui.Write(Ui.Node(row, "Title", 430f, 0f, 500f, 70f), title ?? Txt.T("bez tytułu", "no title"), 32, title == null ? Ui.Pale : Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
            StepButton(row, "Title less", 390f, "<", delegate { Feats.NextTitle(-1); }).transform.localPosition += new Vector3(0f, 6f, 0f);
            StepButton(row, "Title more", 970f, ">", delegate { Feats.NextTitle(1); }).transform.localPosition += new Vector3(0f, 6f, 0f);
        }

        /// <summary>Above the ready messages.</summary>
        private static void EmoteRow(UiColumn c)
        {
            RectTransform[] cells = c.Split(Emotes.Count, 70f, 12f);
            for (int i = 0; i < cells.Length; i++)
            {
                int which = i;
                cells[i].name = "Emote " + i;
                Ui.Button(cells[i], "", "TabMiddle", 20, Do(delegate { Saying = false; Emotes.Say(which); }));
                Ui.Icon(Ui.Pin(Ui.Node(cells[i], "Icon", 0f, 0f, 54f, 54f), 0.5f, 0.5f, 0f, 2f), Emotes.Picture(i));
            }
        }

        private static void DailyRow(UiWindow w)
        {
            w.Body.Heading(Txt.T("WYZWANIE DNIA", "CHALLENGE OF THE DAY"), 8f);
            RectTransform row = w.Body.Row(92f, 8f);
            Ui.Picture(row, "Slot", Color.white);
            Ui.Outline(Ui.Write(Ui.Node(row, "Text", 28f, 6f, 540f, 52f), Daily.Text, 34, Daily.Over ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
            Ui.Outline(Ui.Write(Ui.Node(row, "Count", row.sizeDelta.x - 208f, 6f, 180f, 52f), Daily.Done + " / " + Daily.Need, 34, Daily.Over ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
            Bar(row, 28f, 64f, row.sizeDelta.x - 56f, 10f, (float)Daily.Done / Daily.Need);
            w.Body.Text(Daily.Over ? Txt.T("Zrobione! Jutro będzie nowe.", "Done! There will be a new one tomorrow.")
                : Txt.T("Dziś takie samo dla wszystkich. Nagroda: złoto i pół poziomu.", "The same for everybody today. Your reward: gold and half a level."), 26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 16f);
            w.Body.Heading(Txt.T("CELE DRUŻYNY", "TEAM GOALS"), 8f);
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
