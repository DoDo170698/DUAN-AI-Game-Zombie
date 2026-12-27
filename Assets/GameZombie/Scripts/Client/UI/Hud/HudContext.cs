using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What every part of the HUD needs in one frame.</summary>
    internal sealed class HudContext
    {
        public GameFeelConfig Feel;
        public HudConfig Hud;
        public IMatchView View;
        /// <summary>The survivor of this machine.</summary>
        public int PlayerId;
        /// <summary>Whose eyes the camera uses: the player, or a teammate while spectating.</summary>
        public int WatchedId;
        public bool Spectating;
        /// <summary>Seconds since the player died; 0 while alive.</summary>
        public float DeadFor;
        /// <summary>A bot plays for the player, so no key does anything but bring the player back.</summary>
        public bool Away;
        public Camera Camera;
        /// <summary>The circle of lights the goal is about, -1 for none.</summary>
        public int GoalCircle = -1;
        /// <summary>The player's microphone.</summary>
        public VoiceView Voice;
        /// <summary>One bit for every teammate whose player speaks: near by, and over the radio.</summary>
        public int SpeakNear, SpeakByRadio;
        /// <summary>The cards on offer stand low in the middle of the screen; prompts and hints there make way.</summary>
        public bool BoardOpen;
        /// <summary>Zero while paused.</summary>
        public float Dt;
        public float Clock;
        /// <summary>"Giảm chớp sáng": everything that blinks keeps still.</summary>
        public bool Still;

        public ref readonly SurvivorState Self => ref View.Survivor(PlayerId);
        public ref readonly SurvivorState Watched => ref View.Survivor(WatchedId);

        /// <summary>1 down to 0.6 in the rhythm of the heartbeat.</summary>
        public float Pulse => Still ? 1f : 0.8f + 0.2f * Mathf.Cos(Clock / Feel.heartbeatInterval * 2f * Mathf.PI);

        /// <summary>Degrees to turn right from where the camera looks, on the ground plane.</summary>
        public float Bearing(Vector3 target)
        {
            Vector3 to = target - Camera.transform.position;
            return Mathf.DeltaAngle(Camera.transform.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
        }

        /// <summary>Inside the picture; walls do not count.</summary>
        public bool InView(Vector3 target)
        {
            Vector3 at = Camera.WorldToViewportPoint(target);
            return at.z > 0f && at.x > 0f && at.x < 1f && at.y > 0f && at.y < 1f;
        }

        public int Metres(Vector3 target)
        {
            Vector3 to = target - Watched.Position;
            return Mathf.RoundToInt(new Vector2(to.x, to.z).magnitude);
        }
    }
}
