#if QA_RUN
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// Bầu Sô against 04-game-design.md 6.5 of the roguelite run and 03-architecture-lat-2-4.md 10 (BT-01 to BT-06). The seat that
    /// balances him goes on changing his numbers, so the rules are checked with whatever he is set to; whether these are the
    /// numbers that were agreed is one check of its own, <see cref="NumbersOfHim"/>.
    /// </summary>
    internal sealed partial class RogueRules
    {
        private BossSystem Boss => _s.Sim.Context.Boss;
        private BossState He => _s.Sim.Boss.State;
        private ZombieState HisBody => _s.Sim.Context.Horde.Get(He.Slot);
        private ZombieHandle Him => new ZombieHandle(He.Slot, HisBody.Generation);
        private Vector3 HisSpeaker => BossSpeakers.Center(HisBody.Position, HisBody.Yaw, He.Stage - 1);
        private CircleDef Ring(int id) => _s.Sim.Level.Circles[id];
        private CircleMode Light(int id) => _s.Sim.Boss.Circle(id).Mode;

        private BossConfig Set => _s.Sim.Config.Boss;
        /// <summary>From the last light of a ring until the others, and until the same one, can be switched on again.</summary>
        private float OthersRest => Set.circleCooldownSeconds;
        private float UsedRests => Set.circleCooldownSeconds + Set.circleRestSeconds;
        /// <summary>What one rifle bullet takes from the open speaker while he is shorted, what he may lose before he comes to, and enough bullets for that.</summary>
        private int PerBullet => Mathf.FloorToInt(34 * Set.shortedDamageScale + 0.5f);
        private int InOneGo => Mathf.CeilToInt(Set.speakerHealth[He.Stage - 1] * Set.shortedMaxShare);
        private int Plenty => Mathf.CeilToInt(Set.speakerHealth.Max() * Set.shortedMaxShare / PerBullet) + 3;

        /// <summary>How many he calls, by the number of survivors he has heard within the last half minute.</summary>
        private int Choir(int heard, int stage = 1, float overtime = 1f)
        {
            IReadOnlyList<float> byHumans = _s.Sim.Config.Director.humanCountSpawnMultiplier;
            float scale = byHumans[Mathf.Clamp(Enumerable.Range(0, 6).Count(id => _s.S(id).IsHuman), 1, byHumans.Count) - 1];
            if (Road.StageCount > 0) scale *= Set.runChorusScale;
            return Mathf.Max(1, Mathf.RoundToInt(Set.chorusSize[stage - 1] * Set.chorusShare[Mathf.Clamp(heard, 1, 6) - 1] * scale * overtime));
        }

        /// <summary>A walkable place in the yard, near what was asked for.</summary>
        private Vector3 Ground(float x, float z) => Ground(new Vector3(x, 0f, z));
        private Vector3 Ground(Vector3 wanted)
        {
            wanted.y = 0f;
            for (float reach = 0.3f; reach < 4f; reach *= 1.6f) if (_s.Sim.Context.Nav.TrySample(wanted, reach, out Vector3 on)) return on;
            throw new InvalidOperationException("No ground at " + wanted);
        }

        private void PutHim(Vector3 feet, float yaw)
        {
            ref ZombieState body = ref _s.Body(Him);
            body.Position = body.PrevPosition = Ground(feet);
            body.Yaw = yaw;
        }

        /// <summary>He is kept in one place, whatever he wants, until something is true.</summary>
        private float Pinned(Vector3 at, float yaw, Func<bool> done, float most) => _s.Until(() =>
        {
            if (done()) return true;
            PutHim(at, yaw);
            return false;
        }, most);

        /// <summary>Both gates are open and the player has called the rescue at the radio. The others wait far away and are silent.</summary>
        private IEnumerator Called(MatchSetup setup, params int[] humans)
        {
            yield return AtTheRadio(setup, humans);
            CallHim();
        }

        private IEnumerator AtTheRadio(MatchSetup setup, params int[] humans)
        {
            yield return _s.Begin(setup, humans);
            _s.Calm();
            for (int i = 0; i < _s.Sim.GateCount; i++) _s.OpenGate(i);
            Vector3 radio = _s.Sim.Level.RadioPosition;
            if (!_s.Beside(radio, 0.4f, 1.7f, out Vector3 feet)) throw new InvalidOperationException("No place at the radio.");
            _s.Put(0, feet);
            _s.LookAt(0, new Vector3(radio.x, 0f, radio.z));
            _s.Release(0);
        }

        private void CallHim()
        {
            _s.Log.Clear();
            _s.Order(0, CommandButtons.Interact, InteractKind.CallRescue);
            if (_s.Until(() => _s.Count(GameplayEventType.RescueCalled) > 0, 4f) < 0f) throw new InvalidOperationException("Nobody can call the rescue.");
            _s.Order(0, CommandButtons.None);
        }

        /// <summary>The same, and he is there and free to go.</summary>
        private IEnumerator Fight(ulong seed, params int[] humans)
        {
            yield return Called(Setup(seed), humans);
            if (_s.Until(() => He.Act == BossAct.Roaming, 12f) < 0f) throw new InvalidOperationException("He does not come: " + He.Act);
        }

        // What was agreed ------------------------------------------------------------------------------------------------

        /// <summary>The numbers of .tmp/handoff/boss.md. Any other number in a build is an old one or a mistake.</summary>
        private IEnumerator NumbersOfHim()
        {
            yield return _s.Begin(Setup(200));
            var wrong = new List<string>();
            void Same(string name, object agreed, object now)
            {
                string Text(object value) => value is IEnumerable<int> i ? string.Join("/", i) : value is IEnumerable<float> f ? string.Join("/", f.Select(x => x.ToString("0.###"))) : value is float n ? n.ToString("0.###") : value.ToString();
                if (Text(agreed) != Text(now)) wrong.Add(name + " " + Text(now) + " instead of " + Text(agreed));
            }
            Same("callAmmoShare", 0.7f, Set.callAmmoShare);
            Same("arrival", new[] { 4f, 3f }, new[] { Set.arrivalDelaySeconds, Set.arrivalSeconds });
            Same("speakerHealth", new[] { 2000, 2000, 2000 }, Set.speakerHealth);
            Same("speakerAmmoDrops", 2, Set.speakerAmmoDrops);
            Same("shorted damage, share, seconds", new[] { 0.65f, 0.6f, 8f }, new[] { Set.shortedDamageScale, Set.shortedMaxShare, Set.shortedSeconds });
            Same("speed", new[] { 2.8f, 3.2f, 3.8f }, Set.speed);
            Same("wave: damage, warning, range, trigger, angle, push", new[] { 20f, 0.7f, 8f, 6.5f, 90f, 4f }, new[] { Set.waveDamage, Set.waveWarningSeconds, Set.waveRange, Set.waveTriggerRange, Set.waveAngle, Set.wavePushDistance });
            Same("waveInterval", new[] { 7f, 6f, 6f }, Set.waveInterval);
            Same("waveCount", new[] { 1, 1, 2 }, Set.waveCount);
            Same("firstChorusSeconds", 12f, Set.firstChorusSeconds);
            Same("chorusSize", new[] { 36, 45, 54 }, Set.chorusSize);
#if QA_JOBS
            // Measured anew for 5.5, with 24 cards, the jobs and the two new special zombies.
            Same("runChorusScale", 1.04f, Set.runChorusScale);
            Same("chorusScale of the three nights", new[] { 0.98f, 1f, 1.2f }, _s.Sim.Config.Run.difficulties.Select(d => d.chorusScale));
#else
            Same("runChorusScale", 1.11f, Set.runChorusScale);
#endif
            Same("botBossPickupDelay", 6f, _s.Sim.Config.Bot.botBossPickupDelay);
            Same("chorusShare", new[] { 0.25f, 0.25f, 0.25f, 0.45f, 0.65f, 1f }, Set.chorusShare);
            Same("chorusHeardSeconds", 30f, Set.chorusHeardSeconds);
            Same("chorusInterval", new[] { 40f, 35f, 30f }, Set.chorusInterval);
            Same("chorusHelmets", new[] { 0, 0, 1 }, Set.chorusHelmets);
            Same("ring: radius, hold, power, pause, rest", new[] { 5f, 2f, 10f, 20f, 15f }, new[] { Set.circleRadius, Set.switchHoldSeconds, Set.circlePoweredSeconds, Set.circleCooldownSeconds, Set.circleRestSeconds });
            Same("burntCircles", new[] { 0, 0, 1 }, Set.burntCircles);
            Same("overtime: from, step, share", new[] { 240f, 30f, 0.25f }, new[] { Set.overtimeSeconds, Set.overtimeStepSeconds, Set.overtimeSizeStep });
            _s.Check("BT numbers", "he has the numbers that were agreed", wrong.Count == 0, string.Join(", ", wrong));
        }

        // The course of the stand -----------------------------------------------------------------------------------------

        private IEnumerator BossComes()
        {
            yield return _s.Begin(Setup(201));
            _s.Calm();
            _s.OpenGate(0);
            _s.OpenGate(1);
            bool waits = Boss != null && He.Act == BossAct.None && !Boss.RulesTheStand;
            // The switches stand in the yard long before he comes.
            _s.Beside(Ring(1).SwitchPosition, 0.4f, 1.6f, out Vector3 lever);
            _s.Put(0, lever);
            _s.LookAt(0, new Vector3(Ring(1).SwitchPosition.x, 0f, Ring(1).SwitchPosition.z));
            _s.Release(0);
            bool offered = InteractionQuery.FindFocus(_s.View, 0, out InteractKind kind, out _) && kind == InteractKind.ThrowSwitch;
            _s.Order(0, CommandButtons.Interact, InteractKind.ThrowSwitch, 1);
            _s.Run(2.5f);
            _s.Check("BT arrival", "before the call there is no boss, and a switch neither asks to be thrown nor does anything", waits && !offered && _s.Count(GameplayEventType.SwitchThrown) == 0 && _s.S(0).Action == HoldAction.None,
                Say("waits", waits, "offered", offered, "thrown", _s.Count(GameplayEventType.SwitchThrown)));

            yield return Called(new MatchSetup { Seed = 201, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } });
            _s.KeepAll = true;
            MatchState match = _s.View.Match;
            bool noClock = match.Phase == MatchPhase.Holdout && match.HoldoutSeconds == 0f && match.PhaseTimeLeft == 0f;
            float came = _s.Until(() => _s.Count(GameplayEventType.BossArrived) > 0, Set.arrivalDelaySeconds + 4f), walks = _s.Until(() => He.Act == BossAct.Roaming, Set.arrivalSeconds + 3f);
            GameplayEvent arrived = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.BossArrived);
            _s.Check("BT arrival", "he drives in four seconds after the call at the edge of the yard and goes for the team three seconds later; the stand has no clock",
                noClock && Close(came, Set.arrivalDelaySeconds, 0.1f) && Close(walks, Set.arrivalSeconds, 0.1f) && RogueStage.Flat(arrived.Position, _s.Sim.Level.BossSpawn) < 1.5f && He.Stage == 1 && He.SpeakerHealth == Set.speakerHealth[0],
                Say("clock", match.HoldoutSeconds, "came", came, "walks", walks, "at", arrived.Position, "speaker", He.SpeakerHealth));

            uint start = arrived.Tick;
            float firstAt = Set.arrivalSeconds + Set.firstChorusSeconds, every = Set.chorusInterval[0];
            _s.Run(firstAt + 2f * every + 15f);
            GameplayEvent[] choruses = _s.Log.Where(e => e.Type == GameplayEventType.BossChorus).ToArray();
            float[] at = choruses.Select(e => (e.Tick - start) * Tick).ToArray();
            int Spawned(float from, float to) => _s.Count(GameplayEventType.ZombieSpawned, e => e.TargetId != He.Slot && (e.Tick - start) * Tick >= from && (e.Tick - start) * Tick < to && e.Tick >= start);
            int early = Spawned(0f, firstAt - 0.1f), first = Spawned(firstAt, firstAt + every - 0.1f), second = Spawned(firstAt + every, firstAt + 2f * every - 0.1f), some = Choir(1);
            _s.Check("BT chorus", "his choir comes 12 s after his entrance and then every 40 s, the smallest one while nobody makes a sound, and nobody else comes during the fight",
                at.Length == 3 && Close(at[0], firstAt, 0.1f) && Close(at[1], firstAt + every, 0.1f) && Close(at[2], firstAt + 2f * every, 0.1f) && choruses.All(c => c.Amount == some) && early == 0 && first == some && second == some,
                Say("at", string.Join(",", at.Select(t => t.ToString("0.0"))), "sizes", string.Join(",", choruses.Select(c => c.Amount)), "wanted", some, "spawned before/after 1/after 2", early, first, second));
        }

        /// <summary>He calls as many as he thinks he needs: by those he has heard and who are on their feet.</summary>
        private IEnumerator WhomHeCounts()
        {
            yield return Called(new MatchSetup { Seed = 218, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } }, 0, 1, 2, 3, 4, 5);
            _s.Until(() => He.Act == BossAct.Arriving, Set.arrivalDelaySeconds + 4f);
            var seen = new List<string>();
            bool right = true;
            foreach ((int shout, int down) in new[] { (0, 0), (3, 0), (4, 0), (5, 0), (6, 0), (6, 2) })
            {
                // Between two choirs is more time than he remembers anybody: the ones before are forgotten.
                int before = _s.Count(GameplayEventType.BossChorus);
                _s.Until(() => He.ChorusLeft < 8f, 60f);
                for (int id = 0; id < shout; id++) _s.Orders[id].Voice = 255;
                _s.Run(1f);
                for (int id = 0; id < 6; id++) _s.Orders[id].Voice = 0;
                for (int id = 0; id < down; id++)
                {
                    _s.S(id).Life = LifeState.Downed;
                    _s.S(id).BleedoutLeft = 60f;
                }
                _s.Until(() => _s.Count(GameplayEventType.BossChorus) > before, 12f);
                int came = _s.Log.Last(e => e.Type == GameplayEventType.BossChorus).Amount, wanted = Choir(shout - down);
                right &= _s.Count(GameplayEventType.BossChorus) == before + 1 && came == wanted;
                seen.Add(Say(shout, "heard", down, "of them down:", came, "wanted", wanted));
                for (int id = 0; id < down; id++) _s.S(id).Life = LifeState.Healthy;
            }
            _s.Check("BT chorus", "he calls more the more survivors he has heard, all of it for six; whoever kept quiet or lies on the ground does not count", right, string.Join("; ", seen));
        }

        /// <summary>At the end of a run the team brings the cards of three stages with it, so his choir is larger there, and only there.</summary>
        private IEnumerator EndOfTheRoad()
        {
            var seen = new List<string>();
            var sizes = new List<int>();
            bool right = true;
            foreach (bool run in new[] { false, true })
            {
                yield return Called(run ? StageOf(18, 3, 0, true) : new MatchSetup { Seed = 230, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } }, 0, 1, 2, 3, 4, 5);
                bool last = run ? Road.StageCount == 4 && Road.Stage == 3 : Road.StageCount == 0;
                bool comes = _s.Until(() => He.Act == BossAct.Roaming, Set.arrivalDelaySeconds + Set.arrivalSeconds + 4f) >= 0f;
                for (int id = 0; id < 6; id++) _s.Orders[id].Voice = 255;
                _s.Until(() => _s.Count(GameplayEventType.BossChorus) > 0, Set.firstChorusSeconds + 3f);
                GameplayEvent first = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.BossChorus);
                right &= last && comes && first.Amount == Choir(6);
                sizes.Add(first.Amount);
                seen.Add(Say(run ? "stage " + (Road.Stage + 1) + " of " + Road.StageCount : "a single match", "he comes", comes, "his first choir", first.Amount, "wanted", Choir(6)));
            }
            _s.Check("BT chorus", "at the end of a run his choir is larger than in a single match by the number that was agreed", right && (sizes[1] > sizes[0]) == Set.runChorusScale > 1.02f, string.Join("; ", seen));
        }

        /// <summary>
        /// The player and the bots are out of ammunition. A box is the player's while he looks at it from nearby, and before the boss
        /// comes as long as he is short (AC-13). In the fight it is his for some seconds, then another one may have it.
        /// </summary>
        private IEnumerator WhoseBox()
        {
            var seen = new List<string>();
            float first = -2f;
            bool his = true;
            foreach (string what in new[] { "no boss, his back to it", "the boss, he looks at it", "the boss, his back to it" })
            {
                bool boss = what[0] == 't', looks = what.EndsWith("looks at it");
                MatchSetup setup = new MatchSetup { Seed = 231, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } };
                yield return AtTheRadio(setup);
                for (int id = 1; id < 6; id++) _s.Put(id, Ground(_s.S(0).Position + Quaternion.Euler(0f, id * 60f, 0f) * Vector3.forward * 2.5f));
                if (boss) CallHim();
                for (int id = 1; id < 6; id++) _s.SetBrain(id, null);
                if (boss && _s.Until(() => He.Act == BossAct.Roaming, 12f) < 0f) throw new InvalidOperationException("He does not come: " + He.Act);
                _s.Run(2f);
                // Near one of them who has nothing else to do.
                int helper = boss ? Enumerable.Range(1, 5).Where(id => _s.Sim.Bots.Boss.DutyOf(id) == BossDuty.Gunner).DefaultIfEmpty(-1).First() : 1;
                if (helper < 0) throw new InvalidOperationException("Nobody has only to shoot.");
                Vector3 at = _s.S(helper).Position;
                if (!_s.Spot(at, 5f, 7f, out Vector3 player)) throw new InvalidOperationException("No place near " + at);
                Vector3 box = Ground(Vector3.MoveTowards(player, at, 2.2f));
                _s.Put(0, player);
                _s.Aim(0, box + Vector3.up * 0.1f);
                if (!looks) { _s.Orders[0].Yaw += 180f; _s.Orders[0].Pitch = 0f; }
                for (int id = 0; id < 6; id++) _s.S(id).Primary.Reserve = 5;
                // What was put into the level does not count.
                for (int i = 0; i < _s.Sim.PickupCount; i++) if (_s.Sim.Pickup(i).Available) _s.Sim.Context.Pickups[i].Available = false;
                _s.Ticks(2);
                _s.Log.Clear();
                _s.Sim.Context.Cards.DropAmmo(box);
                bool there = Enumerable.Range(0, _s.Sim.PickupCount).Any(i => _s.Sim.Pickup(i).Available);
                float taken = _s.Until(() => _s.Count(GameplayEventType.PickupTaken) > 0, 25f);
                if (boss && !looks) first = taken; else his &= taken < 0f;
                his &= there;
                seen.Add(Say(what + ":", taken < 0f ? "nobody takes it in 25 s" : "taken after " + taken.ToString("0.0") + " s by " + _s.Log.First(e => e.Type == GameplayEventType.PickupTaken).ActorId, there ? "" : "(there was no box)"));
            }
            float delay = _s.Sim.Config.Bot.botBossPickupDelay;
            _s.Check("AC-13", "a box near a player who is short of ammunition is left to him: always before the boss comes, in the fight while he looks at it", his, string.Join("; ", seen));
            _s.Check("BT ammo", "in the fight a box he turns his back on is his for six seconds and then goes to somebody who needs it", first >= delay - 0.05f && first < delay + 12f, Say("taken after", first));

            // A medkit that has been lying in the yard, and a player without one.
            yield return AtTheRadio(new MatchSetup { Seed = 232, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } });
            PickupState medkit = Enumerable.Range(0, _s.Sim.PickupCount).Select(i => _s.Sim.Pickup(i)).Where(p => p.Kind == PickupKind.Medkit && p.Available).OrderBy(p => RogueStage.Flat(p.Position, _s.Sim.Level.RadioPosition)).First();
            CallHim();
            if (!_s.Spot(Ground(medkit.Position), 3f, 6f, out Vector3 near)) throw new InvalidOperationException("No place near the medkit at " + medkit.Position);
            _s.Put(0, near);
            _s.LookAwayFrom(0, medkit.Position);
            for (int id = 1; id < 6; id++) { _s.Put(id, Ground(near + Quaternion.Euler(0f, id * 60f, 0f) * Vector3.forward * 2.5f)); _s.SetBrain(id, null); }
            for (int id = 0; id < 6; id++) _s.S(id).Medkits = 0;
            _s.S(0).Health = 40;
            float quiet = _s.Until(() => He.Act == BossAct.Roaming, 12f);
            bool before = _s.Sim.Pickup(medkit.Id).Available;
            for (int i = 0; i < 25 * 60 && _s.Sim.Pickup(medkit.Id).Available; i++) _s.Ticks(1);
            GameplayEvent grab = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.PickupTaken && e.TargetId == medkit.Id);
            _s.Check("AC-13", "a medkit near a hurt player who has none is left to him in the fight as well", _s.Sim.Pickup(medkit.Id).Available,
                Say("medkit", medkit.Id, "at", medkit.Position, "the player", near, "when he came", quiet, "it was", before ? "there" : "gone", _s.Sim.Pickup(medkit.Id).Available ? "" : "taken by " + grab.ActorId + " at " + (SimTime.ToSeconds(grab.Tick) - SimTime.ToSeconds(_s.Log.First(e => e.Type == GameplayEventType.RescueCalled).Tick)).ToString("0.0") + " s after the call"));
        }

        /// <summary>However hard the way was, nobody meets him with an empty rifle; and each speaker leaves some ammunition behind.</summary>
        private IEnumerator Ammunition()
        {
            yield return AtTheRadio(Setup(219));
            int[] most = Enumerable.Range(0, 6).Select(id => _s.Sim.Config.Weapons[(int)_s.S(id).Primary.Id].reserveMax).ToArray();
            int[] had = { 0, Mathf.CeilToInt(most[1] * Set.callAmmoShare) - 5, most[2], 0, 0, 0 };
            for (int id = 0; id < 6; id++) _s.S(id).Primary.Reserve = had[id];
            int pistol = _s.S(0).Pistol.Reserve;
            _s.Kill(3);
            _s.Down(4);
            CallHim();
            _s.Ticks(2);
            int[] now = Enumerable.Range(0, 6).Select(id => _s.S(id).Primary.Reserve).ToArray();
            bool all = Enumerable.Range(0, 6).All(id => now[id] == (id == 3 ? 0 : Mathf.Max(had[id], Mathf.CeilToInt(most[id] * Set.callAmmoShare))));
            _s.Check("BT ammo", "with the call everybody who lives has at least seven tenths of the bullets he can carry; nobody loses any, the pistol stays as it is", all && _s.S(0).Pistol.Reserve == pistol,
                Say("before", string.Join("/", had), "after", string.Join("/", now), "most", string.Join("/", most), "survivor 3 is dead, 4 on the ground"));

            yield return Fight(220);
            int Halves() => Enumerable.Range(0, _s.Sim.PickupCount).Count(i => _s.Sim.Pickup(i).Kind == PickupKind.AmmoHalf && _s.Sim.Pickup(i).Available);
            int none = Halves();
            BreakSpeaker();
            int[] fell = Enumerable.Range(0, _s.Sim.PickupCount).Where(i => _s.Sim.Pickup(i).Kind == PickupKind.AmmoHalf && _s.Sim.Pickup(i).Available).ToArray();
            bool near = fell.All(i => RogueStage.Flat(_s.Sim.Pickup(i).Position, HisBody.Position) < 4.5f && _s.Sim.Context.Nav.TrySample(_s.Sim.Pickup(i).Position, 0.3f, out _));
            var taken = new List<string>();
            bool good = true;
            Vector3 stands = HisBody.Position;
            foreach (int item in fell)
            {
                if (!_s.Beside(_s.Sim.Pickup(item).Position, 0.3f, 1.4f, out Vector3 feet)) { good = false; taken.Add("no place beside " + _s.Sim.Pickup(item).Position); continue; }
                PutHim(Away, 0f);
                _s.Put(0, feet);
                _s.LookAt(0, _s.Sim.Pickup(item).Position);
                _s.Aim(0, _s.Sim.Pickup(item).Position + Vector3.up * 0.2f);
                _s.S(0).Primary.Reserve = 0;
                _s.Release(0);
                PutHim(Away, 0f);
                bool offered = InteractionQuery.FindFocus(_s.View, 0, out InteractKind kind, out int target);
                _s.Order(0, CommandButtons.Interact, kind, target);
                _s.Until(() => { PutHim(Away, 0f); return !_s.Sim.Pickup(item).Available; }, 4f);
                _s.Order(0, CommandButtons.None);
                int got = _s.S(0).Primary.Reserve;
                good &= offered && target == item && got > 0;
                taken.Add(Say("item", item, "focus", kind, target, "gave", got));
            }
            _s.Check("BT ammo", "a broken speaker leaves two half boxes of ammunition on the floor beside him, and they can be picked up", none == 0 && fell.Length == Set.speakerAmmoDrops && near && good,
                Say("fell", fell.Length, "he stood at", stands, "they lie at", string.Join(" ", fell.Select(i => _s.Sim.Pickup(i).Position)), string.Join("; ", taken)));

            // More than there are places for: the oldest ones move, nothing breaks.
            BreakSpeaker();
            BreakSpeaker();
            _s.Check("BT ammo", "after all three speakers there are never more than the four places there are", Halves() <= 4 && !Boss.IsAlive, Say("on the floor", Halves()));
        }

        /// <summary>The whole ring that has power to give first.</summary>
        private int NextRing() => Enumerable.Range(0, 3).Where(i => Light(i) != CircleMode.Burnt)
            .OrderBy(i => Light(i) == CircleMode.Ready ? 0f : _s.Sim.Boss.Circle(i).Left + (Light(i) == CircleMode.Powered ? UsedRests : 0f)).First();

        /// <summary>Shorted as often as it takes, the open speaker breaks. Returns how often that was.</summary>
        private int BreakSpeaker()
        {
            int stage = He.Stage, goes = 0;
            for (; goes < 8 && He.Stage == stage && Boss.IsAlive; goes++)
            {
                Short(NextRing());
                Bullets(Plenty);
                _s.Ticks(1);
            }
            return goes;
        }

        // What he hears ---------------------------------------------------------------------------------------------------

        private IEnumerator BossEars()
        {
            // 18 m to the left and to the right of him.
            Vector3 middle = new Vector3(36f, 0f, 136f), left = new Vector3(18f, 0f, 136f), right = new Vector3(54f, 0f, 136f);
            yield return Fight(202, 0, 1, 2);
            float Toward(int id, float most) => Pinned(middle, 0f, () => He.LouderId == id, most);
            void Silence(float seconds)
            {
                for (int id = 0; id < 6; id++) _s.Orders[id] = new SurvivorCommand();
                Pinned(middle, 0f, () => false, seconds);
            }
            void Around(Vector3 a, Vector3 b, Vector3 c)
            {
                _s.Put(0, Ground(a));
                _s.Put(1, Ground(b));
                _s.Put(2, Ground(c));
                for (int id = 0; id < 3; id++) _s.Arm(id, WeaponId.Rifle);
            }

            Around(left, right, new Vector3(36f, 0f, 150f));
            Silence(7f);
            int nearest = He.LouderId;
            _s.Check("BT ears", "nobody makes a sound for six seconds: he goes for the nearest", nearest == Enumerable.Range(0, 3).OrderBy(id => RogueStage.Flat(_s.S(id).Position, HisBody.Position)).First(), Say("nearest", nearest));

            // One shoots all the time, the other whistles once: at the same distance the whistle is louder.
            _s.Orders[1].Yaw = 90f;
            _s.Orders[1].Buttons = CommandButtons.Fire;
            float heardShots = Toward(1, 2f);
            _s.Order(0, CommandButtons.Whistle);
            float called = Toward(0, 1f);
            _s.Order(0, CommandButtons.None);
            float forgets = Pinned(middle, 0f, () => He.LouderId != 0, 8f);
            int then = He.LouderId;
            _s.Check("BT ears", "a whistle beats a rifle at the same distance, for about three and a half seconds", heardShots >= 0f && called >= 0f && called < 0.2f && Close(forgets, 3.5f, 0.3f) && then == 1,
                Say("shots after", heardShots, "whistle after", called, "forgets it after", forgets, "then", then));
            Silence(1f);

            // Whistling every three seconds keeps him.
            bool kept = true;
            _s.Orders[1].Yaw = 90f;
            _s.Orders[1].Buttons = CommandButtons.Fire;
            _s.Arm(1, WeaponId.Rifle);
            for (int i = 0; i < 4; i++)
            {
                _s.Order(0, CommandButtons.Whistle);
                Toward(0, 1f);
                int blown = Whistles(0);
                _s.Order(0, CommandButtons.None);
                Pinned(middle, 0f, () => { kept &= He.LouderId == 0; return false; }, 0.5f);
                _s.Order(0, CommandButtons.Whistle);
                Pinned(middle, 0f, () => { kept &= He.LouderId == 0; return Whistles(0) > blown; }, 3f);
                _s.Order(0, CommandButtons.None);
                Pinned(middle, 0f, () => false, 0.1f);
            }
            _s.Check("BT ears", "one who whistles as often as he can keeps him although somebody shoots", kept);

            // Somebody else has to be louder by a fifth.
            Silence(5f);
            _s.Orders[0].Voice = 255;
            Toward(0, 2f);
            Around(left, new Vector3(52f, 0f, 136f), new Vector3(36f, 0f, 150f));
            _s.Orders[1].Voice = 255;
            float slightly = Toward(1, 2f);
            Around(left, new Vector3(48f, 0f, 136f), new Vector3(36f, 0f, 150f));
            float clearly = Toward(1, 2f);
            _s.Check("BT ears", "two who shout: he stays with the first when the second is an eighth louder, and leaves him when he is half louder", slightly < 0f && clearly >= 0f && clearly < 0.6f, Say("12 % louder", slightly, "50 % louder", clearly));

            // Nobody on the ground draws him, however loud.
            _s.Down(1);
            float leaves = Pinned(middle, 0f, () => He.LouderId != 1, 1f);
            bool back = false;
            Pinned(middle, 0f, () => { back |= He.LouderId == 1; return false; }, 3f);
            _s.Check("BT ears", "whoever goes down is left alone at once, even if he goes on shouting", leaves >= 0f && leaves < 0.1f && !back && He.LouderId == 0, Say("left after", leaves, "came back", back));

            // He is blind: somebody who stands still four times nearer means nothing to him while others make noise.
            _s.S(1).Life = LifeState.Healthy;
            _s.S(1).Health = 100;
            Silence(1f);
            Around(left, right, new Vector3(36f, 0f, 144f));
            _s.Orders[0].Voice = 255;
            int noticed = 0;
            Pinned(middle, 0f, () => { if (He.LouderId == 2) noticed++; return false; }, 8f);
            _s.Check("BT ears", "he is blind: somebody silent eight metres in front of him is not followed while another one shouts 18 m away", noticed == 0 && He.LouderId == 0, Say("ticks after the silent one", noticed));
        }

        // Rings and switches ----------------------------------------------------------------------------------------------

        /// <summary>Survivor 0 at the switch of a ring, nothing pressed.</summary>
        private void AtSwitch(int ring, int id = 0)
        {
            if (!_s.Beside(Ring(ring).SwitchPosition, 0.4f, 1.6f, out Vector3 feet)) throw new InvalidOperationException("No place at switch " + ring);
            _s.Put(id, feet);
            _s.LookAt(id, new Vector3(Ring(ring).SwitchPosition.x, 0f, Ring(ring).SwitchPosition.z));
            _s.Orders[id].Buttons = CommandButtons.None;
        }

        /// <param name="then">Where he is in the last moment before the power comes; from the middle of a ring his wave reaches its switch.</param>
        private float Throw(int ring, Vector3 himAt, int id = 0, float most = 4f, Vector3? then = null)
        {
            int before = _s.Count(GameplayEventType.SwitchThrown);
            _s.Order(id, CommandButtons.Interact, InteractKind.ThrowSwitch, ring);
            float seconds = _s.Until(() =>
            {
                if (_s.Count(GameplayEventType.SwitchThrown) > before) return true;
                PutHim(then.HasValue && _s.S(id).ActionProgress > 0.9f ? then.Value : himAt, 0f);
                return false;
            }, most);
            _s.Order(id, CommandButtons.None);
            return seconds;
        }

        private static readonly Vector3 Away = new Vector3(36f, 0f, 148f);

        private IEnumerator Rings()
        {
            Vector3 away = new Vector3(36f, 0f, 148f);
            yield return Fight(203);
            var holds = new List<string>();
            bool all = true;
            for (int ring = 0; ring < _s.Sim.Boss.CircleCount; ring++)
            {
                AtSwitch(ring);
                Pinned(away, 0f, () => false, 0.1f);
                bool shown = InteractionQuery.FindFocus(_s.View, 0, out InteractKind kind, out int target) && kind == InteractKind.ThrowSwitch && target == ring;
                _s.Order(0, CommandButtons.Interact, InteractKind.ThrowSwitch, ring);
                Pinned(away, 0f, () => false, Set.switchHoldSeconds - 0.2f);
                _s.Order(0, CommandButtons.None);
                Pinned(away, 0f, () => false, 0.1f);
                bool nothing = _s.Count(GameplayEventType.SwitchThrown) == ring && _s.Sim.Boss.Circle(ring).Mode == CircleMode.Ready;
                float seconds = Throw(ring, away);
                CircleState[] now = Enumerable.Range(0, 3).Select(i => _s.Sim.Boss.Circle(i)).ToArray();
                bool lit = now[ring].Mode == CircleMode.Powered && Close(now[ring].Left, Set.circlePoweredSeconds, 0.1f) &&
                           Enumerable.Range(0, 3).Where(i => i != ring).All(i => now[i].Mode == CircleMode.Cooling && Close(now[i].Left, Set.circlePoweredSeconds + OthersRest, 0.1f));
                // While one has power nobody can switch on another one; the game says why.
                AtSwitch((ring + 1) % 3);
                Pinned(away, 0f, () => false, 0.1f);
                bool stillShown = InteractionQuery.FindFocus(_s.View, 0, out kind, out target) && kind == InteractKind.ThrowSwitch && target == (ring + 1) % 3;
                int no = _s.Rejections(RejectReason.WrongState, 0);
                bool refused = Throw((ring + 1) % 3, away, 0, 2.5f) < 0f && _s.Rejections(RejectReason.WrongState, 0) == no + 1;
                float dark = Pinned(away, 0f, () => Light(ring) == CircleMode.Cooling, Set.circlePoweredSeconds + 2f);
                float others = Pinned(away, 0f, () => Light((ring + 1) % 3) == CircleMode.Ready, OthersRest + 5f);
                bool together = Light((ring + 2) % 3) == CircleMode.Ready, stillRests = Light(ring) == (Set.circleRestSeconds > 0f ? CircleMode.Cooling : CircleMode.Ready);
                float ready = others + Mathf.Max(0f, Pinned(away, 0f, () => Light(ring) == CircleMode.Ready, Set.circleRestSeconds + 5f));
                all &= shown && nothing && Close(seconds, Set.switchHoldSeconds, 0.05f) && lit && stillShown && refused && dark >= 0f && Close(others, OthersRest, 0.1f) && together && stillRests && Close(ready, UsedRests, 0.1f);
                holds.Add(Say("ring", ring, "focus", shown, "a little less than that does nothing", nothing, "thrown after", seconds, "lit", lit, "another one: shown", stillShown, "refused", refused, "after the light the others are ready after", others, "together", together, "it still rests", stillRests, "and is ready after", ready));
            }
            _s.Check("BT rings", "two seconds of E give a ring power for ten seconds; twenty seconds after that the others are ready again, the used one later, and until then the switch is shown but refused", all, string.Join("\n          ", holds));
            _s.Check("BT rings", "nothing shorts him while he stands outside", _s.Count(GameplayEventType.BossShorted) == 0);

            // He is inside when the power comes, and comes to in the same ring while it still has power.
            Vector3 inside = Ring(0).Center;
            AtSwitch(0);
            _s.Log.Clear();
            Throw(0, away, 0, 4f, inside);
            float shorted = _s.Until(() => He.Act == BossAct.Shorted, 0.3f);
            Vector3 stands = HisBody.Position;
            float lasts = _s.Until(() => He.Act != BossAct.Shorted, 10f), moved = RogueStage.Flat(stands, HisBody.Position), power = _s.Sim.Boss.Circle(0).Left;
            CircleMode mode = _s.Sim.Boss.Circle(0).Mode;
            Pinned(inside, 0f, () => false, 3f);
            _s.Check("BT rings", "inside a ring that gets power he is shorted at once and stands still for eight seconds; the same power does not short him twice",
                shorted >= 0f && shorted < 0.05f && Close(lasts, Set.shortedSeconds, 0.1f) && moved < 0.05f && mode == CircleMode.Powered && power > 1.5f && _s.Count(GameplayEventType.BossShorted) == 1,
                Say("after", shorted, "for", lasts, "moved", moved, "power left", power, "shorted", _s.Count(GameplayEventType.BossShorted)));

            // He walks into one that has power, after somebody who calls from behind it.
            Pinned(away, 0f, () => Light(1) == CircleMode.Ready, 60f);
            AtSwitch(1);
            _s.Put(1, Ground(Ring(1).Center + new Vector3(7.5f, 0f, 1.5f)));
            _s.Orders[1].Voice = 0;
            _s.Log.Clear();
            Vector3 beside = Ring(1).Center + new Vector3(-7.5f, 0f, 1.5f);
            Throw(1, beside);
            _s.Order(1, CommandButtons.Whistle);
            float walked = _s.Until(() => He.Act == BossAct.Shorted, 9f);
            float rim = RogueStage.Flat(HisBody.Position, Ring(1).Center);
            _s.Check("BT rings", "he follows a whistle into a ring that has power and is shorted at its rim", walked > 0f && rim > 4.5f && rim <= 5.01f, Say("after", walked, "from the middle", rim));

            // A thief of time.
            yield return Fight(204);
            _s.Give(0, CardId.C13);
            AtSwitch(2);
            float quick = Throw(2, away);
            _s.Check("BT rings", "with the locksmith's card half a second is enough", Close(quick, _s.Sim.Config.Cards.quickHoldSeconds, 0.05f) && quick < 1f, Say(quick));
        }

        // The speakers ----------------------------------------------------------------------------------------------------

        /// <summary>One rifle bullet through the sights at a point that may move. Returns what it took from the open speaker.</summary>
        private int ShootAt(int id, Func<Vector3> point, out List<GameplayEvent> events)
        {
            for (int i = 0; i < 25; i++)
            {
                _s.Orders[id].Buttons = CommandButtons.Aim;
                _s.Aim(id, point());
                _s.Ticks(1);
            }
            int had = He.SpeakerHealth, stage = He.Stage, from = _s.Log.Count;
            _s.Aim(id, point());
            _s.Orders[id].Buttons = CommandButtons.Aim | CommandButtons.Fire;
            _s.Ticks(1);
            _s.Orders[id].Buttons = CommandButtons.Aim;
            _s.Ticks(1);
            events = _s.Log.Skip(from).ToList();
            return He.Stage == stage ? had - He.SpeakerHealth : had;
        }

        /// <summary>Bullets without the uncertainty of aiming: the ray meets the middle of the speaker whose turn it is.</summary>
        private int Bullets(int count, int amount = 34, int by = 0)
        {
            int taken = 0, first = He.Stage;
            // Not one more once it is broken: the next one is scratched by what comes after.
            for (int i = 0; i < count && Boss.IsAlive && He.Stage == first; i++)
            {
                int stage = He.Stage, had = He.SpeakerHealth;
                Vector3 back = -SurvivorGeometry.Forward(HisBody.Yaw, 0f), eye = HisSpeaker + back * 6f;
                int slot = _s.Sim.Context.Horde.RaycastNearest(eye, (HisSpeaker - eye).normalized, 20f, out HitZone zone, out _);
                if (slot != He.Slot || zone != HitZone.Part) throw new InvalidOperationException("The ray meets " + slot + " " + zone);
                _s.Sim.Damage.DamageZombie(Him, new DamageInfo { Source = DamageSource.Survivor, SourceId = by, Weapon = WeaponId.Rifle, Zone = zone, Amount = amount, Point = HisSpeaker, Direction = -back });
                taken += He.Stage == stage && Boss.IsAlive ? had - He.SpeakerHealth : had;
            }
            return taken;
        }

        /// <summary>Shorts him in a ring: he is put into it and survivor 0 throws the switch.</summary>
        private void Short(int ring)
        {
            Pinned(Away, 0f, () => Light(ring) == CircleMode.Ready, 60f);
            AtSwitch(ring);
            Throw(ring, Away, 0, 4f, Ring(ring).Center);
            if (_s.Until(() => He.Act == BossAct.Shorted, 0.3f) < 0f) throw new InvalidOperationException(Say("Ring", ring, "does not short him:", _s.Sim.Boss.Circle(ring).Mode, "he", He.Act, HisBody.Position, "hand", _s.S(0).Life, _s.S(0).Position, _s.S(0).Action, _s.S(0).ActionProgress,
                string.Join(" ", _s.Log.Skip(_s.Log.Count - 6).Select(e => e.Type + ":" + e.ActorId + ">" + e.TargetId + "/" + e.Param))));
        }

        private IEnumerator SpeakersOfHim()
        {
            yield return Fight(205);
            // With a real gun, from behind and from the side, while he stands.
            Vector3 at = new Vector3(36f, 0f, 140f);
            PutHim(at, 0f);
            _s.Put(1, Ground(36f, 131f));
            _s.Arm(1, WeaponId.Rifle);
            var hits = new List<string>();
            int Gun(string what, Func<Vector3> point, out List<GameplayEvent> events)
            {
                int lost = 0;
                PutHim(at, 0f);
                for (int i = 0; i < 25; i++)
                {
                    _s.Orders[1].Buttons = CommandButtons.Aim;
                    _s.Aim(1, point());
                    PutHim(at, 0f);
                    _s.Ticks(1);
                }
                PutHim(at, 0f);
                lost = ShootNow(1, point, out events);
                hits.Add(what + " " + lost);
                return lost;
            }
            int ShootNow(int id, Func<Vector3> point, out List<GameplayEvent> events)
            {
                int had = He.SpeakerHealth, from = _s.Log.Count;
                _s.Aim(id, point());
                _s.Orders[id].Buttons = CommandButtons.Aim | CommandButtons.Fire;
                _s.Ticks(1);
                _s.Orders[id].Buttons = CommandButtons.Aim;
                _s.Ticks(1);
                events = _s.Log.Skip(from).ToList();
                return had - He.SpeakerHealth;
            }
            int top = Gun("top speaker", () => BossSpeakers.Center(HisBody.Position, HisBody.Yaw, 0), out List<GameplayEvent> ofTop);
            int middle = Gun("second", () => BossSpeakers.Center(HisBody.Position, HisBody.Yaw, 1), out List<GameplayEvent> ofMiddle);
            int low = Gun("third", () => BossSpeakers.Center(HisBody.Position, HisBody.Yaw, 2), out _);
            bool part = ofTop.Any(e => e.Type == GameplayEventType.SpecialPartHit && e.TargetId == He.Slot) && ofMiddle.Any(e => e.Type == GameplayEventType.SpecialPartHit && e.Amount == 0);
            int scratch = Mathf.FloorToInt(34 * Set.shieldedDamageScale + 0.5f);
            _s.Check("BT speakers", "a rifle hits the speaker one aims at; while he walks a bullet takes next to nothing from the top one and nothing from the others", part && top == scratch && middle == 0 && low == 0, string.Join(", ", hits) + ", wanted " + scratch);

            int health = HisBody.Health;
            DamageResult body = _s.Sim.Damage.DamageZombie(Him, new DamageInfo { Source = DamageSource.Survivor, SourceId = 0, Weapon = WeaponId.Rifle, Zone = HitZone.Head, Amount = 5000, Point = HisBody.Position + Vector3.up * 1.7f, Direction = Vector3.forward });
            _s.Shove(0, Him);
            _s.Sim.Context.Horde.ApplyShove(Him, 0, Vector3.forward, 3f, 2f, false);
            Vector3 stood = HisBody.Position;
            _s.Check("BT speakers", "shots at his body and pushes do nothing to him", HisBody.Health == health && body == DamageResult.Ignored && HisBody.Mode != ZombieMode.Stagger, Say("health", health, "->", HisBody.Health, HisBody.Mode));

            Bullets(60, 5000);
            _s.Check("BT speakers", "whatever hits it, no speaker breaks while he is not shorted", He.Stage == 1 && He.SpeakerHealth >= 1, Say("stage", He.Stage, "health", He.SpeakerHealth));

            // A fresh one for the sums.
            yield return Fight(206);
            Short(0);
            int one = Bullets(1), wantedInOneGo = InOneGo;
            float leftWhen = He.ActLeft;
            int lots = one;
            int shots = 1;
            while (He.Act == BossAct.Shorted && shots < 300)
            {
                lots += Bullets(1);
                shots++;
            }
            _s.Check("BT speakers", "shorted, a rifle bullet takes two thirds of what it takes from a zombie; after a part of the speaker in one go he comes to although time is left",
                one == PerBullet && one > 10 && lots == wantedInOneGo && He.Act == BossAct.Roaming && leftWhen > 5f && He.Stage == 1,
                Say("one bullet", one, "wanted", PerBullet, "in one go", lots, "wanted", wantedInOneGo, "bullets", shots, "stage", He.Stage));
            Bullets(1);
            _s.Log.Clear();
            int goes = 1 + BreakSpeaker(), needed = Mathf.CeilToInt(1f / Set.shortedMaxShare - 0.001f), notYet = Set.burntCircles[1];
            GameplayEvent broke = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.BossSpeakerBroken);
            _s.Check("BT speakers", "shorted again the speaker breaks: the next stage begins with a whole speaker and as many burnt rings as agreed",
                broke.Type == GameplayEventType.BossSpeakerBroken && broke.Param == 1 && goes == needed && He.Stage == 2 && He.SpeakerHealth == Set.speakerHealth[1] && He.Act != BossAct.Shorted && Enumerable.Range(0, 3).Count(i => Light(i) == CircleMode.Burnt) == notYet,
                Say("broken", broke.Param, "times shorted", goes, "wanted", needed, "stage", He.Stage, "health", He.SpeakerHealth, "act", He.Act));

            // Speed of each stage, on the open floor.
            float Speed()
            {
                PutHim(new Vector3(18f, 0f, 147f), 90f);
                _s.Put(0, Ground(54f, 147f));
                _s.Order(0, CommandButtons.Whistle);
                _s.Run(1.5f);
                _s.Order(0, CommandButtons.None);
                float most = 0f;
                for (int i = 0; i < 10; i++)
                {
                    Vector3 from = HisBody.Position;
                    _s.Ticks(12);
                    most = Mathf.Max(most, RogueStage.Flat(from, HisBody.Position) / (12f * Tick));
                }
                return most;
            }
            float secondSpeed = Speed();
            BreakSpeaker();
            int itsRing = Enumerable.Range(0, 3).OrderBy(i => RogueStage.Flat(Ring(i).Center, HisBody.Position)).First();
            int burnt = Enumerable.Range(0, 3).Count(i => Light(i) == CircleMode.Burnt), stage = He.Stage;
            GameplayEvent fire = _s.Log.LastOrDefault(e => e.Type == GameplayEventType.SwitchBurnt);
            float thirdSpeed = Speed();
            _s.Check("BT speakers", "faster with every stage, and in the third the ring he stood in has burnt",
                Close(secondSpeed, Set.speed[1], 0.12f) && Close(thirdSpeed, Set.speed[2], 0.12f) && Set.speed[0] < Set.speed[1] && Set.speed[1] < Set.speed[2] && stage == 3 && burnt == Set.burntCircles[2] && fire.TargetId == itsRing,
                Say("speeds", secondSpeed, thirdSpeed, "stage", stage, "burnt", burnt, "which", fire.TargetId, "he stood in", itsRing));
            AtSwitch(itsRing);
            Pinned(Away, 0f, () => Light(NextRing()) == CircleMode.Ready, 60f);
            bool dead = Throw(itsRing, Away) < 0f;
            _s.Check("BT speakers", "a burnt ring never works again", dead && Light(itsRing) == CircleMode.Burnt);

            // The end of him.
            for (int i = 1; i < needed; i++)
            {
                Short(NextRing());
                Bullets(Plenty);
            }
            Short(NextRing());
            _s.Zombie(Ground(24f, 138f), 0f);
            _s.Zombie(Ground(20f, 90f), 0f);
            _s.Log.Clear();
            Bullets(Plenty);
            _s.Ticks(1);
            GameplayEvent killed = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.BossKilled);
            int stunned = Enumerable.Range(0, _s.Sim.Context.Horde.Capacity).Count(i => _s.Sim.Context.Horde.Get(i).Mode == ZombieMode.Stagger), others = _s.Sim.Context.Horde.AliveCount;
            bool gone = !_s.Alive(new ZombieHandle((ushort)killed.TargetId, 0)) || _s.Count(GameplayEventType.SpecialKilled, e => e.Param == (byte)SpecialKind.Showman) == 1;
            float awake = _s.Until(() => Enumerable.Range(0, _s.Sim.Context.Horde.Capacity).All(i => _s.Sim.Context.Horde.Get(i).Mode != ZombieMode.Stagger), 9f);
            float bus = _s.Until(() => _s.View.Match.Phase == MatchPhase.Boarding, 9f) + Mathf.Max(0f, awake);
            _s.Check("BT end", "with the third speaker he dies, every zombie is stunned for five seconds and the bus is there after seven",
                killed.Type == GameplayEventType.BossKilled && gone && stunned == others && others == 2 && Close(awake, Set.deathStunSeconds, 0.2f) && Close(bus, Set.rescueDelaySeconds, 0.2f),
                Say("stunned", stunned, "of", others, "for", awake, "bus after", bus, "phase", _s.View.Match.Phase));
            for (int id = 0; id < 6; id++) _s.Put(id, Ground(_s.Sim.Level.RescueZoneCenter + Quaternion.Euler(0f, id * 60f, 0f) * Vector3.forward * 1.5f));
            _s.Until(() => _s.View.Match.Phase == MatchPhase.Ended, 40f);
            _s.Check("BT end", "everybody in the zone: the match is won", _s.View.Match.Result == MatchResult.Won && _s.View.Match.EscapedCount == 6, Say(_s.View.Match.Result, _s.View.Match.EscapedCount));
        }

        // The wave --------------------------------------------------------------------------------------------------------

        private IEnumerator WaveOfHim()
        {
            yield return Fight(207);
            Vector3 at = Ground(36f, 137f);
            Vector3 Around(float degrees, float metres) => at + Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * metres;
            // He looks at survivor 0, straight ahead; the others stand at the edges of the fan.
            void StandAt(int id, float degrees, float metres)
            {
                Vector3 feet = Around(degrees, metres);
                _s.Put(id, Ground(feet));
                _s.S(id).Health = 100;
            }
            float edge = Set.waveAngle * 0.5f, far = Set.waveRange;
            var stand = new (float angle, float metres, bool hit)[] { (0f, 5f, true), (edge - 4f, 6f, true), (4f - edge, far - 0.4f, true), (edge + 5f, 6f, false), (0f, far + 0.5f, false), (180f, 3f, false) };
            _s.Put(0, Ground(Around(0f, 12f)));
            _s.Orders[0].Voice = 255;
            Pinned(at, 0f, () => false, 1f);
            for (int id = 0; id < 6; id++) StandAt(id, stand[id].angle, stand[id].metres);
            _s.Log.Clear();
            Vector3[] before = null;
            float wound = Pinned(at, 0f, () => He.Act == BossAct.WaveWindup, 9f);
            before = Enumerable.Range(0, 6).Select(id => _s.S(id).Position).ToArray();
            float warned = Pinned(at, 0f, () => _s.Count(GameplayEventType.BossWave) > 0, 2f);
            int[] lost = Enumerable.Range(0, 6).Select(id => 100 - _s.S(id).Health).ToArray();
            float flies = Pinned(at, 0f, () => Enumerable.Range(0, 6).All(id => _s.S(id).PushLeft <= SimTime.Epsilon), 2f);
            float[] flew = Enumerable.Range(0, 6).Select(id => RogueStage.Flat(_s.S(id).Position, before[id])).ToArray();
            bool right = Enumerable.Range(0, 6).All(id => lost[id] == (stand[id].hit ? Set.waveDamage : 0) && (stand[id].hit ? Close(flew[id], Set.wavePushDistance, 0.35f) || Blocked(before[id], at) : flew[id] < 0.05f));
            string aimed = Say("louder", He.LouderId, "aims", He.WaveDirection, "at", at, string.Join(" ", before.Select(b => b.ToString())));
            _s.Check("BT wave", "0.7 s of warning, then everybody within 8 m in a fan of 90 degrees loses 20 and flies 4 m; nobody at 50 degrees, at 8.5 m or behind him",
                wound >= 0f && Close(warned, Set.waveWarningSeconds, 0.05f) && right && Close(flies, Set.wavePushSeconds, 0.1f), Say("warning", warned, "lost", string.Join(",", lost), "flew", string.Join(",", flew.Select(f => f.ToString("0.0"))), "in", flies, aimed));

            // The next one.
            for (int id = 1; id < 6; id++) _s.Put(id, _s.Sim.Level.SurvivorSpawns[id].Position);
            _s.Log.Clear();
            var starts = new List<uint>();
            StandAt(0, 0f, 5f);
            Pinned(at, 0f, () => { Set0(); return _s.Count(GameplayEventType.BossWaveWindup) >= 3; }, 30f);
            void Set0()
            {
                if (_s.S(0).PushLeft <= SimTime.Epsilon && RogueStage.Flat(_s.S(0).Position, Around(0f, 5f)) > 0.5f) _s.Put(0, Ground(Around(0f, 5f)));
                _s.S(0).Health = 100;
            }
            starts = _s.Log.Where(e => e.Type == GameplayEventType.BossWaveWindup).Select(e => e.Tick).ToList();
            float gap = starts.Count >= 3 ? (starts[2] - starts[1]) * Tick : -1f;
            _s.Check("BT wave", "in the first stage one every seven seconds, and the wind-up comes on top", Close(gap, Set.waveInterval[0] + Set.waveWarningSeconds, 0.1f), Say("from one to the next", gap));

            // A wall stops it, a ring with power too.
            yield return Fight(208);
            Vector3 center = Ring(0).Center;
            AtSwitch(0);
            Vector3 himAt = Ground(center + new Vector3(8.2f, 0f, 0f));
            _s.Put(1, Ground(center + new Vector3(3.5f, 0f, 0f)));
            _s.Put(2, Ground(center + new Vector3(8.2f, 0f, -5f)));
            _s.S(1).Health = _s.S(2).Health = 100;
            _s.Orders[1].Voice = 255;
            float thrown = Throw(0, Away, 0, 4f, himAt);
            _s.Put(1, Ground(center + new Vector3(3.5f, 0f, 0f)));
            _s.S(1).Health = 100;
            _s.Log.Clear();
            int waves = 0, inside = 0;
            Pinned(himAt, -90f, () =>
            {
                waves = _s.Count(GameplayEventType.BossWave);
                inside = _s.Count(GameplayEventType.SurvivorDamaged, e => e.TargetId == 1);
                return _s.Sim.Boss.Circle(0).Mode != CircleMode.Powered;
            }, 11f);
            int protectedHealth = _s.S(1).Health;
            Pinned(himAt, -90f, () => _s.Count(GameplayEventType.SurvivorDamaged, e => e.TargetId == 1) > 0, 9f);
            _s.Check("BT-05", "a ring with power keeps the wave off whoever stands in it, and without power it does not", thrown > 0f && waves >= 1 && inside == 0 && protectedHealth == 100 && _s.S(1).Health == 100 - Set.waveDamage, Say("waves", waves, "hits inside", inside, "after the power", _s.S(1).Health));

            // It breaks off what one is holding E for, and it hurts more without shoes.
            _s.Calm();
            _s.Put(0, Ground(Around(0f, 5f)));
            _s.S(0).Health = 40;
            _s.Orders[0].Voice = 255;
            _s.Log.Clear();
            Pinned(at, 0f, () => He.Act == BossAct.WaveWindup && He.ActLeft < 0.5f, 9f);
            _s.Order(0, CommandButtons.UseMedkit);
            Pinned(at, 0f, () => _s.Count(GameplayEventType.BossWave) > 0, 2f);
            bool broken = _s.Count(GameplayEventType.HealStarted) >= 1 && _s.Count(GameplayEventType.HealCancelled) == 1 && _s.S(0).Medkits == _s.Sim.Config.Survivor.startMedkits;
            _s.Order(0, CommandButtons.None);
            int hurt = 40 - _s.S(0).Health;
            _s.Give(0, CardId.C04);
            Pinned(at, 0f, () => { if (_s.S(0).PushLeft <= SimTime.Epsilon && He.Act != BossAct.WaveWindup) { _s.Put(0, Ground(Around(0f, 5f))); _s.S(0).Health = 100; } return _s.Count(GameplayEventType.BossWave) > 1; }, 12f);
            _s.Check("BT wave", "it breaks off a medkit, and takes half as much again from somebody with C04", broken && hurt == Set.waveDamage && 100 - _s.S(0).Health == Mathf.RoundToInt(Set.waveDamage * Set.waveBarefootScale), Say("broken off", broken, "without the card", hurt, "with it", 100 - _s.S(0).Health));

            // Two in a row in the last stage.
            _s.Calm();
            StageThree();
            _s.Put(0, Ground(Around(0f, 5f)));
            _s.Orders[0].Voice = 255;
            _s.Log.Clear();
            Pinned(at, 0f, () => { Set0(); return _s.Count(GameplayEventType.BossWave) >= 4; }, 25f);
            uint[] blows = _s.Log.Where(e => e.Type == GameplayEventType.BossWave).Select(e => e.Tick).ToArray();
            float second = blows.Length >= 2 ? (blows[1] - blows[0]) * Tick : -1f, pause = blows.Length >= 3 ? (blows[2] - blows[0]) * Tick : -1f;
            _s.Check("BT wave", "in the last stage two in a row, 0.6 s apart, and the next pair six seconds later", Set.waveCount[2] == 2 && Close(second, Set.waveGapSeconds, 0.05f) && Close(pause, Set.waveInterval[2] + Set.waveWarningSeconds + Set.waveGapSeconds, 0.1f), Say("second after", second, "next pair after", pause));
        }

        /// <summary>The way of a throw may end early at something.</summary>
        private bool Blocked(Vector3 from, Vector3 him)
        {
            Vector3 way = (from - him).normalized;
            for (float far = 0.25f; far <= 4f; far += 0.25f)
                if (!_s.Sim.Context.Nav.TrySample(from + way * far, 0.6f, out Vector3 on) || RogueStage.Flat(on, from + way * far) > 0.1f) return true;
            return false;
        }

        private void StageThree()
        {
            while (He.Stage < 3 && BreakSpeaker() < 8) { }
            if (He.Stage != 3) throw new InvalidOperationException("Stage " + He.Stage);
        }

        /// <summary>BT-05: nobody ends off the floor, behind a wall or on the other side of a closed gate.</summary>
        private IEnumerator ThrownAbout()
        {
            yield return _s.Begin(Setup(209), 0, 1, 2, 3, 4, 5);
            _s.Calm();
            _s.OpenGate(0);
            int pushes = 0, flew = 0, off = 0, behind = 0, stuck = 0, wall = 0;
            var bad = new List<string>();
            var dice = new System.Random(7);
            LevelData level = _s.Sim.Level;
            var places = new List<Vector3>();
            foreach (ZombieSpawnPoint p in level.ZombieSpawns) places.Add(p.Position);
            foreach (RouteNode n in level.Route) places.Add(n.Position);
            foreach (CircleDef c in level.Circles) places.Add(c.Center);
            foreach (SpawnPose p in level.HoldoutPoints) places.Add(p.Position);
            PushSystem push = Boss.Push;
            // The gate to the yard stays shut: a throw must not go through it.
            while (pushes < 10002)
            {
                var from = new Vector3[6];
                var way = new Vector3[6];
                for (int id = 0; id < 6; id++)
                {
                    Vector3 home = places[dice.Next(places.Count)];
                    Vector3 wanted = home + new Vector3((float)dice.NextDouble() * 12f - 6f, 0f, (float)dice.NextDouble() * 12f - 6f);
                    if (!_s.Sim.Context.Nav.TrySample(wanted, 3f, out Vector3 feet)) { id--; continue; }
                    _s.Put(id, feet);
                    from[id] = feet;
                    way[id] = Quaternion.Euler(0f, (float)dice.NextDouble() * 360f, 0f) * Vector3.forward;
                }
                _s.Ticks(1);
                for (int id = 0; id < 6; id++)
                {
                    from[id] = _s.S(id).Position;
                    pushes++;
                    if (push.Apply(id, way[id] * 10f, 0.4f)) flew++;
                }
                _s.Ticks(27);
                for (int id = 0; id < 6; id++)
                {
                    Vector3 now = _s.S(id).Position;
                    float far = RogueStage.Flat(now, from[id]);
                    bool on = _s.Sim.Context.Nav.TrySample(now, 0.5f, out Vector3 ground) && RogueStage.Flat(now, ground) <= 0.35f;
                    bool through = far > 0.3f && !_s.Sim.Context.World.HasLineOfSight(from[id] + Vector3.up * 1.2f, now + Vector3.up * 1.2f);
                    if (!on) off++;
                    if (through) wall++;
                    if (far > 4.4f) behind++;
                    if (_s.S(id).PushLeft > SimTime.Epsilon) stuck++;
                    if ((!on || through || far > 4.4f || _s.S(id).PushLeft > SimTime.Epsilon) && bad.Count < 8) bad.Add(Say(from[id], "->", now, "way", way[id], "far", far, on ? "" : "off the floor " + (ground - now), through ? "through something" : ""));
                }
            }
            _s.Check("BT-05", "10,000 throws in every corner of the level: nobody ends off the floor, further than he can fly or behind a wall", off == 0 && behind == 0 && wall == 0 && stuck == 0 && flew > 6000,
                Say("pushes", pushes, "flew", flew, "off the floor", off, "through something", wall, "too far", behind, "still flying", stuck) + (bad.Count > 0 ? "\n          " + string.Join("\n          ", bad) : ""));
        }

        // Long and strange fights -----------------------------------------------------------------------------------------

        private IEnumerator LongFight()
        {
            yield return Called(new MatchSetup { Seed = 210, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } });
            _s.Until(() => He.Act == BossAct.Roaming, 12f);
            uint start = _s.Sim.Match.Tick;
            _s.Put(0, Ground(36f, 137f));
            float hint = _s.Until(() => He.HintCircle >= 0, Set.hintAfterSeconds + 15f);
            int pointed = He.HintCircle;
            int nearest = Enumerable.Range(0, 3).OrderBy(i => RogueStage.Flat(Ring(i).Center, HisBody.Position)).First();
            _s.Check("BT hint", "after 45 s without a ring the nearest one is pointed out", Close(hint + Set.arrivalSeconds, Set.hintAfterSeconds, 0.6f) && pointed == nearest, Say("after his entrance and", hint, "ring", pointed, "nearest", nearest));
            _s.Run(400f);
            var amounts = _s.Log.Where(e => e.Type == GameplayEventType.BossChorus).Select(e => (at: ((float)e.Tick - start) * Tick, e.Amount)).ToArray();
            float More(float at) => at + Set.arrivalSeconds < Set.overtimeSeconds - 0.1f ? 1f : 1f + Set.overtimeSizeStep * (1 + Mathf.FloorToInt((at + Set.arrivalSeconds - Set.overtimeSeconds) / Set.overtimeStepSeconds));
            // One that falls right on the edge of a step may belong to either.
            bool grows = amounts.All(a => a.Amount == Choir(1, 1, More(a.at - 0.05f)) || a.Amount == Choir(1, 1, More(a.at + 0.05f))) && amounts.Last().Amount > amounts.First().Amount;
            _s.Check("BT overtime", "there is no clock that loses the match, but from 240 s on his choir grows by a quarter every 30 s", grows && _s.View.Match.Phase == MatchPhase.Holdout && amounts.Length > 8, string.Join(" ", amounts.Select(a => a.at.ToString("0") + "s:" + a.Amount)));
        }

        /// <summary>
        /// He can be led to any place a survivor can reach, and gets there in time. A boss who hangs somewhere, or a place where
        /// he can never be shorted, would leave a match without an end.
        /// </summary>
        private IEnumerator Lured()
        {
            yield return Called(new MatchSetup { Seed = 211, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } });
            _s.Until(() => He.Act == BossAct.Roaming, 12f);
            var dice = new System.Random(3);
            LevelData level = _s.Sim.Level;
            var corners = new Vector3[64];
            int trips = 0, late = 0;
            float longest = 0f, slowest = 0f;
            string where = "";
            var bad = new List<string>();
            var places = level.HoldoutPoints.Select(p => p.Position).Concat(level.Circles.Select(c => c.Center)).Concat(level.Circles.Select(c => c.SwitchPosition)).Concat(level.ZombieSpawns.Select(p => p.Position))
                .Concat(level.Route.Select(n => n.Position)).Concat(level.Pickups.Where(p => p.Kind != PickupKind.AmmoHalf).Select(p => p.Position)).ToArray();
            for (int i = 0; i < 60; i++)
            {
                Vector3 wanted = places[dice.Next(places.Length)];
                Vector3 feet = Ground(wanted);
                if (!_s.Sim.Context.Nav.TryPath(HisBody.Position, feet, corners, out int count, out bool complete) || !complete) continue;
                float length = 0f;
                for (int c = 1; c < count; c++) length += Vector3.Distance(corners[c - 1], corners[c]);
                trips++;
                _s.Put(0, feet);
                _s.Orders[0].Voice = 255;
                float still = 0f;
                Vector3 last = HisBody.Position;
                float time = _s.Until(() =>
                {
                    bool there = RogueStage.Flat(HisBody.Position, _s.S(0).Position) <= 2.7f;
                    // The time of a wave does not count.
                    if (He.Act == BossAct.Roaming && RogueStage.Flat(HisBody.Position, last) < 0.005f && !there) still += Tick;
                    else if (He.Act == BossAct.Roaming) still = 0f;
                    if (still > longest)
                    {
                        longest = still;
                        ZombieMind mind = ((ZombieHorde)_s.Sim.Context.Horde).Mind(He.Slot);
                        where = Say("at", HisBody.Position, "on the way to", feet, "after", He.LouderId, HisBody.Mode, "speed", HisBody.Speed, "path", mind.HasPath, mind.PathIndex + "/" + mind.PathCount, "waits", mind.WaitingForPath, "ignores", mind.IgnoreLeft);
                    }
#if QA_BENCH
                    if (still > 1f && still < 1.15f) Console.WriteLine(Trace());
#endif
                    last = HisBody.Position;
                    return there;
                }, 20f + length / 2f);
                float should = length / 2.8f;
                slowest = Mathf.Max(slowest, time - should);
                if (time >= 0f && time < should * 1.25f + 6f) continue;
                late++;
                if (bad.Count < 8) bad.Add(Say("to", feet, "way", length, "took", time, "instead of", should, "he is at", HisBody.Position));
            }
            _s.Check("BT lure", "he comes to whoever shouts, wherever that is, and never hangs on the way", late == 0 && trips >= 40 && longest < 3f, Say("trips", trips, "late", late, "longest stop", longest, where, "slowest by", slowest) + (bad.Count > 0 ? "\n          " + string.Join("\n          ", bad) : ""));

            // From each of those places somebody leads him into a ring again.
            _s.Put(0, Ground(Ring(0).Center + new Vector3(-6.5f, 0f, 0f)));
            _s.Orders[0].Voice = 255;
            float home = _s.Until(() => RogueStage.Flat(HisBody.Position, Ring(0).Center) < 4.5f, 120f);
            _s.Check("BT lure", "from the far end of the level he can be led back into a ring", home >= 0f, Say("after", home));
        }

#if QA_BENCH
        private string Trace()
        {
            var horde = (ZombieHorde)_s.Sim.Context.Horde;
            ZombieMind mind = horde.Mind(He.Slot);
            const System.Reflection.BindingFlags Inside = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            object walk = typeof(ZombieHorde).GetField("_locomotion", Inside).GetValue(horde);
            var corners = (Vector3[])typeof(ZombieLocomotion).GetField("_corners", Inside).GetValue(walk);
            Vector3 position = HisBody.Position, step = _s.Sim.Context.Nav.MoveAlong(position, (mind.LaneAim - position).normalized * 0.047f);
            return Say("   ", _s.Sim.Match.Tick, position.x.ToString("0.0000"), position.z.ToString("0.0000"), "goal", mind.Goal, "aim", mind.LaneAim, "from", mind.LaneFrom, "lane left", mind.LaneLeft, "path", mind.HasPath, mind.PathIndex, mind.PathCount, "waits", mind.WaitingForPath, "force", mind.ForcePath,
                "corners", string.Join(" ", Enumerable.Range(0, mind.PathCount).Select(i => corners[He.Slot * HordeData.MaxCorners + i].x.ToString("0.00") + "/" + corners[He.Slot * HordeData.MaxCorners + i].z.ToString("0.00"))), "a step would go", step.x.ToString("0.0000"), step.z.ToString("0.0000"));
        }
#endif

        private IEnumerator TeamDown()
        {
            yield return Fight(212);
            for (int id = 0; id < 6; id++) _s.Down(id);
            _s.Ticks(2);
            _s.Check("BT end", "all six on the ground: lost, as always", _s.View.Match.Phase == MatchPhase.Ended && _s.View.Match.Result == MatchResult.Lost && _s.View.Match.Reason == LossReason.TeamDown, Say(_s.View.Match.Result, _s.View.Match.Reason));

            // The bus is on its way while the last one falls.
            yield return Fight(213);
            StageThree();
            BreakSpeaker();
            bool dead = !Boss.IsAlive && He.Act == BossAct.Dying;
            _s.Run(2f);
            for (int id = 0; id < 6; id++) _s.Down(id);
            _s.Ticks(2);
            _s.Check("BT end", "he is dead but nobody stands when the bus comes: still lost", dead && _s.View.Match.Result == MatchResult.Lost, Say("dead", dead, _s.View.Match.Result));
        }

        // Bots ------------------------------------------------------------------------------------------------------------

        private int Holder(BossDuty duty) => Enumerable.Range(0, 6).Where(id => _s.Sim.Bots.Boss.DutyOf(id) == duty).DefaultIfEmpty(-1).First();

        /// <summary>BT-04.</summary>
        private IEnumerator HandOver()
        {
            yield return Called(new MatchSetup { Seed = 214, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } });
            for (int id = 1; id < 6; id++)
            {
                _s.Put(id, Ground(_s.S(0).Position + Quaternion.Euler(0f, id * 60f, 0f) * Vector3.forward * 2.5f));
                _s.SetBrain(id, null);
            }
            // The player hides in a corner and is silent.
            _s.Put(0, Ground(18f, 150f));
            _s.Orders[0] = new SurvivorCommand { Buttons = CommandButtons.Crouch };
            float first = _s.Until(() => _s.Count(GameplayEventType.BossShorted) > 0, 90f);
            int bait = Holder(BossDuty.Bait), hand = Holder(BossDuty.Switch);
            _s.Check("BT-04", "five bots lure him into a ring and throw its switch while the player does nothing", first >= 0f && first < 45f + Set.arrivalDelaySeconds + Set.arrivalSeconds && bait > 0 && hand > 0 && bait != hand, Say("first short after", first, "bait", bait, "switch", hand));

            // The one who lures him falls.
            _s.Until(() => He.Act == BossAct.Roaming && Holder(BossDuty.Bait) >= 0, 20f);
            bait = Holder(BossDuty.Bait);
            _s.S(bait).Life = LifeState.Downed;
            _s.S(bait).BleedoutLeft = 40f;
            _s.S(bait).Health = 0;
            float replaced = _s.Until(() => Holder(BossDuty.Bait) >= 0 && Holder(BossDuty.Bait) != bait, 8f);
            int called = Whistles(Mathf.Max(0, Holder(BossDuty.Bait)));
            float calls = _s.Until(() => Holder(BossDuty.Bait) >= 0 && Whistles(Holder(BossDuty.Bait)) > called, 8f);
            _s.Check("BT-04", "he falls: within five seconds another bot calls", replaced >= 0f && replaced + calls < 5f, Say("new one after", replaced, "calls after", calls));
            _s.S(bait).Life = LifeState.Healthy;
            _s.S(bait).Health = 100;

            // The player whistles: no bot does it any more. He stands at a switch: that is his.
            _s.Put(0, Ground(Ring(0).Center + new Vector3(-6.5f, 0f, 0f)));
            _s.Orders[0] = new SurvivorCommand();
            var both = new List<uint>();
            for (int i = 0; i < 4; i++)
            {
                _s.Order(0, CommandButtons.Whistle);
                _s.Ticks(4);
                _s.Order(0, CommandButtons.None);
                _s.Run(1f);
                _s.Run(2.2f, () => { if (Holder(BossDuty.Bait) >= 0) both.Add(_s.Sim.Match.Tick); return false; });
            }
            _s.Check("BT-04", "while the player calls him no bot does", both.Count == 0, Say("ticks with a second one", both.Count));
            int free = Enumerable.Range(0, 3).First(i => _s.Sim.Boss.Circle(i).Mode != CircleMode.Burnt);
            AtSwitch(free);
            _s.Run(5f);
            int ticks = 0, wrong = 0;
            _s.Run(60f, () =>
            {
                CircleState mine = _s.Sim.Boss.Circle(free);
                if (mine.Mode != CircleMode.Ready && !(mine.Mode == CircleMode.Cooling && mine.Left < 3f)) return ticks > 360;
                ticks++;
                if (Holder(BossDuty.Switch) >= 0) wrong++;
                return ticks > 360;
            });
            _s.Check("BT-04", "while the player stands at a switch no bot is sent to one", wrong < ticks / 10, Say("ticks with one", wrong, "of", ticks, "ring", _s.Sim.Bots.Boss.Circle, "player at", free));
        }

        private void OfferTo(int id, CardId a, CardId b, CardId c)
        {
            ref HandState hand = ref _s.Sim.Context.Cards.HandOf(id);
            hand.Offer = new CardOffer { Number = hand.Offer.Number, A = a, B = b, C = c };
        }

        /// <summary>
        /// C06 forbids to whistle, and somebody has to call him. Six bots who are all offered it at the same moment leave as many
        /// who can whistle as agreed.
        /// </summary>
        private IEnumerator SomebodyMustCall()
        {
            var took = new List<string>();
            bool enough = true;
            int least = _s.Sim?.Config.Roguelite.botWhistlersLeft ?? 0;
            foreach (ulong seed in new ulong[] { 221, 222, 223, 224 })
            {
                yield return _s.Begin(Setup(seed), -1);
                least = _s.Sim.Config.Roguelite.botWhistlersLeft;
                _s.Ticks(2);
                for (int id = 0; id < 6; id++)
                {
                    OfferTo(id, CardId.C06, CardId.C02, CardId.C04);
                    _s.SetBrain(id, null);
                }
                _s.Until(() => Enumerable.Range(0, 6).All(id => _s.Hand(id).Offer.Number == 0), 60f);
                int quiet = Enumerable.Range(0, 6).Count(id => _s.Owns(id, CardId.C06)), open = Enumerable.Range(0, 6).Count(id => _s.Hand(id).Offer.Number != 0);
                enough &= open == 0 && 6 - quiet >= least;
                took.Add(Say(quiet, "of 6 took it", open == 0 ? "" : "and " + open + " did not choose"));
            }
            _s.Check("GT-03", "enough bots keep their whistle for the boss when all of them are offered C06", enough && least > 0, Say("must be left", least, "-", string.Join(", ", took)));
        }

        /// <summary>
        /// BT-02: with everything switched on the same seed is the same fight, and another seed another one. Six bots of the game
        /// play the stand from the call on; he has to be shorted within the time that is compared.
        /// </summary>
        private IEnumerator SameFight()
        {
            var prints = new List<ulong>();
            var schedules = new List<string>();
            var shorts = new List<int>();
            foreach (ulong seed in new ulong[] { 215, 215, 216, 217 })
            {
                yield return AtTheRadio(Setup(seed));
                _s.KeepAll = true;
                for (int id = 1; id < 6; id++) _s.Put(id, Ground(_s.Sim.Level.RadioPosition + Quaternion.Euler(0f, id * 60f, 0f) * Vector3.forward * 2.5f));
                CallHim();
                for (int id = 0; id < 6; id++) _s.SetBrain(id, null);
                ulong print = 1469598103934665603UL;
                void Add(float value) => print = (print ^ (uint)BitConverter.ToInt32(BitConverter.GetBytes(value), 0)) * 1099511628211UL;
                int step = 0;
                _s.Run(120f, () =>
                {
                    if (step++ % 30 != 0) return false;
                    for (int id = 0; id < 6; id++) { Add(_s.S(id).Position.x); Add(_s.S(id).Position.z); Add(_s.S(id).Health); Add(_s.S(id).Primary.Reserve); }
                    for (int slot = 0; slot < _s.Sim.Context.Horde.Capacity; slot++) { ZombieState z = _s.Sim.Context.Horde.Get(slot); if (z.Mode == ZombieMode.Inactive) continue; Add(z.Position.x); Add(z.Position.z); Add(z.Health); }
                    Add(He.SpeakerHealth);
                    Add((float)He.Act + 10f * He.Stage + 100f * He.LouderId);
                    return false;
                });
                prints.Add(print);
                shorts.Add(_s.Count(GameplayEventType.BossShorted));
                schedules.Add(string.Join(",", _s.Log.Where(e => e.Type == GameplayEventType.ZombieSpawned).Take(60).Select(e => Mathf.RoundToInt(e.Position.x) + "/" + Mathf.RoundToInt(e.Position.z))));
            }
            _s.Check("BT-02", "the same seed gives the same fight with him to the last step, other seeds other ones and other places of his choir",
                prints[0] == prints[1] && prints.Distinct().Count() == 3 && schedules.Distinct().Count() == 3 && shorts.All(n => n >= 1),
                string.Join(" ", prints.Select(p => p.ToString("x16"))) + " shorted " + string.Join("/", shorts));
        }
    }
}
#endif
