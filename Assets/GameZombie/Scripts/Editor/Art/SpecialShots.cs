using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// Pictures of the cable thief, of the porter and of the decoy in the light of a stage, from up close, 8 and 25 metres: posed by the
    /// animator of the game, with the materials and the props of the game, step by step through a staged fight. Sparks and dust are
    /// particles and only to be seen in the game. For batch mode, but it needs a graphics device. GZ_SHOTS is the folder (default
    /// .tmp/shots/special54), GZ_STAGE the scene (default Stage_P01_P02).
    /// </summary>
    public static class SpecialShots
    {
        private const int Width = 1280, Height = 720, Settle = 12;
        private const float Frame = 1f / 60f, EyeHeight = 1.65f, Turned = 18f;
        private static readonly float[] s_Distances = { 2.6f, 8f, 25f };

        // Where one can stand and see far, in the order of preference: under open sky, below a street lamp.
        private static readonly Vector3[] s_Eyes = { new Vector3(0f, EyeHeight, 0.8f), new Vector3(-19f, EyeHeight, 131f) };

        private static readonly (string Name, SpecialKind Kind, Action<Staging> Play)[] s_Beats =
        {
            ("cable-1-chase", SpecialKind.Cable, s => s.Walk(1.2f, 3.6f)),
            ("cable-2-charge-early", SpecialKind.Cable, s => { s.Walk(0.5f, 3.6f); s.Wind(0.4f); }),
            ("cable-3-charge-late", SpecialKind.Cable, s => s.Wind(1.1f)),
            ("cable-4-strike", SpecialKind.Cable, s => { s.Wind(1.2f); s.Strike(); s.Stand(0.04f); }),
            ("cable-5-dying", SpecialKind.Cable, s => s.Die(0.42f)),
            ("cable-6-burst", SpecialKind.Cable, s => { s.Die(0.6f); s.Burst(); s.Stand(0.07f); }),
            ("cable-7-calm", SpecialKind.Cable, s => { s.Calm = true; s.Wind(1.1f); }),
            ("porter-1-carry", SpecialKind.Porter, s => s.Walk(1.5f, 2.6f)),
            ("porter-2-brace", SpecialKind.Porter, s => s.Wind(0.55f)),
            ("porter-3-sweep-early", SpecialKind.Porter, s => { s.Wind(0.7f); s.Sweep(0.17f); }),
            ("porter-4-sweep-late", SpecialKind.Porter, s => { s.Wind(0.7f); s.Sweep(0.43f); }),
            ("porter-5-one-broken", SpecialKind.Porter, s => { s.Walk(1f, 2.6f); s.Break(0); s.Walk(0.25f, 2.6f); }),
            ("porter-6-one-broken-later", SpecialKind.Porter, s => { s.Walk(1f, 2.6f); s.Break(0); s.Stand(2f); }),
            ("porter-7-both-broken", SpecialKind.Porter, s => { s.Walk(1f, 2.6f); s.Break(0); s.Stand(0.4f); s.Break(1); s.Stand(1.8f); s.Walk(0.3f, 2.6f); }),
            ("porter-8-dead", SpecialKind.Porter, s => { s.Walk(0.6f, 2.6f); s.Kill(); s.Stand(2f); }),
            ("decoy-1-ready", SpecialKind.None, s => { s.Decoy = DecoyMode.Ready; s.Stand(0.3f); }),
            ("decoy-2-playing", SpecialKind.None, s => { s.Decoy = DecoyMode.Playing; s.Stand(1.55f); }),
            ("decoy-3-spent", SpecialKind.None, s => { s.Decoy = DecoyMode.Spent; s.Stand(0.3f); })
        };

        [MenuItem("GameZombie/Pictures of the Cable Thief and the Porter")]
        public static void Capture()
        {
            ZombieArtBuilder.Build();
            string folder = Environment.GetEnvironmentVariable("GZ_SHOTS"), stage = Environment.GetEnvironmentVariable("GZ_STAGE");
            if (string.IsNullOrEmpty(folder)) folder = Path.Combine(Directory.GetCurrentDirectory(), ".tmp", "shots", "special54");
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(BuildPaths.Scenes + "/" + (string.IsNullOrEmpty(stage) ? "Stage_P01_P02" : stage) + ".unity", OpenSceneMode.Single);
            var level = Object.FindAnyObjectByType<LevelDefinition>();
            foreach (DoorSpot[] doors in new[] { level.OutOfFirst, level.IntoSecond, level.OutOfSecond })
                for (int i = 0; i < doors.Length; i++) doors[i].Shut.SetActive(i != 1);
            foreach (SurvivorView view in Object.FindObjectsByType<SurvivorView>(FindObjectsInactive.Exclude)) view.gameObject.SetActive(false);
            Camera camera = Camera.main;
            foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
            camera.farClipPlane = 250f;
            Physics.SyncTransforms();
            (Vector3 eye, Vector3 way, float free) = LongestView();
            Debug.Log($"Special shots: from {eye} towards {way}, {free:0.0} m free.");
            Light torch = Torch(eye, way);

            Light[] lamps = Object.FindObjectsByType<Light>();
            float[] full = Array.ConvertAll(lamps, lamp => lamp.intensity);
            var sheets = new Dictionary<string, List<Color32[]>>();
            foreach ((string name, SpecialKind kind, Action<Staging> play) in s_Beats)
                foreach (float distance in s_Distances)
                {
                    float far = Mathf.Min(distance, free - 1f);
                    // As in the game: nobody turns white at arm's length.
                    torch.intensity = Mathf.Min(60f, 0.8f * far * far);
                    Vector3 wanted = eye + way * far;
                    Vector3 feet = Physics.Raycast(wanted, Vector3.down, out RaycastHit ground, 4f, GameLayers.WorldMask) ? ground.point : new Vector3(wanted.x, eye.y - EyeHeight, wanted.z);
                    var staging = new Staging(kind, feet, Mathf.Atan2(-way.x, -way.z) * Mathf.Rad2Deg + Turned, eye);
                    staging.Run(play);
                    camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(feet + Vector3.up * (far < 4f ? 1f : 1.2f) - eye));
                    string file = name + "-" + distance.ToString("0") + "m", group = name.Split('-')[0];
                    if (!sheets.TryGetValue(group, out List<Color32[]> cells)) sheets[group] = cells = new List<Color32[]>();
                    cells.Add(Shoot(camera, Path.Combine(folder, file + ".png")));
                    Debug.Log("Special shot " + file + ": " + staging.Told);
                    staging.Clear();
                    for (int i = 0; i < lamps.Length; i++) if (lamps[i] != null) lamps[i].intensity = full[i];
                }
            foreach (KeyValuePair<string, List<Color32[]>> sheet in sheets) Sheet(Path.Combine(folder, "sheet-" + sheet.Key + ".jpg"), sheet.Value);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>The longest straight line one can walk from one of the places, flat on the ground.</summary>
        private static (Vector3 Eye, Vector3 Way, float Free) LongestView()
        {
            (Vector3 Eye, Vector3 Way, float Free) best = (s_Eyes[0], Vector3.forward, 0f);
            float need = s_Distances.Max() + 1f;
            IEnumerable<Vector3> grid = from z in Enumerable.Range(0, 16) from x in Enumerable.Range(-5, 11) select new Vector3(x * 4f, EyeHeight, z * 9f);
            foreach (Vector3 eye in s_Eyes.Concat(grid))
            {
                if (Physics.CheckSphere(eye, 0.5f, GameLayers.WorldMask) || !Physics.Raycast(eye, Vector3.down, EyeHeight + 0.4f, GameLayers.WorldMask)) continue;
                for (int i = 0; i < 72; i++)
                {
                    Vector3 way = Quaternion.Euler(0f, i * 5f, 0f) * Vector3.forward;
                    float free = Physics.SphereCast(eye + Vector3.down * 0.5f, 0.8f, way, out RaycastHit hit, need, GameLayers.WorldMask) ? hit.distance : need;
                    if (free > best.Free + 0.01f) best = (eye, way, free);
                }
                if (best.Free >= need) break;
            }
            return best;
        }

        /// <summary>Like the one every survivor carries.</summary>
        private static Light Torch(Vector3 eye, Vector3 way)
        {
            Light lamp = new GameObject("Torch").AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.transform.SetPositionAndRotation(eye + Vector3.Cross(Vector3.up, way) * 0.16f + Vector3.down * 0.2f, Quaternion.LookRotation(way + Vector3.down * 0.02f));
            (lamp.color, lamp.range, lamp.spotAngle, lamp.innerSpotAngle) = (new Color(1f, 0.94f, 0.84f), 30f, 58f, 14f);
            lamp.shadows = LightShadows.Soft;
            return lamp;
        }

        // ---- The fight

        /// <summary>One special zombie, whatever happens to it in its last seconds, and what the renderer of the game would draw of it now.</summary>
        private sealed class Staging : IMatchView, IZombieHordeView, ISpecialView
        {
            public bool Calm;
            public DecoyMode Decoy;

            private readonly ZombieState[] _zombies = new ZombieState[1];
            private readonly SpecialState[] _specials = new SpecialState[1];
            private readonly MatchState _match = new MatchState { Phase = MatchPhase.Advancing };
            private readonly SurvivorState _nobody = new SurvivorState { Health = 100, ReviverId = -1 };
            private readonly PickupState _pickup = default;
            private readonly GateState _gate = default;
            private readonly Vector3 _feet, _eye, _ahead;
            private readonly GameObject _root = new GameObject("Special Shot");
            private readonly ZombieAnimationAsset[] _bodies;
            private readonly Material[] _materials;
            private readonly ZombieAnimator _animator;
            private readonly SpecialProps _props;
            private readonly List<Object> _made = new List<Object>();
            private GraphicsBuffer _palette, _looks;
            private Vector3 _look;
            private float _moved, _milliseconds;
            private int _frames, _things;
            private bool _dry;

            public Staging(SpecialKind kind, Vector3 feet, float yaw, Vector3 eye)
            {
                Config = BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig();
                (_feet, _eye, _look, _ahead) = (feet, eye, eye, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
                ZombieAnimationAsset[] ordinary = Array.ConvertAll(ZombieAnimBaker.BodyNames, body => BuildPaths.Load<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body)));
                SpecialZombieArt art = ordinary[0].Specials;
                _bodies = ordinary.Concat(art.Bodies).ToArray();
                _materials = new Material[ordinary.Length].Concat(art.Materials).ToArray();
                _animator = new ZombieAnimator(_bodies, ordinary.Length, new GameFeelConfig(), 1, 1);
                _props = new SpecialProps(art, _root.transform);
                _zombies[0] = new ZombieState { Generation = 1, Mode = kind == SpecialKind.None ? ZombieMode.Inactive : ZombieMode.Chase, Health = 100, TargetSurvivorId = 0, Variant = 1, Yaw = yaw };
                _specials[0] = new SpecialState { Kind = kind, Phase = SpecialPhase.Active, Generation = 1, PartHealth = 200, OtherPartHealth = 200 };
            }

            public string Told => $"{_things} things, {_props.Arcs?.Points ?? 0} points of light, {_milliseconds / Mathf.Max(1, _frames):0.000} ms a frame for the props";

            /// <summary>Twice: first only to know how far it walks, so that it ends where the picture wants it.</summary>
            public void Run(Action<Staging> play)
            {
                (ZombieState zombie, SpecialState special) = (_zombies[0], _specials[0]);
                _dry = true;
                play(this);
                _dry = false;
                (_zombies[0], _specials[0]) = (zombie, special);
                _zombies[0].Position = _zombies[0].PrevPosition = _feet - _ahead * _moved;
                UnityEngine.Random.InitState(54);
                play(this);
                // The decoy turns its back to the nearest wall; the picture wants its front.
                float turn = 0f;
                if (Decoy != DecoyMode.None)
                {
                    turn = Mathf.DeltaAngle(_props.Decoy.Turn.eulerAngles.y, _zombies[0].Yaw);
                    _look = _feet + Quaternion.Euler(0f, -turn, 0f) * (_eye - _feet);
                }
                SpecialDraw.Recorder = Keep;
                try { Step(0f, 0f); }
                finally { SpecialDraw.Recorder = null; }
                Bodies();
                _root.transform.RotateAround(_feet, Vector3.up, turn);
            }

            private void Step(float speed, float dt)
            {
                _moved += _dry ? speed * dt : 0f;
                if (_dry) return;
                ref ZombieState zombie = ref _zombies[0];
                zombie.PrevPosition = zombie.Position;
                zombie.Position += _ahead * (speed * dt);
                zombie.ModeTime += dt;
                _specials[0].PhaseLeft = Mathf.Max(0f, _specials[0].PhaseLeft - dt);
                _animator.FlashScale = Calm ? 0f : 1f;
                _animator.Update(this, 1f, dt);
                if (Decoy != DecoyMode.None) _props.ShowDecoy(_feet, Decoy);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                // Outside a running game what is drawn here is never shown, so nothing is.
                Action<Mesh, Material, Matrix4x4> recorder = SpecialDraw.Recorder;
                SpecialDraw.Recorder = recorder ?? s_Nowhere;
                _props.Update(this, _animator, _look, Calm, dt);
                SpecialDraw.Recorder = recorder;
                _milliseconds += (float)watch.Elapsed.TotalMilliseconds;
                _frames++;
            }

            private static readonly Action<Mesh, Material, Matrix4x4> s_Nowhere = (mesh, material, at) => { };

            private void For(float seconds, float speed)
            {
                for (int i = Mathf.RoundToInt(seconds / Frame); i > 0; i--) Step(speed, Frame);
            }

            public void Walk(float seconds, float speed) => For(seconds, speed);
            public void Stand(float seconds) => For(seconds, 0f);

            private void Enter(SpecialPhase phase, float seconds) => (_specials[0].Phase, _specials[0].PhaseLeft) = (phase, seconds);

            public void Wind(float seconds)
            {
                Enter(SpecialPhase.Windup, Config.Specials.Of(_specials[0].Kind).windupSeconds);
                For(seconds, 0f);
            }

            public void Die(float seconds)
            {
                Enter(SpecialPhase.Dying, Config.Specials.dyingSeconds);
                For(seconds, 0f);
            }

            /// <summary>At somebody on the left of the eye, and on to somebody on the right.</summary>
            public void Strike()
            {
                Enter(SpecialPhase.Active, 0f);
                if (_dry) return;
                Step(0f, Frame);
                Vector3 way = _eye - _feet, aside = Vector3.Cross(Vector3.up, way).normalized;
                way.y = 0f;
                Vector3 hand = _feet + Vector3.up * 1.1f, first = Vector3.Lerp(_feet, new Vector3(_eye.x, _feet.y, _eye.z), 0.55f) + aside * 1.1f + Vector3.up * 1.2f, second = first - aside * 2.6f + way.normalized * 0.4f;
                _props.Strike(_animator, new GameplayEvent { Type = GameplayEventType.ShockArc, Tick = 77, TargetId = 0, Position = hand, Direction = first - hand });
                _props.Strike(_animator, new GameplayEvent { Type = GameplayEventType.ShockArc, Tick = 77, TargetId = 0, Position = first, Direction = second - first, Param = 1 });
            }

            public void Burst()
            {
                if (_dry) return;
                _props.Discharge(_zombies[0].Position, Config.Specials.shockBurstRadius);
                Kill();
            }

            public void Sweep(float seconds)
            {
                Enter(SpecialPhase.Active, 0f);
                For(seconds, 0f);
            }

            public void Break(int part)
            {
                if (part == 0) _specials[0].PartHealth = 0;
                else _specials[0].OtherPartHealth = 0;
                if (_specials[0].PartHealth + _specials[0].OtherPartHealth == 0) Enter(SpecialPhase.Broken, 0f);
                if (!_dry) _props.BreakBasket(0, part, Quaternion.Euler(0f, 30f, 0f) * -_ahead);
            }

            public void Kill()
            {
                if (_dry) return;
                _props.DropLoad(0, -_ahead);
                _animator.Kill(0, -_ahead, 1.5f, false);
                _zombies[0].Mode = ZombieMode.Inactive;
                _specials[0].Kind = SpecialKind.None;
            }

            // ---- What is drawn

            private void Keep(Mesh mesh, Material material, Matrix4x4 at)
            {
                // The mesh of the arcs is written anew by the next picture.
                bool lasts = AssetDatabase.Contains(mesh);
                if (!lasts) _made.Add(mesh = Object.Instantiate(mesh));
                MeshRenderer renderer = Put(mesh, material);
                renderer.transform.SetPositionAndRotation(at.GetPosition(), at.rotation);
                renderer.shadowCastingMode = lasts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            private MeshRenderer Put(Mesh mesh, Material material)
            {
                var piece = new GameObject(mesh.name);
                piece.transform.SetParent(_root.transform, false);
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                _things++;
                return renderer;
            }

            /// <summary>The same buffers as ZombieRenderer, filled on the processor.</summary>
            private void Bodies()
            {
                int bones = _bodies[0].BoneCount, slots = _animator.SlotCount;
                var rows = new Vector4[slots * bones * 3];
                for (int slot = 0; slot < slots; slot++)
                {
                    if (!_animator.IsShown(slot)) continue;
                    for (int bone = 0; bone < bones; bone++)
                    {
                        Vector3 zero = _animator.OnBone(slot, bone, Vector3.zero), x = _animator.OnBone(slot, bone, Vector3.right) - zero, y = _animator.OnBone(slot, bone, Vector3.up) - zero, z = _animator.OnBone(slot, bone, Vector3.forward) - zero;
                        for (int row = 0; row < 3; row++) rows[(slot * bones + bone) * 3 + row] = new Vector4(x[row], y[row], z[row], zero[row]);
                    }
                    float far = Vector3.Distance(_animator.Position(slot), _eye);
                    int body = _animator.Asset(slot);
                    MeshRenderer renderer = Put(_bodies[body].Lods[far < 5f ? 0 : far < 15f ? 1 : 2], _materials[body]);
                    // The bones are in the world already; the scale tells the shader which of them to read.
                    renderer.transform.localScale = new Vector3(slot + 1, 1f, 1f);
                    renderer.bounds = new Bounds(_animator.Position(slot) + Vector3.up, Vector3.one * 5f);
                }
                _palette = new GraphicsBuffer(GraphicsBuffer.Target.Structured, rows.Length, 16);
                _palette.SetData(rows);
                _looks = new GraphicsBuffer(GraphicsBuffer.Target.Structured, slots, ZombieAnimator.Look.Size);
                _looks.SetData(_animator.Looks);
                Shader.SetGlobalBuffer("_ZombiePalette", _palette);
                Shader.SetGlobalBuffer("_ZombiePalettePrevious", _palette);
                Shader.SetGlobalBuffer("_ZombieLooks", _looks);
                Shader.SetGlobalInteger("_ZombieBoneCount", bones);
            }

            public void Clear()
            {
                _props.Release();
                Object.DestroyImmediate(_root);
                foreach (Object made in _made) Object.DestroyImmediate(made);
                _palette?.Dispose();
                _looks?.Dispose();
            }

            // ---- The match

            public MatchConfig Config { get; }
            public ref readonly MatchState Match => ref _match;
            public int SurvivorCount => 1;
            public ref readonly SurvivorState Survivor(int id) => ref _nobody;
            public IZombieHordeView Zombies => this;
            public ISpecialView Specials => this;
            public int PickupCount => 0;
            public ref readonly PickupState Pickup(int id) => ref _pickup;
            public int GateCount => 0;
            public ref readonly GateState Gate(int id) => ref _gate;
            public PacingPhase Pacing => PacingPhase.Peak;
            public float TeamIntensity => 1f;
            public LevelData Level => null;
            public float Rain => 0f;
            public int Capacity => 1;
            public int AliveCount => 1;
            ref readonly ZombieState IZombieHordeView.Get(int slot) => ref _zombies[slot];
            ref readonly SpecialState ISpecialView.Get(int index) => ref _specials[index];
            public int IndexOf(int slot) => _specials[0].Kind == SpecialKind.None ? -1 : 0;
        }

        // ---- Pictures

        private const int CellWidth = 640, CellHeight = 360;

        /// <returns>The same in small, for the sheet.</returns>
        private static Color32[] Shoot(Camera camera, string path)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            // Probe streaming and the temporal upscaler need several frames to settle.
            for (int i = 0; i < Settle; i++) RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            camera.targetTexture = null;
            File.WriteAllBytes(path, Read(target, Width, Height).EncodeToPNG());
            var small = new RenderTexture(CellWidth, CellHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(target, small);
            Color32[] cell = Read(small, CellWidth, CellHeight).GetPixels32();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(small);
            return cell;
        }

        private static Texture2D Read(RenderTexture from, int width, int height)
        {
            RenderTexture.active = from;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            return picture;
        }

        /// <summary>A row for every moment, a column for every distance.</summary>
        private static void Sheet(string path, List<Color32[]> cells)
        {
            int columns = s_Distances.Length, rows = (cells.Count + columns - 1) / columns;
            var sheet = new Texture2D(columns * CellWidth, rows * CellHeight, TextureFormat.RGB24, false);
            for (int i = 0; i < cells.Count; i++) sheet.SetPixels32(i % columns * CellWidth, (rows - 1 - i / columns) * CellHeight, CellWidth, CellHeight, cells[i]);
            File.WriteAllBytes(path, sheet.EncodeToJPG(90));
            Object.DestroyImmediate(sheet);
        }
    }
}
