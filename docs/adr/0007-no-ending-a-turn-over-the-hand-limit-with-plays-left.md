# No ending a turn over the hand limit with plays left

Official Monopoly Deal lets a player end their turn at any time and discard down to seven cards afterwards. Star Cartel forbids ending a turn while the player still has plays left and more than seven cards in hand: they must keep playing until either their hand is down to seven or their plays are spent. Only then may the turn end, and any cards still over seven are discarded as before.

Every card can always be played somewhere (Crystals, actions and Tax Levies into the Vault, Planets and Wildcard Planets onto the Table), so a player can never be stuck by this rule. It holds for Human Players and AI Players alike. The Turn Timer is the one exception: when it runs out the turn ends anyway and the excess is discarded, so a timed turn always ends.

We chose this because ending a turn with plays left only to discard throws away cards the player could have kept as Crystals or Planets; it looks like a slip, not a strategy, and a hand over the limit should never stand while plays remain. The alternative, letting the end-turn button stay live and only warning, would still allow the slip. Recorded here so nobody "fixes" it back to the official rule.

## Consequences

GameCore's legal moves drop End Turn in that state, so the AI Players' heuristic and search, Auto end turn and the end-turn button all follow from it. The game screen warns a Human Player who tries to end the turn anyway instead of ending it. Tournament baselines may shift slightly.
