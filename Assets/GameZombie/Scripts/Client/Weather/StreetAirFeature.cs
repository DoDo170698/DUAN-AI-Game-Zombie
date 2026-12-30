using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// Damp air that catches light: the glow around street lamps and signs, the beams of flashlights and headlights, cut by
    /// whoever stands in them. The space before the camera is divided into cells, each asks the lamps once, and a pixel adds up
    /// the cells before it. On the tiers without this, StreetLife and the lamps of the level draw cones instead.
    /// </summary>
    public sealed class StreetAirFeature : ScriptableRendererFeature
    {
        private static readonly int OnId = Shader.PropertyToID("_GzAirOn");

        [SerializeField] private Shader _shader;
        [SerializeField] private ComputeShader _gather;
        /// <summary>Across, down and deep. Without depth the lamps only gleam on the ground.</summary>
        [SerializeField] private Vector3Int _cells = new Vector3Int(160, 90, 48);
        /// <summary>Share of the light that a metre of air throws aside.</summary>
        [SerializeField] private float _haze = 0.012f;
        /// <summary>How many lamps of the level may also gleam on the ground.</summary>
        [SerializeField] private int _lamps = StreetLamps.Most;
        [SerializeField] private Shader _castShader;
        /// <summary>How many of them throw shadows of the walkers at the same time, and how many pixels one shadow map has across.</summary>
        [SerializeField] private int _casts;
        [SerializeField] private int _castSize = 1024;

        /// <summary>Lights of this moment that the damp air and the shadows of the lamps ask about.</summary>
        internal const int MostLive = 8;
        private const float HandReach = 1.3f, OwnShare = 0.16f;

        private Material _material, _castMaterial;
        private Fill _fill;
        private LampCasts.Pass _cast;

        /// <summary>True while the air is lit here, and cones would show the same light twice.</summary>
        internal static bool Works { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Forget()
        {
            Works = false;
            Shader.SetGlobalFloat(OnId, 0f);
            StreetLamps.Forget();
            LampCasts.Forget();
        }

        public override void Create()
        {
            CoreUtils.Destroy(_material);
            _material = _shader != null ? CoreUtils.CreateEngineMaterial(_shader) : null;
            _fill = new Fill(_material, _gather, _cells, _haze) { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
            CoreUtils.Destroy(_castMaterial);
            _castMaterial = _castShader != null ? CoreUtils.CreateEngineMaterial(_castShader) : null;
            _cast = new LampCasts.Pass(_castMaterial, _casts, _castSize);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            bool game = renderingData.cameraData.cameraType == CameraType.Game && renderingData.cameraData.renderType == CameraRenderType.Base && !DepthAlone(renderingData.cameraData.camera);
            Camera camera = renderingData.cameraData.camera;
            StreetLamps.Use(camera, game ? _lamps : 0);
            // Before the air: a shadow lies on the street, not on the haze in front of it.
            if (game && LampCasts.Choose(_castMaterial != null ? _casts : 0, camera.transform.position)) renderer.EnqueuePass(_cast);
            Works = game && _cells.z > 0 && _material != null && _gather != null;
            Shader.SetGlobalFloat(OnId, Works ? 1f : 0f);
            if (!Works) return;
            _fill.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(_fill);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            CoreUtils.Destroy(_castMaterial);
        }

        /// <summary>The lights of this moment that are worth it: place in the list of URP, strength, metres from which on they show.</summary>
        internal static int Live(UniversalLightData lights, Vector3 eye, Vector4[] live)
        {
            int count = 0;
            for (int i = 0; i < lights.visibleLights.Length && count < MostLive; i++)
            {
                if (i == lights.mainLightIndex) continue;
                VisibleLight light = lights.visibleLights[i];
                if (light.lightType != LightType.Spot && light.lightType != LightType.Point || light.range < 6f) continue;
                Color shine = light.finalColor;
                if (Mathf.Max(shine.r, shine.g, shine.b) < 1.5f) continue;
                // The player looks along his own lamp: more than a drift of mist would lie over what he has to see.
                bool own = light.lightType == LightType.Spot && ((Vector3)light.localToWorldMatrix.GetColumn(3) - eye).sqrMagnitude < HandReach * HandReach;
                live[count++] = new Vector4(i > lights.mainLightIndex && lights.mainLightIndex >= 0 ? i - 1 : i, own ? OwnShare : 1f, own ? 2.5f : 0.6f, 0f);
            }
            return count;
        }

        /// <summary>The map of the roofs that keep the rain out (RoofMap) is a picture of depth alone: it has no colour to put air or mirrors into.</summary>
        internal static bool DepthAlone(Camera camera) => camera.targetTexture != null && camera.targetTexture.graphicsFormat == GraphicsFormat.None;

        /// <summary>The cells of the last frame: what flickers from frame to frame is averaged over them.</summary>
        internal sealed class Memory : CameraHistoryItem
        {
            private int _light;
            private Vector2Int _size;
            private bool _kept;

            public Matrix4x4 Before { get; private set; }
            public Matrix4x4 Now { get; private set; }
            public int Frame { get; private set; }
            public bool Known { get; private set; }
            public RTHandle LightBefore => GetPreviousFrameRT(_light);
            public RTHandle LightNow => GetCurrentFrameRT(_light);

            public override void OnCreate(BufferedRTHandleSystem owner, uint typeId)
            {
                base.OnCreate(owner, typeId);
                _light = MakeId(0);
            }

            public override void Reset()
            {
                if (_size == default) return;
                ReleaseHistoryFrameRT(_light);
                _size = default;
                Known = _kept = false;
            }

            public void Begin(Vector2Int size, Matrix4x4 view)
            {
                if (size != _size)
                {
                    Reset();
                    _size = size;
                    var light = new RenderTextureDescriptor(size.x, size.y, GraphicsFormat.R16G16B16A16_SFloat, 0);
                    AllocHistoryFrameRT(_light, 2, ref light, FilterMode.Bilinear, "_GzAirLight");
                }
                Known = _kept;
                _kept = true;
                Before = Known ? Now : view;
                Now = view;
                Frame = (Frame + 1) & 1023;
            }
        }

        private sealed class Fill : ScriptableRenderPass
        {
            private const int LightPass = 0, ShowPass = 1, Across = 8;
            private const float Far = 45f;
            private static readonly int CellsId = Shader.PropertyToID("_GzAirCells"), AtlasId = Shader.PropertyToID("_GzAirAtlas"), PastId = Shader.PropertyToID("_GzAirPast"), LiveId = Shader.PropertyToID("_GzAirLive"),
                LiveCountId = Shader.PropertyToID("_GzAirLives"), HazeId = Shader.PropertyToID("_GzAirHaze"), BeforeId = Shader.PropertyToID("_GzAirBefore"), LightId = Shader.PropertyToID("_GzAirLight"),
                SumId = Shader.PropertyToID("_GzAirSum"), DepthId = Shader.PropertyToID("_GzAirDepth");
            private readonly ProfilingSampler _lightTime = new ProfilingSampler("Air Light"), _gatherTime = new ProfilingSampler("Air Gather"), _showTime = new ProfilingSampler("Air Show");
            private readonly Material _material;
            private readonly ComputeShader _gather;
            private readonly Vector3Int _cells;
            private readonly float _haze;

            private sealed class DrawData
            {
                public Material Material;
                public int Pass, Lives, TextureId;
                public Vector4 Cells, Atlas, Haze;
                public Matrix4x4 Past;
                public TextureHandle Texture, Depth;
                public readonly Vector4[] Live = new Vector4[MostLive];
                public MaterialPropertyBlock Block;
            }

            private sealed class GatherData
            {
                public ComputeShader Shader;
                public TextureHandle Light, Sum;
                public Vector4 Cells, Atlas;
            }

            public Fill(Material material, ComputeShader gather, Vector3Int cells, float haze) => (_material, _gather, _cells, _haze) = (material, gather, cells, haze);

            private static readonly BaseRenderFunc<DrawData, RasterGraphContext> s_Draw = static (d, context) =>
            {
                d.Block.Clear();
                d.Block.SetVector(CellsId, d.Cells);
                d.Block.SetVector(AtlasId, d.Atlas);
                d.Block.SetVector(HazeId, d.Haze);
                d.Block.SetMatrix(PastId, d.Past);
                d.Block.SetVectorArray(LiveId, d.Live);
                d.Block.SetFloat(LiveCountId, d.Lives);
                d.Block.SetTexture(d.TextureId, d.Texture);
                d.Block.SetTexture(DepthId, d.Depth);
                context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, d.Pass, MeshTopology.Triangles, 3, 1, d.Block);
            };

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var view = frame.Get<UniversalCameraData>();
                TextureHandle depth = resources.cameraDepthTexture;
                view.historyManager?.RequestAccess<Memory>();
                Memory memory = view.historyManager?.GetHistoryForWrite<Memory>();
                if (memory == null || !depth.IsValid()) return;
                var size = new Vector2Int(_cells.x * Across, _cells.y * ((_cells.z + Across - 1) / Across));
                memory.Begin(size, GL.GetGPUProjectionMatrix(view.camera.projectionMatrix, true) * view.GetViewMatrix());
                var cells = new Vector4(_cells.x, _cells.y, _cells.z, Across);
                var atlas = new Vector4(1f / size.x, 1f / size.y, Far, memory.Frame);
                TextureHandle before = graph.ImportTexture(memory.LightBefore), now = graph.ImportTexture(memory.LightNow);
                TextureHandle sum = graph.CreateTexture(new TextureDesc(size.x, size.y) { format = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, enableRandomWrite = true, clearBuffer = false, name = "_GzAirSum" });

                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Air Light", out DrawData data, _lightTime))
                {
                    (data.Material, data.Pass, data.Cells, data.Atlas, data.Past) = (_material, LightPass, cells, atlas, memory.Before);
                    data.Haze = new Vector4(_haze, memory.Known ? 1f : 0f, 0f, 0f);
                    (data.Texture, data.TextureId, data.Depth) = (before, BeforeId, depth);
                    data.Block ??= new MaterialPropertyBlock();
                    data.Lives = Live(frame.Get<UniversalLightData>(), view.camera.transform.position, data.Live);
                    builder.UseTexture(before);
                    builder.UseTexture(depth);
                    if (resources.additionalShadowsTexture.IsValid()) builder.UseTexture(resources.additionalShadowsTexture);
                    builder.SetRenderAttachment(now, 0, AccessFlags.WriteAll);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(s_Draw);
                }
                using (IComputeRenderGraphBuilder builder = graph.AddComputePass("Air Gather", out GatherData data, _gatherTime))
                {
                    (data.Shader, data.Light, data.Sum, data.Cells, data.Atlas) = (_gather, now, sum, cells, atlas);
                    builder.UseTexture(now);
                    builder.UseTexture(sum, AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (GatherData d, ComputeGraphContext context) =>
                    {
                        context.cmd.SetComputeVectorParam(d.Shader, CellsId, d.Cells);
                        context.cmd.SetComputeVectorParam(d.Shader, AtlasId, d.Atlas);
                        context.cmd.SetComputeTextureParam(d.Shader, 0, LightId, d.Light);
                        context.cmd.SetComputeTextureParam(d.Shader, 0, SumId, d.Sum);
                        context.cmd.DispatchCompute(d.Shader, 0, ((int)d.Cells.x + 7) / 8, ((int)d.Cells.y + 7) / 8, 1);
                    });
                }
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Air Show", out DrawData data, _showTime))
                {
                    (data.Material, data.Pass, data.Cells, data.Atlas, data.Past, data.Lives) = (_material, ShowPass, cells, atlas, memory.Before, 0);
                    (data.Texture, data.TextureId, data.Depth) = (sum, SumId, depth);
                    data.Block ??= new MaterialPropertyBlock();
                    builder.UseTexture(sum);
                    builder.UseTexture(depth);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(s_Draw);
                }
            }
        }
    }
}
