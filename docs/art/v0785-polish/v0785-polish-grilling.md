# v0.7.8.5 polish: grilling log

Spec: #537. Mockup: `index30.html`. Date: 2026-11-19. Source: two playtest and QA reports on v0.7.8.4, one by Codex and one by Claude (`output/qa/v0784-playtest-report-codex.md`, `output/qa/v0784-playtest-report-claude.md`). Finding ids below are the reports' own: `QA-xx` from Codex's report, `B-xx`, `A-xx` and section numbers like `7.3` from Claude's.

## Round 1

| # | Question | Decision |
|---|---|---|
| Q1 | Split the findings into three buckets: **A** this spec, **B** a later spec (design work), **C** diagnose or note. | Yes. Bucket B is noted for later (see below). |
| Q2 | Where the build and `GLOSSARY.md` disagree (Difficulty next to the AI Player's name, Sky Traffic behind everything, Cut Gem after the amount, Esc closing the nearest panel first), the build is fixed to match the glossary. | Yes. Sky Traffic already sorts behind the HUD (see Facts found); its finding becomes a HUD readability item. |
| Q3 | AI Player payment rule at every Difficulty: pay from the Vault first, give Planets only when the Vault cannot cover the debt, never give a Planet that would complete one of the receiver's Planet Groups while anything else would cover it. Easy's noise does not apply to the payment choice. | Yes. `GLOSSARY.md` (AI Player) updated. |
| Q4 | Keep v0.7.8.1's (#486) "Tips off also turns the Action Summary off"? | No: the Action Summary is split from Tips and gets its own setting to turn it off. Details in round 2. |
| Q5 | Tutorial Game: fix only (the coach message never covers a button; the next step shows only once the Human Player can act). Extending it goes to bucket B. | Yes. |
| Q6 | Credits: "Design & Development: Tunahan Demirel" and `github.com/tuna-d` at the top. | Yes. |
| Q7 | Build hygiene: the build script deletes `*_BurstDebugInformation_DoNotShip`, developer log lines only in debug builds, PrimeTween capacity set up front and zero-length tweens turned into plain assignments. Removing PhysX stays a separate note. | Yes. |
| Q8 | Spec "v0.7.8.5 polish", version 0.7.8.5, mockup `index30.html`, docs in `docs/art/v0785-polish/`, roughly one ticket per finding with findings on the same code merged. | Yes. |

## Round 2

| # | Question | Decision |
|---|---|---|
| Q9 | Action Summary setting: a new switch on the Settings screen next to Tips, on by default, saved at once; Tips no longer touches it. | Yes. `GLOSSARY.md` (Action Summary, Tip, Settings) updated. |
| Q10 | Tutorial coach: while a play menu, target choice or confirm bar is open, the coach moves top-left (portrait: under the Comm Pods), as it already does while paying; its glass never catches clicks; a PlayMode test checks that no button lies under the coach in any of the ten steps, landscape and portrait. | Yes. |
| Q11 | Tutorial step timing: the next step's message shows once playback is done and input is the Human Player's; the coach stays hidden while Vex plays, with no "Vex is playing…" message. | Yes. |
| Q12 | Difficulty: a small muted EASY / NORMAL / HARD tag next to every AI Player's name in its Comm Pod, Normal included; placement drawn in the mockup. | Yes. |
| Q13 | HUD under Sky Traffic: (a) a soft dark band behind the top HUD text, or (b) ship lanes kept clear of the HUD rows? | **(a)**. |
| Q14 | Every panel showing text over the game is at least 0.95 opaque (ModalGlass: Payment Ledger, Shields Window, in-game How to Play, the coach); the Move Log is solid. | Yes. |
| Q15 | System Invasion targeting: when the opponent's Table window opens, the instruction moves into the confirm bar at the bottom, which names the player and the Star System ("Invade Vex's Draco? · pick another Complete System to change"). | Yes. |
| Q16 | Copy: NOTHING TO PAY hides its explanation line; Shield Chain says "Zael raised shields against your Universal Tax Levy. Raise yours to restore it, or let it go."; the tip loses "Tap to close" for an X in its corner, a click anywhere on it still closes it; Move Log entries wrap to at most two lines. | Yes. |
| Q17 | Status line: a maximum width that ends before SYSTEMS, a second line when it does not fit, and only the short form ("Confirm the Tax Levy") while the confirm bar asks the same question; drawn in the mockup. | Yes. |
| Q18 | Unbucketed findings: Galactic Gala gets Bounty's confirm step (7.5) and the main menu stops resetting after the Tutorial Game's "Play a real match" (bucket A); Planet Swap target first (7.4), a last-move line on the winner screen (7.8), a before/after line in the Action Summary, the AI's last move lingering on its Comm Pod (bucket B). | Yes. |
| Q19 | Bucket C: Windows Graphics APIs set explicitly, D3D11 first and D3D12 as fallback (B-03); windowed resolutions filtered against the work area and the label refreshed on a manual resize (B-10, to bucket A); the version label and portrait subtitle autosize (B-09, to bucket A); a diagnose ticket for the first click not taken, starting with a PlayMode reproduction (B-08); no ticket for Quit relaunching, a note only (B-02). | Yes. |

## Round 3

`index30.html` drew every decision in eleven sections.

| # | Question | Decision |
|---|---|---|
| Q20 | All eleven sections as drawn, including two details settled while drawing: a long AI Player name is cut before its Difficulty tag, and the Action Summary row sits right under RESET TIPS? | The owner went on to the spec without changes. |

## Assumed without asking

- The Cash Value pill writes the amount before the Cut Gem (2◆), like every other amount; the glossary already says so.
- Esc closes an open Vault Shelf before anything else in the game's chain, like the Comm Pod drawer; the glossary's Pause menu entry already says so.
- The Credits link is clickable and opens `github.com/tuna-d` in the browser.
- The Action Summary switch is on the one Settings screen, so the Pause menu's Settings has it too.
- Easy's noise does not reach the payment choice; Hard keeps searching over candidates that all follow the payment rule.
- Bucket A findings live as tickets of this spec; bucket B waits for its own grilling.
- B-02 (Quit relaunching once): nothing in the code relaunches the game, and Codex's Quit test closed it normally; it is likely the test tool's window focus. Look again only if it is seen by a person.

## Buckets

**A · this spec:** Tutorial coach covering buttons and showing the next step too early (QA-01/B-01, QA-02/B-11); Difficulty next to the AI Player's name (B-07); HUD readability under Sky Traffic (B-04); Cut Gem after the amount on the Cash Value pill (QA-05); Esc closes the Vault Shelf (B-18); see-through panels and the Move Log's background (B-05, QA-03); the opponent's Table window covering the System Invasion targeting line (QA-04); NOTHING TO PAY stamp over its explanation (B-06); Shield Chain wording (B-17); "Tap to close" (B-13); Move Log line wrap (B-14); the status line running into SYSTEMS (B-12); AI Player payment (A-01); build hygiene (B-16); Credits (7.9); Action Summary split from Tips; Galactic Gala confirm step (7.5); main menu reset after "Play a real match"; windowed resolutions taller than the work area (B-10); text clipped at Text Size 115% and in portrait (B-09); D3D11 first in the Windows Graphics APIs (B-03).

**B · later spec:** payment layout with a crowded Vault (B-20); the hand in portrait and crowded hands (Codex finding 4, 7.7); Comm Pod readability (7.2); a reserved new-group Drop Zone on a Holo Floor with 7+ groups (B-19); Double Tax discoverability (B-21); Holo Floor Tax chip size (B-22); "can pay up to" info and sorting when picking a target (7.3); extending the Tutorial Game (7.1); a "since your turn" recap of AI moves (A-03); Planet Swap asking for the target first (7.4); a last-move line on the winner screen (7.8); a before/after line in the Action Summary; the AI's last move lingering on its Comm Pod.

**C · diagnose or note:** first click not taken in the main menu (B-08, diagnose ticket); Quit once relaunching (B-02, note only).

## Facts found

- **Tutorial coach.** `ScreenRenderer.Tutorial.cs:36-37` places it `Low` (centred, top at half the overlay height) unless the viewer pays, then `TopLeft` (portrait: `BelowLedger`). It and the play menu are siblings under `overlayArea`, and the coach is drawn after the menu, so on top of it. The menu grows up from the hand into the coach's band. The coach's `ModalGlass` background is a raycast target, so it eats clicks.
- **Tutorial step timing.** `HotSeatSession.cs:897,907` advances the step as soon as the command executes. Step 3 "Press END TURN" has no goal, so step 4 "Your turn again…" opens the moment End Turn is accepted, while Vex still plays. The coach is hidden only during Handoff.
- **Cash Value pill.** `CardView.cs:315` uses `Crystals.FormatGemFirst` (◆2); everywhere else uses `Crystals.Format` (2◆).
- **Difficulty.** `ScreenRenderer.CommPods.cs:246` uses it only to thicken the acting AI's outline; the name is drawn without it.
- **Sky Traffic.** Its own canvas at sorting order -38 (`PlanetHorizon.cs:35,48`), behind the HUD at 0. The HUD text ("SYSTEMS n / 3", status line) has no backing, so a ship passing behind it makes it hard to read.
- **Panel opacity.** `ModalGlass` (Payment Ledger, Shields Window, How to Play opened in a game, the coach) is a gradient at alpha 0.81–0.87. `style.Panel` (Comm Pod drawer, Move Log, play menu, How to Play from the main menu) is about 0.9–1.0.
- **Esc.** `GameScreen.cs:349-353` closes, in order, the Move Log, card zoom, Played Pile preview and newest Comm Pod drawer, then cancels or opens the Pause menu. The Vault Shelf (`VaultBubble`) is not in the chain.
- **"Tap to close".** A literal in `ScreenRenderer.Tip.cs:36`.
- **Shield Chain wording.** `HotSeatSession.cs:2033-2035`: "{name} raised shields: the {card} is cancelled" followed by "The {card} is cancelled unless you raise shields."
- **Move Log.** Entries are single-line `NoWrap` + ellipsis, 30 px high (`MoveLogView.cs:15,186`).
- **AI payment.** Normal scores three candidates (cheapest for the payer, cash-first, everything) by the position afterwards, which penalises strengthening the receiver; but the cheapest candidate is built from the payer's loss only, and there is no fixed Vault-first preference (`NormalPolicy.cs:72-86`, `Lookahead.cs:331-351`). Easy picks among the top three by weight; Hard searches over Normal's candidates.
- **Main menu setup.** Remembered for the session in `GameLaunch.Setup`, except after "Play a real match" from the Tutorial Game (`GameScreen.cs:311`), which starts a fresh 2-player Normal setup.
- **Windowed resolutions.** Filtered against the monitor size, not the work area (`Settings.cs:244-257`).
- **Build hygiene.** Nothing deletes the Burst debug folder; the seed log lines in `GameScreen.cs:119,251` are not gated by `DeveloperTools.Available`; PrimeTween capacity is never set; `m_BuildTargetGraphicsAPIs` is empty, so Windows uses Unity's default list.
- **Quit.** `GameScreen.cs:304` calls `Application.Quit()`; nothing in the code relaunches the game.
- **Credits.** `Resources/Credits.asset` lists third parties only; no developer name, no clickable link.
- **Galactic Gala.** Played straight from its menu entry; Bounty and Tax Levies go through a confirm step (`HotSeatSession.cs:1138-1144,1217`).
- **Crowded payment table.** One scale for the Vault column and every Floor column, clamped at 0.2 (`ScreenRenderer.PaymentTable.cs:80-99`, `Floor.cs:252`).
- **New group on a crowded Holo Floor.** No strip is kept free; Planet Group offers win over the Table offer (`HotSeatSession.cs:1804`, `DropLights.cs:86`).
- **Hand in a narrow window.** One fanned row; the card step can shrink to zero (`ScreenRenderer.cs:1195`).
