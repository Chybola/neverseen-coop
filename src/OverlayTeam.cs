using System;
using System.Collections.Generic;
using DG.Tweening;
using Map;
using SGlibrary;
using UnityEngine;
using UnityEngine.UI;

namespace NeverseenCoop
{
    /// <summary>The windows that came with version 3.0: the card of a hero, the goals of the party, the journal, the settings in tabs and the panel in a fight.</summary>
    public static partial class Overlay
    {
        private const int JournalLines = 14;
        private static readonly Color Warning = new Color(0.63f, 0.11f, 0.03f);

        private static byte cardOf;
        private static bool giftFromCard;
        private static int tab, shownCombo;

        private static bool IsAway(byte player)
        {
            PlayerInfo p = Session.Get(player);
            return p != null && p.Away;
        }

        /// <summary>A small square standing on its corner.</summary>
        private static void Diamond(RectTransform on, float x, float y, float size, Color color)
        {
            RectTransform back = Ui.Node(on, "Badge", x, y, size + 5f, size + 5f), front;
            back.pivot = new Vector2(0.5f, 0.5f);
            back.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Ui.Picture(back, null, Ui.Dark).raycastTarget = false;
            front = Ui.Node(on, "Badge", x, y, size, size);
            front.pivot = new Vector2(0.5f, 0.5f);
            front.localRotation = back.localRotation;
            Ui.Picture(front, null, color).raycastTarget = false;
        }

        private static void Bar(RectTransform on, float x, float y, float width, float height, float part)
        {
            Ui.Picture(Ui.Node(on, "Bar", x, y, width, height), null, new Color(0f, 0f, 0f, 0.45f)).raycastTarget = false;
            if (part > 0f) Ui.Picture(Ui.Node(on, "Bar", x, y, width * Mathf.Clamp01(part), height), null, Ui.Gold).raycastTarget = false;
        }

        // ---------------------------------------------------------------- the party

        private static void PartyRow(RectTransform row, PlayerInfo p)
        {
            byte id = p.Id;
            int faster = Mathf.RoundToInt(CatchUp.Bonus(p) * 100f), badges = Feats.Badges(p);
            Ui.Picture(row, "Slot", Color.white);
            Ui.Portrait(Ui.Node(row, "Face", 8f, 7f, 86f, 86f), p);
            Text name = Ui.Write(Ui.Node(row, "Name", 112f, p.HasHero ? 10f : 0f, 270f, p.HasHero ? 46f : 98f), Session.NameOf(id).ToUpper(), 36, p.Color, Ui.Look.Bold, TextAnchor.MiddleLeft);
            Ui.Outline(name, 2.5f);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 20;
            name.resizeTextMaxSize = 36;
            if (p.HasHero)
            {
                Ui.Outline(Ui.Write(Ui.Node(row, "Level", 112f, 54f, 120f, 34f), Txt.T("POZ. ", "LV. ") + p.Level, 27, Color.white, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                if (badges > 0)
                {
                    Diamond(row, 226f, 71f, 15f, Ui.Gold);
                    Ui.Outline(Ui.Write(Ui.Node(row, "Badges", 242f, 54f, 60f, 34f), badges.ToString(), 27, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                }
                if (faster > 0) Ui.Write(Ui.Node(row, "Faster", 286f, 54f, 110f, 34f), "+" + faster + "% XP", 24, Ui.Gold, Ui.Look.Plain, TextAnchor.MiddleLeft);
            }
            string title = Feats.TitleOf(p);
            int lines = 1 + (title != null ? 1 : 0) + (p.DuelsWon > 0 ? 1 : 0);
            float line = 30f, y = 49f - lines * line / 2f;
            if (title != null) { Ui.Write(Ui.Node(row, "Title", 404f, y, 220f, line), title, 24, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleLeft); y += line; }
            Ui.Write(Ui.Node(row, "Place", 404f, y, 220f, line), Txt.Place(p), lines == 1 ? 27 : 25, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleLeft);
            if (p.DuelsWon > 0)
                Ui.Write(Ui.Node(row, "Duels", 404f, y + line, 220f, line), Txt.T("wygrane pojedynki: ", "duels won: ") + p.DuelsWon, 23, Ui.Gold, Ui.Look.Plain, TextAnchor.MiddleLeft);
            UiButton card = RowButton(row, id == Session.Me ? 0f : 276f, 126f, Txt.T("KARTA", "CARD"), delegate { cardOf = id; page = Page.Card; });
            if (!p.HasHero) card.Off();
            if (id == Session.Me) return;
            UiButton gift = RowButton(row, 142f, 134f, Txt.T("PREZENT", "GIFT"), delegate { OpenGifts(id, false); });
            if (!p.HasHero || !Game.InWorld) gift.Off();
            if (Live.CanWatch(p)) { RowButton(row, 0f, 142f, Txt.T("OGLĄDAJ", "WATCH"), delegate { OpenLive(id); }); return; }
            UiButton duel = RowButton(row, 0f, 142f, Txt.T("POJEDYNEK", "DUEL"), delegate { IsOpen = false; Lobby.Challenge(id); });
            if (!p.HasHero || !p.CanJoin || !Game.CanBeInvited) duel.Off();
        }

        private static void OpenGifts(byte to, bool fromCard)
        {
            giftFor = to;
            giftFromCard = fromCard;
            gearPage = 0;
            page = Page.Gifts;
        }

        // ---------------------------------------------------------------- the card of a hero

        private static string CardState()
        {
            PlayerInfo p = Session.Get(cardOf);
            string state = PlayerState(p) + p.MaxHp + "/" + p.Spot + p.Version + CanVisit(p) + Game.InWorld + Game.CanBeInvited;
            foreach (float feat in p.Feats) state += "/" + feat;
            return state;
        }

        private static void BuildCard(RectTransform root)
        {
            const float Line = 50f;
            PlayerInfo p = Session.Get(cardOf);
            bool me = p.Id == Session.Me;
            UiWindow w = Window(root, 1180f, Session.NameOf(p.Id).ToUpper() + (Feats.TitleOf(p) == null ? "" : ", " + Feats.TitleOf(p)), CloseWindow);
            RectTransform top = w.Body.Row(186f, 16f);
            Ui.Portrait(Ui.Node(top, "Face", 0f, 0f, 186f, 186f), p);
            string[] about =
            {
                Txt.T("Poziom ", "Level ") + p.Level + "      " + Txt.T("Życie: ", "Health: ") + Mathf.RoundToInt(p.MaxHp),
                Txt.T("Teraz: ", "Now: ") + Txt.Place(p),
                Txt.T("Wygrane pojedynki w tej sesji: ", "Duels won in this session: ") + p.DuelsWon,
                p.Version.Length == 0 ? Txt.T("wersja moda 2.0", "mod version 2.0") : Txt.T("wersja moda ", "mod version ") + p.Version
            };
            for (int i = 0; i < about.Length; i++)
                Ui.Write(Ui.Node(top, "About", 216f, 6f + i * 44f, w.Body.Width - 216f, 42f), about[i], i == 0 ? 34 : 29, i == 3 ? Ui.Faded : Ui.Ink, i == 0 ? Ui.Look.Bold : Ui.Look.Plain, TextAnchor.MiddleLeft);

            if (!me && !p.Card) w.Body.Text(Txt.T("Odznaki widać, gdy oboje macie wersję 3.0 lub nowszą.", "Badges can be seen when both of you have version 3.0 or later."), 28, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 24f);
            else
            {
                w.Body.Heading(Txt.T("ODZNAKI ", "BADGES ") + Feats.Badges(p) + " / " + Feats.Count * Feats.Tiers, 12f);
                float width = (w.Body.Width - 16f) / 2f;
                int rows = (Feats.Count + 1) / 2;
                RectTransform area = w.Body.Row(rows * Line, 14f);
                for (int i = 0; i < Feats.Count; i++)
                {
                    Feat feat = (Feat)i;
                    int value = Mathf.FloorToInt(p.Feats[i]), tier = Feats.Tier(feat, value);
                    RectTransform cell = Ui.Node(area, "Feat", i / rows * (width + 16f), i % rows * Line, width, Line - 6f);
                    Ui.Picture(cell, "Slot", Color.white).raycastTarget = false;
                    for (int t = 0; t < Feats.Tiers; t++) Diamond(cell, 24f + t * 25f, 21f, 13f, Feats.TierColor(t < tier ? t + 1 : 0));
                    Ui.Write(Ui.Node(cell, "Name", 98f, 0f, width - 240f, Line - 8f), Feats.Name(feat), 26, tier > 0 ? Ui.Pale : Color.Lerp(Ui.Pale, Ui.Faded, 0.4f), Ui.Look.Bold, TextAnchor.MiddleLeft);
                    Ui.Write(Ui.Node(cell, "Value", width - 150f, 0f, 134f, Line - 8f), tier == Feats.Tiers ? value.ToString() : value + " / " + Feats.Next(feat, value), 25,
                        tier == Feats.Tiers ? Ui.Gold : Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleRight);
                }
            }

            if (me) TitleRow(w);
            RectTransform[] b = w.Body.Split(me ? 1 : 4, 84f, 0f);
            if (me) b[0].sizeDelta = new Vector2(320f, 84f);
            else
            {
                byte id = p.Id;
                UiButton visit = Ui.Button(b[0], Txt.T("IDŹ TAM", "GO THERE"), "ButtonRed", 30, Do(delegate { Visit(Session.Get(id)); }));
                UiButton gift = Ui.Button(b[1], Txt.T("PREZENT", "GIFT"), "TabMiddleSelected", 30, Do(delegate { OpenGifts(id, true); }));
                UiButton duel = Ui.Button(b[2], Txt.T("POJEDYNEK", "DUEL"), "TabMiddleSelected", 30, Do(delegate { IsOpen = false; Lobby.Challenge(id); }));
                if (!CanVisit(p)) visit.Off();
                if (!p.HasHero || !Game.InWorld) gift.Off();
                if (!p.HasHero || !p.CanJoin || !Game.CanBeInvited) duel.Off();
            }
            Ui.Button(b[b.Length - 1], Txt.T("WRÓĆ", "BACK"), "TabMiddle", 30, Do(delegate { page = Page.Main; }));
            w.Finish();
        }

        /// <summary>The way to a friend: the same place, when it is one that we could also walk to ourselves.</summary>
        private static bool CanVisit(PlayerInfo p)
        {
            if (p == null || !p.HasHero || !Game.CanJoinFight || Lobby.Gathering || Race.Busy) return false;
            ScenesId to = PlaceOf(p);
            if (to == Game.Scene && (to != ScenesId.Fishing || p.Spot == Game.Save.stagesState.Location)) return false;
            if (to == ScenesId.Fishing)
            {
                StageStateStru stage;
                return p.Spot.StartsWith("Fishing") && Game.Save.stagesState.State.TryGetValue(p.Spot, out stage) && stage.State != StageState.Locked;
            }
            bool open;
            switch (to)
            {
                case ScenesId.Town: case ScenesId.Map: return true;
                case ScenesId.Home: case ScenesId.Training: case ScenesId.Blacksmith: case ScenesId.Market: case ScenesId.Tavern: case ScenesId.PetsGarden: case ScenesId.Museum:
                    return !Game.Save.townState.State.TryGetValue(to.ToString(), out open) || open;
            }
            return false;
        }

        private static ScenesId PlaceOf(PlayerInfo p) { return p.Scene.ToString().StartsWith("Museum") ? ScenesId.Museum : p.Scene; }

        private static void Visit(PlayerInfo p)
        {
            if (!CanVisit(p) || !Lobby.Ready()) return;
            IsOpen = false;
            ScenesId to = PlaceOf(p);
            if (to == ScenesId.Fishing) Game.Save.stagesState.Location = p.Spot;
            Game.Navigate(to);
        }

        // ---------------------------------------------------------------- goals and journal

        /// <summary>Only where there is room beside the world.</summary>
        private static bool GoalsBeside
        {
            get { return Plugin.ShowGoals && Goals.Shown && !Tutorial.Running && (Game.Scene == ScenesId.Town || Game.Scene == ScenesId.Map); }
        }

        private static void GoalList(RectTransform list, float y)
        {
            foreach (Goals.State s in Goals.Now)
            {
                int need = Goals.Need(s.Goal);
                bool done = s.Have >= need;
                RectTransform row = Ui.Node(list, "Goal", 0f, y, 330f, 46f);
                Ui.Plate(row);
                Ui.Write(Ui.Node(row, "Text", 14f, 0f, 244f, 40f), Goals.Text(s.Goal), 21, done ? Ui.Gold : Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleLeft);
                Ui.Write(Ui.Node(row, "Count", 256f, 0f, 60f, 40f), Mathf.Min(s.Have, need) + "/" + need, 21, done ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleRight);
                Bar(row, 12f, 38f, 306f, 4f, (float)s.Have / need);
                y += 50f;
            }
        }

        private static void BuildGoals(RectTransform root)
        {
            UiWindow w = Window(root, 900f, Txt.T("CELE DRUŻYNY", "TEAM GOALS"), CloseWindow);
            if (Daily.Shown) DailyRow(w);
            w.Body.Text(Txt.T("Liczy się to, co robi każdy z Was. Za każdy cel: złoto do wspólnej kasy i 20% poziomu dla każdego.",
                "Whatever any of you does counts. Every goal brings gold for all and 20% of a level for each of you."), 28, Ui.Ink, Ui.Look.Plain, TextAnchor.MiddleCenter, 18f);
            if (!Goals.Shown) w.Body.Text(Txt.T("Teraz nie ma żadnych celów. Host musi mieć wersję 3.0 lub nowszą.", "There are no goals right now. The host needs version 3.0 or later."), 28, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 18f);
            foreach (Goals.State s in Goals.Now)
            {
                int need = Goals.Need(s.Goal);
                bool done = s.Have >= need;
                RectTransform row = w.Body.Row(92f, 10f);
                Ui.Picture(row, "Slot", Color.white);
                Ui.Outline(Ui.Write(Ui.Node(row, "Text", 28f, 6f, 540f, 52f), Goals.Text(s.Goal), 34, done ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleLeft), 2f);
                Ui.Outline(Ui.Write(Ui.Node(row, "Count", row.sizeDelta.x - 208f, 6f, 180f, 52f), Mathf.Min(s.Have, need) + " / " + need, 34, done ? Ui.Gold : Color.white, Ui.Look.Bold, TextAnchor.MiddleRight), 2f);
                Bar(row, 28f, 64f, row.sizeDelta.x - 56f, 10f, (float)s.Have / need);
            }
            w.Body.Y += 12f;
            Ui.Button(Middle(w.Body.Row(80f, 0f), 300f), Txt.T("WRÓĆ", "BACK"), "TabMiddle", 32, Do(delegate { page = Page.Main; }));
            w.Finish();
        }

        private static void BuildJournal(RectTransform root)
        {
            UiWindow w = Window(root, 1100f, Txt.T("DZIENNIK", "JOURNAL"), CloseWindow);
            float room = JournalLines * 40f, used = 0f;
            RectTransform area = w.Body.Row(room, 16f);
            for (int i = Journal.Entries.Count - 1; i >= 0; i--) // The newest on top, and as many as there is room for.
            {
                Journal.Entry e = Journal.Entries[i];
                RectTransform row = Ui.Node(area, "Entry", 0f, used, w.Body.Width, 38f);
                Ui.Write(Ui.Node(row, "Time", 0f, 0f, 84f, 38f), e.Time, 26, Ui.Faded, Ui.Look.Plain, TextAnchor.UpperLeft);
                Text text = Ui.Write(Ui.Node(row, "Text", 90f, 0f, w.Body.Width - 90f, 38f), e.Text, 27, e.Error ? Warning : Ui.Ink, Ui.Look.Bold, TextAnchor.UpperLeft);
                used += Mathf.Max(38f, text.preferredHeight + 4f) + 2f;
                if (used <= room) continue;
                UnityEngine.Object.Destroy(row.gameObject);
                break;
            }
            Ui.Button(Middle(w.Body.Row(80f, 0f), 300f), Txt.T("WRÓĆ", "BACK"), "TabMiddle", 32, Do(delegate { page = Page.Main; }));
            w.Finish();
        }

        // ---------------------------------------------------------------- how dangerous a fight should be

        private static string DangerText(int level)
        {
            if (level == 0) return Txt.T("zwykli wrogowie, zwykłe łupy", "the usual enemies, the usual loot");
            return Txt.T("życie wrogów +", "enemy health +") + Mathf.RoundToInt(Danger.Health(level) * 100f - 100f) + Txt.T("%, obrażenia +", "%, damage +") + Mathf.RoundToInt(Danger.Power(level) * 100f - 100f)
                + Txt.T("%, łupy x", "%, loot x") + Danger.Reward(level).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static void DangerRows(UiWindow w)
        {
            if (!Lobby.CanChooseDanger) return;
            w.Body.Heading(Txt.T("TRUDNOŚĆ WALKI", "DIFFICULTY"), 8f);
            RectTransform[] b = w.Body.Split(Danger.Count, 66f, 4f);
            for (int i = 0; i < b.Length; i++)
            {
                int level = i;
                Ui.Button(b[i], Danger.Name(i), Lobby.Danger == i ? "TabMiddleSelected" : "TabMiddle", 28, Do(delegate { Lobby.ChooseDanger(level); }));
            }
            w.Body.Text(DangerText(Lobby.Danger), 25, Lobby.Danger > 0 ? Warning : Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 6f);
        }

        // ---------------------------------------------------------------- during a fight

        /// <summary>The combo of the party and the speed of the fight, on the right where the list of players is outside of fights.</summary>
        private static void ShowTeam()
        {
            Fight fight = Battle.On ? Battle.Current : null;
            if (fight == null || fight.Over || fight.Duel || fight.Returning || window.Visible || Escaped || ScenesManager.Transitioning) { team.Hide(); shownCombo = 0; return; }
            int combo = fight.Combo;
            bool broken = combo < 2 && Time.realtimeSinceStartup - fight.ComboEnded < 1.5f && fight.ComboEnded > 0f;
            string slower = fight.MyWish > fight.Speed ? fight.Slower : "";
            team.Show("team", combo + "/" + broken + "/" + fight.MyWish + "/" + fight.Speed + slower + "/" + fight.CanStrike + fight.Charge + StrikeByKey + fight.LocalHeroDown, delegate(RectTransform root)
            {
                RectTransform list = Ui.Pin(Ui.Node(root, "Team", 0f, 0f, 260f, 10f), 1f, 1f, -24f, -136f);
                RectTransform speed = Ui.Node(list, "Speed", 130f, 28f, 260f, 56f);
                speed.pivot = new Vector2(0.5f, 0.5f);
                Ui.Button(speed, Txt.T("PRĘDKOŚĆ ", "SPEED ") + Pace.Name(fight.MyWish), fight.MyWish > 1f ? "TabMiddleSelected" : "TabMiddle", 26, Do(delegate { if (Battle.On) Battle.Current.NextSpeed(); }));
                float y = 62f;
                y += StrikeBar(list, y, fight);
                if (slower.Length > 0)
                {
                    Text wait = Ui.Write(Ui.Node(list, "Slower", 0f, y, 260f, 28f), Txt.T("Teraz ", "Now ") + Pace.Name(fight.Speed) + Txt.T(", czeka na: ", ", waiting for: ") + slower, 21, Color.white, Ui.Look.Bold, TextAnchor.UpperCenter);
                    Ui.Outline(wait, 2f);
                    y += wait.preferredHeight + 8f;
                }
                if (combo < 2 && !broken) return;
                RectTransform box = Ui.Node(list, "Combo", 130f, y + 48f, 260f, 96f);
                box.pivot = new Vector2(0.5f, 0.5f);
                Ui.Plate(box);
                if (broken)
                {
                    Ui.Outline(Ui.Write(Ui.Fill(box, "Text"), Txt.T("COMBO PRZERWANE", "COMBO BROKEN"), 28, UIAnimation.ColorValueDown, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
                    return;
                }
                Ui.Outline(Ui.Write(Ui.Node(box, "Count", 0f, 4f, 260f, 54f), "COMBO x" + combo, 42, Ui.Gold, Ui.Look.Loud, TextAnchor.MiddleCenter), 3f);
                Ui.Outline(Ui.Write(Ui.Node(box, "Bonus", 0f, 56f, 260f, 32f), "+" + Mathf.RoundToInt(Fight.ComboBonus(combo) * 100f) + Txt.T("% obrażeń", "% damage"), 25, Color.white, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
                if (combo > shownCombo) box.DOPunchScale(Vector3.one * 0.18f, 0.3f, 4).SetUpdate(true);
            });
            shownCombo = combo;
        }

        // ---------------------------------------------------------------- settings

        private static string SettingsState()
        {
            return Txt.Mode + Rules.AskSpending + Rules.Health + "/" + Rules.Power + Rules.Mine + Plugin.LookForUpdates + Plugin.AutoAccept
                + Plugin.ShowFaces + Plugin.ShowBubbles + Plugin.ShowGoals + Plugin.Sounds + Plugin.Flash;
        }

        private static void BuildSettings(RectTransform root)
        {
            UiWindow w = Window(root, 900f, Txt.T("USTAWIENIA", "SETTINGS"), CloseWindow);
            string[] names = { Txt.T("OGÓLNE", "GENERAL"), Txt.T("WALKA", "FIGHTS"), Txt.T("WYGLĄD", "DISPLAY") };
            RectTransform[] tabs = w.Body.Split(names.Length, 70f, 20f);
            for (int i = 0; i < tabs.Length; i++)
            {
                int which = i;
                tabs[i].name = "Tab " + i;
                Ui.Button(tabs[i], names[i], tab == i ? "TabMiddleSelected" : "TabMiddle", 30, Do(delegate { tab = which; }));
            }
            if (tab == 0) GeneralSettings(w);
            else if (tab == 1) FightSettings(w);
            else DisplaySettings(w);
            w.Body.Y += 10f;
            RectTransform[] end = w.Body.Split(2, 84f, 0f);
            Ui.Button(end[0], Txt.T("GOTOWE", "DONE"), "ButtonRed", 32, Do(delegate { page = Page.Main; }));
            Ui.Button(end[1], Txt.T("ZGŁOŚ BŁĄD", "REPORT A PROBLEM"), "TabMiddle", 28, Reports.Open);
            w.Finish();
        }

        private static void GeneralSettings(UiWindow w)
        {
            w.Body.Heading(Txt.T("JĘZYK MODA", "LANGUAGE OF THE MOD"), 12f);
            RectTransform[] above = w.Body.Split(4, 66f, 6f), below = w.Body.Split(4, 66f, 24f);
            LanguageButton(above[0], "auto", Txt.T("AUTO", "AUTO"));
            for (int i = 0; i < Txt.Codes.Length; i++) LanguageButton(i < 3 ? above[i + 1] : below[i - 3], Txt.Codes[i], Txt.Names[i]);

            w.Body.Heading(Txt.T("NOWE WERSJE MODA", "NEW VERSIONS OF THE MOD"), 10f);
            Switch(w, "Updates", Txt.T("Sprawdzaj przy starcie gry", "Look for them when the game starts"), Plugin.LookForUpdates, v => Plugin.LookForUpdates = v);
            w.Body.Text(Txt.T("Gra pyta wtedy GitHub o numer najnowszej wersji. Niczego nie pobiera.", "The game then asks GitHub for the newest version number. It downloads nothing."),
                24, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 10f);
        }

        private static void FightSettings(UiWindow w)
        {
            w.Body.Heading(Txt.T("SIŁA WROGÓW", "ENEMY STRENGTH"), 10f);
            w.Body.Text(Txt.T("Tyle wrogowie zyskują za każdego dodatkowego gracza w walce.", "What enemies gain for every extra player in a fight."),
                27, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 14f);
            StrengthRow(w, "Health", Txt.T("Życie", "Health"), Rules.Health, 0.25f, v => Rules.Set(v, Rules.Power));
            StrengthRow(w, "Power", Txt.T("Obrażenia", "Damage"), Rules.Power, 0.1f, v => Rules.Set(Rules.Health, v));
            w.Body.Text(Rules.Mine ? Txt.T("W co-opie liczą się ustawienia hosta. Zmiana działa od następnej walki.", "In co-op the host's settings count. A change works from the next fight on.")
                : Txt.T("W tej grze ustawia to host.", "In this game the host decides."), 25, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 12f);
            UiButton normal = Ui.Button(Middle(w.Body.Row(66f, 20f), 380f), Txt.T("DOMYŚLNA SIŁA", "DEFAULT STRENGTH"), "TabMiddle", 28,
                Do(delegate { Rules.Set(Plugin.NormalHealth, Plugin.NormalPower); }));
            if (!Rules.Mine) normal.Off();

            w.Body.Heading(Txt.T("DRUŻYNA", "PARTY"), 10f);
            Switch(w, "Vote", Txt.T("Głosowanie nad dużymi wydatkami", "Vote on big purchases"), Rules.AskSpending, v => Rules.AskSpending = v, Rules.Mine);
            Switch(w, "Accept", Txt.T("Dołączaj do walk bez pytania", "Join fights without asking"), Plugin.AutoAccept, v => Plugin.AutoAccept = v);
        }

        private static void DisplaySettings(UiWindow w)
        {
            Switch(w, "Faces", Txt.T("Twarze w miasteczku i na mapie", "Faces in town and on the map"), Plugin.ShowFaces, v => Plugin.ShowFaces = v);
            Switch(w, "Bubbles", Txt.T("Dymki nad bohaterami", "Speech bubbles over heroes"), Plugin.ShowBubbles, v => Plugin.ShowBubbles = v);
            Switch(w, "Goals", Txt.T("Cele pod listą graczy", "Goals below the list of players"), Plugin.ShowGoals, v => Plugin.ShowGoals = v);
            Switch(w, "Sounds", Txt.T("Dźwięk zaproszeń i wiadomości", "Sound for invitations and messages"), Plugin.Sounds, v => Plugin.Sounds = v);
            Switch(w, "Flash", Txt.T("Miganie na pasku zadań", "Blinking in the task bar"), Plugin.Flash, v => Plugin.Flash = v);
        }

        private static void Switch(UiWindow w, string id, string text, bool on, Action<bool> set, bool mine = true)
        {
            RectTransform row = w.Body.Row(80f, 8f);
            Ui.Picture(row, "Slot", Color.white);
            Ui.Write(Ui.Node(row, "Name", 28f, 0f, 520f, 78f), text, 30, Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleLeft);
            RectTransform button = RightEnd(row, 176f, 62f);
            button.name = "Switch " + id;
            UiButton b = Ui.Button(button, on ? Txt.T("TAK", "YES") : Txt.T("NIE", "NO"), on ? "TabMiddleSelected" : "TabMiddle", 32, Do(delegate { set(!on); }));
            if (!mine) b.Off();
        }
    }
}
