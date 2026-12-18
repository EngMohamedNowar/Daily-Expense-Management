using Masrofy.Models;
using Masrofy.Services;

namespace Masrofy.Tests;

public class BudgetServiceTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly BudgetService _svc;
    private readonly AccountService _acc;
    private readonly int _uid;
    private readonly CancellationToken _ct = CancellationToken.None;

    public BudgetServiceTests()
    {
        _svc = new BudgetService(_db.Db);
        _acc = _db.Accounts();
        _uid = _acc.RegisterAsync("tester01", "password1", _ct).GetAwaiter().GetResult().Id;
    }

    public void Dispose() => _db.Dispose();

    private static DateOnly Day(int y, int m, int d) => new(y, m, d);

    [Fact]
    public async Task AddExpense_ThenGetMonth_ReturnsIt()
    {
        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(150, "طعام", Day(2026, 11, 5), "غدا"), _ct);
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Single(data.Expenses);
        Assert.Equal(150, data.Expenses[0].Amount);
        Assert.Equal("طعام", data.Expenses[0].Cat);
    }

    [Fact]
    public async Task AddExpense_WithSameClientKey_IsIdempotent()
    {
        var request = new ExpenseRequest(250, "طعام", Day(2026, 11, 5), "Lunch", "device-key-1");
        await _svc.AddExpenseAsync(_uid, request, _ct);
        await _svc.AddExpenseAsync(_uid, request, _ct);
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Single(data.Expenses);
    }

    [Fact]
    public async Task RecurringExpense_IsLoggedOnceAfterItsDueDay()
    {
        var now = DateTime.UtcNow;
        var month = new DateOnly(now.Year, now.Month, 1);
        _db.Db.RecurringExpenses.Add(new RecurringExpense
        {
            UserId = _uid, Name = "Monthly pass", Amount = 125, Cat = "مواصلات",
            Day = Math.Max(1, now.Day - 1), StartsOn = month
        });
        await _db.Db.SaveChangesAsync(_ct);

        var first = await _svc.GetMonthAsync(_uid, month.ToString("yyyy-MM"), _ct);
        var second = await _svc.GetMonthAsync(_uid, month.ToString("yyyy-MM"), _ct);

        Assert.Single(first.Expenses);
        Assert.Single(second.Expenses);
        Assert.Equal(125, second.Expenses[0].Amount);
        Assert.Equal("Monthly pass", (await _svc.GetRecurringExpensesAsync(_uid, _ct)).Single().Name);
    }

    [Fact]
    public async Task UpdateExpense_ChangesValues()
    {
        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(100, "طعام", Day(2026, 11, 5), null), _ct);
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        var id = data.Expenses[0].Id;

        await _svc.UpdateExpenseAsync(_uid, id, new ExpenseRequest(250, "مواصلات", Day(2026, 11, 6), "أوبر"), _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        var e = Assert.Single(data.Expenses);
        Assert.Equal(250, e.Amount);
        Assert.Equal("مواصلات", e.Cat);
        Assert.Equal(Day(2026, 11, 6), e.Date);
        Assert.Equal("أوبر", e.Note);
    }

    [Fact]
    public async Task UpdateExpense_OtherUser_Throws404()
    {
        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(100, "طعام", Day(2026, 11, 5), null), _ct);
        var other = await _acc.RegisterAsync("other001", "password1", _ct);
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.UpdateExpenseAsync(other.Id, data.Expenses[0].Id, new ExpenseRequest(1, "طعام", Day(2026, 11, 5), null), _ct));
        Assert.Equal(404, ex.Status);
    }

    [Fact]
    public async Task DeleteExpense_RemovesOnlyOwn()
    {
        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(100, "طعام", Day(2026, 11, 5), null), _ct);
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        await _svc.DeleteExpenseAsync(_uid, data.Expenses[0].Id, _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Empty(data.Expenses);
    }

    [Fact]
    public async Task InvalidAmount_Throws400()
    {
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.AddExpenseAsync(_uid, new ExpenseRequest(0, "طعام", Day(2026, 11, 5), null), _ct));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task UpdateSettings_ValidationAndCurrency()
    {
        await _svc.UpdateSettingsAsync(_uid, new SettingsRequest(5000, 30, "دولار"), _ct);
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Equal(5000, data.Income);
        Assert.Equal(30, data.SavePct);
        Assert.Equal("دولار", data.Currency);

        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.UpdateSettingsAsync(_uid, new SettingsRequest(5000, 150, "دولار"), _ct));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task CategoryBudgets_TrackSpentAndReplace()
    {
        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(400, "طعام", Day(2026, 11, 5), null), _ct);
        await _svc.ReplaceBudgetsAsync(_uid,
        [
            new CategoryBudgetRequest("طعام", 500),
            new CategoryBudgetRequest("ترفيه", 200)
        ], _ct);

        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Equal(2, data.Budgets.Count);
        var food = data.Budgets.First(b => b.Cat == "طعام");
        Assert.Equal(500, food.Limit);
        Assert.Equal(400, food.Spent);

        await _svc.ReplaceBudgetsAsync(_uid, [new CategoryBudgetRequest("صحة", 100)], _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Single(data.Budgets);
        Assert.Equal("صحة", data.Budgets[0].Cat);
    }

    [Fact]
    public async Task DuplicateBudgetCat_Throws400()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.ReplaceBudgetsAsync(_uid,
        [
            new CategoryBudgetRequest("طعام", 100),
            new CategoryBudgetRequest("طعام", 200)
        ], _ct));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task IncomeEntries_AddToTotalIncome()
    {
        await _svc.UpdateSettingsAsync(_uid, new SettingsRequest(1000, 20, "جنيه"), _ct);
        await _svc.AddIncomeEntryAsync(_uid, new IncomeEntryRequest(500, Day(2026, 11, 10), "مكافأة"), _ct);
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Equal(1500, data.Income);
        Assert.Equal(1000, data.BaseIncome);
        Assert.Single(data.IncomeEntries);

        await _svc.DeleteIncomeEntryAsync(_uid, data.IncomeEntries[0].Id, _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Equal(1000, data.Income);
        Assert.Empty(data.IncomeEntries);
    }

    [Fact]
    public async Task FixedPayment_PaidToggle()
    {
        await _svc.AddFixedAsync(_uid, new FixedRequest("إيجار", 2000, 1), _ct);
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        var id = data.Fixed[0].Id;
        Assert.False(data.Fixed[0].Paid);

        await _svc.SetPaidAsync(_uid, id, "2026-11", true, _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.True(data.Fixed[0].Paid);

        await _svc.SetPaidAsync(_uid, id, "2026-11", false, _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.False(data.Fixed[0].Paid);
    }

    [Fact]
    public async Task History_ReturnsRequestedMonthsInOrder()
    {
        var today = DateTime.UtcNow;
        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        var prevMonth = thisMonth.AddMonths(-1);
        var prev2Month = thisMonth.AddMonths(-2);
        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(100, "طعام", Day(prevMonth.Year, prevMonth.Month, 5), null), _ct);
        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(300, "طعام", Day(thisMonth.Year, thisMonth.Month, 5), null), _ct);
        var hist = await _svc.GetHistoryAsync(_uid, 3, _ct);
        Assert.Equal(3, hist.Count);
        Assert.Equal(prev2Month.ToString("yyyy-MM"), hist[0].Month);
        Assert.Equal(thisMonth.ToString("yyyy-MM"), hist[2].Month);
        Assert.Equal(300, hist[2].Spent);
        Assert.Equal(100, hist[1].Spent);
        Assert.Equal(0, hist[0].Spent);
    }

    [Fact]
    public async Task Comparison_ReturnsCategorySpendChangeFromPreviousMonth()
    {
        var first = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var previous = first.AddMonths(-1);
        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(100, "طعام", previous.AddDays(4), null), _ct);
        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(120, "طعام", first.AddDays(4), null), _ct);

        var comparison = await _svc.GetCategoryComparisonAsync(_uid, first.ToString("yyyy-MM"), _ct);

        var food = Assert.Single(comparison);
        Assert.Equal(100, food.Previous);
        Assert.Equal(120, food.Current);
        Assert.Equal(20, food.ChangePercent);
    }

    [Fact]
    public async Task SavingsGoals_AreSavedAndUpdated()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(3);
        await _svc.AddSavingsGoalAsync(_uid, new SavingsGoalRequest("Emergency fund", 1000, 200, date), _ct);
        var goal = Assert.Single(await _svc.GetSavingsGoalsAsync(_uid, _ct));
        await _svc.UpdateSavingsGoalAsync(_uid, goal.Id,
            new SavingsGoalRequest(goal.Name, goal.TargetAmount, 400, goal.TargetDate), _ct);
        Assert.Equal(400, Assert.Single(await _svc.GetSavingsGoalsAsync(_uid, _ct)).SavedAmount);
    }

    [Fact]
    public async Task FamilySharesExpenses()
    {
        var other = await _acc.RegisterAsync("partner1", "password1", _ct);
        var family = await _acc.CreateFamilyAsync(_uid, "عائلة", _ct);
        await _acc.JoinFamilyAsync(other.Id, family.Code, _ct);

        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(100, "طعام", Day(2026, 11, 5), "خاص"), _ct);
        await _svc.AddExpenseAsync(other.Id, new ExpenseRequest(250, "مواصلات", Day(2026, 11, 6), "مشترك"), _ct);

        var mine = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        var theirs = await _svc.GetMonthAsync(other.Id, "2026-11", _ct);
        Assert.Equal(2, mine.Expenses.Count);
        Assert.Equal(2, theirs.Expenses.Count);
        Assert.Equal(2, mine.Members.Count);
        Assert.Contains(mine.Expenses, e => e.User == "partner1");
    }

    [Fact]
    public async Task InvalidMonth_Throws400()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.GetMonthAsync(_uid, "2026-13", _ct));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task Categories_SeedBuiltIns_AddAndDeleteAny()
    {
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Equal(8, data.Categories.Count);
        Assert.Contains("طعام", data.Categories);

        await _svc.AddCategoryAsync(_uid, "قهوة", _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Contains("قهوة", data.Categories);

        var dup = await Assert.ThrowsAsync<AppException>(() => _svc.AddCategoryAsync(_uid, "قهوة", _ct));
        Assert.Equal(400, dup.Status);

        await _svc.DeleteCategoryAsync(_uid, "طعام", _ct);
        await _svc.DeleteCategoryAsync(_uid, "قهوة", _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.DoesNotContain("طعام", data.Categories);
        Assert.DoesNotContain("قهوة", data.Categories);
        Assert.Equal(7, data.Categories.Count);
    }

    [Fact]
    public async Task Categories_RenameMovesExpensesAndBudgets()
    {
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Contains("طعام", data.Categories);

        await _svc.AddExpenseAsync(_uid, new ExpenseRequest(120, "طعام", Day(2026, 11, 5), "غدا"), _ct);
        await _svc.ReplaceBudgetsAsync(_uid, [new CategoryBudgetRequest("طعام", 500)], _ct);

        await _svc.RenameCategoryAsync(_uid, "طعام", "أكل", _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);

        Assert.Contains("أكل", data.Categories);
        Assert.DoesNotContain("طعام", data.Categories);
        Assert.Contains(data.Expenses, e => e.Cat == "أكل");
        Assert.DoesNotContain(data.Expenses, e => e.Cat == "طعام");
        Assert.Equal("أكل", Assert.Single(data.Budgets).Cat);

        var dup = await Assert.ThrowsAsync<AppException>(() => _svc.RenameCategoryAsync(_uid, "أكل", "مواصلات", _ct));
        Assert.Equal(400, dup.Status);
        var missing = await Assert.ThrowsAsync<AppException>(() => _svc.RenameCategoryAsync(_uid, "nope", "x", _ct));
        Assert.Equal(404, missing.Status);
    }

    [Fact]
    public async Task Categories_CanDeleteAll_AndInvalidOrLimit()
    {
        var data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        foreach (var c in data.Categories.ToList()) await _svc.DeleteCategoryAsync(_uid, c, _ct);
        data = await _svc.GetMonthAsync(_uid, "2026-11", _ct);
        Assert.Empty(data.Categories);

        var bad = await Assert.ThrowsAsync<AppException>(() => _svc.AddCategoryAsync(_uid, "   ", _ct));
        Assert.Equal(400, bad.Status);

        for (var i = 0; i < 50; i++) await _svc.AddCategoryAsync(_uid, "cat" + i, _ct);
        var over = await Assert.ThrowsAsync<AppException>(() => _svc.AddCategoryAsync(_uid, "oneMore", _ct));
        Assert.Equal(400, over.Status);
    }
}
