# Meeting 2026-10-10: recipes, base glazes and variations

**Date:** Saturday 10 October 2026, 20:01 WAT (1 h 25 min, recorded)
**Present:** Toluwalope Toludare, Francis Gbohunmi, RealDiamond Digital (frontend)
**Source:** the Google Meet recording and its Gemini transcript. Transcript wording was garbled in places, so
where it was unclear this write-up follows the screen demonstrations.
**Status of the backend work:** done on 2026-10-13 (branch `feature/meeting-2026-10-10`). See "What was built" at the end.

## 1. Why the meeting happened

Francis demonstrated the admin dashboard (overview, recipes, capture codes, users). Toluwalope steered it
back to the start of the workflow: **how an admin creates a recipe and the variations made from it**. That
logic had not been settled, and the admin portal could not yet create variations.

## 2. The dataset: three clay bodies

- Each glaze is tested on **three clay bodies**: porcelain, stoneware and red body. The same glaze looks
  different on each, and anyone using the data will ask how a glaze behaves on a different body.
- Target: **10,000 images per clay body, 30,000 in total**. What exists today is about 11,000 images on
  one clay body.
- Clay body therefore has to be recorded with every photograph from now on.

## 3. Base glazes and variations

Toluwalope's model, in their own terms:

**A base glaze is the constant.** It is the main mixture, for example the "B" recipe, and it does not change.

**A variation is the base plus something added.** Usually that is an oxide or stain at a percentage. Example:
participant P1 has 316 variations of one base, adding Shell Pink 6000 stain at 2%, 5%, 7.5%, 10% and so on.
Each one has its own code, and each one's photo is linked to its exact recipe.

**A variation that someone builds on becomes a new base glaze.** Toluwalope's screen-share example:

```
Base glaze + zircon silicate 0%, 3%, 6%, 9%          (variations of the base)
"3% zircon" is liked → it becomes a new base glaze    (base + 3% zircon is now the constant)
New base + iron oxide 1%, 2%, 3% … 10%               (variations of the new base)
New base + cobalt oxide 0.2% …                        (more variations of it)
6% zircon and 9% zircon can each become bases too, and each one gets
roughly eight oxide lines (iron, cobalt, copper, chrome, nickel, tin, manganese, titanium …)
```

So the bases form a **family tree** ("grandparent, parent, child"). It always traces back to the original
base. Adding titanium oxide to "B" gave "BETA", which is a new base derived from B.

**Small changes matter.** Cobalt at 0.1% versus 1% gives very different colours. Every step is its own
variation, with its own photo, linked to its own numbers.

## 4. Naming (codes)

- Earlier AI-generated codes were too long. Toluwalope does not want chains like `P1-B2-V3-D4`. Keep codes
  short: **at most three parts**.
- The rule agreed in substance: **when a variation becomes a base, it gets a new base number** instead of a
  longer code. Variations under a base are numbered **1 to 999** (Toluwalope mentioned 1–500 and 1–999).
- Ten or so base glazes are in use, so the code must say whose base and which base it is.

The system's codes follow this: `{Group}{Participant}-B{Base}-{Variation}`.

```
P01-B1       P01's first base ("B")
P01-B1-002   its 2nd variation (B + 5% Shell Pink)
P01-B2       a new base: B1-002 promoted (B + 5% Shell Pink is now constant)
P01-B2-001   first variation of that (… + 1% iron oxide)
```

The family tree lives in the register, not in the code. Each base records its parent base and the variation
it came from.

## 5. The glaze's "DNA"

Toluwalope showed the reaction-analysis (UMF) table. The **oxide numbers** of a glaze are its DNA:

- The same chemistry can come from different raw materials. Calcium can come from whiting or wollastonite.
  Feldspar can be nepheline syenite or another feldspar. Boron can come from Ferro frits 3134, 3139, 3132,
  3249 or from borate.
- To a layperson those look like different recipes, but the oxide numbers stay the same.
- Every photograph is linked to those numbers. With thousands of images tied to them, the system can predict
  what a new recipe with similar numbers will look like.

This is why each recipe's chemistry is calculated from its materials and stored with the images.

## 6. The admin workflow agreed

1. **Register a base glaze** for a participant: name, a note explaining it, and its materials. Example: "BETA,
   an upgrade on the B recipe with titanium oxide as an opacifier, plus iron oxide and cobalt oxide."
2. **Pick materials from a dropdown** connected to the materials database (with each material's oxide
   analysis), not typed as JSON. Toluwalope typed "Nepheline Syenite 30%" by hand during the meeting, and
   that is the slowness the dropdown removes.
3. **Add variations** from either the Recipes tab or the Base Glazes tab. The Recipes tab is for registering,
   the Base Glazes tab for viewing, and both can add variations. Several can be made at once (for example
   2, 5, 7.5 and 10%).
4. **Assign** variations to a tester. The code is generated automatically, and the tester sees only their
   assigned recipes in the capture app.
5. **Make a variation a new base** when testing continues from it.
6. **Correct materials from the admin**, not the backend. RealDiamond noticed duplicate materials.

## 7. Action items

| Owner | Item | Status |
|-------|------|--------|
| RealDiamond Digital | Material dropdown in recipe creation | API ready (`GET /api/v2/materials`); frontend to build |
| RealDiamond Digital | Add/tweak variations in Recipes and Base Glazes tabs | API ready (single and batch); frontend to build |
| RealDiamond Digital | Short nomenclature | Done in the API (codes above) |
| RealDiamond Digital | Variation tweaking | API ready (promote variation → new base); frontend to build |
| Toluwalope Toludare | Simple explanatory document on the recipe/variation logic | Open. Sections 3–5 here are a starting point to correct. |
| Toluwalope Toludare | Fix the recipe variation data issue seen in the session | Open |
| Francis Gbohunmi | Transcribe the meeting into a requirements document | This document |

## 8. Questions to confirm with Toluwalope

1. **Which clay body are the ~11,000 existing photos on?** Once confirmed, they can all be tagged in one step.
2. **Should clay body be compulsory** in the capture app from now on? (The API accepts it but does not yet
   require it.)
3. **Six materials have two conflicting analyses** in the materials list: Ceraflux, CP-7 Ball Clay, Hommel
   Frit 71, Lepidolite, No. 1 Ball Clay and Ochre. The system uses the second one today. Which analysis is
   right for each?
4. **Codes:** is `P01-B2-001` acceptable, or is a different prefix wanted (Toluwalope mentioned "PB P01")?
5. **Variation limit:** 999 per base is the current cap. Is that right, or 500?

**Answers (Toluwalope, 14 October 2026)**

| # | Answer | Done |
|---|--------|------|
| 1 | Porcelain. The ~11,000 are the photos he sent (the STAIN SPECTRUM / NO STAIN sets), not the Glazy images captured earlier, which will not be used at all. | `POST /admin/images/clay-body` now selects by participant and has a dry run; `GET /admin/images/sources` lists where images came from. `scripts/admin/tag_clay_body.py` walks through it. |
| 2 | Clay body is compulsory in the capture app. | `Ingestion__RequireClayBodyAtCapture=true` refuses uploads without it. Off until the Capture app sends the field, so uploads keep working meanwhile. |
| 3 | He will verify the materials himself. | Sent as a workbook: the common list, the six conflicting duplicates and the known issues, with columns for his answers. |
| 4 | `P01-B2-001` is fine. | No change. |
| 5 | 999 is right. | No change. |

## 9. What was built (2026-10-13)

| Need | Built |
|------|-------|
| Clay body | Recorded at capture (`clayBody`: porcelain / stoneware / red_body), in bulk imports, and on every image; set in one call for images already loaded; a search filter. |
| Variation → new base | One call promotes a variation; the new base holds base + additions as its constant and records its parent and source. Each variation can be promoted once. |
| Many variations at once | Up to 100 in one call, numbered in order, all or none, optionally assigned to a tester immediately. |
| Material dropdown | The material list shows each material once and says whether an admin changed it. |
| Edit materials from the admin | Admins can correct or add materials and see the duplicate list; corrections apply to the calculator straight away and are recorded with every calculation. |

Developer details: [`lab-code-naming.md`](../lab-code-naming.md), [`materials-admin.md`](../materials-admin.md),
[`frontend-alignment.md`](../frontend-alignment.md) §4.
