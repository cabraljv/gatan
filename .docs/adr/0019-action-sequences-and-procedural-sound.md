# ADR 0019: Action sequences and procedural sound

- Status: Accepted (amends the time budget of ADR 0017)

## Context

Rivals' moves were easy to miss, and the game had no sound. Every action on the board should feel like an event for everyone watching.

## Decision

- `ActionSequenceView` presents each building and bandit event with a camera close-up, a construction animation, and confetti. It is sampled from the animation queue, so pause, 2x, and skip keep working.
- The option "Action camera" films everyone, only the player, or nobody, and has a shortcut in the HUD; pieces are always built up. "Skip zoom" or a click on the board ends the current close-up.
- Watching a sequence does not consume the 60-second turn budget. Other animations still do.
- A new module, `presentation.audio`, plays cues. The app connects it to the board and the HUD.
- Sound effects are synthesized by a standard-library Python script: no licenses to track, deterministic, and editable as code.

## Consequences

A full setup phase takes about 45 seconds longer at 1x; skip and 2x remain available. In online play each client presents the same events on its own screen. Synthesized sounds can later be replaced file by file without code changes. Music is still undecided.
