#!/usr/bin/env bash
set -euo pipefail
if (($# < 1 || $# > 3)); then echo "Usage: scripts/new-module.sh <name> [display-name] [description]" >&2; exit 2; fi
name="$1"
display="${2:-Camitan $name}"
description="${3:-Camitan $name module.}"
[[ "$name" =~ ^[a-z][a-z0-9]*([.-][a-z0-9]+)*$ ]] || { echo "Invalid module name: $name" >&2; exit 2; }
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
module="$root/Packages/com.camitan.$name"
[[ ! -e "$module" ]] || { echo "Module already exists: $module" >&2; exit 1; }
dotnet_cmd="dotnet"
if ! command -v "$dotnet_cmd" >/dev/null 2>&1; then
  command -v dotnet.exe >/dev/null 2>&1 || { echo "The .NET SDK is required to add the module test project to the solution." >&2; exit 1; }
  dotnet_cmd="dotnet.exe"
fi
assembly="Camitan$(printf '%s' "$name" | sed -E 's/(^|[.-])([a-z])/'"\1"'\U\2/g; s/[^A-Za-z0-9]//g')"
json_escape() { printf '%s' "$1" | sed -e 's/\\/\\\\/g' -e 's/"/\\"/g'; }
write_meta() {
  local path="$1" importer="$2" guid
  guid="$(od -An -N16 -tx1 /dev/urandom | tr -d ' \n')"
  printf 'fileFormatVersion: 2\nguid: %s\n%s:\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n' "$guid" "$importer" > "$path.meta"
}
display_json="$(json_escape "$display")"
description_json="$(json_escape "$description")"
mkdir -p "$module/Runtime" "$module/Tests~"
write_meta "$module/Runtime" DefaultImporter
cat > "$module/package.json" <<EOF
{
  "name": "com.camitan.$name",
  "version": "0.1.0",
  "displayName": "$display_json",
  "description": "$description_json",
  "unity": "6000.0",
  "author": { "name": "Camitan" }
}
EOF
write_meta "$module/Runtime/$assembly.asmdef" AssemblyDefinitionImporter
cat > "$module/Runtime/$assembly.asmdef" <<EOF
{
  "name": "$assembly",
  "rootNamespace": "$assembly",
  "references": [],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": true
}
EOF
write_meta "$module/Runtime/ModuleMarker.cs" MonoImporter
cat > "$module/Runtime/$assembly.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
EOF
cat > "$module/Runtime/ModuleMarker.cs" <<EOF
namespace $assembly
{
    public static class ModuleMarker
    {
        public static string Name => "$assembly";
    }
}
EOF
cat > "$module/Tests~/$assembly.Tests.csproj" <<EOF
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
EOF
cat > "$module/Tests~/ModuleMarkerTests.cs" <<EOF
using NUnit.Framework;
using $assembly;

namespace ${assembly}.Tests
{
    public sealed class ModuleMarkerTests
    {
        [Test]
        public void ModuleNameIsStable() => Assert.That(ModuleMarker.Name, Is.EqualTo("$assembly"));
    }
}
EOF
cat > "$module/AGENTS.md" <<EOF
# $display

- Keep this module within its assigned architecture layer and point dependencies downward only.
- Pure modules must remain deterministic and must not reference UnityEngine or UnityEditor.
- Run \`dotnet test Tests~/$assembly.Tests.csproj\` when changing this module.
EOF
cd "$root"
"$dotnet_cmd" sln Camitan.Dotnet.slnx add "Packages/com.camitan.$name/Tests~/$assembly.Tests.csproj" >/dev/null
echo "Created $module"
