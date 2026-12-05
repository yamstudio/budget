using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace YamStudio.Belfast.WebApi.Migrations;

/// <inheritdoc />
public partial class _20261205224816_Baseline : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ExpenseCategory",
            columns: table => new
            {
                ExpenseCategoryID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DisplayName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Necessity = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExpenseCategory", x => x.ExpenseCategoryID);
            });

        migrationBuilder.CreateTable(
            name: "IncomeCategory",
            columns: table => new
            {
                IncomeCategoryID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DisplayName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IncomeCategory", x => x.IncomeCategoryID);
            });

        migrationBuilder.CreateTable(
            name: "IncomeSource",
            columns: table => new
            {
                IncomeSourceID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DisplayName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IncomeSource", x => x.IncomeSourceID);
            });

        migrationBuilder.CreateTable(
            name: "PaymentMethod",
            columns: table => new
            {
                PaymentMethodID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DisplayName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentMethod", x => x.PaymentMethodID);
            });

        migrationBuilder.CreateTable(
            name: "Vendor",
            columns: table => new
            {
                VendorID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DisplayName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                Address = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                City = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Region = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Country = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                Longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Vendor", x => x.VendorID);
            });

        migrationBuilder.CreateTable(
            name: "Budget",
            columns: table => new
            {
                BudgetID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ExpenseCategoryID = table.Column<int>(type: "integer", nullable: false),
                Month = table.Column<DateOnly>(type: "date", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Budget", x => x.BudgetID);
                table.ForeignKey(
                    name: "FK_Budget_ExpenseCategory_ExpenseCategoryID",
                    column: x => x.ExpenseCategoryID,
                    principalTable: "ExpenseCategory",
                    principalColumn: "ExpenseCategoryID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Income",
            columns: table => new
            {
                IncomeID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                IncomeCategoryID = table.Column<int>(type: "integer", nullable: false),
                IncomeSourceID = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Note = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Income", x => x.IncomeID);
                table.ForeignKey(
                    name: "FK_Income_IncomeCategory_IncomeCategoryID",
                    column: x => x.IncomeCategoryID,
                    principalTable: "IncomeCategory",
                    principalColumn: "IncomeCategoryID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Income_IncomeSource_IncomeSourceID",
                    column: x => x.IncomeSourceID,
                    principalTable: "IncomeSource",
                    principalColumn: "IncomeSourceID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Expense",
            columns: table => new
            {
                ExpenseID = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ExpenseCategoryID = table.Column<int>(type: "integer", nullable: false),
                VendorID = table.Column<int>(type: "integer", nullable: false),
                PaymentMethodID = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Note = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Expense", x => x.ExpenseID);
                table.ForeignKey(
                    name: "FK_Expense_ExpenseCategory_ExpenseCategoryID",
                    column: x => x.ExpenseCategoryID,
                    principalTable: "ExpenseCategory",
                    principalColumn: "ExpenseCategoryID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Expense_PaymentMethod_PaymentMethodID",
                    column: x => x.PaymentMethodID,
                    principalTable: "PaymentMethod",
                    principalColumn: "PaymentMethodID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Expense_Vendor_VendorID",
                    column: x => x.VendorID,
                    principalTable: "Vendor",
                    principalColumn: "VendorID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Budget_ExpenseCategoryID_Month",
            table: "Budget",
            columns: new[] { "ExpenseCategoryID", "Month" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Expense_Date",
            table: "Expense",
            column: "Date");

        migrationBuilder.CreateIndex(
            name: "IX_Expense_ExpenseCategoryID",
            table: "Expense",
            column: "ExpenseCategoryID");

        migrationBuilder.CreateIndex(
            name: "IX_Expense_PaymentMethodID",
            table: "Expense",
            column: "PaymentMethodID");

        migrationBuilder.CreateIndex(
            name: "IX_Expense_VendorID",
            table: "Expense",
            column: "VendorID");

        migrationBuilder.CreateIndex(
            name: "IX_Income_Date",
            table: "Income",
            column: "Date");

        migrationBuilder.CreateIndex(
            name: "IX_Income_IncomeCategoryID",
            table: "Income",
            column: "IncomeCategoryID");

        migrationBuilder.CreateIndex(
            name: "IX_Income_IncomeSourceID",
            table: "Income",
            column: "IncomeSourceID");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Budget");

        migrationBuilder.DropTable(
            name: "Expense");

        migrationBuilder.DropTable(
            name: "Income");

        migrationBuilder.DropTable(
            name: "ExpenseCategory");

        migrationBuilder.DropTable(
            name: "PaymentMethod");

        migrationBuilder.DropTable(
            name: "Vendor");

        migrationBuilder.DropTable(
            name: "IncomeCategory");

        migrationBuilder.DropTable(
            name: "IncomeSource");
    }
}
