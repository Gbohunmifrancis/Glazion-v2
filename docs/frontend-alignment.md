# Frontend alignment: Realdiamond/glazion vs this backend

**Checked:** 2026-10-04, against `glazion-main.zip` (`packages/types`, `packages/api-client`, `docs/api-notes.md`).

The frontend was built against a "Glazion v2 API schema" (`schema.json`, 30 Sept 2026) and a deployed
API at `glazion-api-prod-production.up.railway.app`. That schema is not this repository's API. The
retrieval, search and UMF endpoints added in this branch match the frontend; the core
auth, upload and admin endpoints do not.

## 1. What matches

| Area | Status |
|------|--------|
| `POST/GET /api/v2/recipe-image/search`, `POST /api/v2/recipe-image/feedback` | Request and response match `packages/types/src/main.ts`, including negative low-fire cones, extra oxides such as FeO, `calculationProfile: "flux-to-1"`, RFC 7807 errors read through `detail`. The apps still have `SAMPLE_DATA.search = true`. |
| UMF calculation | The backend port passes the client's 40 fixtures. `POST /api/v2/umf/calculate` returns the same `{ chem, lines }` as `calculateRecipe`; suggestions and display groups use the client's field names. The apps still compute locally. |
| `GET /api/v2/materials` | Items in the client's `Material` shape. |

## 2. What does not match (core API)

The frontend calls `/api/v2/...` for everything below. This backend serves these features under
`/api/v1/...` with different shapes, so the Capture and Admin apps cannot talk to it as they are.

| Frontend expects | This backend has |
|------------------|------------------|
| `POST /api/v2/auth/login` → `{ tokens: { accessToken, refreshToken, expiresInSeconds }, userId, username, displayName, role, accountStatus }` | `POST /api/v1/auth/login` → `{ accessToken, expiresAt, userId, username, role }`; no refresh token |
| `POST /api/v2/auth/refresh`, `GET /api/v2/me` | Not implemented |
| `AccountStatus` Pending / Active / Suspended / Disabled; `PATCH /admin/users/{id}/status` | `IsActive` boolean only |
| Numeric enums (`UploadStatus` 0–10 including `Indexing` = 7, `Indexed` = 8; `UserRole` Admin = 0, Standard = 1) | Enums serialised as **strings** since slice 1; `UploadStatus` has no `Indexing`/`Indexed`, so even the numbers would differ from 7 upward |
| `PagedResult<T>` `{ items, totalCount, nextCursor }` with `cursor`, `pageSize` | Plain arrays capped at 100–200 |
| `/api/v2/admin/capture-codes` list (paged, `assignedUserId`, `activeOnly`), create with `labelPrefix`, `instructionVersionId`, `defaultTileVariantId`, revoke | `/api/v1/admin/codes` create with `userId`, `expiresAt`; no list, no revoke |
| `CaptureCodeDto.plainCode` only on create, `maskedSuffix` elsewhere (PRD CAP-02) | The full code is stored in plain text and returned everywhere, including `GET /me/capture-context` |
| `CaptureContextDto { codeId, maskedSuffix, labelPrefix, expiresAt, recipes }` | `{ code: { id, code, … }, recipes }` |
| `OverviewDto { totalUsers, activeCaptureCodes, activeRecipes, totalUploads, pendingReview }` | `{ users, activeCodes, recipes, uploads, pendingUploads }` |
| `UploadDto` / `AdminUploadDto` with `reviewNote`, `reviewedAt`, `ownerUsername` | Different fields; adds `imageId`, `nextAction`, `recipeCode` |
| Approve `{ note }` | Approve `{ recipeId, notes }` |
| `POST /api/v2/auth/register`, `/auth/forgot-password`, chat endpoints | Not implemented |

## 3. Answers to `docs/api-notes.md` for this backend

| Question | Answer |
|----------|--------|
| Upload has no recipe (blocking 1) | Partly solved: `POST /uploads` accepts a lab `recipeCode` (`A03-B2-009`), ownership-checked, linked to the image and returned on the upload. A `recipeId` field is not accepted yet. |
| Capture code recipes (blocking 2) | `GET /me/capture-context` lists the recipes. There is no admin GET or remove. `POST /admin/codes/{id}/recipes` **replaces** the set; it does not add. |
| No capture code | `404` with `{ error }`, matching the frontend's assumption. |
| Refresh tokens | None; sessions last 24 hours. |
| Checksum | Hex SHA-256. |
| Upload limits | 15 MiB, `image/jpeg`, `image/png`, `image/webp` only. The Capture app allows any image type up to 25 MB, so HEIC and files over 15 MiB are rejected. |
| `downloadUrl` lifetime | 10 minutes (`R2:PresignedReadMinutes`). Lists left open will show broken thumbnails after that. |
| Low-fire cones in search | Send negatives (-6 for 06, -5.5 for 05.5). Accepted. |
| Extra oxides in search | Send them. FeO, V2O5 and the other calculator oxides are dropped with a warning `oxide_outside_vector_schema:<oxide>`; nothing fails. |
| Problem-details `code` field | Present on every `/api/v2` error. The `/api/v1` endpoints still answer `{ error }`. |

## 4. Decision needed

Either the deployed Railway API is the system of record, and this repository's retrieval, UMF and lab-code
work should be ported into it; or this repository replaces it, and its core endpoints need to move to the
PRD's `/api/v2` contract the frontend already follows. The second matches the PRD (§10) and is the larger
change: auth with refresh and account status, paged lists, the capture-code contract with hashed codes,
numeric enums aligned with `UploadStatus` 0–10, and the DTO shapes above.
