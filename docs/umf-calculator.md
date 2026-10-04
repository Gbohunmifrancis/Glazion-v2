# UMF calculator (backend port)

**Status:** Implemented. Parity with the client is pending the data sync (see §5).
**Source:** "Glazion UMF Calculator: How It Works" (2026-10-04), describing `Realdiamond/glazion` `packages/chemistry`.
**Spec:** PRD §5.5 (RECIPE-04, UMF-01…05), §10 Recipes/UMF.

The calculator now lives in the backend, so the apps, search, and indexing share one implementation.
It is a **line-for-line port of today's agreed client behaviour**, including the known issues, so
results match the browser to 10 decimal places during the switch. Fixes come afterwards as
separate, versioned changes (§6).

---

## 1. What was ported

| Client | Backend |
|--------|---------|
| `calculateRecipe(rows, materials, cone)` in `recipe.ts` | `GlazeChemistry.CalculateRecipe` |
| `computeChemistry` in `chemistry.ts` | `GlazeChemistry.ComputeChemistry` |
| `DEFAULT_FLUX_SET` | `GlazeChemistry.FluxSet`: K2O, Na2O, Li2O, CaO, MgO, BaO, SrO, ZnO |
| `estimateCTE` coefficients | `GlazeChemistry.CteCoefficients` (15 oxides, applied to UMF values) |
| `UMF_GROUPS` | `GlazeChemistry.UmfGroups` |
| `limitsForCone`, `suggestOptimisations` | `LimitsForCone`, `SuggestOptimisations` |
| `clayBodyNote` | `CteBand` returns `low` / `medium` / `high` (below 60, below 70, otherwise). The sentence stays in the apps, because its wording has crazing and shivering reversed and needs the client's decision. |
| `oxides.ts`, `materials.json`, `glaze-limits.json` | Read verbatim from `src/Glazion.Api/ChemistryData/` |

Rules carried over exactly:

- Material ids are the name trimmed, lower-cased, with every run of other characters turned into `-`. Empty names are dropped.
- Rows: skip a row with no material or an empty amount; find the material by name ignoring case and surrounding spaces, first match in list order; read the amount with JavaScript `parseFloat` semantics (`"12g"` is 12); skip non-finite amounts. Negative amounts are not rejected.
- The arithmetic looks the material up by id, and the later of two entries with the same id wins.
- Scale to 100; per line and oxide, `grams = p × % / 100` and `moles += grams / MW`; LOI is not used.
- Unknown oxide symbols are skipped with `Unknown oxide {symbol} in material {name}`. An analysis summing over 100 + 1e-6 raises `Material {name} oxide sum > 100%` and is still used. Zero flux leaves the UMF empty and raises `UMF undefined: flux sum is zero. Add flux oxides.` Warnings keep order and repeats.
- `ZERO` is 1e-12. Maps keep first-appearance order and include oxides listed at 0 %. Missing ratios are left out of the JSON. Field names are the client's (`moles`, `molePct`, `analysisPct`, `umf`, `fluxSum`, `ratios.si_al`, `ratios.alkali_over_alkaline`, `ratios.b2o3_pct`, `cte`, `warnings`).
- The result is `null` when the list is empty, no row survives, or the amounts add up to zero or less.

The document's Leach 4321 worked example is a unit test using the analyses it lists, and it reproduces
every published figure: fluxSum 0.26389, SiO2 3.923, Al2O3 0.402, CaO 0.758, Si:Al 9.756, alkali over
alkaline earth 0.306, B2O3 0 %, CTE 20.10, and 89.57 g of oxides.

### Points the document leaves open

These were implemented with the most literal reading. The 40 fixtures will confirm or correct them
on the first sync.

| Point | Implemented as |
|-------|----------------|
| Slug of a name with leading or trailing punctuation | Not trimmed of `-` (`"(Old) Clay"` → `-old-clay`) |
| Order of the two per-line warnings | Oxide-sum warning first, then unknown-oxide warnings in analysis order |
| What the oxide sum includes | Every value in the analysis, known and unknown symbols |
| Non-numeric analysis values | JavaScript `Number()` coercion (`null` → 0) |
| Candidate list for suggestions | Every material in list order, duplicates included; ties keep list order |

## 2. Versions

Every result names the data and code that produced it (UMF-03).

| Field | Value |
|-------|-------|
| `calculationProfile` | `glazion-umf-v1` (the 8-oxide flux set above) |
| `calculationVersion` | `glazion-chemistry-1.0.0` |
| `oxidesVersion`, `materialsVersion`, `limitsVersion` | `oxides-sha256:…`, `materials-sha256:…`, `limits-sha256:…`, the first 12 hex of each file's SHA-256 |

## 3. Endpoints

```text
POST /api/v2/umf/calculate                 { rows: [{ material, amount }], cone? }   stateless, nothing stored
GET  /api/v2/umf/limits?cone=6             target ranges ("06" or -6 both mean cone 06)
GET  /api/v2/materials?q=&limit=&offset=   the materials list with analyses
POST /api/v2/recipes/{recipeId}/calculate  calculate a stored recipe and keep the snapshot
POST /api/v2/recipes/by-code/{code}/calculate   same, by lab code (A03-B2-009)
```

`POST /umf/calculate` returns `versions`, `cone`, `result` (`{ chem, lines }` or `null`, exactly as
`calculateRecipe`), `skippedRows`, `limits`, `suggestions`, `displayGroups`, and `cteBand`.
`skippedRows` (index, material, reason) is additive: the client skips the same rows silently, and
this makes the skips visible without changing the numbers.

### Storing chemistry is stricter than calculating it

A stored snapshot feeds indexing and search, so `POST /recipes/{id}/calculate` refuses anything the
interactive calculator would quietly skip (UMF-02, R2I-02):

- every row must name a material in the list and carry a finite amount, otherwise `422 materials_unresolved` with each row's status and up to five name suggestions;
- rows in different units are `422 mixed_units`, because the calculator reads amounts as plain numbers;
- zero flux is `422 zero_flux`, and a recipe without rows is `422 recipe_has_no_materials`.

Rows come from the recipe's `RecipeJson`: `full` for lab-coded variations (base plus additions, so
colourants are scaled with the rest, as the apps do), otherwise `materials` or `rows`. Only an admin
or the recipe's owner can calculate it.

The snapshot is immutable and idempotent on an input hash over the versions and the scaled lines.
It stores `moles`, `analysisPct`, `umf`, `fluxSum`, the ratios with CTE and band, display groups with
`molePct`, warnings, and the rows and lines it came from. Images linked to the recipe that were
waiting for chemistry, or pinned to an older snapshot of it, are re-pinned and re-indexed. That is
what makes a lab-coded variation such as `A03-B2-009` searchable by its code.

## 4. Search integration

- `query.type: "raw_recipe"` now runs this calculator. The same strict resolution applies: an unknown material is a `422 materials_unresolved` listing every row, never a dropped row.
- The UMF the apps produce can contain oxides the search vector (`oxide-vector-v1`, 22 oxides) has no slot for, such as FeO, V2O5, CeO2 or MoO3. Those are now dropped with a warning `oxide_outside_vector_schema:FeO` instead of failing with `400 unknown_oxide`. A symbol neither side knows is still an error. A wider vector schema is the proper fix; it means a new `oxide-vector-v2` namespace and a re-index.
- `oxideWeightPercent` in the search request is the client's `analysisPct`, as the document states.

## 5. Parity check and data sync

The data files are the client's and are not in this repository yet. Until they are, the calculator
endpoints and raw-recipe search answer `503 chemistry_data_unavailable`.

```bash
node tools/sync-chemistry-data.mjs ../glazion    # path to a Realdiamond/glazion checkout
dotnet test                                      # the parity test now runs instead of being skipped
```

The script copies `materials.json`, `glaze-limits.json`, and `test/fixtures.json`, and generates
`oxides.json` by importing `oxides.ts` with `tsx`. It refuses to write a table that does not have
31 oxides with SiO2 = 60.0843, and it records the source commit in `ChemistryData/SOURCE.txt`.

`ClientFixtureParityTests` then performs the same checks as `test/chemistry.test.ts`: identical oxide
sets in every map and values to 1e-10, `fluxSum` and `cte` to 1e-10, identical warning lists, ratio
presence and values, 2,830 materials, and 40 fixtures. Any mismatch is listed by fixture and field.

## 6. Known issues, unchanged on purpose

Today's behaviour is ported as is, per the document. Each fix needs the decision shown and a new
`calculationVersion`, which forces new snapshots and a re-index of affected images.

| Issue | Decision |
|-------|----------|
| PbO is not in the flux set (lead glazes get no UMF) | Client |
| FeO, MnO, CoO, NiO, CuO are not in the flux set but display in RO | Client |
| CTE coefficients are applied to UMF on the wrong scale (Leach 4321 shows 20.1, not about 64) | Client |
| Clay body note has crazing and shivering reversed | Client |
| Duplicate names: lookup by first name, arithmetic by last id | Data |
| Skipped symbols: KNaO, ZrO, MnO2, F | Data |
| About 15 analyses on a fired basis, overstated without the LOI step | Data |
| Chrome Oxide 131.58 % Cr2O3, Ceramic Rutile 21 % K2O, 845 materials without analysis | Data |

Data fixes must keep material names, so saved recipes and lab-coded rows still resolve.
