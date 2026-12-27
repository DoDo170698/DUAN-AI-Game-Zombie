using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>
    /// The host's brain for a person, on this machine or another. It also counts for how long that person has done nothing:
    /// only what the match gets from them matters, so the same commands always lead to the same moment.
    /// </summary>
    internal abstract class PlayerBrain : ISurvivorBrain
    {
        private float _yaw, _pitch;

        public bool IsHuman => true;
        /// <summary>The survivor this person moves now, -1 while a bot has it. After a death it may be the one of a bot.</summary>
        public int Body { get; private set; } = -1;
        /// <summary>Commands in a row without any sign of the person.</summary>
        public int IdleTicks { get; private set; }

        public virtual void OnAttached(int survivorId)
        {
            Body = survivorId;
            IdleTicks = 0;
        }

        public virtual void OnDetached() => Body = -1;

        public abstract SurvivorCommand Think(in BrainContext ctx);

        /// <summary>While a bot has the survivor: the person has touched a key.</summary>
        public abstract bool Stirs(in BrainContext ctx);

        /// <summary>Starts to count anew.</summary>
        public void Stir() => IdleTicks = 0;

        /// <summary>A key, a button or a step. A view that moves is not enough to take a survivor back: a table is easily bumped.</summary>
        protected static bool Acts(in SurvivorCommand command) =>
            command.Buttons != CommandButtons.None || command.Move != Vector2.zero || command.SelectWeapon != WeaponSlot.None || command.Card != CardAction.None ||
            command.Word != QuickWord.None;

        /// <summary>Call it once with every command that comes from the person.</summary>
        protected void Watch(in BrainContext ctx, in SurvivorCommand command)
        {
            bool looks = command.Yaw != _yaw || command.Pitch != _pitch;
            (_yaw, _pitch) = (command.Yaw, command.Pitch);
            // The dead can only watch, and who waits for the votes of the others has nothing to do either.
            bool there = looks || command.Voice != 0 || Acts(command) || ctx.View.Survivor(ctx.SelfId).Life == LifeState.Dead || RunRules.Waits(ctx.View, ctx.SelfId);
            IdleTicks = there ? 0 : IdleTicks + 1;
        }
    }

    /// <summary>The player of the host's own machine. The brain inside knows nothing of rooms.</summary>
    internal sealed class LocalBrain : PlayerBrain
    {
        private readonly ISurvivorBrain _inner;

        public LocalBrain(ISurvivorBrain inner) => _inner = inner;

        public override void OnAttached(int survivorId)
        {
            base.OnAttached(survivorId);
            _inner.OnAttached(survivorId);
        }

        public override void OnDetached()
        {
            base.OnDetached();
            _inner.OnDetached();
        }

        public override SurvivorCommand Think(in BrainContext ctx)
        {
            SurvivorCommand command = _inner.Think(ctx);
            Watch(ctx, command);
            return command;
        }

        public override bool Stirs(in BrainContext ctx) => Acts(_inner.Think(ctx));
    }
}
