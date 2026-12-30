using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// Lamps, signs and walkers mirrored in everything smooth: damp asphalt, tiles, puddles, the whole street in the rain.
    /// URP 17.6 has reflections of its own, but only behind a define that Unity has not released, and they would double the
    /// shader variants of every lit surface. Here GZ_Surface asks for the result where it adds up its light, in place of the
    /// reflection probe; where no ray met anything the probe stays.
    /// </summary>
    public sealed class StreetMirrorFeature : ScriptableRendererFeature
    {
        private static readonly int OnId = Shader.PropertyToID("_GzMirrorOn");

        [SerializeField] private Shader _shader;
        [SerializeField] private ComputeShader _depth;
        [SerializeField] private int _steps = 32;

        private Material _material;
        private Find _find;
        private Keep _keep;

        /// <summary>True while a puddle of the level may be in the picture. Set by StreetLife.</summary>
        internal static bool PuddlesInSight { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Forget()
        {
            PuddlesInSight = false;
            Shader.SetGlobalFloat(OnId, 0f);
        }

        public override void Create()
        {
            CoreUtils.Destroy(_material);
            _material = _shader != null ? CoreUtils.CreateEngineMaterial(_shader) : null;
            _find = new Find(_material, _depth, _steps) { renderPassEvent = RenderPassEvent.AfterRenderingPrePasses };
            _keep = new Keep(_material) { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            bool wanted = _material != null && _depth != null && renderingData.cameraData.cameraType == CameraType.Game && renderingData.cameraData.renderType == CameraRenderType.Base && !StreetAirFeature.DepthAlone(renderingData.cameraData.camera);
            Shader.SetGlobalFloat(OnId, wanted ? 1f : 0f);
            if (!wanted) return;
            _find.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            renderer.EnqueuePass(_find);
            renderer.EnqueuePass(_keep);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(_material);

        /// <summary>What one camera remembers of its last frame: the picture, half as large and ever softer, and what the mirror showed.</summary>
        internal sealed class Memory : CameraHistoryItem
        {
            private int _picture, _mirror;
            private Vector2Int _size;

            public Matrix4x4 Before { get; private set; }
            public Matrix4x4 Now { get; private set; }
            public int Frame { get; private set; }
            /// <summary>False in the first frame and after the window has changed its size.</summary>
            public bool Known { get; private set; }
            private bool _kept;

            public RTHandle PictureBefore => GetPreviousFrameRT(_picture);
            public RTHandle PictureNow => GetCurrentFrameRT(_picture);
            public RTHandle MirrorBefore => GetPreviousFrameRT(_mirror);
            public RTHandle MirrorNow => GetCurrentFrameRT(_mirror);

            public override void OnCreate(BufferedRTHandleSystem owner, uint typeId)
            {
                base.OnCreate(owner, typeId);
                _picture = MakeId(0);
                _mirror = MakeId(1);
            }

            public override void Reset()
            {
                if (_size == default) return;
                ReleaseHistoryFrameRT(_picture);
                ReleaseHistoryFrameRT(_mirror);
                _size = default;
                Known = _kept = false;
            }

            public void Begin(Vector2Int size, Matrix4x4 view)
            {
                if (size != _size)
                {
                    Reset();
                    _size = size;
                    var picture = new RenderTextureDescriptor(size.x, size.y, GraphicsFormat.B10G11R11_UFloatPack32, 0) { useMipMap = true, autoGenerateMips = false };
                    AllocHistoryFrameRT(_picture, 2, ref picture, FilterMode.Trilinear, "_GzPicture");
                    var mirror = new RenderTextureDescriptor(size.x, size.y, GraphicsFormat.R16G16B16A16_SFloat, 0);
                    AllocHistoryFrameRT(_mirror, 2, ref mirror, "_GzMirror");
                }
                Known = _kept;
                _kept = false;
                Before = Known ? Now : view;
                Now = view;
                Frame = (Frame + 1) & 1023;
            }

            public void Kept() => _kept = true;
        }

        private static readonly int PictureId = Shader.PropertyToID("_GzPicture"), NearId = Shader.PropertyToID("_GzNear"), FoundId = Shader.PropertyToID("_GzFound"), ReachId = Shader.PropertyToID("_GzReach"),
            BeforeId = Shader.PropertyToID("_GzBefore"), WholeId = Shader.PropertyToID("_GzWhole"), SizeId = Shader.PropertyToID("_GzMirrorSize"), RayId = Shader.PropertyToID("_GzMirrorRay"),
            PastId = Shader.PropertyToID("_GzMirrorPast"), SharpId = Shader.PropertyToID("_GzMirror"), SoftId = Shader.PropertyToID("_GzMirrorSoft");

        private const int FindPass = 0, SettlePass = 1, KeepPass = 2;

        private sealed class DrawData
        {
            public Material Material;
            public int Pass;
            public Vector4 Size, Ray;
            public Matrix4x4 Past;
            public TextureHandle A, B, C;
            public int AId, BId, CId;
            public MaterialPropertyBlock Block;
        }

        private static readonly BaseRenderFunc<DrawData, RasterGraphContext> s_Draw = static (d, context) =>
        {
            d.Block.Clear();
            d.Block.SetVector(SizeId, d.Size);
            d.Block.SetVector(RayId, d.Ray);
            d.Block.SetMatrix(PastId, d.Past);
            if (d.AId != 0) d.Block.SetTexture(d.AId, d.A);
            if (d.BId != 0) d.Block.SetTexture(d.BId, d.B);
            if (d.CId != 0) d.Block.SetTexture(d.CId, d.C);
            context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, d.Pass, MeshTopology.Triangles, 3, 1, d.Block);
        };

        /// <summary>Before anything is lit: shine of the puddles, pyramid of depths, rays, and their calm.</summary>
        private sealed class Find : ScriptableRenderPass
        {
            private const float HandReach = 0.75f;
            private static readonly ShaderTagId s_Shine = new ShaderTagId("GzShine");
            private static readonly int DepthId = Shader.PropertyToID("_GzDepth"), NearSizeId = Shader.PropertyToID("_GzNearSize"), NearFromId = Shader.PropertyToID("_GzNearFrom");
            private static readonly int[] s_Near = { Shader.PropertyToID("_GzNearA"), Shader.PropertyToID("_GzNearB"), Shader.PropertyToID("_GzNearC"), Shader.PropertyToID("_GzNearD") };
            private readonly ProfilingSampler _shineTime = new ProfilingSampler("Mirror Shine"), _depthTime = new ProfilingSampler("Mirror Depth"), _findTime = new ProfilingSampler("Mirror Find"), _settleTime = new ProfilingSampler("Mirror Settle");
            private readonly Material _material;
            private readonly ComputeShader _depth;
            private readonly int _steps;

            private sealed class ShineData { public RendererListHandle List; }

            private sealed class DepthData
            {
                public ComputeShader Shader;
                public TextureHandle Depth, Near;
                public Vector4 Size;
                public Vector2Int Groups;
            }

            public Find(Material material, ComputeShader depth, int steps) => (_material, _depth, _steps) = (material, depth, steps);

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var view = frame.Get<UniversalCameraData>();
                TextureHandle depth = resources.cameraDepthTexture, normals = resources.cameraNormalsTexture;
                view.historyManager?.RequestAccess<Memory>();
                Memory memory = view.historyManager?.GetHistoryForWrite<Memory>();
                if (memory == null || !depth.IsValid() || !normals.IsValid())
                {
                    Shader.SetGlobalFloat(OnId, 0f);
                    return;
                }
                TextureDesc whole = depth.GetDescriptor(graph);
                var size = new Vector2Int(Mathf.Max(1, whole.width / 2), Mathf.Max(1, whole.height / 2));
                Matrix4x4 lens = view.camera.projectionMatrix;
                memory.Begin(size, GL.GetGPUProjectionMatrix(lens, true) * view.GetViewMatrix());

                if (PuddlesInSight) Shine(graph, frame, normals, depth);
                TextureHandle near = Near(graph, depth, whole, size, view.camera);

                var found = new TextureDesc(size.x, size.y) { format = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, clearBuffer = false, name = "_GzFound" };
                var reach = new TextureDesc(size.x, size.y) { format = GraphicsFormat.R16_SFloat, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, clearBuffer = false, name = "_GzReach" };
                TextureHandle rays = graph.CreateTexture(found), lengths = graph.CreateTexture(reach);
                TextureHandle before = graph.ImportTexture(memory.MirrorBefore), now = graph.ImportTexture(memory.MirrorNow), picture = graph.ImportTexture(memory.PictureBefore);
                var small = new Vector4(size.x, size.y, 1f / size.x, 1f / size.y);
                var ray = new Vector4(_steps, memory.Frame, memory.Known ? 1f : 0f, 2f / (Mathf.Abs(lens.m11) * size.y));

                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Mirror Find", out DrawData data, _findTime))
                {
                    Fill(data, FindPass, small, ray, memory.Before);
                    (data.A, data.AId, data.B, data.BId, data.CId) = (picture, PictureId, near, NearId, 0);
                    builder.UseTexture(picture);
                    builder.UseTexture(near);
                    builder.UseTexture(depth);
                    builder.UseTexture(normals);
                    builder.SetRenderAttachment(rays, 0, AccessFlags.WriteAll);
                    builder.SetRenderAttachment(lengths, 1, AccessFlags.WriteAll);
                    builder.SetRenderFunc(s_Draw);
                }
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Mirror Settle", out DrawData data, _settleTime))
                {
                    Fill(data, SettlePass, small, ray, memory.Before);
                    (data.A, data.AId, data.B, data.BId, data.C, data.CId) = (rays, FoundId, lengths, ReachId, before, BeforeId);
                    builder.UseTexture(rays);
                    builder.UseTexture(lengths);
                    builder.UseTexture(before);
                    builder.UseTexture(depth);
                    builder.UseTexture(normals);
                    builder.SetRenderAttachment(now, 0, AccessFlags.WriteAll);
                    // Read later by everything that is lit, which the graph cannot know.
                    builder.AllowPassCulling(false);
                    builder.SetGlobalTextureAfterPass(now, SharpId);
                    builder.SetGlobalTextureAfterPass(now, SoftId);
                    builder.SetRenderFunc(s_Draw);
                }
            }

            private void Fill(DrawData data, int pass, Vector4 size, Vector4 ray, Matrix4x4 past)
            {
                (data.Material, data.Pass, data.Size, data.Ray, data.Past) = (_material, pass, size, ray, past);
                data.Block ??= new MaterialPropertyBlock();
            }

            /// <summary>Puddles are drawn last, but rays have to know their still water now.</summary>
            private void Shine(RenderGraph graph, ContextContainer frame, TextureHandle normals, TextureHandle depth)
            {
                DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(s_Shine, frame.Get<UniversalRenderingData>(), frame.Get<UniversalCameraData>(), frame.Get<UniversalLightData>(), SortingCriteria.CommonTransparent);
                var list = new RendererListParams(frame.Get<UniversalRenderingData>().cullResults, drawing, new FilteringSettings(RenderQueueRange.all));
                using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Mirror Shine", out ShineData data, _shineTime);
                data.List = graph.CreateRendererList(list);
                builder.UseRendererList(data.List);
                builder.UseTexture(depth);
                builder.SetRenderAttachment(normals, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (ShineData d, RasterGraphContext context) => context.cmd.DrawRendererList(d.List));
            }

            private TextureHandle Near(RenderGraph graph, TextureHandle depth, TextureDesc whole, Vector2Int size, Camera camera)
            {
                // Whole squares of the coarsest level, so that no pixel at the edge is left out.
                var pyramid = new TextureDesc((size.x + 63) / 64 * 64, (size.y + 63) / 64 * 64)
                {
                    format = GraphicsFormat.R32_SFloat, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, useMipMap = true, autoGenerateMips = false, enableRandomWrite = true, clearBuffer = false, name = "_GzNear"
                };
                TextureHandle near = graph.CreateTexture(pyramid);
                using IComputeRenderGraphBuilder builder = graph.AddComputePass("Mirror Depth", out DepthData data, _depthTime);
                float n = camera.nearClipPlane, f = camera.farClipPlane;
                // Depth of something at arm's length, as the depth buffer counts: 1 near, 0 far.
                float hands = Mathf.Clamp01(n * (f - HandReach) / (HandReach * (f - n)));
                (data.Shader, data.Depth, data.Near, data.Size) = (_depth, depth, near, new Vector4(whole.width - 1, whole.height - 1, hands, 0f));
                data.Groups = new Vector2Int(pyramid.width / 8, pyramid.height / 8);
                builder.UseTexture(depth);
                builder.UseTexture(near, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (DepthData d, ComputeGraphContext context) =>
                {
                    ComputeCommandBuffer cmd = context.cmd;
                    cmd.SetComputeVectorParam(d.Shader, NearSizeId, d.Size);
                    cmd.SetComputeTextureParam(d.Shader, 0, DepthId, d.Depth);
                    for (int i = 0; i < 4; i++) cmd.SetComputeTextureParam(d.Shader, 0, s_Near[i], d.Near, i);
                    cmd.DispatchCompute(d.Shader, 0, d.Groups.x, d.Groups.y, 1);
                    cmd.SetComputeTextureParam(d.Shader, 1, NearFromId, d.Near, 3);
                    for (int i = 0; i < 3; i++) cmd.SetComputeTextureParam(d.Shader, 1, s_Near[i], d.Near, i + 4);
                    cmd.DispatchCompute(d.Shader, 1, d.Groups.x / 8, d.Groups.y / 8, 1);
                });
                return near;
            }
        }

        /// <summary>After everything is drawn, haze and signs too: the picture for the rays of the next frame.</summary>
        private sealed class Keep : ScriptableRenderPass
        {
            private readonly ProfilingSampler _keepTime = new ProfilingSampler("Mirror Keep"), _softTime = new ProfilingSampler("Mirror Soften");
            private readonly Material _material;

            private sealed class SoftData { public TextureHandle Picture; }

            public Keep(Material material) => _material = material;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                TextureHandle whole = frame.Get<UniversalResourceData>().activeColorTexture;
                Memory memory = frame.Get<UniversalCameraData>().historyManager?.GetHistoryForWrite<Memory>();
                if (memory?.PictureNow == null || !whole.IsValid()) return;
                TextureHandle picture = graph.ImportTexture(memory.PictureNow);
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Mirror Keep", out DrawData data, _keepTime))
                {
                    RenderTexture target = memory.PictureNow.rt;
                    (data.Material, data.Pass, data.Size) = (_material, KeepPass, new Vector4(target.width, target.height, 1f / target.width, 1f / target.height));
                    data.Block ??= new MaterialPropertyBlock();
                    (data.A, data.AId, data.BId, data.CId) = (whole, WholeId, 0, 0);
                    builder.UseTexture(whole);
                    builder.SetRenderAttachment(picture, 0, AccessFlags.WriteAll);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(s_Draw);
                }
                using (IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Mirror Soften", out SoftData data, _softTime))
                {
                    data.Picture = picture;
                    builder.UseTexture(picture, AccessFlags.ReadWrite);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (SoftData d, UnsafeGraphContext context) => CommandBufferHelpers.GetNativeCommandBuffer(context.cmd).GenerateMips(d.Picture));
                }
                memory.Kept();
            }
        }
    }
}
