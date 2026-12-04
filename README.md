# Masrofy — Daily Expense Management

A full-stack personal & family expense tracker: monthly income, expenses, savings target, recurring commitments, category budgets with over-spend warnings, CSV/JSON export, family sharing — with a hardened auth stack (Google login, e-mail verification, password reset, TOTP two-factor) and a fully bilingual **Arabic (RTL, default) / English (LTR)** interface.

[![CI](https://github.com/EngMohamedNowar/Daily-Expense-Management/actions/workflows/ci.yml/badge.svg)](https://github.com/EngMohamedNowar/Daily-Expense-Management/actions/workflows/ci.yml)
[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4)](https://dotnet.microsoft.com/)
[![Tests](https://img.shields.io/badge/tests-93%20passed-brightgreen)](#testing)

**English** | [العربية](README.ar.md)

---

## Table of contents

- [Overview](#overview)
- [Features](#features)
- [Tech stack](#tech-stack)
- [Quick start](#quick-start)
- [Configuration reference](#configuration-reference)
- [Google OAuth setup](#google-oauth-setup)
- [E-mail setup (SMTP)](#e-mail-setup-smtp)
- [How authentication works](#how-authentication-works)
- [Security model](#security-model)
- [Localization](#localization)
- [API reference](#api-reference)
- [Database & migrations](#database--migrations)
- [Project structure](#project-structure)
- [Testing](#testing)
- [Deployment](#deployment)
- [PWA](#pwa)

---

## Overview

| Layer | Choice |
|---|---|
| Backend | ASP.NET Core 8 (minimal APIs), EF Core 8 + SQL Server |
| Auth | Cookie sessions (`masrofy.auth`), Google OAuth 2.0, TOTP 2FA, e-mail verification |
| Frontend | Vanilla JS + CSS single-page app, no framework, no build step |
| i18n | `ar.json` / `en.json` (231 keys each), RTL/LTR switch |
| Logging | Serilog → console |
| Tests | 93 xUnit tests (unit + `WebApplicationFactory` integration) |
| CI | GitHub Actions: restore → Release build → full test run |
| Packaging | Dockerfile (multi-stage, non-root, `/app/data` volume) |

Everything runs as one process: the same host serves the API, the SPA, the PWA service worker, and the OAuth callbacks.

---

## Features

**Budgeting**
- Monthly base income + extra income entries, configurable savings percentage, any currency
- Expense add / edit / delete with search and CSV/JSON export
- Recurring monthly commitments with payment tracking (`paid` per month)
- Per-category monthly budgets with over-spend warnings
- 6-month chart, daily-limit and expected-savings statistics

**Family**
- Create a family, share a join-code, leave a family — one shared budget

**Accounts & security**
- Username/password registration (e-mail optional) + change password
- Sign in with Google (same e-mail links to the existing account)
- E-mail verification wall before any budget data is reachable
- Forgot/reset password via e-mailed link (30-minute token)
- TOTP two-factor authentication (Google Authenticator & compatible apps)
- “Sign out everywhere” — server-side session stamp kills every device instantly
- Per-IP rate limiting on all auth endpoints, Origin/Referer CSRF checks, strict security headers

**Product quality**
- Arabic (RTL, default) and English (LTR) with one-click switch
- PWA: installable, offline-capable static shell
- Progressive EF Core migrations applied automatically at startup

---

## Tech stack

- **.NET 8** / ASP.NET Core — minimal API endpoints in `Masrofy/Endpoints/ApiEndpoints.cs`
- **EF Core 8 + SQL Server** - database configured via `ConnectionStrings:Default`
- **Google authentication** middleware (`AddGoogle`) — enabled only when ClientId/ClientSecret are set
- **QRCoder** — renders the 2FA enrollment QR as a PNG, generated server-side
- **Serilog** — console sink, warnings for security-relevant events (e-mail links in dev mode)
- **xUnit** — unit tests for services, integration tests against the real pipeline

---

## Quick start

### Prerequisites

- [.NET SDK 8.0](https://dotnet.microsoft.com/download/dotnet/8.0)
- (optional) Docker, an SMTP account, a Google Cloud OAuth client

### Run locally

```bash
git clone https://github.com/EngMohamedNowar/Daily-Expense-Management.git
cd Daily-Expense-Management
dotnet restore Masrofy.sln
dotnet run --project Masrofy
```

Open the printed URL (e.g. `http://localhost:5000`). The database schema is created/migrated automatically on first run.

### Run tests

```bash
dotnet test Masrofy.sln            # Debug
dotnet test Masrofy.sln -c Release # same suite, Release build
```

### Run with Docker

```bash
docker build -t masrofy .
docker run -d -p 8080:8080 -v masrofy-data:/app/data masrofy
```

The app listens on `http://+:8080` inside the container; the database persists in the `masrofy-data` volume.

---

## Configuration reference

All keys live in `Masrofy/appsettings.json` and can be overridden with environment variables (`Section__Key` syntax, e.g. `Smtp__Host`).

| Key | Default | Purpose |
|---|---|---|
| `ConnectionStrings:Default` | `Server=...; Database=...; User Id=...; Password=...` | SQL Server connection string |
| `AllowRegistration` | `true` | Set `false` to close open sign-ups (Google may still create accounts) |
| `EnableHttpsRedirect` | `false` | Turn on behind a TLS-terminating reverse proxy |
| `AuthRateLimitPerMinute` | `8` | Fixed-window attempts/min per IP for login & other auth endpoints |
| `Authentication:Google:ClientId` | _(empty)_ | Google OAuth client ID — empty disables Google login |
| `Authentication:Google:ClientSecret` | _(empty)_ | Google OAuth client secret |
| `Smtp:Host` | _(empty)_ | SMTP server; **empty = e-mails are not sent** (links are logged instead) |
| `Smtp:Port` | `587` | SMTP port |
| `Smtp:User` / `Smtp:Password` | _(empty)_ | SMTP credentials |
| `Smtp:From` | `no-reply@masrofy.local` | From address (use a domain you control) |
| `Smtp:EnableSsl` | `true` | STARTTLS |
| `Serilog:MinimumLevel:Default` | `Information` | Log verbosity |

> **Never commit real secrets.** The repository ships with empty Google/SMTP credentials on purpose; set them via environment variables in production.

---

## Google OAuth setup

1. In [Google Cloud Console](https://console.cloud.google.com/) create (or pick) a project → **APIs & Services → Credentials → Create credentials → OAuth client ID → Web application**.
2. Add your authorized redirect URI: `https://your-domain.com/auth/google/callback` (and `http://localhost:5000/auth/google/callback` for local tests).
3. Configure the OAuth consent screen, add yourself as a test user while the app is in testing mode.
4. Put the client ID/secret into `Authentication:Google:ClientId` / `ClientSecret`.
5. Restart. `GET /auth/google/status` now returns `{"enabled":true}` and the login card shows the Google button.

**Linking rules**

| Situation | Result |
|---|---|
| Sign-in e-mail matches an existing account | You are signed in to that account (if it has no password yet, Google becomes its only login) |
| E-mail not seen before | A new account is created with `EmailVerified = true` (Google vouches for the address) |
| `AllowRegistration = false` | New Google accounts are rejected; existing ones still sign in |
| Google user opens change-password | Section is hidden — there is no local password |

A Google sign-in that lands on an **unverified** local account (same e-mail, verification pending) automatically marks the e-mail verified.

---

## E-mail setup (SMTP)

E-mail powers two flows: **verification links** (24 h) and **password-reset links** (30 min).

1. Fill `Smtp:*` in `appsettings.json` (or `Smtp__Host`, `Smtp__User`, … env vars).
2. Restart. Test with the **Forgot password?** link on the login card.

**Development mode (`Smtp:Host` empty):** nothing is sent; the server logs the verification/reset link at `Warning` level so you can open it from the console — ideal for local work.

**Failure behavior:** a failed reset e-mail returns `503 err.emailSendFailed`; verification e-mails fail silently (the *Resend* button on the verification overlay retries).

---

## How authentication works

### Registration & e-mail verification

```
POST /api/register { username, password, email? }
        │
        ├─ no e-mail ──────────────► account active immediately
        └─ e-mail given
                ├─ account created: EmailVerified = false
                ├─ verification link e-mailed  (/verify-email?token=…)
                └─ every budget endpoint answers 403 err.emailNotVerified
                        until the link is clicked
```

- The verification overlay (Resend / Sign out) appears automatically when any API call returns `403` with `code = err.emailNotVerified`.
- `GET /verify-email?token=…` redirects to `/?emailVerified=1` (success) or `/?verifyError=1` (bad/expired/already-used — rate-limited).
- The overlay and resend are exempt from the wall: `/api/me`, `/api/logout`, `/api/logout-all`, `/api/verify/resend`.

### Password reset

```
Login card → «Forgot password?» → POST /api/forgot-password { email }
        → 30-minute token e-mailed (link: /?resetToken=…)
        → user picks a new password
        → password replaced, EmailVerified = true,
          all sessions killed, Google link removed if any
```

Unknown e-mails and malformed addresses return the **same generic response** (no user enumeration). A second request invalidates the first token.

### Sessions

- Cookie `masrofy.auth`, **30-day sliding** expiry, `HttpOnly` + `SameSite=Lax`.
- Every authenticated request runs through middleware (`Program.cs`) that:
  1. loads the user and compares the `stamp` claim with the user's `AuthStamp` in the DB → mismatch = **401 `err.reauth`** (this is what makes *Sign out everywhere* instant); and
  2. applies the **verification wall** (403 for unverified e-mail accounts).
- Changing your password or pressing *Sign out everywhere* rotates the stamp; your own session is re-issued so only other devices die.

### Two-factor authentication (TOTP)

1. **Settings → Security → Enable 2FA** → `POST /api/2fa/setup` returns a secret + `otpauth://` URI; the QR PNG is served by `GET /api/2fa/qr`.
2. Scan with any authenticator app, type a code → `POST /api/2fa/enable` (verified with ±1 time-step window).
3. Next login: `POST /api/login` responds `{"twoFactor": true}` and sets a short-lived **`masrofy.2fa` cookie (10 min)** — no budget claims yet. The login card switches to a code step → `POST /api/2fa/verify { code }` completes the sign-in.
4. Disable also requires a current code. Google accounts skip local 2FA (Google already enforces its own second factor).

Implementation: hand-rolled RFC 6238 (`Masrofy/Services/Totp.cs`) — SHA-1, 6 digits, 30-second step, fixed-time comparison; secrets are stored per user, the QR is built server-side so the secret never transits the browser beyond enrollment.

---

## Security model

| Concern | Mitigation |
|---|---|
| Session theft / fixation | `HttpOnly`, `SameSite=Lax` cookies; server-side stamp validation on **every** request |
| CSRF | Origin/Referer check on all non-GET requests, same-origin only |
| Credential stuffing | Fixed-window rate limit (`auth` policy, default 8/min/IP) on register/login/2FA/forgot/reset/Google/verify |
| User enumeration | Identical responses for unknown vs. known e-mails on forgot-password |
| Token storage | 32-byte random tokens, **SHA-256 hashed at rest**, purpose-scoped (`verify` / `reset`), single-use, short expiry |
| Password hashing | ASP.NET Core `PasswordHasher<TUser>` (PBKDF2) |
| E-mail wall | Per-request DB check → `403` + ProblemDetails `code: err.emailNotVerified` |
| XSS / clickjacking / MIME sniffing | `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy` on every response |
| Error handling | RFC 7807 ProblemDetails; titles localized via `Messages.Resolve(key, lang)` |
| Secrets | Empty defaults in repo; override via environment in production |
| Logs | Verification/reset links logged only in dev (no SMTP); Serilog console sink |

---

## Localization

- **Client:** every translatable node carries `data-i18n="key"` (or `data-i18n-ph` for placeholders); runtime strings go through `t('key')`. Dictionaries: `Masrofy/wwwroot/locales/ar.json` and `en.json` — **both must stay key-identical (231 keys)**.
- **Language state:** `masrofy.lang` cookie (read server-side) + `localStorage` (read client-side); RTL ↔ LTR flips the `dir` attribute.
- **Server:** `Messages.Resolve(key, lang)` returns localized API error titles (`err.*` keys).

**Adding a language** (e.g. `fr`):

1. Copy `ar.json` → `fr.json`, translate the values (keep keys untouched).
2. Register the language in the locale loader (`app.js`) and in `Messages.cs`’s language list.
3. Add a switcher entry next to the existing AR/EN toggle in `index.html`.
4. Run the tests — the locale-parity test will fail until every key exists in every language.

---

## API reference

Base URL = site root. All responses are JSON unless noted. Errors use ProblemDetails with a machine-readable `Extensions["code"]` (e.g. `err.emailNotVerified`, `err.reauth`).

### Public — rate-limited (`auth` policy)

| Method | Path | Body / query | Notes |
|---|---|---|---|
| `POST` | `/api/register` | `{username, password, email?}` | 200 + session cookie |
| `POST` | `/api/login` | `{username, password}` | 200, or `{twoFactor:true}` + `masrofy.2fa` cookie |
| `POST` | `/api/2fa/verify` | `{code}` | Completes the login started above |
| `POST` | `/api/forgot-password` | `{email}` | Always generic 200 |
| `POST` | `/api/reset-password` | `{token, password}` | Kills all sessions |
| `GET` | `/verify-email?token=…` | — | `302 → /?emailVerified=1 \| /?verifyError=1` |

### Public — Google OAuth

| Method | Path | Notes |
|---|---|---|
| `GET` | `/auth/google/status` | `{enabled: bool}` |
| `GET` | `/auth/google/login?returnUrl=/` | Redirects to Google |
| `GET` | `/auth/google/callback` | Middleware callback path |
| `GET` | `/auth/google/signed-in` | `{signedIn: bool, username?}` |

### Authenticated (`/api`, session cookie required)

| Method | Path | Notes |
|---|---|---|
| `GET` | `/api/me` | `{username, email, emailVerified, external, twoFactor}` — wall-exempt |
| `GET` | `/api/data?month=yyyy-MM` | Full month snapshot (income, expenses, budgets, …) |
| `GET` | `/api/history?months=12` | Aggregated series for the chart |
| `PUT` | `/api/settings` | `{income, savePct, currency}` |
| `PUT` | `/api/budgets` | Replace category budgets `[{category, limit}]` |
| `POST` | `/api/expenses` · `PUT/DELETE /api/expenses/{id}` | Expense CRUD |
| `POST` | `/api/fixed` · `DELETE /api/fixed/{id}` | Recurring commitments |
| `POST` | `/api/fixed/{id}/pay?month=&paid=` | Mark commitment paid/unpaid |
| `POST` | `/api/income` · `DELETE /api/income/{id}` | Extra income entries |
| `POST` | `/api/password` | `{oldPassword, newPassword}` — rotates stamp, re-signs current session |
| `POST` | `/api/logout` | Sign out current session |
| `POST` | `/api/logout-all` | Rotate stamp → every session (incl. this one) dies |
| `POST` | `/api/verify/resend` | Re-send verification e-mail (wall-exempt) |
| `POST` | `/api/2fa/setup` | `{secret, otpAuthUri}` |
| `GET` | `/api/2fa/qr` | `image/png` QR of the enrollment URI |
| `POST` | `/api/2fa/enable` · `/api/2fa/disable` | `{code}` |
| `GET`/`POST` | `/api/family` · `/api/family/join` · `/api/family/leave` | Family sharing |

### Misc

| Method | Path | Notes |
|---|---|---|
| `GET` | `/health` | `{status:"ok"}` — unauthenticated liveness probe |

---

## Database & migrations

- SQL Server database configured via `ConnectionStrings:Default` (use a persistent/managed database in production).
- **Tables:** `Users` (incl. `EmailVerified`, `AuthStamp`, `TwoFactorSecret/Enabled`), `EmailTokens` (hashed verify/reset tokens), `Families`, `Settings`, `Expenses`, `FixedItems`, `FixedPayments`, `CategoryBudgets`, `IncomeEntries`, `CustomCategories`.
- **Migrations:** EF Core migrations in `Masrofy/Migrations/` are **applied automatically at startup**. The SQL Server baseline (`InitialCreate`) matches the existing production schema; an already-provisioned database is baselined by recording that migration in `__EFMigrationsHistory`. A legacy database that contains data but no migration history makes startup fail with a clear Arabic message instead of silently corrupting data — back up and recreate in that case.
- Create/modify schema with `dotnet ef` (tool manifest in `dotnet-tools.json`):

```bash
dotnet ef migrations add MyChange --project Masrofy
```

---

## Project structure

```
Daily-Expense-Management/
├─ Masrofy.sln
├─ Dockerfile
├─ .github/workflows/ci.yml      # restore → Release build → test
├─ Masrofy/                      # web app
│  ├─ Program.cs                 # DI, cookies, Google, rate limiter,
│  │                             # per-request stamp + e-mail-wall middleware
│  ├─ Endpoints/ApiEndpoints.cs  # all routes
│  ├─ Services/
│  │  ├─ AccountService.cs       # register/login/reset/verify/2FA/stamps
│  │  ├─ BudgetService.cs        # month data, expenses, budgets, history
│  │  ├─ EmailService.cs         # SMTP (no-op + link logging without Host)
│  │  └─ Totp.cs                 # RFC 6238 TOTP + Base32
│  ├─ Models/                    # Entities, Dtos, Messages (i18n keys)
│  ├─ Data/                      # AppDbContext
│  ├─ Migrations/
│  └─ wwwroot/                   # SPA: index.html, app.js, styles.css,
│                                # sw.js, locales/{ar,en}.json, manifest
├─ Masrofy.Tests/                # 80 xUnit tests (unit + integration)
└─ README.md · README.ar.md
```

---

## Testing

```bash
dotnet test Masrofy.sln
```

**93 tests, green on every push (CI runs the Release suite).** Coverage includes:

- **Unit — `AccountService`:** register with/without e-mail, duplicate usernames, password hashing, login, Google linking rules, verification round-trip (expiry, single-use, invalid tokens), forgot/reset flows, stamp rotation, full 2FA enable → challenge → disable lifecycle.
- **Unit — `Totp`:** RFC 6238 Appendix B known vectors (6-digit truncation), ±1-step window drift, wrong-code/bad-secret rejection, Base32 secret generation, `otpauth://` URI parameters.
- **Unit — `BudgetService`:** month aggregation, budgets, history, income/savings math.
- **Unit — `LocaleTests`:** `ar.json` ↔ `en.json` identical key sets (231 keys), and every `data-i18n` / `t()` key referenced by `index.html`/`app.js` exists in both dictionaries.
- **Integration — `WebApplicationFactory`:** full auth pipeline — login → `/api/data`, the 403 verification wall (and its exemptions), `401 err.reauth` after *logout-all*, password change keeping the current session alive, 2FA challenge end-to-end (including the QR PNG), `429` after the configured auth rate-limit permits, Google status/login endpoints, ProblemDetails `code` propagation.
- Isolated databases per test class (in-memory SQLite or temp files, deleted on dispose) — tests never touch the dev database.

---

## Deployment

**Binary**

```bash
dotnet publish Masrofy/Masrofy.csproj -c Release -o publish
ASPNETCORE_URLS=http://+:8080 dotnet publish/Masrofy.dll
```

**Docker** — see [Quick start](#run-with-docker); persist `/app/data`.

**Reverse proxy checklist**

1. Terminate TLS, set `EnableHttpsRedirect = true`.
2. Forward `X-Forwarded-Proto` / `X-Forwarded-For` (rate limiting is per-IP).
3. Point `Smtp:From` and the Google redirect URI at the public domain.
4. Configure `ConnectionStrings:Default` for your SQL Server instance and ensure regular database backups.

**Environment variables** (12-factor style): `ConnectionStrings__Default`, `AllowRegistration`, `AuthRateLimitPerMinute`, `Authentication__Google__ClientId`, `Authentication__Google__ClientSecret`, `Smtp__Host`, `Smtp__User`, `Smtp__Password`, `Smtp__From`, `EnableHttpsRedirect`.

---

## PWA

- `manifest.webmanifest` + `icon.svg` → installable on Android/desktop.
- `sw.js` caches the static shell (`masrofy-v4`); API calls and any URL with a query string (reset/verify links!) are **never** cached; bump the cache version on release.
