$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
Push-Location $repo
try {
    git config core.hooksPath .githooks
    if ($LASTEXITCODE -ne 0) { throw "Could not configure Git hooks path." }
    Write-Host "Git pre-commit hook enabled from .githooks/pre-commit."
}
finally { Pop-Location }
