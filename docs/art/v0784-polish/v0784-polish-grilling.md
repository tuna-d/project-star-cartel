# v0.7.8.4 polish: grilling log

Spec: #530. Tickets: #531–#534. Date: 2026-11-16. Source: the repo owner's notes after playing v0.7.8.3 (five notes, five screenshots). Mockup: `index29.html`.

The owner's "player box" is the **Comm Pod**; "the systems in front of the user" are the viewer's **Holo Floor**; "the glow under the systems" is each column's Reflection; the glow around Complete Systems is the Complete System rim.

## Round 1

| # | Question | Decision |
|---|---|---|
| Q1 | Lock: replace the hard-edged padlock with a generated, anti-aliased one (rounded body, round shackle arch, keyhole), the same glyph on the ONLINE tab (16 px) and the locked End Turn key (14 px); mockup draws L1 classic next to two alternatives. | Yes (L1 recommended; final pick in the mockup). |
| Q2 | Complete System rim look (note 4): drop the frame line and the gap between it and the cards (the "extra black border"); the glow starts at the card's own edge, reaches about 60 % of today (~10 px on the Holo Floor) and breathes between 30 % and 60 % instead of 45–90 %; the sheen and Reduce Motion stay; the same look on the Holo Floor and the Comm Pod miniatures. | Yes. |
| Q3 | Miniature rim stays in its own room (notes 2 and 5): never on the Comm Pod box, never meeting a neighbour's glow. A small glow (3 px, layout unchanged) or B room opens (6 px glow, 12 px gap, floor lower)? | Both: resolved as a mix in round 2 (Q6). |
| Q4 | "Hold SPACE to speed up" hint moves right above End Turn and its timer, right edges aligned, in landscape and portrait; it shows when it does today with the same words; the Holo Floor layout does not change. | Yes. |
| Q5 | One "v0.7.8.4 polish" spec, version 0.7.8.4, mockup `index29.html`, docs in `docs/art/v0784-polish/` written after the mockup picks, one ticket per note with notes 2 and 5 in one ticket (4 tickets). | Yes. |

## Round 2

| # | Question | Decision |
|---|---|---|
| Q6 | A and B together read as **C · Mix**: 4 px glow, 8 px gap beside a Complete System, the miniature floor 4 px lower. The mockup draws A, B and C side by side; C is the default. | Yes. |
| Q7 | The same rule on the Holo Floor: a glow never reaches past half the column gap, so when the gap shrinks to its 8 px minimum the glow is 4 px. | Yes. |

## Round 3

`index29.html` drew every decision.

| # | Question | Decision |
|---|---|---|
| Q8 | Lock: L1 classic, L2 solid or L3 outline? | **L1 · Classic**. |
| Q9 | Miniature rim: A, B or C? | **C · Mix**. |
| Q10 | Sections 2 (rim), 4 (crowded Holo Floor) and 5 (hint above End Turn) as drawn? | Yes. |

## Assumed without asking

- The L1 padlock replaces every padlock in the game, three in all: the ONLINE tab's (in round 1 it was taken to be the same glyph as End Turn's; it is a separate mesh drawing), the locked play-menu entries' and the locked End Turn key's. Each keeps its colour and about its size today.
- Reduce Motion holds a Complete System's glow still at the top of its new breath (60 %), as today's still rim sits at full strength.
- A Tax chip under a Complete column draws above the glow.
- In a Comm Pod so full that its miniatures already overlap at the minimum scale (today's fallback), neighbouring glows may touch; nothing new is done there.
- The version becomes 0.7.8.4.
- No `GLOSSARY.md` change: every term used is already there, and the rim, glow and hint are drawing details.

## Facts found

- The game has three padlocks. The main menu's ONLINE tab draws its own with `CommandDeckGraphic.Shape.Lock`: a rectangle and a half ring of 16 hard-edged segments, about 18 × 22 px, in the muted text colour. `LockGlyph` builds the other two from four `Image` rects (body and three shackle bars): the locked play-menu entries (16 px, disabled label colour) and the locked End Turn key in `ThrusterKey` (14 px, Warning colour).
- `ShowCompleteFrame` draws a 1.5 px line `CompleteFrameMargin` (3 px) outside the stack and a `RimGlow` band `RimGlowReach` (9 px) beyond it, both times a scale. The Holo Floor passes `geometry.Scale / MiniatureScale` (about 1.8 at full size, so ~5 px gap and ~16 px glow); the Comm Pod miniatures pass 1, so a miniature's rim reaches 12 px although its cards are drawn at 0.28.
- Comm Pod miniature columns stand 6 px apart and the miniature floor starts 4 px under the pod box, so the 12 px rim covers both.
- The Holo Floor's column gap is a third of a card width and shrinks to `FloorMinColumnGap` (8 px) when the columns do not fit.
- The speed-up hint is centred above the HAND strip (in portrait above the Vault), where the bottom row's Reflection strips (26 px, under each column's Tax chip) fall.
- The three dashes on top of End Turn are its turn timer.
