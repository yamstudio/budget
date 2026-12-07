using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Data;

public class BudgetDbContext : DbContext
{
    public BudgetDbContext(DbContextOptions<BudgetDbContext> options) : base(options)
    {
    }

    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<Income> Incomes => Set<Income>();
    public DbSet<IncomeCategory> IncomeCategories => Set<IncomeCategory>();
    public DbSet<IncomeSource> IncomeSources => Set<IncomeSource>();
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<Models.Budget> Budgets => Set<Models.Budget>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Expense>().ToTable("Expense");
        modelBuilder.Entity<ExpenseCategory>().ToTable("ExpenseCategory");
        modelBuilder.Entity<Income>().ToTable("Income");
        modelBuilder.Entity<IncomeCategory>().ToTable("IncomeCategory");
        modelBuilder.Entity<IncomeSource>().ToTable("IncomeSource");
        modelBuilder.Entity<PaymentMethod>().ToTable("PaymentMethod");
        modelBuilder.Entity<Vendor>().ToTable("Vendor");
        // Six decimals is about 10 cm: plenty for a shop's door, and exact (unlike float).
        modelBuilder.Entity<Vendor>().Property(v => v.Latitude).HasPrecision(9, 6);
        modelBuilder.Entity<Vendor>().Property(v => v.Longitude).HasPrecision(9, 6);
        modelBuilder.Entity<Models.Budget>().ToTable("Budget");

        // Deleting a lookup row (vendor, category, ...) must never silently delete the entries and budgets that use it, so
        // every foreign key refuses the delete instead (SQL "NO ACTION"). The lookup controllers answer 409 first; this is
        // what protects the data from anything that bypasses them. A new relationship gets the same rule by default.
        foreach (var foreignKey in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetForeignKeys()))
        {
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
