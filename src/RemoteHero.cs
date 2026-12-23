using AnimationSpine;
using Combat;
using Hero;
using SGlibrary;
using UnityEngine;

namespace NeverseenCoop
{
    /// <summary>Another player's hero standing in our copy of the fight. It decides nothing: it only shows what its owner did.</summary>
    public class RemoteHero : FighterNpc
    {
        private static readonly Resistance None = new Resistance();

        public PlayerInfo Player;

        public override float HealthPoint { get { return Mathf.Max(1f, Player.MaxHp); } }
        public override float Power { get { return 0f; } }
        public override Resistance Resistance { get { return None; } }

        private SoulSkin Soul { get { return (SoulSkin)Skin; } }

        public void SetPlayer(PlayerInfo player)
        {
            Player = player;
            Id = NpcId.None;
            Level = player.Level;
            name = "Remote hero " + player.Id;
        }

        public override void SetFighter(Vector3 pos)
        {
            base.SetFighter(pos);
            initState();
            Race = Race.Soul;
            Anim.SetFromResources("RemoteHero" + Player.Id, "fighters", "Animation/Character/Soul/Soul_SkeletonData", transform);
            Anim.SetAlpha(0f);
            Anim.Direction = 1;
            HeroHelper.SetAnimCut(Anim);
            HeroHelper.SetAnimMix(Anim);
            Skin = new SoulSkin { SlotState = Player.CloneSkin() };
            Soul.ShowMainWeapons(Anim);
            MeleeAtkSfx = EquipmentHelper.GetAtkSound(CurrMeleePart);
            addComAnimEvent();
            HealthPool.Set(HealthPoint);
            UI.Enable();
            UI.Level.text = Player.Level.ToString();
            UI.Name.text = Player.Name.ToUpper();
            UI.Name.color = Player.Color;
        }

        public override TurnInfo executeTurn()
        {
            return new TurnInfo();
        }

        /// <summary>A fallen hero stays on the ground, like the player's own one.</summary>
        public override void Disappear()
        {
        }

        public void ShowBlocking()
        {
            Soul.ShowMainWeapons(Anim);
            Soul.ShowShieldFront(Anim);
            Anim.Play(GetAnim("blockIdle"), true);
        }

        public void ShowBlocked()
        {
            Soul.ShowMainWeapons(Anim);
            Soul.ShowShieldFront(Anim);
            Anim.Play(GetAnim("block"), false, ShowBlocking);
            Anim.PulseSlot("Shield", Color.white, 0.8f, 0.2f);
            actionFx.Block(this);
        }

        public void StopBlocking()
        {
            if (Anim.IsPlayingType("block")) Idle();
        }

        public void ShowDodge(string animation)
        {
            Soul.ShowMainWeapons(Anim);
            Sfx.Play("Dodge");
            if (Anim.HasAnim(animation)) Anim.Play(animation, false, Idle);
        }
    }
}
