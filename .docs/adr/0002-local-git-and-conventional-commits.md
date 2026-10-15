# ADR 0002: Use Local Git with Conventional Commits

- Status: Accepted
- Date: 2026-10-15

## Context

The prototype needs local history without publishing to a remote service. Unity assets also rely on `.meta` files, and commit messages should make changes easy to scan.

## Decision

Use a local Git repository with no remote. Follow Conventional Commits using `type(scope): imperative summary`. Track source assets and their Unity `.meta` files; ignore generated Unity folders and machine-specific editor files.

## Consequences

- Project history remains local until a remote is deliberately configured later.
- Commit messages follow a predictable structure such as `feat(board): generate hex tiles`.
- Asset changes must include their `.meta` files in the same commit.
- Generated folders remain outside version control through the root `.gitignore`.
