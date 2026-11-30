# Vendor places: model, rules and next slices

A vendor can carry a **kind** and an optional **place** (where it is). This document is the contract for anyone extending that: what is stored, what the fields mean, what must stay true, and the planned slices. Read `CLAUDE.md` first for the project-wide rules.

Examples here are invented (Example Cafe, Springfield, 1 Example St). Keep it that way: see "Privacy and data rules".

## The model (current state)

Table `Vendor`, class `src/WebApi/Models/Vendor.cs`. All new fields are nullable (or default to Unclassified), so a vendor with no place is valid and is the normal starting state.

| Field | Type | Meaning |
|---|---|---|
| `Kind` | `VendorKind` (int) | `Unclassified` 0, `Physical` 1 (a shop or venue at a place), `Remote` 2 (no meaningful place of purchase: online, services), `Individual` 3 (a person selling, not a business). Append new values, never renumber. |
| `Address` | string(256)? | A human-readable street line. A label, not the source of truth. |
| `City` | string(64)? | The **postal city**: the city as it would appear on a mailing address. Not necessarily the municipality. |
| `Region` | string(64)? | State or province code (`IL`, not `Illinois`). |
| `Country` | string(64)? | Country code, `US` so far. |
| `Latitude`, `Longitude` | decimal(9,6)? | A point. Six decimals is about 10 cm. |

Rules the API enforces (`VendorApiController`, tests in `tests/WebApi.Tests/VendorLocationTests.cs`):
- Latitude is within -90..90 and longitude within -180..180.
- Latitude and longitude are set **together or not at all** (400 otherwise).
- An unknown `Kind` string is rejected.
- `PUT` **replaces the whole row**. A client that omits a field clears it. The Lists form therefore always sends every vendor field; keep it that way (`toRow` in `reference/referenceRows.ts`, covered by a test).

### What each kind means for the place
- **Physical:** should have a city; address and coordinates are wanted but optional. One vendor row is one *location* (a chain with several branches is several vendors).
- **Remote:** no place. Do not invent one.
- **Individual:** no street address and no coordinates, ever (they are private people). A city is allowed but optional.
- **Unclassified:** unknown; treat as "needs a look".

### Source of truth
**The coordinates are the truth for "where"; the address text is a label.** Fixing an address string must never move a pin, and moving a pin must not rewrite the text unless the user asks. Insights by place should group on `City`/`Region`/`Kind` and plot on coordinates, never parse `Address`.

## Where it lives in code

- API: `Models/Vendor.cs`, `Models/VendorKind.cs`, `Controllers/VendorApiController.cs` (`VendorFields` is the bind list), `Data/BudgetDbContext.cs` (decimal precision), one additive migration.
- Generated client: `src/UI/src/gensrc/Api.ts` (`VendorKind`, vendor fields). Regenerate after any API change (see `CLAUDE.md`).
- Lists UI: `src/UI/src/reference/`. Pure, tested helpers in `referenceRows.ts`: `toLocation` (trim, blank to null, coordinates as a pair), `validateCoordinates`, `locationSummary` (the one-line "Physical · Springfield, IL"). The form fields are `LocationFields` in `ReferenceData.tsx`. `referenceTables.ts` marks the vendors table with `location: true`.
- Query keys: the Lists page shares `['vendors']` with the pickers, so a saved place shows up everywhere without a reload.

## Address conventions

Stored addresses use **USPS style**: no periods, standard suffixes (`St`, `Ave`, `Blvd`, `Pl`, `Rd`, `Hwy`), single-letter directionals (`W`, `E`, `N`, `S`), numeric ordinals (`5th Ave`, not `Fifth Avenue`), and **no unit or floor** in the street line (`1 Example St`, not `1 Example St, Suite 4`). The street line has no city, state or ZIP; those are separate fields.

This is a convention, not enforced by the API or the form yet. A pure `normalizeAddress` function in the UI (with tests on invented addresses) applied when the vendor form saves is a small, safe follow-up; do not add it to the API (the API stores what it is given).

### Why addresses are harder than they look
Design for these, do not assume them away:
- The same street address exists in several places. Without a city (and ideally a ZIP), a lookup can be confidently wrong, including in another town of the same state.
- The postal city is not always the municipality (a neighborhood or district name may be what mail uses).
- House numbers can be hyphenated (some regions); geocoders often fail on them and fall back to a road.
- Many places have no street address: a stall inside a larger building, a park, a pop-up. Leave `Address` null; coordinates may still exist.
- Businesses move. One vendor row means one location; a move is a new vendor (or an owner decision), not an edit that rewrites history.
- Units and floors matter to a visitor but not to a map.

Not stored today, add only when a real case needs it (each is a small additive migration): a **postal code** (disambiguates same-name streets, gives the postal city) and a short free-text **place note** ("inside the food hall, 2nd floor").

## Privacy and data rules (read before touching this)

The repo is public and the data is one person's spending. A vendor's name, address, city or coordinates reveals where the owner shops.
- **Never commit** real vendor names, addresses, cities, coordinates, seller handles, screenshots of real data, or the owner's naming habits. Tests, fixtures and docs use invented values (Example Cafe, Springfield, round-number coordinates).
- Before opening a PR in this area, scan the diff for anything from the real data. The owner keeps real data and one-off scripts in a private folder outside the repo; ask the owner before reading it, and never copy from it into the repo, a PR, a commit message or a comment.
- **Individuals get no street address and no coordinates**, and nothing about them is sent to any external service.
- Never run the API, tests or scripts against a non-local database (`CLAUDE.md`). Data loads into production are done by the owner, never by Claude.
- External services are a disclosure. Geocoding sends the address text (and the requester's IP). If you add any in-app lookup: send only the street line, city and region, never a vendor name for an individual, never amounts or dates; identify the app generically; respect the provider's rate limits and terms; cache results; keep API keys out of the repo (none are needed for the options below).

## Lessons for any geocoding or map work

General lessons for geocoding:
- Always include city and region in a query, and **ask for several candidates**. If the top candidates are more than a few kilometers apart, the address is ambiguous: flag it, do not pick one.
- Verify the result's region matches the expected one, then check the point against its city (a distance outlier scan catches same-named streets in other towns).
- A match by business name alone needs a **name check** (the found name should equal or contain the vendor name); otherwise a different business or branch wins.
- Hyphenated numbers and places without house numbers geocode to a road or a building, not a door. That is fine for city-level maps; do not present it as exact.
- Prefer showing "no coordinates" over a wrong pin.

## Planned slices

Each slice is independently shippable and follows the project's UI conventions (pure tested module + small components, state in the URL, phone-width check). Ask the owner before the decisions marked **Decision**.

### Slice 1: show the place where the vendor is already shown (no map library)
- New pure module `src/UI/src/places.ts` (+ tests): `placeLine(vendor)` returns e.g. `Springfield, IL · 1 Example St` for Physical, `Online` for Remote, nothing for Individual/Unclassified; `mapLink(lat, lng)` returns an external map URL for a point (no API key; opened only when the user clicks).
- Show the place line in the Activity row and in `EntryDrawer` under the vendor, and as a read-only summary at the top of the vendor dialog in Lists. Vendors come from the shared `['vendors']` query; do not add a new fetch per row.
- Acceptance: no layout shift on phone width, no new request per row, vendors without a place render exactly as before.

### Slice 2: a map with a draggable pin (the real editor)
- In the vendor dialog (and optionally the entry panel): a small map centered on the vendor's point; dragging the pin sets latitude and longitude (rounded to 6 decimals). Optional, user-initiated "find the address for this pin" button that fills `Address` (and offers city/region); never automatic.
- A vendor with no point shows a search box instead of an empty map. Individuals never show a map.
- Library: Leaflet (small, simple draggable marker, raster tiles) is the default choice; MapLibre GL only if vector tiles are chosen.
- **Decision (owner): tile source.** A map makes the browser request tiles, so the tile host sees the viewed areas and the IP. Options: the public OpenStreetMap tiles (free, light personal use, attribution required, no prefetching); self-hosted tiles for only the cities in use (private, more work, adds size to the app); no basemap (private, little value). Make the tile URL and attribution one configurable constant so the choice can change without touching components.
- Tests: the pure parts (rounding, bounds, point to form values) in a module; the map itself is checked by hand in a browser at desktop and phone width.

### Slice 3: Insights "Where"
- API: extend `ExpenseGrouping` in `InsightsApiController` with `City` (and `Kind`), joining the vendor; keep the existing filter semantics. Add API tests with invented vendors and places. Chart building stays in `insights/insightsCharts.ts` (validated palette, top N plus "Other").
- Views, in order of value for budgeting: spend by city and by in-person vs. online (`Kind`); a **travel view** that groups expenses into trips (a run of days in cities other than home, gaps under N days); a map with bubbles sized by spend (needs Slice 2's map and tile decision).
- **Decision (owner): "home".** Trips need a home city. Keep it as Insights URL state (`parse*/to*Search`, `insightsParams.ts`) before adding any settings storage; only add a schema if the owner wants it remembered.
- Acceptance: vendors without a city fall into "Unknown" or "Online" (by kind), never silently drop; totals match the existing breakdown for the same filters.

## Checks (all slices)
Run the checks listed under Commands in `CLAUDE.md`, regenerate the client after API changes, look at the UI in a real browser at desktop and phone width, and run the leak scan described above on the final diff before the PR.
