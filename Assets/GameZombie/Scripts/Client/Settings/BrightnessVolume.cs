using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// The player's brightness: 0..100 is -1..+1 EV on top of the colour grade, 50 leaves the grade alone. A volume replaces the
    /// values of those below it, so this one carries the exposure of the grade as well.
    /// </summary>
    public sealed class BrightnessVolume : MonoBehaviour
    {
        /// <summary>Exposure of the colour grade, in EV. The global profile is built with it, and no other profile may set one.</summary>
        public const float GradeExposure = 0.45f;

        private const float Priority = 20f;

        private Volume _volume;
        private VolumeProfile _profile;
        private ColorAdjustments _color;

        /// <summary>What the setting adds to the exposure of the grade, in EV.</summary>
        public float Exposure => _volume != null && _volume.enabled ? _color.postExposure.value - GradeExposure : 0f;

        public void Set(int brightness)
        {
            if (_volume == null) Create();
            _color.postExposure.value = GradeExposure + (Mathf.Clamp(brightness, 0, 100) - 50) / 50f;
            _volume.enabled = brightness != 50;
        }

        private void Create()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "Brightness";
            _color = _profile.Add<ColorAdjustments>();
            _color.postExposure.overrideState = true;
            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = Priority;
            _volume.sharedProfile = _profile;
        }

        private void OnDestroy()
        {
            if (_profile == null) return;
            Destroy(_color);
            Destroy(_profile);
        }
    }
}
