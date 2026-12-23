# ADR 0018: Gatan identity and the "Patada" UI

- Status: Accepted

## Context

The game is now called Gatan and is about cats. The walnut-and-brass HUD mixed four visual languages, its icons rendered at half their intended size because of transparent margins, and panels rebuilt on every refresh could not animate. Three directions were mocked up on the real board; the product owner chose "Patada".

## Decision

- Player-facing name and logo are Gatan. Code identifiers, packages, and namespaces keep `Camitan` until a rename is worth its cost.
- The UI uses flat stickers with ink outlines, one cat head per seat (a hexagon with ears), and a paw as the action control: toe beans build, the pad rolls or ends the turn. The player's cat gives the instructions; rivals announce their own actions.
- Display type is Titan One, body type is Nunito.
- UI art is drawn by code (`art/ui/patada`), in line with ADR 0009.
- The panel scales with `Expand`, so it never gets smaller than 1920x1080 and edge-anchored regions cannot collide.
- Seats, hand, and paw are persistent elements updated in place.

## Consequences

Wide and tall screens get more sea, not smaller controls. Seat colors are baked into the cat heads, so changing a player color means running the art script. "Gatan" is one letter away from the reference game's name: check trademarks before publishing (ADR 0012).
