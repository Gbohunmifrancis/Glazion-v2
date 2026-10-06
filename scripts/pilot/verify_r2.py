"""Check that the imported photos are really in R2. Read only.

  1. counts every import record per batch and how many have an image
  2. for a sample per batch, downloads the original, display and thumbnail files from R2 through the API's
     signed links and compares the original's SHA-256 with the hash the API recorded when it was imported

    python verify_r2.py --api https://glazion-api-prod-production.up.railway.app [--sample 3]
"""
import argparse
import collections
import getpass
import hashlib
import os
import sys
import time

import requests

parser = argparse.ArgumentParser()
parser.add_argument("--api", required=True)
parser.add_argument("--admin", default="admin")
parser.add_argument("--sample", type=int, default=3, help="images downloaded per batch")
args = parser.parse_args()
API = args.api.rstrip("/") + "/api/v2"

password = os.environ.get("GLAZION_ADMIN_PASSWORD") or getpass.getpass(f"Admin password for {args.admin}: ")
for attempt in range(8):
    try:
        login = requests.post(f"{API}/auth/login", json={"username": args.admin, "password": password}, timeout=60)
        break
    except (requests.ConnectionError, requests.Timeout):
        if attempt == 7:
            raise
        time.sleep(min(60, 2 ** attempt))
if login.status_code != 200:
    sys.exit(f"Sign-in failed: {login.status_code} {login.text[:200]}")
headers = {"Authorization": f"Bearer {login.json()['tokens']['accessToken']}"}


def fetch(url, **kwargs):
    """GET with backoff: this machine's DNS drops out for seconds at a time."""
    for attempt in range(8):
        try:
            return requests.get(url, timeout=60, **kwargs)
        except (requests.ConnectionError, requests.Timeout) as ex:
            if attempt == 7:
                raise
            wait = min(60, 2 ** attempt)
            print(f"  network error ({ex.__class__.__name__}); retrying in {wait}s", flush=True)
            time.sleep(wait)


def get(path):
    r = fetch(API + path, headers=headers)
    r.raise_for_status()
    return r.json()


batches = get("/admin/imports")
batches = batches if isinstance(batches, list) else batches.get("items", [])
totals = collections.Counter()
problems = []
for batch in batches:
    records, after = [], None
    while True:
        page = get(f"/admin/imports/{batch['id']}/records?limit=500" + (f"&after={requests.utils.quote(after)}" if after else ""))
        records += page
        if len(page) < 500:
            break
        after = page[-1]["externalRecordId"]
    with_image = [r for r in records if r.get("imageId")]
    totals["records"] += len(records)
    totals["with image"] += len(with_image)
    for rec in with_image[: args.sample]:
        try:
            image = get(f"/admin/images/{rec['imageId']}")
        except requests.RequestException as ex:
            problems.append(f"{batch['name']} {rec['externalRecordId']}: could not read image ({ex.__class__.__name__})")
            continue
        for kind in ("downloadUrl", "displayUrl", "thumbnailUrl"):
            url = image.get(kind)
            if not url:
                problems.append(f"{batch['name']} {rec['externalRecordId']}: no {kind}")
                continue
            try:
                body = fetch(url)
            except requests.RequestException as ex:
                problems.append(f"{batch['name']} {rec['externalRecordId']}: {kind} {ex.__class__.__name__}")
                continue
            totals[f"{kind} fetched"] += 1
            if body.status_code != 200 or not body.content:
                problems.append(f"{batch['name']} {rec['externalRecordId']}: {kind} -> {body.status_code}")
                continue
            totals[f"{kind} ok"] += 1
            if kind == "downloadUrl":
                if image.get("sha256") and hashlib.sha256(body.content).hexdigest() == image["sha256"].lower():
                    totals["original hash matches"] += 1
                else:
                    problems.append(f"{batch['name']} {rec['externalRecordId']}: original hash differs")

print(f"batches: {len(batches)}, import records: {totals['records']}, with an image: {totals['with image']}")
print(f"originals downloaded from R2: {totals['downloadUrl ok']}/{totals['downloadUrl fetched']}, "
      f"SHA-256 identical to the import: {totals['original hash matches']}")
print(f"display images: {totals['displayUrl ok']}/{totals['displayUrl fetched']}, thumbnails: {totals['thumbnailUrl ok']}/{totals['thumbnailUrl fetched']}")
print("problems:" if problems else "no problems found", *problems[:30], sep="\n  ")
