# ADR 0015: Keep the PlayerView contract in the game layer

- Status: Accepted
- Date: 2026-10-15

## Context

Bots may depend on game rules and must consume only a viewer-scoped `PlayerView` plus legal commands. The session layer is above bots in the dependency graph, so defining `PlayerView` in session would either create a forbidden dependency cycle or force bots to see engine internals.

## Decision

The immutable `PlayerView` and `PublicPlayerView` data contracts live in `com.camitan.game`. `com.camitan.session` constructs the projection for a specific viewer and owns `IGameSession`, saves, and replay. Bot strategies accept only the view and the legal command list; they do not reference session or engine state.

## Consequences

- Game remains responsible for read-only game-facing data types, but does not project or filter state.
- Session remains the policy boundary that chooses which player's view to create.
- Bots can be tested and run without a session dependency.
- The architecture layer table and module contracts must preserve this ownership boundary.
