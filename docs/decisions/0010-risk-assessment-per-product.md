# 10. Risk assessment per product, suggested from the hazard statements

- **Status:** Accepted (reviewed by the owner, #66; details below refined in #67)
- **Date:** 2026-12-19

## Context

A Swedish employer must not only list the chemical products (the *kemikalieförteckning*, which
SDBkoll already makes) but also **assess the risks** of how they are used, decide measures, and
document the result. The rules are in Arbetsmiljöverket's **AFS 2023:10 Risker i arbetsmiljön**
(chapter 7, chemical risk sources; it replaced AFS 2011:19), together with AFS 2023:1 on
systematic work environment management.

Arbetsmiljöverket's own example form for a list with risk assessment has these columns:
risk source · hazardous properties · where and how it is used · situations where measures are
needed · dangerous events that need immediate action · decided measures · further investigations ·
protective measures during the work and damage-limiting measures · preparedness for accidents.
The documentation should also say **when the next assessment is planned**.

Small workshops find this hard: it is a blank form per product. SDBkoll already knows each
product's H-codes, pictograms and safety data sheet, so it can **suggest** a starting point.

SDBkoll is a support tool. The employer stays responsible for the assessment; the app makes a
suggestion that the user must check, change and save.

## Decision

### One assessment per product

Each product (which already has a location) gets **one current risk assessment**, changed in
place. It records who changed it and when. A history of old versions can come later.

### Fields

| Field | Filled in by | Notes |
|-------|--------------|-------|
| Use: what the product is used for and how | user | free text, e.g. "Spraying brake parts, about 10 min per car" |
| Amount used | user | small (millilitres, a few times) · medium (litres) · large (many litres, or sprayed) |
| How often | user | occasionally · weekly · daily |
| Exposure routes | **suggested**, user can change | inhalation · skin/eyes · swallowing |
| Risk level | **suggested**, user decides | low · medium · high |
| Protective measures | **suggested** checklist + free text | see the rules below |
| Situations where measures are needed | user | free text, e.g. "Spraying in the wash bay" |
| Accidents and first aid | user, with a hint | free text; the hint points to sections 4–6 of the data sheet |
| Further actions decided | user | free text, e.g. "Replace with a water-based cleaner" |
| Result | user | *acceptable with these measures* · *further action needed* |
| Next assessment | user | a date; suggested one year ahead |
| Assessed by / on | automatic | the signed-in user and the date |

### How the suggestion is made (fixed rules, like decision 0006)

**Severity group** from the H-codes (the most severe code decides):

| Group | H-codes (examples) | Why |
|-------|-------------------|-----|
| High | H340, H350, H360 (and their "may" variants H341, H351, H361), H300, H310, H330, H314, H334, H372 | CMR, very toxic, corrosive, respiratory allergy, organ damage |
| Medium | H301, H311, H331, H304, H317, H318, H370, H371, H373, H220, H222, H224, H225 | toxic, skin allergy, serious eye damage, extremely or highly flammable (gases, aerosols, liquids) |
| Low | H302, H312, H332, H315, H319, H335, H336, H226, H228, and every other H2xx/H3xx code | harmful, irritant, flammable, other physical hazards |
| None | no H-codes, or only EUH codes and environmental codes (H4xx) | nothing to raise: the level is low |

**Exposure routes** from the H-codes: inhalation (H330–H336), skin/eyes (H310–H319), swallowing
(H300–H304).

**Risk level** = severity group, raised one step when the amount is *large* or the use is *daily*,
and lowered one step when both are the smallest (*small* and *occasionally*), but never below
*low* and never above *high*. CMR products are always at least *medium*. Without hazard
statements the level is always *low*.

**Protective measures** suggested per route and property:

- inhalation → good ventilation or local exhaust; respiratory protection when spraying or when the level is high;
- skin → protective gloves suited to the product (the data sheet's section 8 says which);
- eyes (H318, H319, H314) → eye protection or visor;
- flammable (H220–H228: gases, aerosols, liquids, solids) → no ignition sources, store in a fire cabinet;
- CMR → consider replacing the product (substitution).

### Special rules shown as warnings, not decided by the app

- **CMR** (H340, H341, H350, H351, H360, H361): AFS 2023:10 chapter 8 has special rules (substitution, register of exposed workers, and more).
- **Allergenic** (H317, H334): special rules on training and, for some work, medical checks.
- **Flammable** (H220–H226: flammable gases, aerosols and liquids): the law on flammable and explosive goods (LBE) and MSBFS 2023:2 also apply.

The app shows these warnings with the rule's name. It does not try to check that the rules are followed.

### Not in this step

- Occupational exposure limits (*hygieniska gränsvärden*, AFS 2023:14): they are set per substance,
  and SDBkoll does not store the substances (CAS numbers) yet.
- Assessments per work task or per room for several products together.
- Reminders by email: the overview will show missing and overdue assessments first.

### Order of work (one PR each)

1. Domain: the risk assessment and the suggestion rules, with tests.
2. Storage: table and migration.
3. Page: a "Risk assessment" page per product, opened from the edit page, filled in with the suggestion.
4. Visible everywhere: a column in the product list, missing and overdue assessments in the overview, and a column in the Excel/PDF export.

## Consequences

- Workshops get a ready starting point instead of a blank form, and one place to document it.
- The suggestion rules are simple and visible in the code and in this document, so a user (or an
  inspector) can see why a level was suggested. They can be tuned after the pilot.
- Everything stays a suggestion. The page says that the employer is responsible for the assessment.
