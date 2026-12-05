namespace YamStudio.Belfast.DataMove;

/// <summary>
/// The figures the move is checked by: row counts per table and money sums per month and per category. Keys are plain strings
/// (for example "sum:Expense:month:2024-03") so two sets can be compared and every difference listed.
/// </summary>
public static class Totals
{
    public static SortedDictionary<string, decimal> FromRows(ExportData d)
    {
        var t = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
        t["count:ExpenseCategory"] = d.ExpenseCategories.Count;
        t["count:IncomeCategory"] = d.IncomeCategories.Count;
        t["count:IncomeSource"] = d.IncomeSources.Count;
        t["count:PaymentMethod"] = d.PaymentMethods.Count;
        t["count:Vendor"] = d.Vendors.Count;
        t["count:Expense"] = d.Expenses.Count;
        t["count:Income"] = d.Incomes.Count;
        t["count:Budget"] = d.Budgets.Count;
        AddSums(t, "Expense", d.Expenses.Select(e => (e.Date, e.ExpenseCategoryId, e.Amount)));
        AddSums(t, "Income", d.Incomes.Select(i => (i.Date, i.IncomeCategoryId, i.Amount)));
        AddSums(t, "Budget", d.Budgets.Select(b => (b.Month, b.ExpenseCategoryId, b.Amount)));
        return t;
    }

    /// <summary>Adds the per-month and per-category sums of one table. Empty tables add nothing, on every side of the comparison.</summary>
    public static void AddSums(SortedDictionary<string, decimal> t, string table, IEnumerable<(DateOnly Date, int Category, decimal Amount)> rows)
    {
        foreach (var g in rows.GroupBy(r => r.Date.ToString("yyyy-MM")))
        {
            t[$"sum:{table}:month:{g.Key}"] = g.Sum(r => r.Amount);
        }
        foreach (var g in rows.GroupBy(r => r.Category))
        {
            t[$"sum:{table}:category:{g.Key}"] = g.Sum(r => r.Amount);
        }
    }

    /// <summary>Every key whose value differs or exists on one side only, as readable lines. Empty means equal.</summary>
    public static List<string> Differences(string leftName, IReadOnlyDictionary<string, decimal> left, string rightName, IReadOnlyDictionary<string, decimal> right)
    {
        var lines = new List<string>();
        foreach (var key in left.Keys.Union(right.Keys).Order(StringComparer.Ordinal))
        {
            var hasLeft = left.TryGetValue(key, out var l);
            var hasRight = right.TryGetValue(key, out var r);
            if (hasLeft && hasRight && l == r) continue;
            lines.Add($"{key}: {leftName}={(hasLeft ? l : "missing")} {rightName}={(hasRight ? r : "missing")}");
        }
        return lines;
    }
}
