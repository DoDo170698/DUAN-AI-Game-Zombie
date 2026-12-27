"""Adds up whole runs of four stages (CT-03 of docs/team/roguelite-run/03-architecture-lat-2-4.md, 8.3 of 04-game-design.md).

  python -I tools/qa/trips.py file.jsonl ...    runs of the bench ("trips") or of a build ("qa.py trips")
      --runs      one line for each run
      --kinds     what became of the special zombies
      --cards     how often each card was in a won and in a lost run
      --against A one variant is compared with all others, seed by seed
"""
import argparse
import collections
import json
import sys

from importlib.util import module_from_spec, spec_from_file_location
from pathlib import Path

_spec = spec_from_file_location('rogue', Path(__file__).with_name('rogue.py'))
rogue = module_from_spec(_spec)
_spec.loader.exec_module(rogue)
mean, spread, interval = rogue.mean, rogue.spread, rogue.interval

WIN, SECONDS, WARPS, STAND = (20, 40), (1260, 1620), 2, 10
# RP-03 of 07-ly-do-quay-lai.md, by the kind of night. A handful of runs says nothing about shares.
NIGHTS, ENOUGH = ((50, 70), WIN, (0, 15)), 10


def runs(paths):
    found = collections.OrderedDict()
    for path in paths:
        with open(path, encoding='utf-8') as file:
            for line in file:
                if line.strip():
                    row = json.loads(line)
                    found.setdefault(row['variant'], []).append(row)
    return found


def phase(stage):
    if stage['breaker'] < 0 and stage['stage'] < 4:
        return 'on the way'
    if stage['stage'] == 4:
        return {'way': 'on the way', 'stand': 'with the boss', 'boarding': 'at the bus'}[stage['phase']]
    return 'at the breaker' if stage['doorOpen'] < 0 else 'at the open door' if stage['doorShut'] < 0 else 'in the safe room'


def block(name, rows):
    won = [r for r in rows if r['result'] == 'Won']
    share, (low, high) = 100 * len(won) / len(rows), interval(len(won), len(rows))
    middle = sorted(r['seconds'] for r in won)[len(won) // 2] if won else 0
    stages = [s for r in rows for s in r['stages']]
    stuck = [r['seed'] for r in rows if r['result'].startswith('Stuck')]
    warps = [(r['seed'], s['stage'], s['warps']) for r in rows for s in r['stages'] if s['warps'] > WARPS]
    still = [(r['seed'], s['stage'], round(s['longestStand'], 1), s['longestStandAt']) for r in rows for s in r['stages'] if s['longestStand'] >= STAND]
    head = [t for t in (rows[0].get('set'), rows[0].get('who')) if t]
    print('== %s: won %d of %d = %.0f %% (%.0f to %.0f)%s' % (name, len(won), len(rows), share, low, high, '  [' + '; '.join(head) + ']' if head else ''))
    print('   seconds: won %s, lost %s' % (spread([r['seconds'] for r in won]), spread([r['seconds'] for r in rows if r not in won])))
    lost = collections.Counter((r['stages'][-1]['stage'], phase(r['stages'][-1])) for r in rows if r['result'] != 'Won')
    print('   lost: ' + (', '.join('%d in stage %d %s' % (n, s, p) for (s, p), n in sorted(lost.items())) or 'none'))
    for number in range(1, 5):
        these = [s for s in stages if s['stage'] == number]
        if not these:
            break
        passed = [s for s in these if s['result'] in ('StageCleared', 'Won')]
        shut = [s for s in these if s['doorShut'] >= 0]
        print('   stage %d: passed %d of %d, seconds %s | breaker or radio %s | door open for %s, safe room %s s' % (
            number, len(passed), len(these), spread([s['seconds'] for s in these]), spread([s['breaker'] if s['breaker'] >= 0 else s['radio'] for s in these if max(s['breaker'], s['radio']) >= 0]),
            spread([s['doorShut'] - s['doorOpen'] for s in shut], '%.1f'), spread([s['seconds'] - s['doorShut'] for s in shut], '%.1f')))
        print('            brought %.0f HP, %.1f medkits, %.0f %% of the ammunition, %.1f cards each | downs %.1f, deaths %.1f, came back %.1f (%d left outside) | kills %.0f, most hunting %d, special ones %.1f' % (
            mean([s['startHealth'] for s in these]), mean([s['startMedkits'] for s in these]), mean([s['startReserve'] for s in these]), mean([s['startCards'] / 6 for s in these]), mean([len(s['downs']) for s in these]), mean([len(s['deaths']) for s in these]),
            mean([s['returned'] for s in these]), sum(s['leftOutside'] for s in these), mean([s['kills'] for s in these]), max(s['mostHunting'] for s in these), mean([len(s['specials']) for s in these])))
    fights = [s['boss'] for s in stages if s.get('boss')]
    if fights:
        killed = [b['seconds'] for b in fights if b['killed'] >= 0]
        print('   boss: killed %d of %d, after %s s; first short %s s; follows the bait %.0f %%' % (len(killed), len(fights), spread(killed), spread([b['shorts'][0][0] for b in fights if b['shorts']]), mean([b['followsBait'] for b in fights])))
    for mark in ('Familiar', 'Crowded', 'Quiet', 'Rain', 'Jam'):
        these = [s for s in stages if s['mark'] == mark and s['stage'] > 1]
        if these:
            print('   road %-8s passed %d of %d, downs %.1f, whistles of the guard %d' % (mark, len([s for s in these if s['result'] in ('StageCleared', 'Won')]), len(these), mean([len(s['downs']) for s in these]), sum(len(s['guards']) for s in these)))
    night = rows[0].get('night', 1)
    least, most = NIGHTS[night]
    checks = [(('CT-03' if night == 1 else 'RP-03') + ' won %d to %d %%' % (least, most), least <= share <= most, '%.0f %%' % share)]
    if night == 1:
        checks.append(('CT-03 a won run takes 1,260 to 1,620 s', SECONDS[0] <= middle <= SECONDS[1], '%.0f' % middle))
    if len(rows) < ENOUGH:
        checks = [(what + ' (not judged, only %d runs)' % len(rows), None, seen) for what, _, seen in checks]
    checks += [('CT-03 at most 2 warps in a stage', not warps, warps), ('CT-03 no run gets stuck', not stuck, stuck), ('AC-20 no hunting zombie stands still for 10 s', not still, still)]
    for what, good, seen in checks:
        print('   %s %s: %s' % ('    ' if good is None else 'pass' if good else 'FAIL', what, seen))
    return all(good is not False for _, good, _ in checks)


def main():
    # The console of a child process has the code page of Windows, and the names of the nights are Vietnamese.
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    parser = argparse.ArgumentParser()
    parser.add_argument('files', nargs='+')
    parser.add_argument('--runs', action='store_true')
    parser.add_argument('--kinds', action='store_true')
    parser.add_argument('--cards', action='store_true')
    parser.add_argument('--against')
    options = parser.parse_args()
    good = True
    found = runs(options.files)
    for name, rows in found.items():
        good &= block(name, rows)
        if options.kinds:
            rogue.specials([s for r in rows for s in r['stages']])
        if options.cards:
            # As the team stood at the end of the run.
            rogue.cards([dict(r, owned=r['stages'][-1]['owned'], ownedByTeam=r['stages'][-1]['ownedByTeam']) for r in rows])
        if options.runs:
            for r in rows:
                print('   seed %-4d %-5s %5.0f s  %s' % (r['seed'], r['result'], r['seconds'], ' | '.join('%s %.0f%s d%d +%d r%d' % (s['pieces'][:7], s['seconds'], '' if s['stage'] == 1 else s['mark'][0], len(s['downs']), len(s['deaths']), s['returned']) for s in r['stages'])))
    if options.against:
        for name, rows in found.items():
            if name != options.against:
                rogue.against(options.against, name, found[options.against], rows)
    return 0 if good else 1


if __name__ == '__main__':
    raise SystemExit(main())
