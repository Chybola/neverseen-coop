using UnityEngine;
using UnityEngine.UI;
using system;

namespace NeverseenCoop
{
    /// <summary>The window for taking a hero from the single-player game to co-op.</summary>
    public static partial class Overlay
    {
        private static int freeSlot;

        private static void OpenSolo()
        {
            if (!OnTitle) return;
            SoloHeroes.Search();
            freeSlot = SoloHeroes.FreeSlot;
            IsOpen = true;
            page = Page.Solo;
        }

        private static void BuildSolo(RectTransform root)
        {
            UiWindow w = Window(root, 1180f, Txt.T("POSTAĆ Z GRY SOLO", "HERO FROM THE SOLO GAME"), CloseWindow);
            w.Body.Text(Txt.T("Do co-opa trafia kopia. Twoja gra solo zostaje bez zmian.", "Co-op gets a copy. Your solo game stays as it is."),
                30, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter, 4f);
            w.Body.Text(Session.IsHost
                ? Txt.T("Z WYSPĄ: razem ze złotem, domem, obozem i mapą.  SAMA POSTAĆ: zaczynacie na nowej wyspie.", "WITH ISLAND: also your gold, home, camp and map.  HERO ONLY: you start on a new island.")
                : Txt.T("Wyspa i złoto są hosta, więc przychodzi sama postać.", "The island and the gold are the host's, so only the hero comes along."),
                26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 22f);
            if (SoloHeroes.Found.Count == 0)
                w.Body.Text(Txt.T("Nie masz jeszcze żadnej postaci w grze solo.", "There is no hero in your solo game yet."), 30, Ui.Ink, Ui.Look.Bold, TextAnchor.MiddleCenter, 18f);
            foreach (SoloHeroes.Entry entry in SoloHeroes.Found) SoloRow(w.Body.Row(110f, 10f), entry);
            if (freeSlot < 0)
                w.Body.Text(Txt.T("Wszystkie miejsca w co-opie są zajęte. Usuń najpierw jedną postać na ekranie startowym.", "All co-op slots are taken. Delete a hero on the title screen first."),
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
            UiButton only = RowButton(row, 0f, 260f, Session.IsHost ? Txt.T("SAMA POSTAĆ", "HERO ONLY") : Txt.T("WEŹ DO CO-OPA", "TAKE TO CO-OP"), delegate { TakeSolo(entry, false); });
            if (freeSlot < 0) only.Off();
            if (!Session.IsHost) return;
            UiButton all = RowButton(row, 268f, 260f, Txt.T("Z WYSPĄ", "WITH ISLAND"), delegate { TakeSolo(entry, true); });
            if (freeSlot < 0) all.Off();
        }

        private static void TakeSolo(SoloHeroes.Entry entry, bool withIsland)
        {
            if (!OnTitle) return;
            bool taken = SoloHeroes.Take(entry, withIsland);
            IsOpen = false;
            if (!taken) { Toast(Txt.T("Nie udało się przenieść tej postaci", "This hero could not be brought over"), true); return; }
            Toast(entry.Hero.Name + Txt.T(" jest już w co-opie. Kliknij tę postać, żeby zacząć.", " is in co-op now. Click that hero to start."), false, 8f);
            MainBase.sceneManager.LoadScene(ScenesId.MainTitle); // Draws the slots again.
        }
    }
}
