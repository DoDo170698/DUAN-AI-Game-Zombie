using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// The shadows of whoever walks, thrown by the lamps of the level. The light of these lamps is baked: what stands still has its
    /// shadow in the lightmaps, what moves had none. The few lamps that matter most to the walkers in sight each look at them once
    /// a frame, and GZ_LampCast.shader takes from the finished picture the light that somebody stands in front of.
    /// </summary>
    internal static class LampCasts
    {
        /// <summary>These two stand in GZ_LampCast.shader as well.</summary>
        internal const int Most = 4;
        private const float Near = 0.2f;
        /// <summary>Walkers farther from the camera throw none; seconds a shadow takes to come and go; the widest look of a lamp, in degrees.</summary>
        private const float Reach = 28f, Change = 0.35f, Widest = 140f;
        /// <summary>Weaker light is not worth a look, and a lamp that throws shadows already keeps its place against one that is hardly better.</summary>
        private const float Enough = 0.03f, Loyalty = 1.35f;

        private static readonly int ToId = Shader.PropertyToID("_GzCastTo"), InfoId = Shader.PropertyToID("_GzCastInfo"), FromId = Shader.PropertyToID("_GzCastFrom");

        /// <summary>One kind of body at one level of detail. The matrices carry its number, and its place only for Draw; see ZombieRenderer.</summary>
        private struct Crowd
        {
            public Mesh Mesh;
            public Material Material;
            public Matrix4x4[] Bodies;
            public int Count, Pass;
        }

        private sealed class Walker
        {
            public Transform Root;
            public Renderer[] Parts;
            public int[] Meshes;
        }

        private struct Place
        {
            public int Lamp;
            public float Share;
            public bool Stays;
        }

        private static readonly List<Crowd> s_Crowds = new List<Crowd>();
        private static readonly List<Walker> s_Walkers = new List<Walker>();
        /// <summary>Chests of everybody near, and how much each of them counts.</summary>
        private static readonly List<Vector4> s_Horde = new List<Vector4>(), s_Everybody = new List<Vector4>();
        private static readonly Place[] s_Places = new Place[Most];
        private static readonly int[] s_Best = new int[Most];
        private static readonly float[] s_Weights = new float[StreetLamps.Most];
        private static readonly Matrix4x4[] s_To = new Matrix4x4[Most], s_From = new Matrix4x4[Most];
        private static readonly Vector4[] s_Info = new Vector4[Most];
        /// <summary>As many as Unity draws at once.</summary>
        private static readonly Matrix4x4[] s_Near = new Matrix4x4[1023];

        /// <summary>False on a tier without them: then nobody needs to say where he walks.</summary>
        internal static bool Wanted { get; private set; }

        internal static void Forget()
        {
            Wanted = false;
            s_Crowds.Clear();
            s_Horde.Clear();
            System.Array.Clear(s_Places, 0, Most);
        }

        /// <summary>From here on the horde of this frame.</summary>
        internal static void BeginHorde()
        {
            s_Crowds.Clear();
            s_Horde.Clear();
        }

        internal static void AddBody(Vector3 feet, float weight) => s_Horde.Add(new Vector4(feet.x, feet.y + 1.1f, feet.z, weight));

        internal static void AddCrowd(Mesh mesh, Material material, int pass, Matrix4x4[] bodies, int count)
        {
            if (count > 0 && pass >= 0 && mesh != null) s_Crowds.Add(new Crowd { Mesh = mesh, Material = material, Pass = pass, Bodies = bodies, Count = count });
        }

        /// <summary>Somebody with bones of his own, and everything he may carry.</summary>
        internal static void Enter(Transform root)
        {
            Leave(root);
            var parts = new List<Renderer>();
            var meshes = new List<int>();
            foreach (Renderer part in root.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part is MeshRenderer && part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null || part.sharedMaterial == null || part.sharedMaterial.renderQueue > (int)RenderQueue.GeometryLast) continue;
                parts.Add(part);
                meshes.Add(mesh.subMeshCount);
            }
            s_Walkers.Add(new Walker { Root = root, Parts = parts.ToArray(), Meshes = meshes.ToArray() });
        }

        internal static void Leave(Transform root)
        {
            for (int i = s_Walkers.Count - 1; i >= 0; i--)
                if (s_Walkers[i].Root == null || s_Walkers[i].Root == root) s_Walkers.RemoveAt(i);
        }

        /// <summary>Which lamps look this time. False if there is nothing to see. After StreetLamps has chosen its own.</summary>
        internal static bool Choose(int most, Vector3 eye)
        {
            most = Mathf.Min(most, Most);
            Wanted = most > 0;
            if (most == 0) return false;
            // A picture taken in the Editor has no frames in which a shadow could come slowly.
            bool moving = Application.isPlaying;
            if (!moving || Time.frameCount % 4 == 0) Weigh(most, eye);
            float step = moving ? Time.unscaledDeltaTime / Change : 1f;
            bool any = false;
            for (int i = 0; i < Most; i++)
            {
                ref Place place = ref s_Places[i];
                place.Share = Mathf.Clamp01(place.Share + (place.Stays ? step : -step));
                int row = place.Share > 0f ? StreetLamps.RowOf(place.Lamp) : -1;
                s_Info[i] = new Vector4(row, place.Share * place.Share * (3f - 2f * place.Share), 0f, 1f);
                if (row < 0) continue;
                any = true;
                LookFrom(i, place.Lamp);
            }
            if (!any) return false;
            Shader.SetGlobalMatrixArray(ToId, s_To);
            Shader.SetGlobalVectorArray(InfoId, s_Info);
            return true;
        }

        /// <summary>The lamps that give the most light to the most people, those near the camera first.</summary>
        private static void Weigh(int most, Vector3 eye)
        {
            s_Everybody.Clear();
            foreach (Vector4 body in s_Horde) Count(body, body.w, eye);
            foreach (Walker walker in s_Walkers)
                if (walker.Root != null && walker.Root.gameObject.activeInHierarchy) Count(walker.Root.position + Vector3.up * 1.1f, 1.5f, eye);

            int lamps = StreetLamps.Count;
            for (int i = 0; i < lamps; i++)
            {
                int lamp = StreetLamps.LampOf(i);
                float sum = 0f;
                foreach (Vector4 body in s_Everybody) sum += StreetLamps.Light(lamp, body) * body.w;
                s_Weights[i] = PlaceOf(lamp) >= 0 ? sum * Loyalty : sum;
            }
            for (int n = 0; n < Most; n++)
            {
                int best = -1;
                for (int i = 0; n < most && i < lamps; i++)
                    if (s_Weights[i] > Enough && (best < 0 || s_Weights[i] > s_Weights[best])) best = i;
                s_Best[n] = best < 0 ? -1 : StreetLamps.LampOf(best);
                if (best >= 0) s_Weights[best] = 0f;
            }
            for (int i = 0; i < Most; i++) s_Places[i].Stays = s_Places[i].Share > 0f && System.Array.IndexOf(s_Best, s_Places[i].Lamp) >= 0;
            foreach (int lamp in s_Best)
            {
                if (lamp < 0 || PlaceOf(lamp) >= 0) continue;
                // One that is still fading first has to be gone.
                for (int i = 0; i < most; i++)
                {
                    if (s_Places[i].Share > 0f || s_Places[i].Stays) continue;
                    s_Places[i] = new Place { Lamp = lamp, Stays = true };
                    break;
                }
            }
        }

        private static void Count(Vector3 chest, float weight, Vector3 eye)
        {
            float square = (chest - eye).sqrMagnitude;
            if (square < Reach * Reach) s_Everybody.Add(new Vector4(chest.x, chest.y, chest.z, weight / (1f + square / 64f)));
        }

        private static int PlaceOf(int lamp)
        {
            for (int i = 0; i < Most; i++) if ((s_Places[i].Share > 0f || s_Places[i].Stays) && s_Places[i].Lamp == lamp) return i;
            return -1;
        }

        private static void LookFrom(int slot, int lamp)
        {
            StreetLamps.Aim(lamp, out Vector3 at, out Vector3 way, out float angle, out float range);
            angle = Mathf.Min(angle, Widest);
            Quaternion turn = Quaternion.LookRotation(way, Mathf.Abs(way.y) > 0.95f ? Vector3.forward : Vector3.up);
            Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(at, turn, Vector3.one).inverse, lens = Matrix4x4.Perspective(angle, 1f, Near, range);
            // Drawn with the depth and the upside down of the graphics card, read with x and y from the lower left corner.
            Matrix4x4 drawn = GL.GetGPUProjectionMatrix(lens, true) * view, plain = lens * view, to = Matrix4x4.identity;
            Vector4 w = plain.GetRow(3);
            to.SetRow(0, (plain.GetRow(0) + w) * 0.5f);
            to.SetRow(1, (plain.GetRow(1) + w) * 0.5f);
            to.SetRow(2, drawn.GetRow(2));
            to.SetRow(3, w);
            s_From[slot] = drawn;
            s_To[slot] = to;
            s_Info[slot].z = 0.5f / Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad);
            s_Info[slot].w = range;
        }

        private static void Draw(RasterCommandBuffer cmd, int slot, Material plain)
        {
            StreetLamps.Aim(s_Places[slot].Lamp, out Vector3 at, out Vector3 _, out float _, out float range);
            cmd.SetGlobalMatrix(FromId, s_From[slot]);
            // A big one with his cart reaches farther than his feet.
            float reach = (range + 3f) * (range + 3f);
            foreach (Crowd crowd in s_Crowds)
            {
                int near = 0;
                for (int i = 0; i < crowd.Count && near < s_Near.Length; i++)
                {
                    Matrix4x4 body = crowd.Bodies[i];
                    if ((new Vector3(body.m03, body.m13, body.m23) - at).sqrMagnitude < reach) s_Near[near++] = body;
                }
                if (near > 0) cmd.DrawMeshInstanced(crowd.Mesh, 0, crowd.Material, crowd.Pass, s_Near, near);
            }
            foreach (Walker walker in s_Walkers)
            {
                if (walker.Root == null || (walker.Root.position - at).sqrMagnitude > (range + 2f) * (range + 2f)) continue;
                for (int i = 0; i < walker.Parts.Length; i++)
                {
                    Renderer part = walker.Parts[i];
                    if (part == null || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                    for (int mesh = 0; mesh < walker.Meshes[i]; mesh++) cmd.DrawRenderer(part, plain, mesh, Pass.Cast);
                }
            }
        }

        /// <summary>First every lamp takes its picture of the walkers, side by side in one map of depths; then the street is shaded.</summary>
        internal sealed class Pass : ScriptableRenderPass
        {
            /// <summary>The passes of GZ_LampCast.shader.</summary>
            internal const int Cast = 0, Shade = 1;
            private static readonly int CastsId = Shader.PropertyToID("_GzLampCasts"), MapId = Shader.PropertyToID("_GzCastMap"), DepthId = Shader.PropertyToID("_GzCastDepth"), NormalsId = Shader.PropertyToID("_GzCastNormals"),
                LiveId = Shader.PropertyToID("_GzCastLive");
            private readonly ProfilingSampler _castTime = new ProfilingSampler("Lamp Cast"), _shadeTime = new ProfilingSampler("Lamp Shade");
            private readonly Material _material;
            private readonly int _places, _size;

            private sealed class CastData
            {
                public Material Material;
                public int Places, Size;
            }

            private sealed class ShadeData
            {
                public Material Material;
                public TextureHandle Casts, Depth, Normals;
                public Vector4 Map;
                public readonly Vector4[] Live = new Vector4[StreetAirFeature.MostLive];
                public MaterialPropertyBlock Block;
            }

            /// <param name="places">How many lamps look at the same time.</param>
            /// <param name="size">Pixels of one look, across and down.</param>
            public Pass(Material material, int places, int size)
            {
                (_material, _places, _size) = (material, Mathf.Min(places, Most), size);
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (!resources.cameraDepthTexture.IsValid() || !resources.cameraNormalsTexture.IsValid()) return;
                TextureHandle casts = graph.CreateTexture(new TextureDesc(_size * _places, _size)
                    { format = GraphicsFormat.D16_UNorm, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, clearBuffer = true, name = "_GzLampCasts" });

                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Lamp Cast", out CastData data, _castTime))
                {
                    (data.Material, data.Places, data.Size) = (_material, _places, _size);
                    builder.SetRenderAttachmentDepth(casts, AccessFlags.Write);
                    // Every lamp draws with a matrix of its own; the camera keeps its own.
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (CastData d, RasterGraphContext context) =>
                    {
                        context.cmd.SetGlobalDepthBias(1f, 2f);
                        for (int slot = 0; slot < d.Places; slot++)
                        {
                            if (s_Info[slot].x < 0f) continue;
                            context.cmd.SetViewport(new Rect(slot * d.Size, 0f, d.Size, d.Size));
                            Draw(context.cmd, slot, d.Material);
                        }
                        context.cmd.SetGlobalDepthBias(0f, 0f);
                    });
                }
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Lamp Shade", out ShadeData data, _shadeTime))
                {
                    (data.Material, data.Casts, data.Depth, data.Normals) = (_material, casts, resources.cameraDepthTexture, resources.cameraNormalsTexture);
                    data.Block ??= new MaterialPropertyBlock();
                    int lights = StreetAirFeature.Live(frame.Get<UniversalLightData>(), frame.Get<UniversalCameraData>().camera.transform.position, data.Live);
                    data.Map = new Vector4(_places, 1f / _size, Time.frameCount & 63, lights);
                    builder.UseTexture(casts);
                    builder.UseTexture(data.Depth);
                    builder.UseTexture(data.Normals);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (ShadeData d, RasterGraphContext context) =>
                    {
                        d.Block.Clear();
                        d.Block.SetTexture(CastsId, d.Casts);
                        d.Block.SetTexture(DepthId, d.Depth);
                        d.Block.SetTexture(NormalsId, d.Normals);
                        d.Block.SetVector(MapId, d.Map);
                        d.Block.SetVectorArray(LiveId, d.Live);
                        context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, Shade, MeshTopology.Triangles, 3, 1, d.Block);
                    });
                }
            }
        }
    }
}
