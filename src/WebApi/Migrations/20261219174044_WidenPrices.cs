using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YamStudio.Belfast.WebApi.Migrations;

/// <inheritdoc />
public partial class _20261219174044_WidenPrices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<decimal>(
            name: "Price",
            table: "SnapshotLine",
            type: "numeric(28,12)",
            precision: 28,
            scale: 12,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(28,10)",
            oldPrecision: 28,
            oldScale: 10,
            oldNullable: true);

        migrationBuilder.AlterColumn<decimal>(
            name: "Price",
            table: "LedgerEntry",
            type: "numeric(28,12)",
            precision: 28,
            scale: 12,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(28,10)",
            oldPrecision: 28,
            oldScale: 10,
            oldNullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<decimal>(
            name: "Price",
            table: "SnapshotLine",
            type: "numeric(28,10)",
            precision: 28,
            scale: 10,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(28,12)",
            oldPrecision: 28,
            oldScale: 12,
            oldNullable: true);

        migrationBuilder.AlterColumn<decimal>(
            name: "Price",
            table: "LedgerEntry",
            type: "numeric(28,10)",
            precision: 28,
            scale: 10,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(28,12)",
            oldPrecision: 28,
            oldScale: 12,
            oldNullable: true);
    }
}
