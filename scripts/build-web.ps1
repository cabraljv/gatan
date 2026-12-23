<#
.SYNOPSIS
Builds the browser player into Builds/Web.
.DESCRIPTION
Unity keeps one import cache per platform and locks an open project, so the build runs in a synchronized copy
(Builds/WebProject, ignored by Git) with its own Library. The first run imports everything and takes several minutes.
#>
[CmdletBinding()]
param(
    [switch] $Fast,
    # Version shown in the menu; the project setting when omitted
    [string] $Version
)

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$copy = Join-Path $repo "Builds/WebProject"
$output = Join-Path $repo "Builds/Web"
$log = Join-Path $repo "Builds/web-build.log"

$versionLine = Get-Content (Join-Path $repo "ProjectSettings/ProjectVersion.txt") | Where-Object { $_ -match "^m_EditorVersion:" } | Select-Object -First 1
$editorVersion = ($versionLine -split ":", 2)[1].Trim()
$unity = $env:UNITY_EDITOR_PATH
if (-not $unity) { $unity = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$editorVersion/Editor/Unity.exe" }
if (-not (Test-Path $unity)) { throw "Unity $editorVersion not found. Set UNITY_EDITOR_PATH to Unity.exe." }
if (-not (Test-Path (Join-Path (Split-Path $unity) "Data/PlaybackEngines/WebGLSupport"))) {
    throw "Unity $editorVersion has no Web Build Support module. Add it in Unity Hub."
}

New-Item -ItemType Directory -Force -Path $copy | Out-Null
foreach ($folder in "Assets", "Packages", "ProjectSettings") {
    robocopy (Join-Path $repo $folder) (Join-Path $copy $folder) /MIR /XD bin obj /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copying $folder failed with robocopy code $LASTEXITCODE." }
}

$arguments = @("-batchmode", "-quit", "-nographics", "-projectPath", "`"$copy`"", "-buildTarget", "WebGL",
    "-executeMethod", "Camitan.App.Editor.WebBuild.BuildFromCommandLine", "-webOutput", "`"$output`"", "-logFile", "`"$log`"")
if ($Fast) { $arguments += "-webFast" }
if ($Version) { $arguments += @("-webVersion", $Version) }
Write-Host "==> Building the web player (log: $log)"
$process = Start-Process -FilePath $unity -ArgumentList $arguments -PassThru -Wait -NoNewWindow
if ($process.ExitCode -ne 0) {
    Select-String -Path $log -Pattern "error CS\d+|BuildFailedException|^Error|Exception:" | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line }
    throw "The web build failed with exit code $($process.ExitCode); see $log"
}
$size = (Get-ChildItem $output -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Web player ready in {0} ({1:N1} MB)." -f $output, $size)
