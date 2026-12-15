using System.Text;
using System.Security.Cryptography;
using System.Web;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Gmail.v1;
using Google.Apis.Gmail.v1.Data;
using Google.Apis.Services;
using Masrofy.Data;
using Masrofy.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Masrofy.Services;

public sealed class GoogleGmailService
{
    private readonly AppDbContext _db;
    private readonly TokenEncryptionService _crypto;
    private readonly IConfiguration _cfg;
    private readonly ILogger<GoogleGmailService> _log;

    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _redirectUri;
    private readonly string[] _scopes = new[]
    {
        "openid",
        "email",
        "profile",
        "https://www.googleapis.com/auth/gmail.send"
    };

    private readonly GoogleAuthorizationCodeFlow _flow;

    public GoogleGmailService(
        AppDbContext db,
        TokenEncryptionService crypto,
        IConfiguration cfg,
        ILogger<GoogleGmailService> log)
    {
        _db = db;
        _crypto = crypto;
        _cfg = cfg;
        _log = log;

        _clientId = _cfg["GOOGLE_CLIENT_ID"] ?? _cfg["Authentication:Google:ClientId"]
            ?? throw new InvalidOperationException("GOOGLE_CLIENT_ID not configured");
        _clientSecret = _cfg["GOOGLE_CLIENT_SECRET"] ?? _cfg["Authentication:Google:ClientSecret"]
            ?? throw new InvalidOperationException("GOOGLE_CLIENT_SECRET not configured");
        _redirectUri = _cfg["GOOGLE_REDIRECT_URI"] ?? _cfg["Authentication:Google:RedirectUri"]
            ?? throw new InvalidOperationException("GOOGLE_REDIRECT_URI not configured");

        _flow = new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = new ClientSecrets
            {
                ClientId = _clientId,
                ClientSecret = _clientSecret
            },
            Scopes = _scopes
        });
    }

    // --- PKCE helpers ---
    private static string GenerateCodeVerifier()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Base64UrlEncode(bytes);
    }

    private static string GenerateCodeChallenge(string codeVerifier)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(codeVerifier));
        return Base64UrlEncode(bytes);
    }

    private static string Base64UrlEncode(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    // --- OAuth Flow ---

    public (string AuthUrl, string State, string CodeVerifier) BuildAuthUrl(int userId)
    {
        var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var codeVerifier = GenerateCodeVerifier();
        var codeChallenge = GenerateCodeChallenge(codeVerifier);

        // Embed code_verifier in state for stateless approach
        var combinedState = $"{state}.{codeVerifier}";

        // Build authorization URL manually with all required parameters
        var scope = string.Join(" ", _scopes);
        var encodedScope = HttpUtility.UrlEncode(scope);
        var encodedRedirectUri = HttpUtility.UrlEncode(_redirectUri);
        var encodedState = HttpUtility.UrlEncode(combinedState);
        var encodedCodeChallenge = HttpUtility.UrlEncode(codeChallenge);

        var authUrl = $"https://accounts.google.com/o/oauth2/v2/auth" +
            $"?client_id={_clientId}" +
            $"&redirect_uri={encodedRedirectUri}" +
            $"&scope={encodedScope}" +
            $"&response_type=code" +
            $"&state={encodedState}" +
            $"&access_type=offline" +
            $"&prompt=consent" +
            $"&include_granted_scopes=true" +
            $"&code_challenge={encodedCodeChallenge}" +
            $"&code_challenge_method=S256";

        return (authUrl, state, codeVerifier);
    }

    public async Task<GoogleGmailAccount> HandleCallbackAsync(int userId, string state, string code, CancellationToken ct)
    {
        // Parse state to get code_verifier
        var parts = state.Split('.', 2);
        if (parts.Length != 2)
            throw new AppException(400, "gmail.invalidState");

        var expectedState = parts[0];
        var codeVerifier = parts[1];

        // Verify state format
        if (string.IsNullOrWhiteSpace(expectedState) || expectedState.Length != 64)
            throw new AppException(400, "gmail.invalidState");

        // Exchange code for tokens
        var tokenResponse = await ExchangeCodeForTokensAsync(code, codeVerifier, ct);

        // Fetch user's Google email
        var googleEmail = await FetchGoogleEmailAsync(tokenResponse.AccessToken!, ct);

        // Check if this email is already connected to another user
        var existing = await _db.GoogleGmailAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.GoogleEmail == googleEmail && g.UserId != userId, ct);
        if (existing is not null)
            throw new AppException(409, "gmail.emailTaken");

        // Upsert the account
        var account = await _db.GoogleGmailAccounts
            .FirstOrDefaultAsync(g => g.UserId == userId && g.GoogleEmail == googleEmail, ct);

        var refreshTokenEncrypted = tokenResponse.RefreshToken is not null
            ? _crypto.Encrypt(tokenResponse.RefreshToken)
            : "";

        if (account is null)
        {
            account = new GoogleGmailAccount
            {
                UserId = userId,
                GoogleEmail = googleEmail,
                RefreshTokenEncrypted = refreshTokenEncrypted,
                Scopes = string.Join(" ", _scopes),
                ConnectedAt = DateTime.UtcNow
            };
            _db.GoogleGmailAccounts.Add(account);
        }
        else
        {
            // If we got a new refresh token, update it
            if (!string.IsNullOrEmpty(refreshTokenEncrypted))
                account.RefreshTokenEncrypted = refreshTokenEncrypted;
            account.NeedsReconnect = false;
            account.LastError = null;
            account.LastErrorAt = null;
        }

        account.AccessTokenEncrypted = _crypto.Encrypt(tokenResponse.AccessToken!);
        account.AccessTokenExpiresAt = DateTime.UtcNow.AddSeconds(tokenResponse.ExpiresInSeconds ?? 3600);

        await _db.SaveChangesAsync(ct);
        return account;
    }

    private async Task<TokenResponse> ExchangeCodeForTokensAsync(string code, string codeVerifier, CancellationToken ct)
    {
        using var http = new HttpClient();
        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = _clientId,
            ["client_secret"] = _clientSecret,
            ["redirect_uri"] = _redirectUri,
            ["grant_type"] = "authorization_code",
            ["code_verifier"] = codeVerifier
        });

        var response = await http.PostAsync("https://oauth2.googleapis.com/token", content, ct);
        var json = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            _log.LogError("Token exchange failed: {Status} {Body}", response.StatusCode, json);
            throw new AppException(400, "gmail.tokenExchangeFailed");
        }

        var tokenResponse = System.Text.Json.JsonSerializer.Deserialize<TokenResponse>(json, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (tokenResponse is null || string.IsNullOrEmpty(tokenResponse.AccessToken))
            throw new AppException(400, "gmail.tokenExchangeFailed");

        return tokenResponse;
    }

    private async Task<string> FetchGoogleEmailAsync(string accessToken, CancellationToken ct)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        var resp = await http.GetAsync("https://www.googleapis.com/oauth2/v3/userinfo", ct);
        if (!resp.IsSuccessStatusCode)
            throw new AppException(400, "gmail.fetchEmailFailed");

        var json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var email = doc.RootElement.GetProperty("email").GetString();
        if (string.IsNullOrWhiteSpace(email))
            throw new AppException(400, "gmail.noEmail");
        return email.ToLowerInvariant();
    }

    // --- Token Management ---

    public async Task<string> GetValidAccessTokenAsync(int userId, string googleEmail, CancellationToken ct)
    {
        var account = await _db.GoogleGmailAccounts
            .FirstOrDefaultAsync(g => g.UserId == userId && g.GoogleEmail == googleEmail, ct)
            ?? throw new AppException(404, "gmail.notConnected");

        if (account.NeedsReconnect)
            throw new AppException(400, "gmail.needsReconnect");

        // Check if token is still valid (with 5 min buffer)
        if (account.AccessTokenExpiresAt > DateTime.UtcNow.AddMinutes(5))
        {
            return _crypto.Decrypt(account.AccessTokenEncrypted);
        }

        // Refresh token
        return await RefreshAccessTokenAsync(account, ct);
    }

    private async Task<string> RefreshAccessTokenAsync(GoogleGmailAccount account, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(account.RefreshTokenEncrypted))
        {
            account.NeedsReconnect = true;
            account.LastError = "missing_refresh_token";
            account.LastErrorAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            throw new AppException(400, "gmail.missingRefreshToken");
        }

        var refreshToken = _crypto.Decrypt(account.RefreshTokenEncrypted);

        using var http = new HttpClient();
        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["refresh_token"] = refreshToken,
            ["client_id"] = _clientId,
            ["client_secret"] = _clientSecret,
            ["grant_type"] = "refresh_token"
        });

        try
        {
            var response = await http.PostAsync("https://oauth2.googleapis.com/token", content, ct);
            var json = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                var error = doc.RootElement.GetProperty("error").GetString();
                if (error == "invalid_grant")
                {
                    _log.LogWarning("Refresh token invalid for {Email}, marking needs reconnect", account.GoogleEmail);
                    account.NeedsReconnect = true;
                    account.LastError = "invalid_grant";
                    account.LastErrorAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(ct);
                    throw new AppException(400, "gmail.needsReconnect");
                }

                _log.LogWarning("Token refresh failed: {Status} {Body}", response.StatusCode, json);
                if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                    throw new AppException(429, "gmail.rateLimited");

                account.LastError = "refresh_failed";
                account.LastErrorAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
                throw new AppException(500, "gmail.refreshFailed");
            }

            var tokenResponse = System.Text.Json.JsonSerializer.Deserialize<TokenResponse>(json, new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (tokenResponse is null || string.IsNullOrEmpty(tokenResponse.AccessToken))
                throw new InvalidOperationException("Empty token response");

            account.AccessTokenEncrypted = _crypto.Encrypt(tokenResponse.AccessToken);
            account.AccessTokenExpiresAt = DateTime.UtcNow.AddSeconds(tokenResponse.ExpiresInSeconds ?? 3600);
            account.NeedsReconnect = false;
            account.LastError = null;
            account.LastErrorAt = null;

            // Google may issue a new refresh token
            if (!string.IsNullOrEmpty(tokenResponse.RefreshToken))
            {
                account.RefreshTokenEncrypted = _crypto.Encrypt(tokenResponse.RefreshToken);
            }

            await _db.SaveChangesAsync(ct);
            return tokenResponse.AccessToken;
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception ex) when (IsRateLimit(ex))
        {
            _log.LogWarning(ex, "Rate limited refreshing token for {Email}", account.GoogleEmail);
            throw new AppException(429, "gmail.rateLimited");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to refresh token for {Email}", account.GoogleEmail);
            account.LastError = "refresh_failed";
            account.LastErrorAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            throw new AppException(500, "gmail.refreshFailed");
        }
    }

    private static bool IsRateLimit(Exception ex)
    {
        return ex.Message.Contains("429") || ex.Message.Contains("rate limit", StringComparison.OrdinalIgnoreCase);
    }

    // --- Revoke / Disconnect ---

    public async Task DisconnectAsync(int userId, string googleEmail, CancellationToken ct)
    {
        var account = await _db.GoogleGmailAccounts
            .FirstOrDefaultAsync(g => g.UserId == userId && g.GoogleEmail == googleEmail, ct);

        if (account is null) return; // Idempotent

        // Try to revoke at Google
        if (!string.IsNullOrEmpty(account.RefreshTokenEncrypted))
        {
            try
            {
                var refreshToken = _crypto.Decrypt(account.RefreshTokenEncrypted);
                await RevokeTokenAsync(refreshToken, ct);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Failed to revoke token at Google for {Email}", googleEmail);
            }
        }

        _db.GoogleGmailAccounts.Remove(account);
        await _db.SaveChangesAsync(ct);
    }

    private static async Task RevokeTokenAsync(string token, CancellationToken ct)
    {
        using var http = new HttpClient();
        var content = new FormUrlEncodedContent(new Dictionary<string, string> { { "token", token } });
        await http.PostAsync("https://oauth2.googleapis.com/revoke", content, ct);
    }

    // --- List Accounts ---

    public async Task<List<GoogleGmailAccount>> GetAccountsAsync(int userId, CancellationToken ct)
        => await _db.GoogleGmailAccounts
            .AsNoTracking()
            .Where(g => g.UserId == userId)
            .OrderByDescending(g => g.ConnectedAt)
            .ToListAsync(ct);

    // --- Send Email ---

    public async Task SendEmailAsync(int userId, string googleEmail, string to, string subject, string htmlBody, string? textBody, CancellationToken ct)
    {
        var accessToken = await GetValidAccessTokenAsync(userId, googleEmail, ct);

        var message = BuildMimeMessage(googleEmail, to, subject, htmlBody, textBody);
        var raw = Base64UrlEncode(Encoding.UTF8.GetBytes(message));

        var gmailService = new GmailService(new BaseClientService.Initializer
        {
            HttpClientInitializer = GoogleCredential.FromAccessToken(accessToken),
            ApplicationName = "Masrofy"
        });

        var request = gmailService.Users.Messages.Send(new Message { Raw = raw }, "me");

        // Retry with backoff for rate limits
        const int maxRetries = 3;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                await request.ExecuteAsync(ct);
                return;
            }
            catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.TooManyRequests && attempt < maxRetries)
            {
                var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt) * 0.5 + Random.Shared.NextDouble() * 0.5);
                _log.LogWarning("Gmail API rate limited, retrying in {Delay}", delay);
                await Task.Delay(delay, ct);
            }
            catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                // Token might have been revoked externally
                var account = await _db.GoogleGmailAccounts
                    .FirstOrDefaultAsync(g => g.UserId == userId && g.GoogleEmail == googleEmail, ct);
                if (account is not null)
                {
                    account.NeedsReconnect = true;
                    account.LastError = "unauthorized";
                    account.LastErrorAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(ct);
                }
                throw new AppException(401, "gmail.needsReconnect");
            }
        }
    }

    private static string BuildMimeMessage(string from, string to, string subject, string htmlBody, string? textBody)
    {
        var boundary = "boundary_" + Guid.NewGuid().ToString("N");
        var nl = "\r\n";

        var sb = new StringBuilder();
        sb.Append($"From: {from}{nl}");
        sb.Append($"To: {to}{nl}");
        sb.Append($"Subject: =?utf-8?B?{Convert.ToBase64String(Encoding.UTF8.GetBytes(subject))}?={nl}");
        sb.Append($"MIME-Version: 1.0{nl}");
        sb.Append($"Content-Type: multipart/alternative; boundary=\"{boundary}\"{nl}");
        sb.Append(nl);

        // Plain text part
        if (!string.IsNullOrEmpty(textBody))
        {
            sb.Append($"--{boundary}{nl}");
            sb.Append($"Content-Type: text/plain; charset=utf-8{nl}");
            sb.Append($"Content-Transfer-Encoding: base64{nl}");
            sb.Append(nl);
            sb.Append($"{Convert.ToBase64String(Encoding.UTF8.GetBytes(textBody))}{nl}");
        }

        // HTML part
        sb.Append($"--{boundary}{nl}");
        sb.Append($"Content-Type: text/html; charset=utf-8{nl}");
        sb.Append($"Content-Transfer-Encoding: base64{nl}");
        sb.Append(nl);
        sb.Append($"{Convert.ToBase64String(Encoding.UTF8.GetBytes(htmlBody))}{nl}");

        sb.Append($"--{boundary}--{nl}");

        return sb.ToString();
    }
}

// Simple TokenResponse class for deserializing Google's token endpoint response
internal sealed class TokenResponse
{
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public int? ExpiresInSeconds { get; set; }
    public string? TokenType { get; set; }
    public string? Scope { get; set; }
}