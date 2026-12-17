using System.Threading.RateLimiting;
using Masrofy.Data;
using Masrofy.Endpoints;
using Masrofy.Models;
using Masrofy.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .WriteTo.Console());

Directory.CreateDirectory("data");
var keysDir = Path.Combine("data", "keys");
Directory.CreateDirectory(keysDir);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
    .SetApplicationName("Masrofy");
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connectionString));
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<BudgetService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<TokenEncryptionService>();
builder.Services.AddScoped<GoogleGmailService>();

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
var googleId = builder.Configuration["Authentication:Google:ClientId"];
var googleSecret = builder.Configuration["Authentication:Google:ClientSecret"];
var authBuilder = builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "masrofy.auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromDays(30);
    o.SlidingExpiration = true;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
});
authBuilder.AddCookie("TwoFactor", o =>
{
    o.Cookie.Name = "masrofy.2fa";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromMinutes(10);
    o.SlidingExpiration = false;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
if (!string.IsNullOrWhiteSpace(googleId) && !string.IsNullOrWhiteSpace(googleSecret))
{
    authBuilder.AddGoogle(o =>
    {
        o.ClientId = googleId;
        o.ClientSecret = googleSecret;
        o.CallbackPath = "/auth/google/callback";
        if (!o.Scope.Contains("email")) o.Scope.Add("email");
        o.Events.OnRemoteFailure = c =>
        {
            c.HandleResponse();
            c.Response.Redirect("/?loginError=google");
            return Task.CompletedTask;
        };
    });
}
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    var permit = builder.Configuration.GetValue("AuthRateLimitPerMinute", 8);
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!db.Database.IsSqlServer())
    {
        // Non-SQL Server providers (the test suite uses SQLite) build the schema from the model.
        db.Database.EnsureCreated();
    }
    else if (db.Database.GetPendingMigrations().Any())
    {
        if (!db.Database.GetAppliedMigrations().Any())
        {
            // No migration history: refuse to migrate a pre-EF database that already has rows.
            bool hasData;
            try { hasData = db.Users.Any(); }
            catch { hasData = false; }
            if (hasData)
                throw new InvalidOperationException(
                    "قاعدة بيانات قديمة بدون سجل ترحيلات. تأكد من حالة قاعدة البيانات وسجل الترحيلات قبل إعادة التشغيل (خذ نسخة احتياطية أولاً).");
        }
        db.Database.Migrate();
    }
}

app.UseForwardedHeaders();
// Ensure Google OAuth uses https:// on public hosts even if a reverse proxy omits X-Forwarded-Proto
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/auth/google") &&
        string.Equals(ctx.Request.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
        !IsLocalHost(ctx.Request.Host.Host))
    {
        ctx.Request.Scheme = "https";
    }
    await next();
});
app.UseExceptionHandler(a => a.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (code, key) = ex switch
    {
        AppException e => (e.Status, e.Message),
        // a body we could not read is a client error, not a server failure
        BadHttpRequestException b => (b.StatusCode, "err.badRequest"),
        _ => (500, "err.unexpected")
    };
    if (code == 500) app.Logger.LogError(ex, "Unhandled exception");
    ctx.Response.StatusCode = code;
    await ctx.Response.WriteAsJsonAsync(new ProblemDetails
    {
        Status = code,
        Title = Messages.Resolve(key, Messages.RequestLang(ctx)),
        Extensions = { ["code"] = key }
    });
}));

if (app.Configuration.GetValue("EnableHttpsRedirect", false))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

// CSRF: reject cross-origin state-changing requests (Origin/Referer must match host when present)
app.Use(async (ctx, next) =>
{
    if (!HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method) &&
        !HttpMethods.IsOptions(ctx.Request.Method) && !HttpMethods.IsTrace(ctx.Request.Method))
    {
        var host = ctx.Request.Headers.Host.ToString();
        var origin = ctx.Request.Headers.Origin.ToString();
        var referer = ctx.Request.Headers.Referer.ToString();
        var bad = false;
        if (!string.IsNullOrEmpty(origin) && origin != "null" && !OriginMatches(origin, host)) bad = true;
        else if (string.IsNullOrEmpty(origin) && !string.IsNullOrEmpty(referer) && !RefererMatches(referer, host)) bad = true;
        if (bad)
        {
            ctx.Response.StatusCode = 403;
            await ctx.Response.WriteAsJsonAsync(new ProblemDetails { Status = 403, Title = Messages.Resolve("err.badOrigin", Messages.RequestLang(ctx)) });
            return;
        }
    }
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();

// Per-request checks for authenticated API calls:
//  1. session stamp must match the user's current AuthStamp (kills "signed out everywhere" sessions)
//  2. accounts with an unverified email may only reach the verification endpoints.
// Both are skipped for the endpoints that establish or recover a session: whatever
// cookie this browser already holds (stale, rotated or unverified) must never be able
// to block login, registration, 2FA verification or password recovery.
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true &&
        ctx.Request.Path.StartsWithSegments("/api") &&
        !SessionIndependent(ctx.Request.Path))
    {
        var db = ctx.RequestServices.GetRequiredService<AppDbContext>();
        var idClaim = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (int.TryParse(idClaim, out var uid))
        {
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid);
            var stamp = ctx.User.FindFirst("stamp")?.Value;
            if (user is null || (user.AuthStamp is not null && user.AuthStamp != stamp))
            {
                await ctx.SignOutAsync();
                ctx.Response.StatusCode = 401;
                await ctx.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = 401,
                    Title = Messages.Resolve("err.reauth", Messages.RequestLang(ctx)),
                    Extensions = { ["code"] = "err.reauth" }
                });
                return;
            }
            if (!VerificationExempt(ctx.Request.Path) &&
                ctx.User.FindFirst("emailv")?.Value != "1" &&
                user.Email is not null && !user.EmailVerified)
                throw new AppException(403, "err.emailNotVerified");
        }
    }
    await next();
});

app.UseAuthorization();
app.MapApi();
app.Run();

static bool SessionIndependent(PathString path) =>
    IsPath(path, "/api/login") ||
    IsPath(path, "/api/register") ||
    IsPath(path, "/api/2fa/verify") ||
    IsPath(path, "/api/forgot-password") ||
    IsPath(path, "/api/reset-password");

static bool IsPath(PathString path, string value) =>
    string.Equals(path.Value, value, StringComparison.OrdinalIgnoreCase);

static bool VerificationExempt(PathString path) =>
    path.StartsWithSegments("/api/me") ||
    path.StartsWithSegments("/api/logout") ||
    path.StartsWithSegments("/api/logout-all") ||
    path.StartsWithSegments("/api/verify/resend");

static bool OriginMatches(string origin, string host)
{
    return Uri.TryCreate(origin, UriKind.Absolute, out var u) &&
           string.Equals(u.Authority, host, StringComparison.OrdinalIgnoreCase);
}

static bool RefererMatches(string referer, string host)
{
    return Uri.TryCreate(referer, UriKind.Absolute, out var u) &&
           string.Equals(u.Authority, host, StringComparison.OrdinalIgnoreCase);
}

static bool IsLocalHost(string host) =>
    string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
    host == "127.0.0.1" || host == "::1";

public partial class Program;
