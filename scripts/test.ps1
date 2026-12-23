[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet("fast", "full")]
    [string] $Mode = "fast"
)

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
Push-Location $repo
try {
    Write-Host "==> Pure module tests"
    $testProjects = @(Get-ChildItem -Path (Join-Path $repo "Packages") -Filter "*.Tests.csproj" -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match "[\\/]Tests~[\\/]" } | Sort-Object FullName)
    foreach ($project in $testProjects) {
        if (-not (Select-String -Path $project.FullName -Pattern 'coverlet.collector' -Quiet)) {
            throw "Pure test project must reference coverlet.collector to enforce the 90% line coverage gate: $($project.FullName)"
        }
        $moduleName = (Split-Path (Split-Path $project.DirectoryName -Parent) -Leaf)
        $resultsDirectory = Join-Path $repo "Temp/CamitanTestResults/$moduleName/$([guid]::NewGuid().ToString('N'))"
        dotnet test $project.FullName --configuration Release --collect:"XPlat Code Coverage" --settings (Join-Path $repo "tools/Camitan.Coverage.runsettings") --results-directory $resultsDirectory
        if ($LASTEXITCODE -ne 0) { throw "dotnet test failed for $($project.FullName)" }
        $coverageReport = Get-ChildItem $resultsDirectory -Filter "coverage.cobertura.xml" -Recurse -File | Select-Object -First 1
        if (-not $coverageReport) { throw "Coverlet did not create a coverage report for $($project.FullName)." }
        $moduleSuffix = $moduleName -replace '^com\.camitan\.', ''
        $assemblyPrefix = "Camitan." + $moduleSuffix.Substring(0, 1).ToUpperInvariant() + $moduleSuffix.Substring(1)
        dotnet run --project (Join-Path $repo "tools/Camitan.CoverageGate/Camitan.CoverageGate.csproj") --configuration Release -- $coverageReport.FullName $assemblyPrefix
        if ($LASTEXITCODE -ne 0) { throw "Line coverage for $moduleName did not meet the 90% gate." }
    }
    if ($testProjects.Count -eq 0) { Write-Host "No module test projects found yet." }

    Write-Host "==> Game server tests"
    dotnet test (Join-Path $repo "server/Camitan.Server.Tests/Camitan.Server.Tests.csproj") --configuration Release
    if ($LASTEXITCODE -ne 0) { throw "Game server tests failed." }

    Write-Host "==> Architecture checks"
    dotnet run --project (Join-Path $repo "tools/Camitan.ArchTests/Camitan.ArchTests.csproj") --configuration Release -- $repo
    if ($LASTEXITCODE -ne 0) { throw "Architecture checks failed." }

    Write-Host "==> Seeded simulator smoke batch"
    dotnet run --project (Join-Path $repo "tools/Camitan.Simulator/Camitan.Simulator.csproj") --configuration Release -- --seeds 8
    if ($LASTEXITCODE -ne 0) { throw "Simulator failed." }

    if ($Mode -eq "full") {
        $versionLine = Get-Content (Join-Path $repo "ProjectSettings/ProjectVersion.txt") | Where-Object { $_ -match "^m_EditorVersion:" } | Select-Object -First 1
        $version = ($versionLine -split ":", 2)[1].Trim()
        $results = Join-Path $repo "Temp/CamitanEditMode.xml"
        New-Item -ItemType Directory -Force -Path (Split-Path $results) | Out-Null
        if (Get-Command unity -ErrorAction SilentlyContinue) {
            & unity test $repo --editor-version $version --mode EditMode --output $results --timeout 600 --non-interactive --no-banner
            $unityExitCode = $LASTEXITCODE
        }
        else {
            $unity = $env:UNITY_EDITOR_PATH
            if (-not $unity) {
                $candidates = @(
                    (Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"),
                    (Join-Path ${env:ProgramFiles(x86)} "Unity/Hub/Editor/$version/Editor/Unity.exe")
                )
                $unity = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
            }
            if (-not $unity -or -not (Test-Path $unity)) { throw "Unity Editor not found. Set UNITY_EDITOR_PATH to Unity.exe." }
            $log = Join-Path $repo "Temp/CamitanEditMode.log"
            & $unity -batchmode -projectPath $repo -runTests -testPlatform EditMode -testResults $results -logFile $log
            $unityExitCode = $LASTEXITCODE
        }
        if (-not (Test-Path $results)) { throw "Unity did not write test results: $results" }
        [xml] $testXml = Get-Content $results -Raw
        if ([int]$testXml.'test-run'.failed -gt 0 -or $unityExitCode -eq 8) { throw "Unity EditMode tests reported failures; see $results" }
        if ($unityExitCode -ne 0) { throw "Unity EditMode test infrastructure failed with exit code $unityExitCode." }
        if ($log -and (Test-Path $log) -and (Select-String -Path $log -Pattern "error CS\d+|Compilation failed" -Quiet)) { throw "Unity compilation errors were found; see $log" }
        Write-Host "Unity EditMode tests passed."
    }
}
finally { Pop-Location }
