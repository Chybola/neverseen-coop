using System;
using System.Collections.Generic;
using Combat;
using Map;
using SGlibrary;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>What a shared fight is about.</summary>
    public enum Mode : byte { Stage, Boss }

    /// <summary>Things that make a fight harder in their own way. Whoever starts it chooses any of them.</summary>
    [Flags]
    public enum Twist { None = 0, NoPotions = 1, NoHelp = 2, Fast = 4, Healing = 8 }

    public static class Twists
    {
        public const int Count = 4, All = (1 << Count) - 1;
        /// <summary>With healing enemies: this part of their health after every round.</summary>
        public const float Healed = 0.06f;
        private static readonly float[] reward = { 0.3f, 0.2f, 0.5f, 0.3f };

        public static bool Has(int chosen, Twist one) { return (chosen & (int)one) != 0; }

        public static float Reward(int chosen)
        {
            float all = 1f;
            for (int i = 0; i < Count; i++) if ((chosen & 1 << i) != 0) all += reward[i];
            return all;
        }

        public static string Name(int which)
        {
            switch (which)
            {
                case 0: return Txt.T("BEZ MIKSTUR", "NO POTIONS");
                case 1: return Txt.T("BEZ PODNOSZENIA", "NO HELPING UP");
                case 2: return Txt.T("SZYBCY WROGOWIE", "FAST ENEMIES");
                default: return Txt.T("LECZĄCY SIĘ WROGOWIE", "HEALING ENEMIES");
            }
        }
    }

    /// <summary>One very strong enemy for the whole party, whenever they like. It waits in a place the party already knows.</summary>
    public static class TeamBoss
    {
        public const float Health = 3f, Power = 0.75f, Loot = 4f, Battles = 2f, PartOfLevel = 0.3f, Size = 1.2f, RageAt = 0.5f;
        /// <summary>Every third turn is the big one.</summary>
        public const int Every = 3;

        private struct Kind { public NpcId Id; public ActionId Big; public ActionId[] Usual; }

        private static readonly Kind[] kinds =
        {
            new Kind { Id = NpcId.Golem, Big = ActionId.Eathquake, Usual = new[] { ActionId.AtkMelee, ActionId.AtkMeleeCritic } },
            new Kind { Id = NpcId.OrcBoss, Big = ActionId.BlueMeteorCritic, Usual = new[] { ActionId.PoisonBolt, ActionId.ThunderMega, ActionId.ShieldAlly, ActionId.ThunderMega } },
            new Kind { Id = NpcId.SoulPirateBoss, Big = ActionId.WeaponSpecial, Usual = new[] { ActionId.AtkMeleeQuick, ActionId.AtkBowCritic, ActionId.AtkMelee, ActionId.AtkMeleeCritic } }
        };

        /// <summary>The bosses that would not give away what comes later in the story.</summary>
        public static List<NpcId> Known()
        {
            List<NpcId> known = new List<NpcId> { kinds[0].Id };
            for (int i = 1; i < kinds.Length; i++) if (Home(kinds[i].Id) != null) known.Add(kinds[i].Id);
            return known;
        }

        public static string NameOf(NpcId boss) { return Loc.Get(NpcHelper.GetNameTerm(boss)); }

        /// <summary>As strong as the end of the last stage that was won.</summary>
        public static int Level
        {
            get
            {
                StagesState stages = Game.Save.stagesState;
                string last = stages.GetHighestStage(StageState.Complete);
                return last.Length == 0 ? 1 : stages.GetEnemyLevel(last) + stages.stagesData.Get(last).NbWaves;
            }
        }

        /// <summary>A stage we have won where this enemy lives, or null.</summary>
        private static string Home(NpcId boss)
        {
            StagesState stages = Game.Save.stagesState;
            foreach (StageDataStru stage in stages.stagesData.Data.Values)
            {
                if (!stage.Combat || !stages.State.ContainsKey(stage.Id) || stages.GetState(stage.Id) != StageState.Complete) continue;
                foreach (CombatWave wave in stage.Waves) if (Array.IndexOf(wave.Enemies, boss) >= 0) return stage.Id;
            }
            return null;
        }

        public static string PlaceFor(NpcId boss) { return Home(boss) ?? Duels.PickArena(); }

        /// <summary>The boss alone in the landscape of the stage where it lives.</summary>
        public static StageDataStru Stage(BattleSetup setup, StageDataStru place)
        {
            CombatWave wave = new CombatWave { EnemiesString = new[] { setup.Boss.ToString() } };
            return new StageDataStru(string.Empty, true, false, true, 0, string.Empty, place.Environment, place.LootId, EquipmentLoot.None, 0,
                place.FlipEnvironment, place.Id, false, ScenesId.Combat, new[] { wave });
        }

        public static ActionId Action(NpcId boss, int turn)
        {
            foreach (Kind k in kinds)
                if (k.Id == boss) return turn % Every == 0 ? k.Big : k.Usual[(turn - turn / Every - 1) % k.Usual.Length];
            return ActionId.AtkMelee;
        }
    }
}
