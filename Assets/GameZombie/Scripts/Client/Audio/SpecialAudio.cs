using GameZombie.Sim;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameZombie.Client
{
    /// <summary>
    /// The sounds that tell the special zombies apart before they are seen. Loops follow <see cref="ISpecialView"/>, single
    /// sounds follow events. Allocates nothing after construction.
    /// </summary>
    internal sealed class SpecialAudio
    {
        internal const float StepStride = 2.6f, ShowmanStride = 2f, PorterStride = 1.3f;
        private const float FirstStep = 1f, RestAfter = 0.4f, Jump = 3f, StandingStill = 0.0001f;
        /// <summary>One that is heard already stays until another is this much nearer, so two at the same distance do not take turns.</summary>
        private const float KeepNearer = 3f;
        private const float EndFade = 0.05f, FarFade = 0.3f, HelmetFall = 0.35f, HelmetFlight = 1f, HeadHeight = 1.7f, DieDelay = 1f, WindupSnap = 0.4f, WhistleCutFade = 0.02f;
        private const float LastMoment = 0.1f, LinkDelay = 0.05f, MissedAfter = 0.05f;
        internal const int Hums = 2;
        internal const int Breaths = 2;
        private const float HeardPlainly = 20f;

        private struct Loop { public VoiceHandle Voice; public int Slot; public ushort Generation; }
        private struct Walker { public int Slot; public ushort Generation; public Vector3 Last; public float Walked, Rested; public VoiceHandle Step; }
        /// <summary>Left = what the picture last showed of it. Missed = seconds until a charge that struck nobody is heard to be gone.</summary>
        private struct Warning { public VoiceHandle Voice; public SpecialKind Kind; public float Age, Left, Missed; public bool Seen, Struck; }

        private readonly AudioContext _audio;
        /// <summary>By zombie slot, as of the last frame: a kill is told after the zombie has left the view.</summary>
        private readonly SpecialState[] _known;
        private readonly int[] _knownSlots;
        /// <summary>By zombie slot, the generation of a cable that was heard dying, or -1. A client hears it before it sees it.</summary>
        private readonly int[] _spent;
        private readonly Loop[] _breaths = new Loop[Breaths], _hums = new Loop[Hums], _music = new Loop[1], _guards = new Loop[1], _whistles = new Loop[1];
        private readonly int[] _best = new int[Breaths];
        private readonly float[] _bestDistance = new float[Breaths];
        private readonly Walker[] _walkers;
        private readonly Warning[] _warnings;
        private int _knownCount;

        public SpecialAudio(AudioContext audio)
        {
            _audio = audio;
            _known = new SpecialState[audio.View.Zombies.Capacity];
            _spent = new int[_known.Length];
            System.Array.Fill(_spent, -1);
            // The view of a match that has not started yet may still be empty; the contract allows eight.
            int capacity = Mathf.Max(8, audio.View.Specials.Capacity);
            _knownSlots = new int[capacity];
            _walkers = new Walker[capacity];
            _warnings = new Warning[capacity];
        }

        /// <summary>Kind is None for an ordinary zombie.</summary>
        public SpecialState StateOf(int slot)
        {
            if (slot < 0 || slot >= _known.Length) return default;
            if (_known[slot].Kind != SpecialKind.None) return _known[slot];
            ISpecialView specials = _audio.View.Specials;
            int index = specials.IndexOf(slot);
            return index < 0 ? default : specials.Get(index);
        }

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.SpecialPartBroken: Broken(e); break;
                case GameplayEventType.SpecialWindup when e.Param == (byte)SpecialKind.Cable && e.Param2 != 0: LastSpasm(e); break;
                case GameplayEventType.SpecialWindup when e.Param == (byte)SpecialKind.Mannequin: Announce(e, AudioCue.MannequinWindup); break;
                case GameplayEventType.SpecialWindup when e.Param == (byte)SpecialKind.Cable: Announce(e, AudioCue.CableCharge); break;
                case GameplayEventType.SpecialWindup when e.Param == (byte)SpecialKind.Porter: Announce(e, AudioCue.PorterWindup); break;
                case GameplayEventType.ShockArc: Shock(e); break;
                case GameplayEventType.ShockBurst: _audio.Pool.PlayAt(AudioCue.CableBurst, Chest(e.Position), 1f, e.TargetId); break;
                case GameplayEventType.PorterSweep: _audio.Pool.PlayAt(AudioCue.PorterSweep, Chest(e.Position), 1f, e.TargetId); break;
                case GameplayEventType.GuardWhistleStarted:
                    _audio.Pool.Stop(ref _whistles[0].Voice, EndFade);
                    _whistles[0] = new Loop { Voice = _audio.Pool.PlayAt(AudioCue.GuardWhistle, Chest(e.Position), 1f, e.TargetId), Slot = e.TargetId };
                    break;
                case GameplayEventType.GuardWhistleEnded:
                    if (e.Param != 0) CutWhistle(e.TargetId, e.Position);
                    else if (_whistles[0].Slot == e.TargetId) _whistles[0] = default; // Only its echo is left.
                    break;
                case GameplayEventType.SpecialKilled:
                    if (e.Param == (byte)SpecialKind.Mannequin) _audio.Pool.PlayAt(AudioCue.MannequinCrack, Chest(e.Position));
                    else if (e.Param == (byte)SpecialKind.Guard) CutWhistle(e.TargetId, e.Position);
                    else if (e.Param == (byte)SpecialKind.Speaker && StateOf(e.TargetId).Phase != SpecialPhase.Broken)
                        _audio.Pool.PlayAt(AudioCue.KeoKeoSpeakerDie, Chest(e.Position));
                    break;
            }
        }

        /// <summary>
        /// Aimed at the player it always gets a voice, like any other attack from behind. The cable and the porter strike
        /// everybody around them, so theirs always do.
        /// </summary>
        private void Announce(in GameplayEvent e, AudioCue cue)
        {
            VoiceHandle voice = _audio.Pool.PlayAt(cue, Chest(e.Position), 1f, e.TargetId, _audio.IsOwn(e.ActorId) ? VoiceGroup.Free : (VoiceGroup?)null);
            int index = _audio.View.Specials.IndexOf(e.TargetId);
            if (index >= 0 && index < _warnings.Length) _warnings[index] = new Warning { Voice = voice, Kind = (SpecialKind)e.Param };
        }

        /// <summary>Metres around it in which a warning concerns more than the one it is aimed at.</summary>
        internal static float WarnedRange(byte kind) => kind == (byte)SpecialKind.Cable ? 12f : kind == (byte)SpecialKind.Porter ? 5f : 0f;

        /// <summary>Shot dead, perhaps while it was charging: from now on nothing else is heard of it.</summary>
        private void LastSpasm(in GameplayEvent e)
        {
            int index = _audio.View.Specials.IndexOf(e.TargetId);
            if (index >= 0 && index < _warnings.Length) _audio.Pool.Stop(ref _warnings[index].Voice, EndFade);
            SpecialState cable = StateOf(e.TargetId);
            if (cable.Kind == SpecialKind.Cable) _spent[e.TargetId] = cable.Generation;
            End(_hums, e.TargetId);
            _audio.Pool.PlayAt(AudioCue.CableDying, Chest(e.Position), 1f, e.TargetId);
        }

        /// <summary>
        /// One loud discharge, then a crack for every link of the chain, one after the other, as it jumps. The last discharge
        /// has a sound of its own: there every arc is a crack.
        /// </summary>
        private void Shock(in GameplayEvent e)
        {
            int index = _audio.View.Specials.IndexOf(e.TargetId), link = e.Param + (StateOf(e.TargetId).Phase == SpecialPhase.Dying ? 1 : 0);
            if (index >= 0 && index < _warnings.Length) _warnings[index].Struck = true;
            if (link == 0) _audio.Pool.PlayAt(AudioCue.CableShock, e.Position, 1f, e.TargetId);
            else _audio.PlayLater(LinkDelay * link, AudioCue.CableJump, e.Position + e.Direction, -1);
            if (_audio.IsOwn(e.ActorId)) _audio.Pool.Play2D(AudioCue.CableShocked, 1f, e.ActorId);
        }

        /// <summary>Pushed in the middle of his breath. After a whistle that ran out there is nothing to cut.</summary>
        private void CutWhistle(int slot, Vector3 feet)
        {
            if (_whistles[0].Slot != slot || !_audio.Pool.IsPlaying(_whistles[0].Voice)) return;
            _audio.Pool.Stop(ref _whistles[0].Voice, WhistleCutFade);
            _audio.Pool.PlayAt(AudioCue.GuardWhistleCut, Chest(feet), 1f, slot);
        }

        /// <summary>Its position is that of the part, not of the feet.</summary>
        private void Broken(in GameplayEvent e)
        {
            switch ((SpecialKind)e.Param)
            {
                case SpecialKind.Helmet:
                    var side = new Vector3(e.Direction.x, 0f, e.Direction.z);
                    _audio.PlayLater(HelmetFall, AudioCue.HelmetDrop, e.Position + Vector3.ClampMagnitude(side, 1f) * HelmetFlight + Vector3.down * HeadHeight, -1);
                    End(_breaths, e.TargetId);
                    break;
                case SpecialKind.Speaker:
                    End(_music, e.TargetId);
                    _audio.Pool.PlayAt(AudioCue.KeoKeoScreech, e.Position);
                    _audio.PlayLater(DieDelay, AudioCue.KeoKeoSpeakerDie, e.Position, -1);
                    break;
                // The other basket may still hang: the view tells when he has nothing left to swing.
                case SpecialKind.Porter: _audio.Pool.PlayAt(AudioCue.BasketBreak, e.Position); return;
                // Its shell heals again, so this is not the end of anything.
                case SpecialKind.Mannequin: _audio.Pool.PlayAt(AudioCue.MannequinCrack, e.Position); return;
            }
            // Killed in the same moment it must not play the broken speaker twice.
            if (e.TargetId >= 0 && e.TargetId < _known.Length && _known[e.TargetId].Kind != SpecialKind.None) _known[e.TargetId].Phase = SpecialPhase.Broken;
        }

        private void End(Loop[] loops, int slot)
        {
            for (int i = 0; i < loops.Length; i++)
                if (loops[i].Voice.Serial != 0 && loops[i].Slot == slot) _audio.Pool.Stop(ref loops[i].Voice, EndFade);
        }

        public void Update(float dt)
        {
            // With D4 one that is this far away sounds as if it were near enough to be heard plainly.
            _audio.Pool.SpecialReach = Mathf.Max(1f, TeamCardRules.HearsSpecialsWithin(_audio.View) / HeardPlainly);
            Remember();
            Walk(dt);
            Follow(_breaths, SpecialKind.Helmet, AudioCue.HelmetBreath);
            Follow(_hums, SpecialKind.Cable, AudioCue.CableHum);
            Follow(_music, SpecialKind.Speaker, AudioCue.KeoKeoMusic);
            Follow(_guards, SpecialKind.Guard, AudioCue.GuardStep);
            Warn(dt);
        }

        private void Remember()
        {
            for (int i = 0; i < _knownCount; i++) _known[_knownSlots[i]] = default;
            _knownCount = 0;
            ISpecialView specials = _audio.View.Specials;
            for (int i = 0; i < specials.Capacity && i < _knownSlots.Length; i++)
            {
                ref readonly SpecialState special = ref specials.Get(i);
                if (special.Kind == SpecialKind.None || special.Slot >= _known.Length) continue;
                _known[special.Slot] = special;
                if (_spent[special.Slot] == special.Generation) _known[special.Slot].Phase = SpecialPhase.Dying;
                _knownSlots[_knownCount++] = special.Slot;
            }
        }

        private bool Sounds(int slot, SpecialKind kind) => _known[slot].Kind == kind && _known[slot].Phase != SpecialPhase.Broken && _known[slot].Phase != SpecialPhase.Dying &&
            _audio.View.Zombies.Get(slot).Mode != ZombieMode.Inactive && (kind != SpecialKind.Guard || IsWalking(slot));

        /// <summary>Keeps a loop on the nearest of a kind that still wear their helmet, carry their speaker or have current.</summary>
        private void Follow(Loop[] loops, SpecialKind kind, AudioCue cue)
        {
            for (int i = 0; i < loops.Length; i++)
            {
                _best[i] = -1;
                _bestDistance[i] = float.MaxValue;
            }
            float reach = _audio.Pool.Reach(cue);
            for (int i = 0; i < _knownCount; i++)
            {
                int slot = _knownSlots[i];
                if (!Sounds(slot, kind)) continue;
                float distance = Vector3.Distance(Chest(_audio.View.Zombies.Get(slot).Position), _audio.Listener.position);
                if (distance >= reach) continue;
                if (Holder(loops, slot) >= 0) distance -= KeepNearer;
                for (int place = 0; place < loops.Length; place++)
                {
                    if (distance >= _bestDistance[place]) continue;
                    for (int move = loops.Length - 1; move > place; move--) (_best[move], _bestDistance[move]) = (_best[move - 1], _bestDistance[move - 1]);
                    (_best[place], _bestDistance[place]) = (slot, distance);
                    break;
                }
            }
            for (int i = 0; i < loops.Length; i++)
            {
                if (loops[i].Voice.Serial == 0) continue;
                bool wanted = false;
                for (int k = 0; k < loops.Length; k++) wanted |= _best[k] == loops[i].Slot && _known[loops[i].Slot].Generation == loops[i].Generation;
                if (!wanted) _audio.Pool.Stop(ref loops[i].Voice, Sounds(loops[i].Slot, kind) ? FarFade : EndFade);
                else if (_audio.Pool.IsPlaying(loops[i].Voice)) _audio.Pool.Move(loops[i].Voice, Chest(_audio.View.Zombies.Get(loops[i].Slot).Position), 1f);
                else loops[i].Voice = default;
            }
            for (int k = 0; k < loops.Length; k++)
            {
                int slot = _best[k];
                if (slot < 0 || Holder(loops, slot) >= 0) continue;
                for (int i = 0; i < loops.Length; i++)
                {
                    if (loops[i].Voice.Serial != 0) continue;
                    VoiceHandle voice = _audio.Pool.PlayAt(cue, Chest(_audio.View.Zombies.Get(slot).Position), 1f, slot);
                    // Two of them must not breathe as one, and the tune is always already under way.
                    _audio.Pool.Skip(voice, Random.value);
                    loops[i] = new Loop { Voice = voice, Slot = slot, Generation = _known[slot].Generation };
                    break;
                }
            }
        }

        private static int Holder(Loop[] loops, int slot)
        {
            for (int i = 0; i < loops.Length; i++) if (loops[i].Voice.Serial != 0 && loops[i].Slot == slot) return i;
            return -1;
        }

        private bool IsWalking(int slot)
        {
            foreach (Walker walker in _walkers)
                if (walker.Slot == slot && walker.Generation == _known[slot].Generation) return walker.Rested < RestAfter;
            return false;
        }

        /// <summary>
        /// A mannequin clatters, the pole of the porter creaks and the boss drags his cart by the metre they really moved:
        /// standing still, watched or not, they make no sound. The guard has a loop, which needs to know when he stands.
        /// </summary>
        private void Walk(float dt)
        {
            ISpecialView specials = _audio.View.Specials;
            for (int i = 0; i < specials.Capacity && i < _walkers.Length; i++)
            {
                ref readonly SpecialState special = ref specials.Get(i);
                (AudioCue cue, float stride) = special.Kind switch
                {
                    SpecialKind.Mannequin or SpecialKind.Guard => (AudioCue.MannequinStep, StepStride),
                    SpecialKind.Showman => (AudioCue.ShowmanStep, ShowmanStride),
                    // Without his baskets he walks like the ordinary ones, see ZombieAudio.
                    SpecialKind.Porter when special.Phase != SpecialPhase.Broken => (AudioCue.PorterStep, PorterStride),
                    _ => (AudioCue.None, 0f)
                };
                if (cue == AudioCue.None) continue;
                float reach = _audio.Pool.Reach(cue);
                ref Walker walker = ref _walkers[i];
                Vector3 position = _audio.View.Zombies.Get(special.Slot).Position;
                float moved = Vector3.Distance(position, walker.Last);
                bool known = walker.Slot == special.Slot && walker.Generation == special.Generation;
                walker.Last = position;
                if (!known || moved > Jump)
                {
                    walker = new Walker { Slot = special.Slot, Generation = special.Generation, Last = position, Walked = stride - FirstStep, Rested = RestAfter };
                    continue;
                }
                if (moved < StandingStill)
                {
                    // Getting up it is heard almost at once instead of after a whole stride.
                    walker.Rested += dt;
                    if (walker.Rested > RestAfter) walker.Walked = stride - FirstStep;
                    continue;
                }
                walker.Rested = 0f;
                if (special.Kind == SpecialKind.Guard) continue;
                _audio.Pool.Move(walker.Step, position, 1f);
                walker.Walked += moved;
                if (walker.Walked < stride) continue;
                walker.Walked = 0f;
                if ((position - _audio.Listener.position).sqrMagnitude < reach * reach) walker.Step = _audio.Pool.PlayAt(cue, position, 1f, special.Slot);
            }
        }

        /// <summary>
        /// Pushed, looked at or without its baskets in time, the attack will not come: the warning breaks off. No event tells of
        /// that; the picture leaves the windup while there is something left of it. Nor does any event tell that a charge has
        /// reached nobody: there is no arc, and those who ran in time hear it go into the air.
        /// </summary>
        private void Warn(float dt)
        {
            ISpecialView specials = _audio.View.Specials;
            for (int i = 0; i < specials.Capacity && i < _warnings.Length; i++)
            {
                ref Warning warning = ref _warnings[i];
                ref readonly SpecialState special = ref specials.Get(i);
                if (warning.Missed > 0f && (warning.Missed -= dt) <= 0f && !warning.Struck) Fizzle(special);
                if (warning.Voice.Serial == 0) continue;
                warning.Age += dt;
                if (special.Kind == warning.Kind && special.Phase == SpecialPhase.Windup)
                {
                    warning.Seen = true;
                    warning.Left = special.PhaseLeft;
                    continue;
                }
                if (!warning.Seen) continue;
                if (warning.Age >= WindupSnap && warning.Left <= LastMoment)
                {
                    warning.Voice = default;
                    warning.Missed = MissedAfter;
                    continue;
                }
                _audio.Pool.Stop(ref warning.Voice, EndFade);
                Fizzle(special);
            }
        }

        /// <summary>Whoever pushed the cable, or ran from it, hears that it worked.</summary>
        private void Fizzle(in SpecialState special)
        {
            if (special.Kind == SpecialKind.Cable && _known[special.Slot].Phase == SpecialPhase.Active)
                _audio.Pool.PlayAt(AudioCue.CableFizzle, Chest(_audio.View.Zombies.Get(special.Slot).Position), 1f, special.Slot);
        }

        public void StopLoops()
        {
            foreach (Loop[] loops in new[] { _breaths, _hums, _music, _guards, _whistles })
                for (int i = 0; i < loops.Length; i++) _audio.Pool.Stop(ref loops[i].Voice, 0.6f);
        }

        private static Vector3 Chest(Vector3 feet) => feet + Vector3.up * 1.4f;
    }
}
