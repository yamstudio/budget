using YamStudio.Belfast.DataMove;

// One-off move of the budget data from SQL Server to Postgres. See tools/DataMove/README.md.
//   export <file>   reads DATAMOVE_SOURCE (SQL Server), writes <file> (outside any repository, mode 600)
//   import <file>   fills the EMPTY Postgres database in ConnectionStrings__BudgetDbConnection (the app's guard applies)
//   verify <file>   compares source totals, the file and Postgres; exit code 1 on any difference
// Connection strings come from the environment only, and are never printed.
if (args.Length != 2 || args[0] is not ("export" or "import" or "verify"))
{
    Console.Error.WriteLine("Usage: DataMove export|import|verify <file>");
    return 2;
}

var (command, path) = (args[0], args[1]);
try
{
    switch (command)
    {
        case "export":
            {
                var source = Environment.GetEnvironmentVariable("DATAMOVE_SOURCE") ?? throw new InvalidOperationException("DATAMOVE_SOURCE is not set.");
                var data = await SourceReader.ReadAsync(source);
                ExportFile.Write(path, data);
                Console.WriteLine($"Exported to {path}:");
                foreach (var (key, value) in data.SourceTotals.Where(kv => kv.Key.StartsWith("count:"))) Console.WriteLine($"  {key} = {value}");
                return 0;
            }
        case "import":
            {
                await using var db = Importer.OpenTarget(TargetConnection());
                await Importer.ImportAsync(db, ExportFile.Read(path));
                Console.WriteLine("Imported. Now run verify.");
                return 0;
            }
        default:
            {
                await using var db = Importer.OpenTarget(TargetConnection());
                var problems = await Verifier.VerifyAsync(db, ExportFile.Read(path));
                foreach (var line in problems) Console.WriteLine(line);
                Console.WriteLine(problems.Count == 0 ? "OK: counts and sums per month and per category match." : $"{problems.Count} difference(s).");
                return problems.Count == 0 ? 0 : 1;
            }
    }
}
catch (Exception e) when (e is InvalidOperationException or IOException)
{
    // Only our own messages; driver and database errors (which can name servers) are not printed.
    Console.Error.WriteLine(e.Message);
    return 1;
}

static string TargetConnection() =>
    Environment.GetEnvironmentVariable("ConnectionStrings__BudgetDbConnection") ?? throw new InvalidOperationException("ConnectionStrings__BudgetDbConnection is not set.");
