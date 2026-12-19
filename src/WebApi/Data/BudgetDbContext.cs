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
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Instrument> Instruments => Set<Instrument>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<Snapshot> Snapshots => Set<Snapshot>();
    public DbSet<SnapshotLine> SnapshotLines => Set<SnapshotLine>();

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

        // Portfolio facts (docs/portfolio-design.md, section 4). Rows are never updated or deleted; a batch is reverted instead.
        modelBuilder.Entity<Account>().ToTable("Account", t => t.HasCheckConstraint("CK_Account_Dates", "\"Closed\" IS NULL OR \"Opened\" IS NULL OR \"Closed\" >= \"Opened\""));
        modelBuilder.Entity<Instrument>().ToTable("Instrument", t => t.HasCheckConstraint("CK_Instrument_Named", "\"Symbol\" IS NOT NULL OR \"Name\" IS NOT NULL"));
        modelBuilder.Entity<Instrument>().HasIndex(i => i.Symbol).HasFilter("\"Symbol\" IS NOT NULL").IsUnique().HasDatabaseName("IX_Instrument_Symbol");
        modelBuilder.Entity<ImportBatch>().ToTable("ImportBatch", t =>
        {
            t.HasCheckConstraint("CK_ImportBatch_Import", "\"Kind\" <> 0 OR (\"Sha256\" IS NOT NULL AND \"ReaderVersion\" IS NOT NULL AND \"ContentHash\" IS NOT NULL)");
            t.HasCheckConstraint("CK_ImportBatch_Reverted", "\"RevertedAt\" IS NULL OR \"RevertedAt\" >= \"RecordedAt\"");
        });
        // One current batch per source file: the same file cannot be live twice, while a reverted batch leaves room for its restatement.
        modelBuilder.Entity<ImportBatch>().HasIndex(b => b.Sha256).HasFilter("\"Sha256\" IS NOT NULL AND \"RevertedAt\" IS NULL").IsUnique();
        modelBuilder.Entity<ImportBatch>().HasIndex(b => b.RecordedAt);
        modelBuilder.Entity<LedgerEntry>().ToTable("LedgerEntry");
        modelBuilder.Entity<Snapshot>().ToTable("Snapshot");
        modelBuilder.Entity<SnapshotLine>().ToTable("SnapshotLine");

        // Deleting a lookup row (vendor, category, ...) must never silently delete the entries and budgets that use it, so
        // every foreign key refuses the delete instead (SQL "NO ACTION"). The lookup controllers answer 409 first; this is
        // what protects the data from anything that bypasses them. A new relationship gets the same rule by default.
        foreach (var foreignKey in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetForeignKeys()))
        {
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
