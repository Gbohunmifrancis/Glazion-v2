"""Deactivate the 16 pilot recipes P01-B2-001..016 (the first ∆10 base, with EPK left uncalculated and no photos).

The bulk upload re-registered the ∆10 tiles on a new base with EPK calculated as Kaolin, so these 16 are unused.
Deactivating is reversible (PATCH isActive back to true). Shows what it would change; pass --apply to change it.

    python deactivate_pilot_recipes.py --api https://glazion-api-prod-production.up.railway.app [--apply]
"""
import argparse
import getpass
import json
import os
import sys

import requests

HERE = os.path.dirname(os.path.abspath(__file__))
parser = argparse.ArgumentParser()
parser.add_argument("--api", required=True)
parser.add_argument("--admin", default="admin")
parser.add_argument("--state", default=os.path.join(HERE, "pilot-state.json"))
parser.add_argument("--apply", action="store_true", help="deactivate (without it, only lists)")
args = parser.parse_args()
API = args.api.rstrip("/") + "/api/v2"

pilot = json.load(open(args.state, encoding="utf-8"))
targets = sorted((v["code"], v["id"]) for v in pilot.get("recipes", {}).values() if (v.get("code") or "").startswith("P01-B2-"))
if len(targets) != 16:
    sys.exit(f"Expected 16 P01-B2 recipes in {args.state}, found {len(targets)}; stopping.")

login = requests.post(f"{API}/auth/login", json={"username": args.admin, "password": os.environ.get("GLAZION_ADMIN_PASSWORD") or getpass.getpass(f"Admin password for {args.admin}: ")}, timeout=60)
if login.status_code != 200:
    sys.exit(f"Sign-in failed: {login.status_code} {login.text[:200]}")
headers = {"Authorization": f"Bearer {login.json()['tokens']['accessToken']}"}

changed = 0
for code, recipe_id in targets:
    r = requests.get(f"{API}/admin/recipes/{recipe_id}", headers=headers, timeout=60)
    if r.status_code != 200:
        print(f"  {code}: not found ({r.status_code}), skipped")
        continue
    recipe = r.json()
    # Guard: only the uncalculated EPK version of the ∆10 base, exactly as the pilot created it
    is_pilot_epk = recipe.get("code") == code and "∆10" in recipe.get("name", "") and '"EPK"' in (recipe.get("recipeJson") or "")
    if not is_pilot_epk:
        print(f"  {code}: does not look like the pilot's EPK recipe, left alone")
        continue
    if not recipe.get("isActive"):
        print(f"  {code}: already inactive")
        continue
    if not args.apply:
        print(f"  {code}: would deactivate  ({recipe['name']})")
        continue
    p = requests.patch(f"{API}/admin/recipes/{recipe_id}", headers=headers, json={"isActive": False}, timeout=60)
    print(f"  {code}: {'deactivated' if p.status_code in (200, 204) else f'failed {p.status_code} {p.text[:150]}'}")
    changed += p.status_code in (200, 204)

print(f"\n{changed} deactivated." if args.apply else "\nNothing changed. Run again with --apply to deactivate.")
