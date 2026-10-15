# ADR 0003: Platform-Agnostic Targets with a Mobile-Ready Path

- Status: Accepted
- Date: 2026-10-15
- Supersedes: the "Windows desktop only" scope in ADR 0001 and the README

## Context

The project began as a Windows desktop prototype. The product goal is now platform-agnostic: a mobile port and online multiplayer are planned. Retrofitting touch input, responsive UI, and mobile performance late is expensive.

## Decision

- v1 ships a Windows build only.
- From day one, input uses semantic Input System actions with touch mappings, UI is responsive and touch-sized, no interaction requires hover, and the mobile URP quality profile is maintained.
- Periodic Android smoke builds catch regressions before a real port.

## Consequences

- Slightly more UI and input work in v1.
- Mobile becomes a release task rather than a rewrite.
- Bot budgets and visual effects must have scalable tiers.
