using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace YamStudio.Belfast.WebApi.Migrations;

/// <inheritdoc />
public partial class _20261219011120_AddPortfolioFacts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Account",
            columns: table => new
            {
                AccountID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Institution = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Last4 = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                TaxTreatment = table.Column<int>(type: "integer", nullable: false),
                IsTraded = table.Column<bool>(type: "boolean", nullable: false),
                Opened = table.Column<DateOnly>(type: "date", nullable: true),
                Closed = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Account", x => x.AccountID);
                table.CheckConstraint("CK_Account_Dates", "\"Closed\" IS NULL OR \"Opened\" IS NULL OR \"Closed\" >= \"Opened\"");
            });

        migrationBuilder.CreateTable(
            name: "ImportBatch",
            columns: table => new
            {
                ImportBatchID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Kind = table.Column<int>(type: "integer", nullable: false),
                Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ReaderVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                PeriodStart = table.Column<DateOnly>(type: "date", nullable: true),
                PeriodEnd = table.Column<DateOnly>(type: "date", nullable: true),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevertedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ImportBatch", x => x.ImportBatchID);
                table.CheckConstraint("CK_ImportBatch_Import", "\"Kind\" <> 0 OR (\"Sha256\" IS NOT NULL AND \"ReaderVersion\" IS NOT NULL AND \"ContentHash\" IS NOT NULL)");
                table.CheckConstraint("CK_ImportBatch_Reverted", "\"RevertedAt\" IS NULL OR \"RevertedAt\" >= \"RecordedAt\"");
            });

        migrationBuilder.CreateTable(
            name: "Instrument",
            columns: table => new
            {
                InstrumentID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Instrument", x => x.InstrumentID);
                table.CheckConstraint("CK_Instrument_Named", "\"Symbol\" IS NOT NULL OR \"Name\" IS NOT NULL");
            });

        migrationBuilder.CreateTable(
            name: "Snapshot",
            columns: table => new
            {
                SnapshotID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ImportBatchID = table.Column<int>(type: "integer", nullable: false),
                AccountID = table.Column<int>(type: "integer", nullable: false),
                AsOf = table.Column<DateOnly>(type: "date", nullable: false),
                CashOpening = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                CashClosing = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Snapshot", x => x.SnapshotID);
                table.ForeignKey(
                    name: "FK_Snapshot_Account_AccountID",
                    column: x => x.AccountID,
                    principalTable: "Account",
                    principalColumn: "AccountID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Snapshot_ImportBatch_ImportBatchID",
                    column: x => x.ImportBatchID,
                    principalTable: "ImportBatch",
                    principalColumn: "ImportBatchID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LedgerEntry",
            columns: table => new
            {
                LedgerEntryID = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ImportBatchID = table.Column<int>(type: "integer", nullable: false),
                AccountID = table.Column<int>(type: "integer", nullable: false),
                InstrumentID = table.Column<int>(type: "integer", nullable: true),
                Source = table.Column<int>(type: "integer", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Action = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Text = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                Price = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                Amount = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                BalanceAfter = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                Page = table.Column<int>(type: "integer", nullable: true),
                Line = table.Column<int>(type: "integer", nullable: true),
                Detail = table.Column<string>(type: "jsonb", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LedgerEntry", x => x.LedgerEntryID);
                table.ForeignKey(
                    name: "FK_LedgerEntry_Account_AccountID",
                    column: x => x.AccountID,
                    principalTable: "Account",
                    principalColumn: "AccountID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LedgerEntry_ImportBatch_ImportBatchID",
                    column: x => x.ImportBatchID,
                    principalTable: "ImportBatch",
                    principalColumn: "ImportBatchID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LedgerEntry_Instrument_InstrumentID",
                    column: x => x.InstrumentID,
                    principalTable: "Instrument",
                    principalColumn: "InstrumentID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SnapshotLine",
            columns: table => new
            {
                SnapshotLineID = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                SnapshotID = table.Column<int>(type: "integer", nullable: false),
                InstrumentID = table.Column<int>(type: "integer", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: false),
                Price = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                Value = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: false),
                Cost = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                Verified = table.Column<bool>(type: "boolean", nullable: false),
                Page = table.Column<int>(type: "integer", nullable: true),
                Line = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SnapshotLine", x => x.SnapshotLineID);
                table.ForeignKey(
                    name: "FK_SnapshotLine_Instrument_InstrumentID",
                    column: x => x.InstrumentID,
                    principalTable: "Instrument",
                    principalColumn: "InstrumentID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SnapshotLine_Snapshot_SnapshotID",
                    column: x => x.SnapshotID,
                    principalTable: "Snapshot",
                    principalColumn: "SnapshotID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Account_Institution_Last4",
            table: "Account",
            columns: new[] { "Institution", "Last4" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ImportBatch_RecordedAt",
            table: "ImportBatch",
            column: "RecordedAt");

        migrationBuilder.CreateIndex(
            name: "IX_ImportBatch_Sha256",
            table: "ImportBatch",
            column: "Sha256",
            unique: true,
            filter: "\"Sha256\" IS NOT NULL AND \"RevertedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Instrument_Symbol",
            table: "Instrument",
            column: "Symbol",
            unique: true,
            filter: "\"Symbol\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_LedgerEntry_AccountID_Date",
            table: "LedgerEntry",
            columns: new[] { "AccountID", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_LedgerEntry_ImportBatchID",
            table: "LedgerEntry",
            column: "ImportBatchID");

        migrationBuilder.CreateIndex(
            name: "IX_LedgerEntry_InstrumentID",
            table: "LedgerEntry",
            column: "InstrumentID");

        migrationBuilder.CreateIndex(
            name: "IX_Snapshot_AccountID_AsOf",
            table: "Snapshot",
            columns: new[] { "AccountID", "AsOf" });

        migrationBuilder.CreateIndex(
            name: "IX_Snapshot_ImportBatchID_AccountID_AsOf",
            table: "Snapshot",
            columns: new[] { "ImportBatchID", "AccountID", "AsOf" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SnapshotLine_InstrumentID",
            table: "SnapshotLine",
            column: "InstrumentID");

        migrationBuilder.CreateIndex(
            name: "IX_SnapshotLine_SnapshotID",
            table: "SnapshotLine",
            column: "SnapshotID");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "LedgerEntry");

        migrationBuilder.DropTable(
            name: "SnapshotLine");

        migrationBuilder.DropTable(
            name: "Instrument");

        migrationBuilder.DropTable(
            name: "Snapshot");

        migrationBuilder.DropTable(
            name: "Account");

        migrationBuilder.DropTable(
            name: "ImportBatch");
    }
}
