# Session module instructions

- Keep this package engine-independent (`noEngineReferences: true`) and depend only on bots, game, and lower layers.
- Expose game state through a seat-scoped `PlayerView`; never expose opponents' resource types or the deck.
- Forward legal-command queries and accepted commands to `GameEngine`; do not evaluate game rules here.
- Keep persistence in this layer. Saves are versioned JSON command replays and must validate by replaying commands.
- Saves persist the full `RulesConfig`; new rules fields must be nullable in the document so older schema versions load with defaults.
- Add stable identifiers before supporting a new board generator or command in replay saves.
- Bot scheduling uses only session views/legal commands and advances one command at a time; human turns return control to the caller.
- `GameCommandCodec` is the shared JSON form of commands: changing it breaks old saves and older online clients.
- An event that carries private information must be covered by `GameEventPrivacy`.
- Tests live in `Tests~/`; run `dotnet test` and maintain at least 90% line coverage.
- Update `.docs/modules/session.md` when this module's public contract changes.
