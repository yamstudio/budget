using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace YamStudio.Belfast.WebApi.Migrations;

/// <inheritdoc />
public partial class _20261219233413_AddSecurityMaster : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Not additive: it drops the instrument references. It runs only on portfolio tables that hold nothing.
        migrationBuilder.Sql("""
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM "Instrument") OR EXISTS (SELECT 1 FROM "LedgerEntry") OR EXISTS (SELECT 1 FROM "SnapshotLine") THEN
                    RAISE EXCEPTION 'AddSecurityMaster needs empty portfolio fact and instrument tables';
                END IF;
            END $$;
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_Instrument_Instrument_SameAsInstrumentID",
            table: "Instrument");

        migrationBuilder.DropForeignKey(
            name: "FK_LedgerEntry_Instrument_InstrumentID",
            table: "LedgerEntry");

        migrationBuilder.DropForeignKey(
            name: "FK_SnapshotLine_Instrument_InstrumentID",
            table: "SnapshotLine");

        migrationBuilder.DropIndex(
            name: "IX_SnapshotLine_InstrumentID",
            table: "SnapshotLine");

        migrationBuilder.DropIndex(
            name: "IX_LedgerEntry_InstrumentID",
            table: "LedgerEntry");

        migrationBuilder.DropIndex(
            name: "IX_Instrument_SameAsInstrumentID",
            table: "Instrument");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Instrument_Named",
            table: "Instrument");

        migrationBuilder.DropColumn(
            name: "InstrumentID",
            table: "SnapshotLine");

        migrationBuilder.DropColumn(
            name: "InstrumentID",
            table: "LedgerEntry");

        migrationBuilder.DropColumn(
            name: "SameAsInstrumentID",
            table: "Instrument");

        migrationBuilder.AddColumn<string>(
            name: "Name",
            table: "SnapshotLine",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Symbol",
            table: "SnapshotLine",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Name",
            table: "LedgerEntry",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Symbol",
            table: "LedgerEntry",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "Instrument",
            type: "character varying(256)",
            maxLength: 256,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(256)",
            oldMaxLength: 256,
            oldNullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Cusip",
            table: "Instrument",
            type: "character varying(9)",
            maxLength: 9,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Isin",
            table: "Instrument",
            type: "character varying(12)",
            maxLength: 12,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "DocumentKind",
            table: "ImportBatch",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "InstrumentAlias",
            columns: table => new
            {
                InstrumentAliasID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Institution = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                Kind = table.Column<int>(type: "integer", nullable: false),
                Value = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                InstrumentID = table.Column<int>(type: "integer", nullable: true),
                Removed = table.Column<bool>(type: "boolean", nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InstrumentAlias", x => x.InstrumentAliasID);
                table.ForeignKey(
                    name: "FK_InstrumentAlias_Instrument_InstrumentID",
                    column: x => x.InstrumentID,
                    principalTable: "Instrument",
                    principalColumn: "InstrumentID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddCheckConstraint(
            name: "CK_SnapshotLine_Named",
            table: "SnapshotLine",
            sql: "\"Symbol\" IS NOT NULL OR \"Name\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Instrument_Cusip",
            table: "Instrument",
            column: "Cusip",
            unique: true,
            filter: "\"Cusip\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Instrument_Isin",
            table: "Instrument",
            column: "Isin",
            unique: true,
            filter: "\"Isin\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InstrumentAlias_InstrumentID",
            table: "InstrumentAlias",
            column: "InstrumentID");

        migrationBuilder.CreateIndex(
            name: "IX_InstrumentAlias_Value",
            table: "InstrumentAlias",
            column: "Value");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "InstrumentAlias");

        migrationBuilder.DropCheckConstraint(
            name: "CK_SnapshotLine_Named",
            table: "SnapshotLine");

        migrationBuilder.DropIndex(
            name: "IX_Instrument_Cusip",
            table: "Instrument");

        migrationBuilder.DropIndex(
            name: "IX_Instrument_Isin",
            table: "Instrument");

        migrationBuilder.DropColumn(
            name: "Name",
            table: "SnapshotLine");

        migrationBuilder.DropColumn(
            name: "Symbol",
            table: "SnapshotLine");

        migrationBuilder.DropColumn(
            name: "Name",
            table: "LedgerEntry");

        migrationBuilder.DropColumn(
            name: "Symbol",
            table: "LedgerEntry");

        migrationBuilder.DropColumn(
            name: "Cusip",
            table: "Instrument");

        migrationBuilder.DropColumn(
            name: "Isin",
            table: "Instrument");

        migrationBuilder.DropColumn(
            name: "DocumentKind",
            table: "ImportBatch");

        migrationBuilder.AddColumn<int>(
            name: "InstrumentID",
            table: "SnapshotLine",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "InstrumentID",
            table: "LedgerEntry",
            type: "integer",
            nullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "Instrument",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(256)",
            oldMaxLength: 256);

        migrationBuilder.AddColumn<int>(
            name: "SameAsInstrumentID",
            table: "Instrument",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_SnapshotLine_InstrumentID",
            table: "SnapshotLine",
            column: "InstrumentID");

        migrationBuilder.CreateIndex(
            name: "IX_LedgerEntry_InstrumentID",
            table: "LedgerEntry",
            column: "InstrumentID");

        migrationBuilder.CreateIndex(
            name: "IX_Instrument_SameAsInstrumentID",
            table: "Instrument",
            column: "SameAsInstrumentID");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Instrument_Named",
            table: "Instrument",
            sql: "\"Symbol\" IS NOT NULL OR \"Name\" IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_Instrument_Instrument_SameAsInstrumentID",
            table: "Instrument",
            column: "SameAsInstrumentID",
            principalTable: "Instrument",
            principalColumn: "InstrumentID",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_LedgerEntry_Instrument_InstrumentID",
            table: "LedgerEntry",
            column: "InstrumentID",
            principalTable: "Instrument",
            principalColumn: "InstrumentID",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_SnapshotLine_Instrument_InstrumentID",
            table: "SnapshotLine",
            column: "InstrumentID",
            principalTable: "Instrument",
            principalColumn: "InstrumentID",
            onDelete: ReferentialAction.Restrict);
    }
}
