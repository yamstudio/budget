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
- Client: generated from `src/WebApi/openapi.json` (`VendorKind`, vendor fields); see "Commands" in `CLAUDE.md` for the update step after an API change.
- Lists UI: `src/UI/src/reference/`. Pure, tested helpers in `referenceRows.ts`: `toLocation` (trim, blank to null, coordinates as a pair), `validateCoordinates`, `locationSummary` (the one-line "Physical · Springfield, IL"). The form fields are `LocationFields` in `ReferenceData.tsx`. `referenceTables.ts` marks the vendors table with `location: true`.
- Display: `src/UI/src/places.ts` (pure, tested): `placeLine` (`Springfield, IL · 1 Example St` for Physical, `Online` for Remote, nothing for Individual and Unclassified), `placePoint` (never returns a point for an Individual) and `vendorPlaceMap` (short city-level line per vendor id, built from the shared vendors query). The Activity row shows the short line (`NameMaps.vendorPlace`). In `EntryDrawer`, `PlaceNote.tsx` shows the full line under the vendor and a read-only map of its point (no editing there: a pin moved from one expense would move the vendor for all of them). The Lists vendor dialog shows the editable map instead of a text summary.
- Map: `PlaceMap.tsx` (Leaflet, lazy-loaded with the vendor dialog) shows a draggable pin; clicking the map moves it. It writes latitude and longitude into the vendor form; the coordinate inputs stay the accessible path. Pure, tested helpers in `mapPin.ts` (rounding to six decimals, longitude wrap, `hasMapPlace`, `startView`). The map is hidden for Remote and Individual vendors, and an empty map starts around the other vendors' points (or the world). **Tile source: the public OpenStreetMap tiles** (owner decision), set in one place, `mapConfig.ts` (URL, attribution, max zoom). The tile host sees the viewed areas and the IP; keep the attribution, never prefetch tiles, no API key.
- Lookups (geocoding): `PlaceLookup.tsx` under the map in the vendor dialog, two buttons, never automatic. "Find on map" searches the street line, city, state and country (a city is required) and lists candidates, drops other regions and warns when they are more than 5 km apart; "Find address for pin" reverse-looks-up the pin and offers the address, city, state and country to fill in. Nothing changes until the user picks a candidate, and a reverse lookup never moves the pin. Pure, tested logic in `geocode.ts` (query building, parsing, region filter, ambiguity) and `address.ts` (`normalizeAddress`, applied only to lookup results, never to what the owner typed); the fetch client in `geocodeClient.ts` (one request at a time, 1.1 s apart, cached per URL). **Service: the public Nominatim** (owner decision), set in `mapConfig.ts`. It receives only the street line, city, state and country (or the pin's position) and the IP, never a vendor name, and the buttons exist only where the map does (not for Remote or Individual vendors).
- Query keys: the Lists page shares `['vendors']` with the pickers, so a saved place shows up everywhere without a reload.

## Address conventions

Stored addresses use **USPS style**: no periods, standard suffixes (`St`, `Ave`, `Blvd`, `Pl`, `Rd`, `Hwy`), single-letter directionals (`W`, `E`, `N`, `S`), numeric ordinals (`5th Ave`, not `Fifth Avenue`), and **no unit or floor** in the street line (`1 Example St`, not `1 Example St, Suite 4`). The street line has no city, state or ZIP; those are separate fields.

This is a convention, not enforced by the API or the form yet. `normalizeAddress` (`address.ts`) is applied to addresses that come from a lookup only; applying it to typed input when the vendor form saves is a possible follow-up. Do not add it to the API (the API stores what it is given).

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

### Slice 3: Insights "Where"
- API: extend `ExpenseGrouping` in `InsightsApiController` with `City` (and `Kind`), joining the vendor; keep the existing filter semantics. Add API tests with invented vendors and places. Chart building stays in `insights/insightsCharts.ts` (validated palette, top N plus "Other").
- Views, in order of value for budgeting: spend by city and by in-person vs. online (`Kind`); a **travel view** that groups expenses into trips (a run of days in cities other than home, gaps under N days); a map with bubbles sized by spend (reuses the Leaflet map and OpenStreetMap tiles from the vendor dialog).
- **Decision (owner): "home".** Trips need a home city. Keep it as Insights URL state (`parse*/to*Search`, `insightsParams.ts`) before adding any settings storage; only add a schema if the owner wants it remembered.
- Acceptance: vendors without a city fall into "Unknown" or "Online" (by kind), never silently drop; totals match the existing breakdown for the same filters.

## Checks (all slices)
Run the checks listed under Commands in `CLAUDE.md`, regenerate the client after API changes, look at the UI in a real browser at desktop and phone width, and run the leak scan described above on the final diff before the PR.
