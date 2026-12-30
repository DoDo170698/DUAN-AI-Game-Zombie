using System;
using UnityEngine;

namespace GameZombie.Sim
{
    [Flags]
    public enum CommandButtons : ushort
    {
        None = 0, Fire = 1, Aim = 2, Reload = 4, Jump = 8, Crouch = 16, Sprint = 32,
        Shove = 64, Interact = 128, UseMedkit = 256, Whistle = 512, Mark = 1024,
        /// <summary>No action: the player is at the keys, though nothing else here shows it, as while reading the cards. No body ever sees it.</summary>
        Present = 2048,
        /// <summary>Held it raises the hand, let go it throws.</summary>
        Throw = 4096
    }

    public enum WeaponSlot : byte { None = 0, Primary = 1, Pistol = 2 }
    public enum InteractKind : byte { None, Revive, HealOther, Pickup, OpenGate, CallRescue, OpenCabinet, ThrowSwitch, HoldBreaker, CloseSafeDoor, TakeRoad, TakeBody, StartHorn, StartKaraoke }
    public enum RejectReason : byte { Invalid, OutOfRange, WrongState, Busy, MedkitFull, AmmoFull, NoAmmo, NoMedkit, HealthFull, CardGone, HoldsBreath, GearFull }
    /// <summary>Take and Reroll are for the survivor's own cards, Vote for the card of the team.</summary>
    public enum CardAction : byte { None, Take1, Take2, Take3, Reroll, Vote1, Vote2, Vote3 }

    /// <summary>The only input a survivor body accepts. Blittable: M2 sends it as is.</summary>
    public struct SurvivorCommand
    {
        /// <summary>From a brain: the step of the match the player saw, zero for the newest. After that: the current step.</summary>
        public uint Tick;
        /// <summary>Character space (x right, y forward), length at most 1.</summary>
        public Vector2 Move;
        /// <summary>Absolute degrees. Positive pitch looks down, as in Unity Euler angles.</summary>
        public float Yaw, Pitch;
        /// <summary>Held state; the simulation finds press edges itself.</summary>
        public CommandButtons Buttons;
        /// <summary>None keeps the current weapon.</summary>
        public WeaponSlot SelectWeapon;
        public InteractKind InteractKind; public int InteractTargetId;
        /// <summary>How loud the player speaks: 0 is silent, 255 shouts.</summary>
        public byte Voice;
        /// <summary>
        /// Held until the match answers; it counts once, when it changes. CardOffer names the offer the player saw, so a late or
        /// repeated press never takes a card of the next one.
        /// </summary>
        public CardAction Card; public byte CardOffer;
        /// <summary>Chosen on the wheel. It counts once, when it changes.</summary>
        public QuickWord Word;
    }

    internal static class CommandSanitizer
    {
        private const float MaxPitch = 89f;
        private const CommandButtons AllButtons = (CommandButtons)0x7FF | CommandButtons.Throw;

        /// <summary>Commands are untrusted. Bad numbers fall back to the current state of the body.</summary>
        public static SurvivorCommand Clean(SurvivorCommand command, in SurvivorState state, uint tick)
        {
            command.Tick = tick;
            command.Move = IsFinite(command.Move.x) && IsFinite(command.Move.y)
                ? ClampLength(command.Move)
                : Vector2.zero;
            command.Yaw = IsFinite(command.Yaw) ? Mathf.Repeat(command.Yaw, 360f) : state.Yaw;
            command.Pitch = IsFinite(command.Pitch) ? Mathf.Clamp(command.Pitch, -MaxPitch, MaxPitch) : state.Pitch;
            command.Buttons &= AllButtons;
            if (command.SelectWeapon > WeaponSlot.Pistol) command.SelectWeapon = WeaponSlot.None;
            if (command.InteractKind > InteractKind.StartKaraoke) command.InteractKind = InteractKind.None;
            if (command.Card > CardAction.Vote3) command.Card = CardAction.None;
            if (command.CardOffer > CardOffers.LastNumber) command.CardOffer = 0;
            // Every level is valid, but only a living player has a voice. The downed may call for help.
            if (state.Life == LifeState.Dead || !state.IsHuman) command.Voice = 0;
            if (!QuickWords.Exists(command.Word) || state.Life != LifeState.Healthy || !state.IsHuman) command.Word = QuickWord.None;
            return command;
        }

        // Clamping each axis first keeps the squared length finite for huge inputs.
        private static Vector2 ClampLength(Vector2 move) =>
            Vector2.ClampMagnitude(new Vector2(Mathf.Clamp(move.x, -1f, 1f), Mathf.Clamp(move.y, -1f, 1f)), 1f);

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
