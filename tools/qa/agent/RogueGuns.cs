#if QA_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// The two guns of build 5.1 where they meet cards, special zombies and the boss. The plain rules of both are in the tests of the
    /// project (GunTests), how they feel is in QaWeather.
    /// </summary>
    internal sealed partial class RogueRules
    {
        /// <summary>Holds the button down on a zombie that is kept in front of survivor 0. Returns the strokes it took, or -1.</summary>
        private int StrokesFor(ZombieHandle zombie, Vector3 at, int most)
        {
            _s.LookAt(0, at + Vector3.up);
            _s.Orders[0].Buttons = CommandButtons.Fire;
            int from = _s.Log.Count;
            int Strokes() => _s.Log.Skip(from).Count(e => e.Type == GameplayEventType.ShotFired && e.ActorId == 0);
            _s.Until(() =>
            {
                _s.S(0).Health = 100;
                Hold(zombie, at, _s.Yaw + 180f);
                return !_s.Alive(zombie) || Strokes() > most;
            }, most + 2f);
            _s.Orders[0].Buttons = CommandButtons.None;
            return _s.Alive(zombie) ? -1 : Strokes();
        }

        private IEnumerator NewGunsAndCards()
        {
            yield return _s.Begin(Setup(610));
            bool Lit(WeaponId gun, int magazine)
            {
                _s.Calm();
                _s.Put(0, _s.At(0f));
                _s.Give(0, CardId.C14);
                _s.Arm(0, gun);
                _s.S(0).Primary.Magazine = magazine;
                _s.Ticks(1);
                return CardRules.IsActiveNow(_s.View, 0, CardId.C14);
            }
            bool rifle = Lit(WeaponId.Rifle, 5), full = Lit(WeaponId.Smg, 6), last = Lit(WeaponId.Smg, 5), blade = Lit(WeaponId.Machete, 1);
            _s.Check("GUN cards", "\"Năm Viên Cuối\" is lit for the last five rounds of a rifle and of an SMG", rifle && last && !full, Say("rifle 5", rifle, "SMG 6", full, "SMG 5", last));
            _s.Check("GUN cards", "\"Năm Viên Cuối\" is not lit for a blade, which has no last rounds and gets nothing from it", !blade, Say("lit", blade));

            // C08: a teammate with a blade has nothing to hand over, one with an SMG has.
            float Reload(WeaponId mate)
            {
                _s.Calm();
                _s.Put(0, _s.At(0f));
                _s.Put(1, _s.At(1.5f));
                _s.Give(0, CardId.C08);
                _s.Arm(1, mate);
                _s.Ticks(1);
                return CardRules.ReloadScale(_s.View, 0, out _);
            }
            float alone = Reload(WeaponId.Machete), swaps = Reload(WeaponId.Smg);
            bool swapLit = CardRules.IsActiveNow(_s.View, 0, CardId.C08);
            _s.Arm(0, WeaponId.Machete);
            _s.Ticks(1);
            _s.Check("GUN cards", "beside somebody with rounds \"Đổi Băng\" is lit for a gun and not for a blade, which is never loaded", swapLit && !CardRules.IsActiveNow(_s.View, 0, CardId.C08), Say("rifle", swapLit, "blade", CardRules.IsActiveNow(_s.View, 0, CardId.C08)));
            _s.Check("GUN cards", "\"Đổi Băng\" takes rounds from a teammate with an SMG and none from one with a blade", alone == 1f && swaps < 1f, Say("beside a blade", alone, "beside an SMG", swaps));

            // D2: whoever carries a blade is passed over, and the next one gets the share.
            int box = Enumerable.Range(0, _s.Sim.PickupCount).First(i => _s.Sim.Pickup(i).Kind == PickupKind.AmmoBox && _s.Sim.Pickup(i).Available);
            Vector3 home = _s.Sim.Pickup(box).Position;
            _s.Calm();
            _s.Give(0, CardId.D2);
            _s.Sim.Context.Pickups[box].Position = _s.At(1f) + Vector3.up * 0.3f;
            _s.Put(0, _s.At(0f));
            for (int id = 1; id < 4; id++) _s.Put(id, _s.At(1f + 2f * id));
            _s.Arm(1, WeaponId.Machete);
            _s.Arm(3, WeaponId.Smg);
            foreach (int id in new[] { 0, 2, 3 }) _s.S(id).Primary.Reserve = 10;
            _s.Ticks(2);
            _s.Order(0, CommandButtons.Interact, InteractKind.Pickup, box);
            _s.Ticks(3);
            _s.Release(0);
            int[] got = Enumerable.Range(0, 4).Select(id => _s.S(id).Primary.Reserve - (id == 1 ? -1 : 10)).ToArray();
            _s.Sim.Context.Pickups[box].Position = home;
            _s.Check("GUN cards", "\"Góp Đạn\" passes over a teammate with a blade and gives his share to the next one", got[0] > 0 && got[1] == 0 && got[2] > 0 && got[3] > 0, string.Join(",", got));

            // A box is of no use to a blade: it stays where it is, and nobody loses it.
            _s.Calm(WeaponId.Machete);
            _s.Sim.Context.Pickups[box].Position = _s.At(1f) + Vector3.up * 0.3f;
            _s.Sim.Context.Pickups[box].Available = true;
            _s.Put(0, _s.At(0f));
            _s.Ticks(2);
            _s.Order(0, CommandButtons.Interact, InteractKind.Pickup, box);
            _s.Ticks(3);
            _s.Release(0);
            bool stays = _s.Sim.Pickup(box).Available && _s.S(0).Primary.Reserve == -1;
            _s.Sim.Context.Pickups[box].Position = home;
            _s.Check("GUN cards", "with a blade in hand a box of ammunition stays on the ground", stays, Say("there", _s.Sim.Pickup(box).Available, "reserve", _s.S(0).Primary.Reserve));
        }

        private IEnumerator BladeAndSpecials()
        {
            yield return _s.Begin(Setup(611));
            var strokes = new List<string>();
            bool dies = true;
            foreach (SpecialKind kind in new[] { SpecialKind.None, SpecialKind.Helmet, SpecialKind.Speaker, SpecialKind.Mannequin, SpecialKind.Guard })
            {
                _s.Calm(WeaponId.Machete);
                _s.Put(0, _s.At(0f));
                Vector3 at = _s.At(1.4f);
                ZombieHandle zombie = _s.Zombie(at, _s.Yaw + 180f, kind);
                _s.Ticks(2);
                int health = _s.Z(zombie).Health, needs = Mathf.CeilToInt(health / (float)_s.Sim.Config.Weapons[(int)WeaponId.Machete].damage);
                // A mannequin somebody looks at is hard as stone. A push cracks it, and then a blade is worth more than its number.
                if (kind == SpecialKind.Mannequin)
                {
                    _s.Shove(0, zombie);
                    needs = Mathf.CeilToInt(needs / _s.Sim.Config.Specials.crackedDamageScale);
                }
                int took = StrokesFor(zombie, at, 14);
                dies &= took >= needs && took <= needs + 1;
                strokes.Add(Say(kind, "health", health, "strokes", took, "at least", needs));
            }
            _s.Check("GUN blade", "a blade kills every kind of zombie, in as many strokes as its health asks for; a mannequin after a push", dies, string.Join("; ", strokes));

            // The boss is above it, and says so by not even flinching. Whoever has only a blade needs the pistol.
            yield return Fight(612);
            _s.Arm(0, WeaponId.Machete);
            int had = He.SpeakerHealth, body = HisBody.Health, stage = He.Stage;
            Vector3 beside = HisBody.Position + Quaternion.Euler(0f, HisBody.Yaw, 0f) * Vector3.back * 1.6f;
            int swings = 0;
            _s.Log.Clear();
            for (int i = 0; i < 180; i++)
            {
                _s.S(0).Health = 100;
                _s.Put(0, HisBody.Position + (beside - HisBody.Position));
                _s.LookAt(0, HisBody.Position + Vector3.up);
                _s.Orders[0].Buttons = CommandButtons.Fire;
                _s.Ticks(1);
            }
            _s.Release(0);
            swings = _s.Count(GameplayEventType.ShotFired, e => e.ActorId == 0);
            _s.Check("GUN blade", "the boss loses nothing to a blade, neither his body nor a speaker", swings >= 3 && He.Stage == stage && He.SpeakerHealth == had && HisBody.Health == body, Say("strokes", swings, "speaker", had, "->", He.SpeakerHealth, "body", body, "->", HisBody.Health));
        }
    }
}
#endif
