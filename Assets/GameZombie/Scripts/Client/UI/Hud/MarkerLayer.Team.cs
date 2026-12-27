using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The places the team cards tell of: where the hordes come out that the bell announced (D4), the loudspeaker of a stand (D6)
    /// and the items that call zombies (D7).
    /// </summary>
    internal sealed partial class MarkerLayer
    {
        private const float HornHeight = 1.6f, StashSignLift = 30f, StashSignRange = 15f;

        private struct Bell
        {
            public Vector3 At;
            public float Left, Whole;
        }

        // Two hordes may be on their way at once, each from three sides.
        private readonly Marker[] _bells = new Marker[6];
        private readonly Bell[] _rung = new Bell[6];
        private readonly GzIcon[] _stash = new GzIcon[3];
        private Marker _horn;

        private void CreateTeam()
        {
            Add(_horn = new Marker(44f));
            UiKit.Show(_horn, false);
            for (int i = 0; i < _bells.Length; i++)
            {
                Add(_bells[i] = new Marker(44f));
                UiKit.Show(_bells[i], false);
            }
            for (int i = 0; i < _stash.Length; i++)
            {
                Add(_stash[i] = UiKit.At(new GzIcon(Icon.Horde, GunSignSize), 0f, 0f));
                UiKit.Show(_stash[i], false);
            }
        }

        /// <summary>A side a horde will come from, for as long as it takes them.</summary>
        public void Ring(in GameplayEvent e)
        {
            if (e.Value <= 0f) return;
            int place = 0;
            for (int i = 1; i < _rung.Length; i++) if (_rung[i].Left < _rung[place].Left) place = i;
            _rung[place] = new Bell { At = e.Position, Left = e.Value, Whole = e.Value };
        }

        private void RefreshTeam(HudContext hud, float quiet)
        {
            for (int i = 0; i < _bells.Length; i++)
            {
                ref Bell bell = ref _rung[i];
                if (bell.Left > 0f) bell.Left -= hud.Dt;
                bool rings = bell.Left > 0f;
                UiKit.Show(_bells[i], rings);
                if (!rings) continue;
                _bells[i].Count(Icon.Horde, Palette.Warn, Palette.Warn, bell.Left / bell.Whole, Mathf.CeilToInt(bell.Left), hud.Metres(bell.At));
                Put(_bells[i], hud, bell.At + Vector3.up * HornHeight, quiet);
            }

            ref readonly TeamCardState team = ref hud.View.Cards.Team;
            bool ready = TeamCardRules.HornIsReady(hud.View), plays = team.Horn == HornMode.Playing;
            UiKit.Show(_horn, ready || plays);
            if (ready || plays)
            {
                int metres = hud.Metres(team.HornPlace);
                if (plays) _horn.Count(Icon.Loud, Palette.Warn, Palette.Warn, team.HornLeft / hud.View.Config.Cards.hornSeconds, Mathf.CeilToInt(team.HornLeft), metres);
                else _horn.Set(Icon.Loud, Palette.Text, Palette.Action, -1f, -1, metres);
                Put(_horn, hud, team.HornPlace + Vector3.up * HornHeight, quiet, atHand: ready && metres <= AtHandMetres);
            }
            RefreshStash(hud, team.Stash);
        }

        /// <summary>Seen from further away than a gun: finding these is what the card is for.</summary>
        private void RefreshStash(HudContext hud, uint stash)
        {
            for (int i = 0; i < _stash.Length; i++)
            {
                int id = (int)(stash >> 8 * i & 0xFFu) - 1;
                bool shown = id >= 0 && id < hud.View.PickupCount && hud.Watched.AdsProgress <= 0.5f && TeamCardRules.CallsZombies(hud.View, id);
                if (shown)
                {
                    Vector3 at = hud.View.Pickup(id).Position + Vector3.up * OverItem;
                    float distance = Vector3.Distance(at, hud.Watched.Position);
                    Vector2 position = Project(hud.Camera, at, out bool behind);
                    shown = !behind && distance < StashSignRange && InSight(hud, at, MarkKind.Pickup);
                    _stash[i].Set(Icon.Horde, Palette.Warn);
                    _stash[i].style.translate = new Translate(position.x - GunSignSize * 0.5f, position.y - GunSignSize * 0.5f - StashSignLift);
                    _stash[i].style.opacity = Mathf.InverseLerp(StashSignRange, StashSignRange - GunSignFade, distance);
                }
                UiKit.Show(_stash[i], shown);
            }
        }
    }
}
