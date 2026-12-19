using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YamStudio.Belfast.WebApi.Migrations;

/// <inheritdoc />
public partial class _20261219182817_SnapshotReportsHoldings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "ReportsHoldings",
            table: "Snapshot",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        // A snapshot with lines reported them; one without could not be told from silence, so it stays silent.
        migrationBuilder.Sql("""UPDATE "Snapshot" s SET "ReportsHoldings" = TRUE WHERE EXISTS (SELECT 1 FROM "SnapshotLine" l WHERE l."SnapshotID" = s."SnapshotID");""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ReportsHoldings",
            table: "Snapshot");
    }
}
