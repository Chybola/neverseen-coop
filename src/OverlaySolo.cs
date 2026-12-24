using UnityEngine;
using UnityEngine.UI;
using system;

namespace NeverseenCoop
{
    /// <summary>The window for taking a hero from the single-player game to co-op and back.</summary>
    public static partial class Overlay
    {
        private static int freeSlot;

        private static void OpenSolo(bool toSolo)
        {
            if (!OnTitle) return;
            SoloHeroes.Search(toSolo);
            freeSlot = SoloHeroes.FreeSlot;
            IsOpen = true;
            page = Page.Solo;
        }

        private static void BuildSolo(RectTransform root)
        {
            bool toSolo = SoloHeroes.ToSolo;
            UiWindow w = Window(root, 1180f, Txt.T("PRZENIEŚ POSTAĆ", "MOVE A HERO"), CloseWindow);
            RectTransform[] ways = w.Body.Split(2, 70f, 18f);
            Ui.Button(ways[0], Txt.T("Z SOLO DO CO-OPA", "FROM SOLO TO CO-OP"), toSolo ? "TabMiddle" : "TabMiddleSelected", 30, Do(delegate { OpenSolo(false); }));
            Ui.Button(ways[1], Txt.T("Z CO-OPA DO SOLO", "FROM CO-OP TO SOLO"), toSolo ? "TabMiddleSelected" : "TabMiddle", 30, Do(delegate { OpenSolo(true); }));
            w.Body.Text(Txt.T("Przenosi się kopia, a postać zostaje też tam, gdzie była.", "A copy is made, and the hero also stays where they were."),
                30, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter, 4f);
            w.Body.Text(Session.IsHost || toSolo
                ? Txt.T("Z WYSPĄ: razem ze złotem, domem, obozem i mapą.  SAMA POSTAĆ: na nowej wyspie.", "WITH ISLAND: also the gold, home, camp and map.  HERO ONLY: on a new island.")
                : Txt.T("Wyspa i złoto są hosta, więc przychodzi sama postać.", "The island and the gold are the host's, so only the hero comes along."),
                26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 22f);
            if (SoloHeroes.Found.Count == 0)
                w.Body.Text(toSolo ? Txt.T("Nie masz jeszcze żadnej postaci w co-opie.", "There is no hero in your co-op game yet.")
                    : Txt.T("Nie masz jeszcze żadnej postaci w grze solo.", "There is no hero in your solo game yet."), 30, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter, 18f);
            foreach (SoloHeroes.Entry entry in SoloHeroes.Found) SoloRow(w.Body.Row(110f, 10f), entry);
            if (freeSlot < 0)
                w.Body.Text(toSolo ? Txt.T("Wszystkie miejsca w grze solo są zajęte. Usuń tam najpierw jedną postać.", "All solo slots are taken. Delete a hero there first.")
                    : Txt.T("Wszystkie miejsca w co-opie są zajęte. Usuń najpierw jedną postać na ekranie startowym.", "All co-op slots are taken. Delete a hero on the title screen first."),
                    27, Warning, Ui.Look.Bold, TextAnchor.MiddleCenter, 8f);
            w.Body.Y += 12f;
            Ui.Button(Middle(w.Body.Row(80f, 0f), 300f), Txt.T("WRÓĆ", "BACK"), "TabMiddle", 32, CloseWindow);
            w.Finish();
        }

        private static void SoloRow(RectTransform row, SoloHeroes.Entry entry)
        {
            Ui.Picture(row, "Slot", Color.white);
            Ui.Portrait(Ui.Node(row, "Face", 8f, 7f, 96f, 96f), entry.Hero);
            Text name = Ui.Write(Ui.Node(row, "Name", 124f, 10f, 420f, 50f), entry.Hero.Name.ToUpper(), 36, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleLeft);
            Ui.Outline(name, 2.5f);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 20;
            name.resizeTextMaxSize = 36;
            Ui.Outline(Ui.Write(Ui.Node(row, "Level", 124f, 60f, 140f, 36f), Txt.T("POZ. ", "LV. ") + entry.Hero.Level, 27, Color.white, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
            Ui.Write(Ui.Node(row, "Played", 270f, 60f, 270f, 36f), entry.Played, 26, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleLeft);
            bool choice = Session.IsHost || SoloHeroes.ToSolo;
            UiButton only = RowButton(row, 0f, 260f, choice ? Txt.T("SAMA POSTAĆ", "HERO ONLY") : Txt.T("WEŹ DO CO-OPA", "TAKE TO CO-OP"), delegate { TakeSolo(entry, false); });
            if (freeSlot < 0) only.Off();
            if (!choice) return;
            UiButton all = RowButton(row, 268f, 260f, Txt.T("Z WYSPĄ", "WITH ISLAND"), delegate { TakeSolo(entry, true); });
            if (freeSlot < 0) all.Off();
        }

        private static void TakeSolo(SoloHeroes.Entry entry, bool withIsland)
        {
            if (!OnTitle) return;
            bool taken = SoloHeroes.Take(entry, withIsland);
            IsOpen = false;
            if (!taken) { Toast(Txt.T("Nie udało się przenieść tej postaci", "This hero could not be brought over"), true); return; }
            if (SoloHeroes.ToSolo) { Toast(entry.Hero.Name + Txt.T(" jest już w grze solo. Zobaczysz tę postać po wyjściu z co-opa.", " is in your solo game now. You will see that hero when you leave co-op."), false, 8f); return; }
            Toast(entry.Hero.Name + Txt.T(" jest już w co-opie. Kliknij tę postać, żeby zacząć.", " is in co-op now. Click that hero to start."), false, 8f);
            MainBase.sceneManager.LoadScene(ScenesId.MainTitle); // Draws the slots again.
        }
    }
}
