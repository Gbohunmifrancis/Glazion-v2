# Lab code naming system

**Status:** Implemented
**Format:** `{Group}{Participant}-B{Base}-{Recipe}` → `A03-B2-009`

| Segment | Meaning | Rule |
|---------|---------|------|
| `A03` | Group A, participant 03 | One letter + two digits. Assigned once per account by an admin. Unique across the system. |
| `B2` | Participant 03's second registered base glaze | Integer from 1, no padding. Issued by the API in order. Never reused. |
| `009` | Ninth variation under that base | Always three digits (`001`…`999`). Issued by the API in order. Never reused, including for failed tests. |

The code identifies a record; it does not try to describe the recipe. The database holds the
complete formulation: the base-glaze register entry plus the variation's additions.

```
A03-B1   Original base glaze                 A03-B1-001  B1 + 0.1% cobalt carbonate
A03-B2   Original base + 2% rutile           A03-B2-009  B2 + 2% copper + 4% iron
A04-B1   Participant 04's own Base 1         (B numbers are per participant, so A03-B1 ≠ A04-B1)
```

## How each rule is enforced

| Rule | Enforcement |
|------|-------------|
| Never reuse a recipe number | Numbers are `max(existing) + 1` under a unique index on `(BaseGlazeId, RecipeNumber)`. Recipes are never deleted (only `IsActive = false` or an `OutcomeNote`), so the maximum never goes down. A race on the same number fails the unique index and retries with the next. |
| Never change an existing base formulation | `BaseGlazes` has no update endpoint for its formulation. A modified base is registered as a new base with `derivedFromBaseCode` and a required `changeNote` ("Original base + 2% rutile"). |
| Three-digit recipe numbers | `LabCode.Recipe()` formats `000`; parsing requires exactly three digits. |
| Maintain a base-glaze register | `GET /api/v2/admin/base-glazes?participantCode=A03` (and `GET /api/v2/me/base-glazes`) lists every base with its formulation, parent, change note, and variation count. |
| Record the complete recipe separately | `Recipes.RecipeJson` stores `{ baseCode, baseFormulation, additions, full }`; `AdditionsJson` keeps the delta alone. |
| Use the same code everywhere | The code appears on the recipe, the upload (`recipeCode` at capture), the image asset, the import record, vector metadata (`recipeCode`), and the download filename of signed image URLs (`A03-B2-009.jpg`). R2 object keys stay UUID-based by spec; the code is metadata, not the storage address. |
| Participant codes disambiguate bases | `BaseGlazes.Code` is `{ParticipantCode}-B{n}` with a unique index; `ParticipantCode` is snapshotted on the base so it cannot drift. A participant code cannot be changed once that participant has registered a base. |
| 999 variations per base | `RegisterVariationAsync` rejects the thousandth with `409 base_full` and tells the user to register a new base. |

## API

Admin (role Admin):

```text
POST  /api/v2/admin/users                       { ..., participantCode? }
PATCH /api/v2/admin/users/{userId}               { participantCode?, displayName? }   (status: PATCH …/{userId}/status)
POST  /api/v2/admin/base-glazes                  { participantCode | userId, name, description?, formulation: [{rawName, amount, unit}], derivedFromBaseCode?, changeNote? }
GET   /api/v2/admin/base-glazes?participantCode= register
GET   /api/v2/admin/base-glazes/{code}           one base with its variations
POST  /api/v2/admin/base-glazes/{code}/recipes   { name, description?, additions: [{rawName, amount, unit}] } → next code
GET   /api/v2/admin/recipes/by-code/{code}
PATCH /api/v2/admin/recipes/by-code/{code}       { outcomeNote?, isActive? }   (never the number, never the formulation)
```

Participant (own records only):

```text
GET   /api/v2/me/base-glazes
POST  /api/v2/me/base-glazes
GET   /api/v2/me/base-glazes/{code}
POST  /api/v2/me/base-glazes/{code}/recipes
GET   /api/v2/me/recipes/by-code/{code}
```

Where the code is consumed:

```text
POST /api/v2/uploads                       { ..., recipeCode? }   must be the user's own variation, or a recipe assigned to the capture code
POST /api/v2/admin/imports/{id}/records    rows may give recipeCode instead of recipeId
```

Units accepted in material rows: `%`, `g`, `kg`, `oz`, `lb` (matching the retrieval plan's `recipe_materials.unit`).

## Worked example

```
POST /admin/users               { username: "potter3", participantCode: "A03", ... }
POST /admin/base-glazes         { participantCode: "A03", name: "Original base", formulation: [...] }         → A03-B1
POST /admin/base-glazes/A03-B1/recipes { name: "0.1% cobalt", additions: [{ rawName: "Cobalt carbonate", amount: 0.1, unit: "%" }] } → A03-B1-001
POST /admin/base-glazes         { participantCode: "A03", name: "Base + rutile", formulation: [...], derivedFromBaseCode: "A03-B1", changeNote: "Original base + 2% rutile" } → A03-B2
POST /admin/base-glazes/A03-B2/recipes × 9                                                                       → A03-B2-001 … A03-B2-009
POST /uploads                   { captureCodeId, recipeCode: "A03-B2-009", fileName: "IMG_0042.jpg", ... }
```

The tile is labelled `A03-B2-009`; the photograph downloads as `A03-B2-009.jpg`; the search index
carries `recipeCode = "A03-B2-009"`; the recipe row holds the complete formulation.
