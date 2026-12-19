using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace YamStudio.Belfast.WebApi.Migrations;

/// <inheritdoc />
public partial class _20261219203018_AddPortfolioTargets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsCashEquivalent",
            table: "Instrument",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "SameAsInstrumentID",
            table: "Instrument",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "AssetCategory",
            columns: table => new
            {
                AssetCategoryID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ParentID = table.Column<int>(type: "integer", nullable: true),
                Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssetCategory", x => x.AssetCategoryID);
                table.ForeignKey(
                    name: "FK_AssetCategory_AssetCategory_ParentID",
                    column: x => x.ParentID,
                    principalTable: "AssetCategory",
                    principalColumn: "AssetCategoryID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "InstrumentWeightSet",
            columns: table => new
            {
                InstrumentWeightSetID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                InstrumentID = table.Column<int>(type: "integer", nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InstrumentWeightSet", x => x.InstrumentWeightSetID);
                table.ForeignKey(
                    name: "FK_InstrumentWeightSet_Instrument_InstrumentID",
                    column: x => x.InstrumentID,
                    principalTable: "Instrument",
                    principalColumn: "InstrumentID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TargetSet",
            columns: table => new
            {
                TargetSetID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                CashReserve = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TargetSet", x => x.TargetSetID);
                table.CheckConstraint("CK_TargetSet_Reserve", "\"CashReserve\" >= 0");
            });

        migrationBuilder.CreateTable(
            name: "InstrumentWeight",
            columns: table => new
            {
                InstrumentWeightID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                InstrumentWeightSetID = table.Column<int>(type: "integer", nullable: false),
                AssetCategoryID = table.Column<int>(type: "integer", nullable: false),
                Percent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InstrumentWeight", x => x.InstrumentWeightID);
                table.CheckConstraint("CK_InstrumentWeight_Percent", "\"Percent\" > 0 AND \"Percent\" <= 100");
                table.ForeignKey(
                    name: "FK_InstrumentWeight_AssetCategory_AssetCategoryID",
                    column: x => x.AssetCategoryID,
                    principalTable: "AssetCategory",
                    principalColumn: "AssetCategoryID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_InstrumentWeight_InstrumentWeightSet_InstrumentWeightSetID",
                    column: x => x.InstrumentWeightSetID,
                    principalTable: "InstrumentWeightSet",
                    principalColumn: "InstrumentWeightSetID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TargetLine",
            columns: table => new
            {
                TargetLineID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TargetSetID = table.Column<int>(type: "integer", nullable: false),
                AssetCategoryID = table.Column<int>(type: "integer", nullable: false),
                Percent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                PreferredInstrumentID = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TargetLine", x => x.TargetLineID);
                table.CheckConstraint("CK_TargetLine_Percent", "\"Percent\" >= 0 AND \"Percent\" <= 100");
                table.ForeignKey(
                    name: "FK_TargetLine_AssetCategory_AssetCategoryID",
                    column: x => x.AssetCategoryID,
                    principalTable: "AssetCategory",
                    principalColumn: "AssetCategoryID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TargetLine_Instrument_PreferredInstrumentID",
                    column: x => x.PreferredInstrumentID,
                    principalTable: "Instrument",
                    principalColumn: "InstrumentID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TargetLine_TargetSet_TargetSetID",
                    column: x => x.TargetSetID,
                    principalTable: "TargetSet",
                    principalColumn: "TargetSetID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Instrument_SameAsInstrumentID",
            table: "Instrument",
            column: "SameAsInstrumentID");

        migrationBuilder.CreateIndex(
            name: "IX_AssetCategory_ParentID",
            table: "AssetCategory",
            column: "ParentID");

        migrationBuilder.CreateIndex(
            name: "IX_InstrumentWeight_AssetCategoryID",
            table: "InstrumentWeight",
            column: "AssetCategoryID");

        migrationBuilder.CreateIndex(
            name: "IX_InstrumentWeight_InstrumentWeightSetID",
            table: "InstrumentWeight",
            column: "InstrumentWeightSetID");

        migrationBuilder.CreateIndex(
            name: "IX_InstrumentWeightSet_InstrumentID_EffectiveFrom",
            table: "InstrumentWeightSet",
            columns: new[] { "InstrumentID", "EffectiveFrom" });

        migrationBuilder.CreateIndex(
            name: "IX_TargetLine_AssetCategoryID",
            table: "TargetLine",
            column: "AssetCategoryID");

        migrationBuilder.CreateIndex(
            name: "IX_TargetLine_PreferredInstrumentID",
            table: "TargetLine",
            column: "PreferredInstrumentID");

        migrationBuilder.CreateIndex(
            name: "IX_TargetLine_TargetSetID",
            table: "TargetLine",
            column: "TargetSetID");

        migrationBuilder.CreateIndex(
            name: "IX_TargetSet_EffectiveFrom",
            table: "TargetSet",
            column: "EffectiveFrom");

        migrationBuilder.AddForeignKey(
            name: "FK_Instrument_Instrument_SameAsInstrumentID",
            table: "Instrument",
            column: "SameAsInstrumentID",
            principalTable: "Instrument",
            principalColumn: "InstrumentID",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Instrument_Instrument_SameAsInstrumentID",
            table: "Instrument");

        migrationBuilder.DropTable(
            name: "InstrumentWeight");

        migrationBuilder.DropTable(
            name: "TargetLine");

        migrationBuilder.DropTable(
            name: "InstrumentWeightSet");

        migrationBuilder.DropTable(
            name: "AssetCategory");

        migrationBuilder.DropTable(
            name: "TargetSet");

        migrationBuilder.DropIndex(
            name: "IX_Instrument_SameAsInstrumentID",
            table: "Instrument");

        migrationBuilder.DropColumn(
            name: "IsCashEquivalent",
            table: "Instrument");

        migrationBuilder.DropColumn(
            name: "SameAsInstrumentID",
            table: "Instrument");
    }
}
