# v0.7.7.5 grilling → spec #451 "v0.7.8 Clarity" (2026-11-04 to 2026-11-06)

Sources: owner's notes `notes/v0.7.7.5 polish.md` (screenshots copied to `assets/v0775/`), and three playtest reports pasted into the session (a Claude playtest with `output/playtest-v0775/playtest-report.md`, a recommendations list, and a second playtest report). Code facts gathered by a read-only agent on `development` at 093c53e.

## Round 1 decisions
| # | Item | Decision |
|---|---|---|
| 1 | Scope | Everything goes into this one spec: the owner's notes, the report bugs, and the reports' larger proposals. The spec is no longer called "polish" (name in round 2). |
| 2 | Process | One spec issue, one ticket per item, log here, mockups in `index25.html` with 6 alternatives per look item using real card art, docs PR to `development`, who builds what decided per ticket. |
| 3 | Corner values | No card kind repeats its value in a corner; the value lives only in the top-left pill. Money cards: the top-left plain value becomes the same pill, the big chip number stays, the bottom-right value goes. |
| 3b | Stale value labels (bug) | Cause: `CardView.ShowMoney` returns early for non-money cards without clearing `cornerValues`, which are children of `face`; a pooled view (#448) that showed money keeps "3◆". Fix: every per-kind element is reset on rebind; a PlayMode test rebinds a money view to a Planet and an action. |
| 4 | Standard card layout | Art height and band position are the same on all 106 cards (today `StackArtAndPlate` shrinks the art for long rule text). Rule text that does not fit at today's size is shortened, e.g. Universal Tax Levy "One opponent pays you the Tax of one of your Star Systems." No per-card autosize. The 106-card overflow test also checks band position. |
| 5 | Dual Planet titles | Never break mid-word. One shared title size for all dual halves: the largest at which CASSIOPEIA fits on one line. Mockup shows 2-3 sizes. |
| 6 | Nothing to Pay and Raise Shields | GameCore does not open a ShieldDecision for a payer with nothing payable (Rogue Planets don't count); the row goes straight to NOTHING TO PAY, for Human and AI alike. Public information, so the Shields Window's no-leak rule holds. TDD. GLOSSARY Shields Window updated; `docs/rules.md` gets the exception. |
| 7 | Shield stamp | A payer who raises shields gets a stamp in the Ledger row in the NOTHING TO PAY style, in Raise Shields teal. If a counter Raise Shields restores the action, the stamp goes and the row returns to payment. Wording (SHIELDED / SHIELDS UP / BLOCKED) in the mockup. |
| 8 | Glass | One shared Ledger glass (today private `ShowLedgerGlass`, opacity 0.55/0.72/0.78) for every in-game modal: Payment Ledger, Pause, Settings, How to Play, Leave Game confirm, Handoff. More opaque; mockup shows ~80 / 87 / 93 %. Main menu panels unchanged. |
| 9 | Comm Pod miniatures | Shrink to fit the pod (0.28 down to 0.18) before overlapping sideways; labels never collide. Shown in the mockup before deciding. |
| 10 | Horizon planet | `needs-art` ticket for the owner with what's wrong, target size 4096×1024, edge blend, a screenshot and a GPT prompt. |

## Code facts (agent, round 2)
- Vault: `VaultBubble.TurnDial` turns the whole door sprite +15° per receipt (intentional, but the door has no separate dial).
- Comet rim: maths loops fully, but `ShowOpponents` rebuilds the pods on every AI step (0.5-1.2 s), restarting the comet at top-left.
- Spy Satellite: the card is the last sibling in `flightLayer`, so it draws over the satellite.
- Raise Shields button: non-interactable without the card; the report's "acted like Continue" was the 5 s Shields Window timing out.
- Turn Timer already shows "{n}s" and a bar; reports missed it ("Turn Clock" is not our term).
- Sky ships render behind all UI (-38); they only show through the translucent glass.
- Opponent drawer scrolls sideways by drag only, not by mouse wheel.
- Easy AI exists (report was wrong). "+S"/"+C" on Game Over = Space Station / Orbital Colony. ⇆ = Auto-sort toggle.
- Complete System today: frame glow on the group plus a star flying to the counter (`GameEffects`).

## Round 2 decisions
| # | Item | Decision |
|---|---|---|
| 11 | Name and version | Spec "v0.7.8 Clarity", version 0.7.8. |
| 12 | Vault rotation | The door stays still; a thin tick ring around it turns one notch per receipt, the door flashes briefly. |
| 13 | Plain bugs | Comet phase from the clock, not the redraw; satellite stays above the card; windowed lists only sizes below the monitor, fullscreen always native; "HOW TO PLAY" fits; "Choose 1 card"; Reduce Motion checkbox visible when off; Game Over "+S/+C" become small Space Station / Orbital Colony icons; drawer scrolls with the wheel and fades at the edges. |
| 14 | Shields Window | Stays for players without Raise Shields (rule). 5 → 8 s, numeric countdown, opens centred; without the card the disabled button says "Not in hand". |
| 15 | Turn Timer | Last 10 s: number grows, Warning colour, a tick sound per second; "TIME UP" stamp at zero. Mockup first. |
| 16 | Hand hover | Hovering a hand card ~0.35 s enlarges it in place above the hand (~1.7×), covering neither other cards' readability nor the turn text; right-click zoom and long-press stay. Sizes in mockup. |
| 17 | Holo Floor size | Grows to fill the space between the turn text and the HAND strip (~1.5× in landscape), shrinking with many groups as today; portrait same rule. Mockup. |
| 18 | Who is close to winning | When an opponent reaches 2/3, a one-time centre warning "VEX IS ONE SYSTEM FROM VICTORY" and a red pulse on their Comm Pod; the Comm Pod's complete count is big and fixed. The complete-group star marker becomes a small planet icon (mockup). |
| 19 | System Complete moment | Group glow, "SYSTEM COMPLETE · LYRA" centre text, sound, counter pulse; smaller version for opponents; triggered by the existing GameCore event. 6 alternatives. |
| 20 | Targeting | No drawers open all at once; Comm Pods with valid targets light, the rest dim; clicking one opens only its table in a large target panel with valid Planets lit. 6 alternatives. |
| 21 | Why can't I | Unavailable options stay visible, dimmed, with the reason; End Turn over the Hand limit says why (ADR 0007); How to Play "Your Turn" gets the exception. Mockup first. |
| 22 | Outcome in confirms | Bounty zero collection, Dual Planet move cost, Ledger "Selected / Owes" and outcome line, single-opponent Bounty without the extra confirm. Owner unsure: mockup first. |
| 23 | Labels | VAULT label under the Vault, Auto-sort tooltip, both plays indicators show plays left. Label style like the DECK / PLAYED labels under the piles. |
| 24 | What just happened | Summary card when an action against you resolves. Owner unsure: mockup first. |
| 25 | Tempo | AI Speed default stays Normal; "Hold SPACE to speed up" hint during AI turns (mobile "Hold to speed up"); single-option AI decisions skip the wait. |
| 26 | AI quality | Discard order (useless actions and small money first, Planets last); place a placeable Planet before Warp Jump; a seeded AI-vs-AI simulation test reporting win rates. `Scripts/AI`, TDD. |
| 27 | New player | (a) Training: fixed-seed scripted 4-5 turn match (place Planet, bank, charge Tax, pay, raise shields, complete a system), in the main menu, suggested on first launch; (b) How to Play split into Basics and Reference; (c) one-time contextual tips with a Settings toggle. Training last. |
| 28 | Long term | Online and replay are separate specs. No mobile item, but every layout item is checked in portrait with the screenshot tool. Text Size setting (100/115/130 %) is in. |

## Round 3 decisions
| # | Item | Decision |
|---|---|---|
| 29 | Tutorial Game setup | A stacked deck is passed into GameCore (a seam the tests can use too); the opponent's moves are scripted; one coach message per step with only that move open; ends at the first Complete System; "Tutorial complete" then "Play a real match"; counts toward no Stats. |
| 30 | Terms | **Tutorial Game** (main menu entry) and **Tip**; Settings toggle "Tips". GLOSSARY updated (How to Play's "Tutorial" avoid note now points to Tutorial Game). |
| 31 | Tips | First payment, first Dual Planet in hand, first Rogue Planet, first time over the Hand limit, first Shields Window, an opponent's first Match Point. On by default, "Reset tips" in Settings. |
| 32 | How to Play | Two tabs: Basics (Goal, Your Turn with the Hand limit exception, Planets & Star Systems, Vault & Paying, Actions & Tax Levies, Raise Shields) and Reference (the rest). GLOSSARY updated. |
| 33 | Text Size | Scales every text except card faces: banner, prompts, Ledger, menus, Move Log, Tips, zoomed rule text. |
| 34 | Sounds | System Complete, Turn Timer tick and Match Point warning: placeholders from existing sounds, a `needs-art` ticket for the final ones. |

## Round 4 (mockups)
`index25.html`, 20 tabs: 1 crew stepper + chips, 2 AI turn on the Comm Pod, 3 complete marker (planet icon), 4 Regional Tax Levy art, 5 dual titles, 6 shield stamp, 7 glass opacity, 8 Comm Pod miniatures, 9 Turn Timer last 10 s, 10 hand hover, 11 Holo Floor size, 12 Match Point warning, 13 System Complete moment, 14 labels, 15 targeting, 16 why can't I, 17 outcome in confirms, 18 what just happened, 19 Shields Window, 20 payment value badge.

## Round 4 decisions (mockup picks, 2026-11-06)
| Tab | Pick |
|---|---|
| 1 Crew stepper + chips | C Segment dial: a dial of four segments (2-5) with the big number and side chevrons; chips are discs with a thick player-colour ring and a dark core. |
| 2 AI turn on the Comm Pod | F Lifted + underline: the playing pod rises 6 px with a player-colour border and an underline that fills during the AI step delay; the old glow disc goes. Reduce Motion: no lift, full underline. |
| 3 Complete marker | F Colour pill: no icon; once complete, the label becomes a pill filled with the Star System colour (Holo Floor and Comm Pod labels). Replaces the ★. |
| 4 Regional Tax Levy art | A Emblem on two-tone: no planet art; dark field lit by the two system colours from left and right, the Tax Levy emblem large in the middle. |
| 5 Dual titles | B 11 pt, letter-spacing 0.3, shared by every dual half. |
| 6 Shield stamp | SHIELDED. |
| 7 Glass | 87 % for the Ledger and the same glass on Pause (and the other in-game modals). |
| 8 Comm Pod miniatures | A Shrink to 0.22 so seven groups fit; labels show only "1/3" (Tax in the drawer). Overlap only once 0.22 no longer fits. |
| 9 Turn Timer | B Ring on END TURN: the countdown ring with the seconds sits on the END TURN key; under 10 s the key flashes Warning; TIME UP stamp at zero. |
| 10 Hand hover | B 1.7×. |
| 11 Holo Floor | A 1.3×. |
| 12 Match Point warning | B Alarm sweep: red edge glow once, ribbon text "⚠ KORR · MATCH POINT" and "One more Complete System wins the game."; the pod keeps its red pulse. |
| 13 System Complete | A Title card: group glows in the system colour, "SYSTEM COMPLETE / LYRA" glass strip pops in the centre, then shrinks into the SYSTEMS counter. |
| 14 Labels | As proposed. |
| 15 Targeting | C Zoom the pod: Comm Pods with valid targets light up, the rest dim; clicking a lit pod grows its Holo Floor down from the pod to full card size with valid Planets lit, everything else dims. |
| 16 Why can't I | B Lock + hover: unavailable buttons stay, dimmed, with a small lock; hover (tap on mobile) shows the reason in a tooltip aligned with the button above it (same left edge and width). END TURN gets the lock and the same tooltip. |
| 17 Outcome in confirms | As proposed: Bounty "nothing to pay: you collect 0◆" + "CHARGE ANYWAY"; Dual move "Uses 1 play · 1 play left after" and both groups' before → after; Ledger "Selected 6 / owes 5◆" with "2 Planets go to Vex · overpaid 1◆, no change"; single-opponent Bounty skips the player step. |
| 18 What just happened | A Side card: a glass card slides in from the right under the LOG pill for ~5 s with the summary and thumbnails of the cards that changed hands; "VIEW IN LOG" opens the Move Log at that entry. |
| 19 Shields Window | As proposed. |
| 20 Payment value badge | C: no gold box on any card. Hovering a payable card lifts it like the hand hover and a "+3◆" rises above it; picking it sends the "+3◆" to the row total. |
