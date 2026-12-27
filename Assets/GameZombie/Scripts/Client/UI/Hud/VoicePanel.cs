using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// H14: how loud the match hears the player, and whether that draws zombies (coop-network/04-ui-spec.md section 1.2). In a room
    /// it also says whether the team hears him; the dead speak over the radio, which no zombie hears.
    /// </summary>
    internal sealed class VoicePanel : VisualElement
    {
        private enum Look { None, Waiting, Silent, Whisper, Talk, Shout, Heard, Broken, StillBroken, Radio, OnRadio }
        private enum Team { Deaf, Listens, Hears }

        /// <summary>From the lower edge of the HUD to just above the player's own panel.</summary>
        public const float Bottom = 116f, Height = 48f;
        private const float Width = 264f, Edge = 4f, HeardSeconds = 2f, FlashSeconds = 0.4f, BrokenTextSeconds = 4f;

        private readonly VisualElement _key;
        private readonly GzIcon _icon;
        private readonly Label _text, _team;
        private (Look, bool, bool, Team) _shown;
        private SteadyLoudness _steady;
        private float _heardLeft, _flashLeft, _brokenFor;

        public VoicePanel()
        {
            UiKit.At(this, left: 0f, bottom: Bottom, height: Height);
            pickingMode = PickingMode.Ignore;
            AddToClassList("gz-panel");
            AddToClassList("gz-row");
            style.borderLeftWidth = Edge;
            style.paddingLeft = 8f;
            style.paddingRight = 12f;
            _key = UiKit.Key(this, () => UiText.TalkKey, 8f);
            _icon = new GzIcon(Icon.Mic, 30f);
            Add(_icon);
            _text = UiKit.Text(this, "t-body");
            _text.style.marginLeft = 10f;
            _text.style.flexGrow = 1f;
            _team = UiKit.Text(this, "t-small gz-tag", UiText.TeamHearsTag);
            _team.style.marginLeft = 12f;
            UiKit.Show(this, false);
        }

        public void OnEvent(in GameplayEvent e, int playerId)
        {
            if (e.Type != GameplayEventType.ZombieAlerted || e.ActorId != playerId || e.Param != (byte)NoiseKind.Voice) return;
            // While it still says so, the next zombie only keeps it there. A crowd must not make it blink.
            if (_heardLeft <= 0f) _flashLeft = FlashSeconds;
            _heardLeft = HeardSeconds;
        }

        public void Refresh(HudContext hud, bool visible)
        {
            UiKit.Show(this, visible);
            if (!visible)
            {
                _heardLeft = _flashLeft = _brokenFor = 0f;
                return;
            }
            VoiceView voice = hud.Voice;
            _heardLeft -= hud.Dt;
            _brokenFor = voice.Broken ? _brokenFor + hud.Dt : 0f;
            VoiceLoudness loudness = _steady.Next(VoiceScale.Step(hud.View.Config.Survivor, voice.Level), hud.Dt);
            bool hold = voice.Mode == MicMode.Hold, dead = hud.Self.Life == LifeState.Dead;
            Look look = _heardLeft > 0f && !dead ? Look.Heard
                : voice.Broken ? _brokenFor <= BrokenTextSeconds ? Look.Broken : Look.StillBroken
                : dead ? voice.Sending ? Look.OnRadio : Look.Radio
                : loudness != VoiceLoudness.Silent ? Look.Silent + (int)loudness
                : voice.State != MicState.Listening || hold && !voice.KeyHeld ? Look.Waiting : Look.Silent;
            Team team = !voice.ToTeam || dead ? Team.Deaf : voice.Sending ? Team.Hears : Team.Listens;
            if (UiKit.Changed(ref _shown, (look, hold, voice.KeyHeld, team))) Draw(look, hold, voice.KeyHeld, team);

            if (_flashLeft <= 0f) return;
            _flashLeft -= hud.Dt;
            if (_flashLeft > 0f && !hud.Still) style.backgroundColor = Color.Lerp(Palette.Scrim, Palette.Danger, 0.7f * _flashLeft / FlashSeconds);
            else style.backgroundColor = StyleKeyword.Null;
        }

        private void Draw(Look look, bool hold, bool held, Team team)
        {
            bool heard = look == Look.Heard, broken = look == Look.Broken || look == Look.StillBroken, radio = look == Look.Radio || look == Look.OnRadio;
            UiKit.Show(_key, hold && !heard && !broken);
            _key.EnableInClassList("is-held", held);
            int waves = look >= Look.Whisper && look <= Look.Shout ? look - Look.Silent : 0;
            Color color = heard ? Palette.Danger : broken ? Palette.Line : look == Look.Shout ? Palette.Warn : look == Look.OnRadio ? Palette.Action
                : look == Look.Waiting || look == Look.Radio ? Palette.Text2 : Palette.Text;
            _icon.Set(heard ? Icon.Horde : radio ? Icon.Radio : Icon.Mic, color, progress: waves / 3f, crossed: broken);
            _text.text = heard ? UiText.VoiceHeard : look == Look.Broken ? UiText.NoMicrophone : look == Look.OnRadio ? UiText.OnRadio : radio ? UiText.ByRadio
                : waves > 0 ? UiText.Loudness[waves] : "";
            UiKit.Show(_team, team != Team.Deaf && !heard && !broken);
            StyleColor lit = team == Team.Hears ? Palette.Action : new StyleColor(StyleKeyword.Null);
            _team.style.color = _team.style.borderLeftColor = _team.style.borderRightColor = _team.style.borderTopColor = _team.style.borderBottomColor = lit;
            style.borderLeftColor = heard ? Palette.Danger : Color.clear;
            style.minWidth = look == Look.StillBroken ? 0f : Width;
        }
    }
}
