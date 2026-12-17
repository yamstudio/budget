# Portfolio planning: design

Status: **draft for owner review.** The guards for the encrypted loaders (D1) are built, and so are the loaders' readers, the bundle builders and the registry (in `loaders/`, encrypted). So are reading the source files, the validation against the bundle schema and the loaders' command line. The app code is not. Input: [portfolio.md](portfolio.md), which is the contract. Where a choice has a real tradeoff it is written as **Decision Dn** with options and a recommendation. A decision marked decided is settled, the rest are open.

This repo is public. Every name and number here is invented. No institution, holding, category or target of the owner's appears here or may be added. Nor does it say what the owner's files hold: this document states the design and the open questions. What the spikes found in real files goes in `loaders/docs/`, encrypted, never here.

## 1. Shape

```
 files downloaded        in this repo, encrypted           in this repo, plain
 from institutions --->  loaders, one per file format ---> import bundle ---> app (upload, preview, commit)
                                                          (public format)    ledger, lots, snapshots,
                                                                             targets, suggestions
```

The app knows nothing about any institution. It reads one format, the **import bundle**, defined and tested in this repo. Everything that knows how a particular file looks lives in the encrypted loaders.

## 2. Where institution-specific code lives

**Decision D1. Decided (2026-12-15): the loaders live in this repository, encrypted with git-crypt in key file mode.** A loader can be generic, but the set of formats supported is in effect a list of the owner's institutions, so the parsers, their tests and the notes about real files are not published in the clear. `loaders/src/`, `loaders/tests/` and `loaders/docs/` are ciphertext in the repository. File names, sizes, commit messages and history stay public, so they follow a naming allowlist (institutions are `institution1`, `institution2`) and a message style; the rules are in CLAUDE.md, the guards are `scripts/check-crypt.zsh`, the hooks and `tests/crypt.test.zsh`. The mapping to real names is `registry.py`, inside the encrypted tree.

Only key file mode: the key is symmetric and nothing is wrapped for a GPG user, since a wrapped key in a public repository opens every commit for good. The file lives outside the repository with an independent backup, restored and compared before the first encrypted commit, and is never in CI. There is no key rotation.

Known limits: CI does not check the encrypted paths yet and has no key to test them; there is no merge driver, so encrypted files keep a linear history (squash merges); `git worktree add` fails in an unlocked clone.

**Decision D2: loader language. Decided: Python with PDM**: `pyproject.toml` and `pdm.lock`, a `click` command line run as `pdm run cli`, a local `.venv`. The app stays C#. The two share only the bundle schema.

No files from institutions and no bundles are ever committed, encrypted or not. Tests generate invented documents in code.

## 3. The import bundle

The contract is committed in [bundle/](bundle/README.md): a JSON Schema, a README and invented samples, with tests (`BundleSchemaTests`). This section summarizes it and may drift from it: the schema wins. A bundle describes **one document** (a statement or an export):

- **Source:** loader name and version, a hash of the input file, when it was downloaded.
- **Covers:** the accounts and the date range it speaks for, so a merge knows what absence means. Accounts by a key the owner chooses. No account numbers.
- **Asserts:** balances, positions and lots as printed, per account and day.
- **Events:** each transaction with its kind, trade day and settlement day, instrument identifiers (a set: symbol or other identifier, name, kind), quantity and amount, and the line as printed with its file and page. The set of kinds is open: a kind a loader cannot map is reported, never dropped.
- **Checks and skips:** the checks the loader ran (opening + transactions = closing) and what it could not read, per account and section.

Each fact says whether it was observed or inferred. The API binds the bundle to request records that validate it, as every write does. A large history import is split into several bundles to stay under the request size limit.

Upload is in the app, in the browser: it already has the sign-in, and a script would need its own.

## 4. Data model

### 4.1 Facts

| Table | Holds | Valid time |
|---|---|---|
| Account | name, tax treatment, whether it is traded | opened and closed days |
| Instrument | identifiers, name, kind, maturity day if any | |
| Snapshot, SnapshotLine | what an account held, as reported | the day |
| Transaction | buy, sell, dividend, reinvestment, money or securities in or out, split, other | trade day |
| Lot, LotClosure | open lots, and which lots a sale closed | acquired day, closed day |
| ImportBatch | one committed bundle | |
| Coverage | account and date range a batch spoke for | |

Money and quantities are exact decimals, never floating point.

### 4.2 Two time axes

**Decision D3: how record time is kept. Decided.**

- **Every fact row has `recordedFrom` and `recordedTo`** (empty while current) and the batch that wrote it. Nothing is updated in place or deleted. "As known on T" is a filter on those two columns.
- Rejected: a history table per table filled by triggers. It records changes to rows, not what a file claimed, and hides the logic from the tests.

**Loading is a merge.** A bundle says it covers account A from d1 to d2. Current rows in that range are compared with the bundle's: identical rows stay, missing ones are closed, new ones are added. This handles overlapping weekly downloads, history files without transaction ids, and a corrected loader rerun on old files. Two identical trades on one day are told apart by their count.

A transaction keeps its identity through a merge when it is unchanged, so lot choices made against it survive.

A batch can be **reverted**, which closes what it added and restores what it closed, as a new record. That is the answer to a loader bug.

One import is one `SaveChanges`, as the database retry strategy requires.

### 4.3 Ledger and reconciliation

**Decision D4. Decided by D7: the transaction ledger is the source.** Holdings and cash on any day are the sum of transactions. What an institution reports (a positions file, a statement balance, a lot file) is kept as an **assertion** about that day.

Reconciliation compares the two for every account, holding and day that has an assertion:

| Result | Meaning | What happens |
|---|---|---|
| Matched | The ledger says what the institution says | Nothing |
| Unexplained | They differ | Shown in the preview and on the account until resolved |

A difference is resolved by importing the missing transactions, by recording a corporate action, or by an **adjustment** entry that carries a reason and is marked inferred. Nothing adjusts silently. When the real transactions arrive later, the adjustment is closed, and the earlier view stays readable.

Where history can't be had, the ledger starts with an **opening** entry taken from the oldest assertion, and a stretch with only month-end balances becomes adjustments marked inferred.

While a difference is open, suggestions use the institution's figure: what can be traded is what it says is there.

Every cash line belongs in the ledger, everyday banking included, or cash does not reconcile.

Corporate actions (splits, symbol changes, mergers, spin-offs, return of capital) are transaction types, entered by a loader or by hand.

**Lots** follow the ledger: a buy or reinvestment opens one, a sale closes the lots the owner confirms. Where history is incomplete they start from a lot download. A later lot download is an assertion like any other. Lots are kept for taxable accounts.

### 4.4 Gaps

For any day, each account is **known** (a snapshot near enough), **carried** (an older snapshot, with its age shown), **closed**, or **missing**. A total that includes carried or missing accounts says so. Missing is never zero.

## 5. Categories, targets and suggestions

### 5.1 Categories

A tree the owner edits, up to three levels. The names are data, so they are not in this repo; seeds use invented ones. Each instrument has **weights** over the leaves, effective-dated, so one fund can count toward several. Entered by hand, with a source note and date.

Two more properties of an instrument:

- **Substitute group:** instruments that can replace each other when harvesting.
- **Exposure tags**, with rules such as "nothing tagged X, except these instruments". Breaking a rule shows as a warning.

### 5.2 Targets

A target set has an effective day, a proportion for every node (siblings add to 100%), and the cash reserve amount. Changing the target adds a set; old ones stay.

The reserve is taken from cash before anything is measured. Cash above it is part of the total, waiting to be invested.

### 5.3 Suggestions

1. Total = everything in all accounts, less the reserve.
2. Gap per leaf = target share of the total, less what all accounts hold there after look-through.
3. Choose quantities to buy **in the traded account** that bring the gaps closest to zero. Each leaf has a preferred instrument there.
4. Show the list, the mix before and after, and what cannot be closed and why.

**Decision D5: may a suggestion sell? Decided:** **buy only** by default, matching how trading happens today. A switch allows sales and lists the gain each would realize. Without sales an overweight category can stay overweight; step 4 shows it.

**Decision D6: whole shares. Decided:** suggestions are whole shares. What is held is a decimal (reinvested distributions).

A fund spread over several leaves makes step 3 a small optimization, not a subtraction. It runs on the server so it can be tested there.

### 5.4 Loss harvesting

A list of lots at a loss in the traded account, each with its substitute. It warns when the wash sale window is touched: a recent purchase in any account, or a scheduled reinvestment the owner has marked. Suggestions never buy something sold at a loss within the window. Whether two instruments are substantially identical is the owner's call, not the app's.

Prices come from the latest positions file. No price feed in this design, so nothing is noticed unless a file is imported.

## 6. The weekly routine

1. Download the files. Lot files only when something was sold or a difference showed up. A freshness report names, per account, how old its newest download is and flags the stale ones, so the download is prompted, not remembered.
2. Run one command (the loaders, locally). It writes a bundle.
3. Upload it in the app. A **preview** shows what is new, changed and removed, what is unmapped, and what does not reconcile.
4. Commit. Read the suggestion.

The preview is where a loader bug should be caught, before it is recorded.

## 7. History

**Decision D7: depth. Decided: transactions**, as far back as they can be obtained, and month-end statement balances only where they can't. More time spent collecting and parsing is accepted, as is a different download routine.

Run once, by one-off runs of the loaders over old exports and statements. Each statement must satisfy **opening + transactions = closing**, for cash and for every holding. That check is how a parser is trusted; a statement that fails it is not imported as transactions.

This also answers the problem statement's question: money added can be told apart from market gains.

Value between two reported days uses the last known price, and the view says so.

A closed account with no statements gets only what other accounts' transfers imply, marked inferred.

## 8. Open questions

- How far back each institution lets files be downloaded.
- Whether downloading the same range again later changes rows already held. It decides how much the merge in 4.2 has to compare.
- How to pair a transfer when neither side names the other account.
- Whether every account can supply dated purchases for the wash sale check (5.4).
- Whether the bundle's shape (section 3) survives the app's import and preview unchanged. The loaders already produce it.

## 9. Slices

1. Accounts, instruments, the ledger and reconciliation, the bundle, import with preview, the current mix.
2. Categories, targets and buy suggestions. This replaces the spreadsheet.
3. Lots and loss harvesting.
4. History import and the views over time.

The ledger is in the first slice, so history is added to the model rather than changing it.

Before slice 1 reaches production: a restore drill (CLAUDE.md, known gaps).

## 10. Open decisions

D1 to D7 are decided. Open: the questions in section 8; the CI check of the encrypted paths (a workflow change, the owner's call); the real key, whose creation, backup and restore check come before the first encrypted commit.
