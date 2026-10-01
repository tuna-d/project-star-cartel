# AI Players score moves with a heuristic; Hard adds determinized Monte Carlo search

AI Players come in three Difficulties. Easy and Normal pick among the legal moves by scoring the position each move leads to with a hand-written heuristic (nearness to Complete Systems, Vault, threats from opponents, Raise Shields in hand); Easy is Normal with deliberate mistakes. Hard runs a determinized Monte Carlo search: it deals the cards it cannot see at random, consistent with its Player View, into many possible games, plays each candidate move forward in them with the Normal heuristic as the rollout policy, and picks the move that does best on average.

We chose this over a heuristic at every Difficulty because a heuristic alone has a low ceiling in a game where Tax, theft and Raise Shields interact, and over search at every Difficulty because search is slow, hard to explain and needs a strong heuristic for its rollouts anyway. Building the heuristic first gives a solid Normal opponent early and leaves the riskier search for last.

Every AI Player decides from its own Player View only and never sees another hand or the draw pile's order. To make card counting possible without the AI keeping its own memory, the discard pile's cards are part of the Player View (the pile is face up), so the unseen cards are always the full deck minus everything the view shows. Hard's possible games are built by GameCore from a Player View alone, so a determinization cannot leak hidden information by construction.

Strength is checked by seeded tournament tests (Normal beats the Random policy, Hard beats Normal) with a time budget per decision.
