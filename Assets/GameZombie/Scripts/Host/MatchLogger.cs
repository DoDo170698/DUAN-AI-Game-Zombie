using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    /// <summary>Writes the balance log: one JSON object per line, each with the seed and the match time (04-game-design.md section 11.1).</summary>
    public sealed class MatchLogger : IDisposable
    {
        private const float ShotStatsSeconds = 30f, NearDistance = 25f;

        /// <summary>Near is when it first came within reach of somebody who stands, or -1.</summary>
        private struct Special { public int Slot, PartsLost; public SpecialKind Kind; public float Born, Near; }

        private readonly MatchRunner _runner;
        private readonly Func<IMatchView> _view;
        private readonly TextWriter _writer;
        private readonly bool _ownsWriter;
        private readonly StringBuilder _line = new StringBuilder(256);
        private float _nextShotStats = ShotStatsSeconds;
        private uint _lastTick = uint.MaxValue;
        /// <summary>By survivor, the team last: the offer on the table and the one before.</summary>
        private readonly CardOffer[] _offers = new CardOffer[MatchSimulation.TeamSize + 1], _earlierOffers = new CardOffer[MatchSimulation.TeamSize + 1];
        private readonly List<Special> _specials = new List<Special>(16);
        private int _dead;
        /// <summary>What the stages before this one took, or -1 when they were not played here.</summary>
        private float _runSeconds;

        public MatchLogger(MatchRunner runner, string path) : this(runner, Open(path), true) { }

        internal MatchLogger(MatchRunner runner, TextWriter writer, bool ownsWriter = false)
        {
            _runner = runner;
            _view = () => _runner.View;
            _writer = writer;
            _ownsWriter = ownsWriter;
            runner.GameplayEventRaised += OnEvent;
        }

        /// <summary>For a match without a runner; its events come through <see cref="OnEvent"/>.</summary>
        internal MatchLogger(Func<IMatchView> view, TextWriter writer)
        {
            _view = view;
            _writer = writer;
        }

        private static TextWriter Open(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            return new StreamWriter(path, append: true, new UTF8Encoding(false));
        }

        public void Dispose()
        {
            if (_runner != null) _runner.GameplayEventRaised -= OnEvent;
            _writer.Flush();
            if (_ownsWriter) _writer.Dispose();
        }

        internal void OnEvent(GameplayEvent e)
        {
            IMatchView view = _view();
            // A new match on the same runner starts its clock again.
            if (e.Tick < _lastTick) StartAgain(view);
            if (e.Tick != _lastTick) WatchSpecials(view);
            _lastTick = e.Tick;
            WatchOffers(view);
            float now = view.Match.Elapsed;
            if (now >= _nextShotStats)
            {
                _nextShotStats += ShotStatsSeconds;
                WriteShotStats();
            }

            switch (e.Type)
            {
                case GameplayEventType.MatchStarted: Begin("matchStart"); End(); break;
                case GameplayEventType.PacingChanged:
                    Begin("phaseChanged");
                    Text("phase", ((PacingPhase)e.Param).ToString());
                    Number("teamIntensity", e.Value);
                    End();
                    break;
                case GameplayEventType.HordeWarning: WriteHorde("hordeWarning", e); break;
                case GameplayEventType.HordeStarted: WriteHorde("hordeSpawned", e); break;
                case GameplayEventType.SpawnDeferred:
                    Begin("spawnDeferred");
                    Text("reason", ((DeferReason)e.Param).ToString());
                    Number("count", e.Amount);
                    Number("longestWait", e.Value);
                    End();
                    break;
                case GameplayEventType.ZombieKilled:
                    Begin("zombieKilled");
                    Number("by", e.ActorId);
                    Text("weapon", ((WeaponId)e.Param2).ToString());
                    Flag("head", (HitZone)e.Param == HitZone.Head);
                    Number("distance", e.Value);
                    End();
                    break;
                case GameplayEventType.SurvivorDamaged:
                    Begin("damageTaken");
                    Number("survivor", e.TargetId);
                    Number("amount", e.Amount);
                    Number("bleedoutLost", e.Value);
                    End();
                    break;
                case GameplayEventType.SurvivorDowned: WriteVictim("survivorDowned", e); break;
                case GameplayEventType.SurvivorDied:
                    _dead |= 1 << e.TargetId;
                    WriteVictim("survivorDied", e);
                    break;
                case GameplayEventType.ReviveStarted: WritePair("reviveStarted", e); break;
                case GameplayEventType.SurvivorRevived: WritePair("reviveFinished", e); break;
                case GameplayEventType.ReviveCancelled: WritePair("reviveCancelled", e); break;
                case GameplayEventType.Healed: WritePair("medkitUsed", e); break;
                case GameplayEventType.PickupTaken:
                    Begin("itemPicked");
                    Number("survivor", e.ActorId);
                    Text("kind", ((PickupKind)e.Param).ToString());
                    if (e.Param == (byte)PickupKind.Gun) Text("weapon", ((WeaponId)e.Amount).ToString());
                    if (e.Param == (byte)PickupKind.Gear) Text("gear", ((GearKind)e.Amount).ToString());
                    Number("item", e.TargetId);
                    End();
                    break;
                // One line for a horde, with how many sides it comes from.
                case GameplayEventType.BellRung when e.Param == 0:
                    Begin("bellRung");
                    Number("zombies", e.Amount);
                    Number("sides", e.Param2);
                    Number("inSeconds", e.Value);
                    End();
                    break;
                case GameplayEventType.HornStarted:
                    Begin("hornStarted");
                    Number("by", e.ActorId);
                    Place(e.Position);
                    End();
                    break;
                case GameplayEventType.KaraokeStarted:
                    Begin("karaokeStarted");
                    Number("by", e.ActorId);
                    Number("set", e.TargetId);
                    Place(e.Position);
                    End();
                    break;
                case GameplayEventType.StashTaken:
                    Begin("stashTaken");
                    Number("survivor", e.ActorId);
                    Number("item", e.TargetId);
                    Number("zombies", e.Amount);
                    End();
                    break;
                case GameplayEventType.BotWarped:
                    Begin("botWarped");
                    Number("survivor", e.ActorId);
                    Number("distance", e.Value);
                    Place(e.Position);
                    End();
                    break;
                case GameplayEventType.GateActivated:
                    Begin("gateActivated");
                    Number("gate", e.TargetId);
                    Number("by", e.ActorId);
                    End();
                    break;
                case GameplayEventType.RescueCalled:
                    WriteShotStats();
                    Begin("rescueActivated");
                    Number("by", e.ActorId);
                    Number("holdoutSeconds", e.Value);
                    End();
                    break;
                case GameplayEventType.RescueArrived: Begin("zoneOpened"); End(); break;
                case GameplayEventType.StageHoldStarted:
                    WriteShotStats();
                    Begin("stageHold");
                    Number("by", e.ActorId);
                    Number("holdoutSeconds", e.Value);
                    End();
                    break;
                case GameplayEventType.SafeDoorOpened: Begin("safeDoorOpened"); End(); break;
                case GameplayEventType.SafeDoorClosed: Begin("safeRoomClosed"); Number("by", e.ActorId); End(); break;
                case GameplayEventType.SurvivorReturned:
                    Begin("survivorReturned");
                    Number("survivor", e.ActorId);
                    Text("lostCard", ((CardId)e.Param).ToString());
                    // Not dead before: he lay outside when the door shut.
                    Flag("leftOutside", (_dead & 1 << e.ActorId) == 0);
                    End();
                    _dead &= ~(1 << e.ActorId);
                    break;
                case GameplayEventType.RouteChosen: WriteRoute(view.Run.State, e.Param); break;
                case GameplayEventType.BodyTaken: WritePair("bodyTaken", e); break;
                case GameplayEventType.StageEnded:
                    WriteShotStats();
                    Begin("stageEnded");
                    Number("runSeconds", e.Value);
                    End();
                    _runSeconds = e.Value;
                    _writer.Flush();
                    break;
                case GameplayEventType.CardTaken: WritePick("cardPicked", e.ActorId, (CardId)e.Param); break;
                case GameplayEventType.TeamCardTaken: WritePick("cardPicked", -1, (CardId)e.Param); break;
                case GameplayEventType.SpecialSpawned:
                    _specials.Add(new Special { Slot = e.TargetId, Kind = (SpecialKind)e.Param, Born = now, Near = -1f });
                    WriteSpecial("specialSpawned", e);
                    Place(e.Position);
                    End();
                    break;
                case GameplayEventType.SpecialPartBroken:
                    // A porter is countered with its second basket.
                    bool porter = e.Param == (byte)SpecialKind.Porter, more = porter && CountPart(e.TargetId) < 2;
                    WriteSpecial(more ? "specialPartBroken" : "specialCountered", e);
                    if (porter) Text("part", e.Param2 == 0 ? "front" : "rear");
                    Number("by", e.ActorId);
                    if (!more) Text("how", HowCountered((SpecialKind)e.Param));
                    End();
                    break;
                case GameplayEventType.ShockArc:
                    Begin("shocked");
                    Number("survivor", e.ActorId);
                    Number("zombie", e.TargetId);
                    Number("amount", e.Amount);
                    Number("link", e.Param);
                    End();
                    break;
                case GameplayEventType.ShockBurst:
                    Begin("lastShock");
                    Number("zombie", e.TargetId);
                    End();
                    break;
                case GameplayEventType.PorterSweep:
                    Begin("swept");
                    Number("zombie", e.TargetId);
                    Number("hit", e.Amount);
                    End();
                    break;
                case GameplayEventType.SurvivorThrown:
                    Begin("thrown");
                    Number("survivor", e.ActorId);
                    Number("zombie", e.TargetId);
                    Number("distance", e.Value);
                    End();
                    break;
                case GameplayEventType.SpecialKilled:
                    WriteSpecial("specialKilled", e);
                    Number("by", e.ActorId);
                    Text("how", e.Param2 == 1 ? HowCountered((SpecialKind)e.Param) : "health");
                    WriteAges(Forget(e.TargetId), now);
                    End();
                    break;
                case GameplayEventType.ZombieRemoved:
                    Special gone = Forget(e.TargetId);
                    if (gone.Kind != SpecialKind.None) WriteLeft(gone, now);
                    break;
                case GameplayEventType.ZombieAlerted when e.Param == (byte)NoiseKind.Voice:
                    Begin("voiceNoise");
                    Number("survivor", e.ActorId);
                    Number("zombie", e.TargetId);
                    if (e.ActorId >= 0) Number("distance", Vector3.Distance(view.Survivor(e.ActorId).Position, e.Position));
                    End();
                    break;
                case GameplayEventType.MarkPlaced when e.Param2 == 1:
                    Begin("targetCalled");
                    Number("survivor", e.ActorId);
                    Text("kind", ((MarkKind)e.Param).ToString());
                    End();
                    break;
                case GameplayEventType.BossArrived: WriteBoss("1", e); break;
                case GameplayEventType.BossSpeakerBroken when e.Param < BossConfig.Stages: WriteBoss((e.Param + 1).ToString(CultureInfo.InvariantCulture), e); break;
                case GameplayEventType.BossKilled: WriteBoss("killed", e); break;
                case GameplayEventType.MatchEnded:
                    foreach (Special left in _specials) WriteLeft(left, now);
                    _specials.Clear();
                    WriteShotStats();
                    Begin("matchEnded");
                    Text("result", ((MatchResult)e.Param).ToString());
                    Text("reason", ((LossReason)e.Param2).ToString());
                    Number("escaped", e.Amount);
                    End();
                    if (view.Run.State.StageCount > 0)
                    {
                        Begin("runEnded");
                        Text("result", ((MatchResult)e.Param).ToString());
                        if (_runSeconds >= 0f) Number("runSeconds", _runSeconds + now);
                        End();
                    }
                    _writer.Flush();
                    break;
            }
        }

        private void StartAgain(IMatchView view)
        {
            _nextShotStats = ShotStatsSeconds;
            _specials.Clear();
            _dead = 0;
            Array.Clear(_offers, 0, _offers.Length);
            Array.Clear(_earlierOffers, 0, _earlierOffers.Length);
            RunViewState run = view.Run.State;
            if (run.Stage == 0) _runSeconds = 0f;
            if (run.StageCount == 0) return;
            Begin("stageStarted");
            Text("mark", run.Plan.Mark.ToString());
            Text("first", run.Plan.First.ToString());
            Text("second", run.Plan.Second.ToString());
            Number("doors", run.Plan.Doors);
            End();
        }

        // Cards: no event tells about an offer, so they are read with every event ------------------------------------------

        private void WatchOffers(IMatchView view)
        {
            for (int id = 0; id < view.SurvivorCount; id++) WatchOffer(id, view.Cards.Hand(id).Offer);
            WatchOffer(_offers.Length - 1, view.Cards.Team.Offer);
        }

        private void WatchOffer(int place, in CardOffer offer)
        {
            if (offer.Number == _offers[place].Number) return;
            _earlierOffers[place] = _offers[place];
            _offers[place] = offer;
            if (offer.Number == 0) return;
            Begin("cardOffered");
            Number("survivor", place == _offers.Length - 1 ? -1 : place);
            Number("offer", offer.Number);
            Text("a", offer.A.ToString());
            Text("b", offer.B.ToString());
            Text("c", offer.C.ToString());
            End();
        }

        /// <param name="survivor">-1 for the team.</param>
        private void WritePick(string name, int survivor, CardId card)
        {
            int place = survivor < 0 ? _offers.Length - 1 : survivor;
            CardOffer from = Has(_earlierOffers[place], card) ? _earlierOffers[place] : _offers[place];
            Begin(name);
            Number("survivor", survivor);
            Number("offer", from.Number);
            Text("card", card.ToString());
            End();
        }

        private static bool Has(in CardOffer offer, CardId card) => offer.Number != 0 && (offer.A == card || offer.B == card || offer.C == card);

        // Special zombies --------------------------------------------------------------------------------------------------

        private void WatchSpecials(IMatchView view)
        {
            for (int i = 0; i < _specials.Count; i++)
            {
                Special special = _specials[i];
                if (special.Near >= 0f) continue;
                Vector3 position = view.Zombies.Get(special.Slot).Position;
                for (int id = 0; id < view.SurvivorCount && special.Near < 0f; id++)
                    if (view.Survivor(id).Life == LifeState.Healthy && Vector3.Distance(view.Survivor(id).Position, position) <= NearDistance) special.Near = view.Match.Elapsed;
                _specials[i] = special;
            }
        }

        private Special Forget(int slot)
        {
            int index = _specials.FindIndex(special => special.Slot == slot);
            if (index < 0) return new Special { Near = -1f };
            Special found = _specials[index];
            _specials.RemoveAt(index);
            return found;
        }

        /// <returns>How many parts it has lost with this one.</returns>
        private int CountPart(int slot)
        {
            int index = _specials.FindIndex(special => special.Slot == slot);
            if (index < 0) return 0;
            Special found = _specials[index];
            found.PartsLost++;
            _specials[index] = found;
            return found.PartsLost;
        }

        private static string HowCountered(SpecialKind kind)
        {
            switch (kind)
            {
                case SpecialKind.Helmet: return "helmetOff";
                case SpecialKind.Speaker: return "speakerShot";
                case SpecialKind.Mannequin: return "cracked";
                case SpecialKind.Showman: return "speakersBroken";
                case SpecialKind.Cable: return "stopped";
                case SpecialKind.Porter: return "basketsBroken";
                default: return "countered";
            }
        }

        /// <summary>The line stays open.</summary>
        private void WriteSpecial(string name, in GameplayEvent e)
        {
            Begin(name);
            Text("kind", ((SpecialKind)e.Param).ToString());
            Number("zombie", e.TargetId);
        }

        private void WriteAges(in Special special, float now)
        {
            if (special.Kind == SpecialKind.None) return;
            Number("lifeSeconds", now - special.Born);
            if (special.Near >= 0f) Number("nearSeconds", now - special.Near);
        }

        /// <summary>Nobody killed it.</summary>
        private void WriteLeft(in Special special, float now)
        {
            Begin("specialLeft");
            Text("kind", special.Kind.ToString());
            Number("zombie", special.Slot);
            WriteAges(special, now);
            End();
        }

        private void WriteBoss(string phase, in GameplayEvent e)
        {
            Begin("bossPhase");
            Text("phase", phase);
            Number("by", e.ActorId);
            End();
        }

        private void WriteRoute(in RunViewState run, int place)
        {
            Begin("routeChosen");
            Text("road", place == 0 ? "A" : "B");
            Text("mark", (place == 0 ? run.OfferA : run.OfferB).Mark.ToString());
            Text("other", (place == 0 ? run.OfferB : run.OfferA).Mark.ToString());
            End();
        }

        private void WriteHorde(string name, in GameplayEvent e)
        {
            Begin(name);
            Text("kind", ((SpawnKind)e.Param2).ToString());
            Number("count", e.Amount);
            Number("directions", e.Param);
            Place(e.Position);
            End();
        }

        private void WriteVictim(string name, in GameplayEvent e)
        {
            Begin(name);
            Number("survivor", e.TargetId);
            Place(e.Position);
            End();
        }

        private void WritePair(string name, in GameplayEvent e)
        {
            Begin(name);
            Number("by", e.ActorId);
            Number("survivor", e.TargetId);
            End();
        }

        private void WriteShotStats()
        {
            IMatchView view = _view();
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref view.Survivor(id);
                Begin("shotStats");
                Number("survivor", id);
                Flag("human", s.IsHuman);
                Text("weapon", s.Primary.Id.ToString());
                Number("fired", s.Stats.ShotsFired);
                Number("hit", s.Stats.ShotsHit);
                Number("kills", s.Stats.Kills);
                Number("magazine", s.Primary.Magazine);
                Number("reserve", s.Primary.Reserve);
                End();
            }
        }

        private void Begin(string name)
        {
            _line.Clear();
            IMatchView view = _view();
            _line.Append("{\"event\":\"").Append(name).Append("\",\"seed\":").Append(view.Match.Seed.ToString(CultureInfo.InvariantCulture));
            if (view.Run.State.StageCount > 0)
            {
                _line.Append(",\"run\":").Append(view.Run.State.Seed.ToString(CultureInfo.InvariantCulture));
                Number("stage", view.Run.State.Stage);
            }
            Number("t", view.Match.Elapsed);
        }

        private void End() => _writer.WriteLine(_line.Append('}').ToString());

        // Names and enum values contain nothing that needs escaping.
        private void Text(string key, string value) => _line.Append(",\"").Append(key).Append("\":\"").Append(value).Append('"');
        private void Flag(string key, bool value) => _line.Append(",\"").Append(key).Append("\":").Append(value ? "true" : "false");
        private void Number(string key, float value) =>
            _line.Append(",\"").Append(key).Append("\":").Append(value.ToString("0.##", CultureInfo.InvariantCulture));

        private void Place(Vector3 position)
        {
            Number("x", position.x);
            Number("z", position.z);
        }
    }
}
