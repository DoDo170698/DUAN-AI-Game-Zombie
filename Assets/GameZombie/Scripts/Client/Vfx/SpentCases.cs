using GameZombie.Host;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>Empty cases: a small fixed pool with its own simple flight and bounce, drawn instanced.</summary>
    internal sealed class SpentCases
    {
        private struct Case { public Vector3 Position, Speed, Spin; public Quaternion Rotation; public float Floor, Radius; public bool Resting, Shell, Used; }

        private readonly Case[] _cases;
        private readonly Matrix4x4[] _brass, _shells;
        private readonly Mesh _brassMesh, _shellMesh;
        private readonly Material _brassMaterial, _shellMaterial;
        private int _next;

        public SpentCases(int capacity, Mesh brass, Material brassMaterial, Mesh shell, Material shellMaterial)
        {
            _cases = new Case[capacity];
            _brass = new Matrix4x4[capacity];
            _shells = new Matrix4x4[capacity];
            _brassMesh = brass;
            _brassMaterial = brassMaterial;
            _shellMesh = shell;
            _shellMaterial = shellMaterial;
        }

        public void Throw(Vector3 from, Vector3 speed, Quaternion rotation, bool shell)
        {
            // One ray where it will about land; a case never needs more than that.
            Vector3 landing = from + new Vector3(speed.x, 0f, speed.z) * 0.45f;
            float floor = Physics.Raycast(landing, Vector3.down, out RaycastHit hit, 4f, GameLayers.WorldMask) ? hit.point.y : from.y - 1.6f;
            _cases[_next] = new Case
            {
                Position = from, Speed = speed, Rotation = rotation, Floor = floor, Shell = shell, Radius = shell ? 0.01f : 0.005f, Used = true,
                Spin = new Vector3(Random.Range(-900f, 900f), Random.Range(-500f, 500f), Random.Range(-900f, 900f))
            };
            _next = (_next + 1) % _cases.Length;
        }

        public void Draw(float dt)
        {
            int brass = 0, shells = 0;
            for (int i = 0; i < _cases.Length; i++)
            {
                ref Case c = ref _cases[i];
                if (!c.Used) continue;
                if (!c.Resting) Fly(ref c, dt);
                Matrix4x4 at = Matrix4x4.TRS(c.Position, c.Rotation, Vector3.one);
                if (c.Shell) _shells[shells++] = at;
                else _brass[brass++] = at;
            }
            Draw(_brassMesh, _brassMaterial, _brass, brass);
            Draw(_shellMesh, _shellMaterial, _shells, shells);
        }

        private static void Fly(ref Case c, float dt)
        {
            c.Speed += Physics.gravity * dt;
            c.Position += c.Speed * dt;
            c.Rotation = Quaternion.Normalize(Quaternion.Euler(c.Spin * dt) * c.Rotation);
            if (c.Position.y > c.Floor + c.Radius || c.Speed.y > 0f) return;
            c.Position.y = c.Floor + c.Radius;
            c.Speed = new Vector3(c.Speed.x * 0.5f, -c.Speed.y * 0.32f, c.Speed.z * 0.5f);
            c.Spin *= 0.55f;
            if (c.Speed.y > 0.35f) return;
            c.Resting = true;
            // It lies on its side.
            Vector3 along = Vector3.ProjectOnPlane(c.Rotation * Vector3.forward, Vector3.up);
            c.Rotation = Quaternion.LookRotation(along.sqrMagnitude > 0.01f ? along : Vector3.forward);
        }

        private static void Draw(Mesh mesh, Material material, Matrix4x4[] at, int count)
        {
            if (count == 0) return;
            var parameters = new RenderParams(material) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 1000f), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
            Graphics.RenderMeshInstanced(parameters, mesh, 0, at, count);
        }
    }
}
