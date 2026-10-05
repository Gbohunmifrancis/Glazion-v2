# Moving Railway from the layered API to `main`

The API live on Railway (`glazion-api-prod-production.up.railway.app`) runs the older layered build
(Api/Application/Domain/Infrastructure, never merged). `main` cannot be deployed onto its database as is:

| | Live (layered) | `main` |
|---|---|---|
| Migration history table | `glazion."__EFMigrationsHistory_Glazion"` | `public."__EFMigrationsHistory_Glazion"` |
| Migrations | `Phase2_InitialSchema`, `SwitchToJwtAuth`, `AddUserEmail` | `InitialCreate` … `AddImageDerivativesAndQualityMetrics` |
| Tables | same names in schema `glazion` | same names, different columns, plus 11 new tables |

`main` would find an empty history, run `InitialCreate`, and crash on `CREATE TABLE glazion."Recipes"`.

## Approach

New database, old one left untouched. Restore the live data next to `main`'s schema, copy it across with
`scripts/db-move/copy-legacy.sql`, then point the existing Railway service at `main` and the new database.
The public URL stays the same. Rollback is a redeploy plus one variable.

Rehearsed locally on 2026-10-05 against a copy of the layered schema: row counts matched, existing passwords
and capture codes still worked, and `main` served recipe counts, code recipes, recipe add/remove and
`recipeId`/`recipeName` on uploads from the copied data.

## What carries over

| Data | Result |
|---|---|
| Users | Copied with password hashes (both builds use the same PBKDF2 format); same passwords work |
| Recipes, capture code ↔ recipe links | Copied |
| Capture codes | Hash recomputed from the stored code, same as `main`; participants keep their codes. The plaintext `Code` column is not copied |
| Uploads | Copied; `RecipeId` is NULL (the live build never stored one) |
| Refresh tokens | Not copied: everyone signs in once after the switch |
| Audit events | Not copied (`main` has no audit table); kept readable in schema `legacy` |
| R2 objects | Untouched; uploads keep their object keys |

**Watch out for completed uploads.** `main` only approves an upload that has an `ImageAssets` row, which it
creates when an upload is completed. Copied uploads in `Uploaded`, `Validating`, `NeedsReview` or `Approved`
have no such row, so admins get `409 not_ready_for_review` on them. Step 1 counts them. If the count is not
zero, add a re-ingest step (an admin endpoint that runs `ImageIngestionService.RegisterUploadAsync` against the
existing R2 object) before the switch.

## Railway variables

`main` reads different names. Set these on the service before the deploy:

| Remove (live) | Set (`main`) |
|---|---|
| `R2__AccountId` | `R2__ServiceUrl` = `https://<account-id>.r2.cloudflarestorage.com` |
| `R2__AccessKeyId` | `R2__AccessKey` |
| `R2__SecretAccessKey` | `R2__SecretKey` |
| `R2__BucketName` | `R2__Bucket` |
| `R2__PublicBaseUrl`, `R2__UseR2`, `R2__KeyPrefix` | (not used) |
| `Jwt__*` | (not used; `main` uses opaque sessions) |
| `ConnectionStrings__GlazionDb` (old DB) | `ConnectionStrings__GlazionDb` (new DB) |

Keep `BootstrapAdmin__*`. It does nothing once an admin exists, but it must not be the development default.
If the R2 variables are wrong, upload and admin upload endpoints return 500 with "R2 is not configured".

## Steps

Commands assume `OLD_URL` and `NEW_URL` are the Postgres connection URLs (from Railway's database Variables
tab) and the repository root as the working directory.

1. **Preflight (read only)**
   ```bash
   psql "$OLD_URL" -c 'select "MigrationId" from glazion."__EFMigrationsHistory_Glazion"'
   psql "$OLD_URL" -c 'select "Status", count(*) from glazion."Uploads" group by 1'
   ```
   Expect the three layered migrations. Note any uploads in `Uploaded`/`Validating`/`NeedsReview`/`Approved` (see above).

2. **Create the new database.** Add a PostgreSQL service in the same Railway project. Don't point the API at it yet.

3. **Freeze writes.** Announce a short window, or scale the API service to 0 replicas, so no uploads land
   between the dump and the switch.

4. **Dump the live data and restore it as schema `legacy`**
   ```bash
   pg_dump -Fc -n glazion "$OLD_URL" > legacy.dump
   pg_restore --no-owner -d "$NEW_URL" legacy.dump
   psql "$NEW_URL" -c 'ALTER SCHEMA glazion RENAME TO legacy'
   ```

5. **Create `main`'s schema**
   ```bash
   dotnet ef migrations script --idempotent --project src/Glazion.Api -o main-schema.sql
   psql "$NEW_URL" -v ON_ERROR_STOP=1 -f main-schema.sql
   ```
   This runs before the app starts, so the bootstrap admin is never created and can't collide with the copied admin.

6. **Copy**
   ```bash
   psql "$NEW_URL" -f scripts/db-move/copy-legacy.sql
   ```
   Runs in one transaction and aborts if any table's counts differ. The final table must show matching columns.

7. **Switch the service.** Update the variables (above), point the service's source at `main` on GitHub
   (it builds with `railway.json` + `Dockerfile`), deploy, and scale back to 1 replica. Keep 1 replica:
   the background worker runs in the API process.

8. **Smoke test**
   - `GET /health` returns `healthy`
   - Admin signs in with the current password; `GET /api/v2/admin/capture-codes` shows `recipeCount`
   - A participant signs in, `GET /api/v2/me/capture-context` lists their recipes
   - `GET /api/v2/admin/uploads` returns 200 (proves the R2 variables)
   - One real upload with `recipeId`: create, presign, `PUT`, complete

## Rollback

The old database is never written to. Redeploy the previous deployment from Railway's Deployments tab and
restore the old `ConnectionStrings__GlazionDb` and R2/JWT variables. Anything written to the new database
after the switch would be lost, so decide within the first day.

## Clean up (after a week on `main`)

```sql
DROP SCHEMA legacy CASCADE;  -- on the new database
```
Then delete the old Postgres service.
