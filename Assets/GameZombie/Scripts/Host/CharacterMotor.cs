using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    /// <summary>Moves one survivor body through the physical world for the simulation.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class CharacterMotor : MonoBehaviour, ISurvivorMotor
    {
        private const float SkinWidth = 0.03f;

        private CharacterController _controller;
        private SurvivorConfig _config;
        private bool _crouched;

        public Vector3 Position => transform.position;
        public bool Grounded => _controller.isGrounded;

        internal void Configure(SurvivorConfig config)
        {
            _config = config;
            _controller = GetComponent<CharacterController>();
            _controller.radius = config.capsuleRadius;
            _controller.skinWidth = SkinWidth;
            _controller.minMoveDistance = 0f;
            _controller.slopeLimit = 45f;
            _controller.stepOffset = config.stepOffset;
            _crouched = false;
            SetHeight(config.capsuleHeight);
        }

        public void Move(Vector3 displacement) => _controller.Move(displacement);

        public bool TrySetCrouched(bool crouched)
        {
            if (crouched == _crouched) return true;
            if (!crouched && IsHeadBlocked()) return false;
            _crouched = crouched;
            SetHeight(crouched ? _config.crouchCapsuleHeight : _config.capsuleHeight);
            return true;
        }

        public void Teleport(Vector3 position)
        {
            // The controller would otherwise overwrite the new transform with its own position.
            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = true;
        }

        private bool IsHeadBlocked()
        {
            float radius = _config.capsuleRadius * 0.95f;
            Vector3 low = transform.position + Vector3.up * (_config.crouchCapsuleHeight - radius);
            Vector3 high = transform.position + Vector3.up * (_config.capsuleHeight - radius);
            return Physics.CheckCapsule(low, high, radius, GameLayers.CeilingMask, QueryTriggerInteraction.Ignore);
        }

        // The skin keeps the capsule off the floor; the offset puts the transform back at the feet.
        private void SetHeight(float height)
        {
            _controller.height = height - SkinWidth;
            _controller.center = Vector3.up * (height * 0.5f + SkinWidth);
        }
    }
}
