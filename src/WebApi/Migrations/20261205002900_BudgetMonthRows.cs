using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YamStudio.Belfast.WebApi.Migrations;

/// <summary>
/// Replaces the FromDate/ToDate budget rows (Amount was the total for the range) with one row per category and month
/// (docs/budgets.md, "One-time migration"). A deliberately destructive, in-place change: the old rows are copied to a
/// staging table, expanded into months, and the staging table is dropped. A row's total is split evenly across the calendar
/// months its range touches, in cents; the leftover cents go one each to the first months, so the months differ by at most a
/// cent and the sum equals the old total. Rows of one category that touch the same month are added together. A row whose
/// ToDate is before its FromDate described no period and is dropped.
/// </summary>
public partial class BudgetMonthRows : Migration
{
    /// <summary>The longest old range the expansion handles, in months (100 years).</summary>
    private const int MaxMonths = 1200;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("SELECT [ExpenseCategoryID], [FromDate], [ToDate], [Amount] INTO [BudgetLegacy] FROM [Budget]");
        migrationBuilder.Sql(
            $"IF EXISTS (SELECT 1 FROM [BudgetLegacy] WHERE DATEDIFF(month, [FromDate], [ToDate]) >= {MaxMonths}) "
                + "THROW 50000, 'A budget range is too long to expand into months.', 1"
        );
        migrationBuilder.Sql("DELETE FROM [Budget]");

        migrationBuilder.DropIndex(name: "IX_Budget_ExpenseCategoryID", table: "Budget");
        migrationBuilder.DropIndex(name: "IX_Budget_FromDate", table: "Budget");
        migrationBuilder.DropIndex(name: "IX_Budget_ToDate", table: "Budget");
        migrationBuilder.DropColumn(name: "FromDate", table: "Budget");
        migrationBuilder.DropColumn(name: "ToDate", table: "Budget");
        migrationBuilder.AddColumn<DateOnly>(name: "Month", table: "Budget", type: "date", nullable: false, defaultValue: new DateOnly(1, 1, 1));
        migrationBuilder.CreateIndex(
            name: "IX_Budget_ExpenseCategoryID_Month",
            table: "Budget",
            columns: new[] { "ExpenseCategoryID", "Month" },
            unique: true
        );

        // Work in whole cents and on the absolute value, so a negative total splits the same way.
        migrationBuilder.Sql(
            $@"
WITH [Numbers] AS (
    SELECT 0 AS [N]
    UNION ALL
    SELECT [N] + 1 FROM [Numbers] WHERE [N] < {MaxMonths - 1}
),
[Legacy] AS (
    SELECT
        [ExpenseCategoryID],
        DATEFROMPARTS(YEAR([FromDate]), MONTH([FromDate]), 1) AS [FirstMonth],
        DATEDIFF(month, [FromDate], [ToDate]) + 1 AS [MonthCount],
        CAST(ABS(ROUND([Amount] * 100, 0)) AS bigint) AS [Cents],
        CASE WHEN [Amount] < 0 THEN -1 ELSE 1 END AS [Sign]
    FROM [BudgetLegacy]
    WHERE [ToDate] >= [FromDate]
)
INSERT INTO [Budget] ([ExpenseCategoryID], [Month], [Amount])
SELECT
    [L].[ExpenseCategoryID],
    DATEADD(month, [X].[N], [L].[FirstMonth]),
    SUM(CAST([L].[Sign] * ([L].[Cents] / [L].[MonthCount] + CASE WHEN [X].[N] < [L].[Cents] % [L].[MonthCount] THEN 1 ELSE 0 END) AS decimal(18, 2)) / 100)
FROM [Legacy] AS [L]
JOIN [Numbers] AS [X] ON [X].[N] < [L].[MonthCount]
GROUP BY [L].[ExpenseCategoryID], DATEADD(month, [X].[N], [L].[FirstMonth])
OPTION (MAXRECURSION {MaxMonths})"
        );
        migrationBuilder.Sql("DROP TABLE [BudgetLegacy]");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException(
            "This migration cannot be reversed: the original date ranges are not kept. Restore from a backup or re-import the exported rows."
        );
    }
}
