# Portfolio planning: problem statement

Status: **problem statement agreed; design is next. No solution is chosen.** Nothing here should be read as implying one.

This repo is public. This file describes needs and process only: no holdings, amounts, allocations, targets, institutions or account lineup, and none may be added.

## Background

The app covers money coming in and going out. It knows nothing about what is owned. Portfolio planning happens outside it, in a spreadsheet updated by hand, one file per year, fed from statements downloaded by hand from each institution. The spreadsheet shows what the job involves. It is not a design to copy.

## The job

Answer, across all accounts:

1. What do I own now, and what is it worth?
2. How does that compare with what I want to own?
3. What should I buy, sell or move to close the gap?

Account aggregators mostly answer the first. The second and third are the gap this is about. The answer wanted for the third is a suggestion of what to buy and sell, not only the size of the gap.

Scope is investments and cash. Tracking debts is left out for now: waiting for a complete picture would hold up a useful one. The gap this leaves: paying off a card shows as a sudden drop in cash. It should be explainable as money leaving; tying it to the purchases behind it is reconciliation, and can come later.

## How the mix is judged

- The intended proportions are exact figures, not ranges.
- The cash reserve is not an investment and sits outside them: it is an amount the owner sets.
- The goal changes over time, and how it changed has to stay visible.
- Over three nested levels of categories, each dividing the one above, as the spreadsheet's percentages do.
- Some rules exclude a kind of exposure altogether, with named exceptions.
- Normally only one account is actively traded. The others are taken to be where they should be, so a suggestion works around what they hold.

## When it happens

- Usually weekly, but irregular: timing may correlate with large price movements.
- A large amount of new money prompts a review.

## Selling

- Holdings are sold essentially only to harvest tax losses, switching to a similar fund that serves the same category.
- Opportunities are looked for when prices fall sharply. Having them noticed without looking is a long-term wish, not a first need.
- Choosing what to sell needs each purchase lot: its date, quantity and cost.
- Avoiding a wash sale needs recent trades too: purchases in every account, and losses just realized, so that nothing suggests buying back what was harvested.

## The process today

The goal is a set of proportions that the owner holds in mind. The spreadsheet can't take it as input, so:

1. Copy the share count of each holding in each account.
2. Let the spreadsheet fetch prices.
3. Change goal share counts by trial and error until two things hold: the total fits what the accounts hold, and the resulting percentages match the proportions in mind.
4. Work out the trades by comparing the two columns by eye.

The two worst steps are 3 (solving for share counts) and 1 (copying positions).

## Problems

### The goal

- **The goal is not written down.** It is proportions in the owner's head. What the sheet stores is one solution in share counts, which stops matching the proportions when prices move.
- **Solving for the trades is manual.** Finding share counts that satisfy both the total and the proportions is trial and error.
- **Exclusion rules are kept by memory.** Nothing checks them, and doing so takes knowing what each fund holds.
- **The reserve is mixed into the investments.** The sheet counts it in the total the proportions are taken over.
- **The rules are not recorded.** Why a holding is left alone, why an amount is fixed, or why a holding sits in one account and not another lives only in the owner's head.

### Seeing the current state

- **No current mix.** Percentages are computed for the goal only, so drift is invisible.
- **No list of trades.** The difference between now and the goal is never written down.
- **Partial coverage.** The sheet holds only part of the investments and cash.
- **No history.** A year's file is overwritten in place. Old files differ in layout and categories, so they can't be compared.

### Data entry and upkeep

- **Positions are copied by hand**, and nothing shows how old each number is.
- **Positions change without a trade**: distributions are reinvested, and a cash-like holding that also serves everyday spending moves all the time.
- **Statements are less frequent than reviews**, so they alone can't keep a weekly review current.
- **Prices depend on a spreadsheet-specific feature** that reads as an error in other tools.
- **How a fund divides across categories is a constant typed into formulas**, repeated per row, with no source or date.
- **Totals and formulas are maintained by hand**, so a new or removed holding can be silently left out.

## Accounts come and go

Accounts are opened and closed often, and have been for as long as there are records. Cash and positions move in and out of them.

- The set of rows in the spreadsheet has to be reshaped by hand each time.
- There is no record of which accounts existed when.

## History wanted

- A one-time import of past statements, as a starting point: how all investments and cash have looked from the earliest record up to a chosen day.
- Accounts entering and leaving must be part of that history, not edits that erase it.
- The picture of a day is incomplete at first and fills in later (missing files, debts added one day). Both the earlier and the fuller picture stay available, and each says what it did not cover, so that "not known yet" is never read as zero.
- **Bitemporal, decided by the owner.** What was true on a day and what was recorded as true on a day are kept apart (late files, corrections, adjustments that appear on a later statement). For example, an import bug could show the same money in two accounts after a transfer: correcting it must not erase what was believed until then.
- Files kept today do not cover every account for every month. A month with no statement, a missing file and a closed account must not look like a zero balance.

The space to cover is wide: many institutions, open and closed, several kinds of accounts and holdings.

## What the statements hold

- They list each position with its quantity, and their text can be extracted. Layouts differ by institution.
- They are monthly.
- Some carry the cost and date of each purchase and some only a total per position. The traded account's is of the second kind.
- One file can cover several accounts, and some accounts have no statement among the files kept today.

Importing that history is a sizeable data-engineering job of its own. Where the statements of a closed account can't be had, only the transfers seen from other accounts remain. They show money moving, not what the account held, so anything inferred has to be told apart from what was observed.

## What the exports hold

Samples were seen from the traded account. A positions file:

- One line per holding: quantity, price, value, total and average cost, and the time of download.
- No purchase lots and no purchase dates. A holding with a gain overall can still have lots at a loss, so this file can neither find every harvesting opportunity nor choose lots.
- Money in transit is a separate line with an amount and no holding.

Elsewhere:

- A transaction history file mixes trades, reinvestments and dividends with everyday banking. It carries no cost basis, and a sale does not say which lots it closed, so lots can't be rebuilt from it alone.
- Purchase lots can be downloaded, one holding at a time: date, term, quantity, cost, value and gain per lot, with no lot identifier and no wash sale marker. In the sample, the lots add up exactly to the positions file, and go back years.

## Constraints of the domain

Any design has to cope with these, whatever its shape.

- Accounts differ in tax treatment, in what they can hold, and in whether money can move between them.
- The same kind of asset can be held under different instruments in different accounts.
- One fund can count toward several categories.
- Harvesting a loss depends on the cost and date of each purchase, and a purchase of the same fund in any account around the sale, a reinvested distribution included, can void it (the wash sale rule).
- Categories nest (the mix is judged at more than one level), and the set of categories changes over time.
- Some goals are an amount, some a proportion, and some mean "do not touch".

## Project constraints (must keep)

- Keeping positions up to date takes at most about 15 minutes a week.
- Positions come from files downloaded by hand: paid data APIs are ruled out for now.
- No real financial data, institution names or goals in the repo, tests, docs, commits or PRs. Tests and seeds use synthetic data.
- No storing of institution credentials (roadmap item 5 leaves import and auth undecided).
- The owner should never need SQL or the raw API for routine upkeep.

## Related work

- Reconciliation against external data (CLAUDE.md roadmap item 5) shares the problem of getting statements in.
- A traded account's history also holds income and bill payments that the app tracks by hand.
- Income deductions (roadmap item 4) are partly money flowing into accounts that a portfolio would hold.
- Tax estimation is a separate hand-kept process that draws on the same statements.

## Input for design

Leanings raised so far, to weigh when design starts. Nothing is decided here.

- Derive positions from transactions, starting from a one-time download of lots, recording which lots each sale closes, and checking against the institution's files.

## Open questions

1. How far back can transaction history be exported? Do other institutions' exports look alike, and do the accounts that are not traded need refreshing as often?
2. Should history separate money added or withdrawn from market gains and losses? This decides whether balances are enough or transfers and trades are needed.
3. Can statements of closed accounts still be obtained where files are missing?
4. Do holdings with maturity dates need tracking?
5. Is tax estimation in scope, or only something to keep in mind?
