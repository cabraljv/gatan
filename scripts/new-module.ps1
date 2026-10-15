[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidatePattern("^[a-z][a-z0-9]*(?:[.-][a-z0-9]+)*$")]
    [string] $Name,
    [Parameter(Position = 1)] [string] $DisplayName,
    [Parameter(Position = 2)] [string] $Description = "Camitan $Name module."
)
$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$module = Join-Path $repo "Packages/com.camitan.$Name"
if (Test-Path $module) { throw "Module already exists: $module" }
if (-not $DisplayName) { $DisplayName = "Camitan $Name" }
$assembly = "Camitan.$(($Name -split '[.-]' | ForEach-Object { (Get-Culture).TextInfo.ToTitleCase($_) }) -join '')"
function Add-UnityMeta([string] $path, [string] $importer) {
    $metaGuid = [guid]::NewGuid().ToString("N")
    @("fileFormatVersion: 2", "guid: $metaGuid", "$importer`:", "  userData:", "  assetBundleName:", "  assetBundleVariant:") |
        Set-Content -Encoding utf8 "$path.meta"
}
New-Item -ItemType Directory -Force -Path "$module/Runtime", "$module/Tests~" | Out-Null
Add-UnityMeta "$module/Runtime" "DefaultImporter"
@{ name = "com.camitan.$Name"; version = "0.1.0"; displayName = $DisplayName; description = $Description; unity = "6000.0"; author = @{ name = "Camitan" } } |
    ConvertTo-Json -Depth 4 | Set-Content -Encoding utf8 "$module/package.json"
@{ name = $assembly; rootNamespace = $assembly; references = @(); includePlatforms = @(); excludePlatforms = @(); allowUnsafeCode = $false; overrideReferences = $false; precompiledReferences = @(); autoReferenced = $true; defineConstraints = @(); versionDefines = @(); noEngineReferences = $true } |
    ConvertTo-Json -Depth 4 | Set-Content -Encoding utf8 "$module/Runtime/$assembly.asmdef"
@"
using System;

namespace $assembly
{
    public static class ModuleMarker
    {
        public static string Name => "$assembly";
    }
}
"@ | Set-Content -Encoding utf8 "$module/Runtime/ModuleMarker.cs"
Add-UnityMeta "$module/Runtime/ModuleMarker.cs" "MonoImporter"
Add-UnityMeta "$module/Runtime/$assembly.asmdef" "AssemblyDefinitionImporter"
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
"@ | Set-Content -Encoding utf8 "$module/Runtime/$assembly.csproj"
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.13.0" />
    <PackageReference Include="NUnit" Version="4.3.2" />
    <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
    <PackageReference Include="coverlet.collector" Version="6.0.4" />
    <ProjectReference Include="../Runtime/$assembly.csproj" />
  </ItemGroup>
</Project>
"@ | Set-Content -Encoding utf8 "$module/Tests~/$assembly.Tests.csproj"
@"
using NUnit.Framework;
using $assembly;

namespace $assembly.Tests
{
    public sealed class ModuleMarkerTests
    {
        [Test]
        public void ModuleNameIsStable()
        {
            Assert.That(ModuleMarker.Name, Is.EqualTo("$assembly"));
        }
    }
}
"@ | Set-Content -Encoding utf8 "$module/Tests~/ModuleMarkerTests.cs"
@"
# $DisplayName

- Keep this module within its assigned architecture layer and point dependencies downward only.
- Pure modules must remain deterministic and must not reference UnityEngine or UnityEditor.
- Run ``dotnet test Tests~/$assembly.Tests.csproj`` when changing this module.
"@ | Set-Content -Encoding utf8 "$module/AGENTS.md"
Push-Location $repo
try { dotnet sln Camitan.Dotnet.slnx add "$module/Tests~/$assembly.Tests.csproj" | Out-Null }
finally { Pop-Location }
Write-Host "Created $module"
