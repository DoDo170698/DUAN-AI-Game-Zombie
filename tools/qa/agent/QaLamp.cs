#if QA_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// L-32: the upscaler knows how surfaces move and not how light does. A spot of light that slides over a wall while the view stands
    /// still leaves a grid of old and new pixels there. So the light on the gun may be at most 1.5 degrees behind the eyes, and it
    /// has to be with them again soon after. tools/qa/grid.py looks for the grid in the pictures; the other checks count degrees.
    /// </summary>
    public sealed partial class QaAgent
    {
        private const float MostLag = 1.5f;

        private IEnumerator LampAfterATurn()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            GraphicsTierApplier.Apply(GraphicsTier.High);
            _here["scale of the picture"] = GraphicsTierApplier.RenderScale;
            yield return Fresh(1, quietBots: true, noZombies: true);
            for (int id = 1; id < 6; id++) SendAway(id);
            var lamp = Session.GetComponent<Flashlight>();
            Check("L-32", "the light on the gun is on", lamp != null && lamp.On && lamp.Own.enabled, lamp != null);
            if (lamp == null) yield break;
            List<(Vector3 Spot, float Yaw, float Distance, float Angle)> walls = SlantedWalls(4);
            _here["walls"] = walls.Select(w => (object)new Map { ["at"] = w.Spot, ["yaw"] = w.Yaw, ["metres"] = w.Distance, ["degrees from the front"] = w.Angle }).ToList();
            Check("L-32", "there are walls that the light meets at a slant", walls.Count >= 3, walls.Count);
            var turns = new List<object>();
            _here["turns"] = turns;
            float worst = 0f, worstAfter = 0f;
            for (int n = 0; n < walls.Count; n++)
            {
                Put(0, walls[n].Spot);
                // Quick, as somebody looks round, and slow, as somebody follows a zombie.
                foreach (float speed in new[] { 500f, 60f })
                    foreach (int frames in new[] { 0, 2, 5, 12, 40 })
                    {
                        float from = walls[n].Yaw - (speed > 100f ? 80f : 25f);
                        yield return Face(from);
                        yield return Seconds(0.5f);
                        float most = 0f, after = 0f;
                        int still = 0;
                        for (float until = Now + 3f; Now < until && still <= frames;)
                        {
                            float left = Mathf.DeltaAngle(Me.Yaw + Me.RecoilYaw, walls[n].Yaw);
                            bool turning = left > 0.2f && still == 0;
                            if (turning) _turn = new Vector2(Mathf.Min(left, speed * Time.unscaledDeltaTime) / Session.DegreesPerPixel, 0f);
                            else still++;
                            // Asked for in this frame, taken at its end.
                            if (still == frames + 1 || frames == 0 && turning && left < 12f && left > 6f && still == 0)
                            {
                                if (_shots != null) ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_shots, "lamp-" + n + "-" + (speed > 100f ? "quick" : "slow") + "-" + frames.ToString("00") + ".png"));
                                if (frames == 0) still = 1000;
                            }
                            yield return new WaitForEndOfFrame();
                            float lag = Vector3.Angle(Session.Eyes.transform.forward, lamp.Own.transform.forward);
                            most = Mathf.Max(most, lag);
                            if (still > 0) after = lag;
                            yield return null;
                        }
                        (worst, worstAfter) = (Mathf.Max(worst, most), frames >= 12 && frames < 1000 ? Mathf.Max(worstAfter, after) : worstAfter);
                        turns.Add(new Map { ["wall"] = n, ["degrees per second"] = speed, ["frames after"] = frames, ["most degrees behind"] = most, ["degrees behind in the picture"] = after });
                        yield return Frames(3);
                    }
            }
            Check("L-32", "while the view turns, the light is never more than 1.5 degrees behind it", worst <= MostLag + 0.1f, worst);
            Check("L-32", "twelve frames after the view has stopped the light has caught up", worstAfter <= 0.35f, worstAfter);
        }

        /// <summary>Places on the way with a wall 2 to 6 metres off that the light meets at 50 to 76 degrees from its front, one for each point of the way.</summary>
        private List<(Vector3, float, float, float)> SlantedWalls(int wanted)
        {
            var found = new List<(Vector3, float, float, float)>();
            foreach (RouteNode node in View.Level.Route)
            {
                if (found.Count == wanted) break;
                if (!FindRoom(node.Position, 4f, 12f, out Vector3 spot, out _)) continue;
                float best = 0f;
                (Vector3, float, float, float) chosen = default;
                for (int step = 0; step < 72; step++)
                {
                    Vector3 eye = spot + Vector3.up * 1.62f, way = Facing(step * 5f);
                    if (!Physics.Raycast(eye, way, out RaycastHit hit, 8f, GameLayers.WorldMask) || hit.distance < 2f || hit.distance > 6f || Mathf.Abs(hit.normal.y) > 0.1f) continue;
                    float angle = Vector3.Angle(-way, hit.normal);
                    if (angle < 50f || angle > 76f) continue;
                    // The same wall on both sides of the aim, so that it fills the light.
                    int same = 0;
                    foreach (float side in new[] { -14f, -7f, 7f, 14f })
                        if (Physics.Raycast(eye, Facing(step * 5f + side), out RaycastHit other, 16f, GameLayers.WorldMask) && Mathf.Abs(Vector3.Dot(other.point - hit.point, hit.normal)) < 0.15f) same++;
                    float score = same * 10f + angle * 0.1f;
                    if (same >= 3 && score > best) (best, chosen) = (score, (spot, step * 5f, hit.distance, angle));
                }
                if (best > 0f) found.Add(chosen);
            }
            return found;
        }
    }
}
#endif
