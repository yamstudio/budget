# Budgets: design

Status: **API implemented (model, migration, bulk endpoint, Insights); the UI is not built yet.** This document is the contract for the budgets feature: the model, the rules the API enforces, the Insights semantics, the one-time migration and the UI shape. Read `CLAUDE.md` first for the project-wide rules.

Examples here are invented (Example Subscription, Example Seasonal, made-up amounts). Keep it that way: no real categories or amounts in this repository.

## Goals

- Create, edit and delete budgets in the app, without SQL or the raw API.
- Express amounts that change during the year: a fixed cost that goes up in March, a seasonal category with one large month.
- Keep history stable: changing a budget from some month on never rewrites earlier months.
- Keep the data trustworthy with as little code as possible: the database itself makes overlap impossible.

Non-goals (not now): recurring rules that generate rows, rollover of unspent money, budgets for groups of categories (for example by necessity) or a total budget, income budgets, quarterly or other non-monthly periods.

## Model

Table `Budget`, class `src/WebApi/Models/Budget.cs`. One row is **one category in one month**.

| Field | Type | Meaning |
|---|---|---|
| `BudgetID` | int | Identity, as today. |
| `ExpenseCategoryID` | int | The expense category (foreign key, as today). |
| `Month` | date | The first day of the month the budget is for. |
| `Amount` | decimal(18,2) | The budget for that category in that month. Not negative. |

A **unique index on `(ExpenseCategoryID, Month)`** is the overlap rule: a category cannot have two budgets for one month, and nothing else needs checking. No locking, no range validation.

- A missing row means "no budget for that month" (not tracked). A row with `Amount` 0 means "budget of zero". Gaps are valid.
- Seasonal amounts are just different numbers in different months. A yearly bill goes in the month it is paid. A fixed cost that goes up in March is ten rows (March to December) written in one action by the UI (see below).

Examples (invented), as a grid:

| Category | Jan | Feb | Mar | Apr to Nov | Dec |
|---|---|---|---|---|---|
| Example Subscription | 20 | 20 | 25 | 25 | 25 |
| Example Seasonal | 50 | 50 | 50 | 50 | 400 |

## Rules the API enforces

- `Month` is the first day of a month, `Amount >= 0`, the category exists. A violation returns 400.
- Deleting a category that has budgets is refused (409), as for every lookup (`CLAUDE.md`, "Data safety rule specific to lookups").
- A write that would create a second row for one `(category, month)` returns 409 (the unique index is the backstop; the bulk endpoint upserts by that key, so this only happens on a race).

## API shape

- `GET /api/budgets?from=&to=`: rows whose `Month` falls in the range (`from` and `to` are dates; the range is widened to whole months). **Both are required**; a missing one returns 400.
- `PUT /api/budgets`: **bulk upsert**. The body is a list of `{ expenseCategoryID, month, amount }`; a null `amount` deletes that cell. One transaction: all cells are applied or none. Returns the stored rows for the cells sent. The same cell twice in one request is a 400.
- The single-row `POST`, `PUT` and `DELETE` are removed; the bulk endpoint covers them. There is no other write path.

`openapi.json` and the generated client change with this (`CLAUDE.md`, "After an API change").

## Insights semantics

For a chosen date range, **every month the range touches counts in full**: a range that starts or ends mid-month still counts that whole month's budget, and the range's spending is the range as chosen. So "year to date" on 15 June compares January to June's budgets with spending up to 15 June ("what is left of this month's budget"). Budgets are never cut by days: spending is lumpy (a bill paid on the first of the month), so a share of the days would mislead. Per category the result is the sum over its rows. Category and necessity filters apply as today; budget and spending are compared per category. A range that is not whole months overstates the budget side; the UI should say which months are counted.

## Derived hints (nothing stored)

Computed from the rows when read:

- **Running out:** a category whose budget has **fewer than 30 days left**: the end of its latest budgeted month is less than 30 days after today (or already past), and no later month has a row. The UI shows "next period is not set yet" with a way to open the grid and fill it. Today's date is passed in, never read during render (lint rule).
- **Gaps:** months between a category's first and last budgeted month with no row. Informational; a gap is a valid state.

## One-time migration (destructive, owner decision)

The old shape (`FromDate`, `ToDate`, `Amount` as a total for the range) is replaced in place, in the same table. This deliberately overrides the usual "migrations are additive" rule: production holds only a handful of yearly rows, and a second table would cost more than it protects.

The migration expands the old rows by SQL **inside the migration**, so no real numbers are ever committed:

1. Copy the existing rows to a temporary table.
2. Delete the rows, drop `FromDate` and `ToDate` and their indexes, add `Month`, add the unique index.
3. For each copied row, insert one row per calendar month the old range touches, splitting the old total evenly in cents. A total that does not divide evenly leaves a few cents over; they go one cent each to the first months, so months differ by at most one cent and the sum equals the old total exactly. In practice the legacy rows are whole-year ranges (12 ways); a range that did not align to whole months counts each month it touches as a whole month (an approximation, only for legacy rows).
4. If two old rows of one category touch the same month, their amounts are added into that month's row.

Safety, because production has a 7-day point-in-time restore and **no long-term backup**:

- Before the release, export the current rows to a file **outside the repository** (a SQL read against production through the owner's usual route; never commit or paste the output).
- Run the migration against the local database with synthetic old-shape rows first, including an unaligned range, two rows in one category that touch the same month, and a total that does not divide evenly. Tests assert the sums.
- Production migrations run from CI only after the owner's approval (`docs/migrations.md`). Rollback of this one is a restore or a re-import from the export; the migration's `Down` cannot reconstruct the old ranges and says so.
- Code that reads the new shape ships in the same release as the migration. Insights and the budget endpoints must not run against the old shape.

## UI

Follow the Lists page and Activity page shapes (side panel on desktop, bottom sheet on a phone). Check desktop and 390 px width.

- A **grid of categories by 12 months** for one year, with a year switcher. Cells are editable numbers; an empty cell means no budget.
- A new year starts **prefilled from the previous year's amounts**, so you only change what changed (this is the budgets slice of the "better prefill" roadmap item). Saving sends only the cells that changed, through the bulk endpoint.
- Row shortcuts, in plain words: **fill from this month to December**, **copy the previous month forward**, **clear a month**. "Fixed cost goes up in March" is "type 25 in March, fill to December".
- Running-out hint: a banner above the grid when a category has no budget for the coming months, with a link to the next year's grid.
- Splitting, filling and prefilling are **pure functions on a grid** (`budgets/` module, unit tested), as are the URL parameters (`parse*`/`to*Search` pair).
- Budget vs. actual stays on Insights; showing a category's current-month progress next to Activity entries is a later slice and needs the owner's input first.

## Slices

1. API: the new shape, migration (with tests on synthetic data), bulk endpoint, new Insights semantics, `openapi.json`. No UI. Done; it can ship before the UI because the app never edited budgets.
2. Pure UI modules (grid operations, prefill, hints) with tests.
3. A prototype of the grid for the owner to review, then the full page.
4. Later: budget progress in Activity, other periods.

## Open questions for the owner

None at the moment.
