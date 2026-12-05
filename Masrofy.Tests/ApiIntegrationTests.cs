using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Masrofy.Data;
using Masrofy.Models;
using Masrofy.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Masrofy.Tests;

public class ApiIntegrationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ApiIntegrationTests(ApiFactory factory) => _factory = factory;

    private HttpClient NewClient() => _factory.CreateClient();

    private HttpClient NewClient(WebApplicationFactoryClientOptions options) => _factory.CreateClient(options);

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var client = NewClient();
        var r = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    [Fact]
    public async Task Data_WithoutAuth_Returns401()
    {
        var client = NewClient();
        var r = await client.GetAsync("/api/data?month=2026-11");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task RegisterLoginAndCRUD_Flow()
    {
        var client = NewClient();
        var user = "u" + Guid.NewGuid().ToString("N")[..10];

        var reg = await client.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);

        var me = await client.GetFromJsonAsync<Me>("/api/me");
        Assert.Equal(user, me!.Username);

        var add = await client.PostAsJsonAsync("/api/expenses",
            new { amount = 120.5, cat = "طعام", date = "2026-11-10", note = "غداء" });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);

        var data = await client.GetFromJsonAsync<MonthData>("/api/data?month=2026-11");
        Assert.NotNull(data);
        var exp = Assert.Single(data!.Expenses);
        Assert.Equal(120.5m, exp.Amount);

        var edit = await client.PutAsJsonAsync($"/api/expenses/{exp.Id}",
            new { amount = 200, cat = "ترفيه", date = "2026-11-11", note = "متحف" });
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);

        data = await client.GetFromJsonAsync<MonthData>("/api/data?month=2026-11");
        exp = Assert.Single(data!.Expenses);
        Assert.Equal(200, exp.Amount);
        Assert.Equal("ترفيه", exp.Cat);

        var del = await client.DeleteAsync($"/api/expenses/{exp.Id}");
        Assert.Equal(HttpStatusCode.OK, del.StatusCode);

        data = await client.GetFromJsonAsync<MonthData>("/api/data?month=2026-11");
        Assert.Empty(data!.Expenses);
    }

    [Fact]
    public async Task SettingsAndBudgets_RoundTrip()
    {
        var client = NewClient();
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        await client.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });

        var put = await client.PutAsJsonAsync("/api/settings",
            new { income = 7500, savePct = 25, currency = "دولار" });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var data = await client.GetFromJsonAsync<MonthData>("/api/data?month=2026-11");
        Assert.Equal(7500, data!.Income);
        Assert.Equal("دولار", data.Currency);

        var budgets = await client.PutAsJsonAsync("/api/budgets",
            new[] { new { cat = "طعام", limit = 1500 } });
        Assert.Equal(HttpStatusCode.OK, budgets.StatusCode);

        data = await client.GetFromJsonAsync<MonthData>("/api/data?month=2026-11");
        Assert.Single(data!.Budgets);
        Assert.Equal(1500, data.Budgets[0].Limit);
    }

    [Fact]
    public async Task History_ReturnsSeries()
    {
        var client = NewClient();
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        await client.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });
        var hist = await client.GetFromJsonAsync<List<HistoryPoint>>("/api/history?months=6");
        Assert.NotNull(hist);
        Assert.Equal(6, hist!.Count);
    }

    [Fact]
    public async Task PasswordChange_Works()
    {
        var client = NewClient();
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        await client.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });

        var change = await client.PostAsJsonAsync("/api/password",
            new { oldPassword = "password1", newPassword = "newpass99" });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);

        var client2 = NewClient();
        var login = await client2.PostAsJsonAsync("/api/login", new { username = user, password = "newpass99" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Csrf_CrossOriginPost_Rejected()
    {
        var client = NewClient();
        client.DefaultRequestHeaders.Referrer = new Uri("https://evil.example/steal");
        var r = await client.PostAsJsonAsync("/api/login", new { username = "x", password = "password1" });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Csrf_SameOriginPost_Allowed()
    {
        var client = NewClient();
        client.DefaultRequestHeaders.Referrer = new Uri(_factory.Server.BaseAddress!.ToString());
        var r = await client.PostAsJsonAsync("/api/login", new { username = "x", password = "password1" });
        Assert.NotEqual(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Family_Endpoints_Work()
    {
        var clientA = NewClient();
        var clientB = NewClient();
        var a = "u" + Guid.NewGuid().ToString("N")[..10];
        var b = "u" + Guid.NewGuid().ToString("N")[..10];
        await clientA.PostAsJsonAsync("/api/register", new { username = a, password = "password1" });
        await clientB.PostAsJsonAsync("/api/register", new { username = b, password = "password1" });

        var create = await clientA.PostAsJsonAsync("/api/family", new { name = "عائلة الاختبار" });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var fam = await create.Content.ReadFromJsonAsync<FamilyInfo>();
        Assert.NotNull(fam);

        var join = await clientB.PostAsJsonAsync("/api/family/join", new { code = fam!.Code });
        Assert.Equal(HttpStatusCode.OK, join.StatusCode);

        var famA = await clientA.GetFromJsonAsync<FamilyInfo>("/api/family");
        Assert.Equal(2, famA!.Members.Count);

        await clientA.PostAsJsonAsync("/api/expenses",
            new { amount = 50, cat = "طعام", date = "2026-11-01", note = (string?)null });
        var dataB = await clientB.GetFromJsonAsync<MonthData>("/api/data?month=2026-11");
        Assert.Single(dataB!.Expenses);
        Assert.Equal(a, dataB.Expenses[0].User);

        var leave = await clientB.PostAsync("/api/family/leave", null);
        Assert.Equal(HttpStatusCode.OK, leave.StatusCode);
    }

    [Fact]
    public async Task GoogleStatus_ReportsDisabledByDefault()
    {
        var client = NewClient();
        var status = await client.GetFromJsonAsync<GoogleStatus>("/auth/google/status");
        Assert.NotNull(status);
        Assert.False(status!.Enabled);
    }

    [Fact]
    public async Task GoogleLogin_WhenNotConfigured_Returns404()
    {
        var client = NewClient();
        var r = await client.GetAsync("/auth/google/login");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task GoogleSignedIn_WithoutCookie_RedirectsWithError()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var r = await client.GetAsync("/auth/google/signed-in");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("loginError=google", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task ErrorTitle_UsesEnglishWhenCookieIsEn()
    {
        var client = NewClient();
        client.DefaultRequestHeaders.Add("Cookie", "masrofy.lang=en");
        var r = await client.PostAsJsonAsync("/api/login", new { username = "nobody", password = "password1" });
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        var body = await r.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Incorrect username or password", body!.Title);
    }

    [Fact]
    public async Task ErrorTitle_DefaultsToArabic()
    {
        var client = NewClient();
        var r = await client.PostAsJsonAsync("/api/login", new { username = "nobody", password = "password1" });
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        var body = await r.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("اسم المستخدم أو كلمة المرور غلط", body!.Title);
    }

    [Fact]
    public async Task Me_ReflectsExternalAccount()
    {
        var client = NewClient();
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        await client.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });
        var me = await client.GetFromJsonAsync<Me>("/api/me");
        Assert.NotNull(me);
        Assert.False(me!.External);
    }

    [Fact]
    public async Task RegisterWithEmail_WallsDataUntilVerified()
    {
        var client = NewClient();
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        var reg = await client.PostAsJsonAsync("/api/register",
            new { username = user, password = "password1", email = user + "@example.com" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);

        var me = await client.GetFromJsonAsync<Me>("/api/me");
        Assert.False(me!.EmailVerified);
        Assert.Equal(user + "@example.com", me.Email);

        var data = await client.GetAsync("/api/data?month=2026-11");
        Assert.Equal(HttpStatusCode.Forbidden, data.StatusCode);
        var body = await data.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("err.emailNotVerified", body!.Extensions["code"]!.ToString());
        Assert.Equal("لازم تأكّد إيميلك الأول", body.Title);

        var add = await client.PostAsJsonAsync("/api/expenses",
            new { amount = 10, cat = "طعام", date = "2026-11-10", note = (string?)null });
        Assert.Equal(HttpStatusCode.Forbidden, add.StatusCode);

        var resend = await client.PostAsync("/api/verify/resend", null);
        Assert.Equal(HttpStatusCode.OK, resend.StatusCode);

        // a second session is walled too
        var client2 = NewClient();
        var login = await client2.PostAsJsonAsync("/api/login", new { username = user, password = "password1" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var data2 = await client2.GetAsync("/api/data?month=2026-11");
        Assert.Equal(HttpStatusCode.Forbidden, data2.StatusCode);

        // logout stays available while walled
        var logout = await client.PostAsync("/api/logout", null);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
    }

    [Fact]
    public async Task RegisterWithoutEmail_IsNotWalled()
    {
        var client = NewClient();
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        await client.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });
        var data = await client.GetAsync("/api/data?month=2026-11");
        Assert.Equal(HttpStatusCode.OK, data.StatusCode);
    }

    [Fact]
    public async Task VerifyEmail_BadToken_RedirectsToError()
    {
        var client = NewClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var r = await client.GetAsync("/verify-email?token=deadbeef");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("verifyError=1", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task ForgotPassword_ReturnsOkForUnknownEmail_BadFormatIs400()
    {
        var client = NewClient();
        var ok = await client.PostAsJsonAsync("/api/forgot-password", new { email = "nobody@example.com" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var bad = await client.PostAsJsonAsync("/api/forgot-password", new { email = "not-an-email" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_BadToken_Throws400()
    {
        var client = NewClient();
        var r = await client.PostAsJsonAsync("/api/reset-password", new { token = "deadbeef", password = "password1" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var body = await r.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("err.resetInvalid", body!.Extensions["code"]!.ToString());
    }

    [Fact]
    public async Task LogoutAll_KillsThisAndOtherSessions()
    {
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        var clientA = NewClient();
        var clientB = NewClient();
        await clientA.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });
        await clientB.PostAsJsonAsync("/api/login", new { username = user, password = "password1" });

        Assert.Equal(HttpStatusCode.OK, (await clientA.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientB.GetAsync("/api/me")).StatusCode);

        var logoutAll = await clientA.PostAsync("/api/logout-all", null);
        Assert.Equal(HttpStatusCode.OK, logoutAll.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await clientA.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await clientB.GetAsync("/api/me")).StatusCode);
    }

    [Fact]
    public async Task PasswordChange_KeepsCurrentSession()
    {
        var client = NewClient();
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        await client.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });
        var change = await client.PostAsJsonAsync("/api/password",
            new { oldPassword = "password1", newPassword = "newpass99" });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        // same client still works (re-issued cookie with rotated stamp)
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/me")).StatusCode);
    }

    [Fact]
    public async Task TwoFactor_LoginChallengeFlow()
    {
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        var clientA = NewClient();
        await clientA.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });

        var setupResp = await clientA.PostAsync("/api/2fa/setup", null);
        Assert.Equal(HttpStatusCode.OK, setupResp.StatusCode);
        var setup = await setupResp.Content.ReadFromJsonAsync<TwoFactorSetup>();
        Assert.NotNull(setup);
        var qr = await clientA.GetAsync("/api/2fa/qr");
        Assert.Equal(HttpStatusCode.OK, qr.StatusCode);
        Assert.Equal("image/png", qr.Content.Headers.ContentType!.MediaType);

        var enable = await clientA.PostAsJsonAsync("/api/2fa/enable", new { code = Totp.CurrentCode(setup!.Secret) });
        Assert.Equal(HttpStatusCode.OK, enable.StatusCode);

        var clientB = NewClient();
        var login = await clientB.PostAsJsonAsync("/api/login", new { username = user, password = "password1" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var loginBody = await login.Content.ReadFromJsonAsync<Dictionary<string, bool>>();
        Assert.True(loginBody!["twoFactor"]);
        // pending session is not a real session yet
        Assert.Equal(HttpStatusCode.Unauthorized, (await clientB.GetAsync("/api/me")).StatusCode);

        var wrong = await clientB.PostAsJsonAsync("/api/2fa/verify", new { code = "abc12x" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);

        var ok = await clientB.PostAsJsonAsync("/api/2fa/verify", new { code = Totp.CurrentCode(setup.Secret) });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var me = await clientB.GetFromJsonAsync<Me>("/api/me");
        Assert.Equal(user, me!.Username);

        // disable and log in without the second factor
        var disable = await clientA.PostAsJsonAsync("/api/2fa/disable", new { code = Totp.CurrentCode(setup.Secret) });
        Assert.Equal(HttpStatusCode.OK, disable.StatusCode);
        var clientC = NewClient();
        var login2 = await clientC.PostAsJsonAsync("/api/login", new { username = user, password = "password1" });
        Assert.Equal(HttpStatusCode.OK, login2.StatusCode);
        Assert.True(string.IsNullOrWhiteSpace(await login2.Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.OK, (await clientC.GetAsync("/api/me")).StatusCode);
    }

    [Fact]
    public async Task UnverifiedSession_DoesNotBlockLoginAsAnotherUser()
    {
        var holderUser = "u" + Guid.NewGuid().ToString("N")[..10];
        var holder = NewClient();
        var reg = await holder.PostAsJsonAsync("/api/register",
            new { username = holderUser, password = "password1", email = holderUser + "@example.com" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await holder.GetAsync("/api/data?month=2026-11")).StatusCode);

        var other = "u" + Guid.NewGuid().ToString("N")[..10];
        var seed = NewClient();
        await seed.PostAsJsonAsync("/api/register", new { username = other, password = "password1" });

        // the browser still holds the unverified cookie, yet sign-in itself is public
        var login = await holder.PostAsJsonAsync("/api/login", new { username = other, password = "password1" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var me = await holder.GetFromJsonAsync<Me>("/api/me");
        Assert.Equal(other, me!.Username);
        Assert.Equal(HttpStatusCode.OK, (await holder.GetAsync("/api/data?month=2026-11")).StatusCode);
    }

    [Fact]
    public async Task UnverifiedSession_DoesNotBlockForgotPasswordOrRegister()
    {
        var holderUser = "u" + Guid.NewGuid().ToString("N")[..10];
        var holder = NewClient();
        await holder.PostAsJsonAsync("/api/register",
            new { username = holderUser, password = "password1", email = holderUser + "@example.com" });

        var forgot = await holder.PostAsJsonAsync("/api/forgot-password", new { email = "nobody@example.com" });
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);

        var fresh = "u" + Guid.NewGuid().ToString("N")[..10];
        var reg = await holder.PostAsJsonAsync("/api/register", new { username = fresh, password = "password1" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);
    }

    [Fact]
    public async Task StaleSession_DoesNotBlockLoginAfterStampRotation()
    {
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        var deviceA = NewClient();
        await deviceA.PostAsJsonAsync("/api/register", new { username = user, password = "password1" });

        var deviceB = NewClient();
        await deviceB.PostAsJsonAsync("/api/login", new { username = user, password = "password1" });
        var change = await deviceB.PostAsJsonAsync("/api/password",
            new { oldPassword = "password1", newPassword = "newpass99" });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);

        // deviceA still carries the pre-rotation cookie; signing in must still work
        var login = await deviceA.PostAsJsonAsync("/api/login", new { username = user, password = "newpass99" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await deviceA.GetAsync("/api/me")).StatusCode);
    }

    [Fact]
    public async Task ResetPassword_WorksWhileAnOldSessionCookieIsPresent()
    {
        var user = "u" + Guid.NewGuid().ToString("N")[..10];
        var email = user + "@example.com";
        var deviceA = NewClient();
        var reg = await deviceA.PostAsJsonAsync("/api/register",
            new { username = user, password = "password1", email = email });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);

        var token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        await IssueResetTokenAsync(email, token);

        var reset = await deviceA.PostAsJsonAsync("/api/reset-password", new { token, password = "resetpw99" });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        // the reset rotated the stamp, so the cookie held by deviceA is stale by design;
        // signing in with the new password must still work first time
        var login = await deviceA.PostAsJsonAsync("/api/login", new { username = user, password = "resetpw99" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await deviceA.GetAsync("/api/me")).StatusCode);
    }

    [Theory]
    [InlineData("{oops")]
    [InlineData("")]
    [InlineData("not json at all")]
    public async Task MalformedJsonBody_Returns400Not500(string payload)
    {
        var client = NewClient();
        var r = await client.PostAsync("/api/login",
            new StringContent(payload, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var body = await r.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("err.badRequest", body!.Extensions["code"]!.ToString());
    }

    private async Task IssueResetTokenAsync(string email, string token)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var uid = await db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).FirstAsync();
        db.EmailTokens.Add(new EmailToken
        {
            UserId = uid,
            Purpose = "reset",
            TokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))),
            ExpiresAt = DateTime.UtcNow.AddMinutes(30)
        });
        await db.SaveChangesAsync();
    }

    private sealed record Me(string Username, string? Email, bool EmailVerified, bool External, bool TwoFactor);
    private sealed record TwoFactorSetup(string Secret, string OtpAuthUri);

    private sealed record Expense(int Id, decimal Amount, string Cat, string Date, string Note, string? User);

    private sealed record MonthData(
        decimal Income, decimal BaseIncome, int SavePct, string Currency,
        List<Expense> Expenses, List<Fixed> Fixed, List<Budget> Budgets,
        List<IncomeEntry> IncomeEntries, List<string> Members);

    private sealed record Fixed(int Id, string Name, decimal Amount, int Day, bool Paid, string? User);
    private sealed record Budget(string Cat, decimal Limit, decimal Spent);
    private sealed record IncomeEntry(int Id, decimal Amount, string Date, string Note, string? User);
    private sealed record HistoryPoint(string Month, decimal Income, decimal Spent, decimal FixedTotal);
    private sealed record FamilyInfo(string Code, string Name, string Owner, List<string> Members);
    private sealed record GoogleStatus(bool Enabled);
}

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), "masrofy-test-" + Guid.NewGuid().ToString("N") + ".db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("AllowRegistration", "true");
        builder.UseSetting("EnableHttpsRedirect", "false");
        builder.UseSetting("AuthRateLimitPerMinute", "10000");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("Authentication:Google:ClientId", "");
        builder.UseSetting("Authentication:Google:ClientSecret", "");
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor != null) services.Remove(descriptor);
            services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={_dbPath}"));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { }
    }
}

public class GoogleConfiguredTests : IClassFixture<GoogleFactory>
{
    private readonly GoogleFactory _factory;

    public GoogleConfiguredTests(GoogleFactory factory) => _factory = factory;

    [Fact]
    public async Task Status_ReportsEnabled()
    {
        var status = await _factory.CreateClient().GetFromJsonAsync<GoogleStatusDto>("/auth/google/status");
        Assert.True(status!.Enabled);
    }

    [Fact]
    public async Task Login_ChallengesGoogle()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var r = await client.GetAsync("/auth/google/login");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("accounts.google.com", r.Headers.Location!.ToString());
        Assert.Contains("redirect_uri", r.Headers.Location!.ToString());
    }

    private sealed record GoogleStatusDto(bool Enabled);
}

public sealed class GoogleFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), "masrofy-test-" + Guid.NewGuid().ToString("N") + ".db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("AllowRegistration", "true");
        builder.UseSetting("EnableHttpsRedirect", "false");
        builder.UseSetting("AuthRateLimitPerMinute", "10000");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("Authentication:Google:ClientId", "test-client-id.apps.googleusercontent.com");
        builder.UseSetting("Authentication:Google:ClientSecret", "test-secret");
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor != null) services.Remove(descriptor);
            services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={_dbPath}"));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { }
    }
}

public class RateLimitTests : IClassFixture<RateLimitFactory>
{
    private readonly RateLimitFactory _factory;

    public RateLimitTests(RateLimitFactory factory) => _factory = factory;

    [Fact]
    public async Task Login_Returns429AfterConfiguredPermits()
    {
        var client = _factory.CreateClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            var r = await client.PostAsJsonAsync("/api/login",
                new { username = "nobody", password = "wrong-password" });
            statuses.Add(r.StatusCode);
        }

        Assert.NotEqual(HttpStatusCode.TooManyRequests, statuses[0]);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, statuses[1]);
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[2]);
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[3]);
    }
}

public sealed class RateLimitFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), "masrofy-test-" + Guid.NewGuid().ToString("N") + ".db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("AllowRegistration", "true");
        builder.UseSetting("EnableHttpsRedirect", "false");
        builder.UseSetting("AuthRateLimitPerMinute", "2");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor != null) services.Remove(descriptor);
            services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={_dbPath}"));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { }
    }
}
