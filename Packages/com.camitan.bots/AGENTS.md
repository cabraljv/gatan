# Camitan Bots

- Keep this module pure and depend only on Foundation and Game; never reference Session or Unity APIs.
- Bot decisions receive only an immutable `PlayerView` and the engine's legal-command list. Never inspect full game state.
- Keep decisions deterministic for a fixed context seed and iteration sequence; use integer scores and stable tie handling.
- `BotSituation` derives the seat's goal and board reading once per decision; put new evaluations there and keep `HeuristicBotStrategy` as the scoring table.
- Add tactical tests for command choice and ensure returned commands come from the supplied legal list.
- Run `dotnet test Packages/com.camitan.bots/Tests~/Camitan.Bots.Tests.csproj` and keep line coverage at or above 90%.
