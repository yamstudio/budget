using System.Text.Json;

namespace YamStudio.Belfast.DataMove;

public record LookupRow(int Id, string DisplayName, string Description);

public record ExpenseCategoryRow(int Id, string DisplayName, string Description, int Necessity);

public record VendorRow(
    int Id,
    string DisplayName,
    string Description,
    int Kind,
    string? Address,
    string? City,
    string? Region,
    string? Country,
    decimal? Latitude,
    decimal? Longitude
);

public record ExpenseRow(int Id, int ExpenseCategoryId, int VendorId, int PaymentMethodId, decimal Amount, DateOnly Date, string? Note);

public record IncomeRow(int Id, int IncomeCategoryId, int IncomeSourceId, decimal Amount, DateOnly Date, string? Note);

public record BudgetRow(int Id, int ExpenseCategoryId, DateOnly Month, decimal Amount);

/// <summary>Everything the move carries, plus the totals the source database itself reported (computed by SQL, not from these rows).</summary>
public record ExportData(
    List<ExpenseCategoryRow> ExpenseCategories,
    List<LookupRow> IncomeCategories,
    List<LookupRow> IncomeSources,
    List<LookupRow> PaymentMethods,
    List<VendorRow> Vendors,
    List<ExpenseRow> Expenses,
    List<IncomeRow> Incomes,
    List<BudgetRow> Budgets,
    SortedDictionary<string, decimal> SourceTotals
);

/// <summary>
/// The export file holds real financial data, so it must live outside the repository and be readable by its owner only.
/// </summary>
public static class ExportFile
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public static void Write(string path, ExportData data)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("File modes need Linux or macOS.");
        EnsureOutsideRepository(path);
        // CreateNew: never overwrite or reuse an existing file. The mode is applied at creation, so the data is never readable by others.
        using var stream = new FileStream(
            path,
            new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
            }
        );
        JsonSerializer.Serialize(stream, data, Json);
    }

    public static ExportData Read(string path)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("File modes need Linux or macOS.");
        EnsureOutsideRepository(path);
        const UnixFileMode others = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
        if ((File.GetUnixFileMode(path) & others) != 0)
        {
            throw new InvalidOperationException("The export file is readable by others; run chmod 600 on it first.");
        }
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<ExportData>(stream, Json) ?? throw new InvalidOperationException("The export file is empty.");
    }

    /// <summary>Refuses a path inside any git working tree: a file there could be committed by accident.</summary>
    public static void EnsureOutsideRepository(string path)
    {
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path))!); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, ".git")) || File.Exists(Path.Combine(dir.FullName, ".git")))
            {
                throw new InvalidOperationException("The export file must be outside any git repository.");
            }
        }
    }
}
