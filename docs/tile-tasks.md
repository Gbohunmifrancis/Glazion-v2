# Tile tasks

An admin gives a participant recipes to make, one tile per clay body, usually with a due date. The participant says
when a tile is made and photographs it. The photo goes through the usual review, and the approved photo is what
reaches the tile library. A task whose participant does not come in can be moved to someone else.

## Stages

| Stage | Meaning | Comes from |
|---|---|---|
| `Assigned` | To make | Created, or reassigned |
| `Done` | Made, waiting for its photo; also when a photo was rejected or failed the quality checks (`retakeReason` says why) | The participant's "done", or their first photo of it |
| `InReview` | Photo sent, waiting for an admin | The latest photo is `Uploaded`, `Validating` or `NeedsReview` |
| `Approved` | Photo approved | The latest photo is `Approved`, `Indexing` or `Indexed` |
| `Cancelled` | Withdrawn by an admin | Cancel |

Only "done" and "cancelled" are stored on the task. `InReview` and `Approved` are read from the latest photo sent for
the current assignment (`Uploads.TileTaskId`), so a task always agrees with the review queue: rejecting a photo puts
its task back to `Done` without anything else to update.

`overdue` is true when `dueOn` has passed and the task is still `Assigned` or `Done`.

## Rules

- One task per recipe and clay body (`porcelain`, `stoneware`, `red_body`). A recipe has at most one live (not
  cancelled) task per clay body; the database enforces it. Assigning a tile that already has one skips it and says who
  has it, so sending the same assignment twice creates nothing new.
- Only active participants take tasks, not admins or pending accounts. A due date cannot already be past.
- Reassigning and cancelling are allowed while the task is `Assigned` or `Done`, not once a photo is in review or
  approved. Reassigning starts the new participant from `Assigned` (their own "done", their own photos). The recipe's
  code does not change: `A03-B2-009` stays A03's variation whoever makes the tile.
- A cancelled tile can be assigned again.
- Every change is in the task's history: assigned, reassigned (from, to, reason), marked done, done undone, updated,
  cancelled.
- Write requests take an optional `version` (from the task). A stale one is refused with 409 `task_changed`.

## Photos

`POST /api/v2/uploads` takes an optional `taskId`. The photo then gets the task's recipe and clay body (they may be left
out). Refused: a task that was cancelled or does not exist (400 `task_not_found`), a recipe or clay body that differs
from the task's (400 `task_recipe_mismatch`, `task_clay_body_mismatch`), or one whose photo is in review or approved
(409 `task_in_review`, `task_approved`).

Who may photograph a task's tile:

- Its maker (the participant it is assigned to), any time. A photo of a tile not yet marked done marks it done.
- Anyone else, participant or admin, once its maker has marked it done (409 `task_not_done` before that). This is
  capture by code: snap the tile, type the code written on it, pick which of its tiles (clay body) it is.

A photo sent with `taskId` needs no capture code (`captureCodeId` may be left out). The photo still goes through the
usual review: it reaches the dataset and the library only once an admin approves it. The upload records who took it
(`owner`); the task says who made it (`madeByUsername` in the admin review queue and the image trace).

A photo sent without `taskId`, for a recipe and clay body the caller has an open task for, is linked to that task. So
photos taken the old way (picking the recipe) still move the task along. A live task also lets its participant
photograph the recipe, as a capture-code assignment does. Uploading without a task needs an active capture code;
`participantCanUpload` in assign and reassign responses is false when the participant has none.

### The back of the tile

An upload may carry the back of the tile, with its code written on it: `back: { fileName?, contentType, sizeBytes }` on
create. Presign then returns `back: { method, url, objectKey, expiresAt, headers }`, a second PUT next to the front
(`.../uploads/{id}/back.jpg`), and complete checks it arrived (409 `back_not_found`, 400 `size_mismatch`). The back is
kept with the photo and shown beside it (`backUrl` on the upload, the admin review queue, the recipe library's photos
and the image trace). Only the front is checked for quality, made into derivatives and indexed for search.

### Looking up a code

`GET /api/v2/capture/tiles/{code}` (any active account) → `{ recipeId, code, name, baseCode, baseName, cone, atmosphere,
tiles }`, 404 `recipe_code_not_found` for an unknown code. `tiles` has one entry per live task of the recipe:
`{ taskId, clayBody, stage, status, madeByUsername, mine, doneAt, retakeReason }`. `status` is `ready` (marked done, or
the caller's own tile to make: photograph it now), `not_done`, `in_review` or `approved`. Send the photo with the
chosen tile's `taskId`.

## Endpoints

Admin (`Admin` role):

| Call | Endpoint |
|---|---|
| list | `GET /api/v2/admin/tasks?stage=&overdue=&userId=&recipeId=&clayBody=&q=&cursor=&pageSize=` → `PagedResult<TileTask>`, soonest due first; all but cancelled when `stage` is omitted; `q` matches recipe code or name and username |
| counts | `GET /api/v2/admin/tasks/summary?userId=&recipeId=&clayBody=&q=` → `{ assigned, done, inReview, approved, cancelled, overdue }` |
| one | `GET /api/v2/admin/tasks/{id}` → `TileTask` with `history` |
| assign | `POST /api/v2/admin/tasks` `{ recipeIds, clayBodies?, assignedUserId, dueOn?, note? }` → `{ created, skipped, participantCanUpload }`; all three clay bodies when `clayBodies` is omitted; up to 200 recipes |
| change | `PATCH /api/v2/admin/tasks/{id}` `{ dueOn?, clearDueOn?, note?, version? }` (a blank note removes it) |
| reassign | `POST /api/v2/admin/tasks/{id}/reassign` `{ assignedUserId, dueOn?, reason?, version? }` |
| reassign many | `POST /api/v2/admin/tasks/reassign` `{ taskIds, assignedUserId, dueOn?, reason? }` → `{ reassigned, skipped: [{ taskId, reason }], participantCanUpload }` (reasons: `not_found`, `cancelled`, `in_review`, `approved`, `same_participant`) |
| cancel | `POST /api/v2/admin/tasks/{id}/cancel` `{ reason?, version? }` |
| register and assign | `POST /api/v2/admin/base-glazes/with-variations` `{ base? \| baseCode?, variations?, assign?: { assignedUserId, clayBodies?, dueOn?, note? } }` → `{ base, variations, assigned }`: registers a new base (same fields as `POST /base-glazes`) or uses an existing one, numbers its variations, and assigns them, all in one transaction (if any part is refused nothing is saved) |
| recipes page | `GET /api/v2/admin/recipes?search=&baseCode=&assignedUserId=&assigned=&taskStage=&overdue=` → each recipe with `baseName` and `tasks` (its live tasks). `search` also matches the base glaze's name; `assigned=false` lists recipes nobody has yet |

Participant (their own tasks only; cancelled ones never show):

| Call | Endpoint |
|---|---|
| list | `GET /api/v2/me/tasks?stage=` → to make and waiting for a photo first (soonest due first), then in review, then approved; a plain array unless `cursor`/`pageSize`. Each task carries `recipe`: `{ description, baseCode, baseName, base, additions, materials, cone, atmosphere }`, rows with their `kind` (`colorant` for a metallic oxide, `stain`, `clay`, …), so the app can show the recipe and swipe through them |
| one | `GET /api/v2/me/tasks/{id}` (with `recipe`) |
| done | `POST /api/v2/me/tasks/{id}/done` (saying it twice changes nothing) |
| undo done | `DELETE /api/v2/me/tasks/{id}/done` (409 `task_photo_sent` once a photo was sent) |

Dates are `YYYY-MM-DD`. "Overdue" uses the UTC date.
