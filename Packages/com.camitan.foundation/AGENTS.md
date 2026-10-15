# Foundation module instructions

- Keep this package engine-independent (`noEngineReferences: true`) and deterministic.
- Use axial integer geometry and the fixed `DeterministicRandom`; do not use `System.Random` or floating point for rules.
- Keep public primitives small and stable; update `.docs/modules/foundation.md` when a contract changes.
- Tests live in `Tests~/` and must run with `dotnet test`.
