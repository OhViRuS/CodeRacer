# Code coverage

Run the back-end and front-end tests with coverage:

```powershell
cd coderacer.client
npm ci
cd ..
.\scripts\coverage.ps1
```

The script restores the pinned ReportGenerator tool, runs the back-end tests against the PostgreSQL Testcontainer, runs the front-end tests with Vitest coverage, and prints line and branch coverage for the back end, the front end and both together.

The check uses the **combined** numbers: covered lines of both parts divided by all lines of both, and the same for branches. The lower of the combined line and branch percentage must reach the minimum. The final target, and the script's default minimum, is **80%**. CI currently enforces a lower minimum of **35%** (`COVERAGE_MINIMUM_PERCENT` in `.github/workflows/tests-and-coverage.yml`) because the front end is still mostly untested; it is raised as tests are added, until it reaches 80%. Independently of that, the **back end alone must keep at least 80% line coverage** (`-MinimumBackendLinePercent`, or `BACKEND_MINIMUM_LINE_PERCENT`). This floor does not ramp, so back-end coverage cannot drop while front-end tests are being added. Generated code (migrations) is excluded from the back end, and only test files are excluded from the front end. To try another minimum locally, run `.\scripts\coverage.ps1 -MinimumCoveragePercent 60`; CI sets it the same way. The front-end tests run only in this script (so also in the `test-and-coverage` CI job), not a second time in `frontend-tests`. On GitHub the numbers also appear on the workflow run summary.

The script then creates one merged HTML report at:

```text
coverage-report/index.html
```

Docker must be running for this coverage script because it explicitly requires the real PostgreSQL Testcontainer. If Docker is unavailable during a normal local `dotnet test`, the integration factory can use an EF Core InMemory database and prints a warning. That fallback is only for local development; it must not be used to claim relational integration coverage.

Generated test results and reports are not source files and should not be committed.

For a normal local test run:

```powershell
dotnet test CodeRacer.Server.Tests/CodeRacer.Server.Tests.csproj
```

If Docker is not available, integration tests use a temporary EF Core InMemory database and print a warning. To make a normal test run fail instead of using the fallback, run:

```powershell
$env:CODE_RACER_REQUIRE_POSTGRES = 'true'
dotnet test CodeRacer.Server.Tests/CodeRacer.Server.Tests.csproj
```
