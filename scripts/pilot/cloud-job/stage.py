"""Stage a Railway job folder for upload_all.py: only the matched tile photos and their recipe sheets, plus the
uploader, material map, chemistry materials list and the pilot's recipe keys (no passwords).

    python stage.py --data "C:/.../Data" --out "C:/.../scratchpad/bulk-job"
    railway up "C:/.../scratchpad/bulk-job" --path-as-root --service glazion-bulk-upload --detach
"""
import argparse
import json
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PILOT = os.path.dirname(HERE)
REPO = os.path.dirname(os.path.dirname(PILOT))

parser = argparse.ArgumentParser()
parser.add_argument("--data", required=True)
parser.add_argument("--out", required=True)
args = parser.parse_args()

# Reuse upload_all.py's own parser so the staged files are exactly the ones it will upload
src = open(os.path.join(PILOT, "upload_all.py"), encoding="utf-8").read()
sys.argv = ["upload_all.py", "--api", "http://unused", "--data", args.data, "--state", os.path.join(args.out, "_unused.json")]
ns = {"__file__": os.path.join(PILOT, "upload_all.py")}
exec(src[: src.index("units, skipped = collect()")], ns)
units, skipped = ns["collect"]()

MARKER = ".glazion-bulk-job"
if os.path.exists(args.out):
    # Only ever clear a folder this script staged before
    if not os.path.exists(os.path.join(args.out, MARKER)):
        raise SystemExit(f"{args.out} exists and was not staged by this script; choose an empty or new --out folder")
    shutil.rmtree(args.out)
os.makedirs(args.out)
open(os.path.join(args.out, MARKER), "w").close()
data_out = os.path.join(args.out, "Data")
files = set()
for unit in units:
    for tile in unit["tiles"]:
        files.add(tile["image"])
        files.add(os.path.join(args.data, tile["sheet"]))
for path in sorted(files):
    target = os.path.join(data_out, os.path.relpath(path, args.data))
    os.makedirs(os.path.dirname(target), exist_ok=True)
    shutil.copy2(path, target)

for name in ("upload_all.py", "material-map.json"):
    shutil.copy2(os.path.join(PILOT, name), os.path.join(args.out, name))
shutil.copy2(os.path.join(REPO, "src", "Glazion.Api", "ChemistryData", "materials.json"), os.path.join(args.out, "materials.json"))
for name in ("Dockerfile", "run.sh", "railway.json"):
    shutil.copy2(os.path.join(HERE, name), os.path.join(args.out, name))

pilot_state = os.path.join(PILOT, "pilot-state.json")
seed = {}
if os.path.exists(pilot_state):
    pilot = json.load(open(pilot_state, encoding="utf-8"))
    seed = {"bases": pilot.get("bases", {}), "recipes": pilot.get("recipes", {})}  # keys and ids only
json.dump(seed, open(os.path.join(args.out, "pilot-seed.json"), "w", encoding="utf-8"), indent=1)

size = sum(os.path.getsize(os.path.join(d, f)) for d, _, fs in os.walk(args.out) for f in fs)
print(f"staged {len(files)} data files ({sum(len(u['tiles']) for u in units)} tiles) in {args.out}, {size / 1e6:.1f} MB total")
