using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>What the portfolio tables guarantee on their own (docs/portfolio-design.md, 4.1 and 4.2), whatever code writes to them.</summary>
public class PortfolioSchemaTests(ApiFixture api) : ApiTestBase(api)
{
    private static string Hash() => Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");

    private static ImportBatch NewBatch(string? sha = null) => new()
    {
        Kind = ImportBatchKind.Import,
        Sha256 = sha ?? Hash(),
        ReaderVersion = "1",
        ContentHash = Hash(),
        RecordedAt = DateTimeOffset.UtcNow,
    };

    private BudgetDbContext NewDb() => Services.CreateScope().ServiceProvider.GetRequiredService<BudgetDbContext>();

    [Fact]
    public async Task The_same_file_cannot_be_current_twice()
    {
        var db = NewDb();
        var sha = Hash();
        db.ImportBatches.Add(NewBatch(sha));
        await db.SaveChangesAsync();

        db.ImportBatches.Add(NewBatch(sha));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_reverted_batch_leaves_room_for_its_restatement()
    {
        var db = NewDb();
        var sha = Hash();
        var first = NewBatch(sha);
        db.ImportBatches.Add(first);
        await db.SaveChangesAsync();

        first.RevertedAt = DateTimeOffset.UtcNow;
        db.ImportBatches.Add(NewBatch(sha));
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.ImportBatches.CountAsync(b => b.Sha256 == sha));
        Assert.True(await db.ImportBatches.Where(b => b.Sha256 == sha).MaxAsync(b => b.ImportBatchID) > first.ImportBatchID);
    }

    [Fact]
    public async Task An_import_batch_needs_its_hash_and_reader_version()
    {
        var db = NewDb();
        db.ImportBatches.Add(new ImportBatch { Kind = ImportBatchKind.Import, RecordedAt = DateTimeOffset.UtcNow });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_manual_batch_needs_no_source_and_several_can_be_current()
    {
        var db = NewDb();
        db.ImportBatches.AddRange(
            new ImportBatch { Kind = ImportBatchKind.Manual, RecordedAt = DateTimeOffset.UtcNow },
            new ImportBatch { Kind = ImportBatchKind.Manual, RecordedAt = DateTimeOffset.UtcNow }
        );
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task A_batch_cannot_be_reverted_before_it_was_recorded()
    {
        var db = NewDb();
        var batch = NewBatch();
        batch.RevertedAt = batch.RecordedAt.AddMinutes(-1);
        db.ImportBatches.Add(batch);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task An_account_is_unique_by_institution_and_last_four_digits()
    {
        var db = NewDb();
        var institution = "inst" + Guid.NewGuid().ToString("N")[..8];
        db.Accounts.Add(new Account { Institution = institution, Last4 = "0001", DisplayName = "a" });
        await db.SaveChangesAsync();

        db.Accounts.Add(new Account { Institution = institution, Last4 = "0001", DisplayName = "b" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task An_account_cannot_close_before_it_opened()
    {
        var db = NewDb();
        db.Accounts.Add(new Account
        {
            Institution = "inst" + Guid.NewGuid().ToString("N")[..8],
            Last4 = "0002",
            DisplayName = "a",
            Opened = new DateOnly(2020, 5, 1),
            Closed = new DateOnly(2020, 4, 1),
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_holding_line_needs_a_symbol_or_a_name_and_a_symbol_is_unique_in_the_master()
    {
        var db = NewDb();
        db.Snapshots.Add(new Snapshot
        {
            ImportBatch = NewBatch(),
            Account = new Account { Institution = "inst" + Guid.NewGuid().ToString("N")[..8], Last4 = "0005", DisplayName = "a" },
            AsOf = new DateOnly(2020, 1, 31),
            Lines = [new SnapshotLine { Quantity = 1, Value = 1 }],
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        var db2 = NewDb();
        var symbol = "S" + Guid.NewGuid().ToString("N")[..8];
        db2.Instruments.AddRange(new Instrument { Name = "no symbol one" }, new Instrument { Name = "no symbol two" }, new Instrument { Name = "with symbol", Symbol = symbol });
        await db2.SaveChangesAsync();

        db2.Instruments.Add(new Instrument { Name = "same symbol", Symbol = symbol });
        await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
    }

    [Fact]
    public async Task A_ledger_entry_keeps_every_digit_it_was_given_and_its_batch_cannot_be_deleted()
    {
        var db = NewDb();
        var batch = NewBatch();
        var account = new Account { Institution = "inst" + Guid.NewGuid().ToString("N")[..8], Last4 = "0003", DisplayName = "a" };
        db.LedgerEntries.Add(new LedgerEntry
        {
            ImportBatch = batch,
            Account = account,
            Source = LedgerEntrySource.Activity,
            Date = new DateOnly(2020, 1, 2),
            Text = "invented line",
            Quantity = 0.123456789m,
            Price = 10.1234m,
            Amount = -1.2345678m,
        });
        await db.SaveChangesAsync();

        var read = await NewDb().LedgerEntries.SingleAsync(e => e.ImportBatchID == batch.ImportBatchID);
        Assert.Equal(0.123456789m, read.Quantity);
        Assert.Equal(10.1234m, read.Price);
        Assert.Equal(-1.2345678m, read.Amount);

        var db2 = NewDb();
        db2.Remove(new ImportBatch { ImportBatchID = batch.ImportBatchID });
        await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
    }

    [Fact]
    public async Task A_snapshot_with_its_lines_round_trips_and_is_unique_per_batch_account_and_day()
    {
        var db = NewDb();
        var batch = NewBatch();
        var account = new Account { Institution = "inst" + Guid.NewGuid().ToString("N")[..8], Last4 = "0004", DisplayName = "a" };
        var snapshot = new Snapshot
        {
            ImportBatch = batch,
            Account = account,
            AsOf = new DateOnly(2020, 1, 31),
            CashClosing = 12.5m,
            Lines = [new SnapshotLine { Symbol = "S" + Guid.NewGuid().ToString("N")[..8], Quantity = 2.5m, Price = 4m, Value = 10m, Verified = true }],
        };
        db.Snapshots.Add(snapshot);
        await db.SaveChangesAsync();

        var read = await NewDb().Snapshots.Include(s => s.Lines).SingleAsync(s => s.SnapshotID == snapshot.SnapshotID);
        Assert.Single(read.Lines);
        Assert.Equal(12.5m, read.CashClosing);

        var db2 = NewDb();
        db2.Snapshots.Add(new Snapshot { ImportBatchID = batch.ImportBatchID, AccountID = account.AccountID, AsOf = new DateOnly(2020, 1, 31) });
        await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
    }
}
