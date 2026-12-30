#if QA_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>
    /// A guest whose game was changed: what he sends may spoil his own evening and nobody else's. Two starts of the game as in QaIdle.cs:
    /// "robbed" is the host, "mean" the guest. The first packet is the one that made the host of build 5.3 hang for ever before it was mended.
    /// Before that the host lies as well, see <see cref="LieAboutTheKey"/>.
    /// </summary>
    public sealed partial class QaAgent
    {
        private const float MeanSeconds = 5f;

        /// <summary>Whether this game goes on: its pictures, the longest wait between two of them by the clock on the wall, and the steps of the match.</summary>
        private IEnumerator GoesOn(float seconds, Action<Map> result)
        {
            float from = Time.realtimeSinceStartup, last = from, longest = 0f;
            int frames = 0;
            uint tick = View.Match.Tick;
            while (last - from < seconds)
            {
                yield return null;
                longest = Mathf.Max(longest, Time.realtimeSinceStartup - last);
                last = Time.realtimeSinceStartup;
                frames++;
            }
            result(new Map { ["seconds"] = last - from, ["pictures"] = frames, ["longest wait"] = longest, ["steps"] = (int)(View.Match.Tick - tick) });
        }

        private static bool WentOn(Map map) => (float)map["longest wait"] < 1f && (int)map["steps"] > 0.8f * SimTime.TicksPerSecond * (float)map["seconds"];

        private IEnumerator Robbed()
        {
            yield return Until(() => Shell != null && Shell.Rooms.Session != null && Shell.Menu.Top is LobbyScreen, LoadTimeout, "the lobby");
            PlugIn();
            MatchSession old = Session;
            yield return Press(Key.Enter);
            yield return Until(() => Session != null && Session != old && View != null && !Shell.IsLoading && View.Match.Tick > 60, LoadTimeout, "the match");
            Session.Controls.RestrictTo(Mine);
            _playsOn = true;
            Listen();
            _noZombies = true;
            Sim.Context.Debug.Invulnerable = true;
            Tell("started");
            yield return Told("guest is in", 240f);
            int guest = Enumerable.Range(1, 5).First(id => View.Survivor(id).IsHuman);
            yield return LieAboutTheKey(guest);
            Tell("lies are over");
            float idle = -1f;
            yield return Try(() => TheRoom.Seats[guest].Holder == SeatHolder.Idle, 45f, (ok, s) => idle = ok ? s : -1f);
            Check("mean guest", "he does not touch anything until a bot plays for him", idle >= 0f, new Map { ["after"] = idle, ["seat"] = TheRoom.Seats[guest].Holder });

            Map calm = null, first = null, junk = null;
            yield return GoesOn(2f, m => calm = m);
            Tell("be mean");
            yield return GoesOn(MeanSeconds, m => first = m);
            Check("mean guest", "then he sends an empty command with the last number there is: the match of the host goes on", WentOn(first), new Map { ["before"] = calm, ["after"] = first });
            Tell("survived");
            yield return GoesOn(MeanSeconds + 1.5f, m => junk = m);
            bool sound = Enumerable.Range(0, View.SurvivorCount).All(id => View.Survivor(id).Position.sqrMagnitude < 1e8f);
            Check("mean guest", "and with hundreds of packets of any content as well; the others stay where they are and keep their seats", WentOn(junk) && sound && Enumerable.Range(1, 5).Where(id => id != guest).All(id => TheRoom.Seats[id].Holder == SeatHolder.Bot) && View.Match.Phase != MatchPhase.Ended,
                new Map { ["meanwhile"] = junk, ["seats"] = TheRoom.Seats.Select(s => s.Holder.ToString()).ToList() });
            Tell("over");
        }

#if QA_ONLINE
        /// <summary>Under the seal: a game that was changed has the key as well.</summary>
        private static ITransport LineOf(RoomSession room) => room.Sealed;
#else
        private static ITransport LineOf(RoomSession room) => room.Line;
#endif

        /// <summary>
        /// The other way round, a host whose game was changed: real snapshots in which the guest or a bot holds the key at a friend, a gate or a
        /// breaker that there is not. Until 27/12 17:50 the guest looked the place up and threw an exception. He confirms every packet he takes
        /// in, so the host sees which ones he has refused.
        /// </summary>
        private IEnumerator LieAboutTheKey(int guest)
        {
            RoomSession room = Shell.Rooms.Session;
            NetHost match = room.Host.Match;
            int peer = Enumerable.Range(1, 500).First(id => match.IsIn(id) && match.SurvivorOf(id) == guest), friend = Enumerable.Range(1, 5).First(id => id != guest);
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var world = (int[])typeof(NetHost).GetField("_world", hidden).GetValue(match);
            var layout = (WorldLayout)typeof(NetHost).GetField("_layout", hidden).GetValue(match);
            var lies = new List<(HoldAction Action, int Target)>();
            foreach ((HoldAction action, int count) in new[] { (HoldAction.Revive, layout.Survivors), (HoldAction.HealOther, layout.Survivors), (HoldAction.OpenGate, layout.Gates), (HoldAction.ThrowSwitch, layout.Circles) })
                foreach (int target in new[] { -1, count, 510 }) lies.Add((action, target));
            var data = new byte[NetProtocol.MaxPacketBytes];
            var waiting = new Queue<(uint Number, bool Lie, string What, float At)>();
            var believed = new List<string>();
            uint before = 0;
            int told = 0, truths = 0, confirmed = 0;
            SnapshotSender sender = match.SenderOf(peer);

            void Judge(bool all)
            {
                while (waiting.Count > 0 && (all || Now - waiting.Peek().At > 0.6f))
                {
                    (uint number, bool lie, string what, _) = waiting.Dequeue();
                    Snapshot sent = sender.Sent(number);
                    if (sent.Sequence != number) continue;
                    if (lie) told++;
                    else truths++;
                    if (sent.Acked && lie) believed.Add(what);
                    else if (sent.Acked) confirmed++;
                }
            }

            foreach ((HoldAction action, int target) in lies)
                foreach (int who in new[] { guest, friend })
                    for (int i = 0; i < 4; i++)
                    {
                        // Newer than the last honest one, so it would be what the guest shows until the next.
                        uint tick = View.Match.Tick;
                        yield return Until(() => View.Match.Tick >= tick + 3, 5f, "the match to go on");
                        var forged = (int[])world.Clone();
                        int at = layout.SurvivorAt(who);
                        (forged[at + SurvivorField.Action], forged[at + SurvivorField.ActionTarget], forged[at + SurvivorField.ActionProgress]) = ((int)action, target + 1, 1);
                        int length = sender.Write(data, View.Match.Tick + 1, forged, match.BodyOf(peer), match.BrainOf(peer).LastUsed);
                        var reader = new BitReader(data, length);
                        reader.Read(8);
                        uint number = reader.Read(32);
                        LineOf(room).Send(peer, data, NetProtocol.Seal(data, length));
                        // The one before it was honest, unless the match sent none in between.
                        if (number > 1 && number - 1 != before) waiting.Enqueue((number - 1, false, "", Now));
                        before = number;
                        waiting.Enqueue((number, true, action + " at " + target, Now));
                        Judge(false);
                    }
            yield return Seconds(0.7f);
            Judge(true);
            Check("mean host", "the guest refuses every picture with such a key and takes in the honest ones between them", told >= 80 && believed.Count == 0 && confirmed > 0.8f * truths,
                new Map { ["lies"] = told, ["believed"] = believed.Distinct().ToList(), ["honest"] = truths, ["confirmed"] = confirmed });
        }

        private IEnumerator Mean()
        {
            yield return Until(() => Shell != null && Shell.Rooms.Session != null, LoadTimeout, "the room");
            PlugIn();
            yield return Until(() => Session != null && View != null && !Shell.IsLoading && View.Match.Tick > 60 && !(Shell.Menu.Top is WaitScreen) && !(Shell.Menu.Top is LobbyScreen), 200f, "the match of the host");
            Session.Controls.RestrictTo(Mine);
            _playsOn = true;
            Listen();
            RoomSession room = Shell.Rooms.Session;
            int errors = _errorCount;
            uint tick = View.Match.Tick;
            Tell("guest is in");
            yield return Told("lies are over", 90f);
            Check("mean host", "a host tells of keys held at friends, gates and breakers that there are not: the guest throws nothing, and his picture goes on",
                _errorCount == errors && View.Match.Tick > tick + 120 && room.Client.State == RoomClientState.Inside && room.Client.Match.State == ClientState.Playing,
                new Map { ["errors"] = _errorCount - errors, ["steps"] = (int)(View.Match.Tick - tick), ["state"] = room.Client.Match.State.ToString() });
            yield return Told("be mean", 90f);
            var data = new byte[NetProtocol.MaxPacketBytes];
            var last = new InputPacket { NewestCommand = uint.MaxValue, Count = 3 };
            float silent = 0f;
            for (float until = Now + 4f, next = 0f; Now < until;)
            {
                // More than once: one of them may get lost.
                if (Now >= next)
                {
                    LineOf(room).Send(0, data, NetProtocol.Seal(data, last.Write(data)));
                    next = Now + 0.5f;
                }
                silent = Mathf.Max(silent, room.Client.Silence);
                yield return null;
            }
            Check("mean guest", "seen from the guest: the host goes on talking after the command with the last number there is", silent < 1.5f && room.Client.State == RoomClientState.Inside, new Map { ["longest silence"] = silent, ["state"] = room.Client.State });
            yield return Told("survived", 20f);

            // Whatever else he can think of: impossible numbers, and packets full of noise. Any kind but the one for going.
            var random = new System.Random(53);
            var input = new InputPacket();
            uint Number() => random.Next(4) == 0 ? uint.MaxValue - (uint)random.Next(3) : random.Next(2) == 0 ? (uint)random.Next(4000) : (uint)random.Next() * 2u;
            int sent = 0;
            for (float until = Now + MeanSeconds; Now < until;)
            {
                yield return null;
                for (int i = 0; i < 4; i++, sent++)
                {
                    int length;
                    if (random.Next(2) == 0)
                    {
                        (input.NewestSnapshot, input.EarlierSnapshots, input.NewestCommand, input.SeenTick) = (Number(), Number(), Number(), Number());
                        input.Count = random.Next(InputPacket.MaxCommands + 1);
                        for (int c = 0; c < input.Count; c++)
                            input.Commands[c] = new SurvivorCommand
                            {
                                Move = new Vector2(random.Next(-1, 2), random.Next(-1, 2)), Yaw = random.Next(360), Pitch = random.Next(-90, 90), Buttons = (CommandButtons)random.Next(1 << 12), SelectWeapon = (WeaponSlot)random.Next(4),
                                InteractKind = (InteractKind)random.Next(16), InteractTargetId = random.Next(-1, 511), Voice = (byte)random.Next(256), Card = (CardAction)random.Next(8), CardOffer = (byte)random.Next(16)
                            };
                        length = input.Write(data);
                    }
                    else
                    {
                        random.NextBytes(data);
                        do data[0] = (byte)random.Next(1, (int)Enum.GetValues(typeof(PacketKind)).Cast<PacketKind>().Max() + 1); while (data[0] == (byte)PacketKind.Bye);
                        length = random.Next(1, 250);
                    }
                    // Every fourth one past the seal, as somebody without the key would send it.
                    ITransport line = sent % 4 == 0 ? room.Line : LineOf(room);
                    line.Send(0, data, NetProtocol.Seal(data, length));
                }
            }
            _here["packets"] = sent;
            yield return Told("over", 30f);
            Check("mean guest", "he has sent hundreds of them", sent > 300, new Map { ["packets"] = sent, ["state"] = room.Client.State });
        }
    }
}
#endif
