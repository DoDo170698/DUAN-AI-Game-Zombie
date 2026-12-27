"""Which run says what about which criterion: python -I tools/qa/criteria.py <copy> [copy ...]
Counts the checks of every report in .tmp/qa/out/<copy>/ and lists the ones that failed. The table of 05-test-report.md is written from this."""
import glob
import json
import os
import sys

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), '.tmp', 'qa', 'out')


def main(copies):
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    rows, failed, errors = {}, [], []
    for copy in copies:
        for path in sorted(glob.glob(os.path.join(OUT, copy, '*.json'))):
            if os.path.getsize(path) > 60e6:
                continue
            with open(path, encoding='utf-8-sig') as file:
                try:
                    data = json.load(file)
                except ValueError:
                    continue
            name = copy + '/' + os.path.basename(path)[:-5]
            if not isinstance(data, dict):
                continue
            if data.get('errors'):
                errors.append('%s: %s errors in the log' % (name, data['errors']))
            for check in data.get('checks', []) if isinstance(data.get('checks'), list) else []:
                counts = rows.setdefault(check['ac'], {}).setdefault(name, [0, 0])
                counts[0 if check['ok'] else 1] += 1
                if not check['ok']:
                    failed.append('%s [%s] %s | %s' % (name, check['ac'], check['what'], json.dumps(check['evidence'], ensure_ascii=False)[:260]))
    for ac in sorted(rows):
        good, bad = (sum(v[i] for v in rows[ac].values()) for i in (0, 1))
        print('%-12s %4d passed, %2d failed   %s' % (ac, good, bad, '; '.join('%s %d%s' % (k, v[0], ', FAILED %d' % v[1] if v[1] else '') for k, v in rows[ac].items())))
    print('\n%d checks passed, %d failed' % (sum(v[0] for r in rows.values() for v in r.values()), len(failed)))
    for line in failed + errors:
        print('  ' + line)


if __name__ == '__main__':
    main(sys.argv[1:] or sys.exit(__doc__))
