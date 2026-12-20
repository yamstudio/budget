# Import bundle contract

The boundary between the loaders (`loaders/`, Python, encrypted) and the app: a loader reads one source file and writes one JSON document; the app validates it against `schema.json` and imports it. The loaders never touch a database, and the app never reads a source file.

- One document per source file. `source.sha256` and `source.reader_version` together identify it, so importing the same file again is recognizable.
- An account block names its account by the institution tag and the last four digits, nothing else: no folder, no full number. The app refuses any other property there.
- A document holds one or more account blocks. A block may carry any of `cash` (a ledger with opening and closing balance), `activity` (securities events), `holdings`, `lots` and `checks`.
- A line of the source is one record: it is in `cash.rows` or in `activity`, never both, since both become ledger entries. A brokerage statement gives its cash balances in `cash` and its lines in `activity`.
- Dates are ISO strings, amounts are strings holding the exact decimal (never a JSON number), a missing value is `null`.
- A run of nine or more digits is refused in any text, so a loader masks it and keeps the last four. A CUSIP with a correct check digit is the exception, in `action`, `symbol`, `name`, `raw` and a `detail` named `cusip`.
- `holdings`, when present, is everything held on `as_of`, so an empty list means nothing was held. A document that does not report holdings leaves it out.
- Every record says where it was read (`location`: page or null, and line or row), so a figure can be traced to its source.
- `amount` is the line's cash effect: a security moved between accounts has `null`, whatever it was worth.
- `checks` are figures the source prints next to the figure computed from its rows; a check passes when they differ by no more than `tolerance`.
- Anything specific to one institution goes in a record's `detail` (flat, scalar values). This contract does not list those keys: the app validates them where it uses them.

The samples in `samples/` are invented. `tests/WebApi.Tests/BundleSchemaTests.cs` checks that they are valid and that each kind of mistake is refused. The `institution1`, `institution2` values are placeholders; real values appear only in documents, which never go into git.
