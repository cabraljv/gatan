# Foundation

`com.camitan.foundation` contains shared deterministic primitives with no Unity dependencies.

## Public contracts

- `AxialCoord` is an immutable axial `(q, r)` coordinate. It supports hex distance, six deterministic neighbor directions, value equality, and stable `(q,r)` ordering.
- `DeterministicRandom` is a fixed xorshift64* generator that provides reproducible unsigned values and bounded integers.
- `Result<T>` represents either a value or a non-empty validation error.

All APIs compile as C# 9 against `netstandard2.1`. Changes to these contracts should update this document and the package `AGENTS.md`.
