using System;
using System.Collections.Generic;
using GameZombie.Host;
using GameZombie.Sim;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// How high the highest thing is over every spot of the level, seen once from above when the scene starts. Rain asks it on
    /// the graphics card; this class keeps a copy for the few questions of the processor and to find the edges of the roofs.
    /// </summary>
    internal sealed class RoofMap
    {
        private const int Longest = 2048, MostRuns = 2600;
        private const float Finest = 0.08f, Margin = 18f, Top = 30f, Bottom = -4f, LowestRoof = 1.9f, HighestRoof = 7.5f, Drop = 1.2f;
        private static readonly int RoofsId = Shader.PropertyToID("_GzRoofs"), AreaId = Shader.PropertyToID("_GzRoofArea"),
            DepthId = Shader.PropertyToID("_GzDepthFromAbove"), RangeId = Shader.PropertyToID("_GzDepthRange");

        private readonly RenderTexture _map;
        private readonly Rect _area;
        private readonly int _width, _height;
        private ushort[] _heights;

        public RoofMap(LevelDefinition level, Material rain)
        {
            _area = AreaOf(level);
            float cell = Mathf.Max(Finest, Mathf.Max(_area.width, _area.height) / Longest);
            _width = Mathf.CeilToInt(_area.width / cell);
            _height = Mathf.CeilToInt(_area.height / cell);
            _map = new RenderTexture(_width, _height, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear) { name = "Roofs", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _map.Create();
            Look(rain);
        }

        /// <summary>Raised once, when the picture has come back from the graphics card: where water runs off, xz beside the roof, y its edge.</summary>
        public event Action<List<Vector3>> EdgesFound;

        public void Use()
        {
            Shader.SetGlobalTexture(RoofsId, _map);
            Shader.SetGlobalVector(AreaId, new Vector4(_area.xMin, _area.yMin, 1f / _area.width, 1f / _area.height));
        }

        public void Release()
        {
            EdgesFound = null;
            _map.Release();
            UnityEngine.Object.Destroy(_map);
        }

        /// <summary>False until the map has come back: better a dry gun for a moment than a wet one in a house.</summary>
        public bool IsOpen(Vector3 at)
        {
            if (_heights == null) return false;
            int x = Mathf.FloorToInt((at.x - _area.xMin) / _area.width * _width), z = Mathf.FloorToInt((at.z - _area.yMin) / _area.height * _height);
            return x < 0 || z < 0 || x >= _width || z >= _height || Mathf.HalfToFloat(_heights[z * _width + x]) < at.y + 0.25f;
        }

        internal static Rect AreaOf(LevelDefinition level)
        {
            bool any = false;
            Rect area = default;
            void Add(Vector3 at)
            {
                area = any ? Rect.MinMaxRect(Mathf.Min(area.xMin, at.x), Mathf.Min(area.yMin, at.z), Mathf.Max(area.xMax, at.x), Mathf.Max(area.yMax, at.z)) : new Rect(at.x, at.z, 0f, 0f);
                any = true;
            }
            if (level != null)
            {
                foreach (SpawnPose spawn in level.SurvivorSpawns) Add(spawn.Position);
                foreach (RouteNode node in level.Route) Add(node.Position);
                foreach (ZombieSpawnPoint spawn in level.ZombieSpawns) Add(spawn.Position);
            }
            if (!any) area = new Rect(-40f, -40f, 80f, 80f);
            return Rect.MinMaxRect(area.xMin - Margin, area.yMin - Margin, area.xMax + Margin, area.yMax + Margin);
        }

        private void Look(Material rain)
        {
            var depth = new RenderTexture(_width, _height, 32, RenderTextureFormat.Depth) { name = "Depth from above", filterMode = FilterMode.Point };
            var camera = new GameObject("Rain Map Camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.SetPositionAndRotation(new Vector3(_area.center.x, Top, _area.center.y), Quaternion.Euler(90f, 0f, 0f));
            camera.orthographic = true;
            camera.orthographicSize = _area.height * 0.5f;
            camera.aspect = _area.width / _area.height;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = Top - Bottom;
            camera.clearFlags = CameraClearFlags.Depth;
            // People and what they carry move; the rest is the level.
            camera.cullingMask = ~(1 << GameLayers.Survivor | 1 << GameLayers.ViewModel | 1 << GameLayers.Interactable | 1 << 5);
            camera.targetTexture = depth;
            UniversalAdditionalCameraData extra = camera.GetUniversalAdditionalCameraData();
            extra.renderShadows = false;
            extra.renderPostProcessing = false;
            camera.Render();
            camera.targetTexture = null;

            rain.SetTexture(DepthId, depth);
            float near = Top - camera.nearClipPlane, far = Top - camera.farClipPlane;
            rain.SetVector(RangeId, SystemInfo.usesReversedZBuffer ? new Vector4(far, near) : new Vector4(near, far));
            var commands = new CommandBuffer { name = "Roofs" };
            commands.SetRenderTarget(_map);
            commands.DrawProcedural(Matrix4x4.identity, rain, rain.FindPass("Roofs"), MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(commands);
            commands.Release();
            rain.SetTexture(DepthId, null);
            depth.Release();
            UnityEngine.Object.Destroy(depth);
            UnityEngine.Object.Destroy(camera.gameObject);
            AsyncGPUReadback.Request(_map, 0, Read);
        }

        private void Read(AsyncGPUReadbackRequest request)
        {
            // The match may have ended in the meantime.
            if (request.hasError || _map == null || EdgesFound == null) return;
            NativeArray<ushort> data = request.GetData<ushort>();
            if (data.Length != _width * _height) return;
            _heights = data.ToArray();
            EdgesFound(Edges(_heights, _width, _height, _area, MostRuns));
        }

        /// <summary>Every place where a roof ends over lower ground. Awnings and tin eaves, not the walls of tall houses.</summary>
        internal static List<Vector3> Edges(ushort[] heights, int width, int height, Rect area, int most)
        {
            var found = new List<Vector3>();
            float cell = area.width / width;
            int apart = Mathf.Max(1, Mathf.RoundToInt(0.16f / cell)), beside = Mathf.Max(1, Mathf.RoundToInt(0.08f / cell));
            var random = new System.Random(77);
            for (int z = beside; z < height - beside; z++)
                for (int x = beside; x < width - beside; x++)
                {
                    float roof = Mathf.HalfToFloat(heights[z * width + x]);
                    if (roof < LowestRoof || roof > HighestRoof) continue;
                    for (int way = 0; way < 4; way++)
                    {
                        int dx = way == 0 ? 1 : way == 1 ? -1 : 0, dz = way == 2 ? 1 : way == 3 ? -1 : 0;
                        // One run every few cells along the edge.
                        if ((dx != 0 ? z : x) % apart != 0) continue;
                        if (roof - Mathf.HalfToFloat(heights[(z + dz) * width + x + dx]) < Drop || roof - Mathf.HalfToFloat(heights[(z + dz * beside) * width + x + dx * beside]) < Drop) continue;
                        // A wire or a lamp has nothing behind its edge.
                        if (Mathf.Abs(roof - Mathf.HalfToFloat(heights[(z - dz * beside) * width + x - dx * beside])) > 0.3f) continue;
                        found.Add(new Vector3(area.xMin + (x + 0.5f + dx * beside) * cell, roof, area.yMin + (z + 0.5f + dz * beside) * cell));
                    }
                }
            // Too many: thin them out evenly instead of leaving one end of the street dry.
            for (int i = found.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (found[i], found[j]) = (found[j], found[i]);
            }
            if (found.Count > most) found.RemoveRange(most, found.Count - most);
            return found;
        }
    }
}
