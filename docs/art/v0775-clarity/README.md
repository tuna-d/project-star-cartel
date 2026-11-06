# v0.7.8 Clarity: mockups and decisions

Design material for spec #451 "v0.7.8 Clarity", grilled from the repo owner's v0.7.7.5 play notes and three playtest reports.

- `v0775-polish-grilling.md`: every decision from the grilling session, round by round (rounds 1-3 in questions, round 4 the mockup picks), plus the code facts that shaped them.
- `index25.html`: the mockups in 20 tabs, in three groups:
  - Look: 1 crew stepper + chips, 2 AI turn on the Comm Pod, 3 Complete marker, 4 Regional Tax Levy art, 5 Dual Planet titles, 6 shield stamp, 7 glass opacity, 8 Comm Pod miniatures.
  - Feedback: 9 Turn Timer, 10 hand hover, 11 Holo Floor size, 12 Match Point warning, 13 System Complete, 14 labels.
  - Clarity: 15 targeting, 16 why can't I, 17 outcome in confirms, 18 what just happened, 19 Shields Window, 20 payment badge.
- `frames/`: one screenshot per tab (`01-…` to `20-…`), for tickets and PR comparisons. The picks:

| Tab | Pick |
|---|---|
| 1 Crew stepper + chips | C Segment dial |
| 2 AI turn on the Comm Pod | F Lifted + underline |
| 3 Complete marker | F Colour pill |
| 4 Regional Tax Levy art | A Emblem on two-tone |
| 5 Dual titles | B 11 pt, letter-spacing 0.3 |
| 6 Shield stamp | SHIELDED |
| 7 Glass | 87 %, Ledger and Pause alike |
| 8 Comm Pod miniatures | A Shrink to 0.22 |
| 9 Turn Timer | B Ring on END TURN |
| 10 Hand hover | B 1.7× |
| 11 Holo Floor | A 1.3× |
| 12 Match Point | B Alarm sweep |
| 13 System Complete | A Title card |
| 14 Labels | As proposed |
| 15 Targeting | C Zoom the pod |
| 16 Why can't I | B Lock + hover, tooltip aligned with the button above |
| 17 Outcome in confirms | As proposed |
| 18 What just happened | A Side card |
| 19 Shields Window | As proposed |
| 20 Payment badge | C, with the "+N◆" shown on hover with the hand-hover lift |

- `assets/v0775/`: the repo owner's v0.7.7.5 screenshots the notes refer to.

Open the HTML file in a browser; it needs no server and uses the real card art from `Assets/_Project/Art`. Adding `#tab` to the URL opens a tab directly (`menu`, `active`, `marker`, `taxart`, `dual`, `stamp`, `glass`, `mini`, `timer`, `hover`, `floor`, `matchpoint`, `complete`, `labels`, `target`, `why`, `outcome`, `recap`, `shields`, `badge`).

Everything is drawn with CSS at game-screen pixels; it is not final art.
