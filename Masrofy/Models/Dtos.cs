namespace Masrofy.Models;

public class AppException(int status, string message) : Exception(message)
{
    public int Status => status;
}

public record Credentials(string? Username, string? Password, string? Email);
public record CodeRequest(string? Code);
public record ResetRequest(string? Token, string? Password);
public record ForgotRequest(string? Email);
public record MeDto(string Username, string? Email, bool EmailVerified, bool External, bool TwoFactor);
public record TwoFactorSetupDto(string Secret, string OtpAuthUri);
public record SettingsRequest(decimal Income, int SavePct, string? Currency);
public record ExpenseRequest(decimal Amount, string Cat, DateOnly Date, string? Note, string? ClientKey = null);
public record RecurringExpenseRequest(string Name, decimal Amount, string Cat, string? Note, int Day);
public record SavingsGoalRequest(string Name, decimal TargetAmount, decimal SavedAmount, DateOnly TargetDate);
public record FixedRequest(string Name, decimal Amount, int Day);
public record CategoryBudgetRequest(string Cat, decimal Limit);
public record IncomeEntryRequest(decimal Amount, DateOnly Date, string? Note);
public record CategoryRequest(string? Name);
public record CategoryRenameRequest(string? Name, string? NewName);
public record PasswordChangeRequest(string? OldPassword, string? NewPassword);
public record FamilyCreateRequest(string? Name);
public record FamilyJoinRequest(string? Code);

public record GmailAccountDto(int Id, string GoogleEmail, bool NeedsReconnect, DateTime ConnectedAt, string? LastError);
public record SendEmailRequest(string To, string Subject, string HtmlBody, string? TextBody);

public record ExpenseDto(int Id, decimal Amount, string Cat, DateOnly Date, string Note, string? User);
public record RecurringExpenseDto(int Id, string Name, decimal Amount, string Cat, string Note, int Day, bool Active);
public record SavingsGoalDto(int Id, string Name, decimal TargetAmount, decimal SavedAmount, DateOnly TargetDate);
public record CategoryComparisonDto(string Cat, decimal Current, decimal Previous, int ChangePercent);
public record FixedDto(int Id, string Name, decimal Amount, int Day, bool Paid, string? User);
public record CategoryBudgetDto(string Cat, decimal Limit, decimal Spent);
public record IncomeEntryDto(int Id, decimal Amount, DateOnly Date, string Note, string? User);
public record FamilyDto(string Code, string Name, string Owner, IReadOnlyList<string> Members);
public record HistoryPointDto(string Month, decimal Income, decimal Spent, decimal FixedTotal);

public record MonthDataDto(
    decimal Income,
    decimal BaseIncome,
    int SavePct,
    string Currency,
    IReadOnlyList<ExpenseDto> Expenses,
    IReadOnlyList<FixedDto> Fixed,
    IReadOnlyList<CategoryBudgetDto> Budgets,
    IReadOnlyList<IncomeEntryDto> IncomeEntries,
    IReadOnlyList<string> Members,
    IReadOnlyList<string> Categories);
