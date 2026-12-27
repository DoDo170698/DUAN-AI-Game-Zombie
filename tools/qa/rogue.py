"""Adds up whole matches of the roguelite run (docs/team/roguelite-run/04-game-design.md 8.3).

  python -I tools/qa/rogue.py file ...      a report of "qa.py bots" (.json) or matches of the bench (.jsonl)
      --cards     how often each card was in a won and in a lost match
      --specials  every special zombie that lived longer than 60 seconds or was never countered
      --against A one variant is compared with all others, seed by seed

Every variant gets one block. The interval behind the share of won matches is where the true share lies in 95 of 100 cases, so two
variants differ for certain only when the seeds that changed sides lean clearly to one side.
"""
import argparse
import collections
import json
import math
import statistics
import sys


def matches(paths):
    """{variant: [matches]} in the order of the files."""
    found = collections.OrderedDict()
    for path in paths:
        with open(path, encoding='utf-8') as file:
            if path.endswith('.jsonl'):
                rows = [json.loads(line) for line in file if line.strip()]
            else:
                rows = [dict(m['rogue'], variant=v['name'], who=v['idle'], set=v['set']) for v in json.load(file)['scenarios']['bots']['variants'] for m in v['matches'] if m.get('rogue')]
        for row in rows:
            found.setdefault(row['variant'], []).append(row)
    return found


def interval(won, count):
    """Wilson, 95 %."""
    if not count:
        return 0, 100
    z, share = 1.96, won / count
    middle, half = share + z * z / (2 * count), z * math.sqrt(share * (1 - share) / count + z * z / (4 * count * count))
    return 100 * (middle - half) / (1 + z * z / count), 100 * (middle + half) / (1 + z * z / count)


def mean(values):
    values = [v for v in values if v is not None and v >= 0]
    return statistics.mean(values) if values else float('nan')


def spread(values, form='%.0f'):
    values = sorted(v for v in values if v is not None)
    return '-' if not values else (form + ' (' + form + ' to ' + form + ')') % (statistics.median(values), values[0], values[-1])


def block(name, rows):
    won = [m for m in rows if m['result'] == 'Won']
    lost = [m for m in rows if m['result'] != 'Won']
    low, high = interval(len(won), len(rows))
    radio = [m for m in rows if m['radio'] >= 0]
    print('== %s: won %d of %d = %.0f %% (%.0f to %.0f)%s' % (name, len(won), len(rows), 100 * len(won) / len(rows), low, high, '  [' + '; '.join(filter(None, (rows[0].get('set'), rows[0].get('who')))) + ']' if rows[0].get('set') or rows[0].get('who') else ''))
    where = collections.Counter(m['phase'] for m in lost)
    print('   lost: %s; seconds left of the stand %s' % (', '.join('%d in %s' % (n, {'way': 'the streets', 'stand': 'the stand', 'boarding': 'boarding'}[p]) for p, n in where.most_common()) or 'none', spread([m['leftOfTheStand'] for m in lost if m['phase'] == 'stand'])))
    print('   seconds: won %s, lost %s | gates %s | radio %s | stand %s s' % (spread([m['seconds'] for m in won]), spread([m['seconds'] for m in lost]), ', '.join('%.0f' % mean([m['gates'][g] for m in rows if len(m['gates']) > g]) for g in range(2)), spread([m['radio'] for m in radio]), spread([m['holdout'] for m in radio])))
    print('   kills %.0f, a minute %.0f in the streets and %.0f at the stand, player 0 has %.0f %% | hit %.0f %% | most alive %d' % (mean([m['kills'] for m in rows]), mean([m['killsPerMinuteWay'] for m in rows]), mean([m['killsPerMinuteStand'] for m in radio]), mean([m['share0'] for m in rows]), mean([m['hitPercent'] for m in rows]), max(m['mostAlive'] for m in rows)))
    before = [sum(1 for d in m['downs'] if m['radio'] < 0 or d[0] < m['radio']) for m in rows]
    print('   downs: won %.1f, lost %.1f, before the radio %.1f | revived %.0f %% | deaths %.1f | damage %.0f, by special zombies %.0f | warps %.1f' % (mean([len(m['downs']) for m in won]), mean([len(m['downs']) for m in lost]), mean(before), 100 * sum(len(m['revives']) for m in rows) / max(1, sum(len(m['downs']) for m in rows)), mean([len(m['deaths']) for m in rows]), mean([m['damage'] for m in rows]), mean([m['damageBySpecials'] for m in rows]), mean([m['warps'] for m in rows])))
    dry = [m['dryAt'] for m in rows if m['dryAt'] >= 0]
    print('   ammunition: %.0f %% at the radio, %.0f %% at the end, all bags empty in %d matches (at %s s) | boxes %.1f, before the radio %.1f, halves %.1f | medkits used %.1f' % (mean([m['reserveAtRadio'] for m in radio]), mean([m['reserveAtEnd'] for m in rows]), len(dry), spread(dry), mean([m['ammoBoxes'] for m in rows]), mean([m['ammoBoxesBeforeRadio'] for m in rows]), mean([m['ammoHalves'] for m in rows]), mean([m['medkitsUsed'] for m in rows])))
    count = [sum(len(o) for o in m['owned']) for m in rows]
    if any(count):
        print('   cards %.1f, of the team %.1f, cabinets %.1f | whistles %.1f, lures %.1f with %.0f zombies, blows blocked %.1f' % (mean(count), mean([len(m['ownedByTeam']) for m in rows]), mean([len(m['cabinets']) for m in rows]), mean([sum(m['whistles']) for m in rows]), mean([sum(m['lures']) for m in rows]), mean([m['lured'] for m in rows]), mean([sum(m['blocks']) for m in rows])))
    if 'longestStand' in rows[0]:
        print('   hunting zombies that stood still for 2 s: %.1f a match, longest %.1f s%s' % (mean([m['stands'] for m in rows]), max(m['longestStand'] for m in rows), ' | paths searched %.0f a match' % mean([m['paths'] for m in rows]) if 'paths' in rows[0] else ''))
    boss(rows)
    specials(rows)


def specials(rows):
    """What became of every special zombie: of matches, or of the stages of runs."""
    kinds = collections.defaultdict(list)
    for m in rows:
        for s in m['specials']:
            kinds[s['kind']].append(s)
    everyone = []
    for kind in sorted(kinds):
        met = [s for s in kinds[kind] if s['met'] >= 0]
        dead = [s for s in met if s['killed'] >= 0]
        lives = [s['killed'] - s['met'] for s in dead]
        still = [s['last'] - s['met'] for s in met if s['killed'] < 0]
        if kind != 'Showman':  # his fight has numbers of its own, BT-03
            everyone += lives
        print('   %-9s came %d, met %d, killed %d (%d still alive at the end, for %s s), countered %.0f %% | from in sight to dead %s s, over 90 s: %d | blows %.1f, damage %.0f each' % (
            kind, len(kinds[kind]), len(met), len(dead), len(still), spread(still), 100 * sum(s['countered'] for s in dead) / max(1, len(dead)), spread(lives, '%.1f'), sum(v > 90 for v in lives + still), mean([s['blows'] for s in met]), mean([s['damage'] for s in met])))
    known = [(m, s) for m in rows for s in m['specials'] if 'seen' in s]
    if known:
        # What a player gets to feel of them: how long after the first look they live, and whether they ever hit anybody.
        for kind in sorted(kinds):
            seen = [s for _, s in known if s['kind'] == kind and s['seen'] >= 0]
            lives = [(s['killed'] if s['killed'] >= 0 else s['last']) - s['seen'] for s in seen]
            blows = [sum(s['blows'] for s in m['specials'] if s['kind'] == kind) for m in rows]
            mine = [sum(s['blowsOnPlayer'] for s in m['specials'] if s['kind'] == kind) for m in rows]
            print('   %-9s in the picture of player 0: %.1f a match, first at %s m, dead after %s s | hits a match: %.2f on anybody, %.2f on player 0; %.0f %% of the matches have one | raised arms %.2f' % (
                kind, len(seen) / len(rows), spread([s['seenFrom'] for s in seen]), spread(lives, '%.1f'), statistics.mean(blows), statistics.mean(mine), 100 * sum(b > 0 for b in blows) / len(rows),
                statistics.mean(sum(s['windups'] for s in m['specials'] if s['kind'] == kind) for m in rows)))
    if everyone:
        print('   CR-08 all kinds: median %.1f s (wanted 6 to 20), longest %.0f s (wanted at most 90)' % (statistics.median(everyone), max(everyone)))
    new_kinds(rows)


def new_kinds(rows):
    """The cable and the porter of build 5.4, and whether every kind shows itself alone first."""
    every = [(m, s) for m in rows for s in m['specials'] if 'hunting' in s]
    if not every:
        return
    cables = [s for _, s in every if s['kind'] == 'Cable' and 'links' in s]
    if cables:
        charges, hits = sum(s['windups'] for s in cables), sum(s['discharges'] for s in cables)
        print('   cable: %d charges, %.1f each; a push breaks off %.0f %%, %.0f %% strike somebody, then %.2f survivors | as it dies %.2f survivors' % (
            charges, charges / len(cables), 100 * sum(s['interrupted'] for s in cables) / max(1, charges), 100 * hits / max(1, charges), sum(s['links'] for s in cables) / max(1, hits), sum(s['lastLinks'] for s in cables) / len(cables)))
    porters = [s for _, s in every if s['kind'] == 'Porter' and 'sweeps' in s]
    if porters:
        sweeps = sum(s['sweeps'] for s in porters)
        both = [s['secondBroken'] - s['met'] for s in porters if s['secondBroken'] >= 0 and s['met'] >= 0]
        print('   porter: %d sweeps, %.2f each, %.2f survivors in one, %d thrown | both baskets broken in %.0f %%, %s s after it came in sight' % (
            sweeps, sweeps / len(porters), sum(s['caught'] for s in porters) / max(1, sweeps), sum(s['thrown'] for s in porters), 100 * sum(s['secondBroken'] >= 0 for s in porters) / len(porters), spread(both, '%.1f')))
    # In a narrow place nobody can step aside, so there the two never come together: the match of its own and piece P01.
    narrow = [m for m in rows if 'cableWithPorter' in m and ('pieces' not in m or 'P01' in m['pieces'])]
    if narrow:
        print('   %s cable and porter at once in a narrow place: %.1f s in %d matches or stages; elsewhere %.1f s' % (
            'FAIL' if any(m['cableWithPorter'] > 0 for m in narrow) else 'pass', sum(m['cableWithPorter'] for m in narrow), len(narrow), sum(m.get('cableWithPorter', 0) for m in rows) - sum(m['cableWithPorter'] for m in narrow)))
    first = {}
    for m, s in every:
        if s['kind'] not in ('Showman', 'Mannequin', 'Guard') and not s['stand']:
            first.setdefault((id(m), s['kind']), s)
    crowd = [s['hunting'] for s in first.values()]
    soon = [s['nextHorde'] for s in first.values() if s['nextHorde'] >= 0]
    if crowd:
        print('   %s the first of its kind comes while few others hunt: %s of them, %d of %d over 6 | next horde %s s later' % ('FAIL' if max(crowd) > 6 else 'pass', spread(crowd), sum(c > 6 for c in crowd), len(crowd), spread(soon, '%.0f')))
    if any('covers' in m for m in rows):
        print('   new cards: blows shared %.1f, bells %.1f, loudspeakers %.2f, marked things taken %.2f (%.1f zombies called) each' % tuple(
            mean([v(m) for m in rows if 'covers' in m]) for v in (lambda m: sum(m['covers']), lambda m: m['bells'], lambda m: m['horns'], lambda m: m['stashes'], lambda m: m['stashCalls'])))


def boss(rows):
    """BT-03, BT-04, BT-06 and GT-01."""
    fights = [m['boss'] for m in rows if m.get('boss')]
    if fights:
        killed = [f for f in fights if f['killed'] >= 0]
        low, high = interval(len(killed), len(fights))
        first = [f['shorts'][0][0] for f in fights if f['shorts']]
        # How often he was shorted in every stage that was finished.
        needed = [sum(1 for s in f['shorts'] if s[1] == stage) for f in fights for stage in range(1, 4) if len(f['speakers']) >= stage]
        print('   boss: killed %d of %d = %.0f %% (%.0f to %.0f, wanted 45 to 65), after %s s (wanted median 150 to 240, never over 420), lost after %s s in stage %s' % (
            len(killed), len(fights), 100 * len(killed) / len(fights), low, high, spread([f['killed'] for f in killed]), spread([f['seconds'] for f in fights if f['killed'] < 0]),
            ', '.join('%d: %d' % n for n in sorted(collections.Counter(f['stage'] for f in fights if f['killed'] < 0).items())) or '-'))
        print('         first short after %s s, within 45 s in %.0f %% (wanted 90) | shorts for a speaker %s, 1 to 3 in %.0f %% | follows the bait %.0f %% of the time (wanted 60), longest without a bait %.1f s' % (
            spread(first), 100 * sum(v <= 45 for v in first) / len(fights), spread(needed), 100 * sum(1 <= n <= 3 for n in needed) / max(1, len(needed)), mean([f['followsBait'] for f in fights]), max(f['withoutBait'] for f in fights)))
        print('         waves %.1f with %.1f hits, damage by him %.0f | choruses %.1f with %.0f zombies | switches %.1f, burnt %.1f' % tuple(mean([f[k] for f in fights]) for k in ('waves', 'waveHits', 'damage', 'choruses', 'called', 'switches', 'burnt')))
    whistles = [w for m in rows for w in m.get('guards', [])]
    if any(m.get('nightGuards') for m in rows):
        ended = [w for w in whistles if w[1] >= 0]
        again = [w[2] for w in whistles if w[2] >= 0]
        print('   guard: %d planned, %d whistles, %.0f %% interrupted (wanted 70), shortest time between two %s s (wanted 25)' % (sum(m['nightGuards'] for m in rows), len(whistles), 100 * sum(w[1] == 1 for w in ended) / max(1, len(ended)), '%.1f' % min(again) if again else '-'))
    if any(sum(m.get('marks', [])) + sum(m.get('lids', [])) for m in rows):
        print('   marks %.1f, lids %.1f a match' % (mean([sum(m['marks']) for m in rows]), mean([sum(m['lids']) for m in rows])))


def cards(rows):
    won = [m for m in rows if m['result'] == 'Won']
    lost = [m for m in rows if m['result'] != 'Won']
    names = sorted({c for m in rows for hand in m['owned'] for c in hand}) + sorted({c for m in rows for c in m['ownedByTeam']})
    print('   card   owners   a match: won  lost | won with it   won without')
    for card in names:
        copies = {id(m): sum(card in hand for hand in m['owned']) + (card in m['ownedByTeam']) for m in rows}
        having, missing = [m for m in rows if copies[id(m)]], [m for m in rows if not copies[id(m)]]
        share = lambda group: '%3.0f %% of %-3d' % (100 * sum(m['result'] == 'Won' for m in group) / len(group), len(group)) if group else '-'.ljust(12)
        print('   %-5s %7d %14.2f %5.2f | %s  %s' % (card, sum(copies.values()), mean([copies[id(m)] for m in won]), mean([copies[id(m)] for m in lost]), share(having), share(missing)))


def odd_specials(rows):
    for m in rows:
        for s in m['specials']:
            life = (s['killed'] if s['killed'] >= 0 else s['last']) - s['met'] if s['met'] >= 0 else 0
            if life > 60 or s['killed'] >= 0 and not s['countered']:
                print('   seed %s: %s met at %.0f s, %s after %.0f s, %s' % (m['seed'], s['kind'], s['met'], 'dead' if s['killed'] >= 0 else 'alive at the end', life, 'countered' if s['countered'] else 'not countered'))


def against(first, name, one, two):
    other = {m['seed']: m['result'] == 'Won' for m in two}
    both = [(m['result'] == 'Won', other[m['seed']]) for m in one if m['seed'] in other]
    lose, gain = sum(a and not b for a, b in both), sum(b and not a for a, b in both)
    # Sign test: how likely a split like this is when the change does nothing.
    n = lose + gain
    chance = min(1.0, 2 * sum(math.comb(n, k) for k in range(min(lose, gain) + 1)) / 2 ** n) if n else 1.0
    print('   %-40s %+4.0f points on %d seeds: %d seeds won only with %s, %d only with %s, by chance in %.0f %% of cases' % (name + ' against ' + first, 100 * (gain - lose) / max(1, len(both)), len(both), lose, first, gain, name, 100 * chance))


def main():
    # The console of a child process has the code page of Windows, and the names of the nights are Vietnamese.
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('files', nargs='+')
    parser.add_argument('--cards', action='store_true')
    parser.add_argument('--specials', action='store_true')
    parser.add_argument('--against')
    parser.add_argument('--short', action='store_true', help='one line for each variant')
    a = parser.parse_args()
    found = matches(a.files)
    for name, rows in found.items():
        if a.short:
            won = sum(m['result'] == 'Won' for m in rows)
            low, high = interval(won, len(rows))
            print('%-44s %3d of %-3d = %3.0f %% (%3.0f to %3.0f) | radio %3.0f, end %3.0f s | downs %4.1f, before the radio %3.1f | bags %3.0f -> %2.0f %% | boxes %3.1f' % (name, won, len(rows), 100 * won / len(rows), low, high, mean([m['radio'] for m in rows]), mean([m['seconds'] for m in rows]), mean([len(m['downs']) for m in rows]),
                mean([sum(1 for d in m['downs'] if m['radio'] < 0 or d[0] < m['radio']) for m in rows]), mean([m['reserveAtRadio'] for m in rows]), mean([m['reserveAtEnd'] for m in rows]), mean([m['ammoBoxes'] for m in rows])))
        else:
            block(name, rows)
        if a.cards:
            cards(rows)
        if a.specials:
            odd_specials(rows)
    if a.against:
        for name, rows in found.items():
            if name != a.against:
                against(a.against, name, found[a.against], rows)


if __name__ == '__main__':
    main()
