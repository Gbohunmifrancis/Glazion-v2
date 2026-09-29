# Glazion-v2 API

.NET 10 single microservice for the first Glazion platform slice:

- Admin-created username/password users.
- Admin-assigned capture codes.
- Code-scoped recipe lists.
- Direct Cloudflare R2 uploads using short-lived presigned URLs.
- PostgreSQL-backed upload state with concurrency-safe completion.
- Admin upload review, approval, and rejection.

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

1. `POST /api/v1/auth/login`
2. Admin creates user: `POST /api/v1/admin/users`
3. Admin creates code: `POST /api/v1/admin/codes`
4. Admin creates recipes: `POST /api/v1/admin/recipes`
5. Admin assigns recipe IDs: `POST /api/v1/admin/codes/{codeId}/recipes`
6. User loads context: `GET /api/v1/me/capture-context`
7. User creates upload: `POST /api/v1/uploads`
8. User gets R2 URL: `POST /api/v1/uploads/{uploadId}/presign`
9. Client performs `PUT` to the returned R2 URL using returned headers.
10. Client completes: `POST /api/v1/uploads/{uploadId}/complete`
11. Admin reviews: `GET /api/v1/admin/uploads?status=Uploaded`, then approve/reject.

Swagger is available in Development at `/swagger`.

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
- Add a background quality-validation/indexing worker before enabling automatic search indexing. This first slice stops at admin approval and preserves the upload state needed for that worker.
- Replace the temporary opaque session store with a dedicated auth provider when self-service identity is introduced.
