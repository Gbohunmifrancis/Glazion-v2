"""Upload every local tile photo in Data/ with the recipe it carries, through admin import batches.

  STAIN SPECTRUM  one lab-coded recipe per (base glaze, stain, %) for participant P01: base formulation + stain addition
  NO STAIN        one recipe per distinct formulation in each lab folder, with its full material list

Sheet material names are kept on every recipe ("sheetRows"); material-map.json decides the name the chemistry
calculator uses (EPK -> Kaolin, Neph Sy -> Nepheline Syenite, ...). Tiles whose sheet name matches no image file are
skipped and listed, never guessed. One import batch per stain folder / glaze, auto-approved; tiles below the
1200 px quality minimum land in review and are approved by this script.

Resumable: state is kept in upload-all-state.json next to this script (outside git). The admin password is prompted.

    python upload_all.py --api https://glazion-api-prod-production.up.railway.app --data "C:/.../Data" [--dry-run] [--only "NO STAIN"]
"""
import argparse
import collections
import concurrent.futures
import getpass
import hashlib
import io
import json
import os
import re
import sys
import threading
import time

import openpyxl
import requests
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
parser = argparse.ArgumentParser()
parser.add_argument("--api", required=True)
parser.add_argument("--data", required=True)
parser.add_argument("--admin", default="admin")
parser.add_argument("--participant-code", default="P01", help="lab participant that owns the STAIN SPECTRUM codes")
parser.add_argument("--state", default=os.path.join(HERE, "upload-all-state.json"))
parser.add_argument("--pilot-state", default=os.path.join(HERE, "pilot-state.json"))
parser.add_argument("--only", choices=["STAIN SPECTRUM", "NO STAIN"])
parser.add_argument("--limit-units", type=int, help="process only the first N folders per set (for rehearsals)")
parser.add_argument("--workers", type=int, default=8)
parser.add_argument("--dry-run", action="store_true", help="parse and report only; no API calls")
parser.add_argument("--materials", default=os.path.join(HERE, "..", "..", "src", "Glazion.Api", "ChemistryData", "materials.json"),
                    help="chemistry materials list (the API's ChemistryData/materials.json)")
parser.add_argument("--skipped-report", default=os.path.join(HERE, "skipped-tiles.txt"))
args = parser.parse_args()
API = args.api.rstrip("/") + "/api/v2"
MATERIAL_MAP = {k: v for k, v in json.load(open(os.path.join(HERE, "material-map.json"), encoding="utf-8")).items() if not k.startswith("_")}
DB_MATERIALS = [m["name"] for m in json.load(open(args.materials, encoding="utf-8"))]
DB_LOWER = {n.lower(): n for n in DB_MATERIALS}
lock = threading.Lock()


def log(message):
    with lock:
        print(time.strftime("%H:%M:%S"), message, flush=True)


state = json.load(open(args.state, encoding="utf-8")) if os.path.exists(args.state) else {}
for key in ("bases", "recipes", "batches", "tiles"):
    state.setdefault(key, {})


def save():
    with lock:
        tmp = args.state + ".tmp"
        json.dump(state, open(tmp, "w", encoding="utf-8"), indent=1)
        os.replace(tmp, args.state)


# ------------------------------------------------------------------ names
def clean(name):
    return re.sub(r"\s+", " ", str(name)).strip()


def norm(name):
    return re.sub(r"[\s\-_]+", "", name.lower())


def chem_name(sheet_name):
    """Database name for the calculator; unknown names pass through unchanged (the recipe is then uncalculated)."""
    key = clean(sheet_name).lower()
    if key in MATERIAL_MAP:
        return MATERIAL_MAP[key]
    return DB_LOWER.get(key, clean(sheet_name))


def stain_material(number, label):
    """Mason stains are listed under several naming styles; find the database entry carrying the stain's number."""
    hits = [n for n in DB_MATERIALS if re.search(rf"(?<!\d){number}(?!\d)", n) and re.search(r"stain|mason", n, re.I)]
    exact = [n for n in hits if n.lower() in (f"stain {number}", f"mason stain {number}")]
    return (exact or hits or [f"Mason Stain {number} {label}".strip()])[0]


def external_id(*parts):
    raw = "/".join(parts)
    slug = re.sub(r"[^A-Za-z0-9._-]+", "-", raw).strip("-")[:100]
    return f"{slug}-{hashlib.sha1(raw.encode('utf-8')).hexdigest()[:10]}"


# ------------------------------------------------------------------ parsing
def parse_sheet(path):
    rows = list(openpyxl.load_workbook(path, data_only=True).worksheets[0].iter_rows(values_only=True))
    blocks, i = [], 0
    while i < len(rows):
        head = rows[i][0] if rows[i] else None
        nxt = rows[i + 1] if i + 1 < len(rows) else None
        if isinstance(head, str) and (len(rows[i]) < 2 or rows[i][1] is None) and nxt and nxt[0] is not None:
            block = {"name": head.strip(), "rows": [], "atmosphere": None, "dip": None, "water": None, "stain": None}
            j = i + 1
            while j < len(rows) and rows[j] and rows[j][0] is not None:
                key = clean(rows[j][0])
                value = rows[j][1] if len(rows[j]) > 1 else None
                low = key.lower()
                if low == "materials":
                    pass
                elif low == "firing atmosphere":
                    block["atmosphere"] = "reduction" if str(value).lower().startswith("red") else "oxidation"
                elif low == "dip":
                    block["dip"] = value
                elif low == "water":
                    block["water"] = value
                elif "∆" in key and isinstance(value, (int, float)):
                    block["stain"] = (key, float(value))
                elif isinstance(value, (int, float)):
                    block["rows"].append((key, float(value)))
                j += 1
            if block["rows"]:
                blocks.append(block)
            i = j
        else:
            i += 1
    return blocks


def image_index(root):
    index = {}
    for dirpath, _, files in os.walk(root):
        for f in files:
            if f.lower().endswith((".png", ".gif", ".jpg", ".jpeg")):
                index.setdefault(norm(os.path.splitext(f)[0]), os.path.join(dirpath, f))
    return index


def sheets_in(root):
    return [os.path.join(d, f) for d, _, fs in os.walk(root) for f in fs if f.lower().endswith(".xlsx") and not f.startswith("~$")]


def collect():
    units, skipped = [], []
    if args.only in (None, "STAIN SPECTRUM"):
        base = os.path.join(args.data, "STAIN  SPECTRUM")
        images = image_index(base)  # global: a master sheet in one folder can describe another folder's tiles
        seen = set()
        folders = sorted(d for d in os.listdir(base) if os.path.isdir(os.path.join(base, d)))[: args.limit_units]
        for folder in folders:
            number = folder.split()[0]
            label = folder[len(number):].strip()
            tiles = []
            for sheet in sheets_in(os.path.join(base, folder)):
                for b in parse_sheet(sheet):
                    if b["name"] in seen or not b["stain"] or number not in b["name"]:
                        continue
                    path = images.get(norm(b["name"]))
                    if not path:
                        skipped.append(f"STAIN SPECTRUM/{folder} :: {b['name']}")
                        continue
                    seen.add(b["name"])
                    cone = int(re.search(r"∆\s*(\d+)", b["stain"][0]).group(1))
                    pct = b["stain"][1] * 100 if b["stain"][1] <= 1 else b["stain"][1]
                    tiles.append({**b, "image": path, "cone": cone, "stainPct": round(pct, 3), "stainNumber": number,
                                  "stainLabel": label, "sheet": os.path.relpath(sheet, args.data)})
            units.append({"set": "STAIN SPECTRUM", "key": f"STAIN SPECTRUM/{folder}", "label": f"{number} {label}", "tiles": tiles})
    if args.only in (None, "NO STAIN"):
        base = os.path.join(args.data, "NO STAIN")
        for glaze in sorted(os.listdir(base))[: args.limit_units]:
            tiles = []
            for lab in sorted(os.listdir(os.path.join(base, glaze))):
                root = os.path.join(base, glaze, lab)
                if not os.path.isdir(root):
                    continue
                cone_match = re.search(r"∆\s*(\d+)", lab)
                images = image_index(root)
                seen = set()
                for sheet in sheets_in(root):
                    for b in parse_sheet(sheet):
                        if b["name"] in seen:
                            continue
                        seen.add(b["name"])
                        path = images.get(norm(b["name"]))
                        if not path:
                            skipped.append(f"NO STAIN/{glaze}/{lab} :: {b['name']}")
                            continue
                        tiles.append({**b, "image": path, "cone": int(cone_match.group(1)) if cone_match else None, "lab": lab,
                                      "glaze": glaze, "sheet": os.path.relpath(sheet, args.data)})
            units.append({"set": "NO STAIN", "key": f"NO STAIN/{glaze}", "label": glaze, "tiles": tiles})
    return units, skipped


units, skipped = collect()
total = sum(len(u["tiles"]) for u in units)
log(f"{total} tiles with a matching photo in {len(units)} folders; {len(skipped)} sheet entries skipped (no matching image)")
unresolved = collections.Counter()
for u in units:
    for t in u["tiles"]:
        for name, _ in t["rows"]:
            if chem_name(name).lower() not in DB_LOWER:
                unresolved[clean(name)] += 1
if unresolved:
    log("materials the calculator will not recognise (recipes using them get no chemistry): "
        + ", ".join(f"{k} ({v})" for k, v in unresolved.most_common()))
with open(args.skipped_report, "w", encoding="utf-8") as f:
    f.write("\n".join(skipped))
log(f"skipped entries listed in {args.skipped_report}")
if args.dry_run:
    for u in units:
        print(f"  {u['key']}: {len(u['tiles'])} tiles")
    sys.exit(0)


# ------------------------------------------------------------------ API
def never_sent(ex):
    text = repr(ex)
    return isinstance(ex, requests.ConnectTimeout) or "NameResolutionError" in text or "NewConnectionError" in text or "getaddrinfo failed" in text


def send(method, url, **kwargs):
    for attempt in range(8):
        try:
            return requests.request(method, url, **kwargs)
        except (requests.ConnectionError, requests.Timeout) as ex:
            if attempt == 7 or (method not in ("GET", "PUT") and not never_sent(ex)):
                raise
            wait = min(60, 2 ** attempt)
            log(f"  network error ({ex.__class__.__name__}); retrying in {wait}s")
            time.sleep(wait)


class Api:
    def __init__(self, token):
        self.token = token

    def call(self, method, path, body=None, expect=(200, 201, 204)):
        for _ in range(6):
            r = send(method, API + path, headers={"Authorization": f"Bearer {self.token}"}, json=body, timeout=120)
            if r.status_code in (429, 502, 503, 504):
                time.sleep(10)
                continue
            if r.status_code not in expect:
                raise RuntimeError(f"{method} {path} -> {r.status_code}: {r.text[:300]}")
            return r.json() if r.content and "json" in r.headers.get("content-type", "") else None
        raise RuntimeError(f"{method} {path} kept failing")


login = send("POST", API + "/auth/login", json={"username": args.admin, "password": os.environ.get("GLAZION_ADMIN_PASSWORD")
                                                or getpass.getpass(f"Admin password for {args.admin}: ")}, timeout=60)
if login.status_code != 200:
    raise SystemExit(f"Admin sign-in failed: {login.status_code} {login.text[:200]}")
tokens = login.json()["tokens"]
admin = Api(tokens["accessToken"])
token_time = time.time()
log("admin signed in")


def refresh_if_needed():
    """Access tokens last 60 minutes; this run takes longer, so rotate every 45."""
    global token_time, tokens
    if time.time() - token_time > 45 * 60:
        with lock:
            if time.time() - token_time > 45 * 60:
                r = send("POST", API + "/auth/refresh", json={"refreshToken": tokens["refreshToken"]}, timeout=60)
                r.raise_for_status()
                tokens = r.json()
                admin.token = tokens["accessToken"]
                token_time = time.time()


# Reuse the pilot's base glazes and recipes where the formulation is identical
if os.path.exists(args.pilot_state) and not state.get("pilotSeeded"):
    pilot = json.load(open(args.pilot_state, encoding="utf-8"))
    for key, code in pilot.get("bases", {}).items():
        state["bases"].setdefault("SS|" + key, code)
    for key, value in pilot.get("recipes", {}).items():
        state["recipes"].setdefault("SS|" + key, value)
    state["pilotSeeded"] = True
    save()


def calculate(recipe_id):
    try:
        admin.call("POST", f"/recipes/{recipe_id}/calculate", expect=(200, 201))
        return True
    except RuntimeError:
        return False


def recipe_for_stain_tile(t):
    base_rows = [{"rawName": chem_name(n), "amount": a, "unit": "%"} for n, a in t["rows"]]
    base_key = f"SS|cone{t['cone']}|" + "|".join(f"{m['rawName']}={m['amount']}" for m in base_rows)
    if base_key not in state["bases"]:
        base = admin.call("POST", "/admin/base-glazes", {
            "participantCode": args.participant_code, "name": f"Stain Spectrum ∆{t['cone']} base",
            "description": "Sheet names: " + ", ".join(f"{n} {a:g}" for n, a in t["rows"]), "formulation": base_rows})
        state["bases"][base_key] = base["code"]
        save()
        log(f"base glaze {base['code']} (∆{t['cone']})")
    base_code = state["bases"][base_key]
    recipe_key = f"SS|{base_code}|{t['stainNumber']}|{t['stainPct']}"
    if recipe_key not in state["recipes"]:
        stain = stain_material(t["stainNumber"], t["stainLabel"])
        recipe = admin.call("POST", f"/admin/base-glazes/{base_code}/recipes", {
            "name": f"{t['stainNumber']} {t['stainLabel']} {t['stainPct']:g}% ∆{t['cone']}"[:180],
            "description": f"{t['stainLabel']} stain ({stain}) at {t['stainPct']:g}% on the ∆{t['cone']} base. Sheet: {t['sheet']}"[:1000],
            "additions": [{"rawName": stain, "amount": t["stainPct"], "unit": "%"}]})
        state["recipes"][recipe_key] = {"id": recipe["id"], "code": recipe.get("code"), "calculated": calculate(recipe["id"])}
        save()
    return state["recipes"][recipe_key]["id"]


def recipe_for_lab_tile(t):
    rows = [{"rawName": chem_name(n), "amount": a, "unit": "%"} for n, a in t["rows"]]
    recipe_key = f"NS|{t['glaze']}|{t['lab']}|" + "|".join(f"{m['rawName']}={m['amount']}" for m in rows)
    if recipe_key not in state["recipes"]:
        title = re.sub(r"[_\s]+\d{1,2}$", "", t["name"]).replace("-", " ").strip()
        recipe_json = {"materials": rows, "sheetRows": [{"name": n, "amount": a} for n, a in t["rows"]],
                       "water": t["water"], "dip": t["dip"], "cone": t["cone"], "source": t["sheet"]}
        recipe = admin.call("POST", "/admin/recipes", {
            "name": f"{t['glaze']} ∆{t['cone']} · {t['lab'].split(' - ', 1)[-1].strip()} · {title}"[:180],
            "description": f"{t['glaze']}, {t['lab']}. Sheet: {t['sheet']}"[:1000],
            "recipeJson": json.dumps(recipe_json, ensure_ascii=False)})
        state["recipes"][recipe_key] = {"id": recipe["id"], "calculated": calculate(recipe["id"])}
        save()
    return state["recipes"][recipe_key]["id"]


def tile_id(unit, t):
    """Tile names repeat across the labs of one glaze (Original_01 in Lab 1, Lab 2, ...), so the lab is part of the id."""
    return external_id(unit["key"], t.get("lab") or "", t["name"])


def all_records(batch_id):
    """GET /records pages by externalRecordId (max 500 per page)."""
    out, after = {}, None
    while True:
        page = admin.call("GET", f"/admin/imports/{batch_id}/records?limit=500" + (f"&after={requests.utils.quote(after)}" if after else "")) or []
        for r in page:
            out[r["externalRecordId"]] = r
        if len(page) < 500:
            return out
        after = page[-1]["externalRecordId"]


def photo_bytes(path):
    if path.lower().endswith(".gif"):
        buffer = io.BytesIO()
        Image.open(path).convert("RGB").save(buffer, "PNG")
        return buffer.getvalue(), "image/png"
    data = open(path, "rb").read()
    return data, "image/png" if path.lower().endswith(".png") else "image/jpeg"


# ------------------------------------------------------------------ per folder: recipes, batch, register, PUT, complete, approve
for unit_no, unit in enumerate(units, 1):
    todo = [t for t in unit["tiles"] if state["tiles"].get(tile_id(unit, t), {}).get("done") is not True]
    if not todo:
        continue
    log(f"[{unit_no}/{len(units)}] {unit['key']}: {len(todo)} tiles")
    refresh_if_needed()
    for t in todo:
        t["recipeId"] = recipe_for_stain_tile(t) if unit["set"] == "STAIN SPECTRUM" else recipe_for_lab_tile(t)
        t["externalId"] = tile_id(unit, t)
    if unit["key"] not in state["batches"]:
        batch = admin.call("POST", "/admin/imports", {"name": f"{unit['set']} · {unit['label']}"[:180], "sourceLabel": f"Data/{unit['key']}",
                                                      "defaultTileVariantKey": "white", "autoApprove": True})
        state["batches"][unit["key"]] = batch["id"]
        save()
    batch_id = state["batches"][unit["key"]]

    for start in range(0, len(todo), 200):
        chunk = todo[start:start + 200]
        payloads, rows = {}, []
        for t in chunk:
            data, content_type = photo_bytes(t["image"])
            payloads[t["externalId"]] = data
            labels = {"source": t["sheet"], "sheetName": t["name"][:200]}
            if t.get("dip"):
                labels["dip"] = str(t["dip"])
            if unit["set"] == "STAIN SPECTRUM":
                labels.update(stain=f"{t['stainNumber']} {t['stainLabel']}", stainPercent=f"{t['stainPct']:g}")
            else:
                labels.update(glaze=t["glaze"], lab=t["lab"])
            rows.append({"externalRecordId": t["externalId"], "fileName": os.path.basename(t["image"]).rsplit(".", 1)[0][:200] + (".png" if content_type == "image/png" else ".jpg"),
                         "contentType": content_type, "sizeBytes": len(data), "sha256": hashlib.sha256(data).hexdigest(),
                         "tileVariantKey": "white", "coneMin": t["cone"], "coneMax": t["cone"], "atmosphere": t["atmosphere"] or "oxidation",
                         "recipeId": t["recipeId"], "labels": labels})
        registered = admin.call("POST", f"/admin/imports/{batch_id}/records", {"records": rows})

        def put(rec):
            if not rec.get("accepted"):
                return rec["externalRecordId"], f"refused {rec.get('errors')}"
            if not rec.get("upload"):
                return rec["externalRecordId"], None  # already uploaded in an earlier run
            r = send("PUT", rec["upload"]["url"], data=payloads[rec["externalRecordId"]], headers=rec["upload"].get("headers") or {}, timeout=180)
            return rec["externalRecordId"], None if r.status_code in (200, 204) else f"PUT {r.status_code}"

        sent = []
        with concurrent.futures.ThreadPoolExecutor(args.workers) as pool:
            for ext, problem in pool.map(put, registered["records"]):
                if problem:
                    log(f"  {ext}: {problem}")
                else:
                    sent.append(ext)
        if sent:
            admin.call("POST", f"/admin/imports/{batch_id}/records/complete", {"externalRecordIds": sent})
        for ext in sent:
            state["tiles"][ext] = {"batch": batch_id, "done": "sent"}
        save()

    # wait for validation, then approve what landed in review
    wanted = {t["externalId"] for t in todo}
    records = {}
    for _ in range(300):
        records = all_records(batch_id)
        if all(records.get(e, {}).get("status") in ("Validated", "NeedsReview", "Failed") for e in wanted if e in records):
            break
        time.sleep(3)

    def approve(ext):
        rec = records.get(ext, {})
        if rec.get("imageId") and rec.get("approvalStatus") not in ("Approved", "Rejected"):
            admin.call("POST", f"/admin/images/{rec['imageId']}/approve", {"note": "bulk import auto-approve"}, expect=(204, 409))
        return ext, rec

    with concurrent.futures.ThreadPoolExecutor(args.workers) as pool:
        for ext, rec in pool.map(approve, [e for e in wanted if e in records]):
            state["tiles"][ext] = {"batch": batch_id, "imageId": rec.get("imageId"), "status": rec.get("status"), "done": True}
    save()
    log(f"  {unit['key']}: {sum(1 for e in wanted if state['tiles'].get(e, {}).get('done') is True)}/{len(wanted)} approved")

# ------------------------------------------------------------------ summary
done = [v for v in state["tiles"].values() if v.get("done") is True]
calculated = sum(1 for r in state["recipes"].values() if r.get("calculated"))
log("---- summary")
log(f"photos imported and approved: {len(done)} of {total}")
log(f"recipes: {len(state['recipes'])} ({calculated} with chemistry), base glazes: {len(state['bases'])}, import batches: {len(state['batches'])}")
log(f"skipped sheet entries without a matching photo: {len(skipped)} (see {args.skipped_report})")
