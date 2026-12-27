using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>The rows of 04-ui-spec.md section 7 that need a trial of their own: H-08, H-17, S-09 to S-13.</summary>
    public sealed partial class QaAgent
    {
        private const string EveryAccent = "ẮẰẲẴẶ ẾỀỂỄỆ ỐỒỔỖỘ ỨỪỬỮỰ ỲỴỶỸ Đđ gjpqy 0123456789 ∞";

        private IEnumerator Checklist()
        {
            Check("AC-29", "an automated run is not held back by the screen", QualitySettings.vSyncCount == 0, QualitySettings.vSyncCount);
            yield return OnlyTheMouse();
            yield return Fresh(1, quietBots: true, noZombies: true);
            yield return Refusals();
            yield return HordeArrow();
            yield return Accents();
            yield return FewerFlashes();
            yield return LessShake();
        }

        // H-08 ------------------------------------------------------------------------------------

        private IEnumerator Refusals()
        {
            Restore(_me);
            yield return Seconds(0.3f);
            yield return Tap(Key.Digit4, 0.2f);
            yield return Frames(3);
            Check("AC-25", "H-08: 4 with full health is answered on screen", HudSays(UiText.Reject(RejectReason.HealthFull, InteractKind.None)), HudTexts());
            yield return Seconds(2f);

            // The answer to one thing must not hide the offer of the next one (it did for 1.5 s in the second build).
            int medkit = -1;
            for (int id = 0; id < View.PickupCount && medkit < 0; id++)
                if (View.Pickup(id).Kind == PickupKind.Medkit && View.Pickup(id).Available) medkit = id;
            Sim.Context.Survivors[_me].Medkits = View.Config.Survivor.medkitCarryMax;
            Vector3 item = View.Pickup(medkit).Position, gate = View.Level.Gates[0].SwitchPosition;
            Vector3 besideItem = new Vector3(item.x, 0f, item.z) + Vector3.right * 1.1f, besideGate = View.Level.Route[3].Position;
            if (NavMesh.SamplePosition(besideItem, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) besideItem = hit.position;
            Put(_me, besideItem);
            yield return FacePoint(item);
            yield return Seconds(0.3f);
            bool full = HudSays(UiText.RejectMedkitFull);
            yield return Tap(Key.E, 0.05f);
            bool refused = HudSays(UiText.RejectMedkitFull);
            float at = Now;
            Put(_me, besideGate);
            yield return FacePoint(gate);
            yield return Frames(3);
            float after = Now - at;
            bool offered = HudSays(UiText.Prompt(InteractKind.OpenGate, 0, View));
            Check("AC-25", "the answer to a refused item does not hide the offer of the next thing", full && refused && offered && after < 1.4f,
                new Map { ["said full"] = full, ["refused"] = refused, ["offered"] = offered, ["seconds later"] = after, ["texts"] = HudTexts() });
            Restore(_me);
        }

        // H-17 ------------------------------------------------------------------------------------

        private static object Inside(object owner, string field) => owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);

        private IEnumerator HordeArrow()
        {
            AlertPanel alert = Session.Hud.Root.Q<AlertPanel>();
            var arrow = (GzIcon)Inside(alert, "_arrow");
            var looks = new List<object>();
            float worst = 0f;
            int hidden = 0;
            foreach (float bearing in new[] { 0f, 90f, 200f, 315f })
            {
                Vector3 eye = Camera.main.transform.position;
                Vector3 place = eye + Quaternion.Euler(0f, bearing, 0f) * Vector3.forward * 30f;
                Session.Hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.HordeWarning, ActorId = -1, TargetId = 0, Param = 1, Position = place });
                for (int turn = 0; turn < 4; turn++)
                {
                    yield return Face(bearing + turn * 90f);
                    Vector3 to = place - Camera.main.transform.position;
                    float wanted = Mathf.DeltaAngle(Camera.main.transform.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), shown = (float)Inside(arrow, "_angle");
                    float off = Mathf.Abs(Mathf.DeltaAngle(shown, wanted));
                    if (!Shown(arrow)) hidden++;
                    else worst = Mathf.Max(worst, off);
                    looks.Add(new Map { ["horde at"] = bearing, ["wanted"] = wanted, ["shown"] = shown, ["visible"] = Shown(arrow) });
                    if (bearing == 90f) yield return Shot("arrow-" + turn, 0f);
                }
                yield return Seconds(0.3f);
            }
            Check("AC-25", "H-17: the arrow of the horde points at it while the player turns around", worst <= 3f && hidden == 0, new Map { ["worst"] = worst, ["hidden"] = hidden, ["looks"] = looks });
            Session.Hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.HordeWarning, ActorId = -1, TargetId = 0, Param = 2, Position = Me.Position + Vector3.right * 20f });
            yield return Seconds(0.2f);
            Check("AC-25", "H-17: a horde from two sides has no arrow", HudSays(UiText.AlertHorde) && !Shown(arrow));
            yield return Seconds(3f);
        }

        // S-10 ------------------------------------------------------------------------------------

        private IEnumerator Accents()
        {
            var page = new VisualElement();
            page.style.position = Position.Absolute;
            page.style.left = page.style.right = page.style.top = page.style.bottom = 0f;
            page.style.backgroundColor = new Color(0.05f, 0.08f, 0.1f, 1f);
            page.style.paddingLeft = page.style.paddingTop = 40f;
            Session.Hud.Root.Add(page);
            foreach (string style in new[] { "t-display", "t-title", "t-number", "t-label", "t-button", "t-body", "t-small", "t-ammo" })
            {
                var name = new Label(style);
                name.AddToClassList("t-small");
                page.Add(name);
                var line = new Label(EveryAccent);
                line.AddToClassList(style);
                line.style.alignSelf = Align.FlexStart;
                line.style.marginBottom = 14f;
                page.Add(line);
            }
            yield return Seconds(0.4f);
            var missing = Labels(page).Select(l => (l.text, MissingLetters(l))).Where(x => x.Item2 != null).Select(x => x.Item1 + ": " + x.Item2).ToList();
            Check("AC-25", "S-10: every style has every Vietnamese letter", missing.Count == 0, missing);
            yield return Shot("accents", 0.3f);
            page.RemoveFromHierarchy();
        }

        // S-11, S-12 ------------------------------------------------------------------------------

        private IEnumerator FewerFlashes()
        {
            CombatHud hud = Session.Hud;
            DamageVignette edge = hud.Root.Q<DamageVignette>();
            var vfx = FindAnyObjectByType<CombatVfx>();
            FindRoom(View.Level.Route[1].Position, 8f, 10f, out Vector3 room, out float yaw);
            var seen = new List<Map>();
            foreach (bool still in new[] { false, true })
            {
                Shell.Settings.Edit(s => s.reduceFlashes = still);
                Restore(_me);
                Put(_me, room);
                yield return Face(yaw);
                Sim.Context.Survivors[_me].Health = 20;
                float strongest = 0f, weakest = 1f, pulseLow = 1f, pulseHigh = 0f;
                yield return Seconds(0.8f);
                for (float until = Now + 2.2f; Now < until;)
                {
                    float strength = (float)Inside(edge, "_strength");
                    strongest = Mathf.Max(strongest, strength);
                    weakest = Mathf.Min(weakest, strength);
                    pulseLow = Mathf.Min(pulseLow, hud.Context.Pulse);
                    pulseHigh = Mathf.Max(pulseHigh, hud.Context.Pulse);
                    yield return null;
                }
                yield return Shot(still ? "low-health-still" : "low-health");
                Restore(_me);
                yield return Seconds(1f);
                int lit = 0;
                float brightest = 0f;
                _left = true;
                for (float until = Now + 0.6f; Now < until;)
                {
                    lit = Mathf.Max(lit, vfx.GetComponentsInChildren<Light>().Count(l => l.enabled && l.intensity > 0f));
                    brightest = Mathf.Max(brightest, vfx.FlashScale);
                    yield return null;
                }
                yield return Shot(still ? "firing-still" : "firing", 0f);
                LetGo();
                yield return Seconds(0.8f);
                seen.Add(new Map
                {
                    ["fewer flashes"] = still, ["red edge"] = new Vector2(weakest, strongest), ["pulse"] = new Vector2(pulseLow, pulseHigh), ["muzzle lights"] = lit, ["flash scale"] = brightest
                });
            }
            Shell.Settings.Edit(s => s.reduceFlashes = false);
            _here["flashes"] = seen;
            Vector2 full = (Vector2)seen[0]["red edge"], less = (Vector2)seen[1]["red edge"], beat = (Vector2)seen[0]["pulse"], calm = (Vector2)seen[1]["pulse"];
            Check("AC-25", "S-11: with fewer flashes the red edge is weak and still, the HUD does not pulse and the muzzle lights nothing",
                less.y <= full.y * 0.45f && less.y - less.x < 0.02f && calm.x > 0.99f && beat.y - beat.x > 0.1f && (int)seen[0]["muzzle lights"] > 0 && (int)seen[1]["muzzle lights"] == 0, seen);
        }

        private IEnumerator LessShake()
        {
            var seen = new List<Map>();
            foreach (bool less in new[] { false, true })
            {
                Shell.Settings.Edit(s => s.reduceCameraShake = less);
                // The shake lasts a tenth of a second and its direction is noise, so one shot says little: many pictures are compared.
                float sum = 0f, recoil = 0f;
                int pictures = 0;
                for (int shot = 0; shot < 14; shot++)
                {
                    Restore(_me);
                    Sim.Context.Survivors[_me].Primary = new WeaponState { Id = WeaponId.Shotgun, Magazine = 8, Reserve = 40 };
                    yield return Seconds(0.95f);
                    int before = Me.Primary.Magazine;
                    _left = true;
                    float fired = -1f;
                    for (float until = Now + 0.4f; Now < until;)
                    {
                        yield return null;
                        if (fired < 0f && Me.Primary.Magazine < before) fired = Now;
                        recoil = Mathf.Max(recoil, Mathf.Abs(Me.RecoilPitch));
                        if (fired < 0f || Now > fired + 0.08f) continue;
                        // Only the shake rolls a standing camera.
                        sum += Mathf.Abs(Mathf.DeltaAngle(0f, Camera.main.transform.eulerAngles.z));
                        pictures++;
                    }
                    LetGo();
                }
                float roll = sum / Mathf.Max(1, pictures);
                seen.Add(new Map { ["less shake"] = less, ["mean roll"] = roll, ["pictures"] = pictures, ["recoil"] = recoil });
            }
            Shell.Settings.Edit(s => s.reduceCameraShake = false);
            _here["shake"] = seen;
            float full = (float)seen[0]["mean roll"], reduced = (float)seen[1]["mean roll"];
            Check("AC-25", "S-12: with less shake about a quarter of it is left, and the recoil is the same",
                full > 0.03f && reduced < full * 0.4f && Mathf.Abs((float)seen[0]["recoil"] - (float)seen[1]["recoil"]) < 0.3f, seen);
        }

        // S-09 ------------------------------------------------------------------------------------

        private readonly List<string> _notClickable = new List<string>();

        /// <summary>A click in the middle of a control. It counts only when nothing lies on top of it.</summary>
        private IEnumerator ClickOn(string text)
        {
            VisualElement screen = Shell.Menu.Top;
            Label label = Labels(screen).FirstOrDefault(l => l.text == text);
            if (label == null)
            {
                _notClickable.Add(screen?.GetType().Name + ": no \"" + text + "\"");
                yield break;
            }
            Vector2 at = label.worldBound.center;
            VisualElement hit = label.panel.Pick(at), control = hit;
            while (control != null && !control.ClassListContains("gz-control")) control = control.parent;
            if (control == null || !control.Contains(label))
            {
                _notClickable.Add(screen.GetType().Name + ": \"" + text + "\" is covered by " + (hit == null ? "nothing" : hit.GetType().Name + " " + hit.name));
                yield break;
            }
            foreach (EventType type in new[] { EventType.MouseMove, EventType.MouseDown, EventType.MouseUp })
            {
                var system = new UnityEngine.Event { type = type, mousePosition = at, button = 0, clickCount = 1 };
                using (EventBase e = type == EventType.MouseDown ? PointerDownEvent.GetPooled(system) : type == EventType.MouseUp ? PointerUpEvent.GetPooled(system) : (EventBase)PointerMoveEvent.GetPooled(system))
                {
                    e.target = hit;
                    hit.SendEvent(e);
                }
                yield return Frames(2);
            }
            yield return Seconds(0.3f);
        }

        private IEnumerator FirstCardWithTheMouse()
        {
#if QA_ROGUE
            if (!(Shell.Menu.Top is OpeningScreen)) yield break;
            CardOffer offer = CardOffers.Personal(Shell.Opening.Seed, 0, 0, Shell.Opening.Changed ? 1 : 0, 0u, Shell.Config.Cards);
            yield return ClickOn(UiText.Card(offer[1]));
#else
            yield break;
#endif
        }

        private IEnumerator OnlyTheMouse()
        {
            _notClickable.Clear();
            var way = new List<string>();
            void Now(string wanted)
            {
                string top = Shell.Menu.Top == null ? "match" : Shell.Menu.Top.GetType().Name;
                way.Add(top);
                if (top != wanted) _notClickable.Add("expected " + wanted + ", found " + top);
            }
            yield return AtMenu();
            Now("MainMenuScreen");
            yield return ClickOn("Shotgun");
            bool gun = Shell.Settings.Current.primaryWeapon == WeaponId.Shotgun;
            yield return ClickOn(Word("Súng trường", "Rifle"));
            gun &= Shell.Settings.Current.primaryWeapon == WeaponId.Rifle;
            if (!gun) _notClickable.Add("the guns do not change");
            yield return ClickOn(UiText.Settings);
            Now("SettingsScreen");
            yield return ClickOn(UiText.Back);
            Now("MainMenuScreen");
            yield return ClickOn(UiText.Credits);
            Now("CreditsScreen");
            yield return ClickOn(UiText.Back);
            Now("MainMenuScreen");
            _here["menu entries"] = Labels(Shell.Menu.Top).Select(l => l.text).ToList();
            string play = Labels(Shell.Menu.Top).Select(l => l.text).FirstOrDefault(t => t.StartsWith("Vào trận") || t.StartsWith(Word("Chơi", "Play")) || t.StartsWith(Word("Bắt đầu", "Start")));
            yield return ClickOn(play ?? "Vào trận");
            yield return FirstCardWithTheMouse();
            yield return Until(() => Session != null && View != null && !Shell.IsLoading, LoadTimeout, "the level after a click");
            yield return Seconds(0.5f);
            yield return Press(Key.Escape);
            Now("PauseScreen");
            yield return ClickOn(UiText.Settings);
            Now("SettingsScreen");
            yield return ClickOn(UiText.Back);
            Now("PauseScreen");
            yield return ClickOn(UiText.Resume);
            Now("match");
            yield return Press(Key.Escape);
            yield return ClickOn(UiText.Abandon);
            Now("ConfirmDialog");
            yield return ClickOn(UiText.Stay);
            Now("PauseScreen");
            yield return ClickOn(UiText.Abandon);
            Now("ConfirmDialog");
            // Two texts are the same now; the button of the dialog is the last one.
            Label confirm = Labels(Shell.Menu.Top).LastOrDefault(l => l.text == UiText.Abandon);
            if (confirm == null) _notClickable.Add("no confirmation");
            else yield return ClickOn(UiText.Abandon);
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the menu after giving up with the mouse");
            _here["way of the mouse"] = way;
            Check("AC-25", "S-09: every screen can be reached and left with the mouse alone", _notClickable.Count == 0, _notClickable.ToList());
        }
    }
}
