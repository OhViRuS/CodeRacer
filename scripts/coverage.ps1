# Runs the back-end and front-end tests with coverage and checks one combined total.
#
# Combined coverage = (covered lines of back end + front end) / (all lines of both), and the same for
# branches. The lower of the line and branch percentages must reach the minimum (80% by default).
# Override it with -MinimumCoveragePercent or the COVERAGE_MINIMUM_PERCENT environment variable.
#
# Needs Docker (PostgreSQL Testcontainer) and the front-end packages (`npm ci` in coderacer.client).
param(
	[double]$MinimumCoveragePercent = $(if ($env:COVERAGE_MINIMUM_PERCENT) { [double]$env:COVERAGE_MINIMUM_PERCENT } else { 80 })
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$client = Join-Path $root 'coderacer.client'
$testResults = Join-Path $root 'TestResults'
$coverageReport = Join-Path $root 'coverage-report'
$clientCoverage = Join-Path $client 'coverage'

Remove-Item $testResults -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $coverageReport -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $clientCoverage -Recurse -Force -ErrorAction SilentlyContinue

# Reads the totals from the attributes on the root <coverage> element of a Cobertura file.
function Get-CoverageTotals([string]$path) {
	[xml]$xml = Get-Content $path
	$coverage = $xml.coverage
	return [pscustomobject]@{
		LinesCovered    = [double]$coverage.'lines-covered'
		LinesValid      = [double]$coverage.'lines-valid'
		BranchesCovered = [double]$coverage.'branches-covered'
		BranchesValid   = [double]$coverage.'branches-valid'
	}
}

function Get-Percent([double]$covered, [double]$valid) {
	if ($valid -le 0) { return 100.0 }
	return 100.0 * $covered / $valid
}

Push-Location $root
$previousRequirePostgres = $env:CODE_RACER_REQUIRE_POSTGRES
try {
	$env:CODE_RACER_REQUIRE_POSTGRES = 'true'
	dotnet tool restore
	if ($LASTEXITCODE -ne 0) { throw "dotnet tool restore failed." }

	dotnet test CodeRacer.Server.Tests/CodeRacer.Server.Tests.csproj `
		--settings coverage.runsettings `
		--collect:"XPlat Code Coverage" `
		--results-directory TestResults
	if ($LASTEXITCODE -ne 0) { throw "Back-end tests failed." }

	Push-Location $client
	try {
		npm run test:coverage
		if ($LASTEXITCODE -ne 0) { throw "Front-end tests failed." }
	}
	finally {
		Pop-Location
	}

	$backendFiles = @(Get-ChildItem TestResults -Recurse -Filter coverage.cobertura.xml |
		ForEach-Object { $_.FullName })
	$frontendFiles = @(Get-ChildItem $clientCoverage -Recurse -Filter cobertura-coverage.xml -ErrorAction SilentlyContinue |
		ForEach-Object { $_.FullName })

	if (-not $backendFiles) { throw "No back-end coverage file was generated." }
	if (-not $frontendFiles) { throw "No front-end coverage file was generated in $clientCoverage." }

	$backend = Get-CoverageTotals $backendFiles[0]
	$frontend = Get-CoverageTotals $frontendFiles[0]

	$rows = @(
		[pscustomobject]@{
			Name   = 'Back end'
			Line   = Get-Percent $backend.LinesCovered $backend.LinesValid
			Branch = Get-Percent $backend.BranchesCovered $backend.BranchesValid
		},
		[pscustomobject]@{
			Name   = 'Front end'
			Line   = Get-Percent $frontend.LinesCovered $frontend.LinesValid
			Branch = Get-Percent $frontend.BranchesCovered $frontend.BranchesValid
		},
		[pscustomobject]@{
			Name   = 'Combined'
			Line   = Get-Percent ($backend.LinesCovered + $frontend.LinesCovered) ($backend.LinesValid + $frontend.LinesValid)
			Branch = Get-Percent ($backend.BranchesCovered + $frontend.BranchesCovered) ($backend.BranchesValid + $frontend.BranchesValid)
		}
	)

	foreach ($row in $rows) {
		Write-Host ("{0,-10} line {1,6:N2}%   branch {2,6:N2}%" -f $row.Name, $row.Line, $row.Branch)
	}

	$combined = $rows[2]
	$checked = [math]::Min($combined.Line, $combined.Branch)
	$passed = $checked -ge $MinimumCoveragePercent

	# Also show the numbers on the workflow run page, so they can be read without opening the log.
	if ($env:GITHUB_STEP_SUMMARY) {
		$summary = @(
			'### Test coverage',
			'',
			'| | Line | Branch |',
			'|---|---|---|'
		)
		foreach ($row in $rows) {
			$summary += ('| {0} | {1:N2}% | {2:N2}% |' -f $row.Name, $row.Line, $row.Branch)
		}
		$summary += ''
		$summary += ('Checked value (the lower of the combined line and branch): **{0:N2}%**, minimum {1}%: **{2}**' -f $checked, $MinimumCoveragePercent, $(if ($passed) { 'passed' } else { 'failed' }))
		$summary | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Append -Encoding utf8
	}

	# The report is created before the check, so a failing run still has a report to open.
	dotnet tool run reportgenerator `
		"-reports:$(($backendFiles + $frontendFiles) -join ';')" `
		"-targetdir:$coverageReport" `
		'-reporttypes:Html;Cobertura'
	if ($LASTEXITCODE -ne 0) { throw "ReportGenerator failed." }

	Write-Host "Coverage report: $(Join-Path $coverageReport 'index.html')"

	if (-not $passed) {
		throw ("Combined coverage {0:N2}% (the lower of line {1:N2}% and branch {2:N2}%) is below the required {3}% minimum." -f $checked, $combined.Line, $combined.Branch, $MinimumCoveragePercent)
	}
}
finally {
	$env:CODE_RACER_REQUIRE_POSTGRES = $previousRequirePostgres
	Pop-Location
}
