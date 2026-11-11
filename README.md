# Glazion-v2 API

.NET 10 single microservice for the first Glazion platform slices:

- Admin-created username/password users.
- Admin-assigned capture codes.
- Code-scoped recipe lists.
- Direct Cloudflare R2 uploads using short-lived presigned URLs.
- PostgreSQL-backed upload state with concurrency-safe completion.
- Admin upload review, approval, and rejection.
- Tile tasks: recipes assigned to a participant per clay body with a due date, marked done, photographed, reassignable ([`docs/tile-tasks.md`](docs/tile-tasks.md)).
- Match check: every search beside each tile it suggested, with the tile's file, recipe and UMF, for admins to verify matches ([`docs/match-check.md`](docs/match-check.md)).
- AI copies: library photos remade once by an image model as new photographs of the same glaze, approved by an admin before they replace the photo anywhere ([`docs/ai-copies.md`](docs/ai-copies.md)).
- **Image ingestion pipeline** (recipe-to-image slice 1): canonical image identity, bulk import of the labelled corpus into R2, server-side validation worker, and recipe/UMF linkage. Design: [`docs/recipe-to-image/image-ingestion-pipeline.md`](docs/recipe-to-image/image-ingestion-pipeline.md).

The implementation follows the attached document-service conventions where useful: .NET 10, one API host, PostgreSQL through EF Core/Npgsql, structured startup logging, health checks, migrations, clear configuration, and thin controllers. It deliberately avoids unrelated document-service overhead such as RabbitMQ, Redis authorization catalogs, multi-tenancy, and external audit packages for this first slice.

## Local run

Prerequisites: .NET 10 SDK and Docker.

```bash
docker compose up -d glazion-postgres
export PATH="$HOME/.dotnet:$PATH"
dotnet run --project src/Glazion.Api --environment Development
```

Development bootstrap admin:

```text
username: admin
password: admin12345
```

Change the password through environment configuration before staging. Database migrations run on startup by default.

## R2 configuration

Set these configuration keys as environment variables in staging. Do not commit credentials:

```bash
ConnectionStrings__GlazionDb=Host=...;Port=5432;Database=glazion;Username=...;Password=...
R2__ServiceUrl=https://<account-id>.r2.cloudflarestorage.com
R2__Region=auto
R2__AccessKey=<access-key-id>
R2__SecretKey=<secret-access-key>
R2__Bucket=glazion-assets-stg
BootstrapAdmin__Username=admin
BootstrapAdmin__Password=<strong-password>
```

The mobile/web client never receives R2 credentials. It creates an upload through the API, obtains a scoped presigned `PUT`, uploads directly to R2, and calls complete. The API performs `HeadObject` validation before changing the row to `Uploaded`.

## API flow

Everything is under `/api/v2` and follows the contract in the clients' `@glazion/types` (numeric enums,
`PagedResult` lists, RFC 7807 errors with a `code`). Details: [`docs/frontend-alignment.md`](docs/frontend-alignment.md).

1. Sign in: `POST /api/v2/auth/login` → access + refresh token; renew with `POST /api/v2/auth/refresh` (rotating). Participants may self-register with `POST /api/v2/auth/register` and wait as Pending until an admin activates them (`PATCH /api/v2/admin/users/{id}/status`).
2. Admin creates user: `POST /api/v2/admin/users`
3. Admin creates recipes: `POST /api/v2/admin/recipes`
4. Admin issues a capture code: `POST /api/v2/admin/capture-codes` (the plain code is returned once)
5. Admin adds recipes to it: `POST /api/v2/admin/capture-codes/{codeId}/recipes`
   Or gives a participant tile tasks: `POST /api/v2/admin/tasks` (recipes × clay bodies, due date), which they mark done and photograph from the Capture app; open tasks can be reassigned. See [`docs/tile-tasks.md`](docs/tile-tasks.md).
6. User loads context: `GET /api/v2/me/capture-context`
7. User creates upload: `POST /api/v2/uploads` (optionally declaring `recipeId` or a lab `recipeCode`)
8. User gets R2 URL: `POST /api/v2/uploads/{uploadId}/presign`
9. Client performs `PUT` to the returned R2 URL using returned headers.
10. Client completes: `POST /api/v2/uploads/{uploadId}/complete`
11. Admin reviews: `GET /api/v2/admin/uploads?status=4` (NeedsReview), then approve (`{ note? }`) or reject (`{ reason }`). The upload becomes Indexed once searchable.

Swagger is available in Development at `/swagger`.

After step 10 the API creates an `ImageAsset` (the canonical `imageId`) and enqueues `image.validate`. The in-process worker streams the object from R2, verifies SHA-256, format, and dimensions, decodes it (SkiaSharp) to write upright `display.webp` and `thumbnail.webp` derivatives and score sharpness and exposure, quarantines failures, and moves the upload to `NeedsReview`. Blurry or badly exposed photos are flagged for the reviewer, never rejected automatically. Older images get derivatives with `POST /api/v2/admin/images/derivatives/backfill`. Approval (step 11) is only accepted once validation has run and may attach a `recipeId`.

## Recipe-to-image search

`POST /api/v2/recipe-image/search` takes a recipe's **materials** (`raw_recipe`), a stored recipe (by ID or lab code) or a UMF, plus optional firing and filters. Materials are broken down into a UMF with the calculator, and stains, which have no oxide analysis and so do not show in a UMF, are compared separately by stain and amount. The response gives the computed UMF and stains (`query.umf`, `query.colourants`), the `closestMatch`, `similar` suggestions (the best image of each other recipe), and the ranked `items` with a score breakdown, matched fields and limitations. It never fabricates a result: below the confidence threshold it returns `no_reliable_match`. Runs are persisted and can be re-read (`GET /api/v2/recipe-image/search/{id}`); `POST /api/v2/recipe-image/feedback` records relevance judgements. Recipes and search are system scoped: every signed-in account searches the whole approved corpus and can search by any recipe; `Features:RecipeImageRetrieval` (on by default) switches search off for everyone at once. Ranker, stains, filters and contracts: [`docs/recipe-to-image/04-search.md`](docs/recipe-to-image/04-search.md). Moving the vector index to Pinecone so it survives restarts, and adding chat knowledge: [`docs/deploy/pinecone.md`](docs/deploy/pinecone.md).

```bash
curl -X POST http://localhost:5136/api/v2/recipe-image/search \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" -H "Idempotency-Key: $(uuidgen)" \
  -d '{"query":{"type":"raw_recipe","materials":[
         {"rawName":"Minspar 200","amount":16},{"rawName":"Gerstley Borate","amount":20},{"rawName":"Ball Clay","amount":18},
         {"rawName":"Ferro Frit 3124","amount":23},{"rawName":"Mahavir Potash Feldspar","amount":12.5},{"rawName":"Wollastonite","amount":2},
         {"rawName":"Silica","amount":9},{"rawName":"Mason Stain 6001","amount":2.5}]},
       "firing":{"coneMin":6,"coneMax":6,"atmosphere":"oxidation"},"topK":12}'
```

## Frontend

The web and mobile clients live in `Realdiamond/glazion`. This API serves the `/api/v2` contract they are built on: auth with rotating refresh tokens and account status, capture codes, uploads, admin review, search, the UMF calculator, materials and chat ([`docs/chat.md`](docs/chat.md)). Their own `packages/api-client` was run against it end to end. Forgot-password is not implemented yet. What the apps need to switch over, and the remaining gaps: [`docs/frontend-alignment.md`](docs/frontend-alignment.md).

## UMF calculator

The client's calculator (`Realdiamond/glazion` `packages/chemistry`) is ported to the backend line for line, so the apps, search and indexing share one implementation and match to 10 decimal places. `POST /api/v2/umf/calculate` is stateless; `POST /api/v2/recipes/{id}/calculate` (or `/recipes/by-code/{code}/calculate`) stores an immutable snapshot and re-indexes linked images. The client's data files are in `src/Glazion.Api/ChemistryData/` and its 40 fixtures pass to 10 decimal places; re-sync after client data changes with `node tools/sync-chemistry-data.mjs <glazion checkout>`. Details and known issues: [`docs/umf-calculator.md`](docs/umf-calculator.md).

## Lab codes

Every test tile, recipe sheet, photograph and database record shares one short code: `A03-B2-009` is group A, participant 03, base glaze 2, variation 009. Admins assign participant codes on users; participants (or admins on their behalf) register immutable base glazes and numbered variations; the code is declared at capture (`recipeCode` on `POST /api/v2/uploads`), accepted in import manifests, carried into vector metadata, and used as the download filename. Rules and endpoints: [`docs/lab-code-naming.md`](docs/lab-code-naming.md).

## Bulk import of the labelled corpus

The importer never holds R2 credentials. It registers manifest rows with the API, receives API-generated object keys plus presigned `PUT` URLs, uploads directly to R2 with bounded concurrency, then asks the API to verify each object and create the image asset, its recipe/UMF link, and its validation job.

```bash
# manifest.jsonl: one JSON object per line, see docs/recipe-to-image/image-ingestion-pipeline.md §4.2
dotnet run --project tools/Glazion.Importer -- \
  --api http://localhost:5000 --token "$ADMIN_TOKEN" \
  --manifest ./corpus/manifest.jsonl --files ./corpus/images \
  --batch-name corpus-2026-09 --concurrency 16
```

The run is resumable (`--state import-state.json`, and registration is idempotent server-side). `GET /api/v2/admin/imports/{batchId}` returns the import report; `GET /api/v2/admin/images/{imageId}` shows one image with its provenance, recipe links, and pinned UMF snapshot.

Endpoints added by this slice:

```text
POST /api/v2/admin/imports                              create batch (autoApprove is explicit, default false)
POST /api/v2/admin/imports/{batchId}/records            register ≤200 manifest rows → object keys + presigned PUTs
POST /api/v2/admin/imports/{batchId}/records/complete   HeadObject verify → image assets + jobs
GET  /api/v2/admin/imports/{batchId}                    import report (counts by state and chemistry)
GET  /api/v2/admin/imports/{batchId}/records            records, filter by status, cursor on externalRecordId
POST /api/v2/admin/imports/{batchId}/close
GET  /api/v2/admin/images[/{imageId}]                   image identity, recipe links, UMF snapshot
```

## Concurrency and performance choices

- R2 upload bytes bypass the API process, reducing API memory and bandwidth pressure.
- PostgreSQL indexes cover usernames, object keys, owner/status history, and code/status review queues.
- Object keys are generated from UUIDs and are unique.
- Upload completion validates the actual R2 object before the state transition.
- `ConcurrencyStamp` is an EF concurrency token; simultaneous completion/approval attempts cannot silently overwrite each other.
- Completion is idempotent for already-completed states.
- Admin lists are bounded to 200 records in this initial slice; cursor pagination is the next staging hardening step.
- Upload endpoints use async I/O and cancellation tokens throughout.

## Production notes

- Use a real secret manager or deployment environment variables for database, R2, and bootstrap credentials.
- Set `Database__ApplyMigrationsOnStartup=false` if staging uses a separate migration job.
- Put the API behind HTTPS and an ingress/body-size limit consistent with `Uploads__MaxBytes`.
- The validation worker runs inside the API host (`Worker:Enabled`). For a separate worker deployment, run a second instance with the HTTP surface behind the ingress and `Worker:Enabled=false` on the API instances; claims use `FOR UPDATE SKIP LOCKED`, so several workers are safe.
- Email goes through Resend: set `Email__ApiKey` (the From address, `Email__From`, must be on a domain verified in Resend). Without a key emails are only logged. Emails are queued and sent in the background, so a failing email service never fails a request.
- Work emails come from the tasks' history and a job that runs every minute (in the instance with `Worker:Enabled`): admins' changes reach the participant in one email once the admin has finished, tiles made reach the admins once the participant stops, and reminders (overdue tiles, photos waiting, uploads that never finished or failed, base glaze steps left open) and the admins' morning summary (`Email__DigestHourUtc`) are each sent once. `Email__Reminders=false` turns reminders and the summary off.
- Derivative generation (`display.webp`/`thumbnail.webp`), pixel-level quality scoring, and vector indexing are the next slices; the job types and columns for them already exist.
- Replace the temporary opaque session store with a dedicated auth provider when self-service identity is introduced.
