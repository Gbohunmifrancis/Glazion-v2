"""Pilot upload of STAIN SPECTRUM tiles with their recipe constituents.

For the first N stain folders (default 5) under Data/STAIN  SPECTRUM:
  * reads each tile's recipe from the folder's spreadsheet (base glaze materials + stain %, cone, atmosphere)
  * registers the base glazes and one coded variation per (base, stain, %) for a pilot participant, with
    chemistry calculated, so every photo is linked to its full list of constituents
  * admin path: oxidation tiles go in through an import batch (auto-approve)
  * participant path: reduction tiles go in through the participant's capture code, like the Capture app
  * approves everything that lands in review, since the tiles are below the 1200 px quality minimum

Resumable: progress is kept in a state file next to this script (outside git), including the pilot
participant's generated password. Prompts for the admin password; it is never stored.

    python pilot_upload.py --api https://glazion-api-prod-production.up.railway.app --data "C:/.../Data"
"""
import argparse
import getpass
import hashlib
import io
import json
import os
import re
import secrets
import sys
import time

import openpyxl
import requests
from PIL import Image

parser = argparse.ArgumentParser()
parser.add_argument("--api", required=True)
parser.add_argument("--data", required=True, help="folder containing 'STAIN  SPECTRUM'")
parser.add_argument("--stains", type=int, default=5)
parser.add_argument("--admin", default="admin")
parser.add_argument("--participant", default="pilot_p01")
parser.add_argument("--participant-code", default="P01")
parser.add_argument("--state", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "pilot-state.json"))
args = parser.parse_args()
API = args.api.rstrip("/") + "/api/v2"

# Spreadsheet names -> chemistry database names; anything else is kept as written
MATERIAL_NAMES = {"mahavir feldspar": "Mahavir Potash Feldspar", "gerstley borate": "Gerstley Borate", "ball clay": "Ball Clay"}
STAIN_NAMES = {"6000": "Stain 6000", "6001": "Mason Stain 6001", "6003": "Mason Stain 6003", "6006": "Stain 6006", "6020": "Stain 6020"}

state = json.load(open(args.state, encoding="utf-8")) if os.path.exists(args.state) else {}


def save():
    json.dump(state, open(args.state, "w", encoding="utf-8"), indent=2)


def log(message):
    print(time.strftime("%H:%M:%S"), message, flush=True)


def never_sent(ex):
    """True when the request failed before reaching the server (DNS lookup or connect), so a retry cannot duplicate it."""
    if isinstance(ex, requests.ConnectTimeout):
        return True
    text = repr(ex)
    return "NameResolutionError" in text or "NewConnectionError" in text or "getaddrinfo failed" in text


def send(method, url, **kwargs):
    """requests.request with backoff on network errors. GET and PUT (idempotent) always retry; POST only retries
    when the request never left this machine, so a dropped connection cannot create a duplicate."""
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
    def __init__(self, token=None):
        self.token = token

    def request(self, method, path, expect=(200, 201, 204), **kwargs):
        headers = {"Authorization": f"Bearer {self.token}"} if self.token else {}
        for attempt in range(5):
            r = send(method, API + path, headers=headers, timeout=60, **kwargs)
            if r.status_code == 429:
                time.sleep(15)
                continue
            if r.status_code not in expect:
                raise RuntimeError(f"{method} {path} -> {r.status_code}: {r.text[:400]}")
            return r.json() if r.content and "json" in r.headers.get("content-type", "") else None
        raise RuntimeError(f"{method} {path} rate limited")

    def get(self, path, **kw):
        return self.request("GET", path, **kw)

    def post(self, path, body=None, **kw):
        return self.request("POST", path, json=body, **kw)


def sign_in(username, password):
    data = Api().post("/auth/login", {"username": username, "password": password})
    return Api(data["tokens"]["accessToken"])


def items(data):
    return data if isinstance(data, list) else (data or {}).get("items") or []


# ------------------------------------------------------------------ read tiles and recipes
def read_tiles():
    folders = sorted(d for d in os.listdir(os.path.join(args.data, "STAIN  SPECTRUM")) if os.path.isdir(os.path.join(args.data, "STAIN  SPECTRUM", d)))[: args.stains]
    tiles = []
    for folder in folders:
        root = os.path.join(args.data, "STAIN  SPECTRUM", folder)
        stain_number = folder.split()[0]
        stain_label = folder[len(stain_number):].strip()
        # The crop folder is named differently per stain ("images", "Alpine images", ...)
        images = {}
        for sub in [d for d in os.listdir(root) if os.path.isdir(os.path.join(root, d))]:
            for f in os.listdir(os.path.join(root, sub)):
                if f.lower().endswith(".gif"):
                    images[os.path.splitext(f)[0]] = os.path.join(root, sub, f)
        for sheet in [f for f in os.listdir(root) if f.lower().endswith(".xlsx")]:
            rows = list(openpyxl.load_workbook(os.path.join(root, sheet), data_only=True).worksheets[0].iter_rows(values_only=True))
            i = 0
            while i < len(rows):
                header = rows[i][0]
                if isinstance(header, str) and header.strip() in images and rows[i + 1][0] == "Materials":
                    tile = {"name": header.strip(), "image": images[header.strip()], "stainNumber": stain_number, "stainLabel": stain_label,
                            "sheet": sheet, "base": [], "stainPct": None, "cone": None, "atmosphere": None}
                    j = i + 2
                    while j < len(rows) and rows[j][0] is not None:
                        name, amount = str(rows[j][0]).strip(), rows[j][1]
                        if name == "Firing Atmosphere":
                            tile["atmosphere"] = "reduction" if str(amount).lower().startswith("red") else "oxidation"
                        elif "∆" in name:
                            tile["cone"] = int(re.search(r"∆\s*(\d+)", name).group(1))
                            tile["stainPct"] = round(float(amount) * 100, 3)
                        else:
                            tile["base"].append({"rawName": MATERIAL_NAMES.get(name.lower(), name), "amount": float(amount), "unit": "%"})
                        j += 1
                    if stain_number in tile["name"]:
                        tiles.append(tile)
                    i = j
                else:
                    i += 1
    return tiles


def png_bytes(path):
    """GIF crops are not an accepted upload type; convert losslessly to PNG."""
    buffer = io.BytesIO()
    Image.open(path).convert("RGB").save(buffer, "PNG")
    return buffer.getvalue()


tiles = read_tiles()
log(f"{len(tiles)} tiles from {args.stains} stain folders: "
    f"{sum(t['atmosphere'] == 'oxidation' for t in tiles)} oxidation (admin import), {sum(t['atmosphere'] == 'reduction' for t in tiles)} reduction (participant)")

# ------------------------------------------------------------------ admin sign-in and pilot participant
admin = sign_in(args.admin, os.environ.get("GLAZION_ADMIN_PASSWORD") or getpass.getpass(f"Admin password for {args.admin}: "))
log("admin signed in")

if "participantId" not in state:
    existing = next((u for u in items(admin.get(f"/admin/users?search={args.participant}")) if u.get("username") == args.participant), None)
    if existing:
        raise SystemExit(f"User {args.participant} already exists but is not in {args.state}; pass --participant with a new name.")
    password = "Pilot-" + secrets.token_urlsafe(12)
    user = admin.post("/admin/users", {"username": args.participant, "password": password, "displayName": "Pilot Participant",
                                       "participantCode": args.participant_code})
    state.update(participantId=user["id"], participantPassword=password)
    save()
    log(f"created participant {args.participant} ({args.participant_code}); password saved in {args.state}")

participant = sign_in(args.participant, state["participantPassword"])
log("participant signed in (participant login works on this API)")

# ------------------------------------------------------------------ recipes: base glazes and coded variations
state.setdefault("bases", {})
state.setdefault("recipes", {})
for tile in tiles:
    base_key = f"cone{tile['cone']}|" + "|".join(f"{m['rawName']}={m['amount']}" for m in tile["base"])
    if base_key not in state["bases"]:
        base = admin.post("/admin/base-glazes", {"participantCode": args.participant_code, "name": f"Stain Spectrum ∆{tile['cone']} base",
                                                 "description": f"Base from {tile['sheet']}", "formulation": tile["base"]})
        state["bases"][base_key] = base["code"]
        save()
        log(f"base glaze {base['code']} (∆{tile['cone']})")
    tile["baseCode"] = state["bases"][base_key]
    recipe_key = f"{tile['baseCode']}|{tile['stainNumber']}|{tile['stainPct']}"
    if recipe_key not in state["recipes"]:
        stain = STAIN_NAMES.get(tile["stainNumber"], f"Stain {tile['stainNumber']}")
        recipe = admin.post(f"/admin/base-glazes/{tile['baseCode']}/recipes",
                            {"name": f"{tile['stainNumber']} {tile['stainLabel']} {tile['stainPct']:g}% ∆{tile['cone']}",
                             "description": f"{tile['stainLabel']} stain at {tile['stainPct']:g}% on the ∆{tile['cone']} base",
                             "additions": [{"rawName": stain, "amount": tile["stainPct"], "unit": "%"}]})
        admin.post(f"/recipes/{recipe['id']}/calculate", expect=(200, 201, 422))
        state["recipes"][recipe_key] = {"id": recipe["id"], "code": recipe.get("code")}
        save()
        log(f"recipe {recipe.get('code')} {recipe['name']}")
    tile["recipeId"] = state["recipes"][recipe_key]["id"]
    tile["recipeCode"] = state["recipes"][recipe_key]["code"]

# ------------------------------------------------------------------ capture code with the pilot recipes
if "captureCodeId" not in state:
    code = admin.post("/admin/capture-codes", {"assignedUserId": state["participantId"], "labelPrefix": "PILOT"})
    state["captureCodeId"] = code["id"]
    save()
    log(f"capture code …{code['maskedSuffix']} issued to the participant")
admin.post(f"/admin/capture-codes/{state['captureCodeId']}/recipes", {"recipeIds": sorted({t['recipeId'] for t in tiles})}, expect=(204,))
context = participant.get("/me/capture-context")
log(f"participant capture context lists {len(context['recipes'])} recipes")

# ------------------------------------------------------------------ admin path: import batch for oxidation tiles
state.setdefault("imported", {})
ox = [t for t in tiles if t["atmosphere"] == "oxidation" and t["name"] not in state["imported"]]
if ox:
    if "batchId" not in state:
        batch = admin.post("/admin/imports", {"name": f"Stain Spectrum pilot ({args.stains} stains)", "sourceLabel": "Data/STAIN  SPECTRUM",
                                              "defaultTileVariantKey": "white", "autoApprove": True})
        state["batchId"] = batch["id"]
        save()
    rows, payloads = [], {}
    for t in ox:
        data = png_bytes(t["image"])
        payloads[t["name"]] = data
        rows.append({"externalRecordId": t["name"], "fileName": t["name"] + ".png", "contentType": "image/png", "sizeBytes": len(data),
                     "sha256": hashlib.sha256(data).hexdigest(), "tileVariantKey": "white", "coneMin": t["cone"], "coneMax": t["cone"],
                     "atmosphere": "oxidation", "recipeId": t["recipeId"],
                     "labels": {"stain": f"{t['stainNumber']} {t['stainLabel']}", "stainPercent": f"{t['stainPct']:g}", "source": t["sheet"]}})
    registered = admin.post(f"/admin/imports/{state['batchId']}/records", {"records": rows})
    for rec in registered["records"]:
        if not rec.get("accepted") or not rec.get("upload"):
            log(f"  import row {rec['externalRecordId']} refused: {rec.get('errors')}")
            continue
        put = send("PUT", rec["upload"]["url"], data=payloads[rec["externalRecordId"]], headers=rec["upload"].get("headers") or {}, timeout=120)
        if put.status_code not in (200, 204):
            raise RuntimeError(f"storage PUT failed for {rec['externalRecordId']}: {put.status_code}")
    admin.post(f"/admin/imports/{state['batchId']}/records/complete", {"externalRecordIds": [t["name"] for t in ox]})
    log(f"admin imported {len(ox)} oxidation tiles; waiting for validation")
    pending = {t["name"] for t in ox}
    for _ in range(120):
        records = {r["externalRecordId"]: r for r in items(admin.get(f"/admin/imports/{state['batchId']}/records"))}
        if all(records.get(n, {}).get("status") in ("Validated", "NeedsReview", "Failed") for n in pending):
            break
        time.sleep(2)
    for name in pending:
        rec = records.get(name, {})
        if rec.get("imageId") and rec.get("approvalStatus") != "Approved":
            admin.post(f"/admin/images/{rec['imageId']}/approve", {"note": "pilot batch auto-approve"}, expect=(204, 409))
        state["imported"][name] = {"imageId": rec.get("imageId"), "status": rec.get("status"), "quality": rec.get("qualityStatus")}
    save()

# ------------------------------------------------------------------ participant path: capture uploads for reduction tiles
state.setdefault("uploaded", {})
red = [t for t in tiles if t["atmosphere"] == "reduction" and t["name"] not in state["uploaded"]]
for t in red:
    data = png_bytes(t["image"])
    upload = participant.post("/uploads", {"captureCodeId": context["codeId"], "fileName": t["name"] + ".png", "contentType": "image/png",
                                          "sizeBytes": len(data), "sha256": hashlib.sha256(data).hexdigest(), "recipeId": t["recipeId"]})
    presign = participant.post(f"/uploads/{upload['id']}/presign")
    put = send("PUT", presign["url"], data=data, headers=presign.get("headers") or {}, timeout=120)
    if put.status_code not in (200, 204):
        raise RuntimeError(f"storage PUT failed for {t['name']}: {put.status_code}")
    participant.post(f"/uploads/{upload['id']}/complete")
    state["uploaded"][t["name"]] = {"uploadId": upload["id"]}
    save()
if red:
    log(f"participant uploaded {len(red)} reduction tiles; waiting for validation")
for name, entry in state["uploaded"].items():
    if entry.get("status") == 8:
        continue
    for _ in range(90):
        u = participant.get(f"/uploads/{entry['uploadId']}")
        if u["status"] in (4, 5, 6, 8, 9):
            break
        time.sleep(2)
    if u["status"] == 4:
        admin.post(f"/admin/uploads/{entry['uploadId']}/approve", {"note": "pilot auto-approve"}, expect=(204, 409))
    entry["status"] = u["status"]
save()

# ------------------------------------------------------------------ summary
time.sleep(5)
statuses = {}
for entry in state["uploaded"].values():
    status = participant.get(f"/uploads/{entry['uploadId']}")["status"]
    statuses[status] = statuses.get(status, 0) + 1
images = items(admin.get("/admin/images?pageSize=100"))
pilot_images = [i for i in images if i.get("id") in {v.get("imageId") for v in state["imported"].values()}]
log("---- summary")
log(f"base glazes: {len(state['bases'])}, coded recipes with constituents: {len(state['recipes'])}")
log(f"admin import: {len(state['imported'])} oxidation tiles in batch {state.get('batchId')}")
log(f"participant uploads: {len(state['uploaded'])} reduction tiles, statuses {statuses} (8 = Indexed)")
log(f"capture context recipes: {len(context['recipes'])}")
sample = next(iter(state["recipes"].values()))
log(f"sample recipe {sample['code']}: " + json.dumps(admin.get(f"/admin/recipes/{sample['id']}"), ensure_ascii=False)[:400])
