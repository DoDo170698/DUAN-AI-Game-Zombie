"""AC-29 gate: reads <folder>/<view>-<run>.json, writes <folder>/ac29.json and prints one line per view.

Usage: python -I tools/perf-gate.py <folder>
Exit code 0 only when all three views pass in the release setup. Rules: 03-architecture.md section 5.
"""
import json
import re
import sys
from pathlib import Path

VIEWS = ("market-wide", "horde-close", "holdout")
MIN_AVG, MIN_LOW1, RUNS_NEEDED, MAX_RUNS = 60.0, 45.0, 3, 6
SETUP = {"qualityTier": "high", "renderScale": 0.86, "width": 1920, "height": 1080}


def setup_errors(run):
    wrong = []
    for key, wanted in SETUP.items():
        got = run.get(key)
        same = abs(got - wanted) < 0.005 if isinstance(wanted, float) and isinstance(got, (int, float)) else got == wanted
        if not same:
            wrong.append(f"{key}={got}")
    return wrong


def passes(run):
    # Raw numbers only. The NoExternal numbers never decide a pass.
    return run["avgFps"] >= MIN_AVG and run["low1PercentFps"] >= MIN_LOW1 and run["errors"] == 0


def judge(runs):
    counted = []
    rows = []
    for name, run in runs:
        reason = run.get("invalidReason", "") if not run.get("valid") else ""
        wrong = setup_errors(run)
        if wrong:
            reason = "setup: " + ", ".join(wrong)
        ok = not reason and bool(run.get("valid"))
        if ok:
            counted.append(run)
        rows.append({"file": name, "counted": ok, "reason": reason, "avgFps": run["avgFps"],
                     "low1PercentFps": run["low1PercentFps"], "errors": run["errors"],
                     # Unknown slow frames count against the game.
                     "slowFrames": {cause: run.get("slowFrames" + cause.capitalize()) for cause in ("game", "unknown", "external")},
                     "otherCpuPercentAvg": run.get("otherCpuPercentAvg")})
    if any(not passes(run) for run in counted):
        result = "không đạt"
    elif len(counted) >= RUNS_NEEDED:
        result = "đạt"
    else:
        result = "chưa đo"
    lowest = {key: min((run[key] for run in counted), default=None) for key in ("avgFps", "low1PercentFps")}
    return {"result": result, "validRuns": len(counted), "totalRuns": len(rows), "lowest": lowest, "runs": rows}


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if len(sys.argv) != 2 or not Path(sys.argv[1]).is_dir():
        print(__doc__)
        return 2
    folder = Path(sys.argv[1])
    found = {view: [] for view in VIEWS}
    for path in sorted(folder.glob("*.json")):
        match = re.fullmatch(r"(.+)-(\d+)", path.stem)
        if not match or match[1] not in found:
            continue
        run = json.loads(path.read_text(encoding="utf-8-sig"))
        if run.get("view") != match[1]:
            print(f"{path.name}: the file says view {run.get('view')}")
            return 2
        found[match[1]].append((path.name, run))

    for view, runs in found.items():
        runs.sort(key=lambda item: int(item[0].rsplit("-", 1)[1].split(".")[0]))
        if len(runs) > MAX_RUNS:
            print(f"{view}: {len(runs)} runs, only the first {MAX_RUNS} count")
            del runs[MAX_RUNS:]
    views = {view: judge(runs) for view, runs in found.items()}
    passed = all(view["result"] == "đạt" for view in views.values())
    result = {"passed": passed, "thresholds": {"avgFps": MIN_AVG, "low1PercentFps": MIN_LOW1}, "setup": SETUP, "views": views}
    (folder / "ac29.json").write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")

    def number(value):
        return "-" if value is None else f"{value:.1f}"

    print(f"{'view':<14}{'result':<12}{'valid/runs':<12}{'avg fps':<10}{'low 1%'}")
    for name, view in views.items():
        print(f"{name:<14}{view['result']:<12}{str(view['validRuns']) + '/' + str(view['totalRuns']):<12}"
              f"{number(view['lowest']['avgFps']):<10}{number(view['lowest']['low1PercentFps'])}")
        for run in view["runs"]:
            slow = run["slowFrames"]
            print(f"    {run['file']}: {'counted' if run['counted'] else 'not counted (' + run['reason'] + ')'}, "
                  f"{number(run['avgFps'])} / {number(run['low1PercentFps'])} fps, slow frames: game {slow['game']}, "
                  f"unknown {slow['unknown']}, external {slow['external']}, other CPU {number(run['otherCpuPercentAvg'])} %")
    return 0 if passed else 1


if __name__ == "__main__":
    sys.exit(main())
