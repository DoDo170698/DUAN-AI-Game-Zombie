using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// Lamps, signs and walkers mirrored in the ground: in the whole street while it is wet, in the puddles of a dry stage.
    /// URP 17.6 has reflections of its own, but only behind a define that Unity has not released, and they would double the
    /// shader variants of every lit surface. This one costs nothing while there is no water in the picture.
    /// </summary>
    public sealed class StreetMirrorFeature : ScriptableRendererFeature
    {
        private static readonly int WeatherId = Shader.PropertyToID("_GzWeather"), OnId = Shader.PropertyToID("_GzMirrorOn");

        [SerializeField] private Shader _shader;
        [SerializeField] private int _steps = 32;

        private Material _material;
        private Pass _pass;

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
            _pass = new Pass(_material, _steps) { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            bool wet = Shader.GetGlobalVector(WeatherId).x > 0.01f, wanted = _material != null && renderingData.cameraData.cameraType == CameraType.Game && (wet || PuddlesInSight);
            Shader.SetGlobalFloat(OnId, wanted ? 1f : 0f);
            if (!wanted) return;
            _pass.Wet = wet;
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(_material);

        private sealed class Pass : ScriptableRenderPass
        {
            private const int Find = 0, DrawOut = 1, LayOver = 2;
            private static readonly int PictureId = Shader.PropertyToID("_GzPicture"), SizeId = Shader.PropertyToID("_GzMirrorSize"), WayId = Shader.PropertyToID("_GzMirrorWay"),
                SharpId = Shader.PropertyToID("_GzMirror"), SoftId = Shader.PropertyToID("_GzMirrorSoft");
            /// <summary>Of a small picture 540 lines high.</summary>
            private static readonly Vector2 s_Up = new Vector2(0f, 26f), s_Side = new Vector2(5f, 0f);

            private readonly Material _material;
            private readonly int _steps;

            public bool Wet;

            private sealed class Data
            {
                public Material Material;
                public TextureHandle From;
                public Vector4 Size, Way;
                public int Pass;
                public MaterialPropertyBlock Block;
            }

            public Pass(Material material, int steps)
            {
                _material = material;
                _steps = steps;
                profilingSampler = new ProfilingSampler("Street Mirror");
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                TextureHandle picture = resources.activeColorTexture;
                if (!picture.IsValid() || !resources.cameraNormalsTexture.IsValid() || !resources.cameraDepthTexture.IsValid()) return;
                TextureDesc whole = picture.GetDescriptor(graph);
                var small = new TextureDesc(Mathf.Max(1, whole.width / 2), Mathf.Max(1, whole.height / 2))
                {
                    format = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, clearBuffer = false, name = "_GzMirror"
                };
                var size = new Vector4(1f / small.width, 1f / small.height, _steps, 0f);
                float scale = small.height / 540f;
                TextureHandle sharp = graph.CreateTexture(small);
                small.name = "_GzMirrorHalf";
                TextureHandle half = graph.CreateTexture(small);
                small.name = "_GzMirrorSoft";
                TextureHandle soft = graph.CreateTexture(small);

                Draw(graph, resources, picture, sharp, Find, size, default, SharpId);
                Draw(graph, resources, sharp, half, DrawOut, size, s_Up * scale, 0);
                Draw(graph, resources, half, soft, DrawOut, size, s_Side * scale, SoftId);
                if (Wet) Draw(graph, resources, sharp, picture, LayOver, size, default, 0);
            }

            private void Draw(RenderGraph graph, UniversalResourceData resources, TextureHandle from, TextureHandle to, int pass, Vector4 size, Vector4 way, int global)
            {
                using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Street Mirror", out Data data, profilingSampler);
                data.Material = _material;
                data.From = from;
                data.Size = size;
                data.Way = way;
                data.Pass = pass;
                data.Block ??= new MaterialPropertyBlock();
                builder.UseTexture(from);
                builder.SetRenderAttachment(to, 0, pass == LayOver ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                if (pass != DrawOut)
                {
                    builder.UseTexture(resources.cameraDepthTexture);
                    builder.UseTexture(resources.cameraNormalsTexture);
                }
                if (pass == LayOver) builder.UseGlobalTexture(SoftId);
                if (pass == LayOver) builder.UseGlobalTexture(SharpId);
                if (global != 0)
                {
                    // The puddles of the level read it later, which the graph cannot know.
                    builder.AllowPassCulling(false);
                    builder.SetGlobalTextureAfterPass(to, global);
                }
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                {
                    d.Block.Clear();
                    d.Block.SetTexture(PictureId, d.From);
                    d.Block.SetVector(SizeId, d.Size);
                    d.Block.SetVector(WayId, d.Way);
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, d.Pass, MeshTopology.Triangles, 3, 1, d.Block);
                });
            }
        }
    }
}
