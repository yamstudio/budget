using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YamStudio.Belfast.WebApi.Migrations;

/// <inheritdoc />
public partial class RestrictLookupDeletes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Budget_ExpenseCategory_ExpenseCategoryID",
            table: "Budget");

        migrationBuilder.DropForeignKey(
            name: "FK_Expense_ExpenseCategory_ExpenseCategoryID",
            table: "Expense");

        migrationBuilder.DropForeignKey(
            name: "FK_Expense_PaymentMethod_PaymentMethodID",
            table: "Expense");

        migrationBuilder.DropForeignKey(
            name: "FK_Expense_Vendor_VendorID",
            table: "Expense");

        migrationBuilder.DropForeignKey(
            name: "FK_Income_IncomeCategory_IncomeCategoryID",
            table: "Income");

        migrationBuilder.DropForeignKey(
            name: "FK_Income_IncomeSource_IncomeSourceID",
            table: "Income");

        migrationBuilder.AddForeignKey(
            name: "FK_Budget_ExpenseCategory_ExpenseCategoryID",
            table: "Budget",
            column: "ExpenseCategoryID",
            principalTable: "ExpenseCategory",
            principalColumn: "ExpenseCategoryID",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Expense_ExpenseCategory_ExpenseCategoryID",
            table: "Expense",
            column: "ExpenseCategoryID",
            principalTable: "ExpenseCategory",
            principalColumn: "ExpenseCategoryID",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Expense_PaymentMethod_PaymentMethodID",
            table: "Expense",
            column: "PaymentMethodID",
            principalTable: "PaymentMethod",
            principalColumn: "PaymentMethodID",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Expense_Vendor_VendorID",
            table: "Expense",
            column: "VendorID",
            principalTable: "Vendor",
            principalColumn: "VendorID",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Income_IncomeCategory_IncomeCategoryID",
            table: "Income",
            column: "IncomeCategoryID",
            principalTable: "IncomeCategory",
            principalColumn: "IncomeCategoryID",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Income_IncomeSource_IncomeSourceID",
            table: "Income",
            column: "IncomeSourceID",
            principalTable: "IncomeSource",
            principalColumn: "IncomeSourceID",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Budget_ExpenseCategory_ExpenseCategoryID",
            table: "Budget");

        migrationBuilder.DropForeignKey(
            name: "FK_Expense_ExpenseCategory_ExpenseCategoryID",
            table: "Expense");

        migrationBuilder.DropForeignKey(
            name: "FK_Expense_PaymentMethod_PaymentMethodID",
            table: "Expense");

        migrationBuilder.DropForeignKey(
            name: "FK_Expense_Vendor_VendorID",
            table: "Expense");

        migrationBuilder.DropForeignKey(
            name: "FK_Income_IncomeCategory_IncomeCategoryID",
            table: "Income");

        migrationBuilder.DropForeignKey(
            name: "FK_Income_IncomeSource_IncomeSourceID",
            table: "Income");

        migrationBuilder.AddForeignKey(
            name: "FK_Budget_ExpenseCategory_ExpenseCategoryID",
            table: "Budget",
            column: "ExpenseCategoryID",
            principalTable: "ExpenseCategory",
            principalColumn: "ExpenseCategoryID",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Expense_ExpenseCategory_ExpenseCategoryID",
            table: "Expense",
            column: "ExpenseCategoryID",
            principalTable: "ExpenseCategory",
            principalColumn: "ExpenseCategoryID",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Expense_PaymentMethod_PaymentMethodID",
            table: "Expense",
            column: "PaymentMethodID",
            principalTable: "PaymentMethod",
            principalColumn: "PaymentMethodID",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Expense_Vendor_VendorID",
            table: "Expense",
            column: "VendorID",
            principalTable: "Vendor",
            principalColumn: "VendorID",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Income_IncomeCategory_IncomeCategoryID",
            table: "Income",
            column: "IncomeCategoryID",
            principalTable: "IncomeCategory",
            principalColumn: "IncomeCategoryID",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Income_IncomeSource_IncomeSourceID",
            table: "Income",
            column: "IncomeSourceID",
            principalTable: "IncomeSource",
            principalColumn: "IncomeSourceID",
            onDelete: ReferentialAction.Cascade);
    }
}
