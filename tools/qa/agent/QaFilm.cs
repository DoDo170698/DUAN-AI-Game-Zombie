using System.Collections;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// The game started with -gz-film and -gz-walkthrough. Each picture of a film stands for 1/60 s, however long it takes to draw, and the
    /// match has to keep that time (Host/FrameClock). qa.py film counts the pictures and the sound that were written.
    /// </summary>
    public sealed partial class QaAgent
    {
        private IEnumerator Film()
        {
            yield return Until(() => Session != null && Session.Runner != null && View != null && Time.captureFramerate > 0 && View.Match.Elapsed > 1f, LoadTimeout, "a film of a match");
            float rate = Time.captureFramerate, wanted = _args.Number("-qa-film", 20f), before = View.Match.Elapsed, real = Now, worst = 0f, film = 0f;
            int from = Time.frameCount;
            while (film < wanted)
            {
                yield return null;
                film = (Time.frameCount - from) / rate;
                worst = Mathf.Max(worst, Mathf.Abs(View.Match.Elapsed - before - film));
            }
            float match = View.Match.Elapsed - before;
            Check("film", "a match goes on by exactly 1/" + rate + " s with every picture of its film", worst <= 2.5f / rate,
                new Map { ["pictures"] = Time.frameCount - from, ["secondsOfTheFilm"] = film, ["secondsOfTheMatch"] = match, ["farthestApart"] = worst, ["secondsItTook"] = Now - real, ["matchAtTheEnd"] = View.Match.Elapsed });
        }
    }
}
