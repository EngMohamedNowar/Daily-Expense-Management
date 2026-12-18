namespace Masrofy.Models;

public class GoogleGmailAccount
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string GoogleEmail { get; set; } = "";
    public string RefreshTokenEncrypted { get; set; } = "";
    public string AccessTokenEncrypted { get; set; } = "";
    public DateTime AccessTokenExpiresAt { get; set; }
    public string Scopes { get; set; } = "";
    public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;
    public bool NeedsReconnect { get; set; }
    public DateTime? LastErrorAt { get; set; }
    public string? LastError { get; set; }
}

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string NormalizedUsername { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string? Email { get; set; }
    public bool EmailVerified { get; set; }
    public string? ExternalProvider { get; set; }
    public string? AuthStamp { get; set; }
    public string? TwoFactorSecret { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? FamilyId { get; set; }
    public Family? Family { get; set; }
}

public class EmailToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Purpose { get; set; } = ""; // "verify" | "reset"
    public string TokenHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Family
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int OwnerUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Settings
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public decimal Income { get; set; }
    public int SavePct { get; set; } = 20;
    public string Currency { get; set; } = "جنيه";
    public bool CategoriesInitialized { get; set; }
}

public class CustomCategory
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Expense
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public decimal Amount { get; set; }
    public string Cat { get; set; } = "";
    public DateOnly Date { get; set; }
    public string Note { get; set; } = "";
    public string? ClientKey { get; set; }
}

public class RecurringExpense
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public decimal Amount { get; set; }
    public string Cat { get; set; } = "";
    public string Note { get; set; } = "";
    public int Day { get; set; }
    public DateOnly StartsOn { get; set; }
    public bool Active { get; set; } = true;
    public List<RecurringExpenseLog> Logs { get; set; } = [];
}

public class RecurringExpenseLog
{
    public int Id { get; set; }
    public int RecurringExpenseId { get; set; }
    public string Month { get; set; } = "";
    public DateOnly ExpenseDate { get; set; }
    public RecurringExpense? RecurringExpense { get; set; }
}

public class SavingsGoal
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public decimal TargetAmount { get; set; }
    public decimal SavedAmount { get; set; }
    public DateOnly TargetDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class FixedItem
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public decimal Amount { get; set; }
    public int Day { get; set; }
    public List<FixedPayment> Payments { get; set; } = [];
}

public class FixedPayment
{
    public int Id { get; set; }
    public int FixedItemId { get; set; }
    public string Month { get; set; } = ""; // yyyy-MM
}

public class CategoryBudget
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Cat { get; set; } = "";
    public decimal Limit { get; set; }
}

public class IncomeEntry
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public string Note { get; set; } = "";
}
