using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>
    /// A mannequin never moves while somebody looks at it, but the host hears of a look late and its answer takes as long
    /// again. So the client stops the mannequin by the rule of the host in the moment the look begins, and shows it there
    /// until the picture knows about that look. The host puts it back to where this player saw it, so nothing is left to correct.
    /// </summary>
    internal sealed class WatchedMannequins
    {
        /// <summary>Longer than any playable line needs for an answer.</summary>
        private const float LongestWait = 1f;
        /// <summary>An error up to this size stays as long as the player looks: nobody notices it, but a slow slide would show.</summary>
        private const float SmallError = 0.2f, ErrorSharpness = 10f;

        private struct Look
        {
            public ushort Slot, Generation;
            /// <summary>The player has it in view now.</summary>
            public bool Sees;
            /// <summary>The command with which the look began, zero once the picture contains it.</summary>
            public uint Began;
            public float Waited, Yaw;
            public SpecialPhase Phase;
            public bool Revealed;
            public Vector3 Position, Error;
        }

        private readonly Look[] _looks = new Look[WorldLayout.MostSpecials];

        public void Forget() => System.Array.Clear(_looks, 0, _looks.Length);

        /// <param name="view">Shows the state of the host for this frame and nothing of an earlier frame.</param>
        /// <param name="command">The newest one that is part of the prediction.</param>
        /// <param name="share">Of the current step of the picture.</param>
        public void Update(RemoteMatchView view, SelfPrediction self, uint command, float share, float dt)
        {
            float margin = view.Config.Specials.watchMarginDegrees;
            for (int index = 0; index < _looks.Length; index++)
            {
                ref Look look = ref _looks[index];
                SpecialState special = view.Specials.Get(index);
                if (special.Kind != SpecialKind.Mannequin)
                {
                    look = default;
                    continue;
                }
                if (look.Slot != special.Slot || look.Generation != special.Generation) look = new Look { Slot = special.Slot, Generation = special.Generation };

                ZombieState zombie = view.Zombies.Get(special.Slot);
                Vector3 host = Vector3.Lerp(zombie.PrevPosition, zombie.Position, share);
                if (look.Began != 0u && (view.ShownCommand >= look.Began || (look.Waited += dt) > LongestWait))
                {
                    look.Began = 0u;
                    look.Error = look.Position - host;
                }
                Vector3 shown = look.Began != 0u ? look.Position : host + look.Error;
                bool sees = self.Sees(shown, margin);
                if (sees && !look.Sees)
                {
                    if (look.Began == 0u)
                    {
                        look.Position = shown;
                        look.Yaw = zombie.Yaw;
                        look.Phase = special.Phase == SpecialPhase.Windup ? SpecialPhase.Active : special.Phase;
                        look.Revealed = special.Revealed;
                    }
                    look.Began = command;
                    look.Waited = 0f;
                }
                look.Sees = sees;

                if (look.Began != 0u)
                {
                    view.ShowStill(special.Slot, look.Position, look.Yaw);
                    special.Phase = look.Phase;
                    special.PhaseLeft = 0f;
                    special.Revealed = look.Revealed;
                }
                else
                {
                    if (!sees || look.Error.sqrMagnitude > SmallError * SmallError) look.Error *= Mathf.Exp(-ErrorSharpness * dt);
                    view.Shift(special.Slot, look.Error);
                }
                // One that is not awake must not give itself away.
                byte me = (byte)(1 << self.State.Id);
                if (special.Phase != SpecialPhase.Dormant) special.Watchers = (byte)(sees ? special.Watchers | me : special.Watchers & ~me);
                view.ShowSpecial(index, special);
            }
        }
    }
}
