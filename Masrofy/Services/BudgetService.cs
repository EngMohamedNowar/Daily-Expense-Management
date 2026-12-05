using System.Globalization;
using Masrofy.Data;
using Masrofy.Models;
using Microsoft.EntityFrameworkCore;

namespace Masrofy.Services;

public class BudgetService(AppDbContext db)
{
    private static readonly string[] BuiltInCategories =
        ["طعام", "مواصلات", "فواتير", "صحة", "ترفيه", "ملابس", "تعليم", "أخرى"];

    public async Task<MonthDataDto> GetMonthAsync(int uid, string month, CancellationToken ct)
    {
        var from = ParseMonth(month);
        var to = from.AddMonths(1);
        var ids = await MemberIdsAsync(uid, ct);

        var own = await db.Settings.FirstOrDefaultAsync(s => s.UserId == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        var baseIncome = (await db.Settings.AsNoTracking().Where(s => ids.Contains(s.UserId)).ToListAsync(ct))
            .Sum(s => s.Income);

        var usernames = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Username, ct);

        var expenses = (await db.Expenses.AsNoTracking()
                .Where(e => ids.Contains(e.UserId) && e.Date >= from && e.Date < to).ToListAsync(ct))
            .OrderByDescending(e => e.Date).ThenByDescending(e => e.Id)
            .Select(e => new ExpenseDto(e.Id, e.Amount, e.Cat, e.Date, e.Note, Username(usernames, e.UserId))).ToList();

        var items = (await db.Fixed.AsNoTracking().Where(f => ids.Contains(f.UserId)).ToListAsync(ct))
            .OrderBy(f => f.Day).ThenBy(f => f.Id).ToList();
        var fixedIds = items.Select(f => f.Id).ToList();
        var paid = (await db.Payments.AsNoTracking()
                .Where(p => p.Month == month && fixedIds.Contains(p.FixedItemId)).Select(p => p.FixedItemId).ToListAsync(ct))
            .ToHashSet();

        var incomeEntries = (await db.IncomeEntries.AsNoTracking()
                .Where(i => ids.Contains(i.UserId) && i.Date >= from && i.Date < to).ToListAsync(ct))
            .OrderByDescending(i => i.Date).ThenByDescending(i => i.Id)
            .Select(i => new IncomeEntryDto(i.Id, i.Amount, i.Date, i.Note, Username(usernames, i.UserId))).ToList();

        var spentByCat = expenses.GroupBy(e => e.Cat).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
        var budgets = (await db.CategoryBudgets.AsNoTracking().Where(c => ids.Contains(c.UserId)).ToListAsync(ct))
            .GroupBy(c => c.Cat)
            .Select(g => new CategoryBudgetDto(g.Key, g.Sum(c => c.Limit), spentByCat.GetValueOrDefault(g.Key)))
            .OrderBy(b => b.Cat).ToList();

        var totalIncome = baseIncome + incomeEntries.Sum(i => i.Amount);
        var members = ids.Count > 1
            ? await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).OrderBy(u => u.Id).Select(u => u.Username).ToListAsync(ct)
            : [];
        if (!own.CategoriesInitialized)
        {
            var existing = await db.CustomCategories.Where(c => c.UserId == uid).Select(c => c.Name).ToListAsync(ct);
            foreach (var b in BuiltInCategories)
                if (!existing.Contains(b)) db.CustomCategories.Add(new CustomCategory { UserId = uid, Name = b });
            own.CategoriesInitialized = true;
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { db.ChangeTracker.Clear(); }
        }

        var categories = await db.CustomCategories.AsNoTracking()
            .Where(c => c.UserId == uid).OrderBy(c => c.Id).Select(c => c.Name).ToListAsync(ct);

        return new MonthDataDto(totalIncome, baseIncome, own.SavePct, own.Currency,
            expenses, items.Select(f => new FixedDto(f.Id, f.Name, f.Amount, f.Day, paid.Contains(f.Id), Username(usernames, f.UserId))).ToList(),
            budgets, incomeEntries, members, categories);
    }

    public async Task<IReadOnlyList<HistoryPointDto>> GetHistoryAsync(int uid, int months, CancellationToken ct)
    {
        months = Math.Clamp(months, 1, 36);
        var ids = await MemberIdsAsync(uid, ct);
        var settings = await db.Settings.AsNoTracking().Where(s => ids.Contains(s.UserId)).ToListAsync(ct);
        var baseIncome = settings.Sum(s => s.Income);
        var expenses = await db.Expenses.AsNoTracking().Where(e => ids.Contains(e.UserId)).ToListAsync(ct);
        var fixedItems = await db.Fixed.AsNoTracking().Where(f => ids.Contains(f.UserId)).ToListAsync(ct);
        var fixedIds = fixedItems.Select(f => f.Id).ToList();
        var payments = await db.Payments.AsNoTracking().Where(p => fixedIds.Contains(p.FixedItemId)).ToListAsync(ct);
        var incomeEntries = await db.IncomeEntries.AsNoTracking().Where(i => ids.Contains(i.UserId)).ToListAsync(ct);

        var today = DateTime.UtcNow;
        var result = new List<HistoryPointDto>(months);
        for (var i = months - 1; i >= 0; i--)
        {
            var start = new DateOnly(today.Year, today.Month, 1).AddMonths(-i);
            var end = start.AddMonths(1);
            var key = start.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var spent = expenses.Where(e => e.Date >= start && e.Date < end).Sum(e => e.Amount);
            var extras = incomeEntries.Where(x => x.Date >= start && x.Date < end).Sum(x => x.Amount);
            var ft = fixedItems.Sum(f => f.Amount);
            result.Add(new HistoryPointDto(key, baseIncome + extras, spent, ft));
        }
        return result;
    }

    public async Task UpdateSettingsAsync(int uid, SettingsRequest r, CancellationToken ct)
    {
        if (r.Income < 0 || r.Income > 1_000_000_000m) throw new AppException(400, "err.invalidIncome");
        if (r.SavePct is < 0 or > 100) throw new AppException(400, "err.invalidSavePct");
        var currency = (r.Currency ?? "").Trim();
        if (currency.Length is 0 or > 16) throw new AppException(400, "err.invalidCurrency");
        var s = await db.Settings.FirstAsync(x => x.UserId == uid, ct);
        s.Income = r.Income;
        s.SavePct = r.SavePct;
        s.Currency = currency;
        await db.SaveChangesAsync(ct);
    }

    public async Task AddExpenseAsync(int uid, ExpenseRequest r, CancellationToken ct)
    {
        ValidateExpense(r);
        db.Expenses.Add(new Expense { UserId = uid, Amount = r.Amount, Cat = (r.Cat ?? "").Trim(), Date = r.Date, Note = (r.Note ?? "").Trim() });
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateExpenseAsync(int uid, int id, ExpenseRequest r, CancellationToken ct)
    {
        ValidateExpense(r);
        var e = await db.Expenses.FirstOrDefaultAsync(x => x.Id == id && x.UserId == uid, ct)
            ?? throw new AppException(404, "err.expenseNotFound");
        e.Amount = r.Amount;
        e.Cat = (r.Cat ?? "").Trim();
        e.Date = r.Date;
        e.Note = (r.Note ?? "").Trim();
        await db.SaveChangesAsync(ct);
    }

    public Task<int> DeleteExpenseAsync(int uid, int id, CancellationToken ct) =>
        db.Expenses.Where(e => e.Id == id && e.UserId == uid).ExecuteDeleteAsync(ct);

    public async Task AddFixedAsync(int uid, FixedRequest r, CancellationToken ct)
    {
        CheckAmount(r.Amount);
        var name = (r.Name ?? "").Trim();
        if (name.Length is 0 or > 60) throw new AppException(400, "err.invalidFixedName");
        if (r.Day is < 0 or > 31) throw new AppException(400, "err.invalidDay");
        db.Fixed.Add(new FixedItem { UserId = uid, Name = name, Amount = r.Amount, Day = r.Day });
        await db.SaveChangesAsync(ct);
    }

    public Task<int> DeleteFixedAsync(int uid, int id, CancellationToken ct) =>
        db.Fixed.Where(f => f.Id == id && f.UserId == uid).ExecuteDeleteAsync(ct);

    public async Task SetPaidAsync(int uid, int id, string month, bool paid, CancellationToken ct)
    {
        ParseMonth(month);
        var ids = await MemberIdsAsync(uid, ct);
        if (!await db.Fixed.AnyAsync(f => f.Id == id && ids.Contains(f.UserId), ct))
            throw new AppException(404, "err.notFound");
        var cur = await db.Payments.FirstOrDefaultAsync(p => p.FixedItemId == id && p.Month == month, ct);
        if (paid && cur is null) db.Payments.Add(new FixedPayment { FixedItemId = id, Month = month });
        else if (!paid && cur is not null) db.Payments.Remove(cur);
        await db.SaveChangesAsync(ct);
    }

    public async Task ReplaceBudgetsAsync(int uid, IReadOnlyList<CategoryBudgetRequest> budgets, CancellationToken ct)
    {
        if (budgets.Count > 50) throw new AppException(400, "err.tooManyCats");
        var cleaned = new List<CategoryBudget>(budgets.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in budgets)
        {
            var cat = (b.Cat ?? "").Trim();
            if (cat.Length is 0 or > 40) throw new AppException(400, "err.invalidCat");
            if (b.Limit <= 0 || b.Limit > 1_000_000_000m) throw new AppException(400, "err.invalidLimit");
            if (!seen.Add(cat)) throw new AppException(400, "err.dupCat");
            cleaned.Add(new CategoryBudget { UserId = uid, Cat = cat, Limit = b.Limit });
        }
        await db.CategoryBudgets.Where(c => c.UserId == uid).ExecuteDeleteAsync(ct);
        db.CategoryBudgets.AddRange(cleaned);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddIncomeEntryAsync(int uid, IncomeEntryRequest r, CancellationToken ct)
    {
        CheckAmount(r.Amount);
        var note = (r.Note ?? "").Trim();
        if (note.Length > 200) throw new AppException(400, "err.noteTooLong");
        db.IncomeEntries.Add(new IncomeEntry { UserId = uid, Amount = r.Amount, Date = r.Date, Note = note });
        await db.SaveChangesAsync(ct);
    }

    public Task<int> DeleteIncomeEntryAsync(int uid, int id, CancellationToken ct) =>
        db.IncomeEntries.Where(i => i.Id == id && i.UserId == uid).ExecuteDeleteAsync(ct);

    public async Task AddCategoryAsync(int uid, string? name, CancellationToken ct)
    {
        var cat = (name ?? "").Trim();
        if (cat.Length is 0 or > 40) throw new AppException(400, "err.invalidCat");
        if (await db.CustomCategories.AnyAsync(c => c.UserId == uid && c.Name == cat, ct))
            throw new AppException(400, "err.dupCat");
        if (await db.CustomCategories.CountAsync(c => c.UserId == uid, ct) >= 50)
            throw new AppException(400, "err.tooManyCats");
        db.CustomCategories.Add(new CustomCategory { UserId = uid, Name = cat });
        await db.SaveChangesAsync(ct);
    }

    public async Task RenameCategoryAsync(int uid, string? oldName, string? newName, CancellationToken ct)
    {
        var oldCat = (oldName ?? "").Trim();
        var cat = (newName ?? "").Trim();
        if (oldCat.Length is 0 or > 40 || cat.Length is 0 or > 40) throw new AppException(400, "err.invalidCat");
        if (oldCat == cat) return;
        var item = await db.CustomCategories.FirstOrDefaultAsync(c => c.UserId == uid && c.Name == oldCat, ct)
            ?? throw new AppException(404, "err.invalidCat");
        if (await db.CustomCategories.AnyAsync(c => c.UserId == uid && c.Name == cat, ct))
            throw new AppException(400, "err.dupCat");
        item.Name = cat;
        await db.SaveChangesAsync(ct);
        await db.Expenses.Where(e => e.UserId == uid && e.Cat == oldCat)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Cat, cat), ct);
        await db.CategoryBudgets.Where(b => b.UserId == uid && b.Cat == oldCat)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Cat, cat), ct);
    }

    public async Task<int> DeleteCategoryAsync(int uid, string? name, CancellationToken ct)
    {
        var cat = (name ?? "").Trim();
        if (cat.Length == 0) return 0;
        await db.CategoryBudgets.Where(b => b.UserId == uid && b.Cat == cat).ExecuteDeleteAsync(ct);
        return await db.CustomCategories.Where(c => c.UserId == uid && c.Name == cat).ExecuteDeleteAsync(ct);
    }

    private static void ValidateExpense(ExpenseRequest r)
    {
        CheckAmount(r.Amount);
        var cat = (r.Cat ?? "").Trim();
        var note = (r.Note ?? "").Trim();
        if (cat.Length is 0 or > 40) throw new AppException(400, "err.invalidCat");
        if (note.Length > 200) throw new AppException(400, "err.noteTooLong");
    }

    private static void CheckAmount(decimal a)
    {
        if (a <= 0 || a > 1_000_000_000m) throw new AppException(400, "err.invalidAmount");
    }

    private static string? Username(Dictionary<int, string> map, int userId) =>
        map.TryGetValue(userId, out var name) ? name : null;

    private async Task<List<int>> MemberIdsAsync(int uid, CancellationToken ct)
    {
        var familyId = await db.Users.Where(u => u.Id == uid).Select(u => u.FamilyId).FirstOrDefaultAsync(ct);
        if (familyId is null) return [uid];
        var members = await db.Users.AsNoTracking().Where(u => u.FamilyId == familyId)
            .Select(u => u.Id).ToListAsync(ct);
        return members.Count > 0 ? members : [uid];
    }

    private static DateOnly ParseMonth(string m) =>
        DateOnly.TryParseExact(m + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d : throw new AppException(400, "err.invalidMonth");
}
