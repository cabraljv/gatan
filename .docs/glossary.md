# Glossary

Code identifiers use the **Code** column. Player-facing text always goes through localization keys; the PT-BR and EN columns are the default strings and can be renamed without code changes. The reference column is for design discussion only and must not appear in the game.

## Domain

| Code | EN (UI default) | PT-BR (UI default) | Reference game term | Notes |
|---|---|---|---|---|
| `Hex` | Tile | Terreno | Hex / terrain hex | One board cell |
| `Vertex` | Crossing | Cruzamento | Intersection | Where settlements and cities go |
| `Edge` | Path | Caminho | Path / edge | Where roads go |
| `Terrain.Forest` | Forest | Floresta | Forest | Produces wood |
| `Terrain.Hills` | Hills | Colinas | Hills | Produces brick |
| `Terrain.Pasture` | Pasture | Pasto | Pasture | Produces wool |
| `Terrain.Fields` | Fields | Campos | Fields | Produces grain |
| `Terrain.Mountains` | Mountains | Montanhas | Mountains | Produces ore |
| `Terrain.Desert` | Desert | Deserto | Desert | Produces nothing; bandit start |
| `Resource.Wood` | Wood | Madeira | Lumber | |
| `Resource.Brick` | Brick | Tijolo | Brick | |
| `Resource.Wool` | Wool | Lã | Wool | |
| `Resource.Grain` | Grain | Trigo | Grain | |
| `Resource.Ore` | Ore | Minério | Ore | |
| `NumberToken` | Number token | Ficha numérica | Number token | 2–12, no 7 |
| `Piece.Road` | Road | Estrada | Road | |
| `Piece.Settlement` | Village | Vila | Settlement | 1 VP |
| `Piece.City` | Town | Cidade | City | 2 VP; upgrade of a village |
| `Bandit` | Bandit | Bandido | Robber | Blocks a hex, enables stealing |
| `Harbor` | Harbor | Porto | Harbor | Generic 3:1 or specific 2:1 |
| `DevelopmentCard` | Development card | Carta de desenvolvimento | Development card | |
| `Knight` | Guard | Guarda | Knight | Moves the bandit; counts for largest army |
| `RoadBuilding` | Road crew | Construtores | Road building | 2 free roads |
| `YearOfPlenty` | Bountiful year | Ano farto | Year of plenty | Take 2 resources |
| `Monopoly` | Monopoly | Monopólio | Monopoly | Take all of one resource |
| `VictoryPointCard` | Landmark | Monumento | Victory point card | Hidden 1 VP |
| `LongestRoad` | Longest road | Maior estrada | Longest road | 2 VP |
| `LargestArmy` | Largest guard | Maior guarda | Largest army | 2 VP |
| `VictoryPoints` (VP) | Victory points | Pontos de vitória | Victory points | |
| `Seat` / `PlayerId` | Player | Jogador | Player | Human or bot |

## Architecture

| Term | Meaning |
|---|---|
| Command | Serializable intent from a seat, validated by the engine |
| Domain event | Immutable fact emitted by the engine after a valid command |
| `GameState` | Full authoritative state, mutated only by the engine |
| `PlayerView` | Projection of the state visible to one seat |
| `RulesConfig` | Data object with all tunable rule numbers |
| `BoardLayout` | Hex positions, frame, and harbor slots of a board shape |
| `IBoardGenerator` | Assigns terrains, numbers, and harbors to a layout from a seed |
| `IGameSession` | The only entry point presentation uses to talk to the game (local now, remote later) |
| Presenter | Unity component that turns a domain event into a playable sequence |
| Visual Theme | Data asset mapping domain concepts to prefabs, clips, VFX, and SFX |
| Pure module | Package with no Unity references, tested with `dotnet test` |
| ISMCTS | Information Set Monte Carlo Tree Search, the bot search for hidden-information games |
| Walking skeleton | Minimal end-to-end slice proving all tooling works (roadmap M0) |
