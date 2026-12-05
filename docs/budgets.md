# Budgets: design

Status: **complete for now: model, bulk endpoint, Insights and the grid page (`/budgets`); improvements are listed under "Next slices" and wait for the owner.** This document is the contract for the budgets feature: the model, the rules the API enforces, the Insights semantics and the UI shape. Read `CLAUDE.md` first for the project-wide rules.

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

- **Running out:** a category whose budget has **fewer than 30 days left**: the end of its latest budgeted month is less than 30 days after today, and no later month has a row. A budget whose last month is before last month is taken as stopped on purpose and is not flagged, so a retired category does not nag forever. The UI shows "next period is not set yet" with a way to open the grid and fill it. Today's date is passed in, never read during render (lint rule).
- **Gaps** (not built): months between a category's first and last budgeted month with no row. Informational only, since a gap is a valid state; nothing needs it yet.

## How the old shape was replaced

Budgets used to be `FromDate`..`ToDate` ranges with a total amount. Migration `BudgetMonthRows` expanded each row in place into one row per month it touched (the total split evenly in cents, leftover cents to the first months; rows of one category touching the same month are added; a row ending before it starts was dropped) and removed the range columns. It was a deliberately destructive exception to the additive-migrations rule (`docs/migrations.md`), tested on synthetic old-shape rows in `BudgetMigrationTests`, and `Down` is not supported.

## UI

Route `/budgets` (`src/UI/src/budgets/`), following the Lists and Activity shapes. Checked at desktop and 390 px width.

- A **grid of categories by 12 months** for one year, with a year switcher (the year is in the URL). Cells are editable amounts; an empty cell means no budget. On a phone each category is a card with its months in three columns. A total row and a year total help to see the whole picture.
- Edits are staged and saved together: "Save N changes" sends only the cells that changed through the bulk endpoint (an emptied cell deletes its row); "Discard" drops them. The year buttons are disabled while there are unsaved edits.
- **Prefill is an explicit button**, not automatic: a year with no budgets shows "Fill from the previous year", which stages the previous year's amounts into the empty cells for you to adjust and save. Nothing is stored until you save.
- Per-row shortcut: **copy a month's amount to all later months** ("goes up in March": type it in March, then fill forward).
- **Running-out banner** above the grid when a category has fewer than 30 days of budget left (see "Derived hints"), with a button to open next year while viewing the current one.
- Grid logic is pure and unit tested in `budgetGrid.ts`; the hint in `budgetHints.ts`; the URL state in `budgetParams.ts`; data access in `budgetQueries.ts`.
- Budget vs. actual stays on Insights; showing a category's current-month progress next to Activity entries is a later slice and needs the owner's input first.

## Next slices

- Prefill shortcuts beyond "fill forward" and "fill from the previous year" (for example repeat the last amount for the rest of the year across all categories).
- Show which months a non-whole-month range counts, on Insights.
- Budget progress next to Activity entries (needs the owner's input first).
- Other periods (quarterly), only if needed.

## Open questions for the owner

None at the moment.
