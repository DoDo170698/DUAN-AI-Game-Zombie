"""python -I tools/net-compare.py host.positions.csv client.positions.csv...
How far the picture of each client is from what the host had at the same tick (files from -gz-net-bench)."""
import sys


def read(path):
    ticks = {}
    with open(path, encoding="utf-8") as lines:
        for line in lines:
            tick, kind, number, generation, x, z = line.split(",")
            ticks.setdefault(int(tick), {})[(kind, number, generation)] = (int(x), int(z))
    return ticks


def main(paths):
    host = read(paths[0])
    print("client,ticks,kind,compared,mean cm,p95 cm,worst cm,not shown %,only on client %,host moved cm between samples")
    for path in paths[1:]:
        client = read(path)
        shared = sorted(host.keys() & client.keys())
        for kind in "sz":
            errors, missing, extra, seen, moved = [], 0, 0, 0, []
            before = {}
            own = None
            if kind == "s" and shared:
                own = {k for k in host[shared[0]] if k[0] == "s"} - client[shared[0]].keys()
            for tick in shared:
                truth = {k: v for k, v in host[tick].items() if k[0] == kind and k not in (own or ())}
                shown = {k: v for k, v in client[tick].items() if k[0] == kind}
                seen += len(truth)
                moved += [((truth[k][0] - before[k][0]) ** 2 + (truth[k][1] - before[k][1]) ** 2) ** 0.5 for k in truth.keys() & before.keys()]
                before = truth
                missing += len(truth.keys() - shown.keys())
                extra += len(shown.keys() - truth.keys())
                errors += [((truth[k][0] - shown[k][0]) ** 2 + (truth[k][1] - shown[k][1]) ** 2) ** 0.5 for k in truth.keys() & shown.keys()]
            errors.sort()
            if not errors:
                print(f"{path},{len(shared)},{kind},0")
                continue
            print(f"{path},{len(shared)},{'survivors' if kind == 's' else 'zombies'},{len(errors)},{sum(errors) / len(errors):.1f},"
                  f"{errors[int(len(errors) * 0.95)]:.0f},{errors[-1]:.0f},{100 * missing / seen:.2f},{100 * extra / seen:.2f},{sum(moved) / max(1, len(moved)):.0f}")


if __name__ == "__main__":
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    main(sys.argv[1:])
