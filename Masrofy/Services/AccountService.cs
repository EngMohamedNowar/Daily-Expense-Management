using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Masrofy.Data;
using Masrofy.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Masrofy.Services;

public class AccountService(AppDbContext db, EmailService email, ILogger<AccountService> log)
{
    private static readonly PasswordHasher<User> Hasher = new();
    private static readonly string DummyHash = Hasher.HashPassword(new User(), "dummy-password");
    private static readonly Regex NameRx = new(@"^[A-Za-z0-9._-]{3,30}$");
    private static readonly Regex EmailRx = new(@"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$", RegexOptions.Compiled);
    private static readonly char[] CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789".ToCharArray();

    public Task<User> RegisterAsync(string? username, string? password, CancellationToken ct) =>
        RegisterAsync(username, password, null, null, "ar", ct);

    public async Task<User> RegisterAsync(string? username, string? password, string? email, string? baseUrl, string lang, CancellationToken ct)
    {
        var name = (username ?? "").Trim();
        if (!NameRx.IsMatch(name)) throw new AppException(400, "err.usernameFormat");
        if (password is null || password.Length < 8 || password.Length > 100)
            throw new AppException(400, "err.passwordLength");

        var hasEmail = !string.IsNullOrWhiteSpace(email);
        var normEmail = hasEmail ? NormalizeEmail(email) : null;
        if (hasEmail && normEmail is null) throw new AppException(400, "err.emailInvalid");

        var norm = name.ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.NormalizedUsername == norm, ct))
            throw new AppException(409, "err.usernameTaken");
        if (normEmail is not null && await db.Users.AnyAsync(u => u.Email == normEmail, ct))
            throw new AppException(409, "err.emailTaken");

        var user = new User { Username = name, NormalizedUsername = norm, Email = normEmail, AuthStamp = NewStamp() };
        user.PasswordHash = Hasher.HashPassword(user, password);
        db.Users.Add(user);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            if (await db.Users.AnyAsync(u => u.NormalizedUsername == norm, ct))
                throw new AppException(409, "err.usernameTaken");
            if (normEmail is not null && await db.Users.AnyAsync(u => u.Email == normEmail, ct))
                throw new AppException(409, "err.emailTaken");
            throw;
        }

        db.Settings.Add(new Settings { UserId = user.Id });
        await db.SaveChangesAsync(ct);
        if (normEmail is not null)
            await SendVerificationAsync(user, baseUrl, lang, ct);
        return user;
    }

    public async Task<User> LoginAsync(string? username, string? password, CancellationToken ct)
    {
        var norm = (username ?? "").Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedUsername == norm, ct);
        var result = Hasher.VerifyHashedPassword(user ?? new User(), user?.PasswordHash ?? DummyHash, password ?? "");
        if (user is null || result == PasswordVerificationResult.Failed)
            throw new AppException(401, "err.badCredentials");
        await EnsureStampAsync(user, ct);
        return user;
    }

    public async Task<User> SignInWithGoogleAsync(string? email, string? name, bool allowRegistration, CancellationToken ct)
    {
        var normEmail = (email ?? "").Trim().ToLowerInvariant();
        if (normEmail.Length is 0 or > 254 || !normEmail.Contains('@') || normEmail.StartsWith('@') || normEmail.EndsWith('@'))
            throw new AppException(400, "err.googleNoEmail");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normEmail, ct);
        if (user is not null)
        {
            var changed = false;
            if (!user.EmailVerified) { user.EmailVerified = true; changed = true; }
            if (user.AuthStamp is null) { user.AuthStamp = NewStamp(); changed = true; }
            if (changed) await db.SaveChangesAsync(ct);
            return user;
        }

        if (!allowRegistration) throw new AppException(403, "err.registrationClosed");

        var username = await UniqueUsernameAsync(name, normEmail, ct);
        user = new User
        {
            Username = username,
            NormalizedUsername = username.ToLowerInvariant(),
            Email = normEmail,
            EmailVerified = true, // Google already verified this address
            ExternalProvider = "google",
            AuthStamp = NewStamp(),
            PasswordHash = Hasher.HashPassword(new User(), Guid.NewGuid().ToString("N"))
        };
        db.Users.Add(user);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new AppException(409, "err.usernameTaken"); }

        db.Settings.Add(new Settings { UserId = user.Id });
        await db.SaveChangesAsync(ct);
        return user;
    }

    private static string? NormalizeEmail(string? email)
    {
        var e = (email ?? "").Trim().ToLowerInvariant();
        if (e.Length == 0 || e.Length > 254 || !EmailRx.IsMatch(e)) return null;
        return e;
    }

    private static string SanitizeUsername(string? source)
    {
        var s = Regex.Replace(source ?? "", @"[^A-Za-z0-9._-]", "_").Trim('.', '-', '_');
        if (s.Length < 3) s = "user" + s;
        if (s.Length > 30) s = s[..30];
        return s.Length >= 3 && NameRx.IsMatch(s) ? s : "user";
    }

    private async Task<string> UniqueUsernameAsync(string? name, string email, CancellationToken ct)
    {
        var local = email[..email.IndexOf('@', StringComparison.Ordinal)];
        var bases = new[] { SanitizeUsername(local), SanitizeUsername(name), "user" };
        foreach (var b in bases.Where(b => NameRx.IsMatch(b)))
        {
            for (var n = 0; n < 50; n++)
            {
                var candidate = n == 0 ? b : b[..Math.Min(b.Length, 30 - (n + 1).ToString().Length)] + "-" + n;
                if (!NameRx.IsMatch(candidate)) continue;
                if (!await db.Users.AnyAsync(u => u.NormalizedUsername == candidate.ToLowerInvariant(), ct))
                    return candidate;
            }
        }
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var candidate = "user" + Random.Shared.Next(1000, 100000);
            if (!await db.Users.AnyAsync(u => u.NormalizedUsername == candidate, ct)) return candidate;
        }
        throw new AppException(409, "err.usernameTaken");
    }

    public async Task<User> ChangePasswordAsync(int uid, string? oldPassword, string? newPassword, CancellationToken ct)
    {
        if (newPassword is null || newPassword.Length < 8 || newPassword.Length > 100)
            throw new AppException(400, "err.passwordLengthNew");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (user.ExternalProvider is not null)
            throw new AppException(403, "err.passwordExternal");
        var result = Hasher.VerifyHashedPassword(user, user.PasswordHash, oldPassword ?? "");
        if (result == PasswordVerificationResult.Failed)
            throw new AppException(400, "err.currentPasswordWrong");
        user.PasswordHash = Hasher.HashPassword(user, newPassword);
        user.AuthStamp = NewStamp(); // sign out every other session
        await db.SaveChangesAsync(ct);
        return user;
    }

    // ---- sessions / profile ----
    public async Task EnsureStampAsync(User user, CancellationToken ct)
    {
        if (user.AuthStamp is null)
        {
            user.AuthStamp = NewStamp();
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task RotateStampAsync(int uid, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        user.AuthStamp = NewStamp();
        await db.SaveChangesAsync(ct);
    }

    public async Task<MeDto> GetMeAsync(int uid, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().FirstAsync(x => x.Id == uid, ct);
        return new MeDto(u.Username, u.Email, u.EmailVerified, u.ExternalProvider is not null, u.TwoFactorEnabled);
    }

    // ---- email verification / password reset ----
    private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    private static string NewStamp() => Guid.NewGuid().ToString("N");

    public async Task<string> IssueTokenAsync(int userId, string purpose, TimeSpan ttl, CancellationToken ct)
    {
        var old = await db.EmailTokens.Where(t => t.UserId == userId && t.Purpose == purpose && t.UsedAt == null).ToListAsync(ct);
        foreach (var t in old) t.UsedAt = DateTime.UtcNow;
        var token = NewToken();
        db.EmailTokens.Add(new EmailToken
        {
            UserId = userId,
            Purpose = purpose,
            TokenHash = HashToken(token),
            ExpiresAt = DateTime.UtcNow.Add(ttl)
        });
        await db.SaveChangesAsync(ct);
        return token;
    }

    private async Task SendVerificationAsync(User user, string? baseUrl, string lang, CancellationToken ct)
    {
        if (user.Email is null || string.IsNullOrEmpty(baseUrl)) return;
        var token = await IssueTokenAsync(user.Id, "verify", TimeSpan.FromHours(24), ct);
        var link = $"{baseUrl}/verify-email?token={token}";
        var subject = lang == "en" ? "Masrofy — verify your email" : "Masrofy — أكّد إيميلك";
        var body = lang == "en"
            ? $"<p style=\"direction:ltr\">Hi {user.Username},</p><p>Confirm your email address for Masrofy:</p>" +
              $"<p><a href=\"{hrefSafe(link)}\">Verify email</a></p>" +
              "<p style=\"color:#888\">This link expires in 24 hours. If you didn't create this account, ignore this message.</p>"
            : $"<p style=\"direction:rtl\">أهلاً {user.Username}،</p><p>أكّد إيميلك لحساب Masrofy:</p>" +
              $"<p><a href=\"{hrefSafe(link)}\">تأكيد الإيميل</a></p>" +
              "<p style=\"color:#888\">الرابط صالح لمدة ٢٤ ساعة. لو أنت ما عملتش الحساب ده، تجاهل الرسالة.</p>";
        try { await email.SendAsync(user.Email, subject, body, ct); }
        catch (Exception ex) { log.LogError(ex, "Failed to send verification email to {Email}", user.Email); }
        if (!email.IsConfigured)
            log.LogWarning("Email verification link for {User}: {Link}", user.Username, link);
    }

    private static string hrefSafe(string link) => System.Net.WebUtility.HtmlEncode(link);

    public async Task ForgotPasswordAsync(string? emailAddr, string? baseUrl, string lang, CancellationToken ct)
    {
        var hasEmail = !string.IsNullOrWhiteSpace(emailAddr);
        var norm = hasEmail ? NormalizeEmail(emailAddr) : null;
        if (hasEmail && norm is null) throw new AppException(400, "err.emailInvalid");

        var user = norm is null ? null : await db.Users.FirstOrDefaultAsync(u => u.Email == norm, ct);
        if (user is null)
        {
            log.LogInformation("Password reset requested for unknown email {Email}.", norm);
            return;
        }
        if (string.IsNullOrEmpty(baseUrl)) return;

        var token = await IssueTokenAsync(user.Id, "reset", TimeSpan.FromMinutes(30), ct);
        var link = $"{baseUrl}/?resetToken={token}";
        var subject = lang == "en" ? "Masrofy — reset your password" : "Masrofy — استعادة كلمة المرور";
        var body = lang == "en"
            ? $"<p style=\"direction:ltr\">Hi {user.Username},</p><p>Choose a new password:</p>" +
              $"<p><a href=\"{hrefSafe(link)}\">Reset password</a></p>" +
              "<p style=\"color:#888\">This link expires in 30 minutes. If you didn't request it, ignore this message.</p>"
            : $"<p style=\"direction:rtl\">أهلاً {user.Username}،</p><p>عيّن كلمة مرور جديدة:</p>" +
              $"<p><a href=\"{hrefSafe(link)}\">استعادة كلمة المرور</a></p>" +
              "<p style=\"color:#888\">الرابط صالح لمدة ٣٠ دقيقة. لو أنت ما طلبتش ده، تجاهل الرسالة.</p>";
        try
        {
            await email.SendAsync(user.Email!, subject, body, ct);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Failed to send reset email to {Email}", user.Email);
            throw new AppException(503, "err.emailSendFailed");
        }
        if (!email.IsConfigured)
            log.LogWarning("Password reset link for {User}: {Link}", user.Username, link);
    }

    public async Task ResetPasswordAsync(string? token, string? newPassword, CancellationToken ct)
    {
        if (newPassword is null || newPassword.Length < 8 || newPassword.Length > 100)
            throw new AppException(400, "err.passwordLengthNew");
        if (string.IsNullOrWhiteSpace(token)) throw new AppException(400, "err.resetInvalid");
        var hash = HashToken(token.Trim());
        var t = await db.EmailTokens.FirstOrDefaultAsync(x => x.TokenHash == hash && x.Purpose == "reset", ct);
        if (t is null || t.UsedAt is not null || t.ExpiresAt < DateTime.UtcNow)
            throw new AppException(400, "err.resetInvalid");
        var user = await db.Users.FirstAsync(u => u.Id == t.UserId, ct);
        user.PasswordHash = Hasher.HashPassword(user, newPassword);
        user.EmailVerified = true; // proved ownership through the emailed link
        if (user.ExternalProvider is not null) user.ExternalProvider = null;
        user.AuthStamp = NewStamp(); // invalidate every existing session
        t.UsedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task VerifyEmailAsync(string? token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) throw new AppException(400, "err.verifyInvalid");
        var hash = HashToken(token.Trim());
        var t = await db.EmailTokens.FirstOrDefaultAsync(x => x.TokenHash == hash && x.Purpose == "verify", ct);
        if (t is null || t.UsedAt is not null || t.ExpiresAt < DateTime.UtcNow)
            throw new AppException(400, "err.verifyInvalid");
        var user = await db.Users.FirstAsync(u => u.Id == t.UserId, ct);
        user.EmailVerified = true;
        t.UsedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task ResendVerificationAsync(int uid, string? baseUrl, string lang, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (user.Email is null) throw new AppException(400, "err.emailMissing");
        if (user.EmailVerified) return;
        await SendVerificationAsync(user, baseUrl, lang, ct);
    }

    // ---- two-factor (TOTP) ----
    public async Task<TwoFactorSetupDto> SetupTwoFactorAsync(int uid, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (user.TwoFactorEnabled) throw new AppException(409, "err.twofaAlreadyEnabled");
        var secret = Totp.GenerateSecret();
        user.TwoFactorSecret = secret;
        await db.SaveChangesAsync(ct);
        return new TwoFactorSetupDto(secret, Totp.OtpAuthUri(secret, user.Username));
    }

    public async Task<string> GetTwoFactorQrUriAsync(int uid, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == uid, ct);
        if (string.IsNullOrEmpty(user.TwoFactorSecret)) throw new AppException(400, "err.twofaSetupRequired");
        return Totp.OtpAuthUri(user.TwoFactorSecret, user.Username);
    }

    public async Task<User> EnableTwoFactorAsync(int uid, string? code, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (user.TwoFactorEnabled) throw new AppException(409, "err.twofaAlreadyEnabled");
        if (string.IsNullOrEmpty(user.TwoFactorSecret)) throw new AppException(400, "err.twofaSetupRequired");
        if (!Totp.Verify(user.TwoFactorSecret, code, window: 2)) throw new AppException(400, "err.twofaInvalidCode");
        user.TwoFactorEnabled = true;
        await db.SaveChangesAsync(ct);
        return user;
    }

    public async Task<User> DisableTwoFactorAsync(int uid, string? code, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (!user.TwoFactorEnabled) throw new AppException(400, "err.twofaNotEnabled");
        if (!Totp.Verify(user.TwoFactorSecret, code, window: 2)) throw new AppException(400, "err.twofaInvalidCode");
        user.TwoFactorEnabled = false;
        user.TwoFactorSecret = null;
        await db.SaveChangesAsync(ct);
        return user;
    }

    public async Task<User> VerifyTwoFactorLoginAsync(int uid, string? code, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (!user.TwoFactorEnabled || user.TwoFactorSecret is null)
            throw new AppException(400, "err.twofaNotEnabled");
        if (!Totp.Verify(user.TwoFactorSecret, code, window: 2)) throw new AppException(400, "err.twofaInvalidCode");
        await EnsureStampAsync(user, ct);
        return user;
    }

    public async Task<User> LinkGoogleAsync(int uid, string? email, CancellationToken ct)
    {
        var normEmail = (email ?? "").Trim().ToLowerInvariant();
        if (normEmail.Length is 0 or > 254 || !normEmail.Contains('@') || normEmail.StartsWith('@') || normEmail.EndsWith('@'))
            throw new AppException(400, "err.googleNoEmail");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (await db.Users.AnyAsync(u => u.Email == normEmail && u.Id != uid, ct))
            throw new AppException(409, "err.emailTaken");
        user.Email = normEmail;
        user.EmailVerified = true; // Google verified this address
        await db.SaveChangesAsync(ct);
        return user;
    }

    public async Task<FamilyDto> CreateFamilyAsync(int uid, string? name, CancellationToken ct)
    {
        var user = await db.Users.Include(u => u.Family).FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (user.FamilyId is not null) throw new AppException(409, "err.familyExists");

        var famName = (name ?? "").Trim();
        if (famName.Length is 0 or > 60) throw new AppException(400, "err.familyName");

        var code = await NewFamilyCodeAsync(ct);
        var family = new Family { Code = code, Name = famName, OwnerUserId = uid };
        db.Families.Add(family);
        await db.SaveChangesAsync(ct);
        user.FamilyId = family.Id;
        await db.SaveChangesAsync(ct);
        return await FamilyDtoAsync(family.Id, ct);
    }

    public async Task<FamilyDto> JoinFamilyAsync(int uid, string? code, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (user.FamilyId is not null) throw new AppException(409, "err.familyExists");

        var norm = (code ?? "").Trim().ToUpperInvariant();
        if (norm.Length is 0 or > 12) throw new AppException(400, "err.familyCode");
        var family = await db.Families.FirstOrDefaultAsync(f => f.Code == norm, ct)
            ?? throw new AppException(404, "err.familyNotFound");

        user.FamilyId = family.Id;
        await db.SaveChangesAsync(ct);
        return await FamilyDtoAsync(family.Id, ct);
    }

    public async Task LeaveFamilyAsync(int uid, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            ?? throw new AppException(401, "err.reauth");
        if (user.FamilyId is null) throw new AppException(400, "err.notInFamily");
        user.FamilyId = null;
        await db.SaveChangesAsync(ct);
    }

    public async Task<FamilyDto?> GetFamilyAsync(int uid, CancellationToken ct)
    {
        var familyId = await db.Users.Where(u => u.Id == uid).Select(u => u.FamilyId).FirstOrDefaultAsync(ct);
        return familyId is null ? null : await FamilyDtoAsync(familyId.Value, ct);
    }

    private async Task<FamilyDto> FamilyDtoAsync(int familyId, CancellationToken ct)
    {
        var family = await db.Families.AsNoTracking().FirstAsync(f => f.Id == familyId, ct);
        var members = await db.Users.AsNoTracking().Where(u => u.FamilyId == familyId)
            .OrderBy(u => u.Id).Select(u => u.Username).ToListAsync(ct);
        var owner = await db.Users.AsNoTracking().Where(u => u.Id == family.OwnerUserId)
            .Select(u => u.Username).FirstAsync(ct);
        return new FamilyDto(family.Code, family.Name, owner, members);
    }

    private async Task<string> NewFamilyCodeAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var chars = new char[6];
            for (var i = 0; i < chars.Length; i++)
                chars[i] = CodeAlphabet[Random.Shared.Next(CodeAlphabet.Length)];
            var code = new string(chars);
            if (!await db.Families.AnyAsync(f => f.Code == code, ct)) return code;
        }
        throw new AppException(500, "err.familyCodeGen");
    }
}
