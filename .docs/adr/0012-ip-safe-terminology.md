# ADR 0012: IP-Safe Terminology and Identity

- Status: Accepted
- Date: 2026-10-15

## Context

Camitan uses Catan as its primary design reference. Game mechanics are generally not protected, but the brand, art, text, and distinctive naming are. Publishing has not been decided, and rebranding late is painful.

## Decision

- The product name is **Camitan** (namespaces `Camitan.*`, packages `com.camitan.*`).
- Code and UI use Camitan's own terminology ([../glossary.md](../glossary.md)). All player-facing wording goes through localization.
- Rules are described in our own words; rulebook text is not copied.
- All art is original (see ADR 0009).
- "Catan" may appear only in internal design documentation as a reference, never in the game, store pages, or marketing.

## Consequences

- No rebranding work if the game is ever published.
- Glossary terms are proposals and can be renamed by editing string tables.
- This is not legal advice; a legal review is required before any public release.
