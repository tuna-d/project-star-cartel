# House rules for Wildcard Planets depart from official Monopoly Deal

Star Cartel follows the official Monopoly Deal rules wherever `docs/rules.md` is silent, but deliberately departs from them for Wildcard Planets:

- **Moving a Wildcard Planet uses a play.** Officially, rearranging wild properties during your turn is free. We count each move against the three plays so that a turn ends when its plays are spent, which lets the game end the turn on its own without a countdown, and keeps turns short and readable.
- **A Rogue Planet can lie unassigned.** It may be played onto the table outside every Star System, alone or with other Unassigned Rogue Planets. They never form a Complete System by themselves; a Planet placed with them assigns them to its Star System, and any beyond that system's size stay unassigned. Placing a Planet with them is the player's choice, so Rogue Planets can be kept for another Star System. A wildcard Rogue Planet whose Planet Group loses its other Planets becomes unassigned again. In the same spirit a Rogue Planet joins a Star System only where a Planet that is not a Rogue Planet has room for it: Rogue Planets never make up a Planet Group, let alone a Complete System, on their own.
- **A Dual Planet keeps its Star System when it changes hands.** Received as payment or through Spy Satellite or Planet Swap, it goes straight into the Star System it was in on its previous owner's table; nobody is asked. Officially the receiver chooses. Asking interrupted the turn with a decision for another player (and a Handoff Screen in hot-seat play) for very little; the new owner can still move it later, using a play like any Wildcard Planet move. If the receiver already holds a Complete System of that Star System, it starts a second Planet Group.
- **A Rogue Planet is never taken on its own.** Spy Satellite, Planet Swap and payment cannot take it; it only changes hands with its Complete System through System Invasion. The one taken that way stops being a wildcard and stays in that Star System for good, even if it is later left alone.

These are the rules the game is played by at the table. In v0.3 the Rogue Planet had to be assigned a Star System when played, so an AI Player could steal it alone with Spy Satellite, which the table rules forbid. They are recorded here so nobody "fixes" them back to the official rules.

## Consequences

GameCore's legal moves, the Table's Planet Groups and the AI Players' heuristic and search all have to know these rules; tournament baselines from Milestone 3 may shift. A Raise Shields played on your own turn already used a play and still does, so without plays left you cannot restore your action in a Shield Chain.
