using Microsoft.Data.SqlClient;

namespace YamStudio.Belfast.DataMove;

/// <summary>Reads the SQL Server database, read-only: SELECTs only. Its totals come from SQL aggregates, independent of the rows read.</summary>
public static class SourceReader
{
    /// <summary>Real databases are refused unless the operator sets DATAMOVE_ALLOW_REMOTE_SOURCE=1 (the owner's say-so).</summary>
    public static void EnsureAllowed(string connectionString)
    {
        var host = new SqlConnectionStringBuilder(connectionString).DataSource.Split(',')[0].Trim();
        if (host.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase)) host = host[4..];
        var local = host is "localhost" or "127.0.0.1" or "::1" or "(local)" or ".";
        if (!local && Environment.GetEnvironmentVariable("DATAMOVE_ALLOW_REMOTE_SOURCE") != "1")
        {
            throw new InvalidOperationException("Refusing to read a non-local source. Only with the owner's explicit say-so: set DATAMOVE_ALLOW_REMOTE_SOURCE=1.");
        }
    }

    public static async Task<ExportData> ReadAsync(string connectionString)
    {
        EnsureAllowed(connectionString);
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        // One transaction for rows and totals, so nothing changes between them (read locks only; nothing is written).
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);

        var data = new ExportData(
            await QueryAsync(connection, transaction, "SELECT ExpenseCategoryID, DisplayName, Description, Necessity FROM ExpenseCategory ORDER BY ExpenseCategoryID",
                r => new ExpenseCategoryRow(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3))),
            await LookupAsync(connection, transaction, "IncomeCategory"),
            await LookupAsync(connection, transaction, "IncomeSource"),
            await LookupAsync(connection, transaction, "PaymentMethod"),
            await QueryAsync(connection, transaction, "SELECT VendorID, DisplayName, Description, Kind, Address, City, Region, Country, Latitude, Longitude FROM Vendor ORDER BY VendorID",
                r => new VendorRow(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3), Str(r, 4), Str(r, 5), Str(r, 6), Str(r, 7), Dec(r, 8), Dec(r, 9))),
            await QueryAsync(connection, transaction, "SELECT ExpenseID, ExpenseCategoryID, VendorID, PaymentMethodID, Amount, Date, Note FROM Expense ORDER BY ExpenseID",
                r => new ExpenseRow(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetDecimal(4), r.GetFieldValue<DateOnly>(5), Str(r, 6))),
            await QueryAsync(connection, transaction, "SELECT IncomeID, IncomeCategoryID, IncomeSourceID, Amount, Date, Note FROM Income ORDER BY IncomeID",
                r => new IncomeRow(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetDecimal(3), r.GetFieldValue<DateOnly>(4), Str(r, 5))),
            await QueryAsync(connection, transaction, "SELECT BudgetID, ExpenseCategoryID, Month, Amount FROM Budget ORDER BY BudgetID",
                r => new BudgetRow(r.GetInt32(0), r.GetInt32(1), r.GetFieldValue<DateOnly>(2), r.GetDecimal(3))),
            await SourceTotalsAsync(connection, transaction)
        );
        await transaction.CommitAsync();
        return data;
    }

    private static Task<List<LookupRow>> LookupAsync(SqlConnection c, SqlTransaction t, string table) =>
        QueryAsync(c, t, $"SELECT {table}ID, DisplayName, Description FROM {table} ORDER BY {table}ID", r => new LookupRow(r.GetInt32(0), r.GetString(1), r.GetString(2)));

    private static async Task<SortedDictionary<string, decimal>> SourceTotalsAsync(SqlConnection c, SqlTransaction t)
    {
        var totals = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var table in new[] { "ExpenseCategory", "IncomeCategory", "IncomeSource", "PaymentMethod", "Vendor", "Expense", "Income", "Budget" })
        {
            totals[$"count:{table}"] = (await QueryAsync(c, t, $"SELECT COUNT(*) FROM {table}", r => (decimal)r.GetInt32(0))).Single();
        }
        foreach (var (table, dateColumn, categoryColumn) in new[] { ("Expense", "Date", "ExpenseCategoryID"), ("Income", "Date", "IncomeCategoryID"), ("Budget", "Month", "ExpenseCategoryID") })
        {
            foreach (var (key, sum) in await QueryAsync(c, t, $"SELECT CONVERT(char(7), {dateColumn}, 120), SUM(Amount) FROM {table} GROUP BY CONVERT(char(7), {dateColumn}, 120)", r => (r.GetString(0), r.GetDecimal(1))))
            {
                totals[$"sum:{table}:month:{key}"] = sum;
            }
            foreach (var (key, sum) in await QueryAsync(c, t, $"SELECT {categoryColumn}, SUM(Amount) FROM {table} GROUP BY {categoryColumn}", r => (r.GetInt32(0), r.GetDecimal(1))))
            {
                totals[$"sum:{table}:category:{key}"] = sum;
            }
        }
        return totals;
    }

    private static async Task<List<T>> QueryAsync<T>(SqlConnection c, SqlTransaction t, string sql, Func<SqlDataReader, T> map)
    {
        await using var command = new SqlCommand(sql, c, t);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<T>();
        while (await reader.ReadAsync()) rows.Add(map(reader));
        return rows;
    }

    private static string? Str(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    private static decimal? Dec(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetDecimal(i);
}
