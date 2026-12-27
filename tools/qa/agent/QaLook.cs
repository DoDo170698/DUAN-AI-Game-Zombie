using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>Scenarios that look: settings against the simulation, areas, materials, texts, and places a body should not reach.</summary>
    public sealed partial class QaAgent
    {
        // AC-37 -----------------------------------------------------------------------------------

        private const uint ToggleTicks = 75 * SimTime.TicksPerSecond;
        private ulong _hash;

        /// <summary>The same seed with one option changed at a time: the events of the match must not change by a single bit.</summary>
        private IEnumerator Toggles()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            PlugIn();
            var variants = new List<(string Name, Action<GameSettings> Set, GraphicsTier Tier)>
            {
                ("base", s => { }, GraphicsTier.High),
                ("base again", s => { }, GraphicsTier.High),
                ("fewer flashes", s => s.reduceFlashes = true, GraphicsTier.High),
                ("less shake", s => s.reduceCameraShake = true, GraphicsTier.High),
                ("flashlight off", s => s.flashlight = false, GraphicsTier.High),
                ("less gore", s => s.reduceGore = true, GraphicsTier.High),
                ("low graphics", s => { }, GraphicsTier.Low),
                ("medium graphics", s => { }, GraphicsTier.Medium),
                ("ultra graphics", s => { }, GraphicsTier.Ultra),
                ("everything at once", s =>
                {
                    s.reduceFlashes = s.reduceCameraShake = s.reduceGore = true;
                    s.flashlight = false;
                    s.brightness = 100;
                    s.mouseSensitivity = 3f;
                    s.masterVolume = 0;
                }, GraphicsTier.Low)
            };
            var list = new List<object>();
            _here["variants"] = list;
            ulong expected = 0;
            foreach ((string name, Action<GameSettings> set, GraphicsTier tier) in variants)
            {
                Shell.Settings.Reset();
                Shell.Settings.Edit(set);
                GraphicsTierApplier.Apply(tier);
                yield return Reload();
                MatchRunner runner = Runner;
                // Six bots and the same seed, so nothing but the option differs.
                runner.StartMatch(new MatchSetup { Seed = 5, HumanPrimary = WeaponId.Rifle, AutoPlay = true });
                _hash = 14695981039346656037ul;
                bool done = false;
                runner.GameplayEventRaised += HashEvent;
                runner.TickCompleted += () =>
                {
                    if (done || runner.View.Match.Tick < ToggleTicks) return;
                    done = true;
                    HashState(runner.View);
                };
                runner.SpeedMultiplier = 10f;
                yield return Until(() => done, 180f, "75 seconds of match with " + name);
                ulong hash = _hash;
                if (name == "base") expected = hash;
                list.Add(new Map { ["name"] = name, ["hash"] = hash.ToString("x16"), ["kills"] = View.Match.ZombiesKilled });
                Check("AC-37", "75 s of match with " + name + ": the same events and the same end state", hash == expected, hash.ToString("x16"));
            }
            Shell.Settings.Reset();
            GraphicsTierApplier.Apply(GraphicsTier.High);
        }

        private void HashEvent(GameplayEvent e)
        {
            if (e.Tick > ToggleTicks) return;
            Mix((int)e.Type);
            Mix((int)e.Tick);
            Mix(e.ActorId);
            Mix(e.TargetId);
            Mix(e.Amount);
            Mix(e.Param);
            Mix(e.Param2);
            Mix(e.Value);
            Mix(e.Position.x);
            Mix(e.Position.y);
            Mix(e.Position.z);
        }

        private void HashState(IMatchView view)
        {
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                SurvivorState s = view.Survivor(id);
                Mix(s.Health);
                Mix(s.Primary.Magazine);
                Mix(s.Primary.Reserve);
                Mix(s.Position.x);
                Mix(s.Position.z);
                Mix(s.Yaw);
            }
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ZombieState z = view.Zombies.Get(slot);
                Mix((int)z.Mode);
                Mix(z.Health);
                Mix(z.Position.x);
                Mix(z.Position.z);
            }
        }

        private void Mix(int value) => _hash = unchecked((_hash ^ (uint)value) * 1099511628211ul);
        private void Mix(float value) => Mix(BitConverter.SingleToInt32Bits(value));

        // AC-38 -----------------------------------------------------------------------------------

        /// <summary>Pictures from eye height along the whole route and of every item, and a list of suspicious renderers.</summary>
        private IEnumerator Areas()
        {
            yield return Fresh(AskedSeed, quietBots: true, noZombies: true);
            ScanRenderers();
            for (int id = 0; id < 6; id++) Put(id, View.Level.SurvivorSpawns[id].Position);
            yield return Seconds(1f);
            HideHud();
            Transform eyes = Session.Eyes.transform;
            Session.Eyes.enabled = false;
            foreach (WeaponViewModel gun in FindObjectsByType<WeaponViewModel>()) foreach (Renderer part in gun.GetComponentsInChildren<Renderer>()) part.enabled = false;
            Camera camera = Session.Eyes.GetComponent<Camera>();
            camera.fieldOfView = 60f;

            var stands = new List<(string Name, Vector3 Feet)>();
            for (int i = 0; i < View.Level.Route.Count; i++) stands.Add(("W" + (i + 1).ToString("00"), View.Level.Route[i].Position));
            stands.Add(("Z", View.Level.RescueZoneCenter));
            for (int i = 0; i + 1 < View.Level.Route.Count; i++)
            {
                // The way a player sees it: from one waypoint to the next.
                Vector3 from = View.Level.Route[i].Position, to = View.Level.Route[i + 1].Position;
                eyes.SetPositionAndRotation(from + Vector3.up * 1.65f, Quaternion.Euler(2f, Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg, 0f));
                yield return Shot("route-" + (i + 1).ToString("00") + "-to-" + (i + 2).ToString("00"), 0.35f);
            }
            foreach ((string name, Vector3 feet) in stands)
            {
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    eyes.SetPositionAndRotation(feet + Vector3.up * 1.65f, Quaternion.Euler(3f, quarter * 90f, 0f));
                    yield return Shot("area-" + name + "-" + "NESW"[quarter], 0.35f);
                }
            }
            for (int i = 0; i < View.PickupCount; i++)
            {
                if (!View.Pickup(i).Available) continue;
                Vector3 item = View.Pickup(i).Position;
                if (!StandBeside(item, 1.8f, out Vector3 spot)) spot = item + Vector3.back * 1.8f;
                eyes.position = spot + Vector3.up * 1.65f;
                eyes.LookAt(item);
                yield return Shot("item-" + i.ToString("00") + "-" + View.Pickup(i).Kind, 0.3f);
            }
            for (int i = 0; i < View.GateCount; i++)
            {
                GateDef gate = View.Level.Gates[i];
                StandBeside(gate.SwitchPosition, 1.6f, out Vector3 spot);
                eyes.position = spot + Vector3.up * 1.65f;
                eyes.LookAt(gate.SwitchPosition);
                yield return Shot("switch-" + (i + 1), 0.3f);
            }
            StandBeside(View.Level.RadioPosition, 1.6f, out Vector3 radio);
            eyes.position = radio + Vector3.up * 1.65f;
            eyes.LookAt(View.Level.RadioPosition);
            yield return Shot("radio", 0.3f);
            // Teammates and zombies from close by.
            for (int id = 1; id < 6; id++)
            {
                Vector3 feet = View.Survivor(id).Position;
                float yaw = View.Survivor(id).Yaw * Mathf.Deg2Rad;
                eyes.position = feet + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 2.4f + Vector3.up * 1.5f;
                eyes.LookAt(feet + Vector3.up * 1f);
                yield return Shot("mate-" + id, 0.3f);
            }
        }

        private void ScanRenderers()
        {
            var broken = new List<object>();
            var shapes = new Dictionary<string, List<Vector3>>();
            var materials = new Dictionary<string, int>();
            int count = 0;
            foreach (Renderer part in FindObjectsByType<Renderer>())
            {
                if (part is ParticleSystemRenderer particles && particles.renderMode == ParticleSystemRenderMode.None || !part.enabled) continue;
                count++;
                string where = PathOf(part.transform);
                Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if ((part is SkinnedMeshRenderer || part is MeshRenderer) && mesh == null) broken.Add(new Map { ["what"] = "no mesh", ["at"] = where });
                foreach (Material material in part.sharedMaterials)
                {
                    if (material == null)
                    {
                        broken.Add(new Map { ["what"] = "no material", ["at"] = where });
                        continue;
                    }
                    Shader shader = material.shader;
                    if (shader == null || !shader.isSupported || shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                        broken.Add(new Map { ["what"] = "shader " + (shader != null ? shader.name : "missing"), ["material"] = material.name, ["at"] = where });
                    string key = material.name + " (" + (shader != null ? shader.name : "-") + ")";
                    materials[key] = materials.TryGetValue(key, out int n) ? n + 1 : 1;
                }
                if (mesh == null || !IsPrimitive(mesh.name)) continue;
                string shape = mesh.name + " / " + (part.sharedMaterial != null ? part.sharedMaterial.name : "-");
                if (!shapes.TryGetValue(shape, out List<Vector3> places)) shapes[shape] = places = new List<Vector3>();
                places.Add(part.bounds.center);
            }
            _here["renderers"] = count;
            _here["materials"] = materials.OrderByDescending(p => p.Value).Take(150).Select(p => p.Value + " x " + p.Key).ToList();
            _here["plainShapes"] = shapes.OrderByDescending(p => p.Value.Count).Select(p => (object)new Map { ["shape"] = p.Key, ["count"] = p.Value.Count, ["first"] = p.Value.Take(5).ToList() }).ToList();
            Check("AC-38", "no renderer without mesh, material or working shader", broken.Count == 0, broken.Take(40).ToList());
            Floaters();
        }

        private static bool IsPrimitive(string mesh)
        {
            string name = mesh.Replace(" Instance", "");
            return name == "Cube" || name == "Capsule" || name == "Cylinder" || name == "Sphere" || name == "Plane" || name == "Quad";
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        /// <summary>Things of up to four metres with nothing under, over or beside them. A person still has to look at the picture.</summary>
        private void Floaters()
        {
            var bounds = new List<(Renderer Part, Bounds Box)>();
            foreach (MeshRenderer part in FindObjectsByType<MeshRenderer>())
                if (part.enabled && part.bounds.size.sqrMagnitude > 0.0001f) bounds.Add((part, part.bounds));
            var found = new List<object>();
            foreach ((Renderer part, Bounds box) in bounds)
            {
                if (part.isPartOfStaticBatch && box.size.magnitude > 12f || box.size.magnitude > 4f || box.min.y < 0.12f) continue;
                Bounds touching = box;
                touching.Expand(0.12f);
                bool held = Physics.CheckBox(touching.center, touching.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < bounds.Count && !held; i++)
                    held = bounds[i].Part != part && bounds[i].Box.Intersects(touching);
                if (!held) found.Add(new Map { ["at"] = box.center, ["size"] = box.size, ["path"] = PathOf(part.transform) });
            }
            _here["floating"] = found.Take(60).ToList();
            _here["floatingCount"] = found.Count;
        }

        // AC-25 and every text --------------------------------------------------------------------

        private Vector2Int[] _sizes;

        /// <summary>-qa-sizes 1280x720 keeps to the size the game was started with; changing it on the way may hide a layout fault.</summary>
        private Vector2Int[] Sizes => _sizes ??= _args.Text("-qa-sizes", "1920x1080,1280x720,1280x800,1024x768,2560x1080").Split(',')
            .Select(size => size.Split('x')).Select(s => new Vector2Int(int.Parse(s[0]), int.Parse(s[1]))).ToArray();

        private IEnumerator Resize(Vector2Int size)
        {
            if (Screen.width == size.x && Screen.height == size.y) yield break;
            Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
            yield return Seconds(0.8f);
        }

        /// <summary>The menus at several window sizes.</summary>
        private IEnumerator Screens()
        {
            yield return AtMenu();
            foreach (Vector2Int size in Sizes)
            {
                yield return Resize(size);
                string tag = Screen.width + "x" + Screen.height;
                yield return Judge("menu-" + tag);
                Shell.Menu.Open(new SettingsScreen(Shell));
                yield return Judge("settings-" + tag);
                yield return ToTheEnd("settings-" + tag);
                Shell.Menu.Open(new ConfirmDialog(UiText.ResetAsk, null, UiText.Cancel, UiText.ResetYes, Shell.Menu, () => { }));
                yield return Judge("reset-" + tag);
                Shell.Menu.CloseTop();
                Shell.Menu.CloseTop();
                Shell.Menu.Open(new CoopScreen(Shell));
                yield return Judge("coop-" + tag);
                yield return NameInTheField("coop-" + tag);
                Shell.Menu.CloseTop();
#if QA_NEXT
                yield return ReplayScreens(tag);
#endif
            }
            yield return Fresh(1, quietBots: true, noZombies: true);
            IMatchView real = View;
            foreach (Vector2Int size in Sizes)
            {
                yield return Resize(size);
                string tag = Screen.width + "x" + Screen.height;
                Shell.OpenPause();
                yield return Judge("pause-" + tag);
                Shell.Menu.Open(new ConfirmDialog(UiText.AbandonAsk, UiText.AbandonNote, UiText.Stay, UiText.Abandon, Shell.Menu, () => { }));
                yield return Judge("abandon-" + tag);
                Shell.Menu.Clear();
                foreach (LossReason reason in new[] { LossReason.None, LossReason.TeamDown, LossReason.ZoneEmpty })
                {
                    var stage = new HudStage(real);
                    stage.Now.Phase = MatchPhase.Ended;
                    stage.Now.Result = reason == LossReason.None ? MatchResult.Won : MatchResult.Lost;
                    stage.Now.Reason = reason;
                    stage.Now.Seed = ulong.MaxValue;
                    stage.Now.Elapsed = 1799f;
                    stage.Now.ZombiesKilled = 2345;
                    stage.Now.EscapedCount = 5;
                    for (int id = 0; id < 6; id++)
                    {
                        stage.Survivors[id].Stats = new SurvivorStats
                        {
                            Kills = 388 + id, TimesDowned = 10 + id, RevivesDone = 12,
                            Outcome = reason == LossReason.TeamDown ? SurvivorOutcome.Dead : id == 3 || reason == LossReason.ZoneEmpty ? SurvivorOutcome.LeftBehind : SurvivorOutcome.Escaped
                        };
                    }
#if QA_RUN
                    Shell.ShowResults(stage, 0, default);
#else
                    Shell.ShowResults(stage, 0);
#endif
                    yield return Judge("results-" + reason + "-" + tag);
                    Shell.Menu.Clear();
                }
            }
            yield return Resize(Sizes[0]);
        }

        /// <summary>The rest of a list that is longer than the screen, and whether the focus of the keyboard ever leaves the picture.</summary>
        private IEnumerator ToTheEnd(string name)
        {
            ScrollView rows = Shell.Menu.Top.Q<ScrollView>();
            if (rows == null) yield break;
            var lost = new List<object>();
            var seen = new List<string>();
            for (int step = 0, most = Mathf.Max(24, rows.Query(className: "gz-setting").ToList().Count + 4); step < most; step++)
            {
                if (Shell.Menu.Top.focusController.focusedElement is VisualElement focused && focused.GetFirstAncestorOfType<ScrollView>() == rows)
                {
                    Rect port = rows.contentViewport.worldBound, box = focused.worldBound;
                    string where = string.Join(" ", Labels(focused.parent).Select(l => l.text));
                    if (!seen.Contains(where)) seen.Add(where);
                    if (box.yMin < port.yMin - 2f || box.yMax > port.yMax + 2f) lost.Add(new Map { ["row"] = where, ["at"] = box.ToString(), ["visible"] = port.ToString() });
                }
                yield return Press(Key.DownArrow);
            }
            Check("AC-25", name + ": the focus of the keyboard stays in the picture on all rows", lost.Count == 0 && seen.Count >= 9, new Map { ["rows"] = seen.Count, ["lost"] = lost });
            rows.scrollOffset = new Vector2(0f, 100000f);
            yield return Frames(2);
            yield return Judge(name + "-end");
        }

        private IEnumerator Judge(string name)
        {
            yield return Seconds(0.7f);
            List<object> problems = TextProblems(Shell.Menu.Top);
            Check("AC-25", name + ": every text fits, stays in the window and overlaps nothing", problems.Count == 0, problems);
            yield return Shot("S-" + name);
        }

        // AC-35 -----------------------------------------------------------------------------------

        /// <summary>The credits, opened with the keyboard. qa.py compares the lines with the ledger.</summary>
        private IEnumerator CreditsList()
        {
            foreach (Vector2Int size in Sizes)
            {
                yield return AtMenu();
                yield return Resize(size);
                string tag = Screen.width + "x" + Screen.height;
                VisualElement menu = Shell.Menu.Top;
                Button entry = menu.Query<Button>().ToList().FirstOrDefault(b => Labels(b).Any(l => l.text == UiText.Credits) || b.text == UiText.Credits);
                Check("AC-35", tag + ": the menu has an entry for the credits", entry != null);
                if (entry == null) yield break;
                for (int i = 0; i < 6 && entry.focusController.focusedElement != entry; i++) yield return Press(Key.DownArrow);
                yield return Press(Key.Enter);
                yield return Seconds(0.5f);
                bool open = Shell.Menu.Top.GetType().Name == "CreditsScreen";
                Check("AC-35", tag + ": Enter opens the credits", open);
                if (!open) yield break;
                ScrollView scroll = Shell.Menu.Top.Q<ScrollView>();
                List<Label> lines = Labels(scroll);
                if (size == Sizes[0]) _here["lines"] = lines.Select(l => l.text.Replace("\u200B", "")).ToList();
                var problems = new List<object>();
                foreach (Label line in lines)
                {
                    Rect box = line.contentRect;
                    Vector2 want = line.MeasureTextSize(line.text, box.width, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined);
                    if (want.x > box.width + 1.5f || want.y > box.height + 1.5f || line.worldBound.xMax > scroll.contentViewport.worldBound.xMax + 1f)
                        problems.Add(new Map { ["text"] = line.text, ["wants"] = want, ["box"] = new Vector2(box.width, box.height) });
                    if (MissingLetters(line) is string missing) problems.Add(new Map { ["text"] = line.text, ["missing letters"] = missing });
                }
                Check("AC-35", tag + ": no line is cut and the font has every letter", problems.Count == 0 && lines.Count > 2, problems);
                yield return Shot("credits-" + tag + "-top");
                // Down to the end the way a player goes, one step per key.
                int presses = 0;
                float last = -1f;
                while (scroll.scrollOffset.y > last && presses < 200)
                {
                    last = scroll.scrollOffset.y;
                    using (EventBase e = Navigation(Key.DownArrow))
                    {
                        var focused = (VisualElement)Shell.Menu.Top.focusController.focusedElement;
                        e.target = focused;
                        focused.SendEvent(e);
                    }
                    yield return Frames(2);
                    presses++;
                    if (size == Sizes[0] && presses % 10 == 0) yield return Shot("credits-" + tag + "-" + presses.ToString("00"));
                }
                Rect view = scroll.contentViewport.worldBound, end = lines[lines.Count - 1].worldBound;
                Check("AC-35", tag + ": the arrow keys reach the last line", end.yMin >= view.yMin - 1f && end.yMax <= view.yMax + 1f, presses);
                yield return Shot("credits-" + tag + "-end");
                yield return Press(Key.Escape);
                yield return Frames(3);
                Check("AC-35", tag + ": Esc leads back to the menu", Shell.Menu.Top is MainMenuScreen);
            }
            yield return Resize(Sizes[0]);
        }

        // Settings that change the picture or the sound ----------------------------------------------

        /// <summary>Every row of the settings must do something. The match stands still, so only the option changes the picture.</summary>
        private IEnumerator Options()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            FindRoom(View.Level.Route[Mathf.Min(2, View.Level.Route.Count - 1)].Position, 8f, 14f, out Vector3 room, out float yaw);
            Put(0, room);
            yield return Face(yaw);
            yield return Seconds(0.5f);
            Runner.Paused = true;
            HideHud();
            GameSettings now = Shell.Settings.Current;
            var light = new Map();
            _here["light"] = light;
            float bright = 0f;
            // Every notch must make the picture brighter; build 3 got darker between 50 and 70.
            var notches = new[] { 0, 20, 40, 50, 60, 70, 80, 100 };
            var lights = new List<float>();
            foreach (int value in notches)
            {
                Shell.Settings.Edit(s => s.brightness = value);
                yield return Shot("option-brightness-" + value, 0.7f);
                yield return Brightness(b => bright = b);
                light["brightness " + value] = bright;
                lights.Add(bright);
            }
            Check("options", "every notch of the brightness slider makes the picture brighter", lights.Zip(lights.Skip(1), (a, b) => b > a * 1.02f).All(up => up), light);
            Check("options", "the brightness slider changes the picture", (float)light["brightness 0"] < (float)light["brightness 50"] * 0.8f && (float)light["brightness 100"] > (float)light["brightness 50"] * 1.2f, light);
            Shell.Settings.Edit(s => s.brightness = 50);
            Shell.Settings.Edit(s => s.flashlight = false);
            yield return Shot("option-flashlight-off", 1f);
            yield return Brightness(b => bright = b);
            light["flashlight off"] = bright;
            Shell.Settings.Edit(s => s.flashlight = true);
            yield return Shot("option-flashlight-on", 1f);
            yield return Brightness(b => bright = b);
            light["flashlight on"] = bright;
            Check("options", "the flashlight switch changes the picture", Mathf.Abs((float)light["flashlight on"] - (float)light["flashlight off"]) > 0.0015f, light);
            foreach (GraphicsTier tier in Enum.GetValues(typeof(GraphicsTier)))
            {
                GraphicsTierApplier.Apply(tier);
                yield return Shot("option-graphics-" + tier, 1.5f);
                yield return Brightness(b => bright = b);
                light["graphics " + tier + ", render scale " + GraphicsTierApplier.RenderScale] = bright;
            }
            GraphicsTierApplier.Apply(GraphicsTier.High);
            var volume = new List<float>();
            foreach (int value in new[] { 0, 50, 100 })
            {
                Shell.Settings.Edit(s => s.masterVolume = value);
                volume.Add(AudioListener.volume);
            }
            Check("options", "the volume slider changes the volume, 0 is silent", volume[0] == 0f && volume[1] > 0f && volume[2] > volume[1], volume);
            Shell.Settings.Reset();
            Runner.Paused = false;
        }

        /// <summary>L-17: the name in its field can be read while the field is idle, while it is being typed into and while all of it is marked.</summary>
        private IEnumerator NameInTheField(string where)
        {
            TextField field = Shell.Menu.Top.Query<TextField>().First();
            string before = field.value;
            field.SetValueWithoutNotify("Hạnh Đậu Đỏ");
            field.Blur();
            yield return Frames(3);
            float idle = 0f, typing = 0f, marked = 0f;
            yield return InkOf(field, i => idle = i);
            field.Focus();
            yield return Frames(3);
            field.SelectRange(field.value.Length, field.value.Length);
            yield return Frames(2);
            yield return InkOf(field, i => typing = i);
            field.SelectAll();
            yield return Frames(3);
            yield return InkOf(field, i => marked = i);
            yield return Shot(where + "-name-marked");
            Check("L-17", where + ": the name in its field can be read, also while it is marked", idle >= 3f && typing >= 3f && marked >= 3f, new Map { ["idle"] = idle, ["typing"] = typing, ["marked"] = marked });
            field.Blur();
            field.SetValueWithoutNotify(before);
            yield return Frames(2);
        }

        /// <summary>The contrast of the strokes of a text against what lies behind them, as WCAG counts it: 1 is invisible.</summary>
        private static IEnumerator InkOf(TextField field, Action<float> result)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            var text = field.Q<TextElement>();
            float scale = picture.width / field.panel.visualTree.worldBound.width, width = text.MeasureTextSize(field.value, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
            Rect box = text.worldBound;
            var light = new List<float>();
            for (int x = Mathf.Max(0, Mathf.CeilToInt(box.xMin * scale)); x < Mathf.Min(picture.width, (box.xMin + Mathf.Min(width, box.width)) * scale); x++)
                for (int y = Mathf.Max(0, Mathf.CeilToInt(box.yMin * scale)); y < Mathf.Min(picture.height, box.yMax * scale); y++)
                {
                    Color c = picture.GetPixel(x, picture.height - 1 - y).linear;
                    light.Add(0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b);
                }
            Destroy(picture);
            light.Sort();
            result(light.Count < 50 ? 0f : (light[(int)(light.Count * 0.97f)] + 0.05f) / (light[(int)(light.Count * 0.4f)] + 0.05f));
        }

        /// <summary>Mean luminance of the finished picture, 0 to 1.</summary>
        private static IEnumerator Brightness(Action<float> result)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            double sum = 0;
            Color32[] pixels = picture.GetPixels32();
            for (int i = 0; i < pixels.Length; i += 7) sum += 0.2126 * pixels[i].r + 0.7152 * pixels[i].g + 0.0722 * pixels[i].b;
            UnityEngine.Object.Destroy(picture);
            result((float)(sum / (pixels.Length / 7.0) / 255.0));
        }

        /// <summary>The worst cases of the HUD at several window sizes.</summary>
        private IEnumerator HudPoses()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            Runner.Paused = true;
            IMatchView real = View;
            CombatHud hud = Session.Hud;
            GameplayEvent Event(GameplayEventType type, int actor, int target, byte param = 0) => new GameplayEvent { Type = type, ActorId = actor, TargetId = target, Param = param };
            void Notices()
            {
                hud.OnGameplayEvent(Event(GameplayEventType.SurvivorDowned, -1, 3));
                hud.OnGameplayEvent(Event(GameplayEventType.SurvivorDied, -1, 5));
                hud.OnGameplayEvent(Event(GameplayEventType.SurvivorRevived, 1, 2));
                hud.OnGameplayEvent(Event(GameplayEventType.HealStarted, 2, 0));
                GameplayEvent horde = Event(GameplayEventType.HordeWarning, -1, 0, 1);
                horde.Position = real.Survivor(0).Position + Vector3.right * 30f;
                hud.OnGameplayEvent(horde);
            }
            foreach (Vector2Int size in Sizes)
            {
                yield return Resize(size);
                string tag = Screen.width + "x" + Screen.height;
                yield return PoseHud(hud, new HudStage(real), "start-" + tag);
                {
                    var s = new HudStage(real);
                    s.Survivors[0].Health = 100;
                    s.Survivors[0].Primary = new WeaponState { Id = WeaponId.Shotgun, Magazine = 0, Reserve = 0 };
                    s.Survivors[1].Health = 18;
                    s.Survivors[2].Health = 55;
                    s.Down(3, 38f);
                    s.Down(4, 25f, 1, 0.6f);
                    s.Survivors[5].Life = LifeState.Dead;
                    hud.Staged = s;
                    yield return Seconds(0.2f);
                    Notices();
                    yield return PoseHud(hud, s, "crowded-" + tag);
                }
                {
                    var s = new HudStage(real);
                    s.Place(0, real.Level.Gates[0].SwitchPosition + new Vector3(0.8f, -1.2f, -0.6f));
                    Vector3 aim = real.Level.Gates[0].SwitchPosition - (s.Survivors[0].Position + Vector3.up * 1.6f);
                    s.Survivors[0].Yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
                    s.Gates[0].Mode = GateMode.Closed;
                    yield return PoseHud(hud, s, "gate-prompt-" + tag);
                    s = new HudStage(real);
                    s.Down(1, 30f);
                    s.Place(1, s.Survivors[0].Position + Vector3.forward);
                    s.Gates[0].Mode = GateMode.Opening;
                    s.Gates[0].Progress = 0.4f;
                    yield return PoseHud(hud, s, "gate-opening-" + tag);
                }
                {
                    var s = new HudStage(real);
                    s.OpenGates();
                    s.Now.Phase = MatchPhase.Boarding;
                    s.Now.PhaseTimeLeft = 28f;
                    s.Down(0, 38f);
                    hud.Staged = s;
                    yield return Seconds(0.2f);
                    Notices();
                    yield return PoseHud(hud, s, "boarding-downed-" + tag);
                }
            }
            // Last, because the camera stays with the teammate it follows once the player counts as dead.
            {
                yield return Resize(Sizes[0]);
                var s = new HudStage(real);
                s.OpenGates();
                s.Now.Phase = MatchPhase.Holdout;
                s.Now.HoldoutSeconds = 240f;
                s.Now.PhaseTimeLeft = 239f;
                s.Survivors[0].Life = LifeState.Dead;
                hud.Staged = s;
                yield return Seconds(0.8f);
                yield return PoseHud(hud, s, "dead-" + Screen.width + "x" + Screen.height, keep: true);
                yield return Try(() => hud.Context.Spectating, 5f, (ok, t) => { });
                foreach (Vector2Int size in Sizes)
                {
                    yield return Resize(size);
                    Notices();
                    yield return PoseHud(hud, s, "spectating-" + Screen.width + "x" + Screen.height, keep: true);
                }
            }
            hud.Staged = null;
            yield return Resize(Sizes[0]);
        }

        private IEnumerator PoseHud(CombatHud hud, HudStage stage, string name, bool keep = false)
        {
            if (!keep) hud.Staged = stage;
            yield return Seconds(0.45f);
            List<object> problems = TextProblems(hud.Root);
            Check("AC-25", "HUD " + name + ": every text fits, stays in the window and overlaps nothing", problems.Count == 0, problems);
            yield return Shot("HUD-" + name);
        }

        // Places a body should not reach ----------------------------------------------------------

        private sealed class Walker
        {
            public float Yaw, NextTurn, NextJump, StartedAt, GroundedOffMesh;
            public Vector3 Start;
            public bool Jump, Crouch;
            public float Furthest;
        }

        /// <summary>
        /// Six bodies walk, run and jump at random from everywhere in the level. Looks for holes, for places without a way
        /// back, and for places zombies cannot reach; then stands there and lets zombies try.
        /// </summary>
        private IEnumerator Fuzz()
        {
            yield return Fresh(1, noZombies: true);
            int starts = _args.Whole("-qa-starts", 240);
            var random = new System.Random(1);
            MatchSimulation sim = Sim;
            // The way must be free, otherwise two thirds of the level stay closed.
            for (int i = 0; i < sim.Context.Gates.Length; i++)
            {
                sim.Context.Gates[i].Mode = GateMode.Open;
                sim.Context.Gates[i].Progress = 1f;
                sim.Context.GateWorld.Apply(sim.Context.Gates[i]);
            }
            NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
            Bounds level = new Bounds(mesh.vertices[0], Vector3.zero);
            foreach (Vector3 corner in mesh.vertices) level.Encapsulate(corner);
            _here["navMeshBounds"] = new object[] { level.min, level.max };
            StaticPaths();

            var walkers = new Walker[6];
            var fallen = new List<object>();
            var outside = new List<object>();
            var stuck = new List<object>();
            var perches = new List<(Vector3 At, float Seconds)>();
            int launched = 0;
            void Launch(int id)
            {
                Vector3 start = default;
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    var wanted = new Vector3(Mathf.Lerp(level.min.x, level.max.x, (float)random.NextDouble()), 0f, Mathf.Lerp(level.min.z, level.max.z, (float)random.NextDouble()));
                    if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
                    start = hit.position;
                    break;
                }
                Put(id, start);
                walkers[id] = new Walker { Start = start, StartedAt = View.Match.Elapsed, Yaw = (float)random.NextDouble() * 360f };
                launched++;
            }
            for (int id = 0; id < 6; id++)
            {
                int me = id;
                Launch(me);
                Runner.SetBrain(me, new ScriptBrain((in BrainContext ctx) =>
                {
                    Walker w = walkers[me];
                    float now = ctx.View.Match.Elapsed;
                    if (now >= w.NextTurn)
                    {
                        w.NextTurn = now + 0.4f + (float)random.NextDouble() * 2f;
                        w.Yaw += (float)random.NextDouble() * 240f - 120f;
                        w.Crouch = random.NextDouble() < 0.05;
                    }
                    w.Jump = now >= w.NextJump;
                    if (w.Jump) w.NextJump = now + 0.5f + (float)random.NextDouble() * 1.5f;
                    CommandButtons buttons = CommandButtons.Sprint;
                    if (w.Jump) buttons |= CommandButtons.Jump;
                    if (w.Crouch) buttons = CommandButtons.Crouch;
                    return new SurvivorCommand { Move = Vector2.up, Yaw = w.Yaw, Buttons = buttons };
                }));
            }
            sim.Context.Debug.Invulnerable = true;

            void Watch()
            {
                float now = sim.Match.Elapsed;
                for (int id = 0; id < 6; id++)
                {
                    Walker w = walkers[id];
                    SurvivorState s = sim.Survivor(id);
                    w.Furthest = Mathf.Max(w.Furthest, Flat(s.Position, w.Start));
                    bool gone = false;
                    if (s.Position.y < level.min.y - 0.5f)
                    {
                        if (fallen.Count < 40) fallen.Add(new Map { ["start"] = w.Start, ["at"] = s.Position });
                        gone = true;
                    }
                    else if (s.Position.x < level.min.x - 1.5f || s.Position.x > level.max.x + 1.5f || s.Position.z < level.min.z - 1.5f || s.Position.z > level.max.z + 1.5f)
                    {
                        if (outside.Count < 40) outside.Add(new Map { ["start"] = w.Start, ["at"] = s.Position });
                        gone = true;
                    }
                    else if (s.Grounded && (!NavMesh.SamplePosition(s.Position, out NavMeshHit hit, 0.45f, NavMesh.AllAreas) || s.Position.y - hit.position.y > 0.4f))
                    {
                        w.GroundedOffMesh += SimTime.TickSeconds;
                        if (w.GroundedOffMesh > 0.05f)
                        {
                            perches.Add((s.Position, w.GroundedOffMesh));
                            w.GroundedOffMesh = -0.5f;
                        }
                    }
                    else w.GroundedOffMesh = 0f;
                    if (now - w.StartedAt < 8f && !gone) continue;
                    if (!gone && w.Furthest < 1f && stuck.Count < 40) stuck.Add(new Map { ["start"] = w.Start, ["at"] = s.Position, ["furthest"] = w.Furthest });
                    Launch(id);
                }
            }
            Runner.TickCompleted += Watch;
            yield return Advance(3000f, () => launched >= starts, stepsPerFrame: 30);
            Runner.TickCompleted -= Watch;
            _here["starts"] = launched;
            Check("AC-38", "nobody falls through the world", fallen.Count == 0, fallen);
            Check("AC-38", "nobody leaves the level", outside.Count == 0, outside);
            Check("AC-01", "nobody is trapped where he starts", stuck.Count == 0, stuck);

            // One place per square metre and half a metre of height.
            var clusters = perches.GroupBy(p => (Mathf.RoundToInt(p.At.x), Mathf.RoundToInt(p.At.y * 2f), Mathf.RoundToInt(p.At.z)))
                .Select(g => (g.First().At, Hits: g.Count())).OrderByDescending(g => g.Hits).ToList();
            _here["offMeshPlaces"] = clusters.Take(150).Select(c => (object)new Map { ["at"] = c.At, ["hits"] = c.Hits }).ToList();
            _here["offMeshPlaceCount"] = clusters.Count;
            for (int id = 0; id < 6; id++) Runner.SetBrain(id, new ScriptBrain());
            yield return SafeSpots(clusters.Select(c => c.At).ToList());
        }

        /// <summary>Every spawn point must have a way to the route once the gates are open.</summary>
        private void StaticPaths()
        {
            var lost = new List<object>();
            for (int i = 0; i < View.Level.ZombieSpawns.Count; i++)
            {
                Vector3 point = View.Level.ZombieSpawns[i].Position;
                RouteNode nearest = View.Level.Route.OrderBy(n => (n.Position - point).sqrMagnitude).First();
                if (!HasPath(point, nearest.Position, out _)) lost.Add(new Map { ["index"] = i, ["group"] = View.Level.ZombieSpawns[i].Group, ["at"] = point });
            }
            Check("AC-17", "all " + View.Level.ZombieSpawns.Count + " spawn points have a way to the route", lost.Count == 0, lost);
        }

        /// <summary>Stands on places outside the walkable surface while zombies attack. Unhurt after 20 s means a safe spot.</summary>
        private IEnumerator SafeSpots(List<Vector3> places)
        {
            int most = _args.Whole("-qa-spots", 24);
            var safe = new List<object>();
            var tried = new List<object>();
            MatchSimulation sim = Sim;
            sim.Context.Debug.Invulnerable = false;
            var picked = new List<Vector3>();
            foreach (Vector3 place in places)
            {
                if (picked.Count >= most) break;
                if (picked.All(p => Vector3.Distance(p, place) > 3f)) picked.Add(place);
            }
            Vector3 away = View.Level.SurvivorSpawns[0].Position;
            foreach (Vector3 place in picked)
            {
                _noZombies = true;
                yield return Frames(3);
                for (int id = 0; id < 6; id++) Restore(id);
                for (int id = 1; id < 6; id++) Put(id, place.z > 80f ? away : View.Level.RescueZoneCenter + Vector3.right * id * 0.8f);
                Put(0, place);
                yield return Seconds(0.3f);
                // It must be possible to stay there.
                if (Vector3.Distance(Me.Position, place) > 0.5f) continue;
                _noZombies = false;
                int spawned = 0;
                for (int i = 0; i < 40 && spawned < 6; i++)
                {
                    Vector3 wanted = place + Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward * (3f + i % 4);
                    wanted.y = 0f;
                    if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1f, NavMesh.AllAreas) || !HasPath(hit.position, View.Level.Route[0].Position, out _)) continue;
                    var request = new SpawnRequest { Kind = SpawnKind.Horde, Position = hit.position, Clue = Me.Position, HasClue = true, ChaseSpeed = 4.4f, Variant = 1 };
                    if (sim.Context.Horde.TrySpawn(request, out _)) spawned++;
                }
                float began = View.Match.Elapsed;
                yield return Advance(20f, () => Me.Health < 100 || Me.Life != LifeState.Healthy, stepsPerFrame: 30);
                bool hurt = Me.Health < 100 || Me.Life != LifeState.Healthy;
                float nearest = float.MaxValue;
                for (int slot = 0; slot < View.Zombies.Capacity; slot++)
                    if (View.Zombies.Get(slot).Mode != ZombieMode.Inactive) nearest = Mathf.Min(nearest, Vector3.Distance(View.Zombies.Get(slot).Position, Me.Position));
                var entry = new Map { ["at"] = Me.Position, ["zombies"] = spawned, ["hurt"] = hurt, ["nearestZombie"] = nearest, ["afterSeconds"] = View.Match.Elapsed - began };
                tried.Add(entry);
                if (!hurt && spawned > 0)
                {
                    safe.Add(entry);
                    if (safe.Count <= 6) yield return Shot("safe-spot-" + safe.Count, 0.2f);
                }
            }
            _here["spotsTried"] = tried;
            Check("fairness", "no place where zombies cannot hurt a standing player", safe.Count == 0, safe);
        }
    }
}
