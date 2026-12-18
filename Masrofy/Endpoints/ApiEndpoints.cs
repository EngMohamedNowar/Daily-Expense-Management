using System.Security.Claims;
using Masrofy.Models;
using Masrofy.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;

namespace Masrofy.Endpoints;

public static class ApiEndpoints
{
    public static void MapApi(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

        MapGoogleAuth(app);
        MapGoogleGmail(app);

        var open = app.MapGroup("/api").RequireRateLimiting("auth");
        open.MapPost("/register", async (Credentials c, AccountService acc, HttpContext http, IConfiguration cfg, CancellationToken ct) =>
        {
            if (!cfg.GetValue("AllowRegistration", true)) throw new AppException(403, "err.registrationClosed");
            await SignIn(http, await acc.RegisterAsync(c.Username, c.Password, c.Email, BaseUrl(http), Messages.RequestLang(http), ct), acc, ct);
            return Results.Ok();
        });
        open.MapPost("/login", async (Credentials c, AccountService acc, HttpContext http, CancellationToken ct) =>
        {
            var user = await acc.LoginAsync(c.Username, c.Password, ct);
            if (user.TwoFactorEnabled && user.TwoFactorSecret is not null)
            {
                var pending = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "TwoFactor"));
                await http.SignInAsync("TwoFactor", pending, new AuthenticationProperties
                {
                    ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(10)
                });
                return Results.Ok(new { twoFactor = true });
            }
            await SignIn(http, user, acc, ct);
            return Results.Ok();
        });
        open.MapPost("/2fa/verify", async (CodeRequest r, AccountService acc, HttpContext http, CancellationToken ct) =>
        {
            var auth = await http.AuthenticateAsync("TwoFactor");
            var idc = auth.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!auth.Succeeded || idc is null || !int.TryParse(idc, out var uid))
                throw new AppException(401, "err.reauth");
            var user = await acc.VerifyTwoFactorLoginAsync(uid, r.Code, ct);
            await http.SignOutAsync("TwoFactor");
            await SignIn(http, user, acc, ct);
            return Results.Ok();
        });
        open.MapPost("/forgot-password", async (ForgotRequest r, AccountService acc, HttpContext http, CancellationToken ct) =>
        {
            await acc.ForgotPasswordAsync(r.Email, BaseUrl(http), Messages.RequestLang(http), ct);
            return Results.Ok(new { ok = true });
        });
        open.MapPost("/reset-password", async (ResetRequest r, AccountService acc, CancellationToken ct) =>
        {
            await acc.ResetPasswordAsync(r.Token, r.Password, ct);
            return Results.Ok();
        });
        app.MapGet("/verify-email", async (string? token, AccountService acc, CancellationToken ct) =>
        {
            try
            {
                await acc.VerifyEmailAsync(token, ct);
                return Results.Redirect("/?emailVerified=1");
            }
            catch (AppException)
            {
                return Results.Redirect("/?verifyError=1");
            }
        }).RequireRateLimiting("auth");
        app.MapPost("/api/logout", async (HttpContext http) => { await http.SignOutAsync(); return Results.Ok(); });

        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapGet("/me", async (ClaimsPrincipal u, AccountService acc, CancellationToken ct) =>
            Results.Ok(await acc.GetMeAsync(Uid(u), ct)));
        api.MapGet("/data", async (string month, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
            Results.Ok(await s.GetMonthAsync(Uid(u), month, ct)));
        api.MapGet("/history", async (int? months, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
            Results.Ok(await s.GetHistoryAsync(Uid(u), months ?? 12, ct)));
        api.MapGet("/comparison", async (string month, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
            Results.Ok(await s.GetCategoryComparisonAsync(Uid(u), month, ct)));
        api.MapPut("/settings", async (SettingsRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.UpdateSettingsAsync(Uid(u), r, ct); return Results.Ok(); });

        api.MapPost("/logout-all", async (ClaimsPrincipal u, AccountService acc, HttpContext http, CancellationToken ct) =>
        {
            await acc.RotateStampAsync(Uid(u), ct);
            await http.SignOutAsync();
            return Results.Ok();
        });
        api.MapPost("/verify/resend", async (ClaimsPrincipal u, AccountService acc, HttpContext http, CancellationToken ct) =>
        {
            await acc.ResendVerificationAsync(Uid(u), BaseUrl(http), Messages.RequestLang(http), ct);
            return Results.Ok();
        });

        api.MapPost("/expenses", async (ExpenseRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.AddExpenseAsync(Uid(u), r, ct); return Results.Ok(); });
        api.MapPut("/expenses/{id:int}", async (int id, ExpenseRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.UpdateExpenseAsync(Uid(u), id, r, ct); return Results.Ok(); });
        api.MapDelete("/expenses/{id:int}", async (int id, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.DeleteExpenseAsync(Uid(u), id, ct); return Results.Ok(); });

        api.MapGet("/recurring-expenses", async (ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
            Results.Ok(await s.GetRecurringExpensesAsync(Uid(u), ct)));
        api.MapPost("/recurring-expenses", async (RecurringExpenseRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.AddRecurringExpenseAsync(Uid(u), r, ct); return Results.Ok(); });
        api.MapDelete("/recurring-expenses/{id:int}", async (int id, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.DeleteRecurringExpenseAsync(Uid(u), id, ct); return Results.Ok(); });

        api.MapGet("/savings-goals", async (ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
            Results.Ok(await s.GetSavingsGoalsAsync(Uid(u), ct)));
        api.MapPost("/savings-goals", async (SavingsGoalRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.AddSavingsGoalAsync(Uid(u), r, ct); return Results.Ok(); });
        api.MapPut("/savings-goals/{id:int}", async (int id, SavingsGoalRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.UpdateSavingsGoalAsync(Uid(u), id, r, ct); return Results.Ok(); });
        api.MapDelete("/savings-goals/{id:int}", async (int id, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.DeleteSavingsGoalAsync(Uid(u), id, ct); return Results.Ok(); });

        api.MapPost("/fixed", async (FixedRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.AddFixedAsync(Uid(u), r, ct); return Results.Ok(); });
        api.MapDelete("/fixed/{id:int}", async (int id, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.DeleteFixedAsync(Uid(u), id, ct); return Results.Ok(); });
        api.MapPost("/fixed/{id:int}/pay", async (int id, string month, bool paid, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.SetPaidAsync(Uid(u), id, month, paid, ct); return Results.Ok(); });

        api.MapPut("/budgets", async (List<CategoryBudgetRequest> r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.ReplaceBudgetsAsync(Uid(u), r, ct); return Results.Ok(); });
        api.MapPost("/income", async (IncomeEntryRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.AddIncomeEntryAsync(Uid(u), r, ct); return Results.Ok(); });
        api.MapDelete("/income/{id:int}", async (int id, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.DeleteIncomeEntryAsync(Uid(u), id, ct); return Results.Ok(); });

        api.MapPost("/categories", async (CategoryRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.AddCategoryAsync(Uid(u), r.Name, ct); return Results.Ok(); });
        api.MapPut("/categories", async (CategoryRenameRequest r, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.RenameCategoryAsync(Uid(u), r.Name, r.NewName, ct); return Results.Ok(); });
        api.MapDelete("/categories", async (string name, ClaimsPrincipal u, BudgetService s, CancellationToken ct) =>
        { await s.DeleteCategoryAsync(Uid(u), name, ct); return Results.Ok(); });

        api.MapPost("/password", async (PasswordChangeRequest r, ClaimsPrincipal u, AccountService acc, HttpContext http, CancellationToken ct) =>
        {
            var user = await acc.ChangePasswordAsync(Uid(u), r.OldPassword, r.NewPassword, ct);
            await SignIn(http, user, acc, ct); // keep this session, kill the others
            return Results.Ok();
        });

        api.MapPost("/2fa/setup", async (ClaimsPrincipal u, AccountService acc, CancellationToken ct) =>
            Results.Ok(await acc.SetupTwoFactorAsync(Uid(u), ct)));
        api.MapGet("/2fa/qr", async (ClaimsPrincipal u, AccountService acc, CancellationToken ct) =>
        {
            var uri = await acc.GetTwoFactorQrUriAsync(Uid(u), ct);
            using var gen = new QRCoder.QRCodeGenerator();
            using var data = gen.CreateQrCode(uri, QRCoder.QRCodeGenerator.ECCLevel.Q);
            using var qr = new QRCoder.PngByteQRCode(data);
            return Results.Bytes(qr.GetGraphic(8), "image/png");
        });
        api.MapPost("/2fa/enable", async (CodeRequest r, ClaimsPrincipal u, AccountService acc, CancellationToken ct) =>
        { await acc.EnableTwoFactorAsync(Uid(u), r.Code, ct); return Results.Ok(); });
        api.MapPost("/2fa/disable", async (CodeRequest r, ClaimsPrincipal u, AccountService acc, CancellationToken ct) =>
        { await acc.DisableTwoFactorAsync(Uid(u), r.Code, ct); return Results.Ok(); });

        api.MapGet("/family", async (ClaimsPrincipal u, AccountService acc, CancellationToken ct) =>
            Results.Ok(await acc.GetFamilyAsync(Uid(u), ct)));
        api.MapPost("/family", async (FamilyCreateRequest r, ClaimsPrincipal u, AccountService acc, CancellationToken ct) =>
            Results.Ok(await acc.CreateFamilyAsync(Uid(u), r.Name, ct)));
        api.MapPost("/family/join", async (FamilyJoinRequest r, ClaimsPrincipal u, AccountService acc, CancellationToken ct) =>
            Results.Ok(await acc.JoinFamilyAsync(Uid(u), r.Code, ct)));
        api.MapPost("/family/leave", async (ClaimsPrincipal u, AccountService acc, CancellationToken ct) =>
        { await acc.LeaveFamilyAsync(Uid(u), ct); return Results.Ok(); });
    }

    private static int Uid(ClaimsPrincipal u) => int.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static void MapGoogleAuth(WebApplication app)
    {
        var g = app.MapGroup("/auth/google");
        g.MapGet("/status", (IConfiguration cfg) => Results.Ok(new { enabled = GoogleConfigured(cfg) }));
        g.MapGet("/login", async (HttpContext http, IConfiguration cfg, string? returnUrl = null, bool link = false) =>
        {
            if (!GoogleConfigured(cfg)) throw new AppException(404, "err.googleNotConfigured");
            var target = LocalUrl(returnUrl) ? returnUrl! : "/";
            var props = new AuthenticationProperties
            {
                RedirectUri = "/auth/google/signed-in",
                Items = { ["returnUrl"] = target }
            };
            if (link)
            {
                var sessionAuth = await http.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                var uid = sessionAuth.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!sessionAuth.Succeeded || uid is null)
                    return Results.Redirect("/?loginError=google");
                props.Items["link"] = "1";
                props.Items["linkUid"] = uid;
            }
            return Results.Challenge(props, [GoogleDefaults.AuthenticationScheme]);
        }).RequireRateLimiting("auth");
        g.MapGet("/signed-in", async (HttpContext http, AccountService acc, IConfiguration cfg, CancellationToken ct) =>
        {
            var auth = await http.AuthenticateAsync();
            if (auth.Principal?.Identity?.IsAuthenticated != true)
                return Results.Redirect("/?loginError=google");

            var returnUrl = "/";
            var items = auth.Properties?.Items;
            if (items is not null && items.TryGetValue("returnUrl", out var ru) && !string.IsNullOrEmpty(ru))
                returnUrl = ru;

            var isLink = items is not null && items.TryGetValue("link", out var lv) && lv == "1";
            if (isLink)
            {
                if (items is null || !items.TryGetValue("linkUid", out var linkUid) || !int.TryParse(linkUid, out var uid))
                    return Results.Redirect("/?loginError=google");
                try
                {
                    var linked = await acc.LinkGoogleAsync(uid, auth.Principal.FindFirstValue(ClaimTypes.Email), ct);
                    await SignIn(http, linked, acc, ct);
                    var sep = returnUrl.Contains('?') ? '&' : '?';
                    return Results.Redirect(returnUrl + sep + "gmailLinked=1");
                }
                catch (AppException e)
                {
                    await http.SignOutAsync();
                    return Results.Redirect("/?loginError=" + Uri.EscapeDataString(e.Message));
                }
            }

            try
            {
                var user = await acc.SignInWithGoogleAsync(
                    auth.Principal.FindFirstValue(ClaimTypes.Email),
                    auth.Principal.FindFirstValue(ClaimTypes.Name),
                    cfg.GetValue("AllowRegistration", true), ct);
                await SignIn(http, user, acc, ct);
                return Results.Redirect(LocalUrl(returnUrl) ? returnUrl! : "/");
            }
            catch (AppException e)
            {
                await http.SignOutAsync();
                return Results.Redirect("/?loginError=" + Uri.EscapeDataString(e.Message));
            }
        });
    }

    private static bool GoogleConfigured(IConfiguration cfg) =>
        !string.IsNullOrWhiteSpace(cfg["Authentication:Google:ClientId"]) &&
        !string.IsNullOrWhiteSpace(cfg["Authentication:Google:ClientSecret"]);

    private static bool LocalUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url[0] == '/' &&
        (url.Length == 1 || (url[1] != '/' && url[1] != '\\')) && !url.Contains('\\');

    private static string BaseUrl(HttpContext http) =>
        $"{http.Request.Scheme}://{http.Request.Headers.Host}";

    private static async Task SignIn(HttpContext http, User user, AccountService acc, CancellationToken ct)
    {
        await acc.EnsureStampAsync(user, ct);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new("stamp", user.AuthStamp ?? ""),
            new("emailv", user.Email is null || user.EmailVerified ? "1" : "0")
        };
        if (user.Email is not null) claims.Add(new Claim(ClaimTypes.Email, user.Email));
        if (user.ExternalProvider is not null) claims.Add(new Claim("external", "1"));
        var id = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await http.SignInAsync(new ClaimsPrincipal(id), new AuthenticationProperties { IsPersistent = true });
    }

    private static void MapGoogleGmail(WebApplication app)
    {
        var gmail = app.MapGroup("/api/google").RequireAuthorization();

        // GET /api/google/connect -> redirects to Google consent screen
        gmail.MapGet("/connect", async (ClaimsPrincipal u, GoogleGmailService gmailSvc, HttpContext http, CancellationToken ct) =>
        {
            var uid = Uid(u);
            var (authUrl, state, _) = gmailSvc.BuildAuthUrl(uid);
            // Store state in session/cookie for CSRF verification on callback
            http.Response.Cookies.Append("gmail_oauth_state", state, new CookieOptions
            {
                HttpOnly = true,
                Secure = http.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromMinutes(10),
                Path = "/api/google"
            });
            return Results.Redirect(authUrl);
        });

        // GET /api/google/callback -> validates state, exchanges code for tokens
        gmail.MapGet("/callback", async (HttpContext http, GoogleGmailService gmailSvc, ClaimsPrincipal u, CancellationToken ct) =>
        {
            var uid = Uid(u);

            var state = http.Request.Query["state"].ToString();
            var code = http.Request.Query["code"].ToString();
            var error = http.Request.Query["error"].ToString();

            // User denied consent
            if (!string.IsNullOrEmpty(error))
            {
                var msg = error == "access_denied" ? "gmail.userDenied" : "gmail.tokenExchangeFailed";
                return Results.Redirect("/?gmailError=" + Uri.EscapeDataString(msg));
            }

            if (string.IsNullOrEmpty(state) || string.IsNullOrEmpty(code))
                return Results.Redirect("/?gmailError=" + Uri.EscapeDataString("gmail.invalidState"));

            // Verify state from cookie
            var cookieState = http.Request.Cookies["gmail_oauth_state"];
            http.Response.Cookies.Delete("gmail_oauth_state", new CookieOptions { Path = "/api/google" });

            if (string.IsNullOrEmpty(cookieState) || cookieState != state)
                return Results.Redirect("/?gmailError=" + Uri.EscapeDataString("gmail.invalidState"));

            try
            {
                await gmailSvc.HandleCallbackAsync(uid, state, code, ct);
                return Results.Redirect("/?gmailLinked=1");
            }
            catch (AppException ex)
            {
                return Results.Redirect("/?gmailError=" + Uri.EscapeDataString(ex.Message));
            }
        });

        // POST /api/google/disconnect -> revokes token and deletes from DB
        gmail.MapPost("/disconnect", async (ClaimsPrincipal u, GoogleGmailService gmailSvc, string email, CancellationToken ct) =>
        {
            var uid = Uid(u);
            await gmailSvc.DisconnectAsync(uid, email.Trim().ToLowerInvariant(), ct);
            return Results.Ok();
        });

        // GET /api/google/accounts -> list connected accounts
        gmail.MapGet("/accounts", async (ClaimsPrincipal u, GoogleGmailService gmailSvc, CancellationToken ct) =>
        {
            var uid = Uid(u);
            var accounts = await gmailSvc.GetAccountsAsync(uid, ct);
            return Results.Ok(accounts.Select(a => new GmailAccountDto(a.Id, a.GoogleEmail, a.NeedsReconnect, a.ConnectedAt, a.LastError)));
        });

        // POST /api/email/send -> sends email via Gmail API
        var emailApi = app.MapGroup("/api").RequireAuthorization();
        emailApi.MapPost("/email/send", async (ClaimsPrincipal u, GoogleGmailService gmailSvc, SendEmailRequest req, CancellationToken ct) =>
        {
            var uid = Uid(u);
            if (string.IsNullOrWhiteSpace(req.To) || string.IsNullOrWhiteSpace(req.Subject) || string.IsNullOrWhiteSpace(req.HtmlBody))
                throw new AppException(400, "err.badRequest");

            // For now, use the first connected account. Could be extended to specify which account.
            var accounts = await gmailSvc.GetAccountsAsync(uid, ct);
            var account = accounts.FirstOrDefault(a => !a.NeedsReconnect);
            if (account is null)
                throw new AppException(400, "gmail.needsReconnect");

            await gmailSvc.SendEmailAsync(uid, account.GoogleEmail, req.To.Trim(), req.Subject, req.HtmlBody, req.TextBody, ct);
            return Results.Ok(new { sent = true });
        });
    }
}
