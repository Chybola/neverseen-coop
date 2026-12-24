using System.Collections.Generic;
using System.IO;
using Combat;
using SGlibrary;
using UnityEngine;
using Zenject;

namespace NeverseenCoop
{
    /// <summary>
    /// Coming back into a running fight after a lost connection. The fight goes on while the player loads the arena. Then the leader waits
    /// for a moment between two turns, tells everybody who is back, and sends the returning player how things stand.
    /// </summary>
    public partial class Fight
    {
        private class Gone { public byte Slot; public string Name; public float Health; public Fighter Body; public byte Id; }

        private class Side { public byte Id; public bool Alive; public float Max, Health; public byte Phase; public byte[] Status; }

        private readonly List<Gone> gone = new List<Gone>();
        private readonly HashSet<byte> offered = new HashSet<byte>();
        private readonly List<byte> wantBack = new List<byte>();
        private byte arriving = Nobody;
        private bool arrived;
        private float arrivingUntil, nextOffer, giveUpAt;
        private List<Side> foes, friends;

        /// <summary>We are the one coming back, and do not know yet how the fight stands.</summary>
        public bool Returning { get; private set; }

        /// <summary>We lost the connection to this fight and play our copy of it alone. The others may still be in the real one.</summary>
        public int LostId { get; private set; }

        public void CutOff()
        {
            foreach (byte id in new List<byte>(Party)) if (id != Session.Me) Remove(id, true);
            gone.Clear();
            offered.Clear();
            wantBack.Clear();
            if (Over) return;
            if (Setup.Id != 0) LostId = Setup.Id; // Otherwise we were back on the island, but not in that fight yet.
            Setup.Id = 0; // From now on it has nothing to do with the fight of the others.
        }

        // ---------------------------------------------------------------- the leader's side

        /// <summary>Finds players who lost their connection to this fight and are now back on the island.</summary>
        private void WatchForReturns()
        {
            float now = Time.realtimeSinceStartup;
            if (arriving != Nobody && now > arrivingUntil) { Turn(arriving, false); arriving = Nobody; }
            if (arriving == Nobody && wantBack.Count > 0) { Admit(wantBack[0]); wantBack.RemoveAt(0); }
            if (now < nextOffer || gone.Count == 0 || !Session.Active) return;
            nextOffer = now + 1f;
            foreach (PlayerInfo p in Session.Players.Values)
            {
                if (Party.Contains(p.Id) || p.Id == arriving || wantBack.Contains(p.Id) || GoneAs(p.Id) == null) continue;
                if (!p.HasHero || !p.CanJoin && p.LostFight != Setup.Id) { offered.Remove(p.Id); continue; }
                if (!offered.Add(p.Id)) continue;
                Session.Send(Msg.Invite, p.Id, w =>
                {
                    w.Write(Setup.Id);
                    w.Write(Manager.CurrStageData.Combat && !CombatManager.IsEndless && !WithBoss ? Manager.CurrStageData.TitleLocalized : "");
                    w.Write(WithBoss ? "" : Setup.Location);
                    w.Write(Manager.stageLevel);
                    w.Write((byte)Lobby.Kind.Back);
                });
            }
        }

        private Gone GoneAs(byte player)
        {
            PlayerInfo p = Session.Get(player);
            return p == null || !p.HasHero ? null : gone.Find(g => g.Name == p.Name);
        }

        public void AnswerReturn(byte from, bool yes)
        {
            if (!IsLeader || !offered.Contains(from)) return;
            if (!yes) { gone.Remove(GoneAs(from)); offered.Remove(from); return; }
            if (Over || GoneAs(from) == null) Turn(from, true);
            else if (!wantBack.Contains(from) && arriving != from) wantBack.Add(from);
        }

        private void Admit(byte player)
        {
            Gone g = GoneAs(player);
            if (g == null) return;
            arriving = player;
            arrived = false;
            arrivingUntil = Time.realtimeSinceStartup + 45f;
            BattleSetup setup = Setup.Copy();
            setup.Leader = Session.Me;
            setup.Returning = true;
            for (byte i = 0; i < setup.Party.Count; i++)
                if (i == g.Slot) setup.Party[i] = player;
                else if (!Party.Contains(setup.Party[i]) || gone.Exists(x => x.Slot == i)) setup.Party[i] = Nobody;
            Session.Send(Msg.Return, player, setup.Write);
        }

        /// <summary>Too late, or it took too long.</summary>
        private void Turn(byte player, bool stillOutside)
        {
            offered.Remove(player);
            if (stillOutside) Session.Send(Msg.InviteCancel, player, w => w.Write(Setup.Id));
            else SendTo(player, Msg.Leave, w => w.Write(player));
        }

        private void CloseDoor()
        {
            if (arriving != Nobody) Turn(arriving, false);
            arriving = Nobody;
            foreach (byte id in new List<byte>(offered)) Turn(id, true);
            offered.Clear();
            wantBack.Clear();
        }

        /// <summary>Everything stands still and the returning player's arena is ready.</summary>
        private void LetIn()
        {
            byte id = arriving;
            arriving = Nobody;
            arrived = false;
            offered.Remove(id);
            Gone g = GoneAs(id);
            if (g == null) { Turn(id, false); return; }
            byte slot = g.Slot;
            float health = g.Health;
            bool raised = haveRaised.Contains(g.Id);
            Announce(Msg.Back, w => { w.Write(id); w.Write(slot); w.Write(health); w.Write(raised); });
            TakeBack(id, slot, health, raised);
            SendTo(id, Msg.Snapshot, WriteSnapshot);
            TellChampion(id);
            if (CanStrike) TellCharge(id);
            if (WithBoss) TellBoss(id);
            waitingForWave = true;
            waveDeadline = Time.realtimeSinceStartup + 20f;
        }

        // ---------------------------------------------------------------- everybody in the fight

        private void TakeBack(byte id, byte slot, float health, bool raised)
        {
            PlayerInfo info = Session.Get(id);
            if (info == null || info.Skin == null || Party.Contains(id)) return;
            Gone g = gone.Find(x => x.Slot == slot);
            Fighter body = g == null ? null : g.Body;
            if (g != null)
            {
                gone.Remove(g);
                Score score;
                if (g.Id != id && Scores.TryGetValue(g.Id, out score) && !Party.Contains(g.Id)) { Scores.Remove(g.Id); Scores[id] = score; }
                foreach (byte old in new List<byte>(puppets.Keys)) if (puppets[old] == body) puppets.Remove(old);
            }
            haveRaised.Remove(id);
            if (raised) haveRaised.Add(id);
            Setup.Party[slot] = id;
            Party.Add(id);
            loaded.Add(id);
            idleAt.Remove(id);
            waveReady.Remove(id);
            RemoteHero hero = body as RemoteHero;
            if (hero == null)
            {
                DiContainer di = UnityEngine.Object.FindObjectOfType<SceneContext>().Container;
                hero = di.InstantiateComponentOnNewGameObject<RemoteHero>();
                hero.SetPlayer(info);
                puppets[id] = hero;
                PlaceAlly(hero, slot);
                hero.OnDie += Manager.onAllyDie;
                hero.Spawn();
                LineUp(hero);
                SetHealth(hero, health * hero.HealthPool.Max);
                if (health <= 0f) Kill(hero, false);
            }
            else
            {
                hero.SetPlayer(info);
                puppets[id] = hero;
                Puppet.Label(hero, info);
                hero.HealthPool.Set(hero.HealthPoint);
                hero.HealthPool.Curr = health * hero.HealthPool.Max;
                if (health > 0f) Revive(hero, health * hero.HealthPool.Max);
            }
            TellSpeed();
            Overlay.Toast(info.Name + Txt.T(" wraca do walki!", " is back in the fight!"), false);
        }

        // ---------------------------------------------------------------- how things stand

        private void WriteSnapshot(BinaryWriter w)
        {
            w.Write(acts);
            w.Write(Manager.waveNum);
            w.Write(Manager.stageLevel);
            w.Write((byte)Party.Count);
            foreach (byte id in Party) w.Write(id);
            w.Write((byte)haveRaised.Count);
            foreach (byte id in haveRaised) w.Write(id);
            int count = Manager.CurrStageData.GetEnemies(Manager.waveNum).Length;
            w.Write((byte)count);
            for (int i = 0; i < count; i++) WriteSide(w, Manager.enemiesPool[i], Manager.Enemies.Contains(Manager.enemiesPool[i]));
            List<Fighter> ours = new List<Fighter>();
            foreach (byte id in Party) { Fighter f = Find(id); if (f != null) ours.Add(f); }
            if (petFights) ours.Add(Manager.pet);
            w.Write((byte)ours.Count);
            foreach (Fighter f in ours) WriteSide(w, f, !f.State.Dead);
            w.Write((byte)Scores.Count);
            foreach (KeyValuePair<byte, Score> s in Scores) { w.Write(s.Key); w.Write(s.Value.Name); w.Write(s.Value.Damage); w.Write(s.Value.Kills); }
        }

        private void WriteSide(BinaryWriter w, Fighter f, bool alive)
        {
            FighterEnemy enemy = f as FighterEnemy;
            w.Write(IdOf(f));
            w.Write(alive);
            w.Write(f.HealthPool.Max);
            w.Write(f.HealthPool.Curr);
            w.Write((byte)(enemy == null ? 1 : enemy.Phase));
            byte[] status = Session.Pack(s => WriteStatus(s, f.Status));
            w.Write(status.Length);
            w.Write(status);
        }

        private static void WriteStatus(BinaryWriter w, FighterStatus status)
        {
            w.Write(status.burnDmg);
            w.Write(status.poisonDmg);
            w.Write(status.poisonStack);
            w.Write(status.ShieldProtectRatio);
            foreach (StatusId id in System.Enum.GetValues(typeof(StatusId)))
            {
                Counter time = status.Manager.status[id].Counter;
                w.Write(!status.Manager.Has(id) ? 0 : time.LoopTotal < 0 ? -1 : time.LoopLeft); // -1 lasts until the end of the fight.
            }
        }

        private static void ReadStatus(BinaryReader r, FighterStatus status)
        {
            status.burnDmg = r.ReadSingle();
            status.poisonDmg = r.ReadSingle();
            status.poisonStack = r.ReadSingle();
            status.ShieldProtectRatio = r.ReadSingle();
            foreach (StatusId id in System.Enum.GetValues(typeof(StatusId)))
            {
                int left = r.ReadInt32();
                if (left != 0) status.Manager.Add(id, left, id == StatusId.Poison ? "x" + status.poisonStack : "");
            }
        }

        private static List<Side> ReadSides(BinaryReader r)
        {
            List<Side> list = new List<Side>();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                Side s = new Side { Id = r.ReadByte(), Alive = r.ReadBoolean(), Max = r.ReadSingle(), Health = r.ReadSingle(), Phase = r.ReadByte() };
                s.Status = r.ReadBytes(r.ReadInt32());
                list.Add(s);
            }
            return list;
        }

        // ---------------------------------------------------------------- the returning player's side

        private void ReadSnapshot(BinaryReader r)
        {
            acts = r.ReadInt32();
            reportedActs = -1;
            WaveInfo wave = new WaveInfo { Num = r.ReadInt32(), Level = r.ReadInt32() };
            Party.Clear();
            for (int n = r.ReadByte(); n > 0; n--) Party.Add(r.ReadByte());
            haveRaised.Clear();
            for (int n = r.ReadByte(); n > 0; n--) haveRaised.Add(r.ReadByte());
            foes = ReadSides(r);
            friends = ReadSides(r);
            Scores.Clear();
            for (int n = r.ReadByte(); n > 0; n--) Scores[r.ReadByte()] = new Score { Name = r.ReadString(), Damage = r.ReadSingle(), Kills = r.ReadInt32() };
            wave.Hp = new float[foes.Count];
            for (int i = 0; i < wave.Hp.Length; i++) wave.Hp[i] = foes[i].Max;
            foreach (byte id in Party)
            {
                loaded.Add(id);
                if (id != Session.Me) waveReady[id] = wave.Num;
            }
            Manager.bossIntroSaid = Manager.npcIntroSaid = true;
            arrivedWave = wave;
            Returning = false;
        }

        /// <summary>The wave as the others see it has just been created here.</summary>
        private void CatchUpWave()
        {
            if (foes == null) return;
            if (Manager.waveNum > 0) Manager.ui.WaveView.SetCurrWave(Manager.waveNum);
            foreach (Side s in foes)
            {
                FighterEnemy e = (FighterEnemy)Find(s.Id);
                if (s.Phase == 2)
                {
                    e.Data = NpcFighterData.Get(NpcId.Soph2);
                    e.Phase = 2;
                }
                if (s.Alive) { e.HealthPool.Curr = s.Health; continue; }
                e.State.Dead = true;
                e.State.Activated = false;
                e.UI.Disable();
                Manager.Enemies.Remove(e);
            }
            foreach (Side s in friends)
            {
                Fighter f = Find(s.Id);
                if (f == null) continue;
                if (s.Alive) f.HealthPool.Curr = Mathf.Min(s.Health, f.HealthPool.Max);
                else Kill(f, false);
            }
        }

        /// <summary>Appearing in the arena wipes the numbers behind the statuses, so they come last.</summary>
        private void CatchUpStatuses()
        {
            if (foes == null) return;
            foes.AddRange(friends);
            foreach (Side s in foes)
            {
                Fighter f = Find(s.Id);
                if (f == null || f.State.Dead || !s.Alive) continue;
                using (BinaryReader r = new BinaryReader(new MemoryStream(s.Status))) ReadStatus(r, f.Status);
            }
            foes = friends = null;
        }

        private void GiveUpReturning(string why)
        {
            Returning = false;
            Over = true;
            sentAway = true;
            if (why != null) Overlay.Toast(why, false);
        }
    }
}
