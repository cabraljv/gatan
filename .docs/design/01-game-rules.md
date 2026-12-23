# Game Rules

- Status: Draft v1
- Source of truth: the current reference rulebook (5th edition) of the base game. Where this document and the rulebook disagree, the rulebook wins and this document is fixed.

This document restates the rules in Camitan's own words and terminology (see [../glossary.md](../glossary.md)). **Every numbered rule below becomes at least one test case** in `com.camitan.game`. Test names should reference the rule ID, for example `R-ROB-03_DiscardHalfRoundedDown`.

## Configuration, not constants

All tunable numbers live in `RulesConfig` (data, serializable), never as literals in rule code:

- Victory point target (default 10)
- Build costs per piece and development card
- Piece supply per player (roads, settlements, cities)
- Resource cards per type in the bank
- Development deck composition
- Discard threshold on a 7 (default: more than 7 cards)
- Longest road minimum length (5) and largest army minimum knights (3), plus their VP value

This enables variants such as "quick match to 8 VP" and makes tests explicit about the rules they rely on.

## Components (default config)

| Component | Default |
|---|---|
| Terrain hexes | 19: 4 forest, 4 pasture, 4 fields, 3 hills, 3 mountains, 1 desert |
| Number tokens | 18: one each of 2 and 12; two each of 3, 4, 5, 6, 8, 9, 10, 11 |
| Harbors | 9: 4 generic (3:1) and 5 specific (2:1, one per resource) |
| Resource cards | 19 of each: wood, brick, wool, grain, ore |
| Development cards | 25: 14 knight, 5 victory point, 2 road building, 2 year of plenty, 2 monopoly |
| Pieces per player | 15 roads, 5 settlements, 4 cities |
| Terrain → resource | forest → wood, hills → brick, pasture → wool, fields → grain, mountains → ore, desert → none |

## Board

| ID | Rule |
|---|---|
| R-BRD-01 | The board is a set of hexes in axial coordinates. Vertices (intersections) and edges (paths) are derived from the hex set; nothing assumes the standard 19-hex shape. |
| R-BRD-02 | A `BoardLayout` defines the hex positions, the frame, and harbor slots. A `IBoardGenerator` assigns terrains, numbers, and harbor types to a layout from a seed. |
| R-BRD-03 | v1 ships the *Starter* generator (fixed, from the reference rulebook) and the *Balanced Random* generator. |
| R-BRD-04 | *Balanced Random* never places 6 and 8 on adjacent hexes, never places identical numbers on adjacent hexes, and never places a number on the desert. |
| R-BRD-05 | The bandit starts on the desert. |

## Setup phase

| ID | Rule |
|---|---|
| R-SET-01 | Seat order is decided by the seed (or explicitly configured). |
| R-SET-02 | Snake order: seats 1→N each place one settlement + one adjacent road, then N→1 each place a second settlement + one adjacent road. |
| R-SET-03 | Setup placements obey the distance rule but do not need to connect to the player's roads. |
| R-SET-04 | After placing the second settlement, the player receives one resource for each adjacent producing hex. |

## Turn structure

| ID | Rule |
|---|---|
| R-TRN-01 | A turn is: roll dice (production) → trade and build in any order → end turn. |
| R-TRN-02 | A knight may be played before rolling. |
| R-TRN-03 | Only the active player may roll, build, buy, or end the turn. Any command from a non-active player is rejected, except responses to trades and discards on a 7. |
| R-TRN-04 | The dice are two d6 rolled with the game RNG. |

## Production

| ID | Rule |
|---|---|
| R-PRD-01 | Every hex with the rolled number produces, except the hex holding the bandit. |
| R-PRD-02 | A settlement receives 1 resource and a city 2 resources per adjacent producing hex. |
| R-PRD-03 | If the bank cannot satisfy every player for a resource type, no one receives that type, unless only one player is affected, in which case that player receives what is left. |

## Bandit (roll of 7)

| ID | Rule |
|---|---|
| R-ROB-01 | On a 7, no hex produces. |
| R-ROB-02 | Every player holding more than the discard threshold discards. |
| R-ROB-03 | The discard amount is half their cards, rounded down, and each player chooses which cards. |
| R-ROB-04 | The active player must move the bandit to a different hex. |
| R-ROB-05 | The active player steals one random resource from one player with a settlement or city adjacent to the new hex (if any). After a 7 the turn then continues without another roll, even when a knight was played before the roll. |
| R-ROB-06 | Playing a knight triggers R-ROB-04 and R-ROB-05, without discards. |

## Building

| ID | Rule |
|---|---|
| R-BLD-01 | Costs: road = wood + brick. Settlement = wood + brick + wool + grain. City = 3 ore + 2 grain. Development card = ore + wool + grain. |
| R-BLD-02 | A road must connect to the player's road, settlement, or city. It may not pass through an opponent's settlement or city to continue. |
| R-BLD-03 | A settlement must be on a vertex connected to the player's road and respect the distance rule: no settlement or city on any adjacent vertex. |
| R-BLD-04 | A city replaces one of the player's settlements, returning the settlement piece to the supply. |
| R-BLD-05 | A player cannot build a piece type when their supply is exhausted. |
| R-BLD-06 | Buying a development card draws a random card from the deck. The order is not pre-shuffled, so hidden information cannot leak through state. |

## Trading

| ID | Rule |
|---|---|
| R-TRD-01 | Domestic trade happens only between the active player and other players. Players not on turn cannot trade among themselves. |
| R-TRD-02 | Trades must exchange at least one card on each side. Giving cards away is not allowed. |
| R-TRD-03 | Maritime trade: 4:1 with the bank, 3:1 with a generic harbor, 2:1 of the specific resource with a specific harbor, if the player has a settlement or city on that harbor. |
| R-TRD-04 | Trading is allowed only after rolling. |
| R-TRD-05 | Hands are secret: an offer may ask for any resource, up to the target's public hand size. Only a target holding the requested cards can accept. |
| R-TRD-06 | The active player may offer a trade to everyone at once. The others answer in any order and see each other's answers; the proposer trades with one player who accepted, or withdraws. If everyone declines, the offer closes. |

## Development cards

| ID | Rule |
|---|---|
| R-DEV-01 | A player may play at most one development card per turn. |
| R-DEV-02 | A card cannot be played on the turn it was bought, except victory point cards when revealing them wins the game. |
| R-DEV-03 | Knight: move the bandit and steal (R-ROB-06). It counts toward largest army. |
| R-DEV-04 | Road building: place 2 free roads following normal placement rules. |
| R-DEV-05 | Year of plenty: take any 2 resources from the bank. |
| R-DEV-06 | Monopoly: name a resource, and every other player gives you all of their cards of that type. |
| R-DEV-07 | Victory point cards are worth 1 VP each and stay hidden until the game is won. |

## Special cards and victory

| ID | Rule |
|---|---|
| R-VIC-01 | Longest road: the first player with a continuous road of at least 5 segments takes it (2 VP). Another player takes it only by strictly exceeding the current length. |
| R-VIC-02 | An opponent's settlement or city breaks road continuity. If the holder's road is broken and there is a tie or nobody qualifies, follow the rulebook's tie and set-aside rules. |
| R-VIC-03 | Largest army: the first player with 3 played knights takes it (2 VP), and only a strictly larger army takes it away. |
| R-VIC-04 | A settlement is worth 1 VP and a city 2 VP. |
| R-VIC-05 | A player wins immediately upon reaching the VP target **on their own turn**. |

## Edge cases to test explicitly

- The bank runs out of a resource mid-production (R-PRD-03).
- A 7 is rolled during the turn the bandit is already on the target hex (it must move elsewhere).
- Longest road ties and road breaks (R-VIC-02).
- Monopoly on a resource nobody holds.
- A steal from a player with zero cards.
- A road building card played with fewer than 2 roads left in supply or no legal positions.
- Reaching 10 VP during another player's turn (e.g. via longest road changing hands) must not win until it is your turn.
