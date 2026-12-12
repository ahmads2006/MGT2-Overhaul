# Vanilla Research Integration Audit

## Verified findings

The audit used the `Assembly-CSharp.dll` from the isolated MGT2 test installation.

- `unlockScript.Get(int)` reads the vanilla unlock-state array and returns the state for the requested identifier.
- `unlockScript.HasPassedDate(int year_, int month_)` compares the supplied date with `mainScript.year` and `mainScript.month`.
- `mainScript` exposes `year`, `month`, and `week`; `WochenUpdates()` is the weekly update callback and `MonatlicheUpdates()` advances the month/year calendar.
- The existing Storefront progression integration identifies vanilla unlock `59` as online/digital availability, with a February 2003 date. This is evidence for that Storefront feature only, not for AI research.

## Unresolved identifiers and dates

- No vanilla unlock identifier for AI research or an AI-related prerequisite was verified.
- No historical availability date for an AI research topic was verified.
- Meanings for other vanilla unlock identifiers remain unverified.

Accordingly, the default AI research catalog does not assign vanilla unlock prerequisites or historical dates. Do not infer AI dates from unlock `59`; add such data only after verifying the relevant assembly behavior and intended game progression.

## Integration boundary

`VanillaResearchPrerequisiteAdapter` reads vanilla unlock state and calendar fields only. It does not write to the vanilla research tree or unlock state. An unavailable or incompatible vanilla object/signature is reported as `Unknown`, which keeps dependent AI research unavailable rather than assuming it is unlocked.
