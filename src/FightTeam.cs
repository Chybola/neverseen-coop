using System.Collections.Generic;
using System.IO;
using Combat;
using SGlibrary;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>How dangerous the leader made a fight, for a better reward. Only when everybody who comes along has at least version 3.0.</summary>
    public static class Danger
    {
        public const int Count = 3;
        private static readonly float[] health = { 1f, 1.4f, 1.9f }, power = { 1f, 1.3f, 1.7f }, reward = { 1f, 1.6f, 2.5f }, champions = { 0.25f, 0.45f, 0.7f };

        public static float Health(int level) { return health[level]; }
        public static float Power(int level) { return power[level]; }
        public static float Reward(int level) { return reward[level]; }
        public static float Champions(int level) { return champions[level]; }

        public static string Name(int level)
        {
            return level == 0 ? Txt.T("ZWYKŁA", "NORMAL") : level == 1 ? Txt.T("TRUDNA", "HARD") : Txt.T("KOSZMAR", "NIGHTMARE");
        }
    }

    /// <summary>
    /// How fast a shared fight runs. The game itself slows time down for a moment now and then, always back to one,
    /// so its own idea of time stays as it is and the real speed is a multiple of that.
    /// </summary>
    public static class Pace
    {
        public static readonly float[] Speeds = { 1f, 1.5f, 2f };

        public static float Factor { get; private set; }

        static Pace() { Factor = 1f; }

        public static void Set(float factor)
        {
            if (factor == Factor) return;
            float now = SGTime.Scale;
            Factor = factor;
            SGTime.Scale = now;
        }

        public static string Name(float speed) { return "x" + speed.ToString(System.Globalization.CultureInfo.InvariantCulture); }
    }

    /// <summary>What a party can do together: a combo of hits by different heroes, champions among the enemies, and the speed of the fight.</summary>
    public partial class Fight
    {
        private enum Word : byte { Champion, Speed, /* since 4 features: */ Charge, WantStrike, Strike, Boss }

        private const float PerStep = 0.05f, MostExtra = 0.3f, ChampionHealth = 1.7f, ChampionPower = 1.35f, ChampionSize = 1.18f;
        private const int ComboGoal = 5;

        /// <summary>What we would like, kept from one fight to the next.</summary>
        private static float wish = 1f;

        private byte comboBy = Nobody;
        private readonly Dictionary<byte, float> wishes = new Dictionary<byte, float>();
        private int championWave = -1, championIndex;
        private FighterEnemy champion;
        private Vector3 usualSize;
        private float loot = 1f;

        /// <summary>Hits by different heroes in a row. It ends as soon as an enemy hits one of them.</summary>
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        /// <summary>When the last combo was broken, to show that for a moment.</summary>
        public float ComboEnded { get; private set; }
        /// <summary>What our own hit is worth while it lands.</summary>
        public float HitPower { get; private set; }

        /// <summary>0.2 means 20 percent more damage.</summary>
        public static float ComboBonus(int combo) { return Mathf.Clamp((combo - 1) * PerStep, 0f, MostExtra); }

        // ---------------------------------------------------------------- the combo

        /// <summary>Called right before our own hero hits an enemy.</summary>
        private void AimCombo() { HitPower = Duel ? 1f : 1f + ComboBonus(comboBy == Session.Me ? Combo : Combo + 1); }

        /// <summary>Everybody sees the same hits in the same order, so everybody counts the same combo.</summary>
        private void CountHit(Fighter attacker, Fighter target, bool landed, bool avoided)
        {
            if (Duel || Over) return;
            bool byHero = attacker is FighterHero || attacker is RemoteHero, onHero = target is FighterHero || target is RemoteHero;
            if (byHero && landed && target is FighterEnemy)
            {
                byte by = IdOf(attacker);
                if (by == comboBy) return;
                comboBy = by;
                Combo++;
                if (Combo > BestCombo) BestCombo = Combo;
                Feats.Best(Feat.Combo, Combo);
                if (Combo == ComboGoal && IsLeader) Goals.Count(Goal.Combo);
                if (Combo > 1) { Ui.Play("ScoreOK"); AddCharge(); }
            }
            else if (attacker is FighterEnemy && onHero)
            {
                if (avoided)
                {
                    ScoreOf(IdOf(target)).Evades++;
                    if (target is FighterHero) { Feats.Add(Feat.Evades); Goals.Count(Goal.Evades); }
                }
                else if (landed) BreakCombo();
            }
        }

        private void BreakCombo()
        {
            if (Combo > 1) ComboEnded = Time.realtimeSinceStartup;
            Combo = 0;
            comboBy = Nobody;
        }

        // ---------------------------------------------------------------- champions

        /// <summary>The game uses the same three enemies again for every wave, so the champion gets its usual size back first.</summary>
        private void ForgetChampion()
        {
            if (champion != null) champion.transform.localScale = usualSize;
            champion = null;
        }

        /// <summary>Only the leader rolls the dice. The health of the wave is sent afterwards and already contains the champion's.</summary>
        private void PickChampion()
        {
            if (Duel || Party.Count < 2 || Random.value >= Danger.Champions(Setup.Danger)) return;
            List<int> able = new List<int>();
            for (int i = 0; i < Manager.Enemies.Count; i++) if (CanBeChampion(Manager.Enemies[i])) able.Add(i);
            if (able.Count == 0) return;
            championWave = Manager.waveNum;
            championIndex = able[Random.Range(0, able.Count)];
            FighterEnemy e = Manager.Enemies[championIndex];
            e.HealthPool.Set(Mathf.Ceil(e.HealthPool.Max * ChampionHealth));
            ShowChampion();
            TellChampion(Session.All);
        }

        private static bool CanBeChampion(FighterEnemy e) { return !e.IsBoss && !e.IsMerc && e.Id != NpcId.SoulElyne && e.Id != NpcId.Soph; }

        private void TellChampion(byte to)
        {
            if (championWave == Manager.waveNum) Tell(to, Word.Champion, w => { w.Write(championWave); w.Write((byte)championIndex); });
        }

        private void ShowChampion()
        {
            if (!Built || champion != null || championWave != Manager.waveNum || Manager.Enemies == null || Manager.Enemies.Count == 0) return;
            FighterEnemy e = championIndex < Manager.enemiesPool.Count ? Manager.enemiesPool[championIndex] : null;
            if (e == null || e.State.Dead) return;
            champion = e;
            usualSize = e.transform.localScale;
            e.transform.localScale = usualSize * ChampionSize;
            if (!e.IsSoul && e.Anim.HasSlot("Crown")) e.Anim.SetAlphaSlots(1f, "Crown");
            Marks.Champion(e, () => champion == e && !e.State.Dead && !Over);
        }

        public float PowerOf(FighterEnemy e) { return PowerScale * (champion != null && e == champion ? ChampionPower : 1f); }

        // ---------------------------------------------------------------- rewards

        /// <summary>What gold and experience are worth that fall to the ground right now.</summary>
        public float Loot { get { return Duel ? 1f : loot * Danger.Reward(Setup.Danger) * Twists.Reward(Setup.Twists) * (WithBoss ? TeamBoss.Loot : 1f); } }

        /// <summary>A champion leaves three times as much.</summary>
        public void BeforeLoot(FighterEnemy e) { loot = champion != null && e == champion ? 3f : 1f; }

        public void AfterLoot() { loot = 1f; }

        private void CountKill(byte who, Fighter enemy)
        {
            bool great = champion != null && enemy == champion;
            if (who == Session.Me) { Feats.Add(Feat.Kills); Goals.Count(Goal.Kills); }
            else if (who == PetId && IsLeader) Goals.Count(Goal.Kills);
            if (!great) return;
            Feats.Add(Feat.Champions);
            if (IsLeader) Goals.Count(Goal.Champions);
        }

        public void CountEnd(bool victory)
        {
            if (Duel || !victory || Returning) return;
            Feats.Add(Feat.Wins);
            if (CombatManager.IsEndless) Depths.Reached(Setup.Party.Count, Setup.EndlessIndex + 1);
            RewardForBoss();
            if (Setup.Danger > 0) Feats.Add(Feat.Dangerous);
            if (!IsLeader) return;
            Goals.Count(Goal.Wins);
            if (Setup.Danger > 0) Goals.Count(Goal.Dangerous);
        }

        // ---------------------------------------------------------------- speed

        /// <summary>As fast as the slowest wish, and never faster than the game when somebody has an older version.</summary>
        public float Speed
        {
            get
            {
                float speed = Pace.Speeds[Pace.Speeds.Length - 1];
                foreach (byte id in Party) speed = Mathf.Min(speed, WishOf(id));
                return Duel ? 1f : speed;
            }
        }

        public float MyWish { get { return wish; } }

        /// <summary>Those who would rather have it slower than we do.</summary>
        public string Slower
        {
            get
            {
                string names = "";
                foreach (byte id in Party) if (WishOf(id) < wish) names += (names.Length > 0 ? ", " : "") + Session.NameOf(id);
                return names;
            }
        }

        private float WishOf(byte id)
        {
            float speed;
            return id == Session.Me ? wish : wishes.TryGetValue(id, out speed) ? speed : 1f;
        }

        public void NextSpeed()
        {
            int at = System.Array.IndexOf(Pace.Speeds, wish);
            wish = Pace.Speeds[(at + 1) % Pace.Speeds.Length];
            TellSpeed();
        }

        private void TellSpeed() { Tell(Session.All, Word.Speed, w => w.Write(wish)); }

        // ---------------------------------------------------------------- messages

        private void Tell(byte to, Word word, System.Action<BinaryWriter> write)
        {
            Session.Send(Msg.Extra, to, w => { w.Write(Setup.Id); w.Write((byte)word); write(w); });
        }

        public void ReceiveExtra(byte from, BinaryReader r)
        {
            switch ((Word)r.ReadByte())
            {
                case Word.Champion:
                    championWave = r.ReadInt32();
                    championIndex = r.ReadByte();
                    if (Built && !waveWanted) ShowChampion(); // Otherwise the wave is not here yet and does it by itself.
                    break;
                case Word.Speed:
                    float speed = r.ReadSingle();
                    if (System.Array.IndexOf(Pace.Speeds, speed) >= 0) wishes[from] = speed;
                    break;
                case Word.Charge: if (from == leader) Charge = r.ReadByte(); break;
                case Word.WantStrike: OnStrikeWanted(from); break;
                case Word.Strike: if (from == leader) Strike(r.ReadByte()); break;
                case Word.Boss:
                    if (from != leader) break;
                    bool raged = Raging;
                    BossReady = r.ReadBoolean();
                    Raging = r.ReadBoolean();
                    if (Raging && !raged) ShowRage();
                    break;
            }
        }

        // ---------------------------------------------------------------- for the marks

        /// <summary>The living fighter of a player, or null.</summary>
        public Fighter BodyOf(byte player)
        {
            if (!Built || Manager == null || !Party.Contains(player)) return null;
            Fighter f = Find(player);
            return f == null || f.State.Dead ? null : f;
        }

        public FighterEnemy EnemyWith(int number)
        {
            FighterEnemy e = !Built || Manager == null || Duel ? null : Find((byte)number) as FighterEnemy;
            return e == null || e.State.Dead ? null : e;
        }

        public int NumberOf(FighterEnemy e) { return IdOf(e); }
    }
}
