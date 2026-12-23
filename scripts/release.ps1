<#
.SYNOPSIS
Builds the web player on this PC and publishes it as a GitHub release, which deploys it to the homelab.
.EXAMPLE
scripts/release.ps1 0.2.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidatePattern("^\d+\.\d+\.\d+$")]
    [string] $Version
)

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$tag = "v$Version"
$archive = Join-Path $repo "Builds/web-player.tar"
Push-Location $repo
try {
    # The release must hold exactly the code its player was built from.
    git fetch --quiet --tags origin
    if ($LASTEXITCODE -ne 0) { throw "Could not reach the remote repository." }
    if ((git rev-parse --abbrev-ref HEAD) -ne "main") { throw "Release from main." }
    if (git status --porcelain --untracked-files=no) { throw "Commit or undo the local changes first." }
    if ((git rev-parse HEAD) -ne (git rev-parse origin/main)) { throw "main and origin/main differ. Push or pull first." }
    if (git tag --list $tag) { throw "$tag already exists." }

    & (Join-Path $PSScriptRoot "build-web.ps1") -Version $Version
    # The tar of Windows: the one of Git, when it comes first on PATH, reads "C:" as a remote host.
    & "$env:SystemRoot\System32\tar.exe" -cf $archive -C (Join-Path $repo "Builds/Web") .
    if ($LASTEXITCODE -ne 0) { throw "Could not pack the web player." }

    # gh publishes the release only after the file is uploaded, and publishing starts the deployment.
    gh release create $tag $archive --target main --title "Gatan $Version" --generate-notes
    if ($LASTEXITCODE -ne 0) { throw "Could not create the release." }
    Remove-Item $archive
    Write-Host "Published $tag. Follow the deployment with: gh run watch"
}
finally { Pop-Location }
