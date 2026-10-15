# Camitan Documentation

Extended documentation lives here. Short, agent-oriented summaries live in the `AGENTS.md` at the repository root and inside each module.

| Folder | Content |
|---|---|
| [design/](design/00-overview.md) | Game design document: vision, rules, bots, art, UX, multiplayer, roadmap |
| [architecture/](architecture/README.md) | Layers and modules, repository layout, command/event engine, testing strategy |
| [modules/](modules/README.md) | Extended documentation per module |
| [guides/](guides/README.md) | How-to guides |
| [adr/](adr/README.md) | Architecture decision records |
| [glossary.md](glossary.md) | Domain and architecture terms |

## Conventions

- Markdown only, written in English. Diagrams use Mermaid.
- `.docs/` holds the long form. `AGENTS.md` files stay concise (about 60 lines max) and link here.
- A change that alters a module's contract updates that module's `AGENTS.md` and `.docs/modules/<module>.md` in the same commit.
- Durable decisions get an ADR. Accepted ADRs are never rewritten; supersede them with a new one.
