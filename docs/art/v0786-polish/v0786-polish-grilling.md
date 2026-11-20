# v0.7.8.6 polish: grilling log

Spec: #551. Mockup: `index31.html`. Date: 2026-11-20. Source: Claude's verification and QA report on v0.7.8.5 (`output/qa/v0785-qa-report-claude.md`). Finding ids below are the report's own: `N-xx` for new findings, and `539-3` … `548-5` for the checks of spec #537's tickets.

## Round 1

| # | Question | Decision |
|---|---|---|
| Q1 | A small "v0.7.8.6 polish" spec from this report: version 0.7.8.6, mockup `index31.html`, docs in `docs/art/v0786-polish/`, covering N-01 to N-06 and 539-3. Bucket B of spec #537 stays a separate spec with its own grilling. | Yes. |
| Q2 | N-01: NEXT and MATCH POINT leave the name row for a tab on the Comm Pod pill's top edge at its right end, half inside the pill and half above it, so the name row holds only the name and the Difficulty tag. Portrait is unchanged. Rejected: (b) a minimum name width, which still squeezes the Difficulty tag in a crowded pod; (c) a wider pill with one opponent, which leaves four opponents as they are. | Yes, the tab, drawn in the mockup. |
| Q3 | N-02: while the Shields Window is open the status line shows a short form, and whenever the status line still wraps, the Holo Floor's headers move down by its second line. | Yes, both. |
| Q4 | N-03: the main menu subtitle wraps to a second line before it shrinks. | Yes. |
| Q5 | N-04: the rule stays (in portrait the Payment Ledger starts under the Pause and LOG row, and the LOG pill stays visible and clickable); the ticket finds why the Tutorial Game with the coach top-left breaks it. | Yes. |
| Q6 | N-05: #537's 0.95 opacity rule also covers How to Play from the main menu and the Comm Pod drawer. | Yes. |
| Q7 | N-06: in Fullscreen the Resolution row shows the monitor's size with dimmed arrows; the saved window size is kept for Windowed. `Settings.Resolution` staying at 1600x900 is correct. | Yes. `GLOSSARY.md` (Settings) updated. |
| Q8 | 539-3: PrimeTween's capacity comes from a measurement of the most tweens alive in a 5-player AI-only run, about 1.5 times that rounded up to a power of two; the AI-only run fails when the capacity grows. | Yes. |
| Q9 | One ticket checks test coverage of the items QA could not reach (544-4 and 544-5 for System Invasion, 546-3's "LET IT GO", 546-1's click on the Tip's body, 541-3's click through the coach, 540-2's completing Planet) and adds the missing tests, so no manual pass is needed. | Yes. |
| Q10 | Easy winning the 5-player game (540-4) and Korr giving a 3◆ Planet for a 1◆ debt go to bucket C: measure Easy, Normal and Hard with the tournament tool (A-02) before tuning anything. No AI change in this spec. | Yes. |
| Q11 | The `GetFrameStatistics is broken` and `ComputeBuffer` warnings stay notes only. | Yes. |

## Round 2

| # | Question | Decision |
|---|---|---|
| Q12 | One ticket per finding. Claude: Comm Pod tab (N-01), status line (N-02), portrait Payment Ledger (N-04, diagnosis first), test coverage (Q9). Codex: subtitle wrap (N-03) with the version bump, panel opacity (N-05), Resolution in Fullscreen (N-06), PrimeTween capacity (539-3). Bucket C gets no ticket. | The split stands, but the owner asked to hold the tickets for now. |
| Q13 | `index31.html` draws only what changes visually: the Comm Pod tab (one and four opponents, NEXT and MATCH POINT), the short status line under the Shields Window, and the Resolution row in Fullscreen, each next to v0.7.8.5. | Yes. |
| Q14 | Docs on a `docs/551-v0786-polish` branch from `origin/development`, in a separate worktree, then a docs PR and the spec issue. | Yes, without tickets. |

## Assumed without asking

- The status line's short form keeps the player's name in front, like every status line: "tuna-d: raise shields or let it through." In a Shield Chain it ends "… or let it go.", matching the window's buttons.
- The HUD band grows with a wrapped status line, so the second line keeps its backing.
- A long name in a landscape Comm Pod is still cut with "…" before its Difficulty tag; only short names such as "VEX" are promised to be whole.

## Buckets

**A · this spec:** N-01, N-02, N-03, N-04, N-05, N-06, 539-3, and tests for the #537 items QA could not reach.

**B · later spec:** unchanged from spec #537's grilling log (`docs/art/v0785-polish/v0785-polish-grilling.md`).

**C · measure or note:** Easy's strength against Normal and Hard, and a Normal AI Player overpaying with a Planet when its Vault is empty (tournament tool first); the `GetFrameStatistics is broken` warning after a window mode change; the `ComputeBuffer` warning at quit; the crowded Vault in the Payment Ledger (B-20, already in bucket B).

## Facts found

- **Comm Pod name row.** In landscape the name's width is `pillWidth − 90 − cornerWidth`, with the pill at most 268 px and `cornerWidth` 110 px for MATCH POINT (104 + 6) or 58 px for NEXT (`ScreenRenderer.CommPods.cs`). That leaves 68 px at Match Point for the name and the Difficulty tag together, and `PlaceCommPodNameAndDifficulty` gives the tag its full width first, so a short name gets nothing. The pill stays 268 px even with one opponent.
- **Room for a tab.** The Comm Pods start 16 px below the screen top, and the pill sits a further 6 px down (`PlayingPodLift`).
- **Status line.** It wraps at 520 px (`StatusLineMaxWidth`) or before SYSTEMS (`ScreenRenderer.ShowMiddle`), and the Holo Floor headers do not move. The target's text is "{name}: raise shields against {name}'s action, or let it through." (`Prompts.cs:25`).
- **Subtitle.** `FitMenuLabel` allows up to 60 px of height and autosizes down to a minimum share; at 551 × 900 and 130 % the minimum is still too wide.
- **Payment Ledger in portrait.** `GameAreas` already puts its sheet under the Pause button and the Move Log pill. In the Tutorial Game with the coach top-left (062), neither the Pause button nor that rule shows.
- **Resolution.** `DisplaySettings.Apply` always uses the monitor's native size in Fullscreen; the saved `Resolution` is used only in Windowed.
- **PrimeTween.** `TweenSetup.cs` sets the capacity to 512 at start; a 5-player game grew it to 1024.
- **This checkout.** The local `development` was behind `origin/development` (before #550), so the facts above come from `origin/development`.
