# ADR 0005: Pure C# Modules Tested with `dotnet test`

- Status: Accepted
- Date: 2026-10-15

## Context

The project follows TDD, and the agent must verify its own changes quickly. Starting Unity in batchmode takes 30–90 seconds, which is too slow for a red → green → refactor loop.

## Decision

- Rules, bots, and session modules are pure C#: their `.asmdef` sets `noEngineReferences: true`.
- Each pure module has an SDK-style NUnit test project under `Tests~/` (ignored by Unity) that compiles the module's `Runtime/` sources by glob, targeting `netstandard2.1` with C# 9 (Unity 6 limits). Coverlet measures coverage.
- Shared dotnet settings live in `Directory.Build.props`. `Camitan.Dotnet.slnx` groups pure modules, tests, and tools.
- Pure modules avoid `System.Random`, floating point in rule logic, iteration-order dependence, wall-clock time, and I/O.

## Alternatives considered

- Building a DLL into `Assets/Plugins`: isolates well, but adds friction for editing and debugging.
- Testing everything through the Unity Test Runner: simpler setup, too slow for TDD.

## Consequences

- Fast feedback (seconds) for most of the codebase.
- Unity and dotnet compile the same source files, so they cannot drift.
- C# language features are capped at what Unity supports.
