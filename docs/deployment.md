# Deployment: Render and Neon

[Render](https://render.com) runs the app and [Neon](https://neon.com) hosts the PostgreSQL database; both have a free plan. The `Dockerfile` builds the website and the server into one image, so there is a single address for everything.

## 1. Create the database

1. In Neon, create a project in the **Frankfurt** region.
2. Copy its connection string in the **.NET** format (`Host=...;Database=...;Username=...;Password=...;SSL Mode=Require`). Turn **connection pooling off** first, so that you get the direct address: it has no `-pooler` in the host name. The app applies migrations when it starts, and [those can fail through the pooled connection](https://neon.com/docs/guides/entity-migrations).

The app creates the tables and adds the starter snippets when it first starts.

## 2. Create the app

In Render, create a **Web Service** from this repository:

| Setting | Value |
| --- | --- |
| Language | Docker |
| Branch | `main` |
| Region | Frankfurt, the same as the database |
| Instance type | Free |
| Root directory, Docker command | leave empty |
| Health check path | `/health/live` |
| Auto-deploy | After CI checks pass |

Use `/health/live`, not `/health/ready`: the second one queries the database, so regular checks would never let Neon pause and would use up its free hours.

Add these environment variables. Keep the values in Render and never commit them.

| Key | Value |
| --- | --- |
| `ConnectionStrings__CodeRacer` | The connection string from Neon, without quotes around it |
| `Jwt__SecretKey` | A new random text of at least 32 characters. Never reuse a key that has been in the repository or a screenshot. |
| `PasswordReset__PublicBaseUrl` | The address of the app, for example `https://coderacer-wzah.onrender.com` |
| `ReverseProxy__Enabled` | `true` |
| `ReverseProxy__ClientIpHeader` | `CF-Connecting-IP` |

This makes a random key in PowerShell and copies it to the clipboard:

```pwsh
$bytes = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes); [Convert]::ToBase64String($bytes) | Set-Clipboard
```

The app does not start without the key and the public address; the log then says which one is missing.

### Password reset emails (optional)

Render's free plan blocks the mail ports, so emails go through [Brevo's web API](https://developers.brevo.com/docs/send-a-transactional-email) over HTTPS instead. Without it the app works, but the login form does not offer "Forgot password?".

1. Create a free account at [brevo.com](https://www.brevo.com).
2. Add and verify a **sender**: the address the emails come from. Without a domain of your own, use an address whose inbox you can open, because Brevo sends it a confirmation.
3. Create an **API key** in Brevo's settings (an API key, not an SMTP key). It is shown once; copy it straight into Render.
4. Add these environment variables in Render:

| Key | Value |
| --- | --- |
| `Email__ApiKey` | The Brevo API key |
| `Email__FromAddress` | The verified sender address |

Check it by asking for a reset link for your own account. Look in the spam folder too: without a domain of your own, emails land there more often. If nothing arrives, the Render log shows "Sending an email failed." with Brevo's status code (for example 401 for a wrong key).

### Why the proxy settings matter

Login, registration, search and password reset are limited per IP address. Behind Render every request comes from Render's proxy, so without these settings all players would share one limit. Render's sites are behind Cloudflare, which puts the visitor's address in `CF-Connecting-IP`. Turn `ReverseProxy__Enabled` on only behind such a proxy: otherwise visitors could send the header themselves and get around the limits.

## 3. Check the result

Do all of these after the first deploy, before sharing the address. The limit check is required: if Render does not send `CF-Connecting-IP`, the app still works, but all players share one limit.

1. Open the address, register an account and finish a race.
2. Open `/health/ready`: it must say `Healthy`.
3. **Check the limits (required):** search for players more than 30 times within a minute on one device until it is refused. A phone on mobile data must still be able to search. If it is refused too, the visitor's address is not being read: check the two `ReverseProxy__` settings.
4. Play a multiplayer race from two devices.

## Updates

Every merge to `main` is deployed after the CI checks pass, and new migrations are applied at startup.

## Limits of this setup

- **Sleeping:** Render's free plan stops the app after 15 minutes without traffic, and the next visit waits up to about a minute. Open the site before a presentation.
- **Multiplayer:** lobbies are kept in memory, so a deploy, restart or sleep ends the races that are running. For the same reason, run only one instance.
- **Password reset emails:** the free plan blocks SMTP, so they need Brevo (see above). Without it, "Forgot password?" is not shown.
- **Metrics:** `/metrics` is off. `Metrics__Enabled=true` turns it on, but then anyone can read it.

## Try the image locally

With Docker Desktop and a local PostgreSQL running, from the repository root:

```pwsh
docker build -t coderacer .
docker run --rm -p 10000:10000 -e "ConnectionStrings__CodeRacer=Host=host.docker.internal;Port=5432;Database=coderacer;Username=postgres;Password=<your password>" -e "Jwt__SecretKey=<at least 32 characters>" -e "PasswordReset__PublicBaseUrl=http://localhost:10000" coderacer
```

Then open http://localhost:10000.
