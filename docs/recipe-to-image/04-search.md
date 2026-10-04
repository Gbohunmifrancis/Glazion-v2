# Recipe-to-image search

**Status:** Implemented (slice 4 of the recipe-to-image retrieval engine)
**Sources:** PRD/TRD R2I-01…08, §5.6, §10 Retrieval, §11.3, §14; Retrieval plan §3.1–3.4, §10, §11.4–11.6, §16 Retrieval
**Builds on:** [03-indexing-jobs.md](03-indexing-jobs.md)

A recipe or UMF goes in; ranked, approved, real tile images come out with a score breakdown,
matched fields, firing metadata, and limitations. Nothing is ever fabricated: when no candidate
clears the confidence threshold the response says `no_reliable_match`.

---

## 1. Endpoints

New phase-two routes use the `/api/v2` prefix and RFC 7807 problem details, as PRD §10 requires.
The whole API is on `/api/v2` (the core endpoints moved in [`docs/frontend-alignment.md`](../frontend-alignment.md)).

```text
POST /api/v2/recipe-image/search             Idempotency-Key header honoured
GET  /api/v2/recipe-image/search/{searchId}  owner or admin; results re-authorised on read
POST /api/v2/recipe-image/feedback           { searchId, imageId, feedback: relevant | not_relevant, note? }
```

Behind the feature flag `Features:RecipeImageRetrieval` (plan Phase 4 step 7). It is **off** in
`appsettings.json` and on in Development. Admins can always search, so the corpus can be
evaluated before the flag is enabled for participants; everyone else gets
`403 feature_disabled`.

## 2. Query types

| `query.type` | Input | Behaviour |
|--------------|-------|-----------|
| `umf` | `umf` object, optional `calculationProfile`, `calculationVersion`, `oxideWeightPercent` | Validated against `oxide-vector-v1` (unknown oxide, negative or non-numeric value, zero flux → 400). `oxideWeightPercent` is stored in the run snapshot but not ranked. |
| `recipe` | `recipeId`, or a lab code in `recipeCode` (`A03-B2-009`) | Uses the recipe's newest calculation snapshot. Visible to admins, the owner, anyone a capture code assigns it to, and anyone for imported corpus recipes; otherwise `404 recipe_not_found`. No snapshot → `422 recipe_chemistry_unavailable`. |
| `raw_recipe` | `materials: [{rawName, amount, unit}]` | Calculated with the ported client calculator ([umf-calculator.md](../umf-calculator.md)). Every row must resolve to a material in the list, otherwise `422 materials_unresolved` lists each row's status and suggestions; rows are never dropped silently (R2I-02, UMF-02). Mixed units are rejected. |

A lab-coded variation becomes searchable by its code once `POST /api/v2/recipes/by-code/{code}/calculate`
has stored its snapshot; before that, searching by its code returns `recipe_chemistry_unavailable`.

`firing` takes `coneMin`, `coneMax`, `atmosphere`, `strict`. Negative cones are 0x cones (`-6` is cone 06).
`filters.tileVariantKeys` is a hard filter. `filters.surface`, `opacity` and `colourFamily` are soft
preferences. `topK` defaults to 12, maximum 50.

## 3. Pipeline (PRD §11.3, plan §11.4)

```
1  validate + canonicalise            → canonical UMF (fixed oxide order), firing, sorted filters, input hash
2  hard filters                       → approvalStatus = approved AND indexable = true
                                        [+ tileVariant IN …] [+ strict: cone ranges overlap, atmosphere =]
3  chemistry KNN   ┐ in parallel      → images-chemistry-oxide-vector-v1, topK = clamp(max(50, 8·topK), …, 400)
4  text KNN        ┘                  → images-text-{embeddingVersion}, same pool, query canonical text embedded
6  union candidate IDs
7  load authoritative PostgreSQL rows → approval and quality re-checked; pinned UMF snapshot; labels; recipe links
8  drop stale / inaccessible          → no live IndexRecords row for the namespace that matched = stale vector;
                                        hard filters re-applied to PostgreSQL values
   fill missing text scores           → candidates found only by chemistry KNN get their stored text vector fetched
9  hybrid rank                        → §4
10 top K, signed URLs, persist run    → display/thumbnail URLs signed per item, lab code as download filename
```

Image KNN (step 5) runs only for image queries, which this release does not accept.

If one modality's vector query fails, search continues on the other and adds
`chemistry_search_unavailable` or `text_search_unavailable` to `warnings`. If both fail the
response is `503 vector_index_unavailable`.

## 4. Ranker `hybrid-ranker-1.0.0`

```
finalScore = Σ wᵢ·sᵢ / Σ wᵢ   over available dimensions
             w = chemistry 0.55, firing 0.20, labelOrText 0.15, image 0.10   (Retrieval:Weights)
```

Unavailable dimensions are dropped and the rest renormalised (PRD §5.6). Weights, thresholds,
and every version are written into the run snapshot.

### 4.1 Chemistry similarity

Computed from the candidate's pinned UMF snapshot in PostgreSQL, not from the vector score.

```
chemistrySimilarity = 0.5 · cosine + 0.5 · 1 / (1 + d)
d = √( Σ wᵢ ((qᵢ − cᵢ) / sᵢ)² / Σ wᵢ )   over oxides reported by either side
```

| Oxides | Scale `s` | Importance `w` |
|--------|-----------|----------------|
| SiO2 | 0.50 | 1.5 |
| Al2O3 | 0.10 | 1.5 |
| B2O3 | 0.10 | 1.2 |
| Fluxes (Li2O … PbO) | 0.10 | 1.0 |
| TiO2, ZrO2, SnO2 | 0.05 | 1.0 |
| Fe2O3, Cr2O3, CuO, CoO, MnO, NiO | 0.02 | 1.0 |
| P2O5 | 0.02 | 0.5 |

Cosine alone is dominated by silica's magnitude, so a recipe with double the silica still scores
cosine ≈ 0.99. The bounded weighted distance catches that. Both appear in the breakdown as
`chemistryCosine` and `chemistryDistance` so rank changes are diagnosable (plan §11.5).
`chemistryCoverage` is the share of the query's oxides the tile reports. An unreported oxide is
not treated as zero.

### 4.2 Firing compatibility

The plan's table, with extensions for cases it does not list. Cone ranges within
`Retrieval:ConeTolerance` (default 1 cone) of each other count as "within range".

| Cone | Atmosphere | Score | Source |
|------|------------|-------|--------|
| exact | exact | 1.00 | plan |
| within range | exact | 0.85 | plan |
| exact or within range | unrecorded | 0.60 | plan |
| out of range | any | 0.30 | plan |
| any | conflicting | 0.30 | plan |
| unrecorded | exact | 0.60 | extension, mirrors the row above |
| unrecorded | unrecorded | 0.50 | extension |
| query gives cone only | — | 1.00 / 0.85 / 0.50 / 0.30 for exact / range / unrecorded / out of range | extension |
| query gives atmosphere only | — | 1.00 / 0.60 / 0.30 for exact / unrecorded / conflict | extension |
| query gives no firing | — | dimension unavailable, renormalised | extension |

The plan's 0.00 "explicitly incompatible hard filter" never reaches the ranker, because strict
filters remove those candidates first.

### 4.3 Label or text similarity

Text-embedding cosine between the query's canonical text and the tile's. When the request names
soft label preferences, it is blended 50/50 with the share of requested label types the tile matches.

### 4.4 Confidence and threshold

| Band | Score |
|------|-------|
| high | ≥ 0.80 |
| medium | ≥ 0.60 |
| low | ≥ 0.45 (`MinimumConfidence`) |

The band drops one level for each missing modality the query did offer: no chemistry on the
tile, chemistry coverage under 75 %, or no text similarity. Image similarity is never offered
by a query in this release, so its absence carries no penalty. This matches the plan's sample
response, which shows `imageSimilarity: null` with `confidenceBand: "high"`.

Candidates below `MinimumConfidence` are not returned. An empty list carries
`warnings: ["no_reliable_match"]` (R2I-07).

Ties break deterministically on: a curator-verified recipe link, then quality `Passed` over
`NeedsReview`, then chemistry coverage, then image ID. These are the plan's soft preferences
(§11.6), used for ordering rather than folded into the score so the score stays transparent.

### 4.5 Matched fields and limitations

`matchedFields` can contain `cone`, `atmosphere`, `tileVariant`, `fluxBalance` (flux sub-vector
cosine ≥ 0.95), `silica` (|ΔSiO2| ≤ 0.25), `alumina` (≤ 0.05), `boron` (≤ 0.05),
`silicaAluminaRatio` (within 10 %), and any matched soft label.

`limitations` states what the evidence cannot support. Examples: supplied rather than calculated
UMF, chemistry compared across calculation profiles (UMF-05), unreported query oxides,
unrecorded cone or atmosphere, an unverified recipe link, approval with quality notes, and
"Exact firing schedule was not recorded." (no schedule is captured anywhere yet).

### 4.6 Recipe metadata visibility

`includeRecipeMetadata: true` returns `source.recipeId` and `source.recipeCode` with
`metadataVisibility: "recipe"` only when the requester is an admin, owns the recipe, or the
recipe is an imported corpus recipe. Otherwise the source is `image_only`. PRD §17 lists this
visibility as an open decision; this is the conservative default.

## 5. Persistence

`SearchRuns` stores the requester, query type, input hash, optional idempotency key, the full
query snapshot (canonical UMF, canonical text, every version, weights, thresholds, pool size,
and match diagnostics), filters, counts, ranker version, latency, the ranked items without URLs,
and warnings. `GET /search/{id}` re-signs URLs and withholds items whose image is no longer
approved, adding `results_changed_since_search`. Ranks stay as they were at query time
(PRD §3.3: historical results retain their versions).

Idempotency: the same key with the same input returns the stored run. The same key with a
different input returns `422 idempotency_key_reused`.

`SearchFeedback` stores one judgement per user, search, and image; resubmitting updates it.
Feedback is only accepted for images the search returned and only from the search's owner.
It is evaluation data and never changes weights or labels (R2I-08).

## 6. Local development

The in-memory vector index lives in the API process and starts empty, while `IndexRecords`
persist. On startup with that provider the API re-queues index sync for every approved image,
so local search matches the manifest. Pinecone never needs this.

## 7. Verified

Unit tests cover the firing table, chemistry comparison, renormalisation, bands, hard filters,
stale and rejected vector exclusion, `no_reliable_match`, idempotency, re-authorisation on read,
feedback rules, recipe queries, and validation. End to end against PostgreSQL 16 and an S3
emulator: a UMF identical to an indexed tile ranks it first at 0.988 "high"; a reduction cone-10
tile ranks low with explicit limitations; strict oxidation firing excludes it and strict
reduction finds it; raw recipes and code-only recipes return typed 422s; the feature flag returns
403 to participants and 200 to admins.

## 8. Not in this slice

- Image queries and image KNN (needs a true image encoder; PRD §11.2 forbids calling a vision
  description an image embedding).
- Offline benchmark (Recall@5, MRR) and admin search metrics. Feedback rows are the input for both.
- The chat tool `search_recipe_images`, which should call this service.
