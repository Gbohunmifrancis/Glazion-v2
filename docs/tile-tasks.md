# Tile tasks

An admin gives a participant recipes to make, one tile per clay body, usually with a due date. The participant sees
each recipe as they mix it (the base, what the variation adds, its colorants), says when each tile is made, and submits
the finished set. An admin approves the set, or returns it with a reason. Once fired, an approved tile is photographed;
the photo goes through the usual review, and the approved photo is what reaches the tile library. A task whose
participant does not come in can be moved to someone else (meeting 2026-10-28).

## Stages

| Stage | Meaning | Comes from |
|---|---|---|
| `Assigned` | To make | Created, or reassigned |
| `Done` | Made, not yet submitted; also when a submission was returned (`returnNote` says why) | The participant's "done", or a return |
| `Submitted` | Sent for approval with the rest of its set (`submissionId`) | The participant's submit |
| `AwaitingCapture` | Approved: photograph it once fired; also when a photo was rejected or failed the quality checks (`retakeReason` says why) | An admin's approval |
| `InReview` | Photo sent, waiting for an admin | The latest photo is `Uploaded`, `Validating` or `NeedsReview` |
| `Approved` | Photo approved | The latest photo is `Approved`, `Indexing` or `Indexed` |
| `Cancelled` | Withdrawn by an admin | Cancel |

"Done", "submitted", "approved for its photo" and "cancelled" are stored on the task. `InReview` and `Approved` are
read from the latest photo sent for the current assignment (`Uploads.TileTaskId`), so a task always agrees with the
review queue: rejecting a photo puts its task back to `AwaitingCapture` without anything else to update.

`overdue` is true when `dueOn` has passed and the task is still `Assigned` or `Done` (not yet submitted).

## Rules

- One task per recipe and clay body (`porcelain`, `stoneware`, `red_body`). A recipe has at most one live (not
  cancelled) task per clay body; the database enforces it. Assigning a tile that already has one skips it and says who
  has it, so sending the same assignment twice creates nothing new.
- Only active participants take tasks, not admins or pending accounts. A due date cannot already be past.
- Reassigning is allowed while the task is `Assigned` or `Done` (to make, or made and not submitted). Cancelling is
  allowed until a photo is in review or approved. Reassigning starts the new participant from `Assigned` (their own
  "done", their own photos). The recipe's code does not change: `A03-B2-009` stays A03's variation whoever makes the tile.
- "Done" can be taken back until the tile is submitted. A submitted tile waits for an admin: approve (it then waits for
  its photo) or return with a reason (it goes back to `Done`, the participant sees the reason, and submits again as a
  new set). An approval can be undone by returning the tile, until a photo of it is sent.
- A cancelled tile can be assigned again.
- Every change is in the task's history: assigned, reassigned (from, to, reason), marked done, done undone, updated,
  cancelled.
- Write requests take an optional `version` (from the task). A stale one is refused with 409 `task_changed`.

## Photos

`POST /api/v2/uploads` takes an optional `taskId`. The photo then gets the task's recipe and clay body (they may be left
out). Only a tile approved for its photo (`AwaitingCapture`) can be photographed: before that the photo is refused with
409 `task_not_submitted` (still to make or not submitted) or `task_not_approved` (submitted, not approved yet). Also
refused: a task that is not the caller's or was cancelled (400 `task_not_found`), a recipe or clay body that differs
from the task's (400 `task_recipe_mismatch`, `task_clay_body_mismatch`), or one whose photo is in review or approved
(409 `task_in_review`, `task_approved`).

A photo sent without `taskId`, for a recipe and clay body the caller has a live task for, follows the same rule and is
linked to that task. So photos taken the old way (picking the recipe) still move the task along. A live task also lets its participant
photograph the recipe, as a capture-code assignment does. Uploading still needs an active capture code;
`participantCanUpload` in assign and reassign responses is false when the participant has none.

## Endpoints

Admin (`Admin` role):

| Call | Endpoint |
|---|---|
| list | `GET /api/v2/admin/tasks?stage=&overdue=&userId=&recipeId=&clayBody=&q=&cursor=&pageSize=` → `PagedResult<TileTask>`, soonest due first; all but cancelled when `stage` is omitted; `q` matches recipe code or name and username |
| counts | `GET /api/v2/admin/tasks/summary?userId=&recipeId=&clayBody=&q=` → `{ assigned, done, submitted, awaitingCapture, inReview, approved, cancelled, overdue }` |
| approve | `POST /api/v2/admin/tasks/approve` `{ taskIds }` → `{ updated, skipped: [{ taskId, reason }] }`: submitted tiles wait for their photo. `stage=Submitted` lists what is waiting; `submissionId` groups each set |
| return | `POST /api/v2/admin/tasks/return` `{ taskIds, reason }` → `{ updated, skipped }`: back to `Done` with the reason (required); also undoes an approval while no photo was sent |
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
| list | `GET /api/v2/me/tasks?stage=` → to make, made and returned first (soonest due first), then waiting for a photo, then submitted, then in review, then approved; a plain array unless `cursor`/`pageSize`. Each task carries `recipe`: `{ description, baseCode, baseName, base, additions, materials }`, rows with their `kind` (`colorant` for a metallic oxide, `stain`, `clay`, …), so the app can show the recipe and swipe through them |
| one | `GET /api/v2/me/tasks/{id}` (with `recipe`) |
| done | `POST /api/v2/me/tasks/{id}/done` (saying it twice changes nothing) |
| undo done | `DELETE /api/v2/me/tasks/{id}/done` (409 `task_submitted` once submitted, `task_photo_sent` once a photo was sent) |
| submit | `POST /api/v2/me/tasks/submit` `{ taskIds? }` → `{ submissionId, submitted, skipped: [{ taskId, reason }] }`: the listed made tiles, or every made tile not yet submitted, as one set (409 `nothing_to_submit` when none is made). Skipped reasons: `not_found`, `not_done`, `submitted`, `awaiting_capture`, `in_review`, `approved` |

Dates are `YYYY-MM-DD`. "Overdue" uses the UTC date.
