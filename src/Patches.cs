using System.Collections.Generic;
using Combat;
using Fishing;
using HarmonyLib;
using Hero;
using Merc;
using SGlibrary;
using SGlibrary.UI;
using UnityEngine;
using resources;
using system;

namespace NeverseenCoop
{
    // ==================================================================== saves, scenes, money

    [HarmonyPatch(typeof(SaveManager), "Load")]
    internal static class LoadPatch
    {
        private static void Postfix(SaveManager __instance)
        {
            Game.Save = __instance;
            Game.SaveLoaded = true;
            // The game hands the same "new save" mercenaries to every new hero; ours must not show up in a solo game started later.
            Dictionary<string, MercStateStru> mercs = __instance.mercState.State;
            foreach (string id in new List<string>(mercs.Keys))
            {
                MercStateStru m = mercs[id];
                mercs[id] = new MercStateStru { Unlocked = m.Unlocked, RestCnt = m.RestCnt, ContractCnt = m.ContractCnt, NbContractDone = m.NbContractDone };
            }
            Feats.Load();
        }
    }

    /// <summary>Between switching the save folder and picking a slot the game still holds the old hero, which must not be written.</summary>
    [HarmonyPatch(typeof(SaveManager), "Save")]
    internal static class SavePatch
    {
        private static bool Prefix() { return Game.SaveLoaded; }
    }

    /// <summary>The game overwrites a slot in place, twice. A co-op slot is written next to the old one and swapped in when complete.</summary>
    [HarmonyPatch(typeof(SaveSystem), "Push")]
    internal static class PushPatch
    {
        private static bool Prefix(int slot)
        {
            if (!SaveProfile.Coop) return true;
            SaveProfile.Write(slot == -1 ? SaveSystem.CurrentSlot : slot);
            return false;
        }
    }

    [HarmonyPatch(typeof(MainTitle), "Awake")]
    internal static class TitlePatch
    {
        private static void Prefix() { SaveProfile.Use(Session.Active || Session.Reconnecting); }
    }

    [HarmonyPatch(typeof(ScenesManager), "NavigateTo")]
    internal static class NavigatePatch
    {
        private static bool Prefix(ScenesId scene)
        {
            if (scene == ScenesId.MainTitle && !ScenesManager.Transitioning && Game.InWorld)
            {
                SaveProfile.SaveBeforeLeaving();
                WorldSync.Leave();
            }
            return Lobby.AllowNavigation(scene);
        }
    }

    /// <summary>Everything that costs gold goes through this button.</summary>
    [HarmonyPatch(typeof(ButtonBuy), "TryBuy")]
    static class ButtonBuy_TryBuy
    {
        static bool Prefix(ButtonBuy __instance) { return Votes.MayBuy(__instance.Price); }
    }

    [HarmonyPatch(typeof(Resource), "Increase")]
    internal static class IncreasePatch
    {
        private static void Postfix(Resource __instance, float value) { if (__instance is Money) WorldSync.OnMoney(value); }
    }

    [HarmonyPatch(typeof(Resource), "Decrease")]
    internal static class DecreasePatch
    {
        private static void Postfix(Resource __instance, float value) { if (__instance is Money) WorldSync.OnMoney(-value); }
    }

    // ==================================================================== pausing

    /// <summary>The game pauses itself when its window loses focus. With friends connected that must not happen.</summary>
    [HarmonyPatch(typeof(EscapeMenu), "Update")]
    internal static class FocusPausePatch
    {
        private static bool Prefix(EscapeMenu __instance)
        {
            if (!Session.Active && !Session.Reconnecting) return true;
            if (__instance.Visible)
            {
                bool inside = __instance.menuOptions.Visible || __instance.menuContact.Visible;
                __instance.title.SetEnable(!inside);
                __instance.btnContact.SetEnable(!inside);
            }
            if (SGInput.GetDown("Pause", false)) __instance.BtnEscapeMenu.OnPointerDown(null);
            return false;
        }
    }

    /// <summary>Nobody can stop time for the others.</summary>
    [HarmonyPatch(typeof(GlobalManager), "Pause")]
    internal static class PausePatch
    {
        private static bool Prefix() { return !Session.Active || !Battle.On || Battle.Current.Over; }
    }

    // ==================================================================== online leaderboards stay clean

    [HarmonyPatch(typeof(SteamAPI), "UploadEndless")]
    internal static class SteamEndlessPatch { private static bool Prefix() { return !SaveProfile.Coop; } }

    [HarmonyPatch(typeof(SteamAPI), "UploadTrainingScore")]
    internal static class SteamTrainingPatch { private static bool Prefix() { return !SaveProfile.Coop; } }

    [HarmonyPatch(typeof(GalaxyAPI), "UploadEndless")]
    internal static class GalaxyEndlessPatch { private static bool Prefix() { return !SaveProfile.Coop; } }

    [HarmonyPatch(typeof(GalaxyAPI), "UploadTrainingScore")]
    internal static class GalaxyTrainingPatch { private static bool Prefix() { return !SaveProfile.Coop; } }

    // ==================================================================== fight flow

    [HarmonyPatch(typeof(CombatManager), "Set")]
    internal static class ArenaPatch
    {
        private static bool Prefix(CombatManager __instance, Transform fightersContainer, CombatUI ui, CombatLoot loot)
        {
            return !Battle.TryBuild(__instance, fightersContainer, ui, loot);
        }
    }

    /// <summary>On closing, the game destroys its scenes here, often before our own OnApplicationQuit has run.</summary>
    [HarmonyPatch(typeof(Zenject.ProjectKernel), "OnApplicationQuit")]
    internal static class ClosingPatch
    {
        private static void Prefix() { Plugin.Closing = true; }
    }

    [HarmonyPatch(typeof(CombatManager), "OnDestroy")]
    internal static class ArenaGonePatch
    {
        private static void Postfix(CombatManager __instance) { Battle.OnArenaGone(__instance); }
    }

    [HarmonyPatch(typeof(CombatManager), "createWave")]
    internal static class CreateWavePatch
    {
        private static bool Prefix(CombatManager __instance, out List<FighterEnemy> __state)
        {
            __state = __instance.Enemies;
            return !Battle.On || Battle.Current.AllowCreateWave();
        }

        private static void Postfix(CombatManager __instance, List<FighterEnemy> __state)
        {
            if (Battle.On) Battle.Current.AfterCreateWave(__state);
        }
    }

    [HarmonyPatch(typeof(CombatManager), "handleTurn")]
    internal static class HandleTurnPatch
    {
        private static bool Prefix() { return !Battle.On; }
    }

    [HarmonyPatch(typeof(CombatManager), "callNextTurn")]
    internal static class NextTurnPatch
    {
        private static bool Prefix(string callFrom)
        {
            if (!Battle.On) return true;
            if (callFrom == "startWave") Battle.Current.LocalWaveReady();
            return false;
        }
    }

    [HarmonyPatch(typeof(CombatManager), "onAllyDie")]
    internal static class AllyDiePatch
    {
        private static void Prefix(Fighter fighter) { if (Battle.On) Battle.Current.BeforeAllyDies(fighter); }
    }

    [HarmonyPatch(typeof(CombatManager), "endCombat")]
    internal static class EndCombatPatch
    {
        private static bool Prefix(CombatManager __instance, bool victory, out int __state)
        {
            __state = -1;
            if (Battle.On && Battle.Current.Duel) { Battle.Current.EndDuel(victory); return false; }
            __state = Battle.On && CombatManager.IsEndless && victory && !__instance.combatEnded ? __instance.endlessState.StageIndex : -1;
            return true;
        }

        private static void Postfix(CombatManager __instance, bool victory, int __state)
        {
            if (!Battle.On) return;
            if (!Battle.Current.Over) { Battle.Current.CountEnd(victory); Battle.Current.AfterEnd(victory); }
            Battle.Current.Over = true;
            // A friend's copy may have finished a moment earlier and already sent us the next stage, which must not count twice.
            if (__state >= 0) __instance.endlessState.StageIndex = Mathf.Max(__state, Battle.Current.Setup.EndlessIndex + 1);
        }
    }

    [HarmonyPatch(typeof(CombatManager), "RandAlly", MethodType.Getter)]
    internal static class RandAllyPatch
    {
        private static bool Prefix(CombatManager __instance, ref Fighter __result)
        {
            if (!Battle.On) return true;
            Dictionary<Fighter, int> weights = new Dictionary<Fighter, int>();
            foreach (Fighter ally in __instance.Allies) if (!ally.State.Dead) weights.Add(ally, ally is FighterPet ? 3 : 11);
            __result = Maths.RandWeighted(weights);
            return false;
        }
    }

    /// <summary>A team boss has attacks of its own.</summary>
    [HarmonyPatch(typeof(FighterNpc), "executeTurn")]
    internal static class BossTurnPatch
    {
        private static bool Prefix(FighterNpc __instance, ref TurnInfo __result)
        {
            FighterEnemy enemy = __instance as FighterEnemy;
            if (enemy == null || !Battle.On || !Battle.Current.BossActs(enemy)) return true;
            __result = new TurnInfo();
            return false;
        }
    }

    /// <summary>A turn spent on helping a fallen friend up.</summary>
    [HarmonyPatch(typeof(HeroController), "ExecuteTurn")]
    internal static class RaisePatch
    {
        private static bool Prefix(ref TurnInfo __result)
        {
            if (!Battle.On || !Battle.Current.TakeTurnToRaise()) return true;
            __result = new TurnInfo();
            return false;
        }
    }

    /// <summary>The number keys pick a message while the messages are open, so they must not drink potions as well.</summary>
    [HarmonyPatch(typeof(SGInput), "GetDown")]
    internal static class NumberKeysPatch
    {
        private static bool Prefix(string id, ref bool __result)
        {
            if (Overlay.TakesAllKeys)
            {
                __result = false;
                return false;
            }
            if (!Overlay.TakesNumberKeys || (id != "Flute" && !id.StartsWith("Potion"))) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(SGInput), "GetHold")]
    internal static class HeldKeysPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Overlay.TakesAllKeys) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>The camera reads its letters and arrows straight from the keyboard.</summary>
    [HarmonyPatch(typeof(KineticMove), "Move")]
    internal static class CameraKeysPatch
    {
        private static void Prefix(ref bool condLeft, ref bool condRight, ref bool condUp, ref bool condDown)
        {
            if (Overlay.TakesAllKeys) condLeft = condRight = condUp = condDown = false;
        }
    }

    /// <summary>So does the hero window its Escape.</summary>
    [HarmonyPatch(typeof(heroMenu.HeroMenu), "HandleShortcut")]
    internal static class HeroMenuKeysPatch
    {
        private static bool Prefix() { return !Overlay.TakesAllKeys; }
    }

    // ==================================================================== catching up

    /// <summary>Only the hero learns faster. The multiplier that the game shows at home stays what the home is worth.</summary>
    [HarmonyPatch(typeof(XpHero), "increaseCoef", MethodType.Getter)]
    internal static class CatchUpPatch
    {
        private static void Postfix(ref float __result) { __result *= 1f + CatchUp.Mine + Together.Bonus; }
    }

    [HarmonyPatch(typeof(MainFishing), "onExitWater")]
    internal static class FishPatch
    {
        private static void Postfix(bool withCatch)
        {
            if (!withCatch) return;
            Feats.Add(Feat.Fish);
            Goals.Count(Goal.Fish);
            Race.OnFish();
        }
    }

    // ==================================================================== duels

    /// <summary>Potions are worth gold and would decide a friendly duel, and there is nobody to tame with the flute. The party can also choose to do without.</summary>
    [HarmonyPatch(typeof(HeroController), "isQueueable")]
    internal static class DuelItemsPatch
    {
        private static bool Prefix(ActionId id, ref bool __result)
        {
            if (!Battle.On || Battle.Current.Allows(id) || !ItemHelper.IsItem(id.ToString())) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(CombatUI), "FixedUpdate")]
    internal static class DuelBackPatch
    {
        private static void Postfix(CombatUI __instance)
        {
            if (Battle.On && Battle.Current.Elsewhere) __instance.ButtonBack.TargetScene = Battle.Current.Home;
        }
    }

    [HarmonyPatch(typeof(FighterHero), "doSuperCritical")]
    internal static class SuperCriticalPatch
    {
        private static void Postfix(FighterHero __instance)
        {
            if (Battle.On && Battle.Current.Duel) Battle.Current.SendBoost(__instance.ActionManager);
        }
    }

    [HarmonyPatch(typeof(FighterAction), "onChainOmnisoul")]
    internal static class OmnisoulPatch
    {
        private static void Postfix(FighterAction __instance)
        {
            Rival rival = __instance.fighter as Rival;
            if (rival == null || rival.Omnisoul == null) return;
            if (__instance.CurrId == ActionId.OmnisoulMelee) __instance.CurrPower = rival.Omnisoul[0];
            else if (__instance.CurrId == ActionId.OmnisoulMagic) __instance.CurrPower = rival.Omnisoul[1];
            else if (__instance.CurrId == ActionId.OmnisoulBow) __instance.CurrPower = rival.Omnisoul[2];
        }
    }

    // ==================================================================== what does not count in shared fights

    /// <summary>The hired mercenary waits in the tavern during shared fights, so those do not use up the contract.</summary>
    [HarmonyPatch(typeof(MercState), "CountCombat")]
    internal static class MercContractPatch
    {
        private static bool Prefix() { return !Battle.On; }
    }

    [HarmonyPatch(typeof(FighterEnemy), "HealthPoint", MethodType.Getter)]
    internal static class EnemyHealthPatch
    {
        private static void Postfix(ref float __result) { if (Battle.On) __result *= Battle.Current.HpScale; }
    }

    [HarmonyPatch(typeof(FighterEnemy), "Power", MethodType.Getter)]
    internal static class EnemyPowerPatch
    {
        private static void Postfix(FighterEnemy __instance, ref float __result) { if (Battle.On) __result *= Battle.Current.PowerOf(__instance); }
    }

    // ==================================================================== rewards and time

    [HarmonyPatch(typeof(CombatLoot), "LootEnemy")]
    internal static class LootEnemyPatch
    {
        private static void Prefix(FighterEnemy enemy) { if (Battle.On) Battle.Current.BeforeLoot(enemy); }
        private static void Postfix() { if (Battle.On) Battle.Current.AfterLoot(); }
    }

    /// <summary>Dangerous fights and champions are worth more gold and experience.</summary>
    [HarmonyPatch(typeof(LootFactory), "createResourceBundle")]
    internal static class LootPatch
    {
        private static void Prefix(LootType type, ref float value)
        {
            if (Battle.On && (type == LootType.Money || type == LootType.Xp)) value *= Battle.Current.Loot;
        }
    }

    [HarmonyPatch(typeof(SGTime), "Scale", MethodType.Getter)]
    internal static class TimePatch
    {
        private static bool Prefix(ref float __result) { __result = Time.timeScale / Pace.Factor; return false; }
    }

    [HarmonyPatch(typeof(SGTime), "Scale", MethodType.Setter)]
    internal static class SetTimePatch
    {
        private static bool Prefix(float value) { Time.timeScale = value * Pace.Factor; return false; }
    }

    // ==================================================================== actions

    [HarmonyPatch(typeof(FighterAction), "Do")]
    internal static class DoPatch
    {
        private static void Prefix() { if (Battle.On) Battle.Current.CaptureId = true; }

        private static void Postfix(FighterAction __instance)
        {
            if (Battle.On && !Battle.Current.Applying && Battle.Current.Owns(__instance.fighter)) Battle.Current.ActionStarted(__instance, false);
        }
    }

    [HarmonyPatch(typeof(FighterAction), "setCurrentData")]
    internal static class CurrentDataPatch
    {
        private static void Prefix(FighterAction __instance)
        {
            if (!Battle.On || !Battle.Current.CaptureId) return;
            Battle.Current.CaptureId = false;
            Battle.Current.StartedId = __instance.CurrId;
        }
    }

    [HarmonyPatch(typeof(FighterAction), "deflectBackAtAttacker")]
    internal static class DeflectPatch
    {
        private static void Postfix(FighterAction __instance)
        {
            if (Battle.On && !Battle.Current.Applying && Battle.Current.Owns(__instance.fighter)) Battle.Current.ActionStarted(__instance, true);
        }
    }

    [HarmonyPatch(typeof(FighterAction), "getTargets")]
    internal static class TargetsPatch
    {
        private static bool Prefix(ref List<Fighter> __result)
        {
            if (!Battle.On || Battle.Current.ReplayTargets == null) return true;
            __result = Battle.Current.ReplayTargets;
            return false;
        }
    }

    [HarmonyPatch(typeof(FighterAction), "onActionCast")]
    internal static class CastPatch
    {
        private static bool Prefix(FighterAction __instance)
        {
            if (!Battle.On) return true;
            Battle.Current.Cast(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(FighterAction), "tryHit")]
    internal static class TryHitPatch
    {
        private static bool Prefix(FighterAction __instance, ref HitResult __result)
        {
            if (!Battle.On) return true;
            __result = Battle.Current.Strike(__instance);
            return false;
        }
    }

    // ==================================================================== health and statuses

    [HarmonyPatch(typeof(Fighter), "GetDamage")]
    internal static class DamagePatch
    {
        private static bool Prefix(Fighter __instance, ref float value, DmgText type)
        {
            if (!Battle.On) return true;
            if (Battle.Current.Muted) return false;
            if (Battle.Current.Duel && !Battle.Current.Applying) value *= Battle.Current.DuelPower;
            if (!Battle.Current.Applying) value *= Battle.Current.HitPower;
            if (!Battle.Current.Applying) Battle.Current.SendDamage(__instance, value, type);
            return true;
        }
    }

    [HarmonyPatch(typeof(Fighter), "GetHeal")]
    internal static class HealPatch
    {
        private static bool Prefix(Fighter __instance, float ratio)
        {
            if (!Battle.On) return true;
            if (Battle.Current.Muted) return false;
            if (!Battle.Current.Applying) Battle.Current.SendHeal(__instance, ratio);
            return true;
        }
    }

    [HarmonyPatch(typeof(Fighter), "Die")]
    internal static class DiePatch
    {
        private static bool Prefix(Fighter __instance)
        {
            // Enemies are handled in their own override below.
            return !Battle.On || __instance is FighterEnemy || Battle.Current.AllowDeath(__instance);
        }
    }

    [HarmonyPatch(typeof(FighterEnemy), "Die")]
    internal static class EnemyDiePatch
    {
        private static bool Prefix(FighterEnemy __instance) { return !Battle.On || Battle.Current.AllowDeath(__instance); }
    }

    [HarmonyPatch(typeof(FighterStatus), "AddStatus", typeof(Status), typeof(float))]
    internal static class AddStatusPatch
    {
        private static bool Prefix(FighterStatus __instance, Status status, float power)
        {
            if (!Battle.On || Battle.Current.Applying) return true;
            Fight fight = Battle.Current;
            Fighter target = __instance.fighter;
            if (target.State.Dead) return false;
            if (!__instance.IsPositive(status.Id) && (status.Chance < Maths.Rand * 100f || target.TryResistStatus(status.Id))) return false;
            fight.SendStatus(target, new Status(status.Id, fight.StunFor(target, status)), power);
            fight.Applying = true;
            try { __instance.AddStatus(new Status(status.Id, fight.StunFor(target, status)), power); }
            finally { fight.Applying = false; }
            return false;
        }
    }

    /// <summary>When a status arrives from another player, the resistance roll has already been made there.</summary>
    [HarmonyPatch(typeof(Fighter), "TryResistStatus")]
    internal static class ResistPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Battle.On || !Battle.Current.Applying) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(FighterStatus), "CountTurn")]
    internal static class StatusTickPatch
    {
        private static void Prefix(FighterStatus __instance)
        {
            if (Battle.On && !Battle.Current.Applying) Battle.Current.SendTick(__instance.fighter);
        }
    }

    [HarmonyPatch(typeof(FighterStatus), "RemoveNegative")]
    internal static class CurePatch
    {
        private static void Prefix(FighterStatus __instance)
        {
            if (Battle.On && !Battle.Current.Applying) Battle.Current.SendClear(__instance.fighter, false);
        }
    }

    [HarmonyPatch(typeof(FighterStatus), "RemovePositive")]
    internal static class DispelPatch
    {
        private static void Prefix(FighterStatus __instance)
        {
            if (Battle.On && !Battle.Current.Applying) Battle.Current.SendClear(__instance.fighter, true);
        }
    }

    // ==================================================================== blocking and dodging, seen by the others

    [HarmonyPatch(typeof(FighterHero), "BlockIn")]
    internal static class BlockInPatch
    {
        private static void Prefix(FighterHero __instance, out bool __state) { __state = __instance.State.Blocking; }

        private static void Postfix(FighterHero __instance, bool __state)
        {
            if (Battle.On && !__state && __instance.State.Blocking) Battle.Current.SendStance(1, null);
        }
    }

    [HarmonyPatch(typeof(FighterHero), "BlockOut")]
    internal static class BlockOutPatch
    {
        private static void Prefix(FighterHero __instance, out bool __state) { __state = __instance.State.Blocking; }

        private static void Postfix(FighterHero __instance, bool __state)
        {
            if (Battle.On && __state && !__instance.State.Blocking) Battle.Current.SendStance(0, null);
        }
    }

    [HarmonyPatch(typeof(FighterHero), "Dodge")]
    internal static class DodgePatch
    {
        private static void Postfix(FighterHero __instance)
        {
            if (Battle.On) Battle.Current.SendStance(2, __instance.Anim.CurrAnimID);
        }
    }
}
