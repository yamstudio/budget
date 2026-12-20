using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Import;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>The import core (docs/portfolio-design.md, 3.1, 3.2 and 4.2) against the real database, with invented documents.</summary>
public class ImportServiceTests(ApiFixture api) : ApiTestBase(api)
{
    private sealed class Clock(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly Clock clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    private BudgetDbContext NewDb() => Services.CreateScope().ServiceProvider.GetRequiredService<BudgetDbContext>();

    private ImportService Service() => new(NewDb(), clock);

    private static string Hash() => Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");

    private async Task<string> NewAccountAsync(string last4 = "0001")
    {
        var institution = "inst" + Guid.NewGuid().ToString("N")[..8];
        var db = NewDb();
        db.Accounts.Add(new Account { Institution = institution, Last4 = last4, DisplayName = "invented" });
        await db.SaveChangesAsync();
        return institution;
    }

    private static BundleCashRow Row(string day, string amount, string text, int line = 1) =>
        new() { Date = day, Amount = amount, BalanceAfter = null, Description = text, Location = new BundleLocation { Page = 1, Line = line } };

    private static BundleActivity Trade(string day, string text, string symbol = "EXF", string quantity = "2", string amount = "-20.00", int line = 1) =>
        new()
        {
            Date = day,
            Action = "Buy",
            Symbol = symbol,
            Name = "Example Fund",
            Quantity = quantity,
            Price = "10",
            Amount = amount,
            Raw = text,
            Location = new BundleLocation { Page = 1, Line = line },
        };

    private static BundleDocument Doc(string institution, string? sha = null, string version = "1", List<BundleCashRow>? rows = null, List<BundleActivity>? activity = null,
        List<BundleHolding>? holdings = null, string? closing = null, List<BundleCheck>? checks = null, string last4 = "0001", string end = "2020-03-31") =>
        new()
        {
            SchemaVersion = 1,
            Source = new BundleSource { Sha256 = sha ?? Hash(), ReaderVersion = version, Period = new BundlePeriod { Start = null, End = end } },
            Accounts =
            [
                new BundleAccountBlock
                {
                    Account = new BundleAccountRef { Institution = institution, Last4 = last4 },
                    AsOf = end,
                    Cash = rows is null && closing is null ? null : new BundleCash { Opening = null, Closing = closing, Rows = rows ?? [] },
                    Activity = activity ?? [],
                    Holdings = holdings,
                    Checks = checks ?? [],
                },
            ],
        };

    private async Task<List<LedgerEntry>> CurrentEntriesAsync(string institution)
    {
        var db = NewDb();
        var id = (await db.Accounts.SingleAsync(a => a.Institution == institution)).AccountID;
        return await db.LedgerEntries.Where(e => e.AccountID == id).Current().OrderBy(e => e.Date).ThenBy(e => e.Text).ThenBy(e => e.Line).ToListAsync();
    }

    [Fact]
    public async Task A_new_document_becomes_a_batch_with_its_entries_and_snapshot()
    {
        var inst = await NewAccountAsync();
        var doc = Doc(inst, rows: [Row("2020-03-04", "-21.00", "invented debit")], activity: [Trade("2020-03-05", "BOUGHT 2 EXF")], closing: "979.00");

        var preview = await Service().PreviewAsync(doc);
        Assert.Equal(ImportOutcome.New, preview.Outcome);
        Assert.Equal((2, 0, 1), (preview.EntriesToAdd, preview.EntriesAlreadyHeld, preview.SnapshotsToAdd));

        var commit = await Service().CommitAsync(doc);
        Assert.NotNull(commit.ImportBatchID);
        var entries = await CurrentEntriesAsync(inst);
        Assert.Equal(2, entries.Count);
        Assert.Equal(-21.00m, entries[0].Amount);
        Assert.Equal(LedgerEntrySource.Activity, entries[1].Source);
        Assert.Equal(("EXF", "Example Fund"), (entries[1].Symbol, entries[1].Name));
        // An import never adds to the security master.
        Assert.False(await NewDb().Instruments.AnyAsync(i => i.Symbol == "EXF"));
        var batch = await NewDb().ImportBatches.SingleAsync(b => b.ImportBatchID == commit.ImportBatchID);
        Assert.Equal(clock.Now, batch.RecordedAt);
        Assert.Equal(979.00m, (await NewDb().Snapshots.SingleAsync(s => s.ImportBatchID == batch.ImportBatchID)).CashClosing);
    }

    [Fact]
    public async Task A_preview_stores_nothing()
    {
        var inst = await NewAccountAsync();
        await Service().PreviewAsync(Doc(inst, rows: [Row("2020-03-04", "-1.00", "x")]));
        Assert.Empty(await CurrentEntriesAsync(inst));
    }

    [Fact]
    public async Task An_account_that_is_not_mapped_is_named_and_blocks_the_commit()
    {
        var doc = Doc("inst" + Guid.NewGuid().ToString("N")[..8], rows: [Row("2020-03-04", "-1.00", "x")], last4: "9999");

        var commit = await Service().CommitAsync(doc);

        Assert.Null(commit.ImportBatchID);
        Assert.False(commit.Preview.CanCommit);
        Assert.Equal("9999", Assert.Single(commit.Preview.UnmappedAccounts).Last4);
        Assert.False(await NewDb().ImportBatches.AnyAsync(b => b.Sha256 == doc.Source.Sha256));
    }

    [Fact]
    public async Task The_same_document_again_is_already_imported_and_adds_nothing()
    {
        var inst = await NewAccountAsync();
        var doc = Doc(inst, rows: [Row("2020-03-04", "-1.00", "x")]);
        await Service().CommitAsync(doc);

        var again = await Service().CommitAsync(doc);

        Assert.Equal(ImportOutcome.AlreadyImported, again.Preview.Outcome);
        Assert.Null(again.ImportBatchID);
        Assert.Single(await CurrentEntriesAsync(inst));
    }

    [Fact]
    public async Task The_same_file_and_version_with_other_content_is_refused()
    {
        var inst = await NewAccountAsync();
        var sha = Hash();
        await Service().CommitAsync(Doc(inst, sha, rows: [Row("2020-03-04", "-1.00", "x")]));

        var other = await Service().CommitAsync(Doc(inst, sha, rows: [Row("2020-03-04", "-2.00", "x")]));

        Assert.Equal(ImportOutcome.Refused, other.Preview.Outcome);
        Assert.Contains("not deterministic", Assert.Single(other.Preview.Problems));
    }

    [Fact]
    public async Task A_newer_reader_restates_the_file_and_the_old_batch_stays_readable()
    {
        var inst = await NewAccountAsync();
        var sha = Hash();
        var first = await Service().CommitAsync(Doc(inst, sha, "1.0", rows: [Row("2020-03-04", "-1.00", "old reading")]));
        var before = clock.Now;
        clock.Now = before.AddHours(1);

        var preview = await Service().PreviewAsync(Doc(inst, sha, "1.1", rows: [Row("2020-03-04", "-1.00", "old reading"), Row("2020-03-05", "-3.00", "new line", 2)]));
        Assert.Equal(ImportOutcome.Restate, preview.Outcome);
        Assert.Equal(first.ImportBatchID, preview.ReplacesBatchId);
        Assert.Equal((2, 0), (preview.EntriesToAdd, preview.EntriesRemoved));

        var second = await Service().CommitAsync(Doc(inst, sha, "1.1", rows: [Row("2020-03-04", "-1.00", "old reading"), Row("2020-03-05", "-3.00", "new line", 2)]));

        Assert.Equal(2, (await CurrentEntriesAsync(inst)).Count);
        var db = NewDb();
        Assert.Equal(clock.Now, (await db.ImportBatches.SingleAsync(b => b.ImportBatchID == first.ImportBatchID)).RevertedAt);
        Assert.NotEqual(first.ImportBatchID, second.ImportBatchID);
        var account = (await db.Accounts.SingleAsync(a => a.Institution == inst)).AccountID;
        Assert.Single(await db.LedgerEntries.Where(e => e.AccountID == account).KnownOn(before.AddMinutes(1)).ToListAsync());
        Assert.Equal(2, await db.LedgerEntries.Where(e => e.AccountID == account).KnownOn(clock.Now).CountAsync());
    }

    private static BundleHolding Held(string symbol, string quantity, int line = 1) =>
        new() { Symbol = symbol, Name = symbol + " fund", Quantity = quantity, Price = "1", Value = quantity, Cost = null, Verified = true, Location = new BundleLocation { Page = null, Line = line } };

    [Fact]
    public async Task A_preview_shows_what_moved_since_the_previous_snapshot()
    {
        var inst = await NewAccountAsync();
        var (stays, grows, goes, comes) = (Guid.NewGuid().ToString("N")[..8], Guid.NewGuid().ToString("N")[..8], Guid.NewGuid().ToString("N")[..8], Guid.NewGuid().ToString("N")[..8]);
        var first = Doc(inst, closing: "5.00", holdings: [Held(stays, "1"), Held(grows, "100"), Held(goes, "3", 2)], end: "2020-03-31");
        Assert.Empty((await Service().PreviewAsync(first)).Changes);
        await Service().CommitAsync(first);

        var preview = await Service().PreviewAsync(Doc(inst, closing: "0", holdings: [Held(stays, "1.000"), Held(grows, "120"), Held(comes, "7", 2)], end: "2020-04-30"));

        var change = Assert.Single(preview.Changes);
        Assert.Equal((new DateOnly(2020, 4, 30), new DateOnly(2020, 3, 31)), (change.AsOf, change.HoldingsComparedWith));
        Assert.Equal((5m, 0m), (change.CashBefore, change.CashAfter));
        Assert.Equal(
            new[] { new HoldingChange(comes, null, 7m), new HoldingChange(goes, 3m, null), new HoldingChange(grows, 100m, 120m) }.OrderBy(c => c.Holding, StringComparer.Ordinal),
            change.Holdings);
        Assert.True(preview.CanCommit);
    }

    [Fact]
    public async Task A_preview_compares_with_no_later_snapshot_and_shows_nothing_when_nothing_moved()
    {
        var inst = await NewAccountAsync();
        var symbol = Guid.NewGuid().ToString("N")[..8];
        await Service().CommitAsync(Doc(inst, closing: "5.00", holdings: [Held(symbol, "2")], end: "2020-03-31"));

        Assert.Empty((await Service().PreviewAsync(Doc(inst, closing: "5", holdings: [Held(symbol, "2")], end: "2020-04-30"))).Changes);
        Assert.Empty((await Service().PreviewAsync(Doc(inst, closing: "9", holdings: [Held(symbol, "8")], end: "2020-02-29"))).Changes);
    }

    [Fact]
    public async Task An_older_reader_does_not_replace_a_newer_one()
    {
        var inst = await NewAccountAsync();
        var sha = Hash();
        await Service().CommitAsync(Doc(inst, sha, "2.0", rows: [Row("2020-03-04", "-1.00", "x")]));

        var older = await Service().CommitAsync(Doc(inst, sha, "1.0", rows: [Row("2020-03-04", "-1.00", "x")]));

        Assert.Equal(ImportOutcome.Refused, older.Preview.Outcome);
        Assert.Single(await CurrentEntriesAsync(inst));
    }

    [Fact]
    public async Task Overlapping_documents_add_only_what_is_not_held_and_identical_entries_are_counted()
    {
        var inst = await NewAccountAsync();
        await Service().CommitAsync(Doc(inst, rows: [Row("2020-03-04", "-1.00", "a"), Row("2020-03-05", "-2.00", "b", 2)]));

        var second = await Service().CommitAsync(Doc(inst, rows: [Row("2020-03-05", "-2.00", "b", 2), Row("2020-03-06", "-3.00", "c", 3)]));
        Assert.Equal((1, 1), (second.Preview.EntriesToAdd, second.Preview.EntriesAlreadyHeld));
        Assert.Equal(3, (await CurrentEntriesAsync(inst)).Count);

        // two identical trades on one day are two entries; a later file that shows three adds the third
        await Service().CommitAsync(Doc(inst, activity: [Trade("2020-03-10", "same", line: 1), Trade("2020-03-10", "same", line: 2)]));
        var third = await Service().CommitAsync(Doc(inst, activity: [Trade("2020-03-10", "same", line: 1), Trade("2020-03-10", "same", line: 2), Trade("2020-03-10", "same", line: 3)]));
        Assert.Equal((1, 2), (third.Preview.EntriesToAdd, third.Preview.EntriesAlreadyHeld));
        Assert.Equal(3, (await CurrentEntriesAsync(inst)).Count(e => e.Source == LedgerEntrySource.Activity));
    }

    [Fact]
    public async Task A_document_that_fails_a_check_or_has_a_bad_value_is_refused_whole()
    {
        var inst = await NewAccountAsync();
        var failing = Doc(inst, rows: [Row("2020-03-04", "-1.00", "x")], checks: [new BundleCheck { What = "opening plus lines is closing", Printed = "10.00", Parsed = "9.00", Tolerance = "0.01" }]);
        var noDay = Doc(inst, rows: [Row("2020-03-04", "-1.00", "x"), new BundleCashRow { Date = null, Amount = "-1.00", BalanceAfter = null, Description = "y", Location = new BundleLocation { Page = 1, Line = 2 } }]);
        var digits = Doc(inst, rows: [Row("2020-03-04", "-1.00", "paid 12345678901 today")]);
        var long11 = Doc(inst, rows: [Row("2020-03-04", "-0.12345678901", "x")]);

        foreach (var doc in new[] { failing, noDay, digits, long11 })
        {
            var commit = await Service().CommitAsync(doc);
            Assert.Equal(ImportOutcome.Refused, commit.Preview.Outcome);
            Assert.Null(commit.ImportBatchID);
        }
        Assert.Empty(await CurrentEntriesAsync(inst));
        var problems = (await Service().PreviewAsync(digits)).Problems;
        Assert.DoesNotContain(problems, p => p.Contains("12345678901"));
        Assert.Contains("accounts[0].cash.rows[0].description", Assert.Single(problems));
    }

    [Fact]
    public async Task A_document_with_only_checks_or_lots_is_shown_and_never_stored()
    {
        var inst = await NewAccountAsync();
        var passing = new BundleCheck { What = "sum equals total", Printed = "5.00", Parsed = "5.00", Tolerance = "0" };
        var checksOnly = Doc(inst, checks: [passing]);

        var preview = await Service().CommitAsync(checksOnly);

        Assert.Equal(ImportOutcome.NothingToStore, preview.Preview.Outcome);
        Assert.Null(preview.ImportBatchID);
        Assert.False(await NewDb().ImportBatches.AnyAsync(b => b.Sha256 == checksOnly.Source.Sha256));
    }

    [Fact]
    public async Task Reverting_a_batch_removes_its_rows_from_the_current_view_and_lets_the_file_be_imported_again()
    {
        var inst = await NewAccountAsync();
        var doc = Doc(inst, rows: [Row("2020-03-04", "-1.00", "x")]);
        var first = await Service().CommitAsync(doc);
        clock.Now = clock.Now.AddMinutes(5);

        Assert.True(await Service().RevertAsync(first.ImportBatchID!.Value));
        Assert.False(await Service().RevertAsync(first.ImportBatchID.Value));
        Assert.Empty(await CurrentEntriesAsync(inst));
        Assert.Equal(1, await NewDb().LedgerEntries.CountAsync(e => e.ImportBatchID == first.ImportBatchID));

        var again = await Service().CommitAsync(doc);
        Assert.Equal(ImportOutcome.New, again.Preview.Outcome);
        Assert.Single(await CurrentEntriesAsync(inst));
    }

    [Fact]
    public async Task Importing_the_same_documents_in_any_order_gives_the_same_ledger()
    {
        var statementA = Doc("x", rows: [Row("2020-01-10", "-1.00", "a"), Row("2020-01-20", "-2.00", "b", 2)], end: "2020-01-31");
        var statementB = Doc("x", rows: [Row("2020-02-05", "-3.00", "c"), Row("2020-01-20", "-2.00", "b", 2)], end: "2020-02-29");
        var export = Doc("x", activity: [Trade("2020-02-06", "t1"), Trade("2020-02-06", "t1", line: 2), Trade("2020-02-07", "t2", "OTH", "1", "-5.00", 3)], end: "2020-02-29");
        var documents = new[] { statementA, statementB, export };
        var orders = new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };

        var results = new List<string>();
        foreach (var order in orders)
        {
            var inst = await NewAccountAsync();
            foreach (var i in order)
            {
                var copy = documents[i] with
                {
                    Source = documents[i].Source with { Sha256 = Hash() },
                    Accounts = [documents[i].Accounts[0] with { Account = new BundleAccountRef { Institution = inst, Last4 = "0001" } }],
                };
                await Service().CommitAsync(copy);
            }
            var entries = await CurrentEntriesAsync(inst);
            results.Add(string.Join("|", entries.Select(e => $"{e.Date}/{e.Source}/{e.Text}/{e.Amount}").OrderBy(x => x, StringComparer.Ordinal)));
        }

        Assert.Equal(6, results.Count);
        Assert.All(results, r => Assert.Equal(results[0], r));
        Assert.Equal(6, results[0].Split('|').Length); // a, b, c, t1, t1, t2: the overlap of b counted once
    }

    [Theory]
    [InlineData("cash-statement")]
    [InlineData("brokerage-statement")]
    [InlineData("export")]
    public void The_invented_samples_of_the_contract_bind_to_the_request_records(string name)
    {
        var (document, problems) = BundleReader.Read(File.ReadAllText(SamplePath(name)));
        Assert.Empty(problems);
        Assert.NotNull(document);
    }

    [Fact]
    public void An_unknown_property_or_a_number_where_a_string_belongs_is_refused_without_echoing_the_value()
    {
        var json = File.ReadAllText(SamplePath("cash-statement"));

        var (extra, extraProblems) = BundleReader.Read(Changed(json, "\"schema_version\": 1,", "\"schema_version\": 1, \"note\": \"secret-value\","));
        Assert.Null(extra);
        Assert.DoesNotContain("secret-value", string.Join(" ", extraProblems));

        var (number, _) = BundleReader.Read(Changed(json, "\"amount\": \"-25.00\"", "\"amount\": -25.00"));
        Assert.Null(number);

        var (folder, _) = BundleReader.Read(Changed(json, "\"last4\": \"1234\"", "\"last4\": \"1234\", \"folder\": null"));
        Assert.Null(folder);
    }

    private static string Changed(string json, string from, string to)
    {
        Assert.Contains(from, json);
        return json.Replace(from, to);
    }

    private static string SamplePath(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "docs", "bundle", "schema.json")))
        {
            dir = dir.Parent;
        }
        return Path.Combine(dir!.FullName, "docs", "bundle", "samples", name + ".json");
    }
}
