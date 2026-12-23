# Portfolio planning: design

Status: **draft for owner review.** The guards for the encrypted loaders (D1) are built, and so are the loaders' readers, the bundle builders and the registry (in `loaders/`, encrypted). So are reading the source files, the validation against the bundle schema and the loaders' command line. In the app, the tables of section 4.1, the import core (read, validate, preview, commit, revert, restate), its API, and a Portfolio page (accounts, uploading files, what each account was last reported to hold) exist. Categories, weights, targets and the comparison of holdings with them exist, and reconciliation is computed but no page shows it. Suggestions are not built. Input: [portfolio.md](portfolio.md), which is the contract. Where a choice has a real tradeoff it is written as **Decision Dn** with options and a recommendation. A decision marked decided is settled, the rest are open.

This repo is public. Every name and number here is invented. No institution, holding, category or target of the owner's appears here or may be added. Nor does it say what the owner's files hold: this document states the design and the open questions. What the spikes found in real files goes in `loaders/docs/`, encrypted, never here.

## 1. Shape

```
 files downloaded        in this repo, encrypted           in this repo, plain
 from institutions --->  loaders, one per file format ---> import bundle ---> app (upload, preview, commit)
                                                          (public format)    ledger, lots, snapshots,
                                                                             targets, suggestions
```

The app knows nothing about any institution. It reads one format, the **import bundle**, defined and tested in this repo. Everything that knows how a particular file looks lives in the encrypted loaders.

### 1.1 The whole design

One file becomes one bundle locally; the app imports it as one batch, and every later step reads batches.

```mermaid
flowchart TB
  subgraph LOCAL["Local machine (never leaves it)"]
    F["Source files<br/>statements, exports"] --> R["registry: path to reader"]
    R --> RD["readers institution1..N<br/>(encrypted)"]
    RD --> CK["checks + schema validation"]
    CK --> B[("bundle JSON<br/>one per file")]
  end
  subgraph APP["App (public code, signed-in session)"]
    Q["Browser queue<br/>many files, one at a time"] --> PV["POST /imports/preview<br/>stores nothing"]
    PV -->|"new / already imported /<br/>restate / unmapped / refused"| Q
    Q --> CM["POST /imports<br/>one SaveChanges"]
    CM --> BT[("ImportBatch<br/>seq, recordedAt, revertedAt")]
    BT --> FX[("Facts, never updated<br/>transactions, snapshots, lots")]
    FX --> RC["Reconcile<br/>once per session"]
    RC --> LG["Ledger, holdings, gaps"]
    LG --> SG["Targets and buy suggestions"]
    RC -->|unexplained| AD["Adjustment<br/>(own batch, inferred)"]
    AD --> BT
  end
  B -. "JSON only, never the source file" .-> Q
```

A file that is read again with a newer reader replaces its batch without losing the old one:

```mermaid
sequenceDiagram
  participant U as Owner
  participant A as App
  participant D as Database
  U->>A: preview file X (sha256, reader v1)
  A->>D: batch for sha256?
  D-->>A: none
  A-->>U: new: 120 events
  U->>A: commit
  A->>D: batch 7 (recordedAt t1) + rows
  Note over U,D: loader improved, reader v2
  U->>A: preview file X again (sha256, v2)
  A->>D: current batch for sha256?
  D-->>A: batch 7, v1
  A-->>U: restate: diff, references to confirm
  U->>A: commit
  A->>D: one SaveChanges: batch 7 revertedAt t2, batch 12 + rows
  Note over D: as known on T = batches recorded by T and not reverted by T
```

## 2. Where institution-specific code lives

**Decision D1. Decided (2026-12-15): the loaders live in this repository, encrypted with git-crypt in key file mode.** A loader can be generic, but the set of formats supported is in effect a list of the owner's institutions, so the parsers, their tests and the notes about real files are not published in the clear. `loaders/src/`, `loaders/tests/` and `loaders/docs/` are ciphertext in the repository. File names, sizes, commit messages and history stay public, so they follow a naming allowlist (institutions are `institution1`, `institution2`) and a message style; the rules are in CLAUDE.md, the guards are `scripts/check-crypt.zsh`, the hooks and `tests/crypt.test.zsh`. The mapping to real names is `registry.py`, inside the encrypted tree.

Only key file mode: the key is symmetric and nothing is wrapped for a GPG user, since a wrapped key in a public repository opens every commit for good. The file lives outside the repository with an independent backup, restored and compared before the first encrypted commit, and is never in CI. There is no key rotation.

Known limits: CI does not check the encrypted paths yet and has no key to test them; there is no merge driver, so encrypted files keep a linear history (squash merges); `git worktree add` fails in an unlocked clone.

**Decision D2: loader language. Decided: Python with PDM**: `pyproject.toml` and `pdm.lock`, a `click` command line run as `pdm run cli`, a local `.venv`. The app stays C#. The two share only the bundle schema.

No files from institutions and no bundles are ever committed, encrypted or not. Tests generate invented documents in code.

## 3. The import bundle

The contract is committed in [bundle/](bundle/README.md): a JSON Schema, a README and invented samples, with tests (`BundleSchemaTests`). This section summarizes it and may drift from it: the schema wins. A bundle is **one document per source file** (a statement or an export):

- **Source:** the hash of the input file (`sha256`), the reader's version and the period printed. The hash and the version together identify the document.
- **Accounts:** one or more blocks, each with the institution tag, the last four digits (nothing else names the account) and an optional cash ledger, activity, holdings, lots and checks.
- **Locations:** every record says where it was read (page or null, line or row), so a figure traces to its source.
- **Checks:** figures the source prints, next to the figure computed from its rows (opening + transactions = closing). A loader reports what it cannot read; it never drops it.

Dates are ISO strings and amounts are exact decimal strings. Anything specific to one institution is in a flat `detail`.

### 3.1 Upload and preview

**Decision D8: what goes in. Decided: only the bundle's JSON.** The app never takes a source file: no upload of originals, no stored copies, no attachments. This is a non-goal, not a postponed feature. The import endpoint binds the bundle to request records (no file field), keeps the 1 MiB request limit, and needs the normal sign-in, with no extra transport protection. A document is well under the limit, so it is never split.

- **Preview stores nothing.** `POST /api/imports/preview` returns what a commit would do; `POST /api/imports` sends the same document again, and the server recomputes. No staging table.
- **Accounts.** A block names an account by institution and last four digits, which are only a hint for matching. A block with no matching account is shown in the preview and cannot be committed until it is mapped to one. The loader's local folder name is not uploaded. Matching by bank or alias stays in the loaders, locally.
- **Same file again.** Same `sha256` and same version: "already imported", nothing happens, so sending a file twice is harmless. Only new files are uploaded after the first import.
- **Restating.** Same `sha256`, newer version: the preview shows the difference from the current batch of that file. A commit reverts that batch and writes the new one in one `SaveChanges`. An older version is refused. The same hash and version with different content means the reader is not deterministic, and is an error.
- **Checks-only documents.** A loader may compute a document from several files, with checks and nothing else, so it has no source file and only a placeholder hash. The preview shows its checks; it is never committed as a batch.
- **Recorded time** is the server's time at commit, never taken from the bundle.
- **What the server refuses.** The import is the first place real financial data enters the app, so the server does not trust the loader. It rejects a document with a long run of digits in a text field (an account number, with or without separators; only a CUSIP with a correct check digit passes, and only in securities fields), with text shaped like a tax id, a field the schema does not list, or a body over the limit. A rejection says which field, never its value. The body is never logged and never echoed in an error, and the preview shows the data only to the signed-in session. Writes need the session and the JSON content type, like every other write.
- **First import** is checked once, locally, against data audited outside the app. That is not a feature of the app.

### 3.2 Many documents

The first import is many documents; later ones are a few at a time. One interface serves both, in the browser (it already has the sign-in; a script would need its own): pick several files, a queue sends them one at a time, each a batch. The queue shows a summary (new, already imported, errors, accounts to map) and opens only what needs attention. If it stops, sending the queue again skips what was imported.

Order in a session, because later steps compare with earlier ones: accounts mapped first; statements per account, oldest first, so each opening balance meets the previous closing; then exports that extend a ledger past its last statement; then holdings and lot lists, which are assertions to compare with the ledger. Events from sources with no statements can go alongside the statements. **Reconciliation runs once, when the session ends**, not after each document, or every step shows differences that a later file would remove. A test imports the same documents in different orders and expects the same ledger.

## 4. Data model

### 4.1 Facts

| Table | Holds | Valid time |
|---|---|---|
| Account | name, tax treatment, whether it is traded | opened and closed days |
| Instrument | one security: identifiers, name, kind, maturity day if any (4.5) | |
| InstrumentAlias | what a file may call a security, and which one it means | when saved |
| Snapshot, SnapshotLine | what an account held, as reported | the day |
| LedgerEntry (the ledger's transaction) | buy, sell, dividend, reinvestment, money or securities in or out, split, other | trade day |
| Lot, LotClosure | open lots, and which lots a sale closed | acquired day, closed day |
| ImportBatch | one committed document: its hash, reader version, recorded time, and when it was reverted | |

Money and quantities are exact decimals, never floating point.

### 4.2 Two time axes

**Decision D3: how record time is kept. Decided: on the batch, not on each row.**

- **Every fact row belongs to one batch and is never updated or deleted.** A batch has a sequence number (it orders batches, so equal clock times cannot confuse "as known on T"), `recordedAt` and, once reverted, `revertedAt`. "As known on T" is the rows of batches with `recordedAt <= T` that were not reverted by T. Nothing about the model blocks keeping `recordedFrom` and `recordedTo` per row later: they derive from the batch.
- A correction is a revert of the batch and a new batch, so it works per document, not per row.
- Rejected: per-row `recordedTo` closed by a merge over a covered date range. Documents from different sources overlap (a year-to-date export and a statement), and absence in one must not close rows from another. Also rejected: a history table per table filled by triggers, which records changes to rows, not what a file claimed, and hides the logic from the tests.

**Overlap.** Several documents of one kind can repeat the same events (weekly year-to-date exports). An event's identity is its account, kind, trade day, content and its number among identical ones that day. A batch adds only the events not already current, and never closes one that is missing from the document.

Documents of different kinds describe one event in different words and sometimes on different days, so identity cannot pair them. **Decision D10. Decided:** the bundle states each document's kind. For the days an account's statements cover, statements are the ledger; an export adds only the days after them. A statement covers an account's days only when it carries its ledger (lines or a cash balance), not holdings alone. The rule is applied when the ledger is read, so the order of import does not matter and no row is dropped at commit.

**Only booked events are entries.** Something a source lists as not yet settled or posted is not one: it appears again once booked.

**References survive a restatement only when safe.** A restatement replaces a batch's rows. A reference to an old row (a lot choice, an adjustment) moves to the new row only when the identity above matches and the date, quantity and amount are equal. Any other reference becomes **to confirm** and is listed in the preview. Nothing moves to a row whose content changed.

A batch can be **reverted**, which sets `revertedAt`, as its own record. That is the answer to a loader bug. A manual entry (an adjustment, a corporate action) is a batch of its own, so it can be reverted the same way. Accounts, instruments and categories are not versioned: renaming one changes how old data reads, which is accepted. Targets are effective-dated already (5.1).

One import is one `SaveChanges`, as the database retry strategy requires.

### 4.3 Ledger and reconciliation

**Decision D4. Decided by D7: the transaction ledger is the source.** Holdings and cash on any day are the sum of transactions. What an institution reports (a positions file, a statement balance, a lot file) is kept as an **assertion** about that day.

Reconciliation compares the two for every account, holding and day that has an assertion:

| Result | Meaning | What happens |
|---|---|---|
| Matched | The ledger says what the institution says | Nothing |
| Unexplained | They differ | Shown in the preview and on the account until resolved |

A difference is resolved by importing the missing transactions, by recording a corporate action, or by an **adjustment** entry that carries a reason and is marked inferred. Nothing adjusts silently. When the real transactions arrive later, the adjustment is reverted, and the earlier view stays readable.

Where history can't be had, the ledger starts with an **opening** entry taken from the oldest assertion, and a stretch with only month-end balances becomes adjustments marked inferred.

While a difference is open, suggestions use the institution's figure: what can be traded is what it says is there.

Every cash line belongs in the ledger, everyday banking and card activity included, or cash does not reconcile. Cash includes cash equivalents (5.1): moving one in or out moves cash, whether or not the line states an amount.

Corporate actions (splits, symbol changes, mergers, spin-offs, return of capital) are transaction types, entered by a loader or by hand.

**Lots** follow the ledger: a buy or reinvestment opens one, a sale closes the lots the owner confirms. Where history is incomplete they start from a lot download. A later lot download is an assertion like any other. Lots are kept for taxable accounts.

### 4.4 Gaps

For any day, each account is **known** (a snapshot near enough), **carried** (an older snapshot, with its age shown), **closed**, or **missing**. A total that includes carried or missing accounts says so. Missing is never zero.

### 4.5 The security master

**Decision D9. Decided: the owner curates the list of securities; an import matches against it and never adds to it.** A file says what it printed, not what exists: taking each new symbol or name as a security fills the list with descriptions and with one security under several names.

- **One golden copy: the table in the app.** It is filled once from a list the owner has reviewed, uploaded into the empty table. After that it is edited only in the app. Anything local is an export of it, never a source.
- **Facts keep what was printed.** A ledger line and a holding carry the file's identifiers and name as read, and no reference to a security. Which security they mean is worked out when they are read.
- **Aliases** say what a printed value means: an identifier or a name, optionally for one institution only, pointing to a security or marked **not a security**. A change is saved as a new version, so it can be traced and undone. No fact row changes.
- **Matching is exact**, strongest first: a CUSIP or ISIN, a contract code, a ticker, then a name one institution uses for one security only. Identifiers that point to different securities do not match.
- **What does not match goes to a pending list**, one entry per distinct value: point it at a security, add a security, or mark it not a security. Its money and quantity count meanwhile; it has no category, and the view says so.
- **A name too broad to mean one security** is not remembered. Such a line is assigned by hand, by itself.

```mermaid
flowchart LR
  F["Fact row<br/>as printed"] --> M{"alias?"}
  M -->|"security"| S[Instrument]
  M -->|"not a security"| N["cash or other line"]
  M -->|"none"| P["Pending list"]
  P -->|"owner decides"| A[InstrumentAlias]
  A --> M
```

In the bundle, `symbol` is an identifier of a security or nothing, and `name` is what the file calls it. A reader puts the public identifier or the contract code in `symbol` when the file gives it anywhere, never an institution's own reference number.

**Schema change.** The reference to an instrument leaves the fact tables, the printed identifiers arrive, and aliases replace "same as". This is not additive (docs/migrations.md), and the owner has decided to make it in one release, while the portfolio tables hold no data.

### 4.6 Proving an import

A reader or import rule is trusted when its result reconciles, not when its files are accepted. Before anything changed reaches production it runs locally on the real files, and:

- for every account and every reported day, the ledger's sum equals the reported holdings and cash, or the difference is one the owner accepts;
- what was written is read table by table, not only counted.

`GET api/reconciliation` computes the comparison. Cash equivalents are cash: trading one moves nothing, moving one in or out moves cash by its units. Shares are compared from the start of the ledger; cash by its change between two reported days, and only for accounts some statement gives a balance. A line's `amount` is its cash effect, so a security moved between accounts has none.

## 5. Categories, targets and suggestions

The first version computes from reported snapshots (the newest holdings and the newest cash of each account) and does not wait for reconciliation (4.3).

### 5.1 Data

Everything here is what the owner sets by hand. No fact table changes, and the bundle does not change. The names and figures are data, so none are in this repo.

| Table | Holds |
|---|---|
| AssetCategory | parent, name, order; a tree of up to three levels |
| InstrumentWeightSet, InstrumentWeight | instrument, effective day, when saved; per leaf category a weight |
| TargetSet | effective day, when saved, whether removed, cash reserve amount |
| TargetLine | target set, category, proportion, preferred instrument (leaves only) |
| InstrumentPrice | instrument, day, price entered by hand |
| Instrument (a column) | whether it is a cash equivalent |

```mermaid
flowchart LR
  SL["Snapshot lines<br/>what is held"] --> I[Instrument]
  I --> W[InstrumentWeight] --> C[Category]
  C --- TL["TargetLine<br/>what is wanted"] --- TS[TargetSet]
```

Rules:

- One instrument's weights of one day add to 100%, so a fund can count toward several leaves. Siblings in a target set add to 100%.
- Weights and targets have two times, the effective day and when they were saved. A save adds a version and never changes one; of one day the latest saved counts, and a removal is a version too. So a mistake can be corrected, and what was recorded before stays.
- Names and cash equivalents are not versioned: an old version reads with today's. A category that weights or targets name cannot move, so that old sets still add up, nor be deleted. Every foreign key is `RESTRICT`.
- One security that files name in several ways is one instrument with several aliases (4.5).
- A cash equivalent counts as cash and takes no weights. A holding meant to be kept in a proportion is not marked so, and is classified like any other.

### 5.2 Suggestions

1. Cash = cash balances plus cash equivalents, across all accounts. The reserve comes out of it.
2. Total = everything in all accounts, less the reserve, plus any new money the owner types in.
3. Gap per leaf = target share of the total, less what all accounts hold there after look-through. A leaf's share is the product of the proportions above it.
4. Choose whole quantities to buy **in the traded account** that make the sum of squared dollar gaps over the leaves as small as the cash allows. Each leaf has a preferred instrument there.
5. Show the list, the mix before and after, and what cannot be closed and why. The suggestion is computed on request and not stored.

A holding with no weights is shown as unclassified, and **no purchase is suggested** until it has them. A price is the newest one reported or entered for the instrument; hand entry is for a preferred instrument that no account has held. The view shows each account's day and warns when the traded account is stale. There is no price feed.

**Decision D5: may a suggestion sell? Decided:** **buy only** by default, matching how trading happens today. A switch that allows sales and lists the gain each would realize comes with lots (5.3). Without sales an overweight category can stay overweight; step 5 shows it.

**Decision D6: whole shares. Decided:** suggestions are whole shares. What is held is a decimal (reinvested distributions).

A fund spread over several leaves makes step 4 a small optimization, not a subtraction. It runs on the server so it can be tested there.

**The mix view** is steps 1 to 3 without new money, computed in the browser. Each category's share is of the total, beside its target and the amount between them. Holdings without weights and cash above the reserve are rows of their own with a target of zero, so the amounts add to zero.

### 5.3 Later: loss harvesting and exposure rules

Neither is in the first version.

- A list of lots at a loss in the traded account, each with its substitute, from a **substitute group** of instruments that can replace each other. It warns when the wash sale window is touched: a recent purchase in any account, or a scheduled reinvestment the owner has marked. Suggestions never buy something sold at a loss within the window. Whether two instruments are substantially identical is the owner's call, not the app's.
- **Exposure tags** on instruments, with rules such as "nothing tagged X, except these instruments". Breaking a rule shows as a warning.

### 5.4 Positions downloads

Holdings are only as fresh as the newest file, so a reader for positions downloads comes first. It needs no change to the bundle or the tables, with two rules:

- It always states the cash balance: what the file shows as cash, money in transit included, and zero when it shows none. Holdings and cash carry their own days, so newer holdings beside an older balance would count money spent on a purchase twice. A fund that serves as cash is a holding like any other, marked a cash equivalent (5.1).
- A row it cannot place refuses the file.
- It states `holdings` only when the file lists everything held.

The preview shows what changed from the account's previous snapshot: quantities and cash that moved, holdings that appeared or went. It does not block the commit; without reconciliation the app cannot tell a trade from a misread file, and the owner can.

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
- Whether downloading the same range again later changes rows already held. It decides how much the overlap rule in 4.2 has to compare.
- How to pair a transfer when neither side names the other account.
- Whether every account can supply dated purchases for the wash sale check (5.3).
- How a block is mapped to an account in the preview, and whether a mapping is remembered.
- Whether the loaders remember which files they already read, so a new month does not read every file again.
- A ticker can be reused for another security. Whether an alias needs a range of days.
- Reverting a batch also drops events that a later batch skipped as already held (4.2). To settle before reconciliation.

## 9. Slices

1. Accounts, the security master and matching, the ledger and reconciliation, the bundle, import with preview, the current mix.
2. The positions reader, then categories and targets, then buy suggestions. This replaces the spreadsheet.
3. Lots, loss harvesting and exposure rules.
4. History import and the views over time.

The ledger is in the first slice, so history is added to the model rather than changing it.

Before slice 1 reaches production: a restore drill (CLAUDE.md, known gaps).

## 10. Open decisions

D1 to D10 are decided. Open: the questions in section 8; the CI check of the encrypted paths (a workflow change, the owner's call); the real key, whose creation, backup and restore check come before the first encrypted commit.
