using Masrofy.Models;
using Masrofy.Services;
using Microsoft.EntityFrameworkCore;

namespace Masrofy.Tests;

public class AccountServiceTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly AccountService _svc;
    private readonly CancellationToken _ct = CancellationToken.None;

    public AccountServiceTests() => _svc = _db.Accounts();
    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Register_CreatesUserAndSettings()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", _ct);
        Assert.Equal("ahmed123", user.Username);
        Assert.NotNull(_db.Db.Settings.SingleOrDefault(s => s.UserId == user.Id));
        Assert.NotEmpty(user.PasswordHash);
    }

    [Fact]
    public async Task Register_DuplicateUsername_Throws409()
    {
        await _svc.RegisterAsync("ahmed123", "password1", _ct);
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.RegisterAsync("AHMED123", "password2", _ct));
        Assert.Equal(409, ex.Status);
    }

    [Theory]
    [InlineData("ab", "password1")]
    [InlineData("valid name!", "password1")]
    [InlineData("validname", "short")]
    public async Task Register_InvalidInput_Throws400(string user, string pass)
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.RegisterAsync(user, pass, _ct));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task Login_CorrectPassword_Succeeds()
    {
        await _svc.RegisterAsync("ahmed123", "password1", _ct);
        var user = await _svc.LoginAsync("ahmed123", "password1", _ct);
        Assert.Equal("ahmed123", user.Username);
    }

    [Fact]
    public async Task Login_WrongPassword_Throws401()
    {
        await _svc.RegisterAsync("ahmed123", "password1", _ct);
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.LoginAsync("ahmed123", "wrongpass", _ct));
        Assert.Equal(401, ex.Status);
    }

    [Fact]
    public async Task Login_UnknownUser_Throws401()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.LoginAsync("nobody", "password1", _ct));
        Assert.Equal(401, ex.Status);
    }

    [Fact]
    public async Task ChangePassword_WithCorrectOld_Succeeds()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", _ct);
        await _svc.ChangePasswordAsync(user.Id, "password1", "newpass99", _ct);
        var loggedIn = await _svc.LoginAsync("ahmed123", "newpass99", _ct);
        Assert.Equal(user.Id, loggedIn.Id);
    }

    [Fact]
    public async Task ChangePassword_WrongOld_Throws400()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", _ct);
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.ChangePasswordAsync(user.Id, "badold", "newpass99", _ct));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task Family_CreateJoinAndLeave_Works()
    {
        var a = await _svc.RegisterAsync("alice01", "password1", _ct);
        var b = await _svc.RegisterAsync("bob0001", "password1", _ct);

        var fam = await _svc.CreateFamilyAsync(a.Id, "أسرة أحمد", _ct);
        Assert.Equal(6, fam.Code.Length);
        Assert.Contains("alice01", fam.Members);

        var joined = await _svc.JoinFamilyAsync(b.Id, fam.Code.ToLowerInvariant(), _ct);
        Assert.Equal(2, joined.Members.Count);
        Assert.Contains("bob0001", joined.Members);

        await _svc.LeaveFamilyAsync(b.Id, _ct);
        var after = await _svc.GetFamilyAsync(b.Id, _ct);
        Assert.Null(after);
    }

    [Fact]
    public async Task Family_JoinWithBadCode_Throws404()
    {
        var a = await _svc.RegisterAsync("alice01", "password1", _ct);
        var b = await _svc.RegisterAsync("bob0001", "password1", _ct);
        await _svc.CreateFamilyAsync(a.Id, "عائلة", _ct);
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.JoinFamilyAsync(b.Id, "ZZZZZZ", _ct));
        Assert.Equal(404, ex.Status);
    }

    [Fact]
    public async Task Family_TwiceInSameFamily_Throws409()
    {
        var a = await _svc.RegisterAsync("alice01", "password1", _ct);
        var b = await _svc.RegisterAsync("bob0001", "password1", _ct);
        var fam = await _svc.CreateFamilyAsync(a.Id, "عائلة", _ct);
        await _svc.JoinFamilyAsync(b.Id, fam.Code, _ct);
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.JoinFamilyAsync(b.Id, fam.Code, _ct));
        Assert.Equal(409, ex.Status);
    }

    [Fact]
    public async Task GoogleSignIn_NewUser_CreatesUserAndSettings()
    {
        var user = await _svc.SignInWithGoogleAsync("ahmed@example.com", "Ahmed Ali", true, _ct);
        Assert.Equal("ahmed", user.Username);
        Assert.Equal("ahmed@example.com", user.Email);
        Assert.Equal("google", user.ExternalProvider);
        Assert.NotNull(_db.Db.Settings.SingleOrDefault(s => s.UserId == user.Id));
        Assert.NotEmpty(user.PasswordHash);
    }

    [Fact]
    public async Task GoogleSignIn_ExistingEmail_ReturnsSameUser()
    {
        var first = await _svc.SignInWithGoogleAsync("ahmed@example.com", "Ahmed", true, _ct);
        var second = await _svc.SignInWithGoogleAsync("AHMED@example.com", "Ahmed A", true, _ct);
        Assert.Equal(first.Id, second.Id);
        Assert.Single(_db.Db.Users);
    }

    [Fact]
    public async Task GoogleSignIn_RegistrationClosed_Throws403()
    {
        await _svc.SignInWithGoogleAsync("old@example.com", "Old", true, _ct);
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.SignInWithGoogleAsync("new@example.com", "New", false, _ct));
        Assert.Equal(403, ex.Status);
        Assert.Equal(1, await _db.Db.Users.CountAsync());
    }

    [Fact]
    public async Task GoogleSignIn_ExistingEmail_AllowedWhenRegistrationClosed()
    {
        await _svc.SignInWithGoogleAsync("old@example.com", "Old", true, _ct);
        var user = await _svc.SignInWithGoogleAsync("old@example.com", "Old", false, _ct);
        Assert.Equal("old@example.com", user.Email);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task GoogleSignIn_BadEmail_Throws400(string? email)
    {
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.SignInWithGoogleAsync(email, "Someone", true, _ct));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task GoogleSignIn_UsernameConflicts_UsesFallback()
    {
        await _svc.RegisterAsync("ahmed", "password1", _ct);
        var user = await _svc.SignInWithGoogleAsync("ahmed@example.com", "Ahmed", true, _ct);
        Assert.NotEqual("ahmed", user.Username);
        Assert.Matches(@"^[A-Za-z0-9._-]{3,30}$", user.Username);
    }

    [Fact]
    public async Task ChangePassword_ExternalUser_Throws403()
    {
        var user = await _svc.SignInWithGoogleAsync("g@example.com", "G", true, _ct);
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.ChangePasswordAsync(user.Id, "whatever", "newpass99", _ct));
        Assert.Equal(403, ex.Status);
    }

    // ---- email verification ----
    [Fact]
    public async Task Register_WithEmail_IsUnverified()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", "Ahmed@Example.com", "http://localhost", "en", _ct);
        Assert.Equal("ahmed@example.com", user.Email);
        Assert.False(user.EmailVerified);
        var me = await _svc.GetMeAsync(user.Id, _ct);
        Assert.False(me.EmailVerified);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Throws409()
    {
        await _svc.RegisterAsync("ahmed123", "password1", "a@b.com", null, "en", _ct);
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.RegisterAsync("other01", "password1", "A@B.com", null, "en", _ct));
        Assert.Equal(409, ex.Status);
        Assert.Equal("err.emailTaken", ex.Message);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("a@b")]
    [InlineData("@x.com")]
    public async Task Register_InvalidEmail_Throws400(string email)
    {
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.RegisterAsync("ahmed123", "password1", email, null, "en", _ct));
        Assert.Equal(400, ex.Status);
        Assert.Equal("err.emailInvalid", ex.Message);
    }

    [Fact]
    public async Task VerifyEmail_TokenRoundTrip()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", "a@b.com", null, "en", _ct);
        var token = await _svc.IssueTokenAsync(user.Id, "verify", TimeSpan.FromHours(1), _ct);
        await _svc.VerifyEmailAsync(token, _ct);
        Assert.True((await _svc.GetMeAsync(user.Id, _ct)).EmailVerified);
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.VerifyEmailAsync(token, _ct));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task VerifyEmail_ExpiredToken_Throws400()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", "a@b.com", null, "en", _ct);
        var token = await _svc.IssueTokenAsync(user.Id, "verify", TimeSpan.FromMinutes(-1), _ct);
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.VerifyEmailAsync(token, _ct));
        Assert.Equal("err.verifyInvalid", ex.Message);
    }

    [Fact]
    public async Task VerifyEmail_BadToken_Throws400()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.VerifyEmailAsync("deadbeef", _ct));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task GoogleSignIn_UnverifiedLocalUser_BecomesVerified()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", "a@b.com", null, "en", _ct);
        Assert.False(user.EmailVerified);
        var signedIn = await _svc.SignInWithGoogleAsync("a@b.com", "Ahmed", true, _ct);
        Assert.Equal(user.Id, signedIn.Id);
        Assert.True(signedIn.EmailVerified);
    }

    // ---- password reset ----
    [Fact]
    public async Task ResetPassword_TokenRoundTrip()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", "a@b.com", null, "en", _ct);
        var token = await _svc.IssueTokenAsync(user.Id, "reset", TimeSpan.FromMinutes(30), _ct);
        await _svc.ResetPasswordAsync(token, "newpass99", _ct);

        var loggedIn = await _svc.LoginAsync("ahmed123", "newpass99", _ct);
        Assert.Equal(user.Id, loggedIn.Id);
        Assert.True((await _svc.GetMeAsync(user.Id, _ct)).EmailVerified); // reset proves ownership

        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.ResetPasswordAsync(token, "another99", _ct));
        Assert.Equal("err.resetInvalid", ex.Message);
    }

    [Fact]
    public async Task ResetPassword_ExpiredToken_Throws400()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", "a@b.com", null, "en", _ct);
        var token = await _svc.IssueTokenAsync(user.Id, "reset", TimeSpan.FromMinutes(-1), _ct);
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.ResetPasswordAsync(token, "newpass99", _ct));
        Assert.Equal("err.resetInvalid", ex.Message);
    }

    [Fact]
    public async Task ResetPassword_ExternalUser_GainsPassword()
    {
        var user = await _svc.SignInWithGoogleAsync("g@example.com", "G", true, _ct);
        var token = await _svc.IssueTokenAsync(user.Id, "reset", TimeSpan.FromMinutes(30), _ct);
        await _svc.ResetPasswordAsync(token, "newpass99", _ct);
        var reloaded = await _svc.GetMeAsync(user.Id, _ct);
        Assert.False(reloaded.External);
        var loggedIn = await _svc.LoginAsync(user.Username, "newpass99", _ct);
        Assert.Equal(user.Id, loggedIn.Id);
    }

    [Fact]
    public async Task ForgotPassword_UnknownEmail_NoThrow_NoToken()
    {
        await _svc.ForgotPasswordAsync("nobody@example.com", "http://localhost", "en", _ct);
        Assert.Equal(0, await _db.Db.EmailTokens.CountAsync());
    }

    [Fact]
    public async Task ForgotPassword_BadFormat_Throws400()
    {
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.ForgotPasswordAsync("not-an-email", "http://localhost", "en", _ct));
        Assert.Equal(400, ex.Status);
    }

    // ---- session stamps ----
    [Fact]
    public async Task ChangePassword_RotatesAuthStamp()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", _ct);
        var before = user.AuthStamp;
        Assert.NotNull(before);
        var after = await _svc.ChangePasswordAsync(user.Id, "password1", "newpass99", _ct);
        Assert.NotEqual(before, after.AuthStamp);
    }

    [Fact]
    public async Task RotateStamp_InvalidatesPreviousStamp()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", _ct);
        var before = user.AuthStamp;
        await _svc.RotateStampAsync(user.Id, _ct);
        var after = (await _svc.GetMeAsync(user.Id, _ct)).Username; // keep query warm
        Assert.NotNull(after);
        var current = _db.Db.Users.AsNoTracking().First(u => u.Id == user.Id).AuthStamp;
        Assert.NotEqual(before, current);
    }

    // ---- two-factor ----
    [Fact]
    public async Task TwoFactor_EnableVerifyDisable_Flow()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", _ct);
        var setup = await _svc.SetupTwoFactorAsync(user.Id, _ct);
        Assert.False(string.IsNullOrEmpty(setup.Secret));
        Assert.StartsWith("otpauth://totp/", setup.OtpAuthUri);

        var bad = await Assert.ThrowsAsync<AppException>(() => _svc.EnableTwoFactorAsync(user.Id, "abc12x", _ct));
        Assert.Equal("err.twofaInvalidCode", bad.Message);

        await _svc.EnableTwoFactorAsync(user.Id, Totp.CurrentCode(setup.Secret), _ct);
        Assert.True((await _svc.GetMeAsync(user.Id, _ct)).TwoFactor);

        var wrongLogin = await Assert.ThrowsAsync<AppException>(
            () => _svc.VerifyTwoFactorLoginAsync(user.Id, "not-a-code", _ct));
        Assert.Equal("err.twofaInvalidCode", wrongLogin.Message);

        var ok = await _svc.VerifyTwoFactorLoginAsync(user.Id, Totp.CurrentCode(setup.Secret), _ct);
        Assert.Equal(user.Id, ok.Id);

        await _svc.DisableTwoFactorAsync(user.Id, Totp.CurrentCode(setup.Secret), _ct);
        Assert.False((await _svc.GetMeAsync(user.Id, _ct)).TwoFactor);
        var ex = await Assert.ThrowsAsync<AppException>(
            () => _svc.VerifyTwoFactorLoginAsync(user.Id, Totp.CurrentCode(setup.Secret), _ct));
        Assert.Equal("err.twofaNotEnabled", ex.Message);
    }

    [Fact]
    public async Task TwoFactor_EnableTwice_Throws409()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", _ct);
        var setup = await _svc.SetupTwoFactorAsync(user.Id, _ct);
        await _svc.EnableTwoFactorAsync(user.Id, Totp.CurrentCode(setup.Secret), _ct);
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.SetupTwoFactorAsync(user.Id, _ct));
        Assert.Equal(409, ex.Status);
    }

    [Fact]
    public async Task TwoFactor_EnableWithoutSetup_Throws400()
    {
        var user = await _svc.RegisterAsync("ahmed123", "password1", _ct);
        var ex = await Assert.ThrowsAsync<AppException>(() => _svc.EnableTwoFactorAsync(user.Id, "123456", _ct));
        Assert.Equal("err.twofaSetupRequired", ex.Message);
    }

    [Fact]
    public async Task Totp_CurrentCode_IsAccepted()
    {
        var secret = Totp.GenerateSecret();
        Assert.Equal(6, Totp.CurrentCode(secret).Length);
        Assert.True(Totp.Verify(secret, Totp.CurrentCode(secret)));
        Assert.False(Totp.Verify(Totp.GenerateSecret(), Totp.CurrentCode(secret)));
    }
}
