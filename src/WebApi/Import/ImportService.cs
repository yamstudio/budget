using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Import;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum ImportOutcome
{
    /// <summary>A file not seen before.</summary>
    New,
    /// <summary>The same file and reader version, same content: nothing to do.</summary>
    AlreadyImported,
    /// <summary>The same file read by a newer reader: the current batch of that file is replaced.</summary>
    Restate,
    /// <summary>Checks, lots or nothing the app stores yet: shown, never a batch.</summary>
    NothingToStore,
    /// <summary>Not importable; the problems say why.</summary>
    Refused,
}

public sealed record AccountKey(string Institution, string Last4);

/// <summary>A holding whose quantity differs. A null side means it is not held there.</summary>
public sealed record HoldingChange(string Holding, decimal? Before, decimal? After);

/// <summary>
/// What a document says of one account that its previous snapshot did not. Holdings and cash are each compared with the newest
/// report of that part up to the document's day; the day is null for a part that was not compared. A null cash side means no change to show.
/// </summary>
public sealed record AccountChange(
    int AccountID,
    DateOnly AsOf,
    DateOnly? HoldingsComparedWith,
    IReadOnlyList<HoldingChange> Holdings,
    decimal? CashBefore,
    decimal? CashAfter
);

public sealed record ImportPreview(
    ImportOutcome Outcome,
    IReadOnlyList<string> Problems,
    IReadOnlyList<AccountKey> UnmappedAccounts,
    int EntriesToAdd,
    int EntriesAlreadyHeld,
    int EntriesRemoved,
    int SnapshotsToAdd,
    int LotsNotStored,
    int? ReplacesBatchId
)
{
    /// <summary>A commit would write a batch: the outcome allows it and every account is mapped.</summary>
    public bool CanCommit => Outcome is ImportOutcome.New or ImportOutcome.Restate && UnmappedAccounts.Count == 0;

    /// <summary>Accounts whose holdings or cash would differ from what they last reported. Only shown: it never blocks a commit.</summary>
    public IReadOnlyList<AccountChange> Changes { get; init; } = [];
}

public sealed record ImportCommit(ImportPreview Preview, int? ImportBatchID);

/// <summary>
/// Turns a bundle document into facts (docs/portfolio-design.md, 3.1 and 4.2). A document is one batch; a commit is one
/// <c>SaveChanges</c>, as the retry strategy requires. Nothing is updated in place: a restatement reverts the file's current
/// batch and writes a new one, and a document is refused whole, never stored in part.
/// </summary>
public sealed class ImportService(BudgetDbContext db, TimeProvider clock)
{
    public async Task<ImportPreview> PreviewAsync(BundleDocument document, CancellationToken ct = default) => (await PlanAsync(document, ct)).Preview;

    public async Task<ImportCommit> CommitAsync(BundleDocument document, CancellationToken ct = default)
    {
        var plan = await PlanAsync(document, ct);
        if (!plan.Preview.CanCommit)
        {
            return new ImportCommit(plan.Preview, null);
        }

        var now = clock.GetUtcNow();
        var batch = new ImportBatch
        {
            Kind = ImportBatchKind.Import,
            Sha256 = document.Source.Sha256,
            ReaderVersion = document.Source.ReaderVersion,
            ContentHash = plan.ContentHash,
            PeriodStart = plan.PeriodStart,
            PeriodEnd = plan.PeriodEnd,
            RecordedAt = now,
        };
        db.ImportBatches.Add(batch);
        if (plan.Replaces is { } replaced)
        {
            replaced.RevertedAt = now;
        }
        foreach (var entry in plan.Entries)
        {
            entry.ImportBatch = batch;
            db.LedgerEntries.Add(entry);
        }
        foreach (var snapshot in plan.Snapshots)
        {
            snapshot.ImportBatch = batch;
            db.Snapshots.Add(snapshot);
        }
        await db.SaveChangesAsync(ct);
        return new ImportCommit(plan.Preview, batch.ImportBatchID);
    }

    /// <summary>Marks a batch reverted as of now. False when it already was; the rows stay and "as known on T" still sees them before.</summary>
    public async Task<bool> RevertAsync(int importBatchId, CancellationToken ct = default)
    {
        var batch = await db.ImportBatches.SingleAsync(b => b.ImportBatchID == importBatchId, ct);
        if (batch.RevertedAt is not null)
        {
            return false;
        }
        batch.RevertedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return true;
    }

    private sealed record Plan(
        ImportPreview Preview,
        string ContentHash,
        DateOnly? PeriodStart,
        DateOnly? PeriodEnd,
        ImportBatch? Replaces,
        List<LedgerEntry> Entries,
        List<Snapshot> Snapshots
    );

    private static Plan Stop(ImportOutcome outcome, params string[] problems) =>
        new(new ImportPreview(outcome, problems, [], 0, 0, 0, 0, 0, null), "", null, null, null, [], []);

    private async Task<Plan> PlanAsync(BundleDocument document, CancellationToken ct)
    {
        var problems = BundleReader.Validate(document);
        if (problems.Count > 0)
        {
            return Stop(ImportOutcome.Refused, [.. problems]);
        }

        foreach (var check in document.Accounts.SelectMany(a => a.Checks))
        {
            if (Math.Abs(BundleReader.ToDecimal(check.Printed) - BundleReader.ToDecimal(check.Parsed)) > BundleReader.ToDecimal(check.Tolerance))
            {
                problems.Add($"a check failed: {check.What}");
            }
        }
        if (problems.Count > 0)
        {
            return Stop(ImportOutcome.Refused, [.. problems]);
        }

        var lotsNotStored = document.Accounts.Sum(a => a.Lots.Count);
        var hasFacts = document.Accounts.Any(a => a.Activity.Count > 0 || a.Holdings is not null || a.Cash is { } c && (c.Rows.Count > 0 || c.Opening is not null || c.Closing is not null));
        if (!hasFacts)
        {
            return new Plan(new ImportPreview(ImportOutcome.NothingToStore, [], [], 0, 0, 0, 0, lotsNotStored, null), "", null, null, null, [], []);
        }

        var contentHash = BundleReader.ContentHash(document);
        var periodEnd = document.Source.Period?.End is { } end ? BundleReader.ToDay(end) : (DateOnly?)null;
        var periodStart = document.Source.Period?.Start is { } start ? BundleReader.ToDay(start) : (DateOnly?)null;

        var outcome = ImportOutcome.New;
        ImportBatch? replaces = null;
        var current = await db.ImportBatches.SingleOrDefaultAsync(b => b.Sha256 == document.Source.Sha256 && b.RevertedAt == null, ct);
        if (current is not null)
        {
            if (current.ReaderVersion == document.Source.ReaderVersion)
            {
                return current.ContentHash == contentHash
                    ? new Plan(new ImportPreview(ImportOutcome.AlreadyImported, [], [], 0, 0, 0, 0, lotsNotStored, current.ImportBatchID), contentHash, periodStart, periodEnd, null, [], [])
                    : Stop(ImportOutcome.Refused, "the same file and reader version gave different content: the reader is not deterministic");
            }
            if (Version.TryParse(current.ReaderVersion, out var held) && Version.TryParse(document.Source.ReaderVersion, out var offered) && offered < held)
            {
                return Stop(ImportOutcome.Refused, "the file was read by a newer reader already; an older version does not replace it");
            }
            outcome = ImportOutcome.Restate;
            replaces = current;
        }

        var accounts = await db.Accounts.AsNoTracking().ToListAsync(ct);
        var byKey = accounts.ToDictionary(a => (a.Institution, a.Last4), a => a.AccountID);
        var unmapped = document.Accounts
            .Select(a => new AccountKey(a.Account.Institution, a.Account.Last4))
            .Where(k => !byKey.ContainsKey((k.Institution, k.Last4)))
            .Distinct()
            .ToList();

        var known = await db.Instruments.AsNoTracking().ToListAsync(ct);
        var instruments = new InstrumentResolver(known);
        var built = Build(document, byKey, instruments, out var buildProblems);
        if (buildProblems.Count > 0)
        {
            return Stop(ImportOutcome.Refused, [.. buildProblems]);
        }

        var (toAdd, held2) = await DropWhatIsHeldAsync(built.Entries, replaces?.ImportBatchID, ct);
        var removed = replaces is null ? 0 : await CountRemovedAsync(replaces.ImportBatchID, built.Entries, ct);

        var preview = new ImportPreview(outcome, [], unmapped, toAdd.Count, held2, removed, built.Snapshots.Count, lotsNotStored, replaces?.ImportBatchID)
        {
            Changes = await ChangesAsync(built.Snapshots, known, ct),
        };
        return new Plan(preview, contentHash, periodStart, periodEnd, replaces, toAdd, built.Snapshots);
    }

    private sealed record Built(List<LedgerEntry> Entries, List<Snapshot> Snapshots);

    private static Built Build(BundleDocument document, Dictionary<(string, string), int> accountIds, InstrumentResolver instruments, out List<string> problems)
    {
        problems = [];
        var entries = new List<LedgerEntry>();
        var snapshots = new List<Snapshot>();
        // By what the block says, not by id: accounts not created yet all have id 0.
        var snapshotKeys = new HashSet<(string, string, DateOnly)>();

        for (var a = 0; a < document.Accounts.Count; a++)
        {
            var block = document.Accounts[a];
            var accountId = accountIds.GetValueOrDefault((block.Account.Institution, block.Account.Last4));

            if (block.Cash is { } cash)
            {
                for (var i = 0; i < cash.Rows.Count; i++)
                {
                    var row = cash.Rows[i];
                    if (row.Date is null)
                    {
                        problems.Add($"accounts[{a}].cash.rows[{i}].date: a ledger line needs a day");
                        continue;
                    }
                    entries.Add(new LedgerEntry
                    {
                        AccountID = accountId,
                        Source = LedgerEntrySource.Cash,
                        Date = BundleReader.ToDay(row.Date),
                        Text = row.Description,
                        Amount = BundleReader.ToDecimal(row.Amount),
                        BalanceAfter = Decimal(row.BalanceAfter),
                        Page = row.Location.Page,
                        Line = row.Location.Line,
                        Detail = Detail(row.Detail),
                    });
                }
            }
            for (var i = 0; i < block.Activity.Count; i++)
            {
                var x = block.Activity[i];
                if (x.Date is null)
                {
                    problems.Add($"accounts[{a}].activity[{i}].date: a ledger line needs a day");
                    continue;
                }
                var entry = new LedgerEntry
                {
                    AccountID = accountId,
                    Source = LedgerEntrySource.Activity,
                    Date = BundleReader.ToDay(x.Date),
                    Action = x.Action,
                    Text = x.Raw,
                    Quantity = Decimal(x.Quantity),
                    Price = Decimal(x.Price),
                    Amount = Decimal(x.Amount),
                    Page = x.Location.Page,
                    Line = x.Location.Line,
                    Detail = Detail(x.Detail),
                };
                instruments.Assign(x.Symbol, x.Name, id => entry.InstrumentID = id, created => entry.Instrument = created);
                entries.Add(entry);
            }

            var hasBalances = block.Cash is { } c && (c.Opening is not null || c.Closing is not null);
            if (block.Holdings is not null || hasBalances)
            {
                var asOfText = block.AsOf ?? document.Source.Period?.End;
                if (asOfText is null)
                {
                    problems.Add($"accounts[{a}].as_of: holdings or balances need a day");
                    continue;
                }
                var asOf = BundleReader.ToDay(asOfText);
                if (!snapshotKeys.Add((block.Account.Institution, block.Account.Last4, asOf)))
                {
                    problems.Add($"accounts[{a}]: two blocks name the same account and day");
                    continue;
                }
                var snapshot = new Snapshot
                {
                    AccountID = accountId,
                    AsOf = asOf,
                    CashOpening = Decimal(block.Cash?.Opening),
                    CashClosing = Decimal(block.Cash?.Closing),
                    ReportsHoldings = block.Holdings is not null,
                };
                for (var i = 0; i < (block.Holdings?.Count ?? 0); i++)
                {
                    var h = block.Holdings![i];
                    if (h.Symbol is null && h.Name is null)
                    {
                        problems.Add($"accounts[{a}].holdings[{i}]: needs a symbol or a name");
                        continue;
                    }
                    var line = new SnapshotLine
                    {
                        Quantity = BundleReader.ToDecimal(h.Quantity),
                        Price = Decimal(h.Price),
                        Value = BundleReader.ToDecimal(h.Value),
                        Cost = Decimal(h.Cost),
                        Verified = h.Verified,
                        Page = h.Location.Page,
                        Line = h.Location.Line,
                    };
                    instruments.Assign(h.Symbol, h.Name, id => line.InstrumentID = id, created => line.Instrument = created);
                    snapshot.Lines.Add(line);
                }
                snapshots.Add(snapshot);
            }
        }
        return new Built(entries, snapshots);
    }

    /// <summary>
    /// Overlap (design 4.2): documents of one kind can repeat the same events. An entry's identity is its account, source, day,
    /// action, instrument, text and numbers; of identical entries the batch adds only as many as are not already current, and
    /// never closes one that is missing from the document. The batch being replaced does not count as held.
    /// </summary>
    private async Task<(List<LedgerEntry> ToAdd, int Held)> DropWhatIsHeldAsync(List<LedgerEntry> incoming, int? replacingBatchId, CancellationToken ct)
    {
        var mapped = incoming.Where(e => e.AccountID != 0).ToList();
        if (mapped.Count == 0)
        {
            return (incoming, 0);
        }
        var ids = mapped.Select(e => e.AccountID).Distinct().ToList();
        var from = mapped.Min(e => e.Date);
        var to = mapped.Max(e => e.Date);
        var held = await db.LedgerEntries.AsNoTracking()
            .Where(e => ids.Contains(e.AccountID) && e.Date >= from && e.Date <= to && e.ImportBatch!.RevertedAt == null && e.ImportBatchID != replacingBatchId)
            .ToListAsync(ct);
        var counts = held.GroupBy(Identity).ToDictionary(g => g.Key, g => g.Count());

        var toAdd = new List<LedgerEntry>();
        var skipped = 0;
        foreach (var entry in incoming)
        {
            if (entry.AccountID != 0 && counts.TryGetValue(Identity(entry), out var left) && left > 0)
            {
                counts[Identity(entry)] = left - 1;
                skipped++;
            }
            else
            {
                toAdd.Add(entry);
            }
        }
        return (toAdd, skipped);
    }

    private async Task<int> CountRemovedAsync(int replacedBatchId, List<LedgerEntry> incoming, CancellationToken ct)
    {
        var old = await db.LedgerEntries.AsNoTracking().Where(e => e.ImportBatchID == replacedBatchId).ToListAsync(ct);
        var counts = incoming.GroupBy(Identity).ToDictionary(g => g.Key, g => g.Count());
        var removed = 0;
        foreach (var entry in old)
        {
            if (counts.TryGetValue(Identity(entry), out var left) && left > 0)
            {
                counts[Identity(entry)] = left - 1;
            }
            else
            {
                removed++;
            }
        }
        return removed;
    }

    /// <summary>
    /// Compares each incoming snapshot with what its account reported last, up to the same day. A restatement is compared with
    /// the reading it replaces, which is still current here. An account with nothing earlier has nothing to compare.
    /// </summary>
    private async Task<List<AccountChange>> ChangesAsync(List<Snapshot> incoming, List<Instrument> known, CancellationToken ct)
    {
        var ids = incoming.Where(s => s.AccountID != 0).Select(s => s.AccountID).Distinct().ToList();
        var heads = await db.Snapshots.AsNoTracking().Current()
            .Where(s => ids.Contains(s.AccountID))
            .Select(s => new { s.SnapshotID, s.AccountID, s.AsOf, s.ImportBatchID, s.CashClosing, s.ReportsHoldings })
            .ToListAsync(ct);
        var names = known.ToDictionary(i => i.InstrumentID, i => i.Symbol ?? i.Name!);

        var changes = new List<AccountChange>();
        foreach (var snapshot in incoming.Where(s => s.AccountID != 0).OrderBy(s => s.AccountID).ThenBy(s => s.AsOf))
        {
            var earlier = heads.Where(h => h.AccountID == snapshot.AccountID && h.AsOf <= snapshot.AsOf)
                .OrderByDescending(h => h.AsOf).ThenByDescending(h => h.ImportBatchID)
                .ToList();

            DateOnly? comparedWith = null;
            var holdings = new List<HoldingChange>();
            if (snapshot.ReportsHoldings && earlier.FirstOrDefault(h => h.ReportsHoldings) is { } held)
            {
                comparedWith = held.AsOf;
                var before = (await db.Snapshots.AsNoTracking().Where(s => s.SnapshotID == held.SnapshotID).SelectMany(s => s.Lines).ToListAsync(ct))
                    .GroupBy(l => names[l.InstrumentID])
                    .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
                var after = snapshot.Lines
                    .GroupBy(l => l.Instrument is { } made ? made.Symbol ?? made.Name! : names[l.InstrumentID])
                    .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
                holdings.AddRange(before.Keys.Union(after.Keys).Order(StringComparer.Ordinal)
                    .Select(k => new HoldingChange(k, before.TryGetValue(k, out var b) ? b : null, after.TryGetValue(k, out var a) ? a : null))
                    .Where(c => c.Before != c.After));
            }

            var balance = snapshot.CashClosing is null ? null : earlier.FirstOrDefault(h => h.CashClosing is not null)?.CashClosing;
            var cashMoved = balance is not null && balance != snapshot.CashClosing;
            if (holdings.Count > 0 || cashMoved)
            {
                changes.Add(new AccountChange(snapshot.AccountID, snapshot.AsOf, comparedWith, holdings, cashMoved ? balance : null, cashMoved ? snapshot.CashClosing : null));
            }
        }
        return changes;
    }

    // An instrument still to be created has no id yet: -1 keeps it from matching a held entry that has none (0).
    private static (int, LedgerEntrySource, DateOnly, string?, int, string, decimal?, decimal?, decimal?) Identity(LedgerEntry e) =>
        (e.AccountID, e.Source, e.Date, e.Action, e.InstrumentID ?? (e.Instrument is null ? 0 : -1), e.Text, e.Quantity, e.Price, e.Amount);

    private static decimal? Decimal(string? value) => value is null ? null : BundleReader.ToDecimal(value);

    private static string? Detail(Dictionary<string, System.Text.Json.JsonElement>? detail) =>
        detail is { Count: > 0 } ? System.Text.Json.JsonSerializer.Serialize(detail) : null;

    /// <summary>Finds an instrument by symbol (or by name when it has none), or makes one object per new instrument so a document names it once.</summary>
    private sealed class InstrumentResolver(List<Instrument> known)
    {
        private readonly Dictionary<string, Instrument> bySymbol = known.Where(i => i.Symbol is not null).ToDictionary(i => i.Symbol!);
        private readonly Dictionary<string, Instrument> byName = known.Where(i => i.Symbol is null && i.Name is not null).ToDictionary(i => i.Name!);
        private readonly Dictionary<string, Instrument> created = [];

        public void Assign(string? symbol, string? name, Action<int> existing, Action<Instrument> made)
        {
            symbol = symbol?.Trim();
            name = name?.Trim();
            if (string.IsNullOrEmpty(symbol) && string.IsNullOrEmpty(name))
            {
                return;
            }
            var key = string.IsNullOrEmpty(symbol) ? "n:" + name : "s:" + symbol;
            var map = string.IsNullOrEmpty(symbol) ? byName : bySymbol;
            var lookup = string.IsNullOrEmpty(symbol) ? name! : symbol;
            if (map.TryGetValue(lookup, out var found))
            {
                existing(found.InstrumentID);
            }
            else
            {
                if (!created.TryGetValue(key, out var instrument))
                {
                    instrument = new Instrument { Symbol = string.IsNullOrEmpty(symbol) ? null : symbol, Name = string.IsNullOrEmpty(name) ? null : name };
                    created[key] = instrument;
                }
                made(instrument);
            }
        }
    }
}
