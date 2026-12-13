# Runs the back-end and front-end tests with coverage and checks one combined total.
#
# Combined coverage = (covered lines of back end + front end) / (all lines of both), and the same for
# branches. The lower of the line and branch percentages must reach the minimum (80% by default).
# Override it with -MinimumCoveragePercent or the COVERAGE_MINIMUM_PERCENT environment variable.
#
# Besides the combined minimum, the back end must keep its own line coverage at or above
# -MinimumBackendLinePercent (80% by default, BACKEND_MINIMUM_LINE_PERCENT overrides it). This floor
# stays fixed while the combined minimum is raised step by step, so back-end coverage cannot drop
# while front-end tests are still being added.
#
# Needs Docker (PostgreSQL Testcontainer) and the front-end packages (`npm ci` in coderacer.client).
param(
	[double]$MinimumCoveragePercent = $(if ($env:COVERAGE_MINIMUM_PERCENT) { [double]$env:COVERAGE_MINIMUM_PERCENT } else { 80 }),
	[double]$MinimumBackendLinePercent = $(if ($env:BACKEND_MINIMUM_LINE_PERCENT) { [double]$env:BACKEND_MINIMUM_LINE_PERCENT } else { 80 })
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
# A missing, non-numeric or impossible value stops the script, so broken coverage data can never
# turn into a percentage that looks fine.
function Get-CoverageTotals([string]$path, [string]$name) {
	# Loaded with the .NET XML classes instead of PowerShell's `$xml.coverage` shortcut, which is
	# not reliable for this. The DTD that Cobertura files point to is ignored, never downloaded.
	$settings = New-Object System.Xml.XmlReaderSettings
	$settings.DtdProcessing = [System.Xml.DtdProcessing]::Ignore
	$settings.XmlResolver = $null

	$document = New-Object System.Xml.XmlDocument
	try {
		$reader = [System.Xml.XmlReader]::Create($path, $settings)
		try {
			$document.Load($reader)
		}
		finally {
			$reader.Dispose()
		}
	}
	catch {
		throw "The $name coverage file '$path' could not be read as XML: $($_.Exception.Message)"
	}

	$coverage = $document.DocumentElement
	if ($null -eq $coverage -or $coverage.LocalName -ne 'coverage') {
		throw "The $name coverage file '$path' does not start with a <coverage> element."
	}

	$totals = @{}
	foreach ($attribute in 'lines-covered', 'lines-valid', 'branches-covered', 'branches-valid') {
		$text = $coverage.GetAttribute($attribute)
		$number = [double]0
		$parsed = [double]::TryParse(
			$text,
			[System.Globalization.NumberStyles]::Float,
			[System.Globalization.CultureInfo]::InvariantCulture,
			[ref]$number)

		if ([string]::IsNullOrWhiteSpace($text) -or -not $parsed -or [double]::IsNaN($number) -or [double]::IsInfinity($number) -or $number -lt 0) {
			throw "The $name coverage file '$path' has a missing or invalid '$attribute' attribute (found '$text')."
		}

		$totals[$attribute] = $number
	}

	if ($totals['lines-valid'] -le 0) {
		throw "The $name coverage file '$path' reports no lines of code, so there is nothing to measure."
	}
	if ($totals['branches-valid'] -le 0) {
		throw "The $name coverage file '$path' reports no branches, so branch coverage cannot be measured."
	}
	if ($totals['lines-covered'] -gt $totals['lines-valid']) {
		throw "The $name coverage file '$path' reports more covered lines than lines in total."
	}
	if ($totals['branches-covered'] -gt $totals['branches-valid']) {
		throw "The $name coverage file '$path' reports more covered branches than branches in total."
	}

	return [pscustomobject]@{
		LinesCovered    = $totals['lines-covered']
		LinesValid      = $totals['lines-valid']
		BranchesCovered = $totals['branches-covered']
		BranchesValid   = $totals['branches-valid']
	}
}

# The totals are checked in Get-CoverageTotals, so $valid is always above zero here.
function Get-Percent([double]$covered, [double]$valid) {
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
	# Exactly one file each: using only the first of several would measure part of the code.
	if ($backendFiles.Count -ne 1) { throw "Expected one back-end coverage file but found $($backendFiles.Count)." }
	if ($frontendFiles.Count -ne 1) { throw "Expected one front-end coverage file but found $($frontendFiles.Count)." }

	$backend = Get-CoverageTotals $backendFiles[0] 'back-end'
	$frontend = Get-CoverageTotals $frontendFiles[0] 'front-end'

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
	$combinedPassed = $checked -ge $MinimumCoveragePercent
	$backendLine = $rows[0].Line
	$backendPassed = $backendLine -ge $MinimumBackendLinePercent
	$passed = $combinedPassed -and $backendPassed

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
		$summary += ('Checked value (the lower of the combined line and branch): **{0:N2}%**, minimum {1}%: **{2}**' -f $checked, $MinimumCoveragePercent, $(if ($combinedPassed) { 'passed' } else { 'failed' }))
		$summary += ''
		$summary += ('Back-end line coverage: **{0:N2}%**, minimum {1}%: **{2}**' -f $backendLine, $MinimumBackendLinePercent, $(if ($backendPassed) { 'passed' } else { 'failed' }))
		$summary | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Append -Encoding utf8
	}

	# The report is created before the check, so a failing run still has a report to open.
	dotnet tool run reportgenerator `
		"-reports:$(($backendFiles + $frontendFiles) -join ';')" `
		"-targetdir:$coverageReport" `
		'-reporttypes:Html;Cobertura'
	if ($LASTEXITCODE -ne 0) { throw "ReportGenerator failed." }

	Write-Host "Coverage report: $(Join-Path $coverageReport 'index.html')"

	$failures = @()
	if (-not $combinedPassed) {
		$failures += ("Combined coverage {0:N2}% (the lower of line {1:N2}% and branch {2:N2}%) is below the required {3}% minimum." -f $checked, $combined.Line, $combined.Branch, $MinimumCoveragePercent)
	}
	if (-not $backendPassed) {
		$failures += ("Back-end line coverage {0:N2}% is below the required {1}% floor." -f $backendLine, $MinimumBackendLinePercent)
	}
	if ($failures) {
		throw ($failures -join ' ')
	}
}
finally {
	$env:CODE_RACER_REQUIRE_POSTGRES = $previousRequirePostgres
	Pop-Location
}
