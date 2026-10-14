"""Record the clay body on images that are already in Glazion.

Shows where the images came from (each import batch and each participant) with how many already have a clay body,
lets you pick the sources to tag, runs a dry run, and only writes after you confirm. Prompts for the admin password;
nothing is stored.

    python scripts/admin/tag_clay_body.py                      # production, tags porcelain
    python scripts/admin/tag_clay_body.py --clay-body stoneware --api http://localhost:5197
"""
import argparse
import getpass
import sys

import requests

parser = argparse.ArgumentParser()
parser.add_argument("--api", default="https://glazion-api-prod-production.up.railway.app")
parser.add_argument("--admin", default="admin")
parser.add_argument("--clay-body", default="porcelain", choices=["porcelain", "stoneware", "red_body"])
parser.add_argument("--overwrite", action="store_true", help="also change images that already have a different clay body")
args = parser.parse_args()
API = args.api.rstrip("/") + "/api/v2"


def fail(message):
    print(message)
    sys.exit(1)


r = requests.post(f"{API}/auth/login", json={"username": args.admin, "password": getpass.getpass(f"Password for {args.admin}: ")}, timeout=30)
if r.status_code != 200:
    fail(f"Sign-in failed ({r.status_code}).")
headers = {"Authorization": f"Bearer {r.json()['tokens']['accessToken']}"}

r = requests.get(f"{API}/admin/images/sources", headers=headers, timeout=120)
if r.status_code != 200:
    fail(f"Could not read image sources ({r.status_code}): {r.text[:300]}")
sources = [s for s in r.json() if s["kind"] != "all"]
total = next(s for s in r.json() if s["kind"] == "all")

print(f"\nImages in Glazion: {total['images']} ({total['withClayBody']} already have a clay body)\n")
print(f"{'#':>3}  {'kind':<12} {'images':>7} {'tagged':>7}  source")
for i, s in enumerate(sources, 1):
    print(f"{i:>3}  {s['kind']:<12} {s['images']:>7} {s['withClayBody']:>7}  {s['label']}")
print("\nA participant's images include tiles imported for them under their recipe codes, so a participant and a batch can overlap.")

picked = input(f"\nWhich sources are {args.clay_body}? Numbers separated by commas (blank to stop): ").strip()
if not picked:
    fail("Nothing changed.")
try:
    chosen = [sources[int(x) - 1] for x in picked.replace(" ", "").split(",")]
except (ValueError, IndexError):
    fail("Use the numbers from the list.")


def body(source, dry_run):
    selector = {"importBatchId": source["key"]} if source["kind"] == "importBatch" else {"participantCode": source["key"]}
    return {"clayBody": args.clay_body, "onlyIfMissing": not args.overwrite, "dryRun": dry_run, **selector}


print("\nDry run (nothing is written):")
planned = 0
for s in chosen:
    r = requests.post(f"{API}/admin/images/clay-body", headers=headers, json=body(s, True), timeout=300)
    if r.status_code != 200:
        fail(f"Dry run failed for {s['label']} ({r.status_code}): {r.text[:300]}")
    d = r.json()
    planned += d["updated"]
    print(f"  {s['label']}: {d['matched']} images, {d['updated']} would become {args.clay_body} ({d['reindexQueued']} searchable ones re-synced)")

if planned == 0:
    fail("\nNothing to change.")
if input(f"\nTag these as {args.clay_body}? Type yes to continue: ").strip().lower() != "yes":
    fail("Nothing changed.")

for s in chosen:
    r = requests.post(f"{API}/admin/images/clay-body", headers=headers, json=body(s, False), timeout=1800)
    if r.status_code != 200:
        fail(f"Failed for {s['label']} ({r.status_code}): {r.text[:300]}")
    d = r.json()
    print(f"  {s['label']}: {d['updated']} tagged {args.clay_body}, {d['reindexQueued']} queued for search re-sync")
print("\nDone. Search picks up the new clay body as the re-sync jobs finish (a few minutes for ~11,000 images).")
