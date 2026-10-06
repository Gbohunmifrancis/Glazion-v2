"""Survey Data/: parse every recipe sheet into tile blocks and match each block to an image file.

    python survey_data.py "C:/.../Data"
"""
import collections
import json
import os
import re
import sys

import openpyxl

DATA = sys.argv[1]
META = {"water", "dip", "firing atmosphere", "materials"}


def norm(name):
    """Compare names loosely: case, spaces, hyphens and underscores don't matter."""
    return re.sub(r"[\s\-_]+", "", name.lower())


def parse_sheet(path):
    rows = list(openpyxl.load_workbook(path, data_only=True).worksheets[0].iter_rows(values_only=True))
    blocks, i = [], 0
    while i < len(rows):
        head = rows[i][0] if rows[i] else None
        nxt = rows[i + 1] if i + 1 < len(rows) else (None, None)
        if isinstance(head, str) and (len(rows[i]) < 2 or rows[i][1] is None) and nxt and nxt[0] is not None:
            block = {"name": head.strip(), "rows": [], "atmosphere": None, "dip": None}
            j = i + 1
            while j < len(rows) and rows[j] and rows[j][0] is not None:
                key, value = str(rows[j][0]).strip(), rows[j][1] if len(rows[j]) > 1 else None
                low = key.lower()
                if low == "firing atmosphere":
                    block["atmosphere"] = "reduction" if str(value).lower().startswith("red") else "oxidation"
                elif low == "dip":
                    block["dip"] = value
                elif low not in META and isinstance(value, (int, float)):
                    block["rows"].append((key, float(value)))
                j += 1
            if block["rows"]:
                blocks.append(block)
            i = j
        else:
            i += 1
    return blocks


def survey(root_label, unit_dirs):
    stats = collections.Counter()
    materials = collections.Counter()
    unmatched_examples = []
    for unit in unit_dirs:
        images = {}
        for dirpath, _, files in os.walk(unit):
            for f in files:
                if f.lower().endswith((".png", ".gif", ".jpg", ".jpeg")):
                    images.setdefault(norm(os.path.splitext(f)[0]), os.path.join(dirpath, f))
        sheets = [os.path.join(d, f) for d, _, fs in os.walk(unit) for f in fs if f.lower().endswith(".xlsx") and not f.startswith("~$")]
        stats["units"] += 1
        stats["sheets"] += len(sheets)
        stats["images"] += len(images)
        seen = set()
        for sheet in sheets:
            for b in parse_sheet(sheet):
                if b["name"] in seen:
                    continue
                seen.add(b["name"])
                stats["tile blocks"] += 1
                for m, _ in b["rows"]:
                    materials[m] += 1
                path = images.get(norm(b["name"]))
                if path:
                    stats["matched"] += 1
                    stats["matched " + os.path.splitext(path)[1].lower()] += 1
                else:
                    stats["unmatched"] += 1
                    if len(unmatched_examples) < 8:
                        unmatched_examples.append(f"{os.path.relpath(unit, DATA)} :: {b['name']}")
    print(f"=== {root_label}")
    for k, v in stats.items():
        print(f"  {k}: {v}")
    print("  unmatched examples:", *unmatched_examples, sep="\n    ")
    return materials


stain_units = [os.path.join(DATA, "STAIN  SPECTRUM", d) for d in sorted(os.listdir(os.path.join(DATA, "STAIN  SPECTRUM")))]
nostain_units = [os.path.join(DATA, "NO STAIN", g, lab) for g in sorted(os.listdir(os.path.join(DATA, "NO STAIN")))
                 for lab in sorted(os.listdir(os.path.join(DATA, "NO STAIN", g))) if os.path.isdir(os.path.join(DATA, "NO STAIN", g, lab))]
m1 = survey("STAIN SPECTRUM", [u for u in stain_units if os.path.isdir(u)])
m2 = survey("NO STAIN", nostain_units)

db = {x["name"].lower() for x in json.load(open(os.path.join(os.path.dirname(__file__), "..", "..", "src", "Glazion.Api", "ChemistryData", "materials.json"), encoding="utf-8"))}
print("=== materials not in the chemistry database (name: tile uses)")
for name, uses in (m1 + m2).most_common():
    if name.lower() not in db:
        print(f"  {name}: {uses}")
