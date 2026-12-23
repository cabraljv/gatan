# ADR 0017: Local turn pacing

- Status: Accepted

## Context

A fixed ten-second wait for every bot command makes local matches slow. Players need a visible time budget.

## Decision

The local app owns a 60-second turn budget and presentation-only variable bot delays (0.45–2.8 seconds depending on available decisions). Menus and explicit pause stop the clock. Animation playback consumes time but never overlaps command execution. At expiry, submit an available EndTurn command, otherwise resolve one legal mandatory decision at a time until ending is possible. Setup rounds each get a budget, including consecutive rounds for the same seat. The HUD shows remaining time as a green-to-red progress bar.

## Consequences

The pure deterministic engine and replay format remain unchanged; automatic decisions are ordinary logged commands. Local save/load starts a fresh presentation budget. Online authority will need to own deadlines when multiplayer is implemented. Expired mandatory decisions and queued animations may finish after the bar reaches zero.
