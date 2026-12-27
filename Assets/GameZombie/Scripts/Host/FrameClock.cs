using UnityEngine;

namespace GameZombie.Host
{
    public static class FrameClock
    {
        /// <summary>
        /// Seconds since the last frame at any time scale. While a film is made, every picture stands for the same time however long
        /// it takes to draw, which Time.unscaledDeltaTime does not follow: the match would run ahead of its own film.
        /// </summary>
        public static float Seconds => Time.captureFramerate > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
    }
}
