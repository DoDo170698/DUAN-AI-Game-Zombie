"""Voices between the people of a room.

    python -X utf8 -I tools/qa/voice.py <table> <table> [...]    the tables of -gz-voice-log, one per game, all of one machine

Prints for every listener and speaker how long a word takes from the mouth to the loudspeaker, how many packets were lost
or came too late, and how loud it was by distance. Exit code 0: 95 of 100 packets are heard within 0.2 seconds (VC-02) and
less than one of 100 is missing.

As a module it is the wire between two games for "qa.py voice": it carries the packets of a guest to the host and back,
counts them by the phase that the agent writes into a file, and in some phases it sends what nobody honest would send.
"""
import bisect
import collections
import csv
import math
import os
import random
import select
import socket
import statistics
import sys
import threading
import time

VOICE, HEADER, CHECK = 11, 8, 4
MANNERS = ('Near', 'Radio', 'Room')
PACKET = 0.04  # seconds of sound in one packet
FALLOFF = ((0.0, 1.0), (0.06, 1.0), (0.25, 0.6), (0.5, 0.32), (0.75, 0.14), (1.0, 0.0))


# Tables --------------------------------------------------------------------------------------------

def read(path):
    said, heard = [], []
    with open(path, encoding='utf-8') as file:
        for row in csv.DictReader(file):
            try:
                if row['what'] == 'said':
                    said.append((float(row['utc']), int(row['seat']), int(row['number']), int(row['loudness'])))
                elif row['what'] == 'heard':
                    heard.append({'utc': float(row['utc']), 'seat': int(row['seat']), 'number': int(row['number']), 'manner': row['manner'], 'loudness': int(row['loudness']), 'metres': float(row['metres']),
                                  'reach': float(row['reach']), 'rms': float(row['rms']), 'delay': float(row['delay']), 'received': int(row['received']), 'lost': int(row['lost']), 'late': int(row['late'])})
            except (TypeError, ValueError, KeyError):
                continue  # the last line of a game that was stopped
    return said, heard


def ways(tables):
    """Every packet that was heard together with the moment it was said: speaker, listener, row, seconds from the mouth to the loudspeaker."""
    spoken = collections.defaultdict(list)
    for said, _ in tables.values():
        for utc, seat, number, _ in said:
            spoken[seat, number].append(utc)
    for times in spoken.values():
        times.sort()
    for listener, (_, heard) in tables.items():
        for row in heard:
            times = spoken.get((row['seat'], row['number']), [])
            at = bisect.bisect_right(times, row['utc']) - 1
            # A number comes again after 43 minutes. What left before the clock of this game was exact may seem to come a little early.
            if at >= 0 and row['utc'] - times[at] < 3:
                yield row['seat'], listener, row, row['utc'] - times[at] + PACKET


def quantile(values, share):
    values = sorted(values)
    return values[min(len(values) - 1, int(share * len(values)))] if values else float('nan')


def wanted(share):
    """How loud a voice should be at this share of its reach, as in RoomVoices."""
    for (x0, y0), (x1, y1) in zip(FALLOFF, FALLOFF[1:]):
        if share <= x1:
            return y0 + (y1 - y0) * (share - x0) / (x1 - x0)
    return 0.0


def missing(heard, seat):
    """Received, lost and late packets of one speaker. The counters begin anew when somebody else gets the seat."""
    received = lost = late = 0
    last = None
    for row in heard:
        if row['seat'] != seat:
            continue
        if last is None or row['received'] < last['received']:
            last = {'received': 0, 'lost': 0, 'late': 0}
        received += row['received'] - last['received']
        lost += row['lost'] - last['lost']
        late += row['late'] - last['late']
        last = row
    return received, lost, late


def really_lost(said, rows, seat):
    """What the speaker has said, the listener should have heard and did not. The game counts every gap in the numbers, but the host
    keeps a soft word back from whoever stands too far away for it, and that is no loss. Returns heard, lost, kept back."""
    spoken = sorted((utc, number, loudness) for utc, who, number, loudness in said if who == seat)
    times = [utc for utc, _, _ in spoken]
    found = []
    for row in rows:
        at = bisect.bisect_right(times, row['utc']) - 1
        while at >= 0 and row['utc'] - times[at] < 3 and spoken[at][1] != row['number']:
            at -= 1
        if at >= 0 and row['utc'] - times[at] < 3:
            found.append((at, row))
    lost = kept = 0
    for (a, before), (b, after) in zip(found, found[1:]):
        if not 1 < b - a <= 50:
            continue  # nothing between them, or he was away for a while
        for _, _, loudness in spoken[a + 1:b]:
            reach = 28 if loudness >= 200 else 16 if loudness >= 80 else 8
            near = max(before['metres'], after['metres']) <= reach - 0.5 or before['manner'] != 'Near' and after['manner'] != 'Near'
            lost, kept = lost + near, kept + (not near)
    return len(found), lost, kept


def show_ways(tables, most=0.2, quiet=False, gone_most=0.01):
    """One line for each pair, and whether all of them keep the limits."""
    by_pair = collections.defaultdict(list)
    for speaker, listener, row, seconds in ways(tables):
        by_pair[speaker, listener].append((row, seconds))
    good = bool(by_pair)
    every = []
    for (speaker, listener), rows in sorted(by_pair.items()):
        seconds = [s for _, s in rows]
        every += seconds
        _, gaps, late = missing(tables[listener][1], speaker)
        speech = next((said for said, _ in tables.values() if any(who == speaker for _, who, _, _ in said)), [])
        received, lost, kept = really_lost(speech, [row for row, _ in rows], speaker)
        gone = (lost + late) / max(1, received + lost + late)
        fine = quantile(seconds, 0.95) <= most and gone <= gone_most
        good &= fine
        if not quiet:
            print('   %s seat %d heard by %s: %d packets, mouth to ear %.0f ms (half), %.0f ms (95 of 100), longest %.0f ms; lost %d, late %d of %d = %.1f %% (%d kept back as too soft for the distance, %d gaps counted by the game); %s' % (
                'ok  ' if fine else 'FAIL', speaker, listener, len(rows), 1000 * quantile(seconds, 0.5), 1000 * quantile(seconds, 0.95), 1000 * max(seconds), lost, late, received + lost + late, 100 * gone, kept, gaps,
                ', '.join('%s %d' % item for item in collections.Counter(r['manner'] for r, _ in rows).most_common())))
    if every:
        print('   all together: %d packets, %.0f ms (half), %.0f ms (95 of 100, at most %.0f), longest %.0f ms' % (len(every), 1000 * quantile(every, 0.5), 1000 * quantile(every, 0.95), 1000 * most, 1000 * max(every)))
    else:
        print('   FAIL nobody has heard anything')
    return good


def show_distances(tables):
    """Louder when near, by share of the reach, compared with the curve the game wants."""
    steps = collections.defaultdict(list)
    for _, heard in tables.values():
        for row in heard:
            if row['manner'] == 'Near' and row['reach'] > 1:
                steps[min(12, int(10 * row['metres'] / row['reach']))].append(row['rms'] ** 2)
    if not steps:
        return
    loud = {step: statistics.fmean(v) ** 0.5 for step, v in steps.items()}
    print('   loudness by share of the reach: ' + ', '.join('%d-%d %%: %.3f (%d)' % (10 * s, 10 * s + 10, loud[s], len(steps[s])) for s in sorted(steps)))


# The wire --------------------------------------------------------------------------------------------

def checksum(data):
    value = 2166136261 ^ 0x5A4D3247
    for byte in data:
        value = (value ^ byte) * 16777619 & 0xFFFFFFFF
    value ^= value >> 15
    value = value * 0x85EBCA6B & 0xFFFFFFFF
    return value ^ value >> 13


def seal(content):
    return bytes(content) + checksum(content).to_bytes(4, 'little')


def is_sealed(packet):
    return len(packet) > CHECK and checksum(packet[:-CHECK]) == int.from_bytes(packet[-CHECK:], 'little')


def voice(packet):
    """Seat, body, manner, number and loudness, or None when it is no voice."""
    if len(packet) <= HEADER + CHECK or packet[0] != VOICE:
        return None
    return packet[1] & 7, packet[1] >> 3 & 7, packet[1] >> 6, packet[3] | packet[4] << 8, packet[7]


class Relay(threading.Thread):
    """Between one guest and the host. Phases begin when the agent of a game writes their name into the file."""

    def __init__(self, port, host, path):
        super().__init__(daemon=True)
        self.host, self.path = ('127.0.0.1', host), path
        self.front, self.back = (socket.socket(socket.AF_INET, socket.SOCK_DGRAM) for _ in range(2))
        self.front.bind(('127.0.0.1', port))
        self.back.bind(('127.0.0.1', 0))
        for end in (self.front, self.back):
            end.setsockopt(socket.SOL_SOCKET, socket.SO_RCVBUF, 1 << 20)
        self.guest = None
        self.phase, self.since, self.over = '', time.time(), False
        self.phases, self.counts = [], collections.defaultdict(collections.Counter)
        # Every voice: when, which way, how many bytes, and what stands in it.
        self.voices = []
        self.last = None
        self.unsealed = self.sent = 0

    def look(self):
        try:
            with open(self.path, encoding='utf-8-sig') as file:
                name = file.read().strip()
        except OSError:
            return
        if name and name != self.phase:
            self.phase, self.since = name, time.time()
            self.phases.append((name, self.since))

    def run(self):
        looked = forged = 0.0
        dice = random.Random(5)
        while not self.over:
            now = time.time()
            if now - looked > 0.02:
                looked = now
                self.look()
            try:
                ready = select.select([self.front, self.back], [], [], 0.004)[0]
            except (OSError, ValueError):
                return
            for end in ready:
                for _ in range(64):
                    try:
                        end.setblocking(False)
                        packet, address = end.recvfrom(4096)
                    except (BlockingIOError, ConnectionResetError, OSError):
                        break
                    if end is self.front:
                        self.guest = address
                        self.note('up', packet)
                        self.back.sendto(packet, self.host)
                        self.answer(packet, dice)
                    elif self.guest:
                        self.note('down', packet)
                        self.front.sendto(packet, self.guest)
            if self.phase in ('attack-flood', 'attack-garbage') and now - forged > 0.01 and self.last:
                forged = now
                self.attack(dice)

    def between(self, name, way, after=0.35):
        """The voices of a phase without its first moment, which still belongs to the one before, and its last, in which the next one may have begun."""
        found = []
        for i, (phase, since) in enumerate(self.phases):
            until = self.phases[i + 1][1] - 0.1 if i + 1 < len(self.phases) else since + 99
            if phase == name:
                found += [v for v in self.voices if v[1] == way and since + after <= v[0] <= until]
        return found

    def seconds(self, name):
        return sum((self.phases[i + 1][1] if i + 1 < len(self.phases) else since) - since for i, (phase, since) in enumerate(self.phases) if phase == name)

    def note(self, way, packet):
        count = self.counts[self.phase]
        count[way + ' packets'] += 1
        count[way + ' bytes'] += len(packet)
        said = voice(packet)
        if not said:
            return
        self.unsealed += not is_sealed(packet)
        count[way + ' voices'] += 1
        count[way + ' voice bytes'] += len(packet)
        count['longest voice'] = max(count['longest voice'], len(packet))
        self.voices.append((time.time(), way, len(packet)) + said)
        if way == 'up':
            self.last = packet

    def throw(self, content):
        self.sent += 1
        self.counts[self.phase]['forged'] += 1
        try:
            self.back.sendto(content, self.host)
        except OSError:
            pass

    def renamed(self, packet, seat=None, number=None):
        content = bytearray(packet[:-CHECK])
        if seat is not None:
            content[1] = content[1] & ~7 | seat
        if number is not None:
            content[3], content[4] = number & 255, number >> 8 & 255
        return seal(content)

    def answer(self, packet, dice):
        said = voice(packet)
        if not said:
            return
        if self.phase == 'attack-copies':
            for _ in range(2):
                self.throw(packet)
        elif self.phase == 'attack-forged':
            # For the host, for a bot, for a seat that does not exist, and through a body that is not his.
            for seat in (0, 2, 5, 7):
                self.throw(self.renamed(packet, seat, said[3] + 500))
            content = bytearray(self.renamed(packet)[:-CHECK])
            content[1] = content[1] & 7 | 4 << 3 | 1 << 6
            self.throw(seal(content))

    def attack(self, dice):
        """Three hundred a second, with numbers that go on; or what is no voice at all behind the mark of one."""
        if self.phase == 'attack-flood':
            number = self.last[3] | self.last[4] << 8
            for step in range(3):
                self.last = self.renamed(self.last, number=(number + step + 1) & 0xFFFF)
                self.throw(self.last)
            return
        kind = dice.randrange(5)
        length = dice.choice((1, 4, 7, 8, 9, 12, 100, 331, 332, 400, 1100))
        content = bytearray(dice.randrange(256) for _ in range(length))
        content[0] = VOICE
        if kind == 1 and length > 2:
            content[1] = 1
            content[2] = dice.randrange(256)
        packet = seal(content)
        if kind == 2:
            packet = packet[:-1] + bytes([packet[-1] ^ 1])
        if kind == 3:
            packet = bytes(self.last[:dice.randrange(1, len(self.last))])
        if kind == 4:
            packet = seal(self.last[:-CHECK] + bytes(dice.randrange(1, 300)))
        self.throw(packet)

    def close(self):
        self.over = True
        self.join(2)
        self.front.close()
        self.back.close()


def judge(relay, guest_table, host_table):
    """What the wire and the tables of both say about the phases of tools/qa/agent/QaVoice.cs."""
    good = True

    def check(what, fine, seen):
        nonlocal good
        good &= bool(fine)
        print('   %s %s: %s' % ('ok  ' if fine else 'FAIL', what, seen))

    count = relay.counts
    print('   phases on the wire: ' + ', '.join('%s up %d down %d' % (name, count[name]['up voices'], count[name]['down voices']) for name, _ in relay.phases))
    seen = {name for name, _ in relay.phases}
    check('[harness] the wire reads the packets as the game writes them', relay.unsealed == 0 and count['lobby-switch-on']['up voices'] > 0, '%d with a wrong checksum' % relay.unsealed)
    for name in ('lobby-switch-off', 'lobby-microphone-off', 'lobby-key-up', 'quiet'):
        check('[VC-03] not one voice leaves the guest in the phase ' + name, name in seen and not relay.between(name, 'up'), len(relay.between(name, 'up')))
    for name in ('lobby-switch-on', 'lobby-key-down', 'at-02', 'radio', 'results'):
        check('[VC-03] voices leave the guest in the phase ' + name, count[name]['up voices'] > 10, count[name]['up voices'])
    # A voice that was near a moment ago carries on for a while.
    check('[VC-03] the host sends nothing to somebody who is out of hearing', 'at-45' in seen and not relay.between('at-45', 'down', 1.2), len(relay.between('at-45', 'down', 1.2)))
    check('[VC-03] but over the radio, once he is dead', count['radio']['down voices'] > 10, count['radio']['down voices'])
    check('[VC-03] nobody else learns that a voice is switched off: it still comes', count['mute-on']['down voices'] > 10, count['mute-on']['down voices'])
    check('[VC-03] nothing goes to somebody who has left', 'left' in seen and not relay.between('left', 'down') and not relay.between('left', 'up'), dict(count['left']))
    longest = max(c['longest voice'] for c in count.values())
    check('[VC-06] a packet is no longer than it should be', 0 < longest <= 335, '%d bytes' % longest)
    # While somebody speaks without a pause 25 packets a second leave.
    rates = []
    for name in seen:
        for way in ('up', 'down'):
            v = relay.between(name, way)
            if len(v) > 40:
                rates.append((len(v) - 1) / (v[-1][0] - v[0][0]))
    check('[VC-06] an honest speaker sends at most 25 packets a second', rates and max(rates) <= 26.5, 'at most %.1f' % max(rates or [0]))
    near = [name for name in seen if name.startswith(('at-0', 'at-1'))]
    print('   while both speak, pauses included: %.1f KB/s of voices each way' % (sum(count[n]['up voice bytes'] + count[n]['down voice bytes'] for n in near) / 2 / 1024 / max(1e-3, sum(relay.seconds(n) for n in near))))

    tables = {'the guest': read(guest_table), 'the host': read(host_table)}
    began = dict(relay.phases)
    order = [t for _, t in relay.phases]
    phase_at = lambda utc: relay.phases[bisect.bisect_right(order, utc) - 1][0] if order and utc >= order[0] else ''
    # The calm line: no attacks, nothing that is being loaded.
    calm = {who: (said, [r for r in heard if not phase_at(r['utc']).startswith(('attack', 'quiet', 'loading')) and phase_at(r['utc'])]) for who, (said, heard) in tables.items()}
    seconds = [s for _, _, _, s in ways(calm)]
    check('[VC-02] 95 of 100 packets are heard within 0.2 s', seconds and quantile(seconds, 0.95) <= 0.2, '%d packets, %.0f ms (half), %.0f ms (95 of 100), longest %.0f ms' % (
        len(seconds), 1000 * quantile(seconds, 0.5), 1000 * quantile(seconds, 0.95), 1000 * max(seconds or [0])))
    # Only while both stand near each other: whoever walks out of hearing leaves a gap that is no loss.
    near_phases = ('lobby-switch-off', 'lobby-switch-on', 'at-02', 'at-05', 'at-08', 'say-talk', 'ear-right', 'ear-left', 'ear-behind', 'ear-near', 'ear-far', 'results')
    fine = gone = 0
    for _, heard in tables.values():
        for a, b in zip(heard, heard[1:]):
            if phase_at(a['utc']) == phase_at(b['utc']) and phase_at(b['utc']) in near_phases and a['seat'] == b['seat'] and b['received'] >= a['received'] and b['utc'] - began.get(phase_at(b['utc']), 0) > 1.2:
                fine += b['received'] - a['received']
                gone += b['lost'] - a['lost'] + b['late'] - a['late']
    check('[VC-02] on a calm line less than 1 of 100 packets is missing', fine > 200 and gone <= 0.01 * (fine + gone), '%d of %d' % (gone, fine + gone))
    loud, reach = {}, {}
    for name in ('at-02', 'at-05', 'at-08', 'at-12', 'at-15', 'at-18'):
        rows = [r for r in tables['the guest'][1] if phase_at(r['utc']) == name and r['utc'] - began.get(name, 0) > 1.2 and r['manner'] == 'Near']
        loud[name] = statistics.fmean([r['rms'] ** 2 for r in rows]) ** 0.5 if rows else 0.0
        reach[name] = statistics.fmean([r['metres'] / max(0.1, r['reach']) for r in rows]) if rows else 9.0
    print('   the host in the ears of the guest: ' + ', '.join('%s %.4f (%.0f %% of the reach, the curve wants %.2f of the full loudness)' % (n, loud[n], 100 * reach[n], wanted(reach[n])) for n in loud))
    steps = [loud[n] for n in ('at-02', 'at-05', 'at-08', 'at-12', 'at-15')]
    check('[VC-03] the farther away, the softer', steps[0] > 0 and all(a > b for a, b in zip(steps, steps[1:])), ', '.join('%.4f' % s for s in steps))
    check('[VC-03] at 8 m he is still well heard, at 18 m not at all', steps[2] > 0.15 * steps[0] and loud['at-18'] < 0.02 * steps[0], '%.0f %% and %.1f %% of the loudness at 2 m' % (100 * steps[2] / max(1e-9, steps[0]), 100 * loud['at-18'] / max(1e-9, steps[0])))
    drop = 20 * math.log10(max(1e-6, steps[0]) / max(1e-6, steps[2]))
    check('[VC-03] from 2 m to 8 m a voice loses 6 to 12 dB', 6 <= drop <= 12, '%.1f dB' % drop)
    flood = count['attack-flood']
    if flood['forged']:
        got = [r for r in tables['the host'][1] if phase_at(r['utc']) == 'attack-flood']
        passed = got[-1]['received'] + got[-1]['late'] - got[0]['received'] - got[0]['late'] if got else 0
        check('[VC-04] of a flood only what one speaker may send gets through', passed <= 30 * 5.5 + 15, '%d of %d in 5 s' % (passed, flood['forged']))
    return good


def main():
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    paths = sys.argv[1:]
    if not paths:
        sys.exit(__doc__)
    names = [os.path.basename(p)[:-4] for p in paths]
    tables = {name: read(path) for name, path in zip(names, paths)}
    for name, (said, heard) in tables.items():
        print('%s: said %d packets as seat %s, heard %d' % (name, len(said), sorted({s for _, s, _, _ in said}), len(heard)))
    good = show_ways(tables)
    show_distances(tables)
    print('PASS' if good else 'FAIL')
    return 0 if good else 1


if __name__ == '__main__':
    sys.exit(main())
