# CodeRacer

CodeRacer is a programming-focused typing and practice platform where users improve their familiarity with programming syntax by completing code-based typing challenges.

Unlike traditional typing games that use normal words or sentences, CodeRacer uses real programming code. Challenges can be categorized by programming language, difficulty, and programming concept. Users can also import their own source code files and practice using snippets extracted from their own code.

- **Live application:** https://coderacer-wzah.onrender.com/ *(hosted on Render's free plan — the first visit after 15 minutes of inactivity may take up to a minute to wake up)*
- **Demo video (YouTube):** https://youtu.be/EKYRa4cLET8

## Team Members

1. Jonas Kirkilovskis (Team Leader, Backend) - *OhViRuS*
2. Haroldas Vaitkus (Backend) - *Bobas44*
3. Benas Lazdauskas (Backend) - *Benukage*
4. Lukas Gudonis (Frontend) - *lycoris-mori*
5. Kristupas Jurkus (Frontend, QA) - *JurkusKristupas*

## Problem

Traditional typing applications mainly focus on ordinary text and do not help programmers practice typing programming-specific syntax such as brackets, operators, method calls, indentation, and common programming structures.

Programmers, especially beginners, may also want a more engaging way to become familiar with common programming patterns and syntax. Existing typing exercises also generally provide predefined content rather than allowing programmers to practice directly with code from their own projects.

## Solution

CodeRacer provides programming-specific typing challenges using both predefined challenges and user-provided source code.

Users can:

* Choose a programming language (e.g., C#, C++, Python, JavaScript).
* Complete code typing challenges.
* Import supported source code files.
* Generate typing challenges from snippets extracted from imported code.
* Measure typing speed and accuracy.
* Track their results.
* Practice different programming concepts.
* Compare results with other users.
* Participate in competitive races.

This allows users to practice not only generic programming examples but also syntax and code structures that appear in their own projects.


## Contributing

Branch naming, code formatting and pull request process: see [CONTRIBUTING.md](CONTRIBUTING.md). Every new pull request also gets [`docs/pull_request_template.md`](docs/pull_request_template.md) pre-filled.

## Development Roadmap

The planned development of CodeRacer, including the Alpha, Beta, and Final versions, is described in [ROADMAP.md](ROADMAP.md).

## Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- A current [Node.js LTS](https://nodejs.org/) release with npm
- [Visual Studio 2026](https://visualstudio.microsoft.com/downloads/) with the ASP.NET and web development workload, [Visual Studio Code](https://code.visualstudio.com/) with C# Dev Kit, or JetBrains Rider
- A trusted ASP.NET Core development certificate: `dotnet dev-certs https --trust`
- [PostgreSQL](https://www.postgresql.org/download/) running locally (or reachable from your machine); all application data is stored there

## Database Setup

CodeRacer stores all its data (users, code snippets, race results) in PostgreSQL through Entity Framework Core.

1. Install PostgreSQL and make sure it is running.
2. Give the server a connection string named `CodeRacer`, once per computer. The repository contains no connection string, so the password stays on your machine (`dotnet user-secrets` stores it in your user profile, outside the project):

   ```pwsh
   dotnet user-secrets set "ConnectionStrings:CodeRacer" "Host=localhost;Port=5432;Database=coderacer;Username=postgres;Password=<your password>" --project CodeRacer.Server
   ```

   An environment variable works too: `$env:ConnectionStrings__CodeRacer = "..."` in the terminal you start the server from. Without either, the server stops at startup with a message that says what to run.

3. Start the server (see below). On startup it creates or updates the database by applying all pending EF Core migrations and then adds any starter snippets from `Data/snippets.json` that are missing. There is no separate `dotnet ef database update` step.

If PostgreSQL is not running or the connection string is wrong, the server stops at startup with a connection error.

After changing an entity or the model, add a migration from `CodeRacer.Server` and commit the generated files in `Migrations/`:

```pwsh
dotnet ef migrations add <MigrationName>
```

## Build and Run

From the repository root:

```pwsh
cd CodeRacer.Server
dotnet restore
dotnet build
dotnet run
```

On the first Debug build, MSBuild installs the frontend dependencies. Running the backend starts the React development server through the ASP.NET Core SPA proxy. Open the HTTPS address printed by `dotnet run` (the default project profile uses `https://localhost:7161`).

Useful frontend commands can also be run directly:

```pwsh
cd coderacer.client
npm ci
npm run lint
npm test
npm run build
```

## Configuration, Health Checks, Metrics & Testing

- **JWT secret:** `Jwt:SecretKey` (minimum 32 characters) is validated on startup via `JwtOptions`. No key is stored in the repository: in Development and the tests the app creates a random key at startup, so logins end when the server restarts. Every other environment must provide its own key with the `Jwt__SecretKey` environment variable, or the app does not start.
- **Password reset email:** "Forgot password?" emails a single-use link that expires after 30 minutes (`PasswordReset:TokenLifetimeMinutes`). Only a hash of the token is stored. Set `PasswordReset:PublicBaseUrl` to the address of the web app, because the link points to it; it has no default, so outside Development and tests the app does not start without it. To really send mail, either set a [Brevo](https://www.brevo.com) API key (`Email:ApiKey`), which sends over HTTPS and so also works where mail ports are blocked, such as on Render's free plan, or configure an SMTP server (`Email:Host`, `Email:Port`, `Email:UseTls`). Both need `Email:FromAddress`, a sender address the service has verified; `Email:TimeoutSeconds` defaults to 20, and the API key wins when both are set. Keep keys and passwords out of committed files: use `dotnet user-secrets` or the `Email__ApiKey`, `Email__UserName` and `Email__Password` environment variables. Without either nothing is sent: in Development the email, including the reset link, is written to the server log so the flow can be tried without a mail service; in other environments only a warning is logged, and the login form does not offer "Forgot password?" at all (`GET /api/users/forgot-password/available`). An email that cannot be sent gives its link back, so failed emails do not use up the limit. Reset requests are limited per IP (`RateLimiting:PasswordReset`) and per account (at most 3 active links at a time).
- **Health checks:**
  - `GET /health/live` — liveness probe (confirms the process is running).
  - `GET /health/ready` — readiness probe (verifies PostgreSQL connectivity, no pending EF Core migrations, and core tables).
- **Live metrics:** `GET /metrics` exposes Prometheus metrics (ASP.NET Core, SignalR, EF Core, runtime, and custom CodeRacer lobby/race/result counters). It asks for no login, so it is only on when `Metrics:Enabled` is `true`, as in Development. For a local Prometheus + Grafana dashboard with live alerts, see [docs/monitoring.md](docs/monitoring.md) (`docker compose -f docker-compose.monitoring.yml up --build -d`).
- **Error responses:** `app.UseExceptionHandler()` turns unhandled exceptions into RFC 7807 `ProblemDetails` JSON in every environment, including Development (replacing ASP.NET Core's developer exception page so stack traces are never sent to clients; full exceptions are still written to the server log).
- **Deployment:** [docs/deployment.md](docs/deployment.md) explains how to host the app on Render with a Neon database.
- **Tests and coverage:** Run `.\scripts\coverage.ps1` from the repository root to run the backend unit and PostgreSQL integration tests and the front-end tests with one combined coverage gate (see [coverage.md](coverage.md)). The lower of the combined line and branch coverage must be at least 80%, both in the script and in CI. Back-end line coverage must additionally stay at or above 80% at all times.

## Lobby Chat

Players in a multiplayer lobby can write to each other through the SignalR hub at `/hubs/race`.

- **Send:** call `SendChatMessage(text)`. A message can have up to 200 characters, and each connection can send 5 messages in 5 seconds. A rejected message fails with a readable reason.
- **Receive:** listen for `ChatMessageReceived`. It carries `id`, `lobbyId`, `connectionId`, `userName`, `text`, `censoredText` and `sentAt`. Only players in the lobby receive it, the sender included.
- **Censored words:** `Chat:CensoredWords` in `appsettings.json` lists the words hidden in `censoredText`. End an entry with `*` to include longer words that start with it, and start it with `~` to also find it with spaces inside (`~heck*` finds `h ecking`). Common disguises such as `sh1p` for `ship` are found without an entry of their own.

Messages are not stored, so players who join later do not see earlier ones.

## Technologies

Planned technology stack:

### Backend

* C#
* ASP.NET Core
* Entity Framework Core
* REST API
* SignalR for real-time multiplayer functionality

### Frontend

* React + JavaScript
* HTML
* CSS

### Database

* PostgreSQL, accessed through Entity Framework Core (migrations are applied automatically at startup)

### Development

* Git
* GitHub
* Pull Requests
* GitHub Actions

## Development Workflow

All changes to the project will be made through separate branches and reviewed using GitHub Pull Requests.

The `main` branch is protected by repository rules, requiring changes to be made and reviewed through Pull Requests before they can be merged.

Example workflow:

```text
main
 |
 └── feature/code-file-import
          |
          └── Pull Request
                  |
                  └── Review
                          |
                          └── Merge into main
```

## Current Status

Alpha and Beta milestones are complete, and the Final milestone is in active completion: user accounts, PostgreSQL persistence with automatic EF Core migrations, source file import, global leaderboards, SignalR real-time multiplayer rooms, advanced statistics and skill profiles, health checks, Prometheus metrics, and CI-gated pull requests (with a combined back-end and front-end coverage gate, targeting 80%) are implemented. See [ROADMAP.md](ROADMAP.md) for remaining Final items.
