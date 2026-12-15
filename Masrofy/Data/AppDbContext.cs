using Masrofy.Models;
using Microsoft.EntityFrameworkCore;

namespace Masrofy.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<EmailToken> EmailTokens => Set<EmailToken>();
    public DbSet<Family> Families => Set<Family>();
    public DbSet<Settings> Settings => Set<Settings>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<FixedItem> Fixed => Set<FixedItem>();
    public DbSet<FixedPayment> Payments => Set<FixedPayment>();
    public DbSet<CategoryBudget> CategoryBudgets => Set<CategoryBudget>();
    public DbSet<IncomeEntry> IncomeEntries => Set<IncomeEntry>();
    public DbSet<CustomCategory> CustomCategories => Set<CustomCategory>();
    public DbSet<GoogleGmailAccount> GoogleGmailAccounts => Set<GoogleGmailAccount>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(u => u.NormalizedUsername).IsUnique();
        b.Entity<User>().HasIndex(u => u.Email).IsUnique().HasFilter("[Email] IS NOT NULL");
        b.Entity<User>().Property(u => u.Email).HasMaxLength(254);
        b.Entity<User>().Property(u => u.ExternalProvider).HasMaxLength(32);
        b.Entity<User>().HasIndex(u => u.FamilyId);
        b.Entity<EmailToken>().HasIndex(t => new { t.UserId, t.Purpose });
        b.Entity<EmailToken>().HasIndex(t => t.TokenHash).IsUnique();
        b.Entity<EmailToken>().Property(t => t.Purpose).HasMaxLength(16);
        b.Entity<EmailToken>().Property(t => t.TokenHash).HasMaxLength(64);
        b.Entity<Family>().HasIndex(f => f.Code).IsUnique();
        b.Entity<Family>().Property(f => f.Code).HasMaxLength(12);
        b.Entity<Family>().Property(f => f.Name).HasMaxLength(60);
        b.Entity<Settings>().HasIndex(s => s.UserId).IsUnique();
        b.Entity<Settings>().Property(s => s.Currency).HasMaxLength(16);
        b.Entity<Settings>().Property(s => s.Income).HasPrecision(18, 2);
        b.Entity<Expense>().HasIndex(e => new { e.UserId, e.Date });
        b.Entity<Expense>().Property(e => e.Cat).HasMaxLength(40);
        b.Entity<Expense>().Property(e => e.Note).HasMaxLength(200);
        b.Entity<Expense>().Property(e => e.Amount).HasPrecision(18, 2);
        b.Entity<FixedItem>().HasIndex(f => f.UserId);
        b.Entity<FixedItem>().Property(f => f.Name).HasMaxLength(60);
        b.Entity<FixedItem>().Property(f => f.Amount).HasPrecision(18, 2);
        b.Entity<FixedPayment>().HasIndex(p => new { p.FixedItemId, p.Month }).IsUnique();
        b.Entity<FixedPayment>().HasIndex(p => p.Month);
        b.Entity<FixedItem>().HasMany(f => f.Payments).WithOne().HasForeignKey(p => p.FixedItemId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CategoryBudget>().HasIndex(c => new { c.UserId, c.Cat }).IsUnique();
        b.Entity<CategoryBudget>().Property(c => c.Cat).HasMaxLength(40);
        b.Entity<CategoryBudget>().Property(c => c.Limit).HasPrecision(18, 2);
        b.Entity<IncomeEntry>().HasIndex(i => new { i.UserId, i.Date });
        b.Entity<IncomeEntry>().Property(i => i.Note).HasMaxLength(200);
        b.Entity<IncomeEntry>().Property(i => i.Amount).HasPrecision(18, 2);
        b.Entity<CustomCategory>().HasIndex(c => new { c.UserId, c.Name }).IsUnique();
        b.Entity<CustomCategory>().Property(c => c.Name).HasMaxLength(40);

        b.Entity<GoogleGmailAccount>().HasIndex(g => new { g.UserId, g.GoogleEmail }).IsUnique();
        b.Entity<GoogleGmailAccount>().Property(g => g.GoogleEmail).HasMaxLength(254);
        b.Entity<GoogleGmailAccount>().Property(g => g.RefreshTokenEncrypted).HasMaxLength(2048);
        b.Entity<GoogleGmailAccount>().Property(g => g.AccessTokenEncrypted).HasMaxLength(2048);
        b.Entity<GoogleGmailAccount>().Property(g => g.Scopes).HasMaxLength(500);
        b.Entity<GoogleGmailAccount>().Property(g => g.LastError).HasMaxLength(500);
    }
}
