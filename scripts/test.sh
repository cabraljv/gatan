#!/usr/bin/env bash
set -euo pipefail
mode="${1:---fast}"
if [[ "$mode" != "--fast" && "$mode" != "--full" ]]; then
  echo "Usage: scripts/test.sh [--fast|--full]" >&2
  exit 2
fi
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
dotnet_cmd="dotnet"
if ! command -v "$dotnet_cmd" >/dev/null 2>&1; then
  command -v dotnet.exe >/dev/null 2>&1 || { echo ".NET SDK not found on PATH." >&2; exit 1; }
  dotnet_cmd="dotnet.exe"
fi

mapfile -t test_projects < <(find Packages -type f -path '*/Tests~/*.Tests.csproj' -print 2>/dev/null | sort)
if ((${#test_projects[@]} == 0)); then
  echo "No module test projects found yet."
else
  echo "==> Pure module tests"
  for project in "${test_projects[@]}"; do
    grep -q 'coverlet.collector' "$project" || { echo "Pure test project must reference coverlet.collector: $project" >&2; exit 1; }
    module="$(basename "$(dirname "$(dirname "$project")")")"
    result_dir="Temp/CamitanTestResults/$module/$(date +%s)-$$-$RANDOM"
    "$dotnet_cmd" test "$project" --configuration Release --collect:"XPlat Code Coverage" --settings tools/Camitan.Coverage.runsettings --results-directory "$result_dir"
    report="$(find "$result_dir" -type f -name coverage.cobertura.xml -print -quit)"
    [[ -n "$report" ]] || { echo "Coverlet did not create a coverage report for $project." >&2; exit 1; }
    module_suffix="${module#com.camitan.}"
    assembly_prefix="Camitan.${module_suffix^}"
    "$dotnet_cmd" run --project tools/Camitan.CoverageGate/Camitan.CoverageGate.csproj --configuration Release -- "$report" "$assembly_prefix"
  done
fi

echo "==> Game server tests"
"$dotnet_cmd" test server/Camitan.Server.Tests/Camitan.Server.Tests.csproj --configuration Release

echo "==> Architecture checks"
"$dotnet_cmd" run --project tools/Camitan.ArchTests/Camitan.ArchTests.csproj --configuration Release -- "$root"
echo "==> Seeded simulator smoke batch"
"$dotnet_cmd" run --project tools/Camitan.Simulator/Camitan.Simulator.csproj --configuration Release -- --seeds 8

if [[ "$mode" == "--full" ]]; then
  unity="${UNITY_CLI_PATH:-}"
  if [[ -z "$unity" ]] && command -v unity >/dev/null 2>&1; then unity="$(command -v unity)"; fi
  if [[ -z "$unity" ]] && command -v unity.exe >/dev/null 2>&1; then unity="$(command -v unity.exe)"; fi
  if [[ -z "$unity" ]]; then
    version="$(sed -n 's/^m_EditorVersion: *//p' ProjectSettings/ProjectVersion.txt | head -n1)"
    for candidate in "/opt/unity/Editor/Unity" "$HOME/Unity/Hub/Editor/$version/Editor/Unity" "/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity" "/mnt/c/Users/$USER/AppData/Local/Unity/bin/unity.exe"; do
      if [[ -x "$candidate" ]]; then unity="$candidate"; break; fi
    done
  fi
  if [[ -z "$unity" || ! -x "$unity" ]]; then echo "Unity CLI not found. Set UNITY_EDITOR_PATH to the CLI executable." >&2; exit 1; fi
  mkdir -p Temp
  version="$(sed -n 's/^m_EditorVersion: *//p' ProjectSettings/ProjectVersion.txt | head -n1)"
  "$unity" test "$root" --editor-version "$version" --mode EditMode --output "$root/Temp/CamitanEditMode.xml" --timeout 600 --non-interactive --no-banner
  test -f Temp/CamitanEditMode.xml || { echo "Unity did not write test results." >&2; exit 1; }
  if grep -Eq 'failed="[1-9][0-9]*"' Temp/CamitanEditMode.xml; then echo "Unity EditMode tests reported failures." >&2; exit 1; fi
  echo "Unity EditMode tests passed."
fi
