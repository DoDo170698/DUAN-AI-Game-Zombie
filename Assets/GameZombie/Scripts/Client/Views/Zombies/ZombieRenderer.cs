using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>
    /// Draws the horde and its corpses instanced: one compute dispatch poses every bone, then one batch per body, LOD and
    /// purpose. Bodies outside the view are skipped here because Unity culls an instanced batch only as a whole.
    /// </summary>
    public sealed class ZombieRenderer : MonoBehaviour
    {
        private const int LodCount = 4;
        private const float BodyRadius = 1.3f;
        /// <summary>Budget of the horde with everything it wears (07-rendering-plan.md). What is worn is drawn last and gives way first.</summary>
        internal const int MaxDrawCalls = 110;
        // Depth, movement and colour.
        private const int CameraPasses = 3;
        private static readonly int PaletteId = Shader.PropertyToID("_ZombiePalette"), PreviousId = Shader.PropertyToID("_ZombiePalettePrevious"),
            LooksId = Shader.PropertyToID("_ZombieLooks"), BonesId = Shader.PropertyToID("_ZombieBoneCount");

        /// <summary>The pass of GZ_ZombieLit that a lamp draws, see LampCasts.</summary>
        private const string CastPass = "LampCast";

        // Field names are Unity's: RenderMeshInstanced finds them by name.
        private struct Instance { public Matrix4x4 objectToWorld, prevObjectToWorld; }

        [SerializeField] private MatchRunner _runner;
        [SerializeField] private Camera _camera;
        [SerializeField] private GameFeelConfigAsset _feelAsset;
        [SerializeField] private ComputeShader _paletteShader;
        [Tooltip("One per body, in the order of _materials.")]
        [SerializeField] private ZombieAnimationAsset[] _assets = Array.Empty<ZombieAnimationAsset>();
        [SerializeField] private Material[] _materials = Array.Empty<Material>();
        [Tooltip("Zombies beyond this distance cast no shadow; closer ones cast it even from outside the view.")]
        [SerializeField] private float _shadowDistance = 30f;

        private readonly Plane[] _planes = new Plane[6];
        private ZombieAnimator _animator;
        // The ordinary bodies, then the special ones.
        private ZombieAnimationAsset[] _bodies;
        private Material[] _bodyMaterials;
        private SpecialProps _props;
        private ContactShadows _shadows;
        private BossStage _boss;
        private GraphicsBuffer _rows, _parts, _flinches, _poses, _looks, _palette, _previous;
        // Per body and LOD: first the batches the camera sees, then those that only cast shadows.
        private Instance[][] _instances;
        private int[] _counts;
        // Those that cast shadows once more, as lamps want them; half as many batches.
        private Matrix4x4[][] _casts;
        private int[] _castPasses;
        // Per piece and level, in the same way. One mesh holds the piece as it fits each of the bodies; the shader drops the others.
        private Mesh[] _wornMeshes;
        private Instance[][] _worn;
        private int[] _wornCounts;
        private Matrix4x4[][] _wornCasts;
        private readonly Matrix4x4[] _cartCast = new Matrix4x4[1];
        private readonly Instance[] _cartInstance = new Instance[1];
        private float[] _distances;
        private int[] _order;
        private byte[] _lods;
        private int _boneCount;
        private int _hardSlot = -1;
        private Vector3 _hardPoint;

        /// <summary>"Reduce flashes": strength of the flash on a hit zombie, 0 to 1.</summary>
        public float FlashScale { get; set; } = 1f;
        /// <summary>"Reduce gore": share of the blood and wounds shown on the bodies, 0 to 1.</summary>
        public float BloodScale { get; set; } = 1f;

        /// <summary>Of the last frame: bodies and what they wear, in all passes.</summary>
        internal int DrawCalls { get; private set; }

        /// <summary>For measuring and comparing.</summary>
        internal bool ShowContactShadows { get; set; } = true;
        internal ContactShadows ContactShadows => _shadows;
        /// <summary>Null before the first picture.</summary>
        internal ZombieAnimator Animator => _animator;
        internal BossStage Boss => _boss;

        /// <summary>For the view that measures with as many dead as the game can show.</summary>
        internal bool KeepCorpses { get; set; }
        internal int CorpseCount => _animator == null ? 0 : _animator.CorpseCount;

        /// <summary>For measuring what the hats and masks cost.</summary>
        internal bool ShowHeadwear { get; set; } = true;

        /// <summary>False in a scene from before the bodies had assets of their own: it must be built again.</summary>
        internal bool IsWired => _assets.Length > 0 && _materials.Length == _assets.Length && _assets.All(asset => asset != null) && _materials.All(material => material != null);

        private void OnEnable() => _runner.GameplayEventRaised += OnGameplayEvent;
        private void OnDisable() => _runner.GameplayEventRaised -= OnGameplayEvent;

        private void OnDestroy()
        {
            _rows?.Dispose();
            _parts?.Dispose();
            _flinches?.Dispose();
            _poses?.Dispose();
            _looks?.Dispose();
            _palette?.Dispose();
            _previous?.Dispose();
            _shadows?.Release();
            _props?.Release();
            _boss?.Release();
            if (_wornMeshes != null) foreach (Mesh mesh in _wornMeshes) Destroy(mesh);
        }

        private void OnGameplayEvent(GameplayEvent e)
        {
            if (_animator == null) return;
            _boss?.OnEvent(e);
            bool basket = e.Param == (byte)SpecialKind.Porter;
            if (e.Type == GameplayEventType.SpecialPartHit)
            {
                (_hardSlot, _hardPoint) = (e.TargetId, e.Position);
                if (basket) _props?.KnockBasket(e.TargetId, e.Param2, e.Direction);
                // Off a helmet: the head is knocked back, but no flash says that it hurt.
                else _animator.Jolt(e.TargetId, e.Direction, e.Param == (byte)SpecialKind.Helmet);
            }
            if (e.Type == GameplayEventType.ZombieHit && (e.TargetId != _hardSlot || e.Position != _hardPoint)) _animator.Hit(e);
            if (e.Type == GameplayEventType.Shoved) _animator.Shoved(e.Position);
            if (e.Type == GameplayEventType.SpecialPartBroken)
            {
                _animator.Jolt(e.TargetId, e.Direction);
                if (e.Param == (byte)SpecialKind.Helmet) _props?.KnockOffHelmet(_animator, e.TargetId, e.Direction);
                if (e.Param == (byte)SpecialKind.Speaker) _props?.Burst(_animator.Position(e.TargetId), _runner.View.Config.Specials.burstRadius);
                if (basket) _props?.BreakBasket(e.TargetId, e.Param2, e.Direction);
            }
            if (e.Type == GameplayEventType.ShockArc) _props?.Strike(_animator, e);
            if (e.Type == GameplayEventType.ShockBurst) _props?.Discharge(e.Position, e.Value);
            if (e.Type != GameplayEventType.ZombieKilled) return;
            _props?.DropLoad(e.TargetId, e.Direction);
            GameFeelConfig feel = _feelAsset.Values;
            _animator.Flinch(e);
            _animator.Kill(e.TargetId, e.Direction, ((WeaponId)e.Param2).Like() == WeaponId.Shotgun ? feel.corpseImpulseShotgun : feel.corpseImpulse,
                e.ActorId >= 0 && _runner.View.Survivor(e.ActorId).IsHuman);
        }

        private void LateUpdate()
        {
            IMatchView view = _runner.View;
            if (view == null) return;
            if (_animator == null)
            {
                if (!IsWired)
                {
                    enabled = false;
                    Debug.LogError(gameObject.scene.name + " is out of date and shows no zombies: run GameZombie/Build All Content.", this);
                    return;
                }
                Allocate(view);
            }
            _animator.FlashScale = FlashScale;
            _animator.BloodScale = BloodScale;
            _animator.KeepCorpses = KeepCorpses;
            DrawFrame(view, _runner.InterpolationAlpha, _runner.Paused ? 0f : Time.deltaTime);
        }

        private void DrawFrame(IMatchView view, float alpha, float dt)
        {
            _animator.Update(view, alpha, dt);
            _boss?.Update(view, FlashScale < 1f, dt);
            Pose();
            Sort();
            Submit();
            if (ShowContactShadows) _shadows?.Draw(view, _animator, _camera.transform.position, gameObject.layer, _boss?.Cart);
            _boss?.Draw(view, _camera.transform.position, FlashScale < 1f, dt);
            _props?.DrawWave(_shadows.Quad, Mathf.Lerp(0.5f, 1f, FlashScale), dt);
            _props?.ShowDecoy(view.Cards.Team.HornPlace, (DecoyMode)view.Cards.Team.Horn);
            _props?.Update(view, _animator, _camera.transform.position, FlashScale < 1f, dt);
        }

        private void Allocate(IMatchView view)
        {
            SpecialZombieArt specials = _assets[0].Specials;
            _bodies = _assets;
            _bodyMaterials = _materials;
            if (specials != null)
            {
                _bodies = _assets.Concat(specials.Bodies).ToArray();
                _bodyMaterials = _materials.Concat(specials.Materials).ToArray();
                _props = new SpecialProps(specials, transform);
            }
            _animator = new ZombieAnimator(_bodies, _assets.Length, _feelAsset.Values, view.Zombies.Capacity, view.Config.Zombie.corpseMax);
            _boneCount = _assets[0].BoneCount;
            int slots = _animator.SlotCount, rowCount = 0;
            foreach (ZombieAnimationAsset asset in _bodies) rowCount += asset.Rows.Length;
            _rows = Buffer(rowCount, 16);
            int start = 0;
            foreach (ZombieAnimationAsset asset in _bodies)
            {
                _rows.SetData(asset.Rows, 0, start, asset.Rows.Length);
                start += asset.Rows.Length;
            }
            _parts = Buffer(_boneCount, 4);
            _parts.SetData(_animator.Parts);
            _flinches = Buffer(_animator.Flinches.Rows.Length, 16);
            _poses = Buffer(slots, ZombieAnimator.Pose.Size);
            // One more, for the cart of the showman.
            _looks = Buffer(slots + 1, ZombieAnimator.Look.Size);
            _palette = Buffer((slots + 1) * _boneCount * 3, 16);
            _previous = Buffer((slots + 1) * _boneCount * 3, 16);
            _instances = new Instance[_bodies.Length * LodCount * 2][];
            // Of the special ones there are only a few at once, but every corpse may be one.
            int rare = slots - _animator.LivingCount + view.Specials.Capacity;
            for (int i = 0; i < _instances.Length; i++) _instances[i] = new Instance[i < _assets.Length * LodCount * 2 ? slots : rare];
            _counts = new int[_instances.Length];
            _casts = new Matrix4x4[_instances.Length / 2][];
            for (int i = 0; i < _casts.Length; i++) _casts[i] = new Matrix4x4[_instances[i * 2 + 1].Length];
            _castPasses = Array.ConvertAll(_bodyMaterials, material => material.FindPass(CastPass));
            if (specials != null) _shadows = new ContactShadows(specials.ContactShadow, slots);
            if (specials != null && specials.Boss.Cart.Length > 0) _boss = new BossStage(specials.Boss, transform, _shadows.Quad, _animator, view, _boneCount);
            // Everything on heads is one batch per level, and everything on bodies.
            _wornMeshes = new Mesh[2 * ZombieHeadwears.LodCount];
            for (int i = 0; i < _wornMeshes.Length; i++) _wornMeshes[i] = ForAllBodies(i >= ZombieHeadwears.LodCount, i % ZombieHeadwears.LodCount);
            _worn = new Instance[_wornMeshes.Length * 2][];
            for (int i = 0; i < _worn.Length; i++) _worn[i] = new Instance[slots];
            _wornCounts = new int[_worn.Length];
            _wornCasts = new Matrix4x4[_wornMeshes.Length][];
            for (int i = 0; i < _wornCasts.Length; i++) _wornCasts[i] = new Matrix4x4[slots];
            _distances = new float[slots];
            _order = new int[slots];
            _lods = new byte[slots];
        }

        /// <summary>Every hat for every body in one mesh, or everything that hangs on bodies.</summary>
        private Mesh ForAllBodies(bool carried, int lod)
        {
            int first = carried ? ZombieHeadwears.HeadPieces : 0, end = carried ? ZombieHeadwears.MeshNames.Length : ZombieHeadwears.HeadPieces;
            var parts = new List<CombineInstance>();
            var bones = new List<Vector4>();
            for (int piece = first; piece < end; piece++)
                for (int body = 0; body < _assets.Length; body++)
                {
                    Mesh source = _assets[body].Headwear[piece * ZombieHeadwears.LodCount + lod];
                    // Not in the project yet.
                    if (source == null) continue;
                    Mesh mesh = Instantiate(source);
                    mesh.GetUVs(2, bones);
                    // Nobody has a bone in the second place: there is room for the number by which the shader finds the right copy.
                    for (int i = 0; i < bones.Count; i++) bones[i] = new Vector4(bones[i].x, CopyNumber(piece - first, body), bones[i].z, bones[i].w);
                    mesh.SetUVs(2, bones);
                    parts.Add(new CombineInstance { mesh = mesh });
                }
            if (parts.Count == 0) return null;
            var all = new Mesh { name = (carried ? "Carried " : "Headwear ") + lod };
            all.CombineMeshes(parts.ToArray(), true, false);
            all.UploadMeshData(true);
            foreach (CombineInstance part in parts) DestroyImmediate(part.mesh);
            return all;
        }

        private int CopyNumber(int piece, int body) => piece * _assets.Length + body + 1;

        private static GraphicsBuffer Buffer(int count, int stride) => new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, stride);

        private void Pose()
        {
            (_palette, _previous) = (_previous, _palette);
            _poses.SetData(_animator.Poses);
            _looks.SetData(_animator.Looks);
            ZombieFlinch flinches = _animator.Flinches;
            if (flinches.Count > 0) _flinches.SetData(flinches.Rows, 0, 0, flinches.Count * ZombieFlinch.RowsPerBody);
            int matrices = _animator.SlotCount * _boneCount;
            _paletteShader.SetBuffer(0, "_ClipRows", _rows);
            _paletteShader.SetBuffer(0, "_BoneParts", _parts);
            _paletteShader.SetBuffer(0, "_Flinches", _flinches);
            _paletteShader.SetBuffer(0, "_Poses", _poses);
            _paletteShader.SetBuffer(0, "_PaletteOut", _palette);
            _paletteShader.SetInt("_BoneCount", _boneCount);
            _paletteShader.SetInt("_RowsPerFlinch", ZombieFlinch.RowsPerBody);
            _paletteShader.SetInt("_MatrixCount", matrices);
            _paletteShader.Dispatch(0, (matrices + 63) / 64, 1, 1);
            if (_boss != null && _boss.Cart.IsShown)
            {
                _palette.SetData(_boss.Cart.Rows, 0, matrices * 3, _boss.Cart.Rows.Length);
                _looks.SetData(_boss.Cart.Look, 0, _animator.SlotCount, 1);
            }
            Shader.SetGlobalBuffer(PaletteId, _palette);
            Shader.SetGlobalBuffer(PreviousId, _previous);
            Shader.SetGlobalBuffer(LooksId, _looks);
            Shader.SetGlobalInteger(BonesId, _boneCount);
        }

        /// <summary>LOD by rank among the bodies in view, so a crowd at arm's length cannot break the triangle budget.</summary>
        private void Sort()
        {
            Array.Clear(_counts, 0, _counts.Length);
            Array.Clear(_wornCounts, 0, _wornCounts.Length);
            LampCasts.BeginHorde();
            GeometryUtility.CalculateFrustumPlanes(_camera, _planes);
            Vector3 eye = _camera.transform.position;
            ZombieLodCaps caps = GraphicsTierApplier.ZombieLods;
            int visible = 0;
            for (int slot = 0; slot < _animator.SlotCount; slot++)
            {
                if (!_animator.IsShown(slot)) continue;
                Vector3 position = _animator.Position(slot);
                float distance = Vector3.Distance(position, eye);
                bool corpse = slot >= _animator.LivingCount;
                if (distance < _shadowDistance)
                {
                    Add(slot, caps.ShadowLod(distance), true);
                    if (LampCasts.Wanted) LampCasts.AddBody(position, corpse ? 0.3f : 1f);
                }
                if (!InView(position, corpse, _animator.IsShowman(slot) ? BossLayout.BodyScale : 1f)) continue;
                // A body keeps its LOD until it is a tenth nearer or farther than the one it would change places with.
                _distances[visible] = distance * (1f + 0.1f * _lods[slot]) + (corpse ? 6f : 0f);
                // They have to be recognised first; the places at each level stay the same.
                if (!corpse && _animator.IsSpecial(slot)) _distances[visible] *= 0.4f;
                _order[visible++] = slot;
            }
            Array.Sort(_distances, _order, 0, visible);
            for (int rank = 0; rank < visible; rank++)
            {
                int slot = _order[rank];
                _lods[slot] = caps.LodOfRank(rank);
                Add(slot, _lods[slot], false);
            }
        }

        private bool InView(Vector3 position, bool corpse, float scale)
        {
            Vector3 center = position + Vector3.up * (corpse ? 0.4f : 0.9f * scale);
            float radius = (corpse ? BodyRadius + 1.2f : BodyRadius) * scale;
            for (int i = 0; i < 6; i++)
                if (_planes[i].GetDistanceToPoint(center) < -radius) return false;
            return true;
        }

        private void Add(int slot, int lod, bool shadow)
        {
            int batch = (_animator.Asset(slot) * LodCount + lod) * 2 + (shadow ? 1 : 0);
            // The bones are in world space already; the matrix only tells the shader which slot to read.
            Matrix4x4 matrix = Matrix4x4.identity;
            matrix.m00 = slot + 1;
            matrix.m11 = _animator.Outfit(slot) + 1;
            if (shadow) _casts[batch / 2][_counts[batch]] = At(matrix, _animator.Position(slot));
            _instances[batch][_counts[batch]++] = new Instance { objectToWorld = matrix, prevObjectToWorld = matrix };

            ZombieHeadwear worn = _animator.Headwear(slot);
            // Too few pixels at the last level, and only near shadows show a brim.
            if (worn == ZombieHeadwear.None || lod >= (shadow ? 2 : 3) || !ShowHeadwear) return;
            int piece = ZombieHeadwears.MeshOf(worn), mesh = Mathf.Min(lod, ZombieHeadwears.LodCount - 1);
            bool carried = piece >= ZombieHeadwears.HeadPieces;
            if (carried) mesh += ZombieHeadwears.LodCount;
            if (_wornMeshes[mesh] == null) return;
            batch = mesh * 2 + (shadow ? 1 : 0);
            matrix.m01 = ZombieHeadwears.UvOffset(worn);
            matrix.m02 = CopyNumber(carried ? piece - ZombieHeadwears.HeadPieces : piece, _animator.Asset(slot));
            if (shadow) _wornCasts[batch / 2][_wornCounts[batch]] = At(matrix, _animator.Position(slot));
            _worn[batch][_wornCounts[batch]++] = new Instance { objectToWorld = matrix, prevObjectToWorld = matrix };
        }

        /// <summary>The shader does not read the place. LampCasts does, to leave out who stands too far from a lamp.</summary>
        private static Matrix4x4 At(Matrix4x4 matrix, Vector3 place)
        {
            (matrix.m03, matrix.m13, matrix.m23) = (place.x, place.y, place.z);
            return matrix;
        }

        private void Submit()
        {
            var bounds = new Bounds(_camera.transform.position, Vector3.one * 400f);
            DrawCalls = 0;
            DrawCart();
            for (int batch = 0; batch < _counts.Length; batch++)
            {
                if (_counts[batch] == 0) continue;
                int body = batch / 2 / LodCount, lod = batch / 2 % LodCount;
                Draw(bounds, _bodyMaterials[body], _bodies[body].Lods[lod], _instances[batch], _counts[batch], (batch & 1) == 1);
                if (LampCasts.Wanted && (batch & 1) == 1) LampCasts.AddCrowd(_bodies[body].Lods[lod], _bodyMaterials[body], _castPasses[body], _casts[batch / 2], _counts[batch]);
            }
            // The shadow of a hat is the first thing nobody misses.
            for (int i = 0; i < _wornCounts.Length; i++)
            {
                int half = _wornCounts.Length / 2, batch = i < half ? i * 2 : (i - half) * 2 + 1;
                if (_wornCounts[batch] == 0) continue;
                Material material = batch / 2 < ZombieHeadwears.LodCount ? _assets[0].HeadwearMaterial : _assets[0].CarriedMaterial;
                if (material == null) continue;
                Draw(bounds, material, _wornMeshes[batch / 2], _worn[batch], _wornCounts[batch], (batch & 1) == 1);
                if (LampCasts.Wanted && (batch & 1) == 1) LampCasts.AddCrowd(_wornMeshes[batch / 2], material, _castPasses[0], _wornCasts[batch / 2], _wornCounts[batch]);
            }
        }

        /// <summary>First of all: whatever else has to go, this has to be seen.</summary>
        private void DrawCart()
        {
            if (_boss == null || !_boss.Cart.IsShown) return;
            BossCart cart = _boss.Cart;
            float distance = Vector3.Distance(cart.Place, _camera.transform.position);
            Matrix4x4 matrix = Matrix4x4.identity;
            matrix.m00 = _animator.SlotCount + 1;
            _cartInstance[0] = new Instance { objectToWorld = matrix, prevObjectToWorld = matrix };
            Bounds bounds = cart.Bounds;
            if (GeometryUtility.TestPlanesAABB(_planes, bounds)) Draw(bounds, cart.Material, cart.MeshFor(distance), _cartInstance, 1, false);
            if (distance >= _shadowDistance * 1.5f) return;
            Draw(bounds, cart.Material, cart.ShadowMesh, _cartInstance, 1, true);
            _cartCast[0] = At(matrix, cart.Place);
            if (LampCasts.Wanted) LampCasts.AddCrowd(cart.ShadowMesh, cart.Material, _castPasses[0], _cartCast, 1);
        }

        private void Draw(Bounds bounds, Material material, Mesh mesh, Instance[] instances, int count, bool shadow)
        {
            int calls = shadow ? 1 : CameraPasses;
            if (DrawCalls + calls > MaxDrawCalls) return;
            DrawCalls += calls;
            var parameters = new RenderParams(material)
            {
                worldBounds = bounds, receiveShadows = true, layer = gameObject.layer,
                shadowCastingMode = shadow ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off,
                motionVectorMode = shadow ? MotionVectorGenerationMode.Camera : MotionVectorGenerationMode.Object
            };
            Graphics.RenderMeshInstanced(parameters, mesh, 0, instances, count);
        }
    }
}
