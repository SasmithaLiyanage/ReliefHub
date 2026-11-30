# Password reset & email configuration

ReliefHub sends one email today: **"Reset Your ReliefHub Password"**. It is sent by the
ASP.NET API (`backend/ReliefHub.Api`) when someone uses **Forgot password** on the web app.

> Credentials are never stored in the repository. `appsettings.json` ships with empty
> values; supply real ones through environment variables or a secret store.

## 1. SMTP settings

Environment variables take precedence over the `Email` section in `appsettings.json`.

| Environment variable | `appsettings.json` key | Required | Example |
|---|---|---|---|
| `SMTP_HOST` | `Email:Host` | yes | `smtp.sendgrid.net` |
| `SMTP_PORT` | `Email:Port` | no (default `587`) | `587` |
| `SMTP_USERNAME` | `Email:Username` | if your server needs auth | `apikey` |
| `SMTP_PASSWORD` | `Email:Password` | if your server needs auth | *(secret)* |
| `EMAIL_FROM` | `Email:From` | yes | `no-reply@reliefhub.lk` |
| `EMAIL_FROM_NAME` | `Email:FromName` | no (default `ReliefHub`) | `ReliefHub` |
| `SMTP_ENABLE_SSL` | `Email:EnableSsl` | no (default `true`, STARTTLS on 587) | `true` |

The link inside the email points at the web app:

| Environment variable | `appsettings.json` key | Default |
|---|---|---|
| `FRONTEND_BASE_URL` | `PasswordReset:FrontendBaseUrl` | `http://localhost:3000` |

Set it to the public URL of the Next.js app in each environment
(for example `https://relief-hub-two.vercel.app`). The link is
`{FRONTEND_BASE_URL}/reset-password?token=…&email=…`.

### Examples

PowerShell (local run):

```powershell
$env:SMTP_HOST="smtp.example.com"; $env:SMTP_PORT="587"
$env:SMTP_USERNAME="user"; $env:SMTP_PASSWORD="<secret>"
$env:EMAIL_FROM="no-reply@example.com"; $env:FRONTEND_BASE_URL="http://localhost:3000"
dotnet run --project backend/ReliefHub.Api
```

.NET user secrets (keeps secrets out of the repo during development):

```bash
cd backend/ReliefHub.Api
dotnet user-secrets init
dotnet user-secrets set "Email:Host" "smtp.example.com"
dotnet user-secrets set "Email:Username" "user"
dotnet user-secrets set "Email:Password" "<secret>"
dotnet user-secrets set "Email:From" "no-reply@example.com"
```

### Local development without an SMTP server

Set `Email:PickupDirectory` (and leave `SMTP_HOST` empty). Each email is written as an
`.eml` file into that folder instead of being sent, so you can open it in any mail client.
**Development only**: those files contain live reset links.

If neither SMTP nor a pickup folder is configured, the API logs the warning
`Email delivery is not configured …` and the email is skipped. The forgot-password
screen still shows the same generic message, so nothing is revealed to the user.

## 2. Password reset behaviour

| Setting (`PasswordReset:*`) | Default | Meaning |
|---|---|---|
| `TokenLifetimeMinutes` | `30` | How long a reset link works |
| `RequestCooldownSeconds` | `60` | Minimum gap between reset emails for one account |
| `MaxRequestsPerHour` | `5` | Reset emails per account per rolling hour |

Plus a per-IP rate limit on `POST /api/auth/forgot-password` (5 requests / 15 minutes),
configured in `Program.cs` (`"password-reset"` policy).

Security properties:

- Tokens are 32 bytes from a cryptographically secure RNG (base64url). Only their
  SHA-256 hash is stored, in the existing `PasswordResetTokens` table. **No migration is needed.**
- Tokens expire, are single-use (consumed atomically) and requesting a new link invalidates older ones.
- The forgot-password response is identical whether or not the email has an account.
- New passwords follow the registration rules and are hashed with the existing BCrypt `IPasswordHasher`.
- A successful reset clears any login lockout and revokes all refresh tokens (signs out every device).
- Raw tokens, links and passwords are never written to logs or audit entries. Emails are queued
  in memory and sent by a background worker, so response time doesn't reveal whether an account exists.
  Anything still queued when the API stops is not sent; the user can simply request another link.

## 3. Endpoints

| Method & path | Body | Response |
|---|---|---|
| `POST /api/auth/forgot-password` | `{ "email" }` | `200 { "message" }` (always generic) |
| `POST /api/auth/reset-password/validate` | `{ "email", "token" }` | `200 { "valid": true/false }` |
| `POST /api/auth/reset-password` | `{ "email", "token", "newPassword" }` | `200 { "message" }` or `400` ProblemDetails |

## 4. Verifying delivery

Email delivery has **not** been tested against a real SMTP server as part of this change.
After configuring SMTP, request a reset for a real account from `/forgot-password` and
check the inbox (and spam folder). Delivery failures are logged by `EmailDispatchWorker`
with the SMTP status code only.
