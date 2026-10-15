# ADR 0007: Test Pyramid and Tooling First

- Status: Accepted
- Date: 2026-10-15

## Context

The agent writes most of the code and must be able to verify it without a human opening the editor. Tooling has to exist before features.

## Decision

- Layers: (1) unit tests with `dotnet test` + NUnit + Coverlet on pure modules, (2) seeded bot-vs-bot simulation and fuzzing with invariants in `tools/Camitan.Simulator`, and (3) Unity EditMode integration tests in batchmode via the Unity CLI. Architecture rule tests run with layer 1.
- Live inspection through Unity MCP connected to an open Editor during presentation work.
- E2E PlayMode/screenshot tests are deferred and will be revisited by a new ADR.
- `scripts/test` offers fast (layers 1–2) and full (adds layer 3) modes, and a `pre-commit` hook runs the fast mode.
- 90% line coverage threshold on pure modules. Warnings as errors.
- Roadmap M0 is a walking skeleton proving every layer with a trivial test before any game rule is written.

See [../architecture/testing-strategy.md](../architecture/testing-strategy.md).

## Consequences

- Upfront investment before visible gameplay.
- Every later change is verifiable, and simulator failures are reproducible from a seed.
- Visual regressions are not caught automatically until E2E is reintroduced.
