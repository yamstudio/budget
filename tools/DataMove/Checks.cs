using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace YamStudio.Belfast.DataMove;

/// <summary>
/// The SQL around the data-only dump that is loaded on the platform: <see cref="Before"/>, the dump, <see cref="After"/>, as one
/// script and one transaction. A failed check raises a code of its own and no text, so nothing about the data is printed.
/// Everything is schema-qualified: the dump empties search_path.
/// </summary>
public static partial class Checks
{
    public const string NotEmpty = "BM001";
    public const string TotalsDiffer = "BM002";
    public const string SequenceBehind = "BM003";
    public const string SchemaDiffers = "BM004";

    /// <summary>The line psql prints only once the transaction has committed.</summary>
    public const string Committed = "datamove-committed";

    private static readonly (string Table, string Id)[] Tables =
    [
        ("ExpenseCategory", "ExpenseCategoryID"), ("IncomeCategory", "IncomeCategoryID"), ("IncomeSource", "IncomeSourceID"),
        ("PaymentMethod", "PaymentMethodID"), ("Vendor", "VendorID"), ("Expense", "ExpenseID"), ("Income", "IncomeID"), ("Budget", "BudgetID"),
    ];

    private static readonly (string Table, string Date, string Category)[] SummedTables =
        [("Expense", "Date", "ExpenseCategoryID"), ("Income", "Date", "IncomeCategoryID"), ("Budget", "Month", "ExpenseCategoryID")];

    [GeneratedRegex(@"\A(count:[A-Za-z]+|sum:[A-Za-z]+:(month:\d{4}-\d{2}|category:\d+))\z")]
    private static partial Regex TotalKey();

    [GeneratedRegex(@"\A\w+\z")]
    private static partial Regex MigrationId();

    /// <summary>
    /// Opens the transaction, requires the expected schema and empty tables, and records the totals the SOURCE database reported.
    /// The COMMIT is in <see cref="After"/>, so a script cut short commits nothing.
    /// </summary>
    public static string Before(ExportData data, IEnumerable<string> migrations)
    {
        var ids = migrations.Order(StringComparer.Ordinal).ToList();
        if (ids.Count == 0 || !ids.All(MigrationId().IsMatch)) throw new InvalidOperationException("Unexpected migration ids.");
        if (data.SourceTotals.Count == 0 || !data.SourceTotals.Keys.All(TotalKey().IsMatch)) throw new InvalidOperationException("The export file's totals are not usable.");

        var sql = new StringBuilder();
        sql.AppendLine("BEGIN;");
        sql.AppendLine($"""
            DO $$ BEGIN
              IF (SELECT string_agg("MigrationId", ',' ORDER BY "MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory") IS DISTINCT FROM '{string.Join(',', ids)}' THEN
                RAISE EXCEPTION USING ERRCODE = '{SchemaDiffers}';
              END IF;
            END $$;
            """);
        sql.AppendLine($"LOCK TABLE {string.Join(", ", Tables.Select(t => $"public.\"{t.Table}\""))} IN EXCLUSIVE MODE;");
        sql.AppendLine($"""
            DO $$ BEGIN
              IF {string.Join(" OR ", Tables.Select(t => $"EXISTS (SELECT 1 FROM public.\"{t.Table}\")"))} THEN
                RAISE EXCEPTION USING ERRCODE = '{NotEmpty}';
              END IF;
            END $$;
            """);
        sql.AppendLine("CREATE TEMPORARY TABLE datamove_expected (key text PRIMARY KEY, value numeric NOT NULL) ON COMMIT DROP;");
        sql.AppendLine("INSERT INTO pg_temp.datamove_expected (key, value) VALUES");
        sql.AppendLine(string.Join(",\n", data.SourceTotals.Select(t => $"  ('{t.Key}', {t.Value.ToString(CultureInfo.InvariantCulture)})")) + ";");
        return sql.ToString();
    }

    /// <summary>Compares the loaded rows with the recorded totals, checks that new ids will not collide, and commits.</summary>
    public static string After()
    {
        var actual = Tables.Select(t => $"SELECT 'count:{t.Table}' AS key, count(*)::numeric AS value FROM public.\"{t.Table}\"")
            .Concat(SummedTables.Select(t => $"SELECT 'sum:{t.Table}:month:' || to_char(\"{t.Date}\", 'YYYY-MM'), sum(\"Amount\") FROM public.\"{t.Table}\" GROUP BY 1"))
            .Concat(SummedTables.Select(t => $"SELECT 'sum:{t.Table}:category:' || \"{t.Category}\"::text, sum(\"Amount\") FROM public.\"{t.Table}\" GROUP BY 1"));
        var sequences = string.Join("\n", Tables.Select(t => $"""
              EXECUTE format('SELECT CASE WHEN is_called THEN last_value + 1 ELSE last_value END FROM %s', pg_get_serial_sequence('public."{t.Table}"', '{t.Id}')) INTO next_id;
              IF next_id <= (SELECT coalesce(max("{t.Id}"), 0) FROM public."{t.Table}") THEN
                RAISE EXCEPTION USING ERRCODE = '{SequenceBehind}';
              END IF;
            """));
        return $"""
            DO $$ BEGIN
              IF EXISTS (
                SELECT 1 FROM pg_temp.datamove_expected AS expected
                FULL JOIN (
                  {string.Join("\n      UNION ALL ", actual)}
                ) AS actual USING (key)
                WHERE expected.value IS DISTINCT FROM actual.value
              ) THEN
                RAISE EXCEPTION USING ERRCODE = '{TotalsDiffer}';
              END IF;
            END $$;
            DO $$ DECLARE next_id bigint; BEGIN
            {sequences}
            END $$;
            COMMIT;
            \echo {Committed}

            """;
    }
}
