"""Compare two JSON reports produced by the headless simulation host."""
import argparse
import json
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("reports", nargs=2, type=Path)
left, right = [json.loads(p.read_text()) for p in parser.parse_args().reports]
if left["Schema"] != right["Schema"]:
    parser.error("Report schemas differ")
def metrics(report):
    result = {k: report[k] for k in ("setup", "ticks", "history", "sample", "check", "reason")}
    result["initial population"] = (report["initial"] or {}).get("Population")
    for key in ("Population", "Produced", "Food", "Currency", "Satisfaction", "Reservations"):
        result[key] = (report["final"] or {}).get(key)
    for category in ("arrival", "recruited", "rejected", "departure", "failure", "error"):
        result[category] = sum(v for k, v in report["Counts"].items() if k.split("/")[0] == category) if report["Counts"] else 0
    result.update(report["performance"])
    result["simulation error"] = (report["error"] or "none").splitlines()[0]
    return result

a, b = map(metrics, (left, right))
for key in a:
    diff = ""
    if all(isinstance(value, (float, int)) for value in (a[key], b[key])):
        diff = f" ({b[key]-a[key]:+.5g})"
    print(f"{key:22} {a[key]} -> {b[key]}{diff}")
for key in ("Factions", "Culture", "Rules", "Arguments"):
    if left[key] != right[key]:
        print(f"Changed configuration: {key}")
