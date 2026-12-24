using AnimationSpine;
using Combat;
using Hero;
using SGlibrary;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>What the stand-ins for other players' heroes have in common, whether they fight next to us or against us.</summary>
    public static class Puppet
    {
        /// <summary>The player whose hero this is, or null for our own hero, enemies and pets.</summary>
        public static PlayerInfo PlayerOf(Fighter f)
        {
            RemoteHero friend = f as RemoteHero;
            if (friend != null) return friend.Player;
            Rival rival = f as Rival;
            return rival != null ? rival.Player : null;
        }

        private static SoulSkin Soul(Fighter f) { return (SoulSkin)f.Skin; }

        /// <summary>Gives the figure the look, health and name of the player's hero.</summary>
        public static void Dress(FighterNpc f, PlayerInfo player, int direction)
        {
            f.Id = NpcId.None;
            f.Level = player.Level;
            f.Race = global::Race.Soul;
            f.Anim.SetFromResources("RemoteHero" + player.Id, "fighters", "Animation/Character/Soul/Soul_SkeletonData", f.transform);
            f.Anim.SetAlpha(0f);
            f.Anim.Direction = direction;
            HeroHelper.SetAnimCut(f.Anim);
            HeroHelper.SetAnimMix(f.Anim);
            f.Skin = new SoulSkin { SlotState = player.CloneSkin() };
            Soul(f).ShowMainWeapons(f.Anim);
            f.MeleeAtkSfx = EquipmentHelper.GetAtkSound(f.CurrMeleePart);
            f.addComAnimEvent();
            f.HealthPool.Set(Mathf.Max(1f, player.MaxHp));
            Label(f, player);
        }

        public static void Label(FighterNpc f, PlayerInfo player)
        {
            f.UI.Enable();
            f.UI.Level.text = player.Level.ToString();
            if (f.UI.NameLoc != null) f.UI.NameLoc.enabled = false; // It would write the name of an enemy over ours.
            f.UI.Name.text = player.Name.ToUpper();
            f.UI.Name.color = player.Color;
        }

        public static void ShowBlocking(Fighter f)
        {
            Soul(f).ShowMainWeapons(f.Anim);
            Soul(f).ShowShieldFront(f.Anim);
            f.Anim.Play(f.GetAnim("blockIdle"), true);
        }

        public static void ShowBlocked(Fighter f)
        {
            Soul(f).ShowMainWeapons(f.Anim);
            Soul(f).ShowShieldFront(f.Anim);
            f.Anim.Play(f.GetAnim("block"), false, delegate { ShowBlocking(f); });
            f.Anim.PulseSlot("Shield", Color.white, 0.8f, 0.2f);
            f.actionFx.Block(f);
        }

        public static void StopBlocking(Fighter f)
        {
            if (f.Anim.IsPlayingType("block")) f.Idle();
        }

        public static void ShowDodge(Fighter f, string animation)
        {
            Soul(f).ShowMainWeapons(f.Anim);
            Sfx.Play("Dodge");
            if (f.Anim.HasAnim(animation)) f.Anim.Play(animation, false, f.Idle);
        }
    }

    /// <summary>Another player's hero standing in our copy of the fight. It decides nothing: it only shows what its owner did.</summary>
    public class RemoteHero : FighterNpc
    {
        public static readonly Resistance None = new Resistance();

        public PlayerInfo Player;

        public override float HealthPoint { get { return Mathf.Max(1f, Player.MaxHp); } }
        public override float Power { get { return 0f; } }
        public override Resistance Resistance { get { return None; } }

        public void SetPlayer(PlayerInfo player)
        {
            Player = player;
            name = "Remote hero " + player.Id;
        }

        public override void SetFighter(Vector3 pos)
        {
            base.SetFighter(pos);
            initState();
            Puppet.Dress(this, Player, 1);
        }

        public override TurnInfo executeTurn()
        {
            return new TurnInfo();
        }

        /// <summary>A fallen hero stays on the ground, like the player's own one.</summary>
        public override void Disappear()
        {
        }
    }
}
