using System;
using System.Collections.Generic;
using System.Globalization;
using Combat;
using DG.Tweening;
using SGlibrary;
using SGlibrary.UI;
using UnityEngine;
using UnityEngine.UI;

namespace NeverseenCoop
{
    /// <summary>The arena page of the menu, the twists of a fight and the bar of the team strike.</summary>
    public static partial class Overlay
    {
        private static int bossChoice;

        // ---------------------------------------------------------------- twists

        private static string Times(float loot) { return Txt.T("łupy x", "loot x") + loot.ToString("0.##", CultureInfo.InvariantCulture); }

        private static string TwistNames(int chosen)
        {
            string text = "";
            for (int i = 0; i < Twists.Count; i++) if ((chosen & 1 << i) != 0) text += (text.Length > 0 ? ", " : "") + Twists.Name(i);
            return text;
        }

        /// <summary>What was made harder and what it brings, or nothing for a usual fight.</summary>
        private static string HardText(int danger, int chosen)
        {
            string text = danger > 0 ? Danger.Name(danger) : "";
            if (chosen != 0) text += (text.Length > 0 ? ", " : "") + TwistNames(chosen);
            return text.Length == 0 ? "" : text + ": " + Times(Danger.Reward(danger) * Twists.Reward(chosen));
        }

        private static void TwistRows(UiWindow w)
        {
            if (!Lobby.CanChooseTwists) return;
            w.Body.Heading(Txt.T("UTRUDNIENIA", "TWISTS"), 8f);
            for (int from = 0; from < Twists.Count; from += 2)
            {
                RectTransform[] b = w.Body.Split(2, 58f, 6f);
                for (int i = 0; i < b.Length; i++)
                {
                    int which = from + i;
                    b[i].name = "Twist " + which;
                    Ui.Button(b[i], Twists.Name(which) + "  +" + Mathf.RoundToInt(Twists.Reward(1 << which) * 100f - 100f) + "%",
                        (Lobby.Twists & 1 << which) != 0 ? "TabMiddleSelected" : "TabMiddle", 25, Do(delegate { Lobby.Turn(which); }));
                }
            }
            string all = HardText(Lobby.Danger, Lobby.Twists);
            w.Body.Text(all.Length > 0 ? all : Txt.T("Każde utrudnienie to więcej złota i doświadczenia.", "Every twist brings more gold and experience."), 25,
                all.Length > 0 ? Warning : Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 6f);
        }

        // ---------------------------------------------------------------- the arena page

        private static bool SomebodyFree(int version)
        {
            foreach (PlayerInfo p in Session.Players.Values) if (p.Id != Session.Me && p.HasHero && p.CanJoin && p.Knows(version)) return true;
            return false;
        }

        private static string ArenaState()
        {
            string state = bossChoice + "/" + Game.InWorld + Game.CanBeInvited;
            foreach (PlayerInfo p in Session.Players.Values) state += PlayerState(p) + p.Version;
            return state;
        }

        private static void BuildArena(RectTransform root)
        {
            UiWindow w = Window(root, 1100f, Txt.T("ARENA", "ARENA"), CloseWindow);
            if (Game.InWorld) BossRows(w);
            w.Body.Y += 12f;
            Ui.Button(Middle(w.Body.Row(80f, 0f), 300f), Txt.T("WRÓĆ", "BACK"), "TabMiddle", 32, Do(delegate { page = Page.Main; }));
            w.Finish();
        }

        private static void BossRows(UiWindow w)
        {
            List<NpcId> known = TeamBoss.Known();
            bossChoice = Mathf.Clamp(bossChoice, 0, known.Count - 1);
            NpcId boss = known[bossChoice];
            w.Body.Heading(Txt.T("BOSS DRUŻYNOWY", "TEAM BOSS"), 8f);
            RectTransform row = w.Body.Row(92f, 8f);
            Ui.Picture(row, "Slot", Color.white);
            Ui.Outline(Ui.Write(Ui.Node(row, "Name", 92f, 0f, 400f, 90f), TeamBoss.NameOf(boss).ToUpper(), 36, Ui.Gold, Ui.Look.Bold, TextAnchor.MiddleCenter), 2.5f);
            Ui.Write(Ui.Node(row, "Level", 590f, 0f, 150f, 90f), Txt.T("poziom ", "level ") + TeamBoss.Level, 28, Ui.Pale, Ui.Look.Plain, TextAnchor.MiddleLeft);
            if (known.Count > 1)
            {
                StepButton(row, "Boss less", 48f, "<", delegate { bossChoice = (bossChoice + known.Count - 1) % known.Count; }).transform.localPosition += new Vector3(0f, -4f, 0f);
                StepButton(row, "Boss more", 536f, ">", delegate { bossChoice = (bossChoice + 1) % known.Count; }).transform.localPosition += new Vector3(0f, -4f, 0f);
            }
            RectTransform side = RightEnd(row, 190f, 68f);
            side.name = "Hunt";
            UiButton go = Ui.Button(side, Txt.T("DO WALKI!", "TO BATTLE!"), "ButtonRed", 30, Do(delegate { IsOpen = false; Lobby.Hunt(boss); }));
            if (!SomebodyFree(4) || !Game.CanBeInvited) go.Off();
            w.Body.Text(Txt.T("Dużo życia, co trzecia tura to cios we wszystkich, a poniżej połowy życia szał. Nagroda: dużo złota i 30% poziomu.",
                "Lots of health, every third turn hits everybody, and below half of its health it rages. Your reward: lots of gold and 30% of a level."), 26, Ui.Faded, Ui.Look.Plain, TextAnchor.MiddleCenter, 18f);
        }

        // ---------------------------------------------------------------- the team strike

        private static bool StrikeByKey { get { return Battle.Current.Fallen == null && !Battle.Current.Raising; } }

        /// <summary>The bar below the speed of the fight. Full, it turns into a button. Returns how much room it took.</summary>
        private static float StrikeBar(RectTransform list, float y, Fight fight)
        {
            if (!fight.CanStrike) return 0f;
            RectTransform box = Ui.Node(list, "Strike", 130f, y + 30f, 260f, 60f);
            box.pivot = new Vector2(0.5f, 0.5f);
            if (fight.Charge >= Fight.FullCharge)
            {
                UiButton b = Ui.Button(box, Txt.T("SUPERCIOS!", "TEAM STRIKE!") + (StrikeByKey ? " (" + Plugin.JoinKey + ")" : ""), "ButtonRed", 28, Do(delegate { if (Battle.On) Battle.Current.WantStrike(); }));
                if (fight.LocalHeroDown) b.Off();
                else box.DOScale(1.06f, 0.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
                return 68f;
            }
            Ui.Plate(box);
            Ui.Outline(Ui.Write(Ui.Node(box, "Text", 0f, 3f, 260f, 34f), Txt.T("SUPERCIOS", "TEAM STRIKE"), 23, fight.Charge > 0 ? Ui.Gold : Ui.Pale, Ui.Look.Bold, TextAnchor.MiddleCenter), 2f);
            Bar(box, 16f, 39f, 228f, 10f, (float)fight.Charge / Fight.FullCharge);
            return 68f;
        }
    }
}
