#if QA_ROGUE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>The three special zombies of slice 1 against 04-game-design.md 6.2 and 6.3: strength, blow, warning and the way to beat them.</summary>
    internal sealed partial class RogueRules
    {
        /// <summary>One bullet of a rifle, without the uncertainty of aiming. Returns the health it took.</summary>
        private int Bullet(ZombieHandle zombie, HitZone zone, int by = 0, int amount = 34)
        {
            int had = _s.Z(zombie).Health;
            _s.Sim.Damage.DamageZombie(zombie, new DamageInfo
            {
                Source = DamageSource.Survivor, SourceId = by, Weapon = WeaponId.Rifle, Zone = zone, Amount = amount, Point = _s.Z(zombie).Position + Vector3.up,
                Direction = (_s.Z(zombie).Position - _s.S(by).Position).normalized
            });
            return _s.Alive(zombie) ? had - _s.Z(zombie).Health : had;
        }

        /// <summary>The time a zombie needs for the way between two marks, while it hunts survivor 0 down the room.</summary>
        private float SpeedOf(ZombieHandle zombie)
        {
            Vector3 from = default;
            uint start = 0;
            for (int i = 0; i < 900; i++)
            {
                _s.Ticks(1);
                float left = RogueStage.Flat(_s.Z(zombie).Position, _s.S(0).Position);
                if (start == 0 && _s.Z(zombie).Speed > 1f && _s.Z(zombie).TargetSurvivorId == 0 && i > 30)
                {
                    from = _s.Z(zombie).Position;
                    start = _s.Sim.Match.Tick;
                }
                else if (start > 0 && (left < 3f || _s.Sim.Match.Tick - start >= 60))
                    return RogueStage.Flat(_s.Z(zombie).Position, from) / SimTime.ToSeconds(_s.Sim.Match.Tick - start);
            }
            return -1f;
        }

        /// <summary>First blow of a zombie against survivor 0, who stands still: warning, damage, and the time to the next blow.</summary>
        private void Blows(ZombieHandle zombie, bool ownWarning, out float warning, out int damage, out float interval)
        {
            _s.S(0).Health = 100;
            bool Begins(GameplayEvent e) => e.TargetId == zombie.Slot && e.Type == (ownWarning ? GameplayEventType.SpecialWindup : GameplayEventType.ZombieAttack);
            _s.Log.Clear();
            _s.Run(14f, () => _s.Log.Count(Begins) >= 2 && _s.Count(GameplayEventType.SurvivorDamaged) >= 1);
            uint[] starts = _s.Log.Where(Begins).Select(e => e.Tick).ToArray();
            GameplayEvent hit = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.SurvivorDamaged);
            warning = starts.Length > 0 && hit.Tick > 0 ? (hit.Tick - starts[0]) * Tick : -1f;
            damage = hit.Amount;
            interval = starts.Length > 1 ? (starts[1] - starts[0]) * Tick : -1f;
        }

        private IEnumerator Helmet()
        {
            yield return _s.Begin(Setup(81));
            _s.Calm();
            _s.Put(0, _s.At(0f));
            ZombieHandle zombie = _s.Zombie(_s.At(7f), _s.Yaw, SpecialKind.Helmet);
            _s.Ticks(3);
            int health = _s.Z(zombie).Health, head = Bullet(zombie, HitZone.Head) + Bullet(zombie, HitZone.Head) + Bullet(zombie, HitZone.Head, 0, 102), body = Bullet(zombie, HitZone.Body);
            _s.Ticks(1);
            int clinks = _s.Count(GameplayEventType.SpecialPartHit);
            _s.Check("RT-06 helmet", "200 health; hits on the head do nothing while the helmet is on and only make a noise, the body can be shot", health == 200 && head == 0 && body == 34 && clinks == 3,
                Say("health", health, "head", head, "body", body, "part hits", clinks));

            // The same with a real gun: over the sights at the head.
            _s.Calm();
            _s.Put(0, _s.At(0f));
            zombie = _s.Zombie(_s.At(6f), _s.Yaw, SpecialKind.Helmet);
            _s.Ticks(3);
            _s.Shoot(0, zombie, 1.6f);
            bool bounced = _s.Alive(zombie) && _s.Z(zombie).Health == 200 && _s.Count(GameplayEventType.SpecialPartHit) == 1;
            _s.Release(0);
            _s.Until(() => RogueStage.Flat(_s.Z(zombie).Position, _s.S(0).Position) < 1.5f, 6f);
            _s.Shove(0, zombie);
            _s.Ticks(1);
            bool off = _s.Special(zombie).Phase == SpecialPhase.Broken && _s.Count(GameplayEventType.SpecialPartBroken) == 1;
            _s.Shoot(0, zombie, 1.6f);
            bool dead = !_s.Alive(zombie);
            GameplayEvent killed = _s.Log.LastOrDefault(e => e.Type == GameplayEventType.SpecialKilled);
            _s.Check("RT-06 helmet", "by hand: a shot at the helmet bounces off, one push knocks it off, then one rifle bullet in the head kills",
                bounced && off && dead && killed.Param == (byte)SpecialKind.Helmet && killed.Param2 == 1, Say("bounced", bounced, "off", off, "dead", dead, "counted as countered", killed.Param2));

            _s.Calm();
            _s.Put(0, _s.At(0f));
            zombie = _s.Zombie(_s.At(Mathf.Min(_s.Ahead, 14f)), _s.Yaw + 180f, SpecialKind.Helmet, SpawnKind.Group, _s.At(0f));
            float speed = SpeedOf(zombie);
            Blows(zombie, false, out float warning, out int damage, out float interval);
            _s.Check("RT-06 helmet", "4.4 m/s, 10 health a blow, 0.45 s of warning, a blow every 1.5 s, like an ordinary zombie", RogueStage.Close(speed, 4.4f, 0.25f) && damage == 10 && RogueStage.Close(warning, 0.45f, 0.05f) && RogueStage.Close(interval, 1.5f, 0.15f),
                Say("speed", speed, "damage", damage, "warning", warning, "interval", interval));
        }

        private IEnumerator Speaker()
        {
            yield return _s.Begin(Setup(82));
            _s.Calm();
            _s.Put(0, _s.At(0f));
            float far = Mathf.Clamp(_s.Ahead - 1f, 8f, 15f);
            // Its back to the player, so that the box can be seen; the others stand around it.
            ZombieHandle music = _s.Zombie(_s.At(far), _s.Yaw, SpecialKind.Speaker), near = _s.Zombie(_s.At(far - 4.5f), _s.Yaw), away = _s.Zombie(_s.At(far - 7.2f), _s.Yaw);
            _s.Ticks(8);
            int health = _s.Z(music).Health, box = _s.Special(music).PartHealth;
            // The aura: 68 in a moment would make an ordinary zombie stagger.
            Bullet(near, HitZone.Body);
            Bullet(near, HitZone.Body);
            _s.Ticks(2);
            bool steady = _s.Z(near).Mode != ZombieMode.Stagger;
            Bullet(music, HitZone.Part);
            int body = 350 - _s.Z(music).Health, after = _s.Special(music).PartHealth;
            _s.Check("RT-06 speaker", "350 health and 120 for the box, which is hit without hurting the body; zombies within 12 m do not stagger", health == 350 && box == 120 && body == 0 && after == 86 && steady, Say("health", health, "box", box, "->", after, "body lost", body, "steady", steady));
            for (int i = 0; i < 3 && _s.Special(music).Phase == SpecialPhase.Active; i++) Bullet(music, HitZone.Part);
            _s.Ticks(3);
            bool broken = _s.Special(music).Phase == SpecialPhase.Broken, stunned = _s.Z(near).Mode == ZombieMode.Stagger, spared = _s.Z(away).Mode != ZombieMode.Stagger;
            float stun = _s.Until(() => _s.Z(near).Mode != ZombieMode.Stagger, 5f);
            _s.Check("RT-06 speaker", "the box breaks: everything within 6 m is stunned for three seconds, 7.2 m away nothing", broken && stunned && spared && RogueStage.Close(stun, 3f, 0.15f), Say("broken", broken, "near", stunned, "away spared", spared, "for", stun));
            Bullet(away, HitZone.Body);
            Bullet(away, HitZone.Body);
            _s.Ticks(2);
            _s.Check("RT-06 speaker", "without the music zombies stagger again", _s.Z(away).Mode == ZombieMode.Stagger || !_s.Alive(away));

            // With the gun: three rifle bullets of 34 leave 18, the fourth breaks the box.
            _s.Calm();
            _s.Put(0, _s.At(0f));
            music = _s.Zombie(_s.At(Mathf.Min(9f, _s.Ahead - 1f)), _s.Yaw, SpecialKind.Speaker);
            _s.Ticks(2);
            _s.Shoot(0, music, 1.265f);
            int part = _s.Special(music).PartHealth;
            bool inPart = _s.Count(GameplayEventType.SpecialPartHit) >= 1;
            _s.Release(0);
            _s.Check("RT-06 speaker", "by hand: a rifle bullet aimed at the box on its back hits the box", inPart && part == 86 && _s.Z(music).Health == 350, Say("box", part, "body", _s.Z(music).Health));

            // It does not come closer than twelve metres by itself and does not run away either.
            _s.Calm();
            _s.Put(0, _s.At(0f));
            for (int id = 1; id < 6; id++) _s.Put(id, _s.At(0.5f * id - 1.5f, id % 2 == 0 ? 0.8f : -0.8f));
            music = _s.Zombie(_s.At(Mathf.Min(_s.Ahead, 20f)), _s.Yaw + 180f, SpecialKind.Speaker, SpawnKind.Group, _s.At(0f));
            float least = 99f, most = 0f, fastest = 0f;
            int blows = 0;
            _s.Run(8f);
            _s.Run(20f, () =>
            {
                float nearest = Enumerable.Range(0, 6).Min(id => RogueStage.Flat(_s.S(id).Position, _s.Z(music).Position));
                least = Mathf.Min(least, nearest);
                most = Mathf.Max(most, nearest);
                fastest = Mathf.Max(fastest, _s.Z(music).Speed);
                return false;
            });
            blows = _s.Count(GameplayEventType.SurvivorDamaged);
            _s.Check("RT-06 speaker", "it keeps 12 to 18 m away, walks 3.2 m/s and does not hit", least > 9.5f && most < 21f && fastest > 2.5f && fastest < 3.45f && blows == 0, Say("nearest", least, "farthest", most, "speed", fastest, "blows", blows));
        }

        /// <summary>
        /// The director lets a mannequin go only in a build-up, and the next one 20 s after the last new kind, so this may take a
        /// while although somebody stands with his back to it.
        /// </summary>
        private float Wakes(ZombieHandle doll) => _s.Until(() => _s.Special(doll).Revealed, 120f);

        private IEnumerator Mannequin()
        {
            yield return _s.Begin(Setup(83));
            _s.Calm();
            // It stands still as long as nobody comes close.
            _s.Put(0, _s.At(0f));
            float far = Mathf.Min(11f, _s.Ahead);
            ZombieHandle doll = _s.Zombie(_s.At(far), _s.Yaw + 180f, SpecialKind.Mannequin);
            _s.LookAwayFrom(0, _s.At(far));
            // Long enough for the first build-up, before which the director wakes none of them anyway.
            _s.Until(() => _s.View.Pacing == PacingPhase.BuildUp, 90f);
            _s.Run(25f);
            bool sleeps = _s.Special(doll).Phase == SpecialPhase.Dormant && RogueStage.Flat(_s.Z(doll).Position, _s.At(far)) < 0.05f && _s.Count(GameplayEventType.SpecialRevealed) == 0;
            // Now somebody passes and does not look.
            _s.Put(0, _s.At(far - 6.5f));
            _s.LookAwayFrom(0, _s.At(far));
            float wakes = Wakes(doll);
            float speed = 0f;
            for (int i = 0; i < 30 && RogueStage.Flat(_s.Z(doll).Position, _s.S(0).Position) > 2.5f; i++)
            {
                Vector3 from = _s.Z(doll).Position;
                _s.Ticks(6);
                speed = Mathf.Max(speed, RogueStage.Flat(_s.Z(doll).Position, from) / (6f * Tick));
            }
            _s.Check("RT-06 mannequin", "it sleeps 11 m away, wakes when somebody passes within 8 m without looking, and runs 5.2 m/s", sleeps && wakes >= 0f && RogueStage.Close(speed, 5.2f, 0.1f), Say("slept", sleeps, "woke after", wakes, "speed", speed));

            // A look freezes it. Since slice 2 the eyes of a bot count only when no player lives any more (04-game-design.md 6.3).
            var frozen = new List<string>();
            bool still = true;
#if QA_RUN
            string[] who = { "the player", "a bot while the player lives", "another player on the ground", "a bot when the player is dead" };
#else
            string[] who = { "the player", "a bot", "one on the ground" };
#endif
            for (int look = 0; look < who.Length; look++)
            {
                _s.Calm();
                _s.Obey(1, who[look].Contains("another player"));
                _s.Put(0, _s.At(1.5f));
                _s.Put(1, _s.At(0f));
                if (who[look].Contains("ground")) _s.Down(1);
                doll = _s.Zombie(_s.At(Mathf.Min(9f, _s.Ahead)), _s.Yaw + 180f, SpecialKind.Mannequin);
                _s.LookAwayFrom(0, _s.At(9f));
                _s.LookAwayFrom(1, _s.At(9f));
                Wakes(doll);
                _s.Ticks(15);
                if (who[look].Contains("dead")) _s.Kill(0);
                int eye = look == 0 ? 0 : 1;
                _s.LookAt(eye, _s.Z(doll).Position);
                _s.Ticks(8);
                Vector3 there = _s.Z(doll).Position;
                float moved = 0f;
                bool free = who[look].Contains("while");
                _s.Run(free ? 0.5f : 4f, () =>
                {
                    moved = Mathf.Max(moved, RogueStage.Flat(_s.Z(doll).Position, there));
                    return false;
                });
                int hard = Bullet(doll, HitZone.Body);
                _s.LookAwayFrom(eye, _s.Z(doll).Position);
                float again = _s.Until(() => RogueStage.Flat(_s.Z(doll).Position, there) > 0.02f, 3f);
                still &= free ? moved > 0.5f && hard == 34 : moved < 0.01f && hard == 5 && again > 0.3f && again < (who[look].Contains("dead") ? 0.9f : 0.65f);
                frozen.Add(Say(who[look] + ":", "moved", moved, "bullet", hard, "walks again after", again));
            }
            _s.Obey(1, false);
            _s.Check("RT-06 mannequin", "as long as a player looks, also one on the ground, it does not move at all and a bullet of 34 takes 5; it walks again 0.4 s after the last look. The look of a bot counts only when no player lives", still, string.Join(" | ", frozen));

            // A push cracks it, also while somebody looks.
            _s.Calm();
            _s.Put(0, _s.At(0f));
            doll = _s.Zombie(_s.At(1.4f), _s.Yaw + 180f, SpecialKind.Mannequin);
            _s.LookAt(0, _s.At(1.4f));
            _s.Ticks(3);
            int health = _s.Z(doll).Health;
            _s.Shove(0, doll);
            bool cracked = _s.Special(doll).Phase == SpecialPhase.Cracked;
            int soft = Bullet(doll, HitZone.Body);
            float whole = _s.Until(() => _s.Special(doll).Phase != SpecialPhase.Cracked, 5f);
            _s.Check("RT-06 mannequin", "260 health; a push cracks the shell for three seconds, in which a bullet takes half as much again", health == 260 && cracked && soft == 51 && RogueStage.Close(whole, 3f, 0.1f), Say("health", health, "cracked", cracked, "bullet", soft, "for", whole));

            _s.Calm();
            _s.Put(0, _s.At(1f));
            doll = _s.Zombie(_s.At(6f), _s.Yaw + 180f, SpecialKind.Mannequin);
            _s.LookAwayFrom(0, _s.At(6f));
            Wakes(doll);
            Blows(doll, true, out float warning, out int damage, out float interval);
            float told = _s.Log.Where(e => e.Type == GameplayEventType.SpecialWindup).Select(e => e.Value).DefaultIfEmpty(-1f).First();
            _s.Check("RT-06 mannequin", "25 health a blow after half a second of warning, every two seconds", damage == 25 && RogueStage.Close(warning, 0.5f, 0.05f) && Close(told, 0.5f) && RogueStage.Close(interval, 2f, 0.2f), Say("damage", damage, "warning", warning, "told", told, "interval", interval));

            // Looking at it in time stops the arm that is already up.
            _s.Calm();
            _s.Put(0, _s.At(1f));
            doll = _s.Zombie(_s.At(6f), _s.Yaw + 180f, SpecialKind.Mannequin);
            _s.LookAwayFrom(0, _s.At(6f));
            Wakes(doll);
            _s.Until(() => _s.Count(GameplayEventType.SpecialWindup) > 0, 6f);
            _s.Ticks(6);
            _s.LookAt(0, _s.Z(doll).Position);
            _s.Run(2.5f);
            _s.Check("RT-06 mannequin", "turning round during the warning stops the blow", _s.Count(GameplayEventType.SpecialWindup) == 1 && _s.S(0).Health == 100, Say("windups", _s.Count(GameplayEventType.SpecialWindup), "health", _s.S(0).Health));
        }
    }
}
#endif
